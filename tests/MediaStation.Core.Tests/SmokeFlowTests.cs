using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Smoke;

namespace MediaStation.Core.Tests;

/// <summary>
/// Automat <c>--smoke</c> (AD-13): każdy wiersz macierzy planów 7.22 i 7.23 z czasem jako argumentem, kody, dane raportu i ignorowane fakty.
/// <see cref="Run"/> budzi automat dokładnie w zwróconych terminach, tak jak <c>SmokeRunner</c>.
/// </summary>
public partial class SmokeFlowTests
{
    private const string AppId = "netflix";
    private const string Service = "netflix";
    private const long StartCmd = 1;
    private const long StopCmd = 2;
    private const long ActivateCmd = 3;
    private const long Hwnd = 0x1234;
    private const string PlayReady = "com.microsoft.playready.recommendation";

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan Ms = TimeSpan.FromMilliseconds(1);

    private static readonly AppWindowAttached Attached = new(AppId, Hwnd, 4242, Adopted: false);
    private static readonly PageHelloAccepted Hello = new(AppId, new PageHello(Service, "0.0.0", false));
    private static readonly CommandCompleted StartDone = new(StartCmd);
    private static readonly CommandCompleted StopDone = new(StopCmd);
    private static readonly StopApp ExpectedStop = new(StopCmd, AppId);

    private static readonly AppsConfig Apps = new(
    [
        new WebApp(AppId, AppCategory.Video, "Netflix", "netflix.png", Service, BrowserKind.Edge, 9222),
        new MoonlightApp("moonlight-pc", AppCategory.Game, "PC", "pc.png", "desktop", "Desktop"),
    ]);

    /// <summary>Przebieg z zegarem testu: zbiera komendy, termin i raport, a <see cref="Advance"/> budzi automat jak runner.</summary>
    private sealed class Run
    {
        private int _taken;

        public Run()
        {
            Flow = new SmokeFlow(AppId, Service, StopTimeout);
            Apply(Flow.Begin(Now));
        }

        public SmokeFlow Flow { get; }

        public TimeSpan Now { get; private set; }

        public TimeSpan? WakeAt { get; private set; }

        public List<Command> Sent { get; } = [];

        public SmokeReport? Report { get; private set; }

        public SmokeFlowStep Handle(IOrchestratorMessage message)
        {
            var step = Flow.Handle(message, Now);
            Apply(step);
            return step;
        }

        /// <summary>Przesuwa zegar o <paramref name="by"/> i budzi automat w każdym terminie po drodze.</summary>
        public void Advance(TimeSpan by)
        {
            var target = Now + by;
            for (var guard = 0; WakeAt is { } at && at <= target; guard++)
            {
                Assert.True(guard < 100, "automat budzi się w kółko");
                Now = at;
                Apply(Flow.Wake(Now));
            }

            Now = target;
        }

        /// <summary>Komendy wysłane od poprzedniego wywołania.</summary>
        public Command[] Take()
        {
            var taken = Sent.Skip(_taken).ToArray();
            _taken = Sent.Count;
            return taken;
        }

        public SmokeReport Finish()
        {
            Assert.Null(Report);
            Handle(StopDone);
            return Assert.IsType<SmokeReport>(Report);
        }

        private void Apply(SmokeFlowStep step)
        {
            Assert.False(Report is not null && (step.Commands.Count > 0 || step.Report is not null), "krok po raporcie");
            Sent.AddRange(step.Commands);
            if (step.WakeAt is { } at)
            {
                WakeAt = at;
            }

            if (step.Report is { } report)
            {
                Report = report;
                WakeAt = null;
            }
        }
    }

    private static PageScreenReported Screen(PageScreenName name, string appId = AppId) =>
        new(appId, new PageScreen(name, name is PageScreenName.Browse or PageScreenName.Profiles or PageScreenName.Limit or PageScreenName.Error));

    private static PagePlaybackReported Playback(PagePlaybackState state, string appId = AppId) =>
        new(appId, new PagePlayback(state, 10, 100, "Film", PagePlaybackKind.Film, "11", null, null, null, null));

    private static PageMediaReported Media(int height, string? keySystem = PlayReady, string appId = AppId) => new(appId, new PageMedia(height, keySystem));

    private static SendPageAction Ok(long cmdId) => new(cmdId, AppId, PageActionKey.Ok, Repeat: false, AdoptionPending: false);

    private static void AssertSent(Run run, params Command[] expected) => Assert.Equal(expected, run.Take());

    private static void AssertNothing(Run run, SmokeFlowStep step)
    {
        Assert.Empty(step.Commands);
        Assert.Null(step.Report);
        Assert.Empty(run.Take());
    }

    /// <summary>Okno, <c>hello</c> i potwierdzenie startu: nawigacja bez ekranu, z terminem 60 s.</summary>
    private static Run ToNavigating()
    {
        var run = new Run();
        AssertSent(run, new StartApp(StartCmd, AppId));
        run.Handle(Attached);
        AssertSent(run, new ActivateWindow(ActivateCmd, Hwnd));
        run.Handle(Hello);
        run.Handle(StartDone);
        AssertSent(run);
        Assert.Equal(SmokeFlow.NavigateTimeout, run.WakeAt);
        return run;
    }

    /// <summary>Bramka (OK), <c>browse</c> (OK, OK), <c>modal</c> (OK) i <c>watch</c>: OK mają <c>cmdId</c> 4-7.</summary>
    private static Run ToWatching()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(5), Ok(6));
        run.Handle(Screen(PageScreenName.Modal));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(7));
        run.Handle(Screen(PageScreenName.Watch));
        AssertSent(run);
        Assert.Equal(run.Now + SmokeFlow.PlaybackTimeout, run.WakeAt);
        return run;
    }

    /// <summary>Odtwarzanie w 1080 ze znanym systemem kluczy: OK pauzy ma <c>cmdId</c> 8.</summary>
    private static Run ToPausing()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080));
        AssertSent(run, Ok(8));
        return run;
    }

    /// <summary>Pauza potwierdzona: pierwszy Back ma <c>cmdId</c> 9, na ekranie <c>watch</c>.</summary>
    private static Run ToBacking()
    {
        var run = ToPausing();
        run.Handle(Playback(PagePlaybackState.Paused));
        AssertSent(run, new SendPageBack(9, AppId, AdoptionPending: false));
        Assert.Equal(run.Now + SmokeFlow.BackAnswerTimeout, run.WakeAt);
        return run;
    }

    /// <summary>Raport porażki po stopie: komenda stopu poszła i wynik ją potwierdził.</summary>
    private static SmokeReport FailedAndStopped(Run run, string failure, ExitCode exitCode = ExitCode.SmokeFailed)
    {
        AssertSent(run, ExpectedStop);
        var report = run.Finish();
        Assert.False(report.Passed);
        Assert.Equal(exitCode, report.ExitCode);
        Assert.Equal(failure, report.Failure);
        return report;
    }

    /// <summary>Porażka na adresie odtwarzania: <c>prepareClose</c>, a po <c>closeReady</c> stop.</summary>
    private static SmokeReport FailedAndClosed(Run run, string failure)
    {
        var prepare = Assert.IsType<SendPagePrepareClose>(Assert.Single(run.Take()));
        Assert.Equal(AppId, prepare.AppId);
        Assert.Equal(run.Now + SmokeFlow.PrepareCloseTimeout, run.WakeAt);
        run.Handle(new PageCloseReady(AppId, prepare.CmdId));
        return FailedAndStopped(run, failure);
    }

    // ── Sukces ────────────────────────────────────────────────────────────────

    [Fact]
    public void Begin_starts_the_app_with_command_1_and_the_hello_deadline()
    {
        var run = new Run();

        AssertSent(run, new StartApp(StartCmd, AppId));
        Assert.Equal(SmokeFlow.HelloTimeout, run.WakeAt);
    }

    [Fact]
    public void Full_run_picks_the_profile_plays_pauses_backs_out_and_passes()
    {
        var run = ToBacking();

        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));
        AssertSent(run);
        run.Handle(Screen(PageScreenName.Modal));
        run.Advance(SmokeFlow.BackSettle - Ms);
        AssertSent(run);
        run.Advance(Ms);
        AssertSent(run, new SendPageBack(10, AppId, AdoptionPending: false));

        run.Handle(new PageBackAnswered(AppId, 10, Handled: true));
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.BackSettle);
        AssertSent(run, new SendPageBack(11, AppId, AdoptionPending: false));

        run.Handle(new PageBackAnswered(AppId, 11, Handled: false));
        AssertSent(run, ExpectedStop);
        Assert.Equal(run.Now + StopTimeout, run.WakeAt);
        var report = run.Finish();

        Assert.True(report.Passed);
        Assert.Equal(ExitCode.Ok, report.ExitCode);
        Assert.Equal(["window", "hello", "profile", "play", "quality", "pause", "back", "stop"], report.Steps);
        Assert.Null(report.Failure);
        Assert.Null(report.ErrorCode);
        Assert.Null(report.StopFailure);
        Assert.Equal(PlayReady, report.KeySystem);
        Assert.Equal(1080, report.MaxHeight);
        Assert.Equal("browse", report.LastScreen);
        Assert.Equal("shown", report.ProfileGate);
        Assert.Equal("shown", report.ToLogData()["profileGate"]);
        Assert.Single(run.Sent.OfType<StartApp>());
        Assert.Single(run.Sent.OfType<StopApp>());
        Assert.DoesNotContain(run.Sent, command => command is SendPagePrepareClose);
    }

    [Fact]
    public void Window_attach_activates_the_attached_window_once()
    {
        var run = new Run();
        run.Take();

        run.Handle(new AppWindowAttached(AppId, 0x9999, 4242, Adopted: false));
        run.Handle(Attached);

        AssertSent(run, new ActivateWindow(ActivateCmd, 0x9999));
    }

    [Fact]
    public void Activate_window_results_and_foreground_reports_change_nothing()
    {
        var run = ToNavigating();

        AssertNothing(run, run.Handle(new CommandCompleted(ActivateCmd)));
        AssertNothing(run, run.Handle(new CommandFailed(ActivateCmd, ErrorCode.WindowNotFound)));
        AssertNothing(run, run.Handle(new ForegroundChanged(Hwnd, 4242)));
        Assert.Equal(SmokeFlow.NavigateTimeout, run.WakeAt);
    }

    [Fact]
    public void Start_confirmation_alone_is_not_hello()
    {
        var run = new Run();

        run.Handle(Attached);
        run.Handle(StartDone);

        Assert.Equal(SmokeFlow.HelloTimeout, run.WakeAt);
        Assert.Equal([new StartApp(StartCmd, AppId), new ActivateWindow(ActivateCmd, Hwnd)], run.Sent);
    }

    [Fact]
    public void Both_orders_of_hello_and_start_confirmation_enter_the_navigation_without_a_stop()
    {
        var helloFirst = new Run();
        helloFirst.Advance(TimeSpan.FromSeconds(5));
        helloFirst.Handle(Hello);
        Assert.Equal(SmokeFlow.HelloTimeout, helloFirst.WakeAt);
        helloFirst.Advance(TimeSpan.FromSeconds(2));
        helloFirst.Handle(StartDone);

        var startFirst = new Run();
        startFirst.Advance(TimeSpan.FromSeconds(5));
        startFirst.Handle(StartDone);
        startFirst.Advance(TimeSpan.FromSeconds(2));
        startFirst.Handle(Hello);

        // The deadline counts from the later half of the pair, whichever it is.
        foreach (var run in new[] { helloFirst, startFirst })
        {
            run.Take();
            Assert.Equal(TimeSpan.FromSeconds(7) + SmokeFlow.NavigateTimeout, run.WakeAt);
            Assert.DoesNotContain(run.Sent, command => command is StopApp);
            run.Advance(SmokeFlow.NavigateTimeout);
            Assert.Equal(["hello", "stop"], FailedAndStopped(run, "navigationTimeout").Steps);
        }
    }

    [Fact]
    public void Repeated_hello_counts_as_one_step_and_a_later_good_hello_adds_none()
    {
        var run = new Run();
        run.Handle(Attached);
        run.Handle(Hello);
        run.Handle(Hello);
        run.Handle(StartDone);
        run.Take();

        AssertNothing(run, run.Handle(Hello));
        run.Advance(SmokeFlow.NavigateTimeout);

        Assert.Equal(["window", "hello", "stop"], FailedAndStopped(run, "navigationTimeout").Steps);
    }

    // ── Sesja gotowa to nie hello ─────────────────────────────────────────────

    [Fact]
    public void Ready_session_without_hello_is_not_hello()
    {
        var run = new Run();
        run.Handle(Attached);
        run.Handle(StartDone);
        run.Take();

        AssertNothing(run, run.Handle(new PageSessionReady(AppId)));
        run.Advance(SmokeFlow.HelloTimeout - Ms);
        Assert.Empty(run.Take());
        run.Advance(Ms);

        Assert.Equal(["window", "stop"], FailedAndStopped(run, "helloTimeout").Steps);
    }

    // ── Ocena hello ───────────────────────────────────────────────────────────

    public static TheoryData<PageHello, string> BadHellos => new()
    {
        { new PageHello(Service, "0.0.0", true), "webdriverDetected" },
        { new PageHello("plex", "0.0.0", false), "serviceMismatch" },
        { new PageHello("plex", "0.0.0", true), "webdriverDetected" },
    };

    [Theory]
    [MemberData(nameof(BadHellos))]
    public void Bad_hello_stops_at_once_and_fails_the_run(PageHello hello, string failure)
    {
        var run = new Run();
        run.Handle(Attached);
        run.Take();

        run.Handle(new PageHelloAccepted(AppId, hello));

        Assert.Equal(["window", "stop"], FailedAndStopped(run, failure).Steps);
    }

    [Fact]
    public void Bad_hello_after_a_good_one_still_fails_the_run()
    {
        var run = new Run();
        run.Take();
        run.Handle(Hello);

        run.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true)));

        FailedAndStopped(run, "webdriverDetected");
    }

    [Theory]
    [MemberData(nameof(BadHellos))]
    public void Bad_hello_of_a_later_document_fails_the_navigation(PageHello hello, string failure)
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval);
        run.Take();

        run.Handle(new PageHelloAccepted(AppId, hello));

        Assert.Equal("profiles", FailedAndStopped(run, failure).LastScreen);
    }

    [Fact]
    public void Bad_hello_on_the_watch_screen_closes_the_page_first()
    {
        var run = ToWatching();

        run.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true)));

        FailedAndClosed(run, "webdriverDetected");
    }

    // ── Termin stopu ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(1, 10)]
    [InlineData(7, 10)]
    [InlineData(10, 10)]
    [InlineData(11, 11)]
    [InlineData(45, 45)]
    public void Stop_timeout_is_never_below_the_hosts_closing_budget(int configured, int expected)
    {
        Assert.Equal(TimeSpan.FromSeconds(expected), SmokeFlow.StopTimeout(configured));
    }

    // ── Odrzucenie przed startem ──────────────────────────────────────────────

    [Fact]
    public void Web_app_is_not_rejected()
    {
        Assert.Null(SmokeFlow.Reject(Apps, AppId));
    }

    [Theory]
    [InlineData("disney", "unknownApp")]
    [InlineData("moonlight-pc", "notWebApp")]
    public void App_that_cannot_be_smoked_is_rejected_with_code_8(string appId, string failure)
    {
        var report = Assert.IsType<SmokeReport>(SmokeFlow.Reject(Apps, appId));

        Assert.False(report.Passed);
        Assert.Equal(appId, report.AppId);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal(failure, report.Failure);
        Assert.Empty(report.Steps);
        Assert.Null(report.StopFailure);
        Assert.Null(report.KeySystem);
        Assert.Null(report.MaxHeight);
        Assert.Null(report.LastScreen);
    }

    [Fact]
    public void Invalid_config_report_has_the_config_code()
    {
        var report = SmokeFlow.ConfigInvalid(AppId);

        Assert.False(report.Passed);
        Assert.Equal(ExitCode.ConfigInvalid, report.ExitCode);
        Assert.Equal("configInvalid", report.Failure);
        Assert.Empty(report.Steps);
    }

    [Fact]
    public void Unexpected_report_has_the_smoke_code()
    {
        var report = SmokeFlow.Unexpected(AppId);

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("unexpected", report.Failure);
    }

    // ── Porażka startu i padnięta przeglądarka: zawsze stop ───────────────────

    [Theory]
    [InlineData(ErrorCode.ProfileInUse, ExitCode.ProfileInUse)]
    [InlineData(ErrorCode.PortInUse, ExitCode.PortInUse)]
    [InlineData(ErrorCode.CdpUnavailable, ExitCode.CdpUnavailable)]
    [InlineData(ErrorCode.Unexpected, ExitCode.SmokeFailed)]
    [InlineData(ErrorCode.ClientNotFound, ExitCode.SmokeFailed)]
    public void Start_failure_stops_and_reports_the_error_code(ErrorCode code, ExitCode exitCode)
    {
        var run = new Run();
        run.Take();

        run.Handle(new CommandFailed(StartCmd, code));
        var report = FailedAndStopped(run, "commandFailed", exitCode);

        Assert.Equal(code, report.ErrorCode);
        Assert.Equal(["stop"], report.Steps);
    }

    public static TheoryData<IOrchestratorMessage, string> Crashes => new()
    {
        { new ProcessExited(AppId), "processExited" },
        { new CdpLost(AppId), "cdpLost" },
        { new PageVersionRejected(AppId, 9), "pageVersionRejected" },
    };

    [Theory]
    [MemberData(nameof(Crashes))]
    public void Crash_before_hello_stops_and_keeps_the_window_step(IOrchestratorMessage crash, string failure)
    {
        var run = new Run();
        run.Handle(Attached);
        run.Take();

        run.Handle(crash);
        var report = FailedAndStopped(run, failure);

        Assert.Null(report.ErrorCode);
        Assert.Equal(["window", "stop"], report.Steps);
    }

    [Theory]
    [MemberData(nameof(Crashes))]
    public void Crash_after_hello_before_the_start_confirmation_fails_the_run(IOrchestratorMessage crash, string failure)
    {
        var run = new Run();
        run.Handle(Attached);
        run.Handle(Hello);
        run.Take();

        run.Handle(crash);

        Assert.Equal(["window", "hello", "stop"], FailedAndStopped(run, failure).Steps);
    }

    [Theory]
    [MemberData(nameof(Crashes))]
    public void Crash_on_the_watch_screen_stops_without_prepare_close(IOrchestratorMessage crash, string failure)
    {
        var run = ToWatching();

        run.Handle(crash);

        Assert.Equal("watch", FailedAndStopped(run, failure).LastScreen);
        Assert.DoesNotContain(run.Sent, command => command is SendPagePrepareClose);
    }

    [Fact]
    public void Missing_hello_stops_and_reports_the_timeout()
    {
        var run = new Run();
        run.Handle(Attached);
        run.Take();

        run.Advance(SmokeFlow.HelloTimeout);

        Assert.Equal(["window", "stop"], FailedAndStopped(run, "helloTimeout").Steps);
    }

    [Fact]
    public void Missing_start_confirmation_after_hello_is_not_called_a_missing_hello()
    {
        var run = new Run();
        run.Handle(Attached);
        run.Handle(Hello);
        run.Take();

        run.Advance(SmokeFlow.HelloTimeout);

        Assert.Equal(["window", "hello", "stop"], FailedAndStopped(run, "startTimeout").Steps);
    }

    [Fact]
    public void First_reason_wins()
    {
        var run = new Run();
        run.Take();
        run.Handle(new CdpLost(AppId));
        AssertSent(run, ExpectedStop);

        // Spóźnione fakty stopu i przebiegu: bez drugiego stopu i bez zmiany powodu.
        AssertNothing(run, run.Handle(new ProcessExited(AppId)));
        AssertNothing(run, run.Handle(new PageVersionRejected(AppId, 9)));
        AssertNothing(run, run.Handle(Hello));
        AssertNothing(run, run.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true))));
        AssertNothing(run, run.Handle(new CommandFailed(StartCmd, ErrorCode.CdpUnavailable)));
        AssertNothing(run, run.Handle(Screen(PageScreenName.Limit)));
        var report = run.Finish();

        Assert.Equal("cdpLost", report.Failure);
        Assert.Null(report.ErrorCode);
        Assert.Equal(["stop"], report.Steps);
        Assert.Null(report.LastScreen);
    }

    // ── Porażka stopu ─────────────────────────────────────────────────────────

    [Fact]
    public void Failed_stop_fails_the_run()
    {
        var run = ToNavigating();
        run.Advance(SmokeFlow.NavigateTimeout);
        AssertSent(run, ExpectedStop);

        run.Handle(new CommandFailed(StopCmd, ErrorCode.Unexpected));
        var report = Assert.IsType<SmokeReport>(run.Report);

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("navigationTimeout", report.Failure);
        Assert.Equal(ErrorCode.Unexpected, report.ErrorCode);
        Assert.Equal("commandFailed", report.StopFailure);
        Assert.Equal(["window", "hello"], report.Steps);
    }

    [Fact]
    public void Stop_timeout_fails_the_run_at_the_configured_deadline()
    {
        var run = ToNavigating();
        run.Advance(SmokeFlow.NavigateTimeout);
        AssertSent(run, ExpectedStop);

        run.Advance(StopTimeout - Ms);
        Assert.Null(run.Report);
        run.Advance(Ms);
        var report = Assert.IsType<SmokeReport>(run.Report);

        Assert.Equal("stopTimeout", report.StopFailure);
        Assert.Equal("navigationTimeout", report.Failure);
        Assert.Equal(["window", "hello"], report.Steps);
    }

    [Fact]
    public void Failed_stop_keeps_the_first_reason_and_its_error_code()
    {
        var run = new Run();
        run.Handle(new CommandFailed(StartCmd, ErrorCode.ProfileInUse));

        run.Handle(new CommandFailed(StopCmd, ErrorCode.Unexpected));
        var report = Assert.IsType<SmokeReport>(run.Report);

        Assert.Equal("commandFailed", report.Failure);
        Assert.Equal(ErrorCode.ProfileInUse, report.ErrorCode);
        Assert.Equal("commandFailed", report.StopFailure);
    }

    [Fact]
    public void Stop_timeout_keeps_the_first_reason()
    {
        var run = new Run();

        run.Advance(SmokeFlow.HelloTimeout + StopTimeout);
        var report = Assert.IsType<SmokeReport>(run.Report);

        Assert.Equal("helloTimeout", report.Failure);
        Assert.Equal("stopTimeout", report.StopFailure);
        Assert.Empty(report.Steps);
    }

    // ── Obce i spóźnione fakty ────────────────────────────────────────────────

    public static TheoryData<IOrchestratorMessage> ForeignWhileStarting => new()
    {
        new CommandCompleted(99),
        new CommandFailed(99, ErrorCode.Unexpected),
        new CommandCompleted(StopCmd),
        new CommandFailed(StopCmd, ErrorCode.Unexpected),
        new CommandCompleted(ActivateCmd),
        new AppWindowAttached("plex", 1, 2, Adopted: false),
        new PageHelloAccepted("plex", new PageHello(Service, "0.0.0", false)),
        new PageHelloAccepted("plex", new PageHello(Service, "0.0.0", true)),
        new PageSessionReady("plex"),
        new PageSessionReady(AppId),
        new ProcessExited("plex"),
        new CdpLost("plex"),
        new PageVersionRejected("plex", 9),
        new PageCloseReady(AppId, StartCmd),
        new PageBackAnswered(AppId, 4, false),
        Screen(PageScreenName.Limit, "plex"),
        Playback(PagePlaybackState.Error, "plex"),
        Media(2160, appId: "plex"),
        new ForegroundChanged(1, 2),
    };

    [Theory]
    [MemberData(nameof(ForeignWhileStarting))]
    public void Foreign_facts_change_nothing_while_starting(IOrchestratorMessage foreign)
    {
        var run = new Run();
        run.Take();

        AssertNothing(run, run.Handle(foreign));

        run.Handle(Hello);
        run.Handle(StartDone);
        Assert.Equal(SmokeFlow.NavigateTimeout, run.WakeAt);
        AssertSent(run);
    }

    public static TheoryData<IOrchestratorMessage> ForeignWhileWatching => new()
    {
        Screen(PageScreenName.Limit, "plex"),
        Playback(PagePlaybackState.Playing, "plex"),
        Playback(PagePlaybackState.Error, "plex"),
        Media(1080, appId: "plex"),
        new PageBackAnswered(AppId, 9, true),
        new CommandCompleted(StartCmd),
        new CommandFailed(StartCmd, ErrorCode.Unexpected),
        new CommandFailed(ActivateCmd, ErrorCode.Unexpected),
        new AppWindowAttached(AppId, 1, 2, Adopted: false),
        new PageSessionReady(AppId),
        new PageCloseReady(AppId, 8),
        new ProcessExited("plex"),
    };

    [Theory]
    [MemberData(nameof(ForeignWhileWatching))]
    public void Foreign_facts_change_nothing_while_watching(IOrchestratorMessage foreign)
    {
        var run = ToWatching();
        var wake = run.WakeAt;

        AssertNothing(run, run.Handle(foreign));

        Assert.Equal(wake, run.WakeAt);
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080));
        AssertSent(run, Ok(8));
    }

    public static TheoryData<IOrchestratorMessage> ForeignWhileStopping => new()
    {
        new CommandCompleted(99),
        new CommandFailed(99, ErrorCode.Unexpected),
        new CommandCompleted(StartCmd),
        new CommandFailed(StartCmd, ErrorCode.Unexpected),
        new AppWindowAttached(AppId, 1, 2, Adopted: false),
        new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true)),
        new PageSessionReady(AppId),
        new ProcessExited(AppId),
        new CdpLost(AppId),
        Screen(PageScreenName.Limit),
        Playback(PagePlaybackState.Error),
        new PageBackAnswered(AppId, 11, true),
    };

    [Theory]
    [MemberData(nameof(ForeignWhileStopping))]
    public void Foreign_and_late_facts_change_nothing_while_stopping(IOrchestratorMessage late)
    {
        var run = ToNavigating();
        run.Advance(SmokeFlow.NavigateTimeout);
        AssertSent(run, ExpectedStop);

        AssertNothing(run, run.Handle(late));

        var report = run.Finish();
        Assert.Equal("navigationTimeout", report.Failure);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
        Assert.Null(report.LastScreen);
    }

    [Fact]
    public void Everything_is_ignored_after_the_report()
    {
        var run = ToNavigating();
        run.Advance(SmokeFlow.NavigateTimeout);
        run.Finish();
        run.Take();

        AssertNothing(run, run.Flow.Handle(StopDone, run.Now));
        AssertNothing(run, run.Flow.Handle(new CommandFailed(StopCmd, ErrorCode.Unexpected), run.Now));
        AssertNothing(run, run.Flow.Handle(new ProcessExited(AppId), run.Now));
        AssertNothing(run, run.Flow.Wake(run.Now + TimeSpan.FromHours(1)));
    }

    // ── Termin ────────────────────────────────────────────────────────────────

    [Fact]
    public void Early_wake_keeps_the_deadline_and_sends_nothing()
    {
        var run = ToNavigating();

        var step = run.Flow.Wake(TimeSpan.FromSeconds(1));

        Assert.Empty(step.Commands);
        Assert.Null(step.Report);
        Assert.Equal(SmokeFlow.NavigateTimeout, step.WakeAt);
    }

    [Fact]
    public void A_fact_without_a_new_deadline_leaves_it()
    {
        var run = ToWatching();

        var step = run.Handle(Media(720));

        Assert.Null(step.WakeAt);
    }

    // ── Dane raportu ──────────────────────────────────────────────────────────

    [Fact]
    public void Log_data_of_a_failed_run_on_the_watch_screen()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(720));
        run.Advance(SmokeFlow.PlaybackTimeout);

        var data = FailedAndClosed(run, "resolutionTooLow").ToLogData();

        Assert.Equal(14, data.Count);
        Assert.Equal(AppId, data["appId"]);
        Assert.Equal(false, data["passed"]);
        Assert.Equal(8, data["exitCode"]);
        Assert.Equal(new[] { "window", "hello", "profile", "play", "stop" }, Assert.IsAssignableFrom<IReadOnlyList<string>>(data["steps"]));
        Assert.Equal("resolutionTooLow", data["failure"]);
        Assert.Null(data["errorCode"]);
        Assert.Null(data["stopFailure"]);
        Assert.Equal(PlayReady, data["keySystem"]);
        Assert.Equal(720, data["maxHeight"]);
        Assert.Equal("watch", data["lastScreen"]);
        Assert.Equal("shown", data["profileGate"]);
        Assert.Null(data["maxWidth"]);
        Assert.Null(data["browserVersionExpected"]);
        Assert.Null(data["browserVersionActual"]);
    }

    [Fact]
    public void Log_data_has_the_camel_case_error_code_and_the_int_exit_code()
    {
        var run = new Run();
        run.Handle(new CommandFailed(StartCmd, ErrorCode.ProfileInUse));

        var data = run.Finish().ToLogData();

        Assert.Equal(false, data["passed"]);
        Assert.Equal(14, data["exitCode"]);
        Assert.Equal("commandFailed", data["failure"]);
        Assert.Equal("profileInUse", data["errorCode"]);
        Assert.Null(data["keySystem"]);
        Assert.Null(data["maxHeight"]);
        Assert.Null(data["lastScreen"]);
        Assert.Null(data["profileGate"]);
        Assert.Null(data["maxWidth"]);
        Assert.Null(data["browserVersionExpected"]);
        Assert.Null(data["browserVersionActual"]);
    }

    [Fact]
    public void Log_line_keeps_the_report_fields()
    {
        var report = new SmokeReport(AppId, ExitCode.Ok, ["window", "hello", "profile", "play", "quality", "pause", "back", "stop"], null, null, null, PlayReady, 1080, "browse", "shown");

        var line = JsonLinesLog.Format(DateTimeOffset.UnixEpoch, LogLevel.Info, "app", "smokeReport", report.ToLogData(), null);

        Assert.Contains("\"passed\":true", line, StringComparison.Ordinal);
        Assert.Contains("\"steps\":[\"window\",\"hello\",\"profile\",\"play\",\"quality\",\"pause\",\"back\",\"stop\"]", line, StringComparison.Ordinal);
        Assert.Contains("\"keySystem\":\"com.microsoft.playready.recommendation\"", line, StringComparison.Ordinal);
        Assert.Contains("\"maxHeight\":1080", line, StringComparison.Ordinal);
        Assert.Contains("\"lastScreen\":\"browse\"", line, StringComparison.Ordinal);
        Assert.Contains("\"profileGate\":\"shown\"", line, StringComparison.Ordinal);
    }

    private static string ProtocolName(PageScreenName name) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(name.ToString());
}
