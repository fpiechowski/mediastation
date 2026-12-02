using System.ComponentModel;
using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public partial class SupervisorRunTests
{
    private const string Exe = @"C:\install\1.2.3\MediaStation.exe";
    private const string Folder = @"C:\install\1.2.3";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(0)]
    [InlineData((int)ExitCode.InvalidArguments)]
    [InlineData((int)ExitCode.AlreadyRunning)]
    [InlineData((int)ExitCode.ConfigInvalid)]
    [InlineData((int)ExitCode.InstallInvalid)]
    public async Task An_intended_exit_code_ends_the_run_without_a_restart_and_is_passed_on_unchanged(int childCode)
    {
        var launcher = new FakeLauncher(Step.Exit(childCode));
        var log = new RecordingLog();

        var code = await Run(launcher, log, new FakeTimeProvider(), CancellationToken.None);

        Assert.Equal(childCode, code);
        Assert.Single(launcher.Starts);
        Assert.Equal(["superviseChildStarted", "superviseChildExited"], log.Messages());
        Assert.Equal(childCode, log.Entries[1].Data!["exitCode"]);
        Assert.Equal(LogLevel.Info, log.Entries[1].Level);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData((int)ExitCode.ShellStartFailed)]
    [InlineData((int)ExitCode.InputHubFailed)]
    [InlineData((int)ExitCode.SmokeFailed)]
    [InlineData((int)ExitCode.SuperviseChildStartFailed)]
    [InlineData(-532462766)]
    public async Task A_failure_code_logs_a_warning_waits_the_backoff_and_starts_a_new_child(int failureCode)
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(failureCode), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        await SettleTimer(time, log);

        Assert.Single(launcher.Starts);
        var failure = log.Entries.Single(entry => entry.Msg == "supervisorChildExited");
        Assert.Equal(LogLevel.Warn, failure.Level);
        Assert.Equal("supervise", failure.Src);
        Assert.Equal(failureCode, failure.Data!["exitCode"]);
        Assert.Equal(1000, failure.Data["restartInMs"]);
        Assert.Equal(1, failure.Data["attempt"]);

        time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(2, launcher.Starts.Count);
    }

    [Fact]
    public async Task Three_failures_back_off_one_two_and_four_seconds_and_a_child_starts_only_after_each_wait()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);

        foreach (var (index, waitMs) in new[] { (1, 1000), (2, 2000), (3, 4000) })
        {
            await WaitUntil(() => log.Messages().Count(msg => msg == "supervisorChildExited") == index);
            await SettleTimer(time, log);
            Assert.Equal(index, launcher.Starts.Count);

            time.Advance(TimeSpan.FromMilliseconds(waitMs - 1));
            await SettleTimer(time, log);
            Assert.Equal(index, launcher.Starts.Count);

            time.Advance(TimeSpan.FromMilliseconds(1));
            await WaitUntil(() => launcher.Starts.Count == index + 1);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var failures = log.Entries.Where(entry => entry.Msg == "supervisorChildExited").ToArray();
        Assert.Equal([1, 2, 3], failures.Select(entry => entry.Data!["attempt"]));
        Assert.Equal([1000, 2000, 4000], failures.Select(entry => entry.Data!["restartInMs"]));
        Assert.Equal(["superviseChildExited"], log.Messages().Where(msg => msg == "superviseChildExited"));
    }

    [Fact]
    public async Task A_child_that_reported_readiness_resets_the_sequence_and_one_that_did_not_extends_it()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.ReadyExit(-1), Step.ReadyExit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        for (var failures = 1; failures <= 4; failures++)
        {
            await AdvanceThroughFailure(time, log, launcher, failures, expectedStarts: failures + 1);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var exits = log.Entries.Where(entry => entry.Msg == "supervisorChildExited").ToArray();
        Assert.Equal([1, 1, 2, 3], exits.Select(entry => entry.Data!["attempt"]));
        Assert.Equal([1000, 1000, 2000, 4000], exits.Select(entry => entry.Data!["restartInMs"]));
    }

    [Fact]
    public async Task Readiness_is_logged_once_per_child_and_before_its_exit_entry()
    {
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.WaitReady(gate));
        var log = new RecordingLog();

        var run = Run(launcher, log, new FakeTimeProvider(), CancellationToken.None);
        await WaitUntil(() => log.Messages().Contains("superviseChildReady"));
        Assert.False(run.IsCompleted);
        gate.SetResult(0);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(["superviseChildStarted", "superviseChildReady", "superviseCleanup", "superviseChildExited"], log.Messages());
        Assert.Equal(LogLevel.Info, log.Entries[1].Level);
        Assert.Equal(100, log.Entries[1].Data!["pid"]);
    }

    [Fact]
    public async Task A_child_that_never_reported_readiness_has_no_ready_entry()
    {
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.Exit(0)), log, new FakeTimeProvider(), CancellationToken.None);

        Assert.DoesNotContain("superviseChildReady", log.Messages());
    }

    [Fact]
    public async Task A_start_that_throws_never_counts_as_ready_even_after_a_ready_child()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.ReadyExit(-1), Step.Throw(new Win32Exception("no file")), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        await WaitUntil(() => log.Messages().Contains("superviseChildStartFailed"));
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(30));
        await WaitUntil(() => launcher.Starts.Count == 3);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var delays = log.Entries.Where(entry => entry.Msg is "supervisorChildExited" or "superviseChildStartFailed").ToArray();
        Assert.Equal([1, 2], delays.Select(entry => entry.Data!["attempt"]));
    }

    [Fact]
    public async Task A_handoff_points_the_task_at_the_new_version_and_starts_its_supervisor_with_rollback_to_and_ends_with_zero()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        var launcher = new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion));
        var log = new RecordingLog();

        var code = await Run(launcher, log, new FakeTimeProvider(), CancellationToken.None, handoff: handoff);

        Assert.Equal(0, code);
        Assert.Single(launcher.Starts);
        Assert.Equal(
            [
                "read 5000",
                @"repoint MediaStation-Test|C:\install\1.2.4\MediaStation.exe|--supervise|C:\install\1.2.4",
                @"start C:\install\1.2.4\MediaStation.exe|C:\install\1.2.4|--supervise --rollback-to 1.2.3",
            ],
            handoff.Calls);
        Assert.Equal(
            ["superviseChildStarted", "superviseChildReady", "superviseCleanup", "superviseHandoffRequested", "superviseTaskRepointed", "superviseHandoff"],
            log.Messages());
        Assert.DoesNotContain("supervisorChildExited", log.Messages());
        Assert.DoesNotContain("superviseChildExited", log.Messages());
        var done = log.Entries[^1];
        Assert.Equal("1.2.3", done.Data!["fromVersion"]);
        Assert.Equal("1.2.4", done.Data["toVersion"]);
        Assert.Equal(777, done.Data["supervisorPid"]);
        Assert.Equal("1.2.3", done.Data["rollbackTo"]);
        Assert.Equal(true, done.Data["breakaway"]);
        Assert.Equal(@"C:\install\1.2.4\MediaStation.exe", log.Entries.Single(entry => entry.Msg == "superviseTaskRepointed").Data!["exe"]);
    }

    [Theory]
    [InlineData("noRequest")]
    [InlineData("badText")]
    [InlineData("notInstalled")]
    [InlineData("noTaskName")]
    [InlineData("noExe")]
    [InlineData("sameVersion")]
    [InlineData("invalidVersionName")]
    public async Task A_handoff_that_cannot_be_planned_starts_nothing_and_restarts_the_same_version_with_the_backoff(string reason)
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        InstallContext? install = DefaultInstall;
        var withoutInstall = false;
        switch (reason)
        {
            case "noRequest":
                handoff.Request = null;
                break;
            case "badText":
                // A text that is not a request is "noRequest" to the supervisor: it never reads the reason of the parser.
                handoff.Request = "{ not json";
                reason = "noRequest";
                break;
            case "notInstalled":
                withoutInstall = true;
                break;
            case "noTaskName":
                install = DefaultInstall with { TaskName = null };
                break;
            case "noExe":
                handoff.Exists = _ => false;
                break;
            case "sameVersion":
                handoff.Request = HandoffRequest.Serialize("1.2.3");
                break;
            case "invalidVersionName":
                // A request file that parses but names a folder the rule refuses is turned away by the parser, which is "noRequest" to the supervisor.
                handoff.Request = "{\"schemaVersion\":1,\"version\":\"..\"}";
                reason = "noRequest";
                break;
        }

        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, install: install, withoutInstall: withoutInstall);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(handoff.Calls, call => call.StartsWith("start", StringComparison.Ordinal));
        Assert.DoesNotContain(handoff.Calls, call => call.StartsWith("repoint", StringComparison.Ordinal));
        var failed = log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed");
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal(reason, failed.Data!["reason"]);
        var exited = log.Entries.Single(entry => entry.Msg == "supervisorChildExited");
        Assert.Equal((int)ExitCode.ApplyVersion, exited.Data!["exitCode"]);
        Assert.Equal(1, exited.Data["attempt"]);
    }

    [Fact]
    public async Task A_task_that_cannot_be_repointed_abandons_the_handoff_and_starts_no_supervisor()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        handoff.RepointErrors.Enqueue(new InvalidOperationException("task is gone"));
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(handoff.Calls, call => call.StartsWith("start", StringComparison.Ordinal));
        Assert.Equal("taskRepointFailed", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
        Assert.Equal("1.2.4", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["version"]);
    }

    [Fact]
    public async Task A_new_supervisor_that_does_not_start_puts_the_task_back_on_the_current_version()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), StartError = new Win32Exception("no exe") };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(
            [
                "read 5000",
                @"repoint MediaStation-Test|C:\install\1.2.4\MediaStation.exe|--supervise|C:\install\1.2.4",
                @"start C:\install\1.2.4\MediaStation.exe|C:\install\1.2.4|--supervise --rollback-to 1.2.3",
                @"repoint MediaStation-Test|C:\install\1.2.3\MediaStation.exe|--supervise|C:\install\1.2.3",
            ],
            handoff.Calls);
        Assert.Equal("startFailed", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
        Assert.Equal(2, log.Entries.Count(entry => entry.Msg == "superviseTaskRepointed"));
    }

    [Fact]
    public async Task A_task_that_cannot_be_put_back_after_a_failed_start_is_logged_and_the_supervisor_keeps_the_child_running()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), StartError = new Win32Exception("no exe") };
        handoff.RepointErrors.Enqueue(null);
        handoff.RepointErrors.Enqueue(new InvalidOperationException("restore failed"));
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(2, handoff.Calls.Count(call => call.StartsWith("repoint", StringComparison.Ordinal)));
        var restore = log.Entries.Single(entry => entry.Msg == "superviseTaskRestoreFailed");
        Assert.Equal(LogLevel.Error, restore.Level);
        Assert.Equal("startFailed", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
        Assert.Equal(1, log.Entries.Count(entry => entry.Msg == "superviseTaskRepointed"));
    }

    [Fact]
    public async Task The_code_of_apply_version_failed_is_a_plain_failure_for_the_supervisor()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersionFailed), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.DoesNotContain("superviseHandoffFailed", log.Messages());
    }
    [Fact]
    public async Task A_start_that_throws_is_logged_with_the_backoff_and_tried_again()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception("no file")), Step.Throw(new FileNotFoundException("gone")), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        await WaitUntil(() => log.Messages().Contains("superviseChildStartFailed"));
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => log.Messages().Count(msg => msg == "superviseChildStartFailed") == 2);
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(3, launcher.Starts.Count);
        var failed = log.Entries.Where(entry => entry.Msg == "superviseChildStartFailed").ToArray();
        Assert.All(failed, entry => Assert.Equal(LogLevel.Error, entry.Level));
        Assert.Equal([1000, 2000], failed.Select(entry => entry.Data!["restartInMs"]));
        Assert.Equal([1, 2], failed.Select(entry => entry.Data!["attempt"]));
        Assert.All(failed, entry => Assert.Equal(Exe, entry.Data!["exePath"]));
        Assert.DoesNotContain("supervisorChildExited", log.Messages());
    }

    [Fact]
    public async Task The_child_starts_from_the_given_exe_and_folder()
    {
        var launcher = new FakeLauncher(Step.Exit(0));

        await Run(launcher, new RecordingLog(), new FakeTimeProvider(), CancellationToken.None);

        Assert.Equal((Exe, Folder), Assert.Single(launcher.Starts));
    }

    [Fact]
    public async Task The_log_has_started_then_exited_with_the_pid_and_the_code()
    {
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.Exit(6)) { FirstPid = 4242 }, log, new FakeTimeProvider(), CancellationToken.None);

        Assert.Equal(["superviseChildStarted", "superviseChildExited"], log.Messages());
        Assert.All(log.Entries, entry => Assert.Equal("supervise", entry.Src));
        Assert.Equal(4242, log.Entries[0].Data!["pid"]);
        Assert.Equal(4242, log.Entries[1].Data!["pid"]);
        Assert.Equal(6, log.Entries[1].Data!["exitCode"]);
    }

    [Fact]
    public async Task Every_child_is_disposed_and_two_children_never_run_at_once()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(1), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 3);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.All(launcher.Children, child => Assert.True(child.Disposed));
        Assert.Equal(0, launcher.StartedWhileAnotherWasAlive);
    }

    [Fact]
    public async Task Cancelling_during_the_backoff_ends_the_run()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();
        using var cts = new CancellationTokenSource();

        var run = Run(launcher, log, time, cts.Token);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        await SettleTimer(time, log);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Single(launcher.Starts);
    }

    private static readonly InstallContext DefaultInstall = new(@"C:\install", "1.2.3", "MediaStation-Test");

    private static Task<int> Run(
        FakeLauncher launcher,
        RecordingLog log,
        TimeProvider time,
        CancellationToken cancellationToken,
        FakeHandoff? handoff = null,
        InstallContext? install = null,
        bool withoutInstall = false,
        string? rollbackTo = null,
        FakeRejected? rejected = null,
        FakeFolders? folders = null,
        FakeProbation? probation = null,
        FakeConfigStamp? config = null,
        SessionEndLatch? sessionEnd = null) =>
        SupervisorRun.RunAsync(
            new SupervisorPorts(
                launcher,
                launcher.Readiness,
                handoff ?? new FakeHandoff(),
                rejected ?? new FakeRejected(),
                folders ?? new FakeFolders(),
                probation ?? new FakeProbation(),
                launcher.ConfigBlocked,
                config ?? new FakeConfigStamp(),
                sessionEnd ?? new SessionEndLatch()),
            log,
            time,
            new SupervisorContext(Exe, Folder, 5000, withoutInstall ? null : install ?? DefaultInstall, rollbackTo),
            cancellationToken);

    private static async Task AdvanceThroughFailure(CountingTimeProvider time, RecordingLog log, FakeLauncher launcher, int failures, int expectedStarts)
    {
        await WaitUntil(() => log.Messages().Count(msg => msg == "supervisorChildExited") == failures);
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(30));
        await WaitUntil(() => launcher.Starts.Count == expectedStarts);
    }

    /// <summary>
    /// The backoff wait is created a few instructions after the failure entry is logged. Every failure entry is followed by exactly one
    /// <c>Task.Delay</c>, so the clock may move only once the fake clock has seen as many timers as there are failure entries.
    /// </summary>
    private static Task SettleTimer(CountingTimeProvider time, RecordingLog log) =>
        WaitUntil(() => time.TimersCreated >= log.Messages().Count(msg => msg is "supervisorChildExited" or "superviseChildStartFailed"));

    /// <summary><see cref="FakeTimeProvider"/> that counts the timers it was asked for.</summary>
    private sealed class CountingTimeProvider : FakeTimeProvider
    {
        private int _timersCreated;
        private int _readinessTimersCreated;
        private int _pollTimersCreated;
        private int _pollsAdvanced;
        private int _probationRetryTimersCreated;

        /// <summary>The backoff waits; the limit of readiness of a probation child is counted apart, so the settle of a backoff does not mistake it for one.</summary>
        public int TimersCreated => Volatile.Read(ref _timersCreated);

        public int ReadinessTimersCreated => Volatile.Read(ref _readinessTimersCreated);

        /// <summary>The steps of the observation of a new supervisor (ticket 14.2); counted apart, so the settle of a backoff does not mistake them for one.</summary>
        public int PollTimersCreated => Volatile.Read(ref _pollTimersCreated);

        /// <summary>The pauses between the tries to read the probation file (ticket 14.3); counted apart, so the settle of a backoff does not mistake them for one.</summary>
        public int ProbationRetryTimersCreated => Volatile.Read(ref _probationRetryTimersCreated);

        /// <summary>
        /// Moves the clock by one step of the observation, <paramref name="steps"/> times; each step waits until the observation has made the timer that the step fires,
        /// so the clock never runs ahead of the code under test.
        /// </summary>
        public async Task AdvancePollsAsync(int steps)
        {
            for (var step = 0; step < steps; step++)
            {
                await WaitUntil(() => PollTimersCreated > _pollsAdvanced);
                _pollsAdvanced++;
                Advance(SupervisorRun.HandoffObservationPoll);
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            // Register the timer first and count it after: a counter that a test can read means the timer already waits on the clock, so the
            // Advance that follows the read always fires it (a count before the registration lets Advance run first and the timer is lost).
            var timer = base.CreateTimer(callback, state, dueTime, period);
            if (dueTime == RollbackPolicy.ReadinessTimeout)
            {
                Interlocked.Increment(ref _readinessTimersCreated);
            }
            else if (dueTime == SupervisorRun.HandoffObservationPoll)
            {
                Interlocked.Increment(ref _pollTimersCreated);
            }
            else if (dueTime == SupervisorRun.ProbationReadRetry)
            {
                Interlocked.Increment(ref _probationRetryTimersCreated);
            }
            else
            {
                Interlocked.Increment(ref _timersCreated);
            }

            return timer;
        }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "timed out waiting for the supervisor");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    private abstract record Step
    {
        public static Step Exit(int code) => new ExitStep(code);

        public static Step Throw(Exception error) => new ThrowStep(error);

        public static Step Wait(TaskCompletionSource<int> gate) => new WaitStep(gate, Ready: false);

        /// <summary>A child that reports readiness at once and ends with <paramref name="code"/>.</summary>
        public static Step ReadyExit(int code) => new ExitStep(code, Ready: true);

        /// <summary>A child that reports readiness at once and ends when the gate is set.</summary>
        public static Step WaitReady(TaskCompletionSource<int> gate) => new WaitStep(gate, Ready: true);

        /// <summary>A child that shows the config error screen (sets the config-blocked event, ticket 14.4) and lives until the gate is set; a kill sets the gate to -1.</summary>
        public static Step ConfigBlocked(TaskCompletionSource<int> gate) => new WaitStep(gate, Ready: false, SetsConfigBlocked: true);

        /// <summary>A child that sets the config-blocked event and the readiness event at once and lives until the gate is set.</summary>
        public static Step ConfigBlockedAndReady(TaskCompletionSource<int> gate) => new WaitStep(gate, Ready: true, SetsConfigBlocked: true);

        /// <summary>A child that sets the config-blocked event and ends with <paramref name="code"/> on its own.</summary>
        public static Step ConfigBlockedExit(int code) => new ExitStep(code, Ready: false, SetsConfigBlocked: true);
    }

    private sealed record ExitStep(int Code, bool Ready = false, bool SetsConfigBlocked = false) : Step;

    private sealed record ThrowStep(Exception Error) : Step;

    private sealed record WaitStep(TaskCompletionSource<int> Gate, bool Ready, bool SetsConfigBlocked = false) : Step;

    private sealed class FakeLauncher(params Step[] steps) : IChildLauncher
    {
        private readonly Queue<Step> _steps = new(steps);
        private readonly object _gate = new();

        public List<(string Exe, string Folder)> Starts { get; } = [];

        public List<FakeChild> Children { get; } = [];

        public int FirstPid { get; init; } = 100;

        public int StartedWhileAnotherWasAlive { get; private set; }

        public FakeReadiness Readiness { get; } = new();

        public FakeReadiness ConfigBlocked { get; } = new();

        /// <summary>Runs at the start of every <c>Start</c>, before the step is taken: a test sets the session-end signal "while the child starts" here (ticket 14.14).</summary>
        public System.Action? BeforeStart { get; init; }

        public IChildProcess Start(string exePath, string workingDirectory)
        {
            BeforeStart?.Invoke();
            lock (_gate)
            {
                Starts.Add((exePath, workingDirectory));
                if (Children.Any(child => !child.Disposed))
                {
                    StartedWhileAnotherWasAlive++;
                }

                var step = _steps.Dequeue();
                if (step is ThrowStep thrown)
                {
                    throw thrown.Error;
                }

                var task = step switch
                {
                    ExitStep exit => Task.FromResult(exit.Code),
                    WaitStep wait => wait.Gate.Task,
                    _ => throw new InvalidOperationException(),
                };
                var child = new FakeChild(FirstPid + Children.Count, task, step is WaitStep killable ? () => killable.Gate.TrySetResult(-1) : null);
                Children.Add(child);
                if (step is ExitStep { Ready: true } or WaitStep { Ready: true })
                {
                    // The supervisor clears the event before it starts the child, so the child sets it after the start.
                    Readiness.Set();
                }

                if (step is ExitStep { SetsConfigBlocked: true } or WaitStep { SetsConfigBlocked: true })
                {
                    ConfigBlocked.Set();
                }

                return child;
            }
        }
    }

    private sealed class FakeChild(int id, Task<int> exit, System.Action? onKill = null) : IChildProcess
    {
        public int Id { get; } = id;

        public bool Disposed { get; private set; }

        public bool Killed { get; private set; }

        public Exception? KillError { get; set; }

        public void Kill()
        {
            Killed = true;
            if (KillError is { } error)
            {
                throw error;
            }

            onKill?.Invoke();
        }

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => exit;

        public void Dispose() => Disposed = true;
    }

    private sealed class FakeReadiness : IReadinessEvent
    {
        /// <summary>Sets the event without completing a wait that is already running: the readiness that comes in between two checks of the supervisor.</summary>
        public void SetSilently()
        {
            lock (_gate)
            {
                _set = true;
            }
        }

        private readonly object _gate = new();
        private TaskCompletionSource _signal = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _set;

        public bool IsSet
        {
            get
            {
                lock (_gate)
                {
                    return _set;
                }
            }
        }

        public void Reset()
        {
            lock (_gate)
            {
                _set = false;
                _signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }

        public void Set()
        {
            lock (_gate)
            {
                _set = true;
                _signal.TrySetResult();
            }
        }

        public Task WaitAsync(CancellationToken cancellationToken)
        {
            Task signal;
            lock (_gate)
            {
                signal = _signal.Task;
            }

            return signal.WaitAsync(cancellationToken);
        }
    }

    /// <summary>The time of the newest write in <c>config\</c> (ticket 14.4): the values of the next calls, then <see cref="Value"/>; <see cref="Error"/> makes every call throw.</summary>
    private sealed class FakeConfigStamp : IConfigStamp
    {
        public DateTimeOffset? Value { get; set; }

        public Queue<DateTimeOffset?> Values { get; } = new();

        public Exception? Error { get; set; }

        public int Reads { get; private set; }

        public DateTimeOffset? LatestWrite()
        {
            Reads++;
            if (Error is { } error)
            {
                throw error;
            }

            return Values.Count > 0 ? Values.Dequeue() : Value;
        }
    }

    private sealed class FakeRejected : IRejectedVersionsFile
    {
        public string? Text { get; set; }

        public Exception? ReadError { get; set; }

        public Exception? WriteError { get; set; }

        public List<string> Written { get; } = [];

        public string? Read() => ReadError is { } error ? throw error : Text;

        public void Write(string text)
        {
            if (WriteError is { } error)
            {
                throw error;
            }

            Written.Add(text);
            Text = text;
        }
    }

    /// <summary>The probation file: the text, the first reads that throw, the errors of a write and of a delete, and the calls in order (a test can share the list with <see cref="FakeHandoff.Calls"/>).</summary>
    private sealed class FakeProbation : IProbationFile
    {
        public string? Text { get; set; }

        /// <summary>The first n calls of <c>Read</c> throw.</summary>
        public int ReadFailures { get; set; }

        public Exception? WriteError { get; set; }

        public Exception? DeleteError { get; set; }

        public int Reads { get; private set; }

        public List<string> Written { get; } = [];

        public int Deletes { get; private set; }

        public List<string> Calls { get; set; } = [];

        public string? Read()
        {
            Reads++;
            if (Reads <= ReadFailures)
            {
                throw new IOException("locked");
            }

            return Text;
        }

        public void Write(string text)
        {
            Calls.Add($"probation write {text}");
            if (WriteError is { } error)
            {
                throw error;
            }

            Written.Add(text);
            Text = text;
        }

        public void Delete()
        {
            Calls.Add("probation delete");
            Deletes++;
            if (DeleteError is { } error)
            {
                throw error;
            }

            Text = null;
        }
    }

    private sealed class FakeFolders : IVersionFolders
    {
        public List<string> Names { get; set; } = [];

        public BusyVersions BusyResult { get; set; } = new([], false);

        public Exception? ListError { get; set; }

        public Func<string, Exception?> DeleteError { get; set; } = _ => null;

        public List<string> Calls { get; } = [];

        public List<string> Deleted { get; } = [];

        public IReadOnlyList<string> List(string installRoot)
        {
            Calls.Add($"list {installRoot}");
            return ListError is { } error ? throw error : Names;
        }

        public BusyVersions Busy(string installRoot)
        {
            Calls.Add($"busy {installRoot}");
            return BusyResult;
        }

        public void Delete(string versionDir)
        {
            Calls.Add($"delete {versionDir}");
            if (DeleteError(versionDir) is { } error)
            {
                throw error;
            }

            Deleted.Add(versionDir);
        }
    }

    private sealed class FakeHandoff : IHandoffPort
    {
        public string? Request { get; set; }

        public Func<string, bool> Exists { get; set; } = _ => true;

        public Queue<Exception?> RepointErrors { get; } = new();

        public Exception? StartError { get; init; }

        /// <summary>The new supervisor has exited with this code when it is started (it never had an event).</summary>
        public int? ExitedAtStart { get; init; }

        /// <summary>The job refuses the breakaway: the new supervisor starts plainly and says so.</summary>
        public bool BreakawayRefused { get; init; }

        public Exception? KillError { get; init; }

        public Exception? WaitError { get; init; }

        /// <summary>Whether the readiness event of the new supervisor exists at the n-th look (1 is the first). By default it exists at once.</summary>
        public Func<int, bool> ReadyWhen { get; set; } = _ => true;

        public int ReadyChecks { get; private set; }

        public List<FakeNewSupervisor> Supervisors { get; } = [];

        public List<string> Calls { get; } = [];

        public string? ReadRequest(int supervisorPid)
        {
            Calls.Add($"read {supervisorPid}");
            var request = Request;
            Request = null;
            return request;
        }

        public bool FileExists(string path) => Exists(path);

        public void RepointTask(string taskName, string exePath, string arguments, string workingDirectory)
        {
            Calls.Add($"repoint {taskName}|{exePath}|{arguments}|{workingDirectory}");
            if (RepointErrors.Count > 0 && RepointErrors.Dequeue() is { } error)
            {
                throw error;
            }
        }

        public INewSupervisor StartSupervisor(string exePath, string workingDirectory, IReadOnlyList<string> arguments)
        {
            Calls.Add($"start {exePath}|{workingDirectory}|{string.Join(' ', arguments)}");
            if (StartError is { } error)
            {
                throw error;
            }

            var next = new FakeNewSupervisor(777, breakawayRefused: BreakawayRefused) { KillError = KillError, WaitError = WaitError };
            if (ExitedAtStart is { } code)
            {
                next.ExitWith(code);
            }

            Supervisors.Add(next);
            return next;
        }

        public bool ReadyEventExists(int supervisorPid)
        {
            Assert.Equal(777, supervisorPid);
            ReadyChecks++;
            return ReadyWhen(ReadyChecks);
        }
    }

    private sealed class FakeNewSupervisor(int id, bool breakawayRefused) : INewSupervisor
    {
        private readonly TaskCompletionSource<int> _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Id => id;

        public bool Breakaway => !breakawayRefused;

        public int? BreakawayRefusedError => breakawayRefused ? 5 : null;

        public bool HasExited => _exit.Task.IsCompleted;

        public int ExitCode => _exit.Task.Result;

        public int Kills { get; private set; }

        public bool Disposed { get; private set; }

        public Exception? KillError { get; init; }

        public Exception? WaitError { get; init; }

        public void ExitWith(int code) => _exit.TrySetResult(code);

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) =>
            WaitError is { } error ? Task.FromException<int>(error) : _exit.Task.WaitAsync(cancellationToken);

        public void Kill()
        {
            Kills++;
            if (KillError is { } error)
            {
                throw error;
            }
        }

        public void Dispose() => Disposed = true;
    }
}
