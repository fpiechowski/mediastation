using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>
/// The config error on probation (AD-17, ticket 14.4, DW-376), in <see cref="SupervisorRun"/>: every row of the supervisor part of the I/O matrix of the plan.
/// The supervisor is version 1.2.3, the version to go back to is 1.2.2. The clock is a fake one, so the limit of 120 s costs no time.
/// </summary>
public partial class SupervisorRunTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    private static RejectedVersion RejectedEntry(string version, string reason, DateTimeOffset? at = null, int failedStarts = 3) =>
        new(version, at ?? T0, reason, failedStarts);

    private static FakeRejected RejectedWith(params RejectedVersion[] entries) => new() { Text = RejectedVersions.Serialize(entries) };

    private static IReadOnlyList<RejectedVersion> RejectedEntries(FakeRejected rejected) =>
        Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(rejected.Text!)).Value;

    private static TaskCompletionSource<int> NewGate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Code 3 and code 0 on probation.

    [Fact]
    public async Task On_probation_code_3_is_a_deliberate_end_that_leaves_the_probation_file_and_the_list_as_they_are()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(3));
        var handoff = new FakeHandoff();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 1) };
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var code = await Run(launcher, log, time, CancellationToken.None, handoff: handoff, rejected: rejected, probation: probation)
            .WaitAsync(Patience, TestContext.Current.CancellationToken);

        Assert.Equal(3, code);
        Assert.Equal(["superviseProbationResumed", "superviseChildStarted", "superviseChildExited"], log.Messages());
        var exited = log.Entries.Single(entry => entry.Msg == "superviseChildExited");
        Assert.Equal(100, exited.Data!["pid"]);
        Assert.Equal(3, exited.Data["exitCode"]);
        Assert.Single(launcher.Starts);
        Assert.Empty(probation.Written);
        Assert.Equal(0, probation.Deletes);
        Assert.Equal(1, WrittenRecord(probation.Text!).FailedStarts);
        Assert.Empty(rejected.Written);
        Assert.Empty(handoff.Calls);
    }

    [Fact]
    public async Task On_probation_code_0_without_readiness_stays_a_failed_start_with_the_reason_not_ready()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(0), Step.Exit(0), Step.Exit(0));
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, new FakeHandoff(), rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RollbackSequence, log.Messages());
        var entry = Assert.Single(RejectedEntries(rejected));
        Assert.Equal(("1.2.3", RejectedVersions.NotReady, 3), (entry.Version, entry.Reason, entry.FailedStarts));
    }

    // Code 6 and the config-blocked event on probation.

    [Fact]
    public async Task Three_config_error_codes_on_probation_roll_back_and_reject_the_version_with_the_reason_config_errors()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(6), Step.Exit(6), Step.Exit(6));
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, new FakeHandoff(), rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RollbackSequence, log.Messages());
        var rejectedEntry = log.Entries.Single(entry => entry.Msg == "superviseVersionRejected");
        Assert.Equal("1.2.3", rejectedEntry.Data!["version"]);
        Assert.Equal(RejectedVersions.ConfigErrors, rejectedEntry.Data["reason"]);
        Assert.Equal(RejectedVersions.ConfigErrors, Assert.Single(RejectedEntries(rejected)).Reason);
    }

    [Fact]
    public async Task A_child_that_sets_the_config_blocked_event_is_killed_at_once_and_the_third_such_start_rolls_back_with_config_errors()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.ConfigBlocked(NewGate()), Step.ConfigBlocked(NewGate()), Step.ConfigBlocked(NewGate()));
        var handoff = new FakeHandoff();
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, rollbackTo: Previous, rejected: rejected);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 3);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        // No wait of 120 s: the clock moved only for the backoffs.
        Assert.Equal(
            [
                "superviseChildStarted",
                "superviseChildConfigBlocked",
                "supervisorChildExited",
                "superviseChildStarted",
                "superviseChildConfigBlocked",
                "supervisorChildExited",
                "superviseChildStarted",
                "superviseChildConfigBlocked",
                "superviseRollback",
                "superviseVersionRejected",
                "superviseTaskRepointed",
                "superviseRolledBack",
            ],
            log.Messages());
        var blocked = log.Entries.First(entry => entry.Msg == "superviseChildConfigBlocked");
        Assert.Equal(LogLevel.Warn, blocked.Level);
        Assert.Equal(100, blocked.Data!["pid"]);
        Assert.All(launcher.Children, child => Assert.True(child.Killed));
        Assert.DoesNotContain("superviseChildNotReady", log.Messages());
        Assert.Equal(RejectedVersions.ConfigErrors, log.Entries.Single(entry => entry.Msg == "superviseVersionRejected").Data!["reason"]);
        Assert.Equal(RejectedVersions.ConfigErrors, Assert.Single(RejectedEntries(rejected)).Reason);
    }

    [Theory]
    [InlineData(1, 1, 6, RejectedVersions.ConfigErrors)]
    [InlineData(6, 6, 1, RejectedVersions.NotReady)]
    public async Task The_reason_is_the_one_of_the_start_that_gave_the_rollback(int first, int second, int third, string expected)
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(first), Step.Exit(second), Step.Exit(third));
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, new FakeHandoff(), rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(expected, Assert.Single(RejectedEntries(rejected)).Reason);
        Assert.Equal(expected, log.Entries.Single(entry => entry.Msg == "superviseVersionRejected").Data!["reason"]);
    }

    [Fact]
    public async Task A_start_that_throws_gives_the_reason_not_ready()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(6), Step.Exit(6), Step.Throw(new InvalidOperationException("no start")));
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, new FakeHandoff(), rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RejectedVersions.NotReady, Assert.Single(RejectedEntries(rejected)).Reason);
    }

    [Fact]
    public async Task When_readiness_and_the_config_blocked_event_are_both_set_the_readiness_wins_and_the_child_lives()
    {
        var time = new CountingTimeProvider();
        var gate = NewGate();
        var launcher = new FakeLauncher(Step.ConfigBlockedAndReady(gate));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rollbackTo: Previous);
        await WaitUntil(() => log.Messages().Contains("superviseProbationEnded"));
        gate.SetResult(0);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.False(launcher.Children[0].Killed);
        Assert.DoesNotContain("superviseChildConfigBlocked", log.Messages());
        Assert.DoesNotContain("superviseRollback", log.Messages());
    }

    [Fact]
    public async Task A_child_that_sets_the_config_blocked_event_and_ends_by_itself_with_code_0_is_a_failed_start_with_config_errors()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.ConfigBlockedExit(0), Step.ConfigBlockedExit(0), Step.ConfigBlockedExit(0));
        var rejected = new FakeRejected();
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, new FakeHandoff(), rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RollbackSequence, log.Messages());
        Assert.Equal(RejectedVersions.ConfigErrors, Assert.Single(RejectedEntries(rejected)).Reason);
    }

    [Fact]
    public async Task Without_probation_the_config_blocked_event_changes_nothing_and_the_child_lives()
    {
        var time = new CountingTimeProvider();
        var gate = NewGate();
        var launcher = new FakeLauncher(Step.ConfigBlocked(gate));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        await WaitUntil(() => launcher.Children.Count == 1);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(launcher.Children[0].Killed);
        gate.SetResult(6);

        Assert.Equal(6, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(["superviseChildStarted", "superviseChildExited"], log.Messages());
    }

    [Fact]
    public async Task Without_probation_code_6_ends_the_supervisor_with_code_6()
    {
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.Exit(6)), log, new CountingTimeProvider(), CancellationToken.None)
            .WaitAsync(Patience, TestContext.Current.CancellationToken);

        Assert.Equal(6, code);
        Assert.Equal(["superviseChildStarted", "superviseChildExited"], log.Messages());
    }

    // The list on a new rejection.

    [Fact]
    public async Task A_new_rejection_replaces_the_old_entry_of_the_version_in_the_same_place()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(6), Step.Exit(6), Step.Exit(6));
        var rejected = RejectedWith(RejectedEntry("1.2.3", RejectedVersions.NotReady, new DateTimeOffset(1990, 1, 1, 0, 0, 0, TimeSpan.Zero), failedStarts: 1), RejectedEntry("2.0.0", RejectedVersions.NotReady));
        var log = new RecordingLog();

        var run = await RunTwoFailuresThen(launcher, log, time, new FakeHandoff(), rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var list = RejectedEntries(rejected);
        Assert.Equal(["1.2.3", "2.0.0"], list.Select(entry => entry.Version));
        Assert.Equal(RejectedVersions.ConfigErrors, list[0].Reason);
        Assert.Equal(3, list[0].FailedStarts);
        Assert.True(list[0].RejectedAt > new DateTimeOffset(1990, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal(RejectedVersions.NotReady, list[1].Reason);
    }

    // The restart after a choice on the config error screen (AD-24, ticket 4.4).

    [Fact]
    public async Task Code_19_starts_the_next_child_at_once_and_leaves_the_backoff_as_it_was()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(19), Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None);
        // The third child starts without a move of the clock after the code 19 of the second.
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 3);
        await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 4);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var requested = log.Entries.Single(entry => entry.Msg == "superviseChildRestartRequested");
        Assert.Equal(LogLevel.Info, requested.Level);
        Assert.Equal((101, 19), ((int)requested.Data!["pid"]!, (int)requested.Data["exitCode"]!));
        var attempts = log.Entries.Where(entry => entry.Msg == "supervisorChildExited").Select(entry => (int)entry.Data!["attempt"]!).ToArray();
        Assert.Equal(attempts[0] + 1, attempts[1]);
        Assert.Equal(2, time.TimersCreated);
    }

    [Fact]
    public async Task The_first_readiness_after_code_19_removes_the_config_errors_entries_of_other_versions()
    {
        var rejected = RejectedWith(RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0), RejectedEntry("2.0.0", RejectedVersions.NotReady, T0));
        var config = new FakeConfigStamp { Value = T0.AddHours(-1) };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.Exit(19), Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rejected: rejected, config: config);

        Assert.Equal(["2.0.0"], RejectedEntries(rejected).Select(entry => entry.Version));
        var cleared = log.Entries.Single(entry => entry.Msg == "superviseRejectCleared");
        Assert.Equal(["1.2.5"], (string[])cleared.Data!["versions"]!);
        Assert.Equal(RejectedVersions.ConfigRecovered, cleared.Data["reason"]);
    }

    [Fact]
    public async Task The_mark_of_code_19_stays_through_a_child_that_fails_before_readiness()
    {
        var time = new CountingTimeProvider();
        var rejected = RejectedWith(RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0));
        var config = new FakeConfigStamp { Value = T0.AddHours(-1) };
        var launcher = new FakeLauncher(Step.Exit(19), Step.Exit(-1), Step.ReadyExit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rejected: rejected, config: config);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 3);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Empty(RejectedEntries(rejected));
        Assert.Equal(RejectedVersions.ConfigRecovered, log.Entries.Single(entry => entry.Msg == "superviseRejectCleared").Data!["reason"]);
    }

    [Fact]
    public async Task Code_19_without_a_readiness_leaves_the_list()
    {
        var rejected = RejectedWith(RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0));

        await Run(new FakeLauncher(Step.Exit(19), Step.Exit(19), Step.Exit(0)), new RecordingLog(), new FakeTimeProvider(), CancellationToken.None, rejected: rejected);

        Assert.Empty(rejected.Written);
    }

    [Fact]
    public async Task The_mark_of_code_19_goes_with_the_first_readiness()
    {
        var time = new CountingTimeProvider();
        var rejected = RejectedWith(RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0));
        var launcher = new FakeLauncher(Step.Exit(19), Step.ReadyExit(-1), Step.ReadyExit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rejected: rejected);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        Assert.Empty(RejectedEntries(rejected));
        rejected.Text = RejectedVersions.Serialize([RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0)]);
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(["1.2.5"], RejectedEntries(rejected).Select(entry => entry.Version));
    }

    [Fact]
    public async Task The_end_of_the_session_wins_over_code_19()
    {
        var sessionEnd = new SessionEndLatch();
        var launcher = new FakeLauncher(Step.Exit(19)) { BeforeStart = () => sessionEnd.TrySet(SessionEndReason.Logoff) };
        var log = new RecordingLog();

        var code = await Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, sessionEnd: sessionEnd)
            .WaitAsync(Patience, TestContext.Current.CancellationToken);

        Assert.Equal(19, code);
        Assert.Single(launcher.Starts);
        Assert.DoesNotContain("superviseChildRestartRequested", log.Messages());
        Assert.Contains("superviseSessionEnded", log.Messages());
    }

    [Fact]
    public async Task On_probation_code_19_is_a_failed_start_as_any_other_end()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(19), Step.ReadyExit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rollbackTo: Previous);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.DoesNotContain("superviseChildRestartRequested", log.Messages());
    }

    // The list on readiness.

    [Fact]
    public async Task On_readiness_the_entry_of_the_running_version_goes_before_the_cleanup()
    {
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3", "2.0.0"] };
        var rejected = RejectedWith(RejectedEntry("1.2.3", RejectedVersions.NotReady), RejectedEntry("2.0.0", RejectedVersions.NotReady));
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rejected: rejected, folders: folders);

        Assert.Equal(0, code);
        Assert.Equal(["2.0.0"], RejectedEntries(rejected).Select(entry => entry.Version));
        Assert.Single(rejected.Written);
        var messages = log.Messages();
        Assert.True(messages.IndexOf("superviseChildReady") < messages.IndexOf("superviseRejectCleared"));
        Assert.True(messages.IndexOf("superviseRejectCleared") < messages.IndexOf("superviseCleanup"));
        var cleared = log.Entries.Single(entry => entry.Msg == "superviseRejectCleared");
        Assert.Equal(LogLevel.Info, cleared.Level);
        Assert.Equal(["1.2.3"], (string[])cleared.Data!["versions"]!);
        Assert.Equal(RejectedVersions.VersionReady, cleared.Data["reason"]);
        // The folder of the running version is never deleted as a rejected one; 2.0.0 stays on the list and goes as before.
        Assert.DoesNotContain(@"C:\install\1.2.3", folders.Deleted);
        Assert.Contains(@"C:\install\2.0.0", folders.Deleted);
    }

    [Fact]
    public async Task A_list_that_cannot_be_written_on_readiness_is_a_warning_and_the_cleanup_still_runs()
    {
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3", "2.0.0"] };
        var rejected = RejectedWith(RejectedEntry("1.2.3", RejectedVersions.NotReady));
        rejected.WriteError = new IOException("locked");
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rejected: rejected, folders: folders);

        Assert.Equal(0, code);
        var warn = log.Entries.Single(entry => entry.Msg == "superviseRejectClearFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(["1.2.3"], (string[])warn.Data!["versions"]!);
        Assert.DoesNotContain("superviseRejectCleared", log.Messages());
        Assert.Contains("superviseCleanup", log.Messages());
    }

    [Fact]
    public async Task On_readiness_a_config_errors_entry_older_than_the_config_goes_and_its_higher_version_stays_on_the_disk()
    {
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3", "1.2.5"] };
        var rejected = RejectedWith(RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0));
        var config = new FakeConfigStamp { Value = T0.AddHours(1) };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rejected: rejected, folders: folders, config: config);

        Assert.Empty(RejectedEntries(rejected));
        var cleared = log.Entries.Single(entry => entry.Msg == "superviseRejectCleared");
        Assert.Equal(["1.2.5"], (string[])cleared.Data!["versions"]!);
        Assert.Equal(RejectedVersions.ConfigChanged, cleared.Data["reason"]);
        Assert.DoesNotContain(@"C:\install\1.2.5", folders.Deleted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(null)]
    public async Task On_readiness_a_config_errors_entry_stays_when_the_config_is_not_newer_than_the_rejection(int? configOffsetHours)
    {
        var rejected = RejectedWith(RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0));
        var original = rejected.Text;
        var config = new FakeConfigStamp { Value = configOffsetHours is { } hours ? T0.AddHours(hours) : null };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rejected: rejected, config: config);

        Assert.Empty(rejected.Written);
        Assert.Equal(original, rejected.Text);
        Assert.DoesNotContain("superviseRejectCleared", log.Messages());
    }

    [Fact]
    public async Task On_readiness_a_not_ready_entry_of_another_version_stays_and_its_folder_goes_as_before()
    {
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3", "2.0.0"] };
        var rejected = RejectedWith(RejectedEntry("2.0.0", RejectedVersions.NotReady, T0));
        var config = new FakeConfigStamp { Value = T0.AddDays(10) };

        await Run(new FakeLauncher(Step.ReadyExit(0)), new RecordingLog(), new FakeTimeProvider(), CancellationToken.None, rejected: rejected, folders: folders, config: config);

        Assert.Empty(rejected.Written);
        Assert.Equal(["2.0.0"], RejectedEntries(rejected).Select(entry => entry.Version));
        Assert.Contains(@"C:\install\2.0.0", folders.Deleted);
        Assert.Equal(0, config.Reads);
    }

    [Fact]
    public async Task Every_readiness_looks_at_the_list_so_a_second_readiness_after_a_config_change_removes_the_entry()
    {
        var time = new CountingTimeProvider();
        var rejected = RejectedWith(RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0));
        var config = new FakeConfigStamp();
        config.Values.Enqueue(T0.AddHours(-2));
        config.Values.Enqueue(T0.AddHours(3));
        var launcher = new FakeLauncher(Step.ReadyExit(-1), Step.ReadyExit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rejected: rejected, config: config);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        Assert.Equal(["1.2.5"], RejectedEntries(rejected).Select(entry => entry.Version));
        await SettleTimer(time, log);
        time.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Empty(RejectedEntries(rejected));
        Assert.Equal(1, log.Messages().Count(msg => msg == "superviseRejectCleared"));
        // The cleanup runs once per run, the check of the list on every readiness.
        Assert.Equal(1, log.Messages().Count(msg => msg == "superviseCleanup"));
    }

    [Fact]
    public async Task A_list_that_is_not_valid_JSON_is_never_written_over_on_readiness()
    {
        var rejected = new FakeRejected { Text = "{ not json" };
        var log = new RecordingLog();

        await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rejected: rejected);

        Assert.Empty(rejected.Written);
        Assert.Equal("{ not json", rejected.Text);
        Assert.Contains("rejectedVersionsUnreadable", log.Messages());
    }

    [Fact]
    public async Task A_missing_list_is_not_written_on_readiness()
    {
        var rejected = new FakeRejected();

        await Run(new FakeLauncher(Step.ReadyExit(0)), new RecordingLog(), new FakeTimeProvider(), CancellationToken.None, rejected: rejected);

        Assert.Empty(rejected.Written);
        Assert.Null(rejected.Text);
    }

    [Fact]
    public async Task A_config_time_that_throws_is_a_warning_and_the_entry_of_the_running_version_still_goes()
    {
        var rejected = RejectedWith(RejectedEntry("1.2.3", RejectedVersions.ConfigErrors, T0), RejectedEntry("1.2.5", RejectedVersions.ConfigErrors, T0));
        var config = new FakeConfigStamp { Error = new IOException("denied") };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new FakeTimeProvider(), CancellationToken.None, rejected: rejected, config: config);

        Assert.Equal(0, code);
        var warn = log.Entries.Single(entry => entry.Msg == "superviseConfigStampFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(["1.2.5"], RejectedEntries(rejected).Select(entry => entry.Version));
        Assert.Equal(RejectedVersions.VersionReady, log.Entries.Single(entry => entry.Msg == "superviseRejectCleared").Data!["reason"]);
    }

    [Fact]
    public async Task Without_an_installation_the_list_and_the_config_time_are_not_touched_on_readiness()
    {
        var rejected = RejectedWith(RejectedEntry("1.2.3", RejectedVersions.ConfigErrors, T0));
        var original = rejected.Text;
        var config = new FakeConfigStamp { Value = T0.AddDays(1) };

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), new RecordingLog(), new FakeTimeProvider(), CancellationToken.None, withoutInstall: true, rejected: rejected, config: config);

        Assert.Equal(0, code);
        Assert.Empty(rejected.Written);
        Assert.Equal(original, rejected.Text);
        Assert.Equal(0, config.Reads);
    }
}
