using System.ComponentModel;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>
/// The end of the Windows session in <see cref="SupervisorRun"/> (AD-17, "Koniec sesji Windows", ticket 14.14, DW-328): every row of the I/O matrix of the plan that belongs to Core.
/// A test sets the signal through <see cref="SessionEndLatch"/> at any moment of the run. A test with a signal waits for the first entry that proves the run took a decision,
/// then checks the probation file before the rest, so on the code without the rule it fails on the counter and not on a time limit.
/// </summary>
public partial class SupervisorRunTests
{
    /// <summary>The entries after which the run has decided what an end of the child means: a counted failure, a rollback, the end of the session or the end of the run.</summary>
    private static readonly string[] SessionEndDecisions =
    [
        "superviseSessionEnded",
        "superviseRollback",
        "supervisorChildExited",
        "superviseChildExited",
        "superviseChildStartFailed",
    ];

    private static Task WaitForSessionEndDecision(RecordingLog log) =>
        WaitUntil(() => log.Messages().Any(msg => SessionEndDecisions.Contains(msg)));

    private static LogEntry SessionEndedEntry(RecordingLog log) => log.Entries.Single(entry => entry.Msg == "superviseSessionEnded");

    // Criterion 1: the signal, then an end of the child without readiness.

    [Theory]
    [InlineData(SessionEndReason.Logoff, "logoff")]
    [InlineData(SessionEndReason.Shutdown, "shutdown")]
    public async Task A_signal_while_the_child_starts_makes_its_end_without_readiness_no_failed_start(SessionEndReason reason, string reasonText)
    {
        var sessionEnd = new SessionEndLatch();
        var launcher = new FakeLauncher(Step.Exit(-1)) { BeforeStart = () => sessionEnd.TrySet(reason) };
        var handoff = new FakeHandoff();
        var rejected = new FakeRejected();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2), Calls = handoff.Calls };
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, rejected: rejected, probation: probation, sessionEnd: sessionEnd);
        await WaitForSessionEndDecision(log);

        Assert.Empty(probation.Written);
        Assert.Equal(ProbationText(failedStarts: 2), probation.Text);
        Assert.Equal(0, probation.Deletes);
        Assert.Empty(rejected.Written);
        Assert.Empty(handoff.Calls);
        Assert.DoesNotContain("superviseRollback", log.Messages());
        Assert.Equal(-1, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Single(launcher.Starts);
        Assert.Equal(["superviseProbationResumed", "superviseChildStarted", "superviseSessionEnded"], log.Messages());
        var ended = SessionEndedEntry(log);
        Assert.Equal(LogLevel.Info, ended.Level);
        Assert.Equal(100, ended.Data!["pid"]);
        Assert.Equal(-1, ended.Data["exitCode"]);
        Assert.Equal(reasonText, ended.Data["reason"]);
    }

    [Fact]
    public async Task A_signal_while_the_child_starts_and_a_start_that_throws_is_no_failed_start_and_no_error_entry()
    {
        var sessionEnd = new SessionEndLatch();
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception(5))) { BeforeStart = () => sessionEnd.TrySet(SessionEndReason.Shutdown) };
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0) };
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, probation: probation, sessionEnd: sessionEnd);
        await WaitForSessionEndDecision(log);

        Assert.Empty(probation.Written);
        Assert.DoesNotContain("superviseChildStartFailed", log.Messages());
        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(["superviseProbationResumed", "superviseSessionEnded"], log.Messages());
        var ended = SessionEndedEntry(log);
        Assert.Null(ended.Data!["pid"]);
        Assert.Null(ended.Data["exitCode"]);
        Assert.Equal("shutdown", ended.Data["reason"]);
    }

    [Fact]
    public async Task A_signal_while_the_child_starts_and_a_config_error_keeps_the_kill_and_counts_nothing()
    {
        var sessionEnd = new SessionEndLatch();
        var launcher = new FakeLauncher(Step.ConfigBlocked(NewGate())) { BeforeStart = () => sessionEnd.TrySet(SessionEndReason.Logoff) };
        var handoff = new FakeHandoff();
        var rejected = new FakeRejected();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2), Calls = handoff.Calls };
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, rejected: rejected, probation: probation, sessionEnd: sessionEnd);
        await WaitForSessionEndDecision(log);

        Assert.Empty(probation.Written);
        Assert.Empty(rejected.Written);
        Assert.Empty(handoff.Calls);
        Assert.Equal(-1, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(
            ["superviseProbationResumed", "superviseChildStarted", "superviseChildConfigBlocked", "superviseSessionEnded"],
            log.Messages());
        Assert.True(launcher.Children[0].Killed);
    }

    [Fact]
    public async Task A_signal_while_the_child_starts_and_the_exit_code_of_the_handoff_does_not_read_the_request()
    {
        var sessionEnd = new SessionEndLatch();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion)) { BeforeStart = () => sessionEnd.TrySet(SessionEndReason.Shutdown) };
        var handoff = new FakeHandoff();
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, sessionEnd: sessionEnd);
        await WaitUntil(() => log.Messages().Contains("superviseSessionEnded") || handoff.Calls.Count > 0);

        Assert.Empty(handoff.Calls);
        Assert.Equal((int)ExitCode.ApplyVersion, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(["superviseChildStarted", "superviseSessionEnded"], log.Messages());
        Assert.Single(launcher.Starts);
    }

    [Fact]
    public async Task A_signal_in_the_backoff_ends_the_run_instead_of_the_next_start()
    {
        var time = new CountingTimeProvider();
        var sessionEnd = new SessionEndLatch();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(0));
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0) };
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, probation: probation, sessionEnd: sessionEnd);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        await SettleTimer(time, log);
        Assert.Equal([1], WrittenCounts(probation));
        sessionEnd.TrySet(SessionEndReason.Logoff);
        time.Advance(TimeSpan.FromSeconds(30));
        await WaitUntil(() => log.Messages().Contains("superviseSessionEnded") || launcher.Starts.Count == 2);

        Assert.Single(launcher.Starts);
        Assert.Equal(-1, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal([1], WrittenCounts(probation));
        var ended = SessionEndedEntry(log);
        Assert.Equal(100, ended.Data!["pid"]);
        Assert.Equal(-1, ended.Data["exitCode"]);
        Assert.Equal("logoff", ended.Data["reason"]);
    }

    [Fact]
    public async Task A_signal_before_the_first_start_ends_the_run_with_no_child()
    {
        var sessionEnd = new SessionEndLatch();
        sessionEnd.TrySet(SessionEndReason.Shutdown);
        var launcher = new FakeLauncher(Step.Exit(-1));
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0) };
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, probation: probation, sessionEnd: sessionEnd);
        await WaitUntil(() => log.Messages().Contains("superviseSessionEnded") || launcher.Starts.Count > 0);

        Assert.Empty(launcher.Starts);
        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Empty(probation.Written);
        var ended = SessionEndedEntry(log);
        Assert.Null(ended.Data!["pid"]);
        Assert.Null(ended.Data["exitCode"]);
        Assert.Equal("shutdown", ended.Data["reason"]);
    }

    [Fact]
    public async Task Without_a_signal_the_third_end_without_readiness_still_rolls_back_and_rejects_the_version()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var rejected = new FakeRejected();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0), Calls = handoff.Calls };
        var log = new RecordingLog();

        var run = await RunFromFileThrough(2, launcher, log, time, handoff, probation, rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal([1, 2, 3], WrittenCounts(probation));
        Assert.Equal(["superviseProbationResumed", .. RollbackSequence], log.Messages());
        Assert.DoesNotContain("superviseSessionEnded", log.Messages());
        var list = Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(Assert.Single(rejected.Written))).Value;
        Assert.Equal(["1.2.3"], list.Select(entry => entry.Version));
        Assert.Equal(3, launcher.Starts.Count);
    }

    // Criterion 4: the signal after readiness.

    [Fact]
    public async Task A_signal_after_readiness_changes_nothing_in_the_probation_file_and_the_rejected_list()
    {
        var sessionEnd = new SessionEndLatch();
        var gate = NewGate();
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3"] };
        var rejected = new FakeRejected();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 1), Calls = folders.Calls };
        var launcher = new FakeLauncher(Step.WaitReady(gate));
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, folders: folders, rejected: rejected, probation: probation, sessionEnd: sessionEnd);
        await WaitUntil(() => log.Messages().Contains("superviseCleanup"));
        sessionEnd.TrySet(SessionEndReason.Shutdown);
        gate.SetResult(-1);
        await WaitForSessionEndDecision(log);

        Assert.Single(launcher.Starts);
        Assert.Contains("superviseSessionEnded", log.Messages());
        Assert.Equal(-1, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Empty(probation.Written);
        Assert.Equal(1, probation.Deletes);
        Assert.Empty(rejected.Written);
        Assert.Contains("superviseProbationEnded", log.Messages());
        Assert.Equal("superviseSessionEnded", log.Messages()[^1]);
        Assert.Equal(1, log.Messages().Count(msg => msg == "superviseSessionEnded"));
    }

    // Criterion 2: a new supervisor after the restart of Windows.

    [Fact]
    public async Task The_next_supervisor_resumes_the_probation_with_the_count_that_the_session_end_left()
    {
        var sessionEnd = new SessionEndLatch();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2) };
        var launcher = new FakeLauncher(Step.Exit(-1)) { BeforeStart = () => sessionEnd.TrySet(SessionEndReason.Shutdown) };
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, probation: probation, sessionEnd: sessionEnd);
        await WaitForSessionEndDecision(log);
        Assert.Empty(probation.Written);
        Assert.Equal(-1, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));

        var nextLauncher = new FakeLauncher(Step.ReadyExit(0));
        var nextLog = new RecordingLog();
        var nextCode = await Run(nextLauncher, nextLog, new CountingTimeProvider(), CancellationToken.None, probation: probation, sessionEnd: new SessionEndLatch())
            .WaitAsync(Patience, TestContext.Current.CancellationToken);

        Assert.Equal(0, nextCode);
        Assert.Equal("superviseProbationResumed", nextLog.Messages()[0]);
        Assert.Equal(2, nextLog.Entries[0].Data!["failedStarts"]);
    }

    // The rule does not depend on the probation.

    [Fact]
    public async Task Outside_the_probation_a_signal_stops_the_restart_of_a_child_that_ended()
    {
        var sessionEnd = new SessionEndLatch();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(0)) { BeforeStart = () => sessionEnd.TrySet(SessionEndReason.Logoff) };
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, sessionEnd: sessionEnd);
        await WaitForSessionEndDecision(log);

        Assert.DoesNotContain("supervisorChildExited", log.Messages());
        Assert.Equal(-1, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Single(launcher.Starts);
        Assert.Equal(["superviseChildStarted", "superviseSessionEnded"], log.Messages());
        Assert.Equal("logoff", SessionEndedEntry(log).Data!["reason"]);
    }

    [Fact]
    public async Task A_start_that_throws_after_the_signal_ends_the_run_with_the_pid_and_the_code_of_the_last_child()
    {
        var time = new CountingTimeProvider();
        var sessionEnd = new SessionEndLatch();
        var starts = 0;
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Throw(new Win32Exception(5)))
        {
            BeforeStart = () =>
            {
                if (++starts == 2)
                {
                    sessionEnd.TrySet(SessionEndReason.Shutdown);
                }
            },
        };
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0) };
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, probation: probation, sessionEnd: sessionEnd);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(30));
        await WaitUntil(() => log.Messages().Contains("superviseSessionEnded") || log.Messages().Contains("superviseChildStartFailed"));

        Assert.DoesNotContain("superviseChildStartFailed", log.Messages());
        Assert.Equal(-1, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal([1], WrittenCounts(probation));
        var ended = SessionEndedEntry(log);
        Assert.Equal(100, ended.Data!["pid"]);
        Assert.Equal(-1, ended.Data["exitCode"]);
    }

    [Fact]
    public void The_latch_keeps_the_first_reason()
    {
        var latch = new SessionEndLatch();

        Assert.Null(latch.Reason);
        Assert.True(latch.TrySet(SessionEndReason.Logoff));
        Assert.False(latch.TrySet(SessionEndReason.Shutdown));
        Assert.Equal(SessionEndReason.Logoff, latch.Reason);
    }
}
