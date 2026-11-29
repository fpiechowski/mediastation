using System.ComponentModel;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>
/// The start and the observation of the new supervisor in <see cref="SupervisorRun"/> (AD-17, ticket 14.2, DW-356, DW-357): the proof of life by the readiness event,
/// the failure that undoes the handoff, the refused breakaway and the transient failure of a rollback. The clock is a fake one, so the limit of 30 s costs no time.
/// </summary>
public partial class SupervisorRunTests
{
    private static string[] HandoffEntries(RecordingLog log) =>
        log.Messages().SkipWhile(msg => msg != "superviseHandoffRequested").ToArray();

    [Fact]
    public async Task A_new_supervisor_whose_event_appears_after_five_seconds_is_a_success_and_is_not_killed()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ReadyWhen = check => check > 20 };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await time.AdvancePollsAsync(20);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var next = Assert.Single(handoff.Supervisors);
        Assert.Equal(0, next.Kills);
        Assert.True(next.Disposed);
        Assert.Equal(21, handoff.ReadyChecks);
        Assert.Equal(["superviseHandoffRequested", "superviseTaskRepointed", "superviseHandoff"], HandoffEntries(log));
        Assert.Equal(3, handoff.Calls.Count);
        Assert.Single(launcher.Starts);
    }

    [Fact]
    public async Task A_new_supervisor_that_is_still_alive_and_has_its_event_ends_the_handoff_at_the_first_look_without_a_timer()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        var time = new CountingTimeProvider();
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion)), log, time, CancellationToken.None, handoff: handoff);

        Assert.Equal(0, code);
        Assert.Equal(1, handoff.ReadyChecks);
        Assert.Equal(0, time.PollTimersCreated);
        Assert.Equal(true, log.Entries.Single(entry => entry.Msg == "superviseHandoff").Data!["breakaway"]);
    }

    [Fact]
    public async Task The_event_counts_before_the_end_of_the_process()
    {
        // A new supervisor that proved it lives and then ended is still a success: the event is looked at first (AD-17).
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ExitedAtStart = 0 };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion)), log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff);

        Assert.Equal(0, code);
        Assert.DoesNotContain("superviseHandoffFailed", log.Messages());
    }

    [Theory]
    [InlineData(10)]
    [InlineData(0)]
    public async Task A_new_supervisor_that_ends_before_its_event_undoes_the_handoff_and_the_current_version_starts_again_after_the_backoff(int newCode)
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ExitedAtStart = newCode, ReadyWhen = _ => false };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(2, launcher.Starts.Count);
        Assert.Equal(
            [
                "read 5000",
                @"repoint MediaStation-Test|C:\install\1.2.4\MediaStation.exe|--supervise|C:\install\1.2.4",
                @"start C:\install\1.2.4\MediaStation.exe|C:\install\1.2.4|--supervise --rollback-to 1.2.3",
                @"repoint MediaStation-Test|C:\install\1.2.3\MediaStation.exe|--supervise|C:\install\1.2.3",
            ],
            handoff.Calls);
        Assert.Equal(
            ["superviseHandoffRequested", "superviseTaskRepointed", "superviseTaskRepointed", "superviseHandoffFailed", "supervisorChildExited"],
            HandoffEntries(log).Take(5));
        var failed = log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed");
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal("newSupervisorExited", failed.Data!["reason"]);
        Assert.Equal(newCode, failed.Data["exitCode"]);
        Assert.Equal(777, failed.Data["supervisorPid"]);
        Assert.Equal("1.2.4", failed.Data["version"]);
        Assert.Equal(100, failed.Data["pid"]);
        Assert.Equal((int)ExitCode.ApplyVersion, log.Entries.Single(entry => entry.Msg == "supervisorChildExited").Data!["exitCode"]);
        Assert.DoesNotContain("superviseHandoff", log.Messages());
        var next = Assert.Single(handoff.Supervisors);
        Assert.Equal(0, next.Kills);
        Assert.True(next.Disposed);
    }

    [Fact]
    public async Task A_new_supervisor_without_an_event_is_killed_only_at_thirty_seconds_and_the_handoff_is_undone()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ReadyWhen = _ => false };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await time.AdvancePollsAsync(119);
        await WaitUntil(() => time.PollTimersCreated >= 120);

        var next = Assert.Single(handoff.Supervisors);
        Assert.Equal(0, next.Kills);
        Assert.DoesNotContain("superviseHandoffFailed", log.Messages());

        await time.AdvancePollsAsync(1);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(1, next.Kills);
        Assert.True(next.Disposed);
        var failed = log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed");
        Assert.Equal("newSupervisorTimeout", failed.Data!["reason"]);
        Assert.Equal(777, failed.Data["supervisorPid"]);
        Assert.False(failed.Data.ContainsKey("exitCode"));
        Assert.Equal(@"repoint MediaStation-Test|C:\install\1.2.3\MediaStation.exe|--supervise|C:\install\1.2.3", handoff.Calls[^1]);
        Assert.Equal(2, launcher.Starts.Count);
        Assert.DoesNotContain("superviseHandoff", log.Messages());
    }

    [Fact]
    public async Task A_kill_that_fails_is_a_warning_and_the_handoff_is_undone_all_the_same()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ReadyWhen = _ => false, KillError = new InvalidOperationException("gone") };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await time.AdvancePollsAsync(120);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var warning = log.Entries.Single(entry => entry.Msg == "superviseNewSupervisorKillFailed");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(777, warning.Data!["supervisorPid"]);
        Assert.Equal("newSupervisorTimeout", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
    }

    [Fact]
    public async Task A_task_that_cannot_be_put_back_after_a_new_supervisor_died_is_logged_and_the_current_version_goes_on()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ExitedAtStart = 10, ReadyWhen = _ => false };
        handoff.RepointErrors.Enqueue(null);
        handoff.RepointErrors.Enqueue(new InvalidOperationException("restore failed"));
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(LogLevel.Error, log.Entries.Single(entry => entry.Msg == "superviseTaskRestoreFailed").Level);
        Assert.Equal("newSupervisorExited", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
    }

    [Fact]
    public async Task A_refused_breakaway_is_logged_the_handoff_waits_for_the_new_supervisor_and_ends_with_its_code()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), BreakawayRefused = true };
        var launcher = new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion));
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff);
        await WaitUntil(() => log.Messages().Contains("superviseHandoffWaiting"));

        Assert.False(run.IsCompleted);
        Assert.Equal(
            [
                "superviseHandoffRequested",
                "superviseTaskRepointed",
                "superviseBreakawayRefused",
                "superviseHandoff",
                "superviseHandoffWaiting",
            ],
            HandoffEntries(log));
        var refused = log.Entries.Single(entry => entry.Msg == "superviseBreakawayRefused");
        Assert.Equal(LogLevel.Warn, refused.Level);
        Assert.Equal(5, refused.Data!["win32Error"]);
        Assert.Equal(false, log.Entries.Single(entry => entry.Msg == "superviseHandoff").Data!["breakaway"]);
        Assert.Equal(777, log.Entries.Single(entry => entry.Msg == "superviseHandoffWaiting").Data!["supervisorPid"]);

        handoff.Supervisors[0].ExitWith(42);

        Assert.Equal(42, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.True(handoff.Supervisors[0].Disposed);
        Assert.Equal(0, handoff.Supervisors[0].Kills);
    }

    [Fact]
    public async Task A_wait_for_the_new_supervisor_that_fails_is_logged_and_ends_the_run_with_one()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), BreakawayRefused = true, WaitError = new InvalidOperationException("handle is gone") };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion)), log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff);

        Assert.Equal(1, code);
        var failed = log.Entries.Single(entry => entry.Msg == "superviseHandoffWaitFailed");
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal(777, failed.Data!["supervisorPid"]);
    }

    [Fact]
    public async Task Cancelling_during_the_observation_ends_the_run_and_releases_the_new_supervisor()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ReadyWhen = _ => false };
        var time = new CountingTimeProvider();
        var log = new RecordingLog();
        using var cts = new CancellationTokenSource();

        var run = Run(new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion)), log, time, cts.Token, handoff: handoff);
        await WaitUntil(() => time.PollTimersCreated >= 1);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.True(Assert.Single(handoff.Supervisors).Disposed);
        Assert.Equal(0, handoff.Supervisors[0].Kills);
    }

    [Fact]
    public async Task Cancelling_while_the_run_waits_for_a_new_supervisor_that_stayed_in_the_job_ends_it_by_the_cancellation_and_not_as_a_failed_wait()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), BreakawayRefused = true };
        var log = new RecordingLog();
        using var cts = new CancellationTokenSource();

        var run = Run(new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion)), log, new CountingTimeProvider(), cts.Token, handoff: handoff);
        await WaitUntil(() => log.Messages().Contains("superviseHandoffWaiting"));
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.DoesNotContain("superviseHandoffWaitFailed", log.Messages());
        Assert.True(Assert.Single(handoff.Supervisors).Disposed);
    }

    [Fact]
    public async Task A_rollback_with_a_refused_breakaway_waits_for_the_new_supervisor_and_ends_with_its_code()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff { BreakawayRefused = true };
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, handoff, new FakeRejected());
        await WaitUntil(() => log.Messages().Contains("superviseHandoffWaiting"));

        Assert.False(run.IsCompleted);
        var done = log.Entries.Single(entry => entry.Msg == "superviseRolledBack");
        Assert.Equal(false, done.Data!["breakaway"]);
        Assert.Equal(5, log.Entries.Single(entry => entry.Msg == "superviseBreakawayRefused").Data!["win32Error"]);

        handoff.Supervisors[0].ExitWith(7);

        Assert.Equal(7, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("taskRepointFailed")]
    [InlineData("startFailed")]
    [InlineData("newSupervisorExited")]
    [InlineData("newSupervisorTimeout")]
    public async Task A_rollback_that_fails_for_a_transient_reason_keeps_the_probation_and_the_next_failed_start_rolls_back_again(string reason)
    {
        var handoff = reason switch
        {
            "startFailed" => new FakeHandoff { StartError = new Win32Exception("no exe") },
            "newSupervisorExited" => new FakeHandoff { ExitedAtStart = 10, ReadyWhen = _ => false },
            "newSupervisorTimeout" => new FakeHandoff { ReadyWhen = _ => false },
            _ => new FakeHandoff(),
        };
        if (reason == "taskRepointFailed")
        {
            handoff.RepointErrors.Enqueue(new InvalidOperationException("task is gone"));
            handoff.RepointErrors.Enqueue(new InvalidOperationException("task is gone"));
        }

        var timeout = reason == "newSupervisorTimeout";
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();
        using var cts = new CancellationTokenSource();

        var run = Run(launcher, log, time, cts.Token, handoff: handoff, rollbackTo: Previous, rejected: new FakeRejected());
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 3);
        if (timeout)
        {
            await time.AdvancePollsAsync(120);
        }

        await AdvanceThroughFailure(time, log, launcher, failures: 3, expectedStarts: 4);
        if (timeout)
        {
            await time.AdvancePollsAsync(120);
        }

        await WaitUntil(() => log.Messages().Count(msg => msg == "superviseRollbackFailed") == 2);
        await WaitUntil(() => log.Messages().Count(msg => msg == "supervisorChildExited") == 4);

        var failures = log.Entries.Where(entry => entry.Msg == "superviseRollbackFailed").ToArray();
        Assert.All(failures, entry => Assert.Equal(reason, entry.Data!["reason"]));
        Assert.All(failures, entry => Assert.Equal(Previous, entry.Data!["version"]));
        Assert.Equal([3, 3], log.Entries.Where(entry => entry.Msg == "superviseRollback").Select(entry => entry.Data!["failedStarts"]));
        Assert.DoesNotContain("superviseRolledBack", log.Messages());
        Assert.DoesNotContain("superviseProbationEnded", log.Messages());
        Assert.Equal([1, 2, 3, 4], log.Entries.Where(entry => entry.Msg == "supervisorChildExited").Select(entry => entry.Data!["attempt"]));
        if (reason == "newSupervisorExited")
        {
            Assert.All(failures, entry => Assert.Equal(10, entry.Data!["exitCode"]));
        }

        if (timeout)
        {
            Assert.Equal([1, 1], handoff.Supervisors.Select(next => next.Kills));
        }

        // Every rollback that started a new supervisor puts the task back on the current version; one that failed at the repoint changed nothing.
        var restore = @"repoint MediaStation-Test|C:\install\1.2.3\MediaStation.exe|--supervise|C:\install\1.2.3";
        Assert.Equal(reason == "taskRepointFailed" ? 0 : 2, handoff.Calls.Count(call => call == restore));

        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_rollback_after_three_starts_that_throw_with_a_refused_breakaway_waits_for_the_new_supervisor_and_ends_with_its_code()
    {
        // Review 14.2: the start-throws branch returns the code of the rollback too, not 0.
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception("a")), Step.Throw(new Win32Exception("b")), Step.Throw(new Win32Exception("c")));
        var handoff = new FakeHandoff { BreakawayRefused = true };
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, rollbackTo: Previous);
        await WaitUntil(() => log.Messages().Contains("superviseChildStartFailed"));
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => log.Messages().Count(msg => msg == "superviseChildStartFailed") == 2);
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(2));
        await WaitUntil(() => log.Messages().Contains("superviseHandoffWaiting"));

        Assert.False(run.IsCompleted);
        Assert.Equal(false, log.Entries.Single(entry => entry.Msg == "superviseRolledBack").Data!["breakaway"]);

        handoff.Supervisors[0].ExitWith(7);

        Assert.Equal(7, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_transient_rollback_failure_after_starts_that_throw_keeps_the_probation_and_the_next_throwing_start_rolls_back_again()
    {
        // Review 14.2: the start-throws branch keeps the probation after a transient failure, like the branch of a child that exits.
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(
            Step.Throw(new Win32Exception("a")), Step.Throw(new Win32Exception("b")), Step.Throw(new Win32Exception("c")), Step.Throw(new Win32Exception("d")));
        var handoff = new FakeHandoff { StartError = new Win32Exception("no exe") };
        var log = new RecordingLog();
        using var cts = new CancellationTokenSource();

        var run = Run(launcher, log, time, cts.Token, handoff: handoff, rollbackTo: Previous, rejected: new FakeRejected());
        for (var failures = 1; failures <= 3; failures++)
        {
            await WaitUntil(() => log.Messages().Count(msg => msg == "superviseChildStartFailed") == failures);
            await SettleTimer(time, log);
            time.Advance(TimeSpan.FromSeconds(30));
        }

        await WaitUntil(() => log.Messages().Count(msg => msg == "superviseRollbackFailed") == 2);

        Assert.All(log.Entries.Where(entry => entry.Msg == "superviseRollbackFailed"), entry => Assert.Equal("startFailed", entry.Data!["reason"]));
        Assert.Equal([3, 3], log.Entries.Where(entry => entry.Msg == "superviseRollback").Select(entry => entry.Data!["failedStarts"]));
        Assert.DoesNotContain("superviseProbationEnded", log.Messages());
        Assert.DoesNotContain("superviseRolledBack", log.Messages());

        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));
    }
}
