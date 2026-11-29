using System.ComponentModel;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>
/// The probation file in <see cref="SupervisorRun"/> (AD-17, ticket 14.3, DW-328): every row of the I/O matrix of the plan, with the order of the port calls and of the log entries.
/// A restart of Windows is a new supervisor that has no flag and finds the file. The clock is a fake one, so the limit of 120 s and the pauses cost no time.
/// </summary>
public partial class SupervisorRunTests
{
    private static string ProbationText(string version = "1.2.3", string rollbackTo = Previous, int failedStarts = 0) =>
        ProbationFile.Serialize(new ProbationRecord(version, rollbackTo, failedStarts));

    private static int[] WrittenCounts(FakeProbation probation) =>
        probation.Written.Select(text => Assert.IsType<RequestParse<ProbationRecord>.Parsed>(ProbationFile.Parse(text)).Value.FailedStarts).ToArray();

    private static ProbationRecord WrittenRecord(string text) =>
        Assert.IsType<RequestParse<ProbationRecord>.Parsed>(ProbationFile.Parse(text)).Value;

    /// <summary>Starts a supervisor without the flag (the action of the task) and moves it through <paramref name="failures"/> backoffs; the run ends by itself after them.</summary>
    private static async Task<Task<int>> RunFromFileThrough(
        int failures,
        FakeLauncher launcher,
        RecordingLog log,
        CountingTimeProvider time,
        FakeHandoff handoff,
        FakeProbation probation,
        FakeRejected? rejected = null,
        string? rollbackTo = null)
    {
        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, rollbackTo: rollbackTo, rejected: rejected ?? new FakeRejected(), probation: probation);
        for (var failure = 1; failure <= failures; failure++)
        {
            await AdvanceThroughFailure(time, log, launcher, failure, expectedStarts: failure + 1);
        }

        return run;
    }

    // Restart of Windows: the supervisor has only --supervise and the file of its version.

    [Fact]
    public async Task A_restart_with_the_file_of_the_current_version_resumes_the_probation_and_the_third_failed_start_in_all_rolls_back()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var rejected = new FakeRejected();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0), Calls = handoff.Calls };
        var log = new RecordingLog();

        var run = await RunFromFileThrough(2, launcher, log, time, handoff, probation, rejected);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(["superviseProbationResumed", .. RollbackSequence], log.Messages());
        var resumed = log.Entries.Single(entry => entry.Msg == "superviseProbationResumed");
        Assert.Equal(LogLevel.Info, resumed.Level);
        Assert.Equal("1.2.3", resumed.Data!["version"]);
        Assert.Equal(Previous, resumed.Data["rollbackTo"]);
        Assert.Equal(0, resumed.Data["failedStarts"]);
        Assert.Equal([1, 2, 3], WrittenCounts(probation));
        Assert.All(probation.Written, text => Assert.Equal(("1.2.3", Previous), (WrittenRecord(text).Version, WrittenRecord(text).RollbackTo)));
        Assert.Equal(
            [
                @"repoint MediaStation-Test|C:\install\1.2.2\MediaStation.exe|--supervise|C:\install\1.2.2",
                @"start C:\install\1.2.2\MediaStation.exe|C:\install\1.2.2|--supervise",
            ],
            handoff.Calls.Where(call => !call.StartsWith("probation", StringComparison.Ordinal)));
        var list = Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(Assert.Single(rejected.Written))).Value;
        Assert.Equal(["1.2.3"], list.Select(entry => entry.Version));
        Assert.Equal(3, launcher.Starts.Count);
    }

    [Fact]
    public async Task A_count_of_one_in_the_file_gives_the_rollback_at_the_second_failed_start_and_the_file_goes_after_the_proof_of_life()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 1), Calls = handoff.Calls };
        var log = new RecordingLog();

        var run = await RunFromFileThrough(1, launcher, log, time, handoff, probation);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(
            [
                "superviseProbationResumed",
                "superviseChildStarted",
                "supervisorChildExited",
                "superviseChildStarted",
                "superviseRollback",
                "superviseVersionRejected",
                "superviseTaskRepointed",
                "superviseRolledBack",
            ],
            log.Messages());
        Assert.Equal(1, log.Entries.Single(entry => entry.Msg == "superviseProbationResumed").Data!["failedStarts"]);
        Assert.Equal([2, 3], WrittenCounts(probation));
        Assert.Equal(1, probation.Deletes);
        Assert.Null(probation.Text);
        // Every failed start writes the count before the backoff or the rollback; the file goes only after the new supervisor lives.
        Assert.Equal(
            [
                $"probation write {ProbationText(failedStarts: 2)}",
                $"probation write {ProbationText(failedStarts: 3)}",
                @"repoint MediaStation-Test|C:\install\1.2.2\MediaStation.exe|--supervise|C:\install\1.2.2",
                @"start C:\install\1.2.2\MediaStation.exe|C:\install\1.2.2|--supervise",
                "probation delete",
            ],
            handoff.Calls);
    }

    [Fact]
    public async Task A_count_of_two_in_the_file_rolls_back_at_the_first_failed_start()
    {
        var launcher = new FakeLauncher(Step.Exit(-1));
        var handoff = new FakeHandoff();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2) };
        var log = new RecordingLog();

        var code = await Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, probation: probation);

        Assert.Equal(0, code);
        Assert.Single(launcher.Starts);
        Assert.Equal([3], WrittenCounts(probation));
        var rollback = log.Entries.Single(entry => entry.Msg == "superviseRollback");
        Assert.Equal(3, rollback.Data!["failedStarts"]);
        Assert.Equal(Previous, rollback.Data["toVersion"]);
        Assert.Contains("superviseRolledBack", log.Messages());
    }

    [Fact]
    public async Task A_count_above_the_limit_in_the_file_is_cut_to_three_and_the_first_failed_start_rolls_back()
    {
        var launcher = new FakeLauncher(Step.Exit(-1));
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 7) };
        var log = new RecordingLog();

        var code = await Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(3, log.Entries.Single(entry => entry.Msg == "superviseProbationResumed").Data!["failedStarts"]);
        Assert.Equal([3], WrittenCounts(probation));
        Assert.Equal(3, log.Entries.Single(entry => entry.Msg == "superviseRollback").Data!["failedStarts"]);
    }

    [Fact]
    public async Task A_start_that_throws_after_a_restart_counts_and_writes_too()
    {
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception("no")));
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2) };
        var log = new RecordingLog();

        var code = await Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal([3], WrittenCounts(probation));
        Assert.DoesNotContain("pid", log.Entries.Single(entry => entry.Msg == "superviseRollback").Data!.Keys);
    }

    // The first readiness.

    [Theory]
    [InlineData(null)]
    [InlineData(Previous)]
    public async Task The_first_readiness_deletes_the_file_once_before_the_cleanup_and_the_next_start_has_no_probation(string? flag)
    {
        var time = new CountingTimeProvider();
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3"] };
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 1), Calls = folders.Calls };
        var launcher = new FakeLauncher(Step.ReadyExit(-1), Step.ReadyExit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, rollbackTo: flag, folders: folders, probation: probation);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(1, probation.Deletes);
        Assert.Null(probation.Text);
        Assert.Equal("probation delete", folders.Calls[0]);
        Assert.StartsWith("busy ", folders.Calls[1], StringComparison.Ordinal);
        Assert.Equal(1, log.Messages().Count(msg => msg == "superviseProbationEnded"));

        // The next supervisor of this version finds no file: no probation, no write.
        var next = new FakeProbation { Text = probation.Text };
        var nextLauncher = new FakeLauncher(Step.Exit(-1), Step.Exit(0));
        var nextLog = new RecordingLog();
        var nextTime = new CountingTimeProvider();
        var nextRun = Run(nextLauncher, nextLog, nextTime, CancellationToken.None, probation: next);
        await AdvanceThroughFailure(nextTime, nextLog, nextLauncher, failures: 1, expectedStarts: 2);
        Assert.Equal(0, await nextRun.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Empty(next.Written);
        Assert.DoesNotContain("superviseProbationResumed", nextLog.Messages());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{\"schemaVersion\":2,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}")]
    public async Task The_first_readiness_deletes_a_file_that_cannot_be_read_too(string text)
    {
        var probation = new FakeProbation { Text = text };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new CountingTimeProvider(), CancellationToken.None, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(1, probation.Deletes);
        Assert.Null(probation.Text);
        Assert.Contains("superviseProbationUnreadable", log.Messages());
    }

    [Fact]
    public async Task A_delete_that_fails_is_a_warning_and_the_cleanup_runs_all_the_same()
    {
        var folders = new FakeFolders { Names = ["1.2.2", "1.2.3"] };
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 1), DeleteError = new IOException("denied") };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new CountingTimeProvider(), CancellationToken.None, folders: folders, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(
            ["superviseProbationResumed", "superviseChildStarted", "superviseChildReady", "superviseProbationEnded", "superviseProbationDeleteFailed", "superviseCleanup", "superviseChildExited"],
            log.Messages());
        Assert.Equal(LogLevel.Warn, log.Entries.Single(entry => entry.Msg == "superviseProbationDeleteFailed").Level);
        Assert.NotEmpty(folders.Calls);
    }

    // No file, no flag, no installation.

    [Fact]
    public async Task Without_a_file_and_without_the_flag_nothing_is_written_and_the_entries_and_codes_are_those_of_the_base()
    {
        var time = new CountingTimeProvider();
        var handoff = new FakeHandoff();
        var probation = new FakeProbation();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();

        var run = await RunFromFileThrough(4, launcher, log, time, handoff, probation);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Empty(probation.Written);
        Assert.Equal(0, probation.Deletes);
        Assert.Empty(handoff.Calls);
        Assert.DoesNotContain("superviseRollback", log.Messages());
        Assert.DoesNotContain(log.Messages(), msg => msg.StartsWith("superviseProbation", StringComparison.Ordinal));
        Assert.Equal([1, 2, 3, 4], log.Entries.Where(entry => entry.Msg == "supervisorChildExited").Select(entry => entry.Data!["attempt"]));
    }

    [Fact]
    public async Task Without_an_installation_the_file_is_neither_read_nor_written_nor_deleted()
    {
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2) };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new CountingTimeProvider(), CancellationToken.None, withoutInstall: true, rollbackTo: Previous, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(0, probation.Reads);
        Assert.Empty(probation.Written);
        Assert.Equal(0, probation.Deletes);
        Assert.DoesNotContain("superviseProbationEnded", log.Messages());
    }

    // The flag.

    [Fact]
    public async Task The_flag_without_a_file_writes_the_file_at_the_start_and_the_probation_goes_on_as_before()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var probation = new FakeProbation();
        var log = new RecordingLog();

        var run = await RunFromFileThrough(2, launcher, log, time, handoff, probation, rollbackTo: Previous);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RollbackSequence, log.Messages());
        Assert.Equal(new ProbationRecord("1.2.3", Previous, 0), WrittenRecord(probation.Written[0]));
        Assert.Equal([0, 1, 2, 3], WrittenCounts(probation));
    }

    [Fact]
    public async Task A_write_that_fails_is_a_warning_and_the_probation_of_the_flag_goes_on()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var probation = new FakeProbation { WriteError = new IOException("disk full") };
        var log = new RecordingLog();

        var run = await RunFromFileThrough(2, launcher, log, time, handoff, probation, rollbackTo: Previous);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Contains("superviseRolledBack", log.Messages());
        var failed = log.Entries.Where(entry => entry.Msg == "superviseProbationWriteFailed").ToArray();
        Assert.Equal(4, failed.Length);
        Assert.All(failed, entry => Assert.Equal(LogLevel.Warn, entry.Level));
        Assert.Equal(0, failed[0].Data!["failedStarts"]);
        Assert.Equal("1.2.3", failed[0].Data!["version"]);
    }

    [Fact]
    public async Task The_flag_wins_over_a_file_with_another_version_to_go_back_to_and_the_count_starts_at_zero()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var probation = new FakeProbation { Text = ProbationText(rollbackTo: "1.2.1", failedStarts: 2) };
        var log = new RecordingLog();

        var run = await RunFromFileThrough(2, launcher, log, time, handoff, probation, rollbackTo: Previous);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(RollbackSequence, log.Messages());
        Assert.Equal(new ProbationRecord("1.2.3", Previous, 0), WrittenRecord(probation.Written[0]));
        Assert.Equal(Previous, log.Entries.Single(entry => entry.Msg == "superviseRollback").Data!["toVersion"]);
    }

    [Fact]
    public async Task The_flag_and_a_file_with_the_same_version_to_go_back_to_keep_the_count_and_write_nothing_at_the_start()
    {
        var launcher = new FakeLauncher(Step.Exit(-1));
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2) };
        var log = new RecordingLog();

        var code = await Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, rollbackTo: Previous, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal([3], WrittenCounts(probation));
        Assert.DoesNotContain("superviseProbationResumed", log.Messages());
    }

    // The file of another version.

    [Fact]
    public async Task The_file_of_another_version_is_deleted_with_an_entry_and_gives_no_probation_without_the_flag()
    {
        var launcher = new FakeLauncher(Step.Exit(0));
        var probation = new FakeProbation { Text = ProbationText(version: "1.2.4", rollbackTo: "1.2.3", failedStarts: 0) };
        var log = new RecordingLog();

        var code = await Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, probation: probation);

        Assert.Equal(0, code);
        var stale = log.Entries.Single(entry => entry.Msg == "superviseProbationStale");
        Assert.Equal(LogLevel.Info, stale.Level);
        Assert.Equal("1.2.4", stale.Data!["version"]);
        Assert.Equal(1, probation.Deletes);
        Assert.Empty(probation.Written);
        Assert.DoesNotContain("superviseProbationResumed", log.Messages());
        Assert.DoesNotContain("superviseRollback", log.Messages());
    }

    [Fact]
    public async Task The_file_of_another_version_is_deleted_and_the_flag_writes_a_new_file()
    {
        var launcher = new FakeLauncher(Step.Exit(0));
        var probation = new FakeProbation { Text = ProbationText(version: "1.2.4", rollbackTo: "1.2.3", failedStarts: 2) };
        var log = new RecordingLog();

        // Exit code 0 on probation is a failed start (count 1) and the supervisor restarts; a cancelled run ends it.
        using var cts = new CancellationTokenSource();
        var run = Run(launcher, log, new CountingTimeProvider(), cts.Token, rollbackTo: Previous, probation: probation);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));

        Assert.Equal(["superviseProbationStale"], log.Messages().Where(msg => msg.StartsWith("superviseProbation", StringComparison.Ordinal)));
        Assert.Equal(1, probation.Deletes);
        Assert.Equal(new ProbationRecord("1.2.3", Previous, 0), WrittenRecord(probation.Written[0]));
        Assert.Equal("probation delete", probation.Calls[0]);
    }

    [Fact]
    public async Task A_delete_of_a_stale_file_that_fails_is_a_warning_and_the_run_goes_on()
    {
        var probation = new FakeProbation { Text = ProbationText(version: "1.2.4"), DeleteError = new IOException("denied") };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.Exit(0)), log, new CountingTimeProvider(), CancellationToken.None, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(["superviseProbationStale", "superviseProbationDeleteFailed"], log.Messages().Where(msg => msg.StartsWith("superviseProbation", StringComparison.Ordinal)));
    }

    // Reading.

    [Fact]
    public async Task A_read_that_throws_three_times_is_unreadable_after_two_pauses_of_200_ms_and_gives_no_probation()
    {
        var time = new CountingTimeProvider();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2), ReadFailures = 3 };
        var launcher = new FakeLauncher(Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, probation: probation);
        for (var pause = 1; pause <= 2; pause++)
        {
            await WaitUntil(() => time.ProbationRetryTimersCreated >= pause);
            Assert.Equal(pause, probation.Reads);
            time.Advance(SupervisorRun.ProbationReadRetry);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(3, probation.Reads);
        Assert.Equal(2, time.ProbationRetryTimersCreated);
        var unreadable = log.Entries.Single(entry => entry.Msg == "superviseProbationUnreadable");
        Assert.Equal(LogLevel.Warn, unreadable.Level);
        Assert.Equal("readFailed", unreadable.Data!["reason"]);
        Assert.Empty(probation.Written);
        Assert.DoesNotContain("superviseRollback", log.Messages());
    }

    [Fact]
    public async Task A_read_that_works_at_the_third_try_resumes_the_probation()
    {
        var time = new CountingTimeProvider();
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2), ReadFailures = 2 };
        var launcher = new FakeLauncher(Step.Exit(-1));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, probation: probation);
        for (var pause = 1; pause <= 2; pause++)
        {
            await WaitUntil(() => time.ProbationRetryTimersCreated >= pause);
            time.Advance(SupervisorRun.ProbationReadRetry);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(3, probation.Reads);
        Assert.DoesNotContain("superviseProbationUnreadable", log.Messages());
        Assert.Contains("superviseProbationResumed", log.Messages());
        Assert.Contains("superviseRolledBack", log.Messages());
    }

    [Fact]
    public async Task A_read_that_throws_with_the_flag_gives_the_probation_of_the_flag_and_a_new_file()
    {
        var time = new CountingTimeProvider();
        var probation = new FakeProbation { ReadFailures = 3 };
        var launcher = new FakeLauncher(Step.Exit(0));
        using var cts = new CancellationTokenSource();
        var log = new RecordingLog();

        var run = Run(launcher, log, time, cts.Token, rollbackTo: Previous, probation: probation);
        for (var pause = 1; pause <= 2; pause++)
        {
            await WaitUntil(() => time.ProbationRetryTimersCreated >= pause);
            time.Advance(SupervisorRun.ProbationReadRetry);
        }

        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));

        Assert.Equal("readFailed", log.Entries.Single(entry => entry.Msg == "superviseProbationUnreadable").Data!["reason"]);
        Assert.Equal(new ProbationRecord("1.2.3", Previous, 0), WrittenRecord(probation.Written[0]));
    }

    [Theory]
    [InlineData("{ not json", "notJson")]
    [InlineData("[]", "notAnObject")]
    [InlineData("{\"schemaVersion\":2,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "badSchemaVersion")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"x\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "invalidVersionName")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"x\",\"failedStarts\":0}", "invalidRollbackTo")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":-1}", "badFailedStarts")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\"}", "badFailedStarts")]
    public async Task A_wrong_file_is_unreadable_at_once_and_three_failed_starts_give_only_the_backoff_and_no_rollback(string text, string reason)
    {
        var time = new CountingTimeProvider();
        var handoff = new FakeHandoff();
        var probation = new FakeProbation { Text = text };
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();

        var run = await RunFromFileThrough(3, launcher, log, time, handoff, probation);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var unreadable = log.Entries.Single(entry => entry.Msg == "superviseProbationUnreadable");
        Assert.Equal(LogLevel.Warn, unreadable.Level);
        Assert.Equal(reason, unreadable.Data!["reason"]);
        Assert.Equal(1, probation.Reads);
        Assert.Equal(0, time.ProbationRetryTimersCreated);
        Assert.DoesNotContain("superviseRollback", log.Messages());
        Assert.Empty(handoff.Calls);
        Assert.Empty(probation.Written);
        Assert.Equal(0, probation.Deletes);
        Assert.Equal(text, probation.Text);
    }

    [Fact]
    public async Task A_wrong_file_with_the_flag_gives_the_probation_of_the_flag_and_is_written_again()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1));
        var handoff = new FakeHandoff();
        var probation = new FakeProbation { Text = "{ not json" };
        var log = new RecordingLog();

        var run = await RunFromFileThrough(2, launcher, log, time, handoff, probation, rollbackTo: Previous);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(["superviseProbationUnreadable", .. RollbackSequence], log.Messages());
        Assert.Equal(new ProbationRecord("1.2.3", Previous, 0), WrittenRecord(probation.Written[0]));
        Assert.Equal([0, 1, 2, 3], WrittenCounts(probation));
    }

    // The handoff.

    [Fact]
    public async Task A_handoff_writes_the_file_of_the_new_version_before_the_task_is_pointed_at_it()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        var probation = new FakeProbation { Calls = handoff.Calls };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion)), log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(
            [
                "read 5000",
                $"probation write {ProbationText(version: "1.2.4", rollbackTo: "1.2.3", failedStarts: 0)}",
                @"repoint MediaStation-Test|C:\install\1.2.4\MediaStation.exe|--supervise|C:\install\1.2.4",
                @"start C:\install\1.2.4\MediaStation.exe|C:\install\1.2.4|--supervise --rollback-to 1.2.3",
            ],
            handoff.Calls);
        Assert.Equal(0, probation.Deletes);
        Assert.Equal(["superviseHandoffRequested", "superviseTaskRepointed", "superviseHandoff"], HandoffEntries(log));
    }

    [Fact]
    public async Task A_handoff_whose_file_cannot_be_written_is_a_warning_and_the_handoff_goes_on()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        var probation = new FakeProbation { WriteError = new IOException("disk full") };
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion)), log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(["superviseHandoffRequested", "superviseProbationWriteFailed", "superviseTaskRepointed", "superviseHandoff"], HandoffEntries(log));
        var warn = log.Entries.Single(entry => entry.Msg == "superviseProbationWriteFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal("1.2.4", warn.Data!["version"]);
        Assert.Equal(0, probation.Deletes);
    }

    [Fact]
    public async Task A_handoff_whose_task_cannot_be_repointed_deletes_the_file_because_the_task_points_at_the_current_version()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        handoff.RepointErrors.Enqueue(new InvalidOperationException("denied"));
        var probation = new FakeProbation { Calls = handoff.Calls };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, probation: probation);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal("taskRepointFailed", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
        Assert.Equal(
            [
                "read 5000",
                $"probation write {ProbationText(version: "1.2.4", rollbackTo: "1.2.3", failedStarts: 0)}",
                @"repoint MediaStation-Test|C:\install\1.2.4\MediaStation.exe|--supervise|C:\install\1.2.4",
                "probation delete",
            ],
            handoff.Calls);
        Assert.Null(probation.Text);
    }

    [Theory]
    [InlineData("startFailed")]
    [InlineData("newSupervisorExited")]
    public async Task A_handoff_whose_new_supervisor_fails_deletes_the_file_after_the_task_is_pointed_back(string reason)
    {
        var handoff = reason == "startFailed"
            ? new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), StartError = new Win32Exception("no") }
            : new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ExitedAtStart = 10, ReadyWhen = _ => false };
        var probation = new FakeProbation { Calls = handoff.Calls };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, probation: probation);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(reason, log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
        Assert.StartsWith("probation write", handoff.Calls[1], StringComparison.Ordinal);
        Assert.Equal(@"repoint MediaStation-Test|C:\install\1.2.3\MediaStation.exe|--supervise|C:\install\1.2.3", handoff.Calls[^2]);
        Assert.Equal("probation delete", handoff.Calls[^1]);
        Assert.Null(probation.Text);
    }

    [Fact]
    public async Task A_handoff_whose_new_supervisor_gives_no_proof_in_thirty_seconds_deletes_the_file_after_the_task_is_pointed_back()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), ReadyWhen = _ => false };
        var probation = new FakeProbation { Calls = handoff.Calls };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, probation: probation);
        await time.AdvancePollsAsync(120);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal("newSupervisorTimeout", log.Entries.Single(entry => entry.Msg == "superviseHandoffFailed").Data!["reason"]);
        Assert.Equal("probation delete", handoff.Calls[^1]);
        Assert.Null(probation.Text);
    }

    [Fact]
    public async Task A_handoff_whose_task_cannot_be_pointed_back_keeps_the_file_because_the_task_points_at_the_new_version()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), StartError = new Win32Exception("no") };
        handoff.RepointErrors.Enqueue(null);
        handoff.RepointErrors.Enqueue(new InvalidOperationException("denied"));
        var probation = new FakeProbation { Calls = handoff.Calls };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, probation: probation);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Contains("superviseTaskRestoreFailed", log.Messages());
        Assert.Equal(0, probation.Deletes);
        Assert.Equal(ProbationText(version: "1.2.4", rollbackTo: "1.2.3", failedStarts: 0), probation.Text);
    }

    [Theory]
    [InlineData("noRequest")]
    [InlineData("noExe")]
    public async Task A_handoff_that_is_refused_before_the_switch_writes_no_file(string reason)
    {
        var handoff = reason == "noRequest"
            ? new FakeHandoff()
            : new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4"), Exists = _ => false };
        var probation = new FakeProbation();
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, probation: probation);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Empty(probation.Written);
        Assert.Equal(0, probation.Deletes);
    }

    // The rollback.

    [Theory]
    [InlineData("noExe")]
    [InlineData("sameVersion")]
    [InlineData("noTaskName")]
    public async Task A_rollback_that_the_plan_refuses_ends_the_probation_and_deletes_the_file(string reason)
    {
        var handoff = new FakeHandoff();
        InstallContext? install = null;
        var text = ProbationText(failedStarts: 0);
        if (reason == "noExe")
        {
            handoff.Exists = _ => false;
        }
        else if (reason == "sameVersion")
        {
            text = ProbationText(rollbackTo: "1.2.3", failedStarts: 0);
        }
        else
        {
            install = DefaultInstall with { TaskName = null };
        }

        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(0));
        var probation = new FakeProbation { Text = text };
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, install: install, probation: probation);
        for (var failures = 1; failures <= 4; failures++)
        {
            await AdvanceThroughFailure(time, log, launcher, failures, expectedStarts: failures + 1);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(reason, log.Entries.Single(entry => entry.Msg == "superviseRollbackFailed").Data!["reason"]);
        Assert.Equal(1, probation.Deletes);
        Assert.Null(probation.Text);
        Assert.Equal([1, 2, 3], WrittenCounts(probation));
    }

    [Theory]
    [InlineData("startFailed")]
    [InlineData("taskRepointFailed")]
    [InlineData("newSupervisorExited")]
    public async Task A_rollback_that_fails_for_a_transient_cause_keeps_the_file_with_the_count_at_the_limit_and_the_next_failed_start_tries_again(string reason)
    {
        var handoff = reason switch
        {
            "startFailed" => new FakeHandoff { StartError = new Win32Exception("no") },
            "newSupervisorExited" => new FakeHandoff { ExitedAtStart = 10, ReadyWhen = _ => false },
            _ => new FakeHandoff(),
        };
        if (reason == "taskRepointFailed")
        {
            handoff.RepointErrors.Enqueue(new InvalidOperationException("denied"));
            handoff.RepointErrors.Enqueue(new InvalidOperationException("denied"));
        }

        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0), Calls = handoff.Calls };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.Exit(-1), Step.ReadyExit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, probation: probation);
        for (var failures = 1; failures <= 4; failures++)
        {
            await AdvanceThroughFailure(time, log, launcher, failures, expectedStarts: failures + 1);
        }

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(2, log.Messages().Count(msg => msg == "superviseRollbackFailed"));
        Assert.All(log.Entries.Where(entry => entry.Msg == "superviseRollbackFailed"), entry => Assert.Equal(reason, entry.Data!["reason"]));

        // Every failed start writes its count; every transient failure writes the record again, because the supervisor of the old version may have deleted it as stale.
        Assert.Equal([1, 2, 3, 3, 3, 3], WrittenCounts(probation));
        Assert.All(probation.Written, text => Assert.Equal(("1.2.3", Previous), (WrittenRecord(text).Version, WrittenRecord(text).RollbackTo)));
        // The only delete is the one of the first readiness, after the last start.
        Assert.Equal(1, probation.Deletes);
        Assert.Equal("probation delete", handoff.Calls[^1]);
        Assert.Equal(ProbationText(failedStarts: 3), probation.Written[^1]);
    }

    [Fact]
    public async Task The_first_readiness_without_a_file_and_without_the_flag_calls_the_delete_once_and_writes_nothing()
    {
        var probation = new FakeProbation();
        var log = new RecordingLog();

        var code = await Run(new FakeLauncher(Step.ReadyExit(0)), log, new CountingTimeProvider(), CancellationToken.None, probation: probation);

        Assert.Equal(0, code);
        Assert.Equal(1, probation.Deletes);
        Assert.Empty(probation.Written);
        Assert.DoesNotContain("superviseProbationDeleteFailed", log.Messages());
        Assert.DoesNotContain("superviseProbationEnded", log.Messages());
    }

    [Fact]
    public async Task A_resumed_probation_kills_a_child_that_is_not_ready_in_120_seconds_and_that_failed_start_rolls_back()
    {
        var time = new CountingTimeProvider();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.Wait(gate));
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 2) };
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, probation: probation);
        await WaitUntil(() => time.ReadinessTimersCreated >= 1 && launcher.Children.Count == 1);
        time.Advance(TimeSpan.FromSeconds(119));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(launcher.Children[0].Killed);
        time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.True(launcher.Children[0].Killed);
        Assert.Contains("superviseChildNotReady", log.Messages());
        Assert.Contains("superviseRolledBack", log.Messages());
        Assert.Equal([3], WrittenCounts(probation));
    }

    [Fact]
    public async Task A_file_that_a_failed_handoff_deleted_comes_back_with_the_next_failed_start_of_a_version_still_on_probation()
    {
        var handoff = new FakeHandoff { Request = HandoffRequest.Serialize("1.2.4") };
        handoff.RepointErrors.Enqueue(new InvalidOperationException("denied"));
        var probation = new FakeProbation { Text = ProbationText(failedStarts: 0) };
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Exit((int)ExitCode.ApplyVersion), Step.Exit(-1), Step.Exit(0));
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, handoff: handoff, probation: probation);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 3);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        // The handoff deleted the file once and the third failed start rolled back, which deletes it after the proof of life.
        Assert.Equal(2, probation.Deletes);
        Assert.Equal(
            [("1.2.4", "1.2.3", 0), ("1.2.3", Previous, 1), ("1.2.3", Previous, 2), ("1.2.3", Previous, 3)],
            probation.Written.Select(text => (WrittenRecord(text).Version, WrittenRecord(text).RollbackTo, WrittenRecord(text).FailedStarts)));
    }
}
