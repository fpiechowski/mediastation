using MediaStation.Core.Cli;
using MediaStation.Core.Contracts;
using MediaStation.Core.Smoke;

namespace MediaStation.Core.Tests;

/// <summary>
/// Automat <c>--smoke</c> a bramka profilu (story 7.23, decyzja użytkownika 2026-11-05): Netflix czasem ją pomija, a na żywo nic jej nie przywraca
/// (17 startów na UM760). Przebieg bez bramki idzie tak samo i zalicza bez kroku <c>profile</c>, na jednej przeglądarce; raport mówi o tym polem
/// <c>profileGate</c> (<c>shown</c>, <c>skipped</c> albo <c>null</c>). Każdy wiersz macierzy planu ma tu swój test.
/// </summary>
public partial class SmokeFlowTests
{
    private static readonly string[] StepsWithoutGate = ["window", "hello", "play", "quality", "pause", "back", "stop"];

    private static readonly string[] StepsWithGate = ["window", "hello", "profile", "play", "quality", "pause", "back", "stop"];

    /// <summary>Bez bramki: <c>browse</c> (OK 4, OK 5), <c>modal</c> (OK 6) i <c>watch</c> bez kroku <c>profile</c>.</summary>
    private static Run ToWatchingWithoutGate()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4), Ok(5));
        run.Handle(Screen(PageScreenName.Modal));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(6));
        run.Handle(Screen(PageScreenName.Watch));
        AssertSent(run);
        Assert.Equal(run.Now + SmokeFlow.PlaybackTimeout, run.WakeAt);
        return run;
    }

    /// <summary>Gra w 1080 (OK pauzy 7), pauza i Back 8 na <c>watch</c>.</summary>
    private static Run ToBackingWithoutGate()
    {
        var run = ToWatchingWithoutGate();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080));
        AssertSent(run, Ok(7));
        run.Handle(Playback(PagePlaybackState.Paused));
        AssertSent(run, new SendPageBack(8, AppId, AdoptionPending: false));
        return run;
    }

    /// <summary>
    /// Back <paramref name="backCmdId"/> na <c>watch</c> obsłużony, następny Back na <c>browse</c> z <c>handled:false</c>: dokładnie jeden stop
    /// (<c>cmdId</c> 2), bez <c>prepareClose</c>, a po nim nic więcej, także po długim czasie.
    /// </summary>
    private static SmokeReport BackOutAndPass(Run run, long backCmdId)
    {
        run.Handle(new PageBackAnswered(AppId, backCmdId, Handled: true));
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.BackSettle);
        AssertSent(run, new SendPageBack(backCmdId + 1, AppId, AdoptionPending: false));

        run.Handle(new PageBackAnswered(AppId, backCmdId + 1, Handled: false));

        AssertSent(run, ExpectedStop);
        Assert.Equal(run.Now + StopTimeout, run.WakeAt);
        var report = run.Finish();
        run.Advance(TimeSpan.FromMinutes(10));
        AssertSent(run);

        Assert.True(report.Passed);
        Assert.Equal(ExitCode.Ok, report.ExitCode);
        Assert.Null(report.Failure);
        Assert.Equal([new StartApp(StartCmd, AppId)], run.Sent.OfType<StartApp>());
        Assert.Equal([ExpectedStop], run.Sent.OfType<StopApp>());
        Assert.Equal([new ActivateWindow(ActivateCmd, Hwnd)], run.Sent.OfType<ActivateWindow>());
        Assert.DoesNotContain(run.Sent, command => command is SendPagePrepareClose);
        var ids = run.Sent.Select(command => command.CmdId).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        return report;
    }

    private static void AssertGate(SmokeReport report, string? expected)
    {
        Assert.Equal(expected, report.ProfileGate);
        Assert.Equal(expected, report.ToLogData()["profileGate"]);
    }

    // ── Z bramką ──────────────────────────────────────────────────────────────

    [Fact]
    public void Run_with_the_gate_passes_with_the_profile_step_and_the_gate_shown()
    {
        var report = BackOutAndPass(ToBacking(), 9);

        Assert.Equal(StepsWithGate, report.Steps);
        AssertGate(report, "shown");
    }

    // ── Bez bramki ────────────────────────────────────────────────────────────

    [Fact]
    public void Run_without_the_gate_plays_pauses_backs_out_and_passes_without_the_profile_step()
    {
        var run = ToBackingWithoutGate();

        var report = BackOutAndPass(run, 8);

        Assert.Equal(StepsWithoutGate, report.Steps);
        AssertGate(report, "skipped");
        Assert.Equal(PlayReady, report.KeySystem);
        Assert.Equal(1080, report.MaxHeight);
        Assert.Equal("browse", report.LastScreen);
        Assert.Equal([4L, 5L, 6L, 7L], run.Sent.OfType<SendPageAction>().Select(action => action.CmdId));
    }

    [Theory]
    [InlineData(PageScreenName.Browse)]
    [InlineData(PageScreenName.Modal)]
    [InlineData(PageScreenName.Title)]
    public void Ok_tick_on_a_screen_past_the_gate_without_a_gate_ok_marks_the_gate_skipped(PageScreenName name)
    {
        var run = ToNavigating();
        run.Handle(Screen(name));
        run.Advance(SmokeFlow.ActionInterval - Ms);
        AssertSent(run);

        run.Advance(Ms);
        AssertSent(run, Ok(4));
        Assert.Equal(run.Now + SmokeFlow.ActionInterval, run.WakeAt);
        run.Handle(new ProcessExited(AppId));

        var report = FailedAndStopped(run, "processExited");
        AssertGate(report, "skipped");
        Assert.Equal(["window", "hello", "stop"], report.Steps);
    }

    [Fact]
    public void Screen_past_the_gate_before_its_ok_tick_is_not_yet_a_skipped_gate()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval - Ms);

        run.Handle(new ProcessExited(AppId));

        AssertGate(FailedAndStopped(run, "processExited"), null);
    }

    // ── `watch` bez bramki ────────────────────────────────────────────────────

    [Fact]
    public void Watch_as_the_first_navigation_screen_plays_and_marks_the_gate_skipped()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Watch));
        AssertSent(run);
        Assert.Equal(run.Now + SmokeFlow.PlaybackTimeout, run.WakeAt);

        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080));
        AssertSent(run, Ok(4));
        run.Handle(Playback(PagePlaybackState.Paused));
        AssertSent(run, new SendPageBack(5, AppId, AdoptionPending: false));
        var report = BackOutAndPass(run, 5);

        Assert.Equal(StepsWithoutGate, report.Steps);
        AssertGate(report, "skipped");
    }

    [Fact]
    public void Watch_reported_before_the_start_confirmation_counts_on_entry_and_marks_the_gate_skipped()
    {
        var run = new Run();
        run.Handle(Hello);
        run.Handle(Screen(PageScreenName.Watch));
        run.Take();

        run.Handle(StartDone);
        run.Handle(new CdpLost(AppId));

        AssertGate(FailedAndStopped(run, "cdpLost"), "skipped");
    }

    // ── Bramka później i przejściowe `browse` ─────────────────────────────────

    [Fact]
    public void Gate_after_a_skipped_one_counts_as_shown_with_the_profile_step()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(5));
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(6));
        run.Handle(Screen(PageScreenName.Watch));
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080));
        AssertSent(run, Ok(7));
        run.Handle(Playback(PagePlaybackState.Paused));
        AssertSent(run, new SendPageBack(8, AppId, AdoptionPending: false));

        var report = BackOutAndPass(run, 8);

        Assert.Equal(StepsWithGate, report.Steps);
        AssertGate(report, "shown");
    }

    [Fact]
    public void Transient_browse_before_the_gate_gets_no_ok_and_the_gate_is_shown()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval - Ms);

        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));
        run.Handle(Screen(PageScreenName.Browse));
        run.Handle(new ProcessExited(AppId));

        var report = FailedAndStopped(run, "processExited");
        Assert.Equal(["window", "hello", "profile", "stop"], report.Steps);
        AssertGate(report, "shown");
    }

    [Fact]
    public void Leaving_the_gate_without_an_ok_is_not_the_profile_step_and_the_run_passes_skipped()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Profiles));
        run.Advance(SmokeFlow.ActionInterval - Ms);
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval - Ms);
        AssertSent(run);
        run.Advance(Ms);
        AssertSent(run, Ok(4));

        run.Handle(Screen(PageScreenName.Watch));
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080));
        AssertSent(run, Ok(5));
        run.Handle(Playback(PagePlaybackState.Paused));
        AssertSent(run, new SendPageBack(6, AppId, AdoptionPending: false));
        var report = BackOutAndPass(run, 6);

        Assert.Equal(StepsWithoutGate, report.Steps);
        AssertGate(report, "skipped");
    }

    // ── Porażka bez bramki ────────────────────────────────────────────────────

    [Fact]
    public void Low_resolution_without_the_gate_closes_the_watch_page_and_fails_skipped()
    {
        var run = ToWatchingWithoutGate();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(720));

        run.Advance(SmokeFlow.PlaybackTimeout);

        var report = FailedAndClosed(run, "resolutionTooLow");
        AssertGate(report, "skipped");
        Assert.Equal("watch", report.LastScreen);
        Assert.Single(run.Sent.OfType<StartApp>());
        Assert.Equal([ExpectedStop], run.Sent.OfType<StopApp>());
    }

    [Fact]
    public void Pause_timeout_without_the_gate_closes_the_watch_page_and_fails_skipped()
    {
        var run = ToWatchingWithoutGate();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(Media(1080));
        AssertSent(run, Ok(7));

        run.Advance(SmokeFlow.PauseAttempts * SmokeFlow.PauseTimeout);
        AssertSent(run, Ok(8), Ok(9), new SendPagePrepareClose(10, AppId, AppFailed: false, AdoptionPending: false));
        run.Handle(new PageCloseReady(AppId, 10));

        var report = FailedAndStopped(run, "pauseTimeout");
        AssertGate(report, "skipped");
        Assert.Single(run.Sent.OfType<StartApp>());
    }

    [Fact]
    public void Broken_back_rule_without_the_gate_closes_the_watch_page_and_fails_skipped()
    {
        var run = ToBackingWithoutGate();

        run.Handle(new PageBackAnswered(AppId, 8, Handled: false));

        var report = FailedAndClosed(run, "backRuleViolated");
        AssertGate(report, "skipped");
        Assert.Single(run.Sent.OfType<StartApp>());
    }

    [Fact]
    public void Broken_back_rule_on_browse_without_the_gate_stops_without_prepare_close()
    {
        var run = ToBackingWithoutGate();
        run.Handle(new PageBackAnswered(AppId, 8, Handled: true));
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.BackSettle);
        AssertSent(run, new SendPageBack(9, AppId, AdoptionPending: false));

        run.Handle(new PageBackAnswered(AppId, 9, Handled: true));

        var report = FailedAndStopped(run, "backRuleViolated");
        AssertGate(report, "skipped");
        Assert.Equal("browse", report.LastScreen);
        Assert.DoesNotContain(run.Sent, command => command is SendPagePrepareClose);
    }

    [Fact]
    public void Browse_that_stays_after_six_oks_without_the_gate_is_stuck()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(6 * SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4), Ok(5), Ok(6), Ok(7), Ok(8), Ok(9));

        run.Advance(SmokeFlow.ActionInterval);

        var report = FailedAndStopped(run, "navigationStuck");
        AssertGate(report, "skipped");
        Assert.DoesNotContain(run.Sent, command => command is SendPagePrepareClose);
    }

    [Fact]
    public void First_failure_reason_wins_without_the_gate()
    {
        var run = ToWatchingWithoutGate();
        run.Handle(Playback(PagePlaybackState.Error));
        run.Take();

        AssertNothing(run, run.Handle(Playback(PagePlaybackState.Error)));
        AssertNothing(run, run.Handle(Screen(PageScreenName.Limit)));
        run.Handle(new PageCloseReady(AppId, 7));

        AssertGate(FailedAndStopped(run, "playbackError"), "skipped");
    }

    // ── Przed nawigacją i brak sesji ──────────────────────────────────────────

    [Fact]
    public void Run_that_ends_before_the_navigation_has_no_gate_value()
    {
        var helloTimeout = new Run();
        helloTimeout.Take();
        helloTimeout.Advance(SmokeFlow.HelloTimeout);
        AssertGate(FailedAndStopped(helloTimeout, "helloTimeout"), null);

        var startFailed = new Run();
        startFailed.Take();
        startFailed.Handle(new CommandFailed(StartCmd, ErrorCode.ProfileInUse));
        AssertGate(FailedAndStopped(startFailed, "commandFailed", ExitCode.ProfileInUse), null);

        var webdriver = new Run();
        webdriver.Take();
        webdriver.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true)));
        AssertGate(FailedAndStopped(webdriver, "webdriverDetected"), null);
    }

    [Fact]
    public void Error_screen_after_hello_without_a_session_has_no_gate_value()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Error));

        run.Advance(SmokeFlow.NavigateTimeout);

        var report = FailedAndStopped(run, "errorScreen");
        AssertGate(report, null);
        Assert.Equal("error", report.LastScreen);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
    }

    [Fact]
    public void Rejected_reports_have_no_gate_value()
    {
        Assert.Null(SmokeFlow.Reject(Apps, "disney")!.ProfileGate);
        Assert.Null(SmokeFlow.ConfigInvalid(AppId).ProfileGate);
        Assert.Null(SmokeFlow.Unexpected(AppId).ToLogData()["profileGate"]);
    }

    // ── `media` bez klatki ────────────────────────────────────────────────────

    [Fact]
    public void Media_without_a_frame_and_a_player_error_without_the_gate_report_the_key_system()
    {
        var run = ToWatchingWithoutGate();
        run.Handle(Media(0));

        run.Handle(Playback(PagePlaybackState.Error));

        var report = FailedAndClosed(run, "playbackError");
        Assert.Equal(PlayReady, report.KeySystem);
        Assert.Equal(0, report.MaxHeight);
        AssertGate(report, "skipped");
    }

    [Fact]
    public void Key_system_that_comes_after_the_failure_without_the_gate_still_reaches_the_report()
    {
        var run = ToWatchingWithoutGate();
        run.Handle(Media(0, keySystem: null));
        run.Handle(Playback(PagePlaybackState.Error));
        AssertSent(run, new SendPagePrepareClose(7, AppId, AppFailed: false, AdoptionPending: false));

        AssertNothing(run, run.Handle(Media(0)));
        run.Handle(new PageCloseReady(AppId, 7));

        var report = FailedAndStopped(run, "playbackError");
        Assert.Equal(PlayReady, report.KeySystem);
        AssertGate(report, "skipped");
    }
}
