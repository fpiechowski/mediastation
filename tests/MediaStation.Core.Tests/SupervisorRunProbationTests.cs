using System.ComponentModel;
using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>
/// The probation, the rollback and the cleanup of <see cref="SupervisorRun"/> (AD-17, ticket 11.12): every row of the matrix of the plan, with the order of the port
/// calls and of the log entries. The clock is a fake one, so the limit of 120 s costs no time.
/// </summary>
public partial class SupervisorRunTests
{
    private const string Previous = "1.2.2";

    private static readonly string[] RollbackSequence =
    [
        "superviseChildStarted",
        "supervisorChildExited",
        "superviseChildStarted",
        "supervisorChildExited",
        "superviseChildStarted",
        "superviseRollback",
        "superviseVersionRejected",
        "superviseTaskRepointed",
        "superviseRolledBack",
    ];

    /// <summary>Runs through two failures (the backoff of ticket 11.11 for each) and returns the task of the run, which ends by itself at the third.</summary>
    private static async Task<Task<int>> RunTwoFailuresThen(
        FakeLauncher launcher,
        RecordingLog log,
        CountingTimeProvider time,
        FakeHandoff handoff,
        FakeRejected rejected,
        InstallContext? install = null,
        FakeFolders? folders = null)
    {
        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, install: install, rollbackTo: Previous, rejected: rejected, folders: folders);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 3);
        return run;
    }

    [Fact]
    public async Task Three_failed_starts_in_a_row_reject_the_version_and_roll_back_with_the_same_handoff_without_rollback_to()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, handoff, rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RollbackSequence, log.Messages());
        Assert.Equal(
            [
                @"repoint MediaStation-Test|C:\install\1.2.2\MediaStation.exe|--supervise|C:\install\1.2.2",
                @"start C:\install\1.2.2\MediaStation.exe|C:\install\1.2.2|--supervise",
            ],
            handoff.Calls);
        var exits = log.Entries.Where(entry => entry.Msg == "supervisorChildExited").ToArray();
        Assert.Equal([1, 2], exits.Select(entry => entry.Data!["attempt"]));
        Assert.Equal([1000, 2000], exits.Select(entry => entry.Data!["restartInMs"]));
        var rollback = log.Entries.Single(entry => entry.Msg == "superviseRollback");
        Assert.Equal(LogLevel.Warn, rollback.Level);
        Assert.Equal(102, rollback.Data!["pid"]);
        Assert.Equal(-1, rollback.Data["exitCode"]);
        Assert.Equal("1.2.3", rollback.Data["fromVersion"]);
        Assert.Equal(Previous, rollback.Data["toVersion"]);
        Assert.Equal(3, rollback.Data["failedStarts"]);
        var done = log.Entries.Single(entry => entry.Msg == "superviseRolledBack");
        Assert.Equal("1.2.3", done.Data!["fromVersion"]);
        Assert.Equal(Previous, done.Data["toVersion"]);
        Assert.Equal(777, done.Data["supervisorPid"]);
        Assert.Equal(3, launcher.Starts.Count);
    }

    [Fact]
    public async Task The_rejected_version_is_written_before_the_task_is_repointed()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var rejected = new FakeRejected();
        var log = new RecordingLog();
        var handoff = new FakeHandoff();

        var run = await RunTwoFailuresThen(launcher, log, time, handoff, rejected);
        await run.WaitAsync(Patience, TestContext.Current.CancellationToken);

        var parsed = Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(Assert.Single(rejected.Written)));
        var entry = Assert.Single(parsed.Value);
        Assert.Equal(("1.2.3", RejectedVersions.NotReady, 3), (entry.Version, entry.Reason, entry.FailedStarts));
        Assert.Equal(time.GetUtcNow(), entry.RejectedAt);
        var messages = log.Messages();
        Assert.True(messages.IndexOf("superviseVersionRejected") < messages.IndexOf("superviseTaskRepointed"));
    }

    [Fact]
    public async Task Two_failures_and_a_ready_start_end_the_probation_with_no_rollback_and_a_failure_after_it_gets_the_plain_backoff()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.ReadyExit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var handoff = new FakeHandoff();
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, rollbackTo: Previous, rejected: rejected);
        for (var failures = 1; failures <= 6; failures++)
        {
            await AdvanceThroughFailure(time, log, launcher, failures, expectedStarts: failures + 1);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.DoesNotContain("superviseRollback", log.Messages());
        Assert.Empty(handoff.Calls);
        Assert.Empty(rejected.Written);
        var ended = log.Entries.Single(entry => entry.Msg == "superviseProbationEnded");
        Assert.Equal(LogLevel.Info, ended.Level);
        Assert.Equal(2, ended.Data!["failedStarts"]);
        Assert.Equal("1.2.3", ended.Data["version"]);
        // The ready child resets the sequence (attempt 1), and the failures after it never roll back, however many.
        Assert.Equal([1, 2, 1, 2, 3, 4], log.Entries.Where(entry => entry.Msg == "supervisorChildExited").Select(entry => entry.Data!["attempt"]));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task Without_rollback_to_or_without_an_installation_there_is_no_probation_no_limit_of_time_and_no_rollback(bool rollbackTo, bool withoutInstall)
    {
        var time = new CountingTimeProvider();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Wait(gate));
        var handoff = new FakeHandoff();
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, rollbackTo: rollbackTo ? Previous : null, withoutInstall: withoutInstall);
        for (var failures = 1; failures <= 4; failures++)
        {
            await AdvanceThroughFailure(time, log, launcher, failures, expectedStarts: failures + 1);
        }

        time.Advance(TimeSpan.FromMinutes(10));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(launcher.Children[^1].Killed);
        gate.SetResult(0);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.DoesNotContain("superviseRollback", log.Messages());
        Assert.DoesNotContain("superviseChildNotReady", log.Messages());
        Assert.DoesNotContain("superviseProbationEnded", log.Messages());
        Assert.Empty(handoff.Calls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(10)]
    public async Task On_probation_a_code_of_an_intended_end_without_readiness_is_a_failed_start_too(int code)
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(code), Step.Exit(code), Step.Exit(code));
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, new FakeHandoff(), new FakeRejected());

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RollbackSequence, log.Messages());
        Assert.Equal(code, log.Entries.Single(entry => entry.Msg == "superviseRollback").Data!["exitCode"]);
    }

    [Fact]
    public async Task A_start_that_throws_is_a_failed_start_and_the_third_rolls_back_without_a_child_pid()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception("a")), Step.Throw(new Win32Exception("b")), Step.Throw(new Win32Exception("c")));
        var handoff = new FakeHandoff();
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, rollbackTo: Previous);
        await WaitUntil(() => log.Messages().Contains("superviseChildStartFailed"));
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => log.Messages().Count(msg => msg == "superviseChildStartFailed") == 2);
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Contains("superviseRolledBack", log.Messages());
        // The exception of the third start is in the rollback entry, so it has no entry of its own.
        Assert.Equal(2, log.Messages().Count(msg => msg == "superviseChildStartFailed"));
        var rollback = log.Entries.Single(entry => entry.Msg == "superviseRollback");
        Assert.DoesNotContain("pid", rollback.Data!.Keys);
        Assert.DoesNotContain("exitCode", rollback.Data.Keys);
        Assert.Equal(3, rollback.Data["failedStarts"]);
        Assert.Equal(2, handoff.Calls.Count);
    }

    [Fact]
    public async Task A_start_that_throws_and_a_rollback_that_fails_log_one_start_failure_entry_each_and_restart_with_the_next_backoff()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception("a")), Step.Throw(new Win32Exception("b")), Step.Throw(new Win32Exception("c")), Step.ReadyExit(0));
        var handoff = new FakeHandoff { Exists = _ => false };
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, rollbackTo: Previous);
        for (var failures = 1; failures <= 3; failures++)
        {
            await WaitUntil(() => log.Messages().Count(msg => msg == "superviseChildStartFailed") == failures);
            await SettleTimer(time, log);
            time.Advance(TimeSpan.FromSeconds(30));
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var failed = log.Entries.Where(entry => entry.Msg == "superviseChildStartFailed").ToArray();
        Assert.Equal([1, 2, 3], failed.Select(entry => entry.Data!["attempt"]));
        Assert.Equal([1000, 2000, 4000], failed.Select(entry => entry.Data!["restartInMs"]));
        Assert.Equal("noExe", log.Entries.Single(entry => entry.Msg == "superviseRollbackFailed").Data!["reason"]);
    }

    [Fact]
    public async Task A_child_without_readiness_for_120_seconds_is_killed_alone_and_counts_as_a_failed_start()
    {
        var time = new CountingTimeProvider();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.Wait(gate), Step.ReadyExit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rollbackTo: Previous);
        await WaitUntil(() => time.ReadinessTimersCreated >= 1 && launcher.Children.Count == 1);
        time.Advance(TimeSpan.FromSeconds(119));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(launcher.Children[0].Killed);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));

        Assert.True(launcher.Children[0].Killed);
        var warn = log.Entries.Single(entry => entry.Msg == "superviseChildNotReady");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(100, warn.Data!["pid"]);
        Assert.Equal(120000, warn.Data["timeoutMs"]);
        var exited = log.Entries.Single(entry => entry.Msg == "supervisorChildExited");
        Assert.Equal(1, exited.Data!["attempt"]);
        Assert.True(log.Messages().IndexOf("superviseChildNotReady") < log.Messages().IndexOf("supervisorChildExited"));
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(2, launcher.Starts.Count);
    }

    [Fact]
    public async Task A_readiness_set_just_before_the_kill_spares_the_child_and_ends_the_probation()
    {
        var time = new CountingTimeProvider();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.Wait(gate));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rollbackTo: Previous);
        await WaitUntil(() => time.ReadinessTimersCreated >= 1 && launcher.Children.Count == 1);
        launcher.Readiness.SetSilently();
        time.Advance(RollbackPolicy.ReadinessTimeout);
        await WaitUntil(() => log.Messages().Contains("superviseProbationEnded"));
        gate.SetResult(0);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.False(launcher.Children[0].Killed);
        Assert.DoesNotContain("superviseChildNotReady", log.Messages());
        Assert.Contains("superviseChildReady", log.Messages());
    }

    [Fact]
    public async Task A_kill_that_throws_is_logged_and_the_supervisor_still_waits_for_the_exit()
    {
        var time = new CountingTimeProvider();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.Wait(gate));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rollbackTo: Previous);
        await WaitUntil(() => time.ReadinessTimersCreated >= 1 && launcher.Children.Count == 1);
        launcher.Children[0].KillError = new InvalidOperationException("gone");
        time.Advance(RollbackPolicy.ReadinessTimeout);
        await WaitUntil(() => log.Messages().Contains("superviseChildKillFailed"));
        gate.SetResult(0);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));

        Assert.False(run.IsCompleted);
        Assert.Equal(LogLevel.Warn, log.Entries.Single(entry => entry.Msg == "superviseChildKillFailed").Level);
    }

    [Theory]
    [InlineData("noExe")]
    [InlineData("sameVersion")]
    [InlineData("noTaskName")]
    [InlineData("taskRepointFailed")]
    [InlineData("startFailed")]
    public async Task A_rollback_that_fails_ends_the_probation_and_restarts_the_same_version_with_the_next_backoff(string reason)
    {
        var handoff = new FakeHandoff();
        InstallContext? install = null;
        string? rollbackTo = Previous;
        switch (reason)
        {
            case "noExe":
                handoff.Exists = _ => false;
                break;
            case "sameVersion":
                rollbackTo = "1.2.3";
                break;
            case "noTaskName":
                install = DefaultInstall with { TaskName = null };
                break;
            case "taskRepointFailed":
                handoff.RepointErrors.Enqueue(new InvalidOperationException("task is gone"));
                break;
            case "startFailed":
                handoff = new FakeHandoff { StartError = new Win32Exception("no exe") };
                break;
        }

        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, install: install, rollbackTo: rollbackTo, rejected: rejected);
        for (var failures = 1; failures <= 5; failures++)
        {
            await AdvanceThroughFailure(time, log, launcher, failures, expectedStarts: failures + 1);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var failed = log.Entries.Single(entry => entry.Msg == "superviseRollbackFailed");
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal(reason, failed.Data!["reason"]);
        Assert.Equal(rollbackTo, failed.Data["version"]);
        Assert.DoesNotContain("superviseRolledBack", log.Messages());
        // The third failure rolls back and fails; the same version restarts with attempt 3 (4000 ms), and a later failure never rolls back again.
        Assert.Equal([1, 2, 3, 4, 5], log.Entries.Where(entry => entry.Msg == "supervisorChildExited").Select(entry => entry.Data!["attempt"]));
        Assert.Equal(4000, log.Entries.Where(entry => entry.Msg == "supervisorChildExited").ElementAt(2).Data!["restartInMs"]);
        Assert.Equal(1, log.Messages().Count(msg => msg == "superviseRollback"));
        if (reason == "startFailed")
        {
            Assert.Equal(@"repoint MediaStation-Test|C:\install\1.2.3\MediaStation.exe|--supervise|C:\install\1.2.3", handoff.Calls[^1]);
        }
    }

    [Fact]
    public async Task A_missing_list_of_rejected_versions_becomes_a_list_with_one_entry()
    {
        var time = new CountingTimeProvider();
        var rejected = new FakeRejected { Text = null };
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1)), log, time, new FakeHandoff(), rejected);
        await run.WaitAsync(Patience, TestContext.Current.CancellationToken);

        Assert.Single(Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(Assert.Single(rejected.Written))).Value);
        Assert.DoesNotContain("rejectedVersionsUnreadable", log.Messages());
    }

    [Fact]
    public async Task A_version_that_is_already_on_the_list_is_not_added_twice_and_the_other_entries_stay()
    {
        var time = new CountingTimeProvider();
        var rejected = new FakeRejected
        {
            Text = RejectedVersions.Serialize(
            [
                new RejectedVersion("1.2.3", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "notReady", 3),
                new RejectedVersion("9.0.0", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "notReady", 3),
            ]),
        };
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1)), log, time, new FakeHandoff(), rejected);
        await run.WaitAsync(Patience, TestContext.Current.CancellationToken);

        var list = Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(Assert.Single(rejected.Written))).Value;
        Assert.Equal(["1.2.3", "9.0.0"], list.Select(entry => entry.Version));
    }

    [Theory]
    [InlineData("{ not json", "notJson")]
    [InlineData("{\"schemaVersion\":2,\"versions\":[]}", "badSchemaVersion")]
    public async Task An_unreadable_list_is_a_warning_and_is_overwritten_with_a_new_one(string text, string reason)
    {
        var time = new CountingTimeProvider();
        var rejected = new FakeRejected { Text = text };
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1)), log, time, new FakeHandoff(), rejected);
        await run.WaitAsync(Patience, TestContext.Current.CancellationToken);

        var warn = log.Entries.Single(entry => entry.Msg == "rejectedVersionsUnreadable");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(reason, warn.Data!["reason"]);
        Assert.Equal(["1.2.3"], Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(Assert.Single(rejected.Written))).Value.Select(entry => entry.Version));
        Assert.Contains("superviseRolledBack", log.Messages());
    }

    [Fact]
    public async Task A_list_that_cannot_be_read_is_empty_and_one_that_cannot_be_written_never_stops_the_rollback()
    {
        var time = new CountingTimeProvider();
        var rejected = new FakeRejected { ReadError = new IOException("locked"), WriteError = new IOException("disk full") };
        var handoff = new FakeHandoff();
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1)), log, time, handoff, rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal("readFailed", log.Entries.Single(entry => entry.Msg == "rejectedVersionsUnreadable").Data!["reason"]);
        var error = log.Entries.Single(entry => entry.Msg == "superviseRejectWriteFailed");
        Assert.Equal(LogLevel.Error, error.Level);
        Assert.Equal("1.2.3", error.Data!["version"]);
        Assert.DoesNotContain("superviseVersionRejected", log.Messages());
        Assert.Contains("superviseRolledBack", log.Messages());
        Assert.Equal(2, handoff.Calls.Count);
    }

    // Cleanup (AD-17, ticket 11.12). The install root is C:\install, the current version 1.2.3 unless a test says otherwise.

    private static string[] CleanupNames => ["0.9.0", "1.0.0", "1.0.1", "1.1.0", "2.0.0", ".1.2.0.partial-x", "install.json"];

    [Fact]
    public async Task After_the_first_readiness_the_older_and_the_rejected_folders_are_deleted_and_the_previous_and_the_higher_ones_stay()
    {
        var folders = new FakeFolders { Names = [.. CleanupNames] };
        var rejected = new FakeRejected
        {
            Text = RejectedVersions.Serialize([new RejectedVersion("2.0.0", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "notReady", 3)]),
        };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, install: new InstallContext(@"C:\install", "1.0.1", "MediaStation-Test"), rejected: rejected, folders: folders);

        Assert.Equal(0, code);
        Assert.Equal([@"C:\install\0.9.0", @"C:\install\2.0.0"], folders.Deleted);
        Assert.Equal(["superviseChildStarted", "superviseChildReady", "superviseCleanup", "superviseChildExited"], log.Messages());
        var entry = log.Entries.Single(item => item.Msg == "superviseCleanup");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("1.0.1", entry.Data!["current"]);
        Assert.Equal("1.0.0", entry.Data["previous"]);
        Assert.Equal(["0.9.0", "2.0.0"], (string[])entry.Data["removed"]!);
        Assert.Empty((Array)entry.Data["skipped"]!);
    }

    [Fact]
    public async Task A_folder_with_a_live_process_is_skipped_and_the_others_still_go()
    {
        var folders = new FakeFolders { Names = [.. CleanupNames], BusyResult = new BusyVersions(["0.9.0"], false) };
        var rejected = new FakeRejected
        {
            Text = RejectedVersions.Serialize([new RejectedVersion("2.0.0", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "notReady", 3)]),
        };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, install: new InstallContext(@"C:\install", "1.0.1", "MediaStation-Test"), rejected: rejected, folders: folders);

        Assert.Equal([@"C:\install\2.0.0"], folders.Deleted);
        var entry = log.Entries.Single(item => item.Msg == "superviseCleanup");
        var skipped = ((Dictionary<string, object?>[])entry.Data!["skipped"]!).Single();
        Assert.Equal("0.9.0", skipped["version"]);
        Assert.Equal("processRunning", skipped["reason"]);
        Assert.DoesNotContain(@"C:\install\0.9.0", folders.Deleted);
    }

    [Fact]
    public async Task When_the_path_of_a_media_station_process_is_unknown_nothing_is_deleted()
    {
        var folders = new FakeFolders { Names = [.. CleanupNames], BusyResult = new BusyVersions([], PathsUnknown: true) };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, install: new InstallContext(@"C:\install", "1.0.1", "MediaStation-Test"), folders: folders);

        Assert.Empty(folders.Deleted);
        var skipped = (Dictionary<string, object?>[])log.Entries.Single(item => item.Msg == "superviseCleanup").Data!["skipped"]!;
        Assert.Equal(["0.9.0"], skipped.Select(item => (string)item["version"]!));
        Assert.All(skipped, item => Assert.Equal("processPathUnknown", item["reason"]));
    }

    [Fact]
    public async Task A_folder_that_cannot_be_deleted_is_a_warning_and_the_next_one_follows()
    {
        var folders = new FakeFolders
        {
            Names = [.. CleanupNames],
            DeleteError = path => path.EndsWith("0.9.0", StringComparison.Ordinal) ? new IOException("in use") : null,
        };
        var rejected = new FakeRejected
        {
            Text = RejectedVersions.Serialize([new RejectedVersion("2.0.0", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "notReady", 3)]),
        };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, install: new InstallContext(@"C:\install", "1.0.1", "MediaStation-Test"), rejected: rejected, folders: folders);

        Assert.Equal([@"C:\install\2.0.0"], folders.Deleted);
        var warn = log.Entries.Single(item => item.Msg == "superviseCleanupFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal("0.9.0", warn.Data!["version"]);
        Assert.Equal(["2.0.0"], (string[])log.Entries.Single(item => item.Msg == "superviseCleanup").Data!["removed"]!);
    }

    [Fact]
    public async Task A_folder_listing_that_fails_deletes_nothing_and_the_run_goes_on()
    {
        var folders = new FakeFolders { Names = [.. CleanupNames], ListError = new IOException("denied") };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, folders: folders);

        Assert.Equal(0, code);
        Assert.Empty(folders.Deleted);
        Assert.Equal("listFailed", log.Entries.Single(item => item.Msg == "superviseCleanupFailed").Data!["reason"]);
        Assert.DoesNotContain("superviseCleanup", log.Messages());
    }

    [Fact]
    public async Task The_cleanup_runs_once_per_supervisor_and_never_without_an_installation()
    {
        var time = new CountingTimeProvider();
        var folders = new FakeFolders { Names = [.. CleanupNames] };
        var log = new RecordingLog();

        var launcher = new FakeLauncher(Step.ReadyExit(-1), Step.ReadyExit(0));
        var run = Run(launcher, log, time, CancellationToken.None, install: new InstallContext(@"C:\install", "1.0.1", "MediaStation-Test"), folders: folders);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(1, log.Messages().Count(msg => msg == "superviseCleanup"));

        var withoutInstall = new FakeFolders { Names = [.. CleanupNames] };
        await Run(new FakeLauncher(Step.ReadyExit(0)), new RecordingLog(), new FakeTimeProvider(), CancellationToken.None, withoutInstall: true, folders: withoutInstall);
        Assert.Empty(withoutInstall.Calls);
    }

    [Fact]
    public async Task On_probation_the_first_readiness_ends_it_and_then_cleans_up_in_that_order()
    {
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3"] };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rollbackTo: Previous, folders: folders);

        Assert.Equal(
            ["superviseChildStarted", "superviseChildReady", "superviseProbationEnded", "superviseCleanup", "superviseChildExited"],
            log.Messages());
        Assert.Equal(0, log.Entries.Single(item => item.Msg == "superviseProbationEnded").Data!["failedStarts"]);
    }
}
