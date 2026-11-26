using MediaStation.Core.Cli;
using MediaStation.Core.Contracts;
using MediaStation.Core.Smoke;

namespace MediaStation.Core.Tests;

/// <summary>
/// The <c>--smoke</c> automaton after ticket 11.8: exit codes from the <c>ErrorCode</c> of the start, a browser version mismatch, the quality gate with width (DW-121),
/// the budget of OKs without effect (DW-208), the wait after a card click (DW-162) and the binding of answers to the <c>cmdId</c> of the OK (DW-209). Every row of the plan matrix has a test here.
/// </summary>
public partial class SmokeFlowTests
{
    private const string VersionExpected = "156.0.4314.42";
    private const string VersionActual = "157.0.1.2";

    private static PageMediaReported MediaWide(int height, int? width, string? keySystem = PlayReady) =>
        new(AppId, new PageMedia(height, keySystem, width));

    private static PageActionAnswered Answered(long cmdId, PageActionTarget target) => new(AppId, cmdId, target);

    // ── Exit codes ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(ErrorCode.CdpUnavailable, ExitCode.CdpUnavailable)]
    [InlineData(ErrorCode.PortInUse, ExitCode.PortInUse)]
    [InlineData(ErrorCode.ProfileInUse, ExitCode.ProfileInUse)]
    public void Failed_start_command_gives_its_own_exit_code_and_a_failing_stop_changes_nothing(ErrorCode code, ExitCode exitCode)
    {
        var run = new Run();
        run.Take();

        run.Handle(new CommandFailed(StartCmd, code));
        AssertSent(run, ExpectedStop);
        run.Handle(new CommandFailed(StopCmd, ErrorCode.Unexpected));

        var report = Assert.IsType<SmokeReport>(run.Report);
        Assert.Equal(exitCode, report.ExitCode);
        Assert.Equal("commandFailed", report.Failure);
        Assert.Equal("commandFailed", report.StopFailure);
        Assert.Equal(code, report.ErrorCode);
    }

    [Fact]
    public void Another_first_reason_keeps_exit_code_8_even_when_the_stop_failure_carries_a_smoke_error_code()
    {
        var run = new Run();
        run.Take();
        run.Advance(SmokeFlow.HelloTimeout);
        AssertSent(run, ExpectedStop);

        run.Handle(new CommandFailed(StopCmd, ErrorCode.PortInUse));

        var report = Assert.IsType<SmokeReport>(run.Report);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("helloTimeout", report.Failure);
        Assert.Equal(ErrorCode.PortInUse, report.ErrorCode);
    }

    [Fact]
    public void A_start_failure_after_an_earlier_first_reason_does_not_give_a_smoke_code()
    {
        var run = new Run();
        run.Take();
        run.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true)));
        AssertSent(run, ExpectedStop);

        run.Handle(new CommandFailed(StartCmd, ErrorCode.ProfileInUse));
        run.Handle(StopDone);

        var report = Assert.IsType<SmokeReport>(run.Report);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("webdriverDetected", report.Failure);
    }

    // ── Browser version ───────────────────────────────────────────────────

    [Fact]
    public void Browser_version_mismatch_fails_the_run_with_both_versions_in_the_report()
    {
        var run = new Run();
        run.Take();

        run.Handle(new BrowserVersionConfirmed(AppId, VersionExpected, VersionActual, Mismatch: true));
        var report = FailedAndStopped(run, "browserVersionMismatch");

        Assert.Equal(VersionExpected, report.BrowserVersionExpected);
        Assert.Equal(VersionActual, report.BrowserVersionActual);
        var data = report.ToLogData();
        Assert.Equal(VersionExpected, data["browserVersionExpected"]);
        Assert.Equal(VersionActual, data["browserVersionActual"]);
    }

    [Fact]
    public void Browser_version_mismatch_after_the_start_command_completed_still_wins_when_it_is_the_first_reason()
    {
        var run = ToNavigating();

        run.Handle(new BrowserVersionConfirmed(AppId, VersionExpected, VersionActual, Mismatch: true));

        FailedAndStopped(run, "browserVersionMismatch");
    }

    [Theory]
    [InlineData(null, VersionActual)]
    [InlineData(VersionExpected, null)]
    [InlineData(null, null)]
    [InlineData(VersionExpected, VersionExpected)]
    public void Unknown_or_equal_versions_are_no_failure_and_the_report_carries_them(string? expected, string? actual)
    {
        var run = new Run();
        run.Take();
        run.Handle(new BrowserVersionConfirmed(AppId, expected, actual, Mismatch: false));
        run.Handle(Attached);
        run.Handle(Hello);
        run.Handle(StartDone);
        AssertSent(run, new ActivateWindow(ActivateCmd, Hwnd));
        Assert.Null(run.Report);

        run.Advance(SmokeFlow.NavigateTimeout);
        var report = FailedAndStopped(run, "navigationTimeout");

        Assert.Equal(expected, report.BrowserVersionExpected);
        Assert.Equal(actual, report.BrowserVersionActual);
    }

    [Fact]
    public void An_earlier_failure_wins_over_a_version_mismatch_that_comes_later()
    {
        var run = new Run();
        run.Take();
        run.Handle(new PageHelloAccepted(AppId, new PageHello(Service, "0.0.0", true)));
        AssertSent(run, ExpectedStop);

        var step = run.Handle(new BrowserVersionConfirmed(AppId, VersionExpected, VersionActual, Mismatch: true));
        AssertNothing(run, step);
        run.Handle(StopDone);

        var report = Assert.IsType<SmokeReport>(run.Report);
        Assert.Equal("webdriverDetected", report.Failure);
        Assert.Equal(VersionActual, report.BrowserVersionActual);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
    }

    [Fact]
    public void A_version_fact_that_comes_while_the_run_closes_is_recorded_and_changes_neither_the_failure_nor_the_code()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Advance(SmokeFlow.PlaybackTimeout);
        AssertSent(run, new SendPagePrepareClose(8, AppId, AppFailed: false, AdoptionPending: false));

        AssertNothing(run, run.Handle(new BrowserVersionConfirmed(AppId, VersionExpected, VersionActual, Mismatch: true)));
        run.Handle(new PageCloseReady(AppId, 8));
        var report = FailedAndStopped(run, "resolutionTooLow");

        Assert.Equal(VersionExpected, report.BrowserVersionExpected);
        Assert.Equal(VersionActual, report.BrowserVersionActual);
    }

    [Fact]
    public void A_version_fact_of_another_app_is_ignored()
    {
        var run = new Run();
        run.Take();

        var step = run.Handle(new BrowserVersionConfirmed("other", VersionExpected, VersionActual, Mismatch: true));

        AssertNothing(run, step);
        Assert.Null(run.Report);
    }

    // ── Quality gate and width (DW-121) ───────────────────────────────────

    [Theory]
    [InlineData(800, 1920)]
    [InlineData(1080, 1920)]
    [InlineData(1080, 1280)]
    [InlineData(1080, null)]
    [InlineData(2160, 3840)]
    public void Quality_passes_by_full_height_or_full_width(int height, int? width)
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));

        run.Handle(MediaWide(height, width));

        AssertSent(run, Ok(8));
    }

    [Theory]
    [InlineData(534, 1280)]
    [InlineData(720, 1280)]
    [InlineData(1079, 1919)]
    [InlineData(800, null)]
    [InlineData(800, 0)]
    public void Quality_fails_below_both_thresholds_and_for_an_old_page_runtime_without_width(int height, int? width)
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(MediaWide(height, width));
        AssertSent(run);

        run.Advance(SmokeFlow.PlaybackTimeout);

        var report = FailedAndClosed(run, "resolutionTooLow");
        Assert.Equal(width, report.MaxWidth);
        Assert.DoesNotContain("quality", report.Steps);
    }

    [Fact]
    public void A_panorama_passes_quality_and_the_report_carries_the_largest_width()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(MediaWide(534, 1280));
        run.Handle(MediaWide(800, 1920));
        AssertSent(run, Ok(8));

        // The pause never comes: the report of the failure after the `quality` step carries the largest width.
        run.Advance(SmokeFlow.PauseTimeout);
        run.Advance(SmokeFlow.PauseTimeout);
        run.Take();
        run.Advance(SmokeFlow.PauseTimeout);
        var report = FailedAndClosed(run, "pauseTimeout");

        Assert.Contains("quality", report.Steps);
        Assert.Equal(800, report.MaxHeight);
        Assert.Equal(1920, report.MaxWidth);
        Assert.Equal(1920, report.ToLogData()["maxWidth"]);
    }

    [Fact]
    public void A_drop_from_full_width_to_a_low_picture_is_too_low_by_the_last_fact()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(MediaWide(800, 1920, keySystem: null));
        run.Handle(MediaWide(534, 1280));
        AssertSent(run);

        run.Advance(SmokeFlow.PlaybackTimeout);

        var report = FailedAndClosed(run, "resolutionTooLow");
        Assert.Equal(1920, report.MaxWidth);
    }

    [Fact]
    public void Full_width_without_a_key_system_fails_as_key_system_unknown()
    {
        var run = ToWatching();
        run.Handle(Playback(PagePlaybackState.Playing));
        run.Handle(MediaWide(800, 1920, keySystem: null));
        AssertSent(run);

        run.Advance(SmokeFlow.PlaybackTimeout);

        FailedAndClosed(run, "keySystemUnknown");
    }

    // ── Answers to OKs (DW-208, DW-162, DW-209) ─────────────────────────────

    [Fact]
    public void Ok_with_result_none_on_browse_does_not_count_to_the_screen_budget()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));

        // Ten OKs (30 s) with a budget of 6: each is answered `none`, so none uses the budget.
        for (var i = 0; i < 10; i++)
        {
            run.Advance(SmokeFlow.ActionInterval);
            AssertSent(run, Ok(4 + i));
            run.Handle(Answered(4 + i, PageActionTarget.None));
        }

        Assert.Null(run.Report);
        Assert.DoesNotContain(run.Sent, command => command is StopApp);
    }

    [Fact]
    public void Ok_without_an_answer_still_counts_and_the_seventh_tick_is_navigation_stuck()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        for (var i = 0; i < SmokeFlow.MaxOksPerScreen; i++)
        {
            run.Advance(SmokeFlow.ActionInterval);
            AssertSent(run, Ok(4 + i));
        }

        run.Advance(SmokeFlow.ActionInterval);

        FailedAndStopped(run, "navigationStuck");
    }

    [Fact]
    public void A_ring_answer_on_browse_counts_to_the_budget()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        for (var i = 0; i < SmokeFlow.MaxOksPerScreen; i++)
        {
            run.Advance(SmokeFlow.ActionInterval);
            AssertSent(run, Ok(4 + i));
            run.Handle(Answered(4 + i, PageActionTarget.Ring));
        }

        run.Advance(SmokeFlow.ActionInterval);

        FailedAndStopped(run, "navigationStuck");
    }

    [Fact]
    public void A_none_answer_on_a_screen_other_than_browse_does_not_give_the_budget_back()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Modal));
        for (var i = 0; i < SmokeFlow.MaxOksPerScreen; i++)
        {
            run.Advance(SmokeFlow.ActionInterval);
            AssertSent(run, Ok(4 + i));
            run.Handle(Answered(4 + i, PageActionTarget.None));
        }

        run.Advance(SmokeFlow.ActionInterval);

        FailedAndStopped(run, "navigationStuck");
    }

    [Fact]
    public void The_same_none_answer_twice_gives_the_budget_back_once()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4), Ok(5));

        run.Handle(Answered(4, PageActionTarget.None));
        run.Handle(Answered(4, PageActionTarget.None));

        // The counter stays at 1; the next five OKs make 6, and the next tick is `navigationStuck`.
        for (var i = 0; i < 5; i++)
        {
            run.Advance(SmokeFlow.ActionInterval);
            AssertSent(run, Ok(6 + i));
        }

        run.Advance(SmokeFlow.ActionInterval);

        FailedAndStopped(run, "navigationStuck");
    }

    [Fact]
    public void A_card_answer_holds_the_next_ok_of_the_visit_for_the_card_open_wait()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));

        var step = run.Handle(Answered(4, PageActionTarget.Card));

        Assert.Empty(step.Commands);
        Assert.Equal(run.Now + SmokeFlow.CardOpenWait, run.WakeAt);
        run.Advance(SmokeFlow.CardOpenWait - Ms);
        AssertSent(run);
        run.Advance(Ms);
        AssertSent(run, Ok(5));

        // After the wait the OKs go as today: every 3 s.
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(6));
    }

    [Fact]
    public void A_card_answer_two_seconds_after_the_ok_holds_the_wait_from_the_answer_not_from_the_ok()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));

        run.Advance(TimeSpan.FromSeconds(2));
        run.Handle(Answered(4, PageActionTarget.Card));

        Assert.Equal(run.Now + SmokeFlow.CardOpenWait, run.WakeAt);
    }

    [Fact]
    public void A_card_answer_not_on_browse_does_not_hold_anything()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Modal));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));

        run.Handle(Answered(4, PageActionTarget.Card));
        run.Advance(SmokeFlow.ActionInterval);

        AssertSent(run, Ok(5));
    }

    [Fact]
    public void A_late_answer_of_an_earlier_visit_changes_nothing()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4), Ok(5));
        run.Handle(Screen(PageScreenName.Modal));

        // The answers to the OKs of `browse` come when the screen is `modal`: they do not give the budget of `modal` back.
        run.Handle(Answered(4, PageActionTarget.None));
        run.Handle(Answered(5, PageActionTarget.None));
        for (var i = 0; i < SmokeFlow.MaxOksPerScreen; i++)
        {
            run.Advance(SmokeFlow.ActionInterval);
            AssertSent(run, Ok(6 + i));
        }

        run.Advance(SmokeFlow.ActionInterval);

        FailedAndStopped(run, "navigationStuck");
    }

    [Fact]
    public void A_late_card_answer_of_an_earlier_visit_does_not_hold_the_next_visit_of_the_same_screen()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));
        run.Handle(Screen(PageScreenName.Modal));
        run.Handle(Screen(PageScreenName.Browse));

        var step = run.Handle(Answered(4, PageActionTarget.Card));

        AssertNothing(run, step);
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(5));
    }

    [Fact]
    public void An_answer_with_an_unknown_cmd_id_or_from_another_app_or_phase_changes_nothing()
    {
        var run = ToNavigating();
        run.Handle(Screen(PageScreenName.Browse));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(4));

        AssertNothing(run, run.Handle(Answered(99, PageActionTarget.Card)));
        AssertNothing(run, run.Handle(new PageActionAnswered("other", 4, PageActionTarget.Card)));
        run.Advance(SmokeFlow.ActionInterval);
        AssertSent(run, Ok(5));

        var watching = ToWatching();
        AssertNothing(watching, watching.Handle(Answered(7, PageActionTarget.None)));
    }
}
