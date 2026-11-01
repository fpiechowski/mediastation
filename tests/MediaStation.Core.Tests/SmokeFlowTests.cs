using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Smoke;

namespace MediaStation.Core.Tests;

/// <summary>Automat <c>--smoke</c> (AD-13): każdy wiersz macierzy planu, kody, dane raportu i ignorowane fakty.</summary>
public class SmokeFlowTests
{
    private const string AppId = "netflix";
    private const string Service = "netflix";
    private const long StartCmd = 1;
    private const long StopCmd = 2;

    private static readonly AppWindowAttached Attached = new(AppId, 0x1234, 4242);
    private static readonly PageHelloAccepted Hello = new(AppId, new PageHello(Service, "0.0.0", false));
    private static readonly CommandCompleted StartDone = new(StartCmd);
    private static readonly StopApp ExpectedStop = new(StopCmd, AppId);

    private static readonly AppsConfig Apps = new(
    [
        new WebApp(AppId, AppCategory.Video, "Netflix", "netflix.png", Service, BrowserKind.Edge, 9222),
        new MoonlightApp("moonlight-pc", AppCategory.Game, "PC", "pc.png", "desktop", "Desktop"),
    ]);

    private static SmokeFlow Started()
    {
        var flow = new SmokeFlow(AppId, Service);
        flow.Begin();
        return flow;
    }

    private static void AssertNothing(SmokeFlowStep step)
    {
        Assert.Null(step.Stop);
        Assert.Null(step.Report);
    }

    private static void AssertStop(SmokeFlowStep step)
    {
        Assert.Equal(ExpectedStop, step.Stop);
        Assert.Null(step.Report);
    }

    private static SmokeReport ReportOf(SmokeFlowStep step)
    {
        Assert.Null(step.Stop);
        return Assert.IsType<SmokeReport>(step.Report);
    }

    /// <summary>Okno, <c>hello</c> i potwierdzenie startu: automat wysłał stop i czeka na jego wynik.</summary>
    private static SmokeFlow ToStopping()
    {
        var flow = Started();
        AssertNothing(flow.Handle(Attached));
        AssertNothing(flow.Handle(Hello));
        AssertStop(flow.Handle(StartDone));
        return flow;
    }

    // ── Sukces ────────────────────────────────────────────────────────────────

    [Fact]
    public void Begin_starts_the_app_with_command_1()
    {
        Assert.Equal(new StartApp(StartCmd, AppId), new SmokeFlow(AppId, Service).Begin());
    }

    [Fact]
    public void Hello_and_a_confirmed_stop_pass()
    {
        var flow = ToStopping();

        AssertNothing(flow.Handle(new ProcessExited(AppId)));
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.True(report.Passed);
        Assert.Equal(AppId, report.AppId);
        Assert.Equal(ExitCode.Ok, report.ExitCode);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
        Assert.Null(report.Failure);
        Assert.Null(report.ErrorCode);
        Assert.Null(report.StopFailure);
    }

    [Fact]
    public void Start_confirmation_alone_is_not_hello()
    {
        var flow = Started();

        AssertNothing(flow.Handle(Attached));
        AssertNothing(flow.Handle(StartDone));
    }

    [Fact]
    public void Hello_before_the_start_confirmation_does_not_stop_yet()
    {
        var flow = Started();

        AssertNothing(flow.Handle(Attached));
        AssertNothing(flow.Handle(Hello));
    }

    [Fact]
    public void Both_orders_of_hello_and_start_confirmation_give_the_same_report()
    {
        var helloFirst = Started();
        AssertNothing(helloFirst.Handle(Attached));
        AssertNothing(helloFirst.Handle(Hello));
        AssertStop(helloFirst.Handle(StartDone));

        var startFirst = Started();
        AssertNothing(startFirst.Handle(Attached));
        AssertNothing(startFirst.Handle(StartDone));
        AssertStop(startFirst.Handle(Hello));

        var a = ReportOf(helloFirst.Handle(new CommandCompleted(StopCmd)));
        var b = ReportOf(startFirst.Handle(new CommandCompleted(StopCmd)));
        Assert.Equal(a.ExitCode, b.ExitCode);
        Assert.Equal(a.Steps, b.Steps);
        Assert.Equal(["window", "hello", "stop"], b.Steps);
        Assert.True(b.Passed);
    }

    [Fact]
    public void Repeated_hello_counts_as_one_step()
    {
        var flow = Started();
        AssertNothing(flow.Handle(Attached));
        AssertNothing(flow.Handle(Hello));
        AssertNothing(flow.Handle(Hello));
        AssertStop(flow.Handle(StartDone));

        Assert.Equal(["window", "hello", "stop"], ReportOf(flow.Handle(new CommandCompleted(StopCmd))).Steps);
    }

    // ── Sesja gotowa to nie hello ─────────────────────────────────────────────

    [Fact]
    public void Ready_session_without_hello_is_not_hello()
    {
        var flow = Started();
        AssertNothing(flow.Handle(Attached));
        AssertNothing(flow.Handle(StartDone));

        AssertNothing(flow.Handle(new PageSessionReady(AppId)));

        AssertStop(flow.DeadlinePassed());
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("helloTimeout", report.Failure);
        Assert.Equal(["window", "stop"], report.Steps);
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
        var flow = Started();
        AssertNothing(flow.Handle(Attached));

        AssertStop(flow.Handle(new PageHelloAccepted(AppId, hello)));
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.False(report.Passed);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal(failure, report.Failure);
        Assert.Equal(["window", "stop"], report.Steps);
    }

    [Fact]
    public void Bad_hello_after_a_good_one_still_fails_the_run()
    {
        var flow = Started();
        AssertNothing(flow.Handle(Hello));

        AssertStop(flow.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true))));

        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));
        Assert.False(report.Passed);
        Assert.Equal("webdriverDetected", report.Failure);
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

    // ── Porażka przed hello: zawsze stop ──────────────────────────────────────

    [Theory]
    [InlineData(ErrorCode.ProfileInUse)]
    [InlineData(ErrorCode.PortInUse)]
    [InlineData(ErrorCode.CdpUnavailable)]
    [InlineData(ErrorCode.Unexpected)]
    public void Start_failure_stops_and_reports_the_error_code(ErrorCode code)
    {
        var flow = Started();

        AssertStop(flow.Handle(new CommandFailed(StartCmd, code)));
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.False(report.Passed);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("commandFailed", report.Failure);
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
        var flow = Started();
        AssertNothing(flow.Handle(Attached));

        AssertStop(flow.Handle(crash));
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal(failure, report.Failure);
        Assert.Null(report.ErrorCode);
        Assert.Equal(["window", "stop"], report.Steps);
    }

    [Theory]
    [MemberData(nameof(Crashes))]
    public void Crash_after_hello_before_the_start_confirmation_fails_the_run(IOrchestratorMessage crash, string failure)
    {
        var flow = Started();
        AssertNothing(flow.Handle(Attached));
        AssertNothing(flow.Handle(Hello));

        AssertStop(flow.Handle(crash));
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal(failure, report.Failure);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
    }

    [Fact]
    public void Missing_hello_stops_and_reports_the_timeout()
    {
        var flow = Started();
        AssertNothing(flow.Handle(Attached));

        AssertStop(flow.DeadlinePassed());
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.Equal("helloTimeout", report.Failure);
        Assert.Equal(["window", "stop"], report.Steps);
    }

    [Fact]
    public void Missing_start_confirmation_after_hello_is_not_called_a_missing_hello()
    {
        var flow = Started();
        AssertNothing(flow.Handle(Attached));
        AssertNothing(flow.Handle(Hello));

        AssertStop(flow.DeadlinePassed());
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("startTimeout", report.Failure);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
    }

    [Fact]
    public void First_reason_wins()
    {
        var flow = Started();
        AssertStop(flow.Handle(new CdpLost(AppId)));

        // Spóźnione fakty stopu i przebiegu: bez drugiego stopu i bez zmiany powodu.
        AssertNothing(flow.Handle(new ProcessExited(AppId)));
        AssertNothing(flow.Handle(new PageVersionRejected(AppId, 9)));
        AssertNothing(flow.Handle(Hello));
        AssertNothing(flow.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true))));
        AssertNothing(flow.Handle(new CommandFailed(StartCmd, ErrorCode.CdpUnavailable)));
        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        Assert.Equal("cdpLost", report.Failure);
        Assert.Null(report.ErrorCode);
        Assert.Equal(["stop"], report.Steps);
    }

    // ── Porażka stopu ─────────────────────────────────────────────────────────

    [Fact]
    public void Failed_stop_after_hello_fails_the_run()
    {
        var flow = ToStopping();

        var report = ReportOf(flow.Handle(new CommandFailed(StopCmd, ErrorCode.Unexpected)));

        Assert.False(report.Passed);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Null(report.Failure);
        Assert.Equal(ErrorCode.Unexpected, report.ErrorCode);
        Assert.Equal("commandFailed", report.StopFailure);
        Assert.Equal(["window", "hello"], report.Steps);
    }

    [Fact]
    public void Stop_timeout_after_hello_fails_the_run()
    {
        var flow = ToStopping();

        var report = ReportOf(flow.DeadlinePassed());

        Assert.False(report.Passed);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Null(report.Failure);
        Assert.Equal("stopTimeout", report.StopFailure);
        Assert.Equal(["window", "hello"], report.Steps);
    }

    [Fact]
    public void Failed_stop_keeps_the_first_reason_and_its_error_code()
    {
        var flow = Started();
        AssertStop(flow.Handle(new CommandFailed(StartCmd, ErrorCode.ProfileInUse)));

        var report = ReportOf(flow.Handle(new CommandFailed(StopCmd, ErrorCode.Unexpected)));

        Assert.Equal("commandFailed", report.Failure);
        Assert.Equal(ErrorCode.ProfileInUse, report.ErrorCode);
        Assert.Equal("commandFailed", report.StopFailure);
    }

    [Fact]
    public void Stop_timeout_keeps_the_first_reason()
    {
        var flow = Started();
        AssertStop(flow.DeadlinePassed());

        var report = ReportOf(flow.DeadlinePassed());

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
        new AppWindowAttached("plex", 1, 2),
        new PageHelloAccepted("plex", new PageHello(Service, "0.0.0", false)),
        new PageHelloAccepted("plex", new PageHello(Service, "0.0.0", true)),
        new PageSessionReady("plex"),
        new PageSessionReady(AppId),
        new ProcessExited("plex"),
        new CdpLost("plex"),
        new PageVersionRejected("plex", 9),
        new PageCloseReady(AppId, StartCmd),
    };

    [Theory]
    [MemberData(nameof(ForeignWhileStarting))]
    public void Foreign_facts_change_nothing_while_starting(IOrchestratorMessage foreign)
    {
        var flow = Started();

        AssertNothing(flow.Handle(foreign));

        AssertNothing(flow.Handle(Hello));
        AssertStop(flow.Handle(StartDone));
        Assert.Equal(["hello", "stop"], ReportOf(flow.Handle(new CommandCompleted(StopCmd))).Steps);
    }

    [Fact]
    public void Hello_of_another_app_does_not_make_the_pair()
    {
        var flow = Started();
        AssertNothing(flow.Handle(StartDone));

        AssertNothing(flow.Handle(new PageHelloAccepted("plex", new PageHello(Service, "0.0.0", false))));
    }

    public static TheoryData<IOrchestratorMessage> ForeignWhileStopping => new()
    {
        new CommandCompleted(99),
        new CommandFailed(99, ErrorCode.Unexpected),
        new CommandCompleted(StartCmd),
        new CommandFailed(StartCmd, ErrorCode.Unexpected),
        new AppWindowAttached(AppId, 1, 2),
        new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true)),
        new PageSessionReady(AppId),
        new ProcessExited(AppId),
        new CdpLost(AppId),
    };

    [Theory]
    [MemberData(nameof(ForeignWhileStopping))]
    public void Foreign_and_late_facts_change_nothing_while_stopping(IOrchestratorMessage late)
    {
        var flow = ToStopping();

        AssertNothing(flow.Handle(late));

        var report = ReportOf(flow.Handle(new CommandCompleted(StopCmd)));
        Assert.True(report.Passed);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
    }

    [Fact]
    public void Everything_is_ignored_after_the_report()
    {
        var flow = ToStopping();
        ReportOf(flow.Handle(new CommandCompleted(StopCmd)));

        AssertNothing(flow.Handle(new CommandCompleted(StopCmd)));
        AssertNothing(flow.Handle(new CommandFailed(StopCmd, ErrorCode.Unexpected)));
        AssertNothing(flow.Handle(new ProcessExited(AppId)));
        AssertNothing(flow.DeadlinePassed());
    }

    // ── Dane raportu ──────────────────────────────────────────────────────────

    [Fact]
    public void Log_data_of_a_passed_run()
    {
        var flow = ToStopping();

        var data = ReportOf(flow.Handle(new CommandCompleted(StopCmd))).ToLogData();

        Assert.Equal(7, data.Count);
        Assert.Equal(AppId, data["appId"]);
        Assert.Equal(true, data["passed"]);
        Assert.Equal(0, data["exitCode"]);
        Assert.Equal(new[] { "window", "hello", "stop" }, Assert.IsAssignableFrom<IReadOnlyList<string>>(data["steps"]));
        Assert.Null(data["failure"]);
        Assert.Null(data["errorCode"]);
        Assert.Null(data["stopFailure"]);
    }

    [Fact]
    public void Log_data_has_the_camel_case_error_code_and_the_int_exit_code()
    {
        var flow = Started();
        flow.Handle(new CommandFailed(StartCmd, ErrorCode.ProfileInUse));

        var data = ReportOf(flow.Handle(new CommandCompleted(StopCmd))).ToLogData();

        Assert.Equal(false, data["passed"]);
        Assert.Equal(8, data["exitCode"]);
        Assert.Equal("commandFailed", data["failure"]);
        Assert.Equal("profileInUse", data["errorCode"]);
    }

    [Fact]
    public void Log_line_keeps_the_report_fields()
    {
        var flow = ToStopping();
        var data = ReportOf(flow.Handle(new CommandCompleted(StopCmd))).ToLogData();

        var line = JsonLinesLog.Format(DateTimeOffset.UnixEpoch, LogLevel.Info, "app", "smokeReport", data, null);

        Assert.Contains("\"passed\":true", line, StringComparison.Ordinal);
        Assert.Contains("\"steps\":[\"window\",\"hello\",\"stop\"]", line, StringComparison.Ordinal);
    }
}
