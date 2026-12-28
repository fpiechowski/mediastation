using System.ComponentModel;
using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// The end of <see cref="Supervise.SupervisorRun"/> on the shutdown event of <c>--shutdown</c> (AD-32, E06-REQ-03): no next child, code 0, and on probation
/// the probation file and the rejected list stay as they are.
/// </summary>
public partial class SupervisorRunTests
{
    private static FakeReadiness SetEvent()
    {
        var shutdown = new FakeReadiness();
        shutdown.Set();
        return shutdown;
    }

    [Fact]
    public async Task A_shutdown_event_that_is_set_at_the_start_starts_no_child()
    {
        var launcher = new FakeLauncher();
        var log = new RecordingLog();

        var code = await Run(launcher, log, new FakeTimeProvider(), CancellationToken.None, shutdown: SetEvent());

        Assert.Equal(0, code);
        Assert.Empty(launcher.Starts);
        Assert.Equal(["superviseShutdown"], log.Messages());
        Assert.Equal(LogLevel.Info, log.Entries[0].Level);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData((int)ExitCode.ApplyVersion)]
    public async Task A_child_that_ends_after_the_shutdown_event_is_not_started_again_and_starts_no_handoff(int childCode)
    {
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.WaitReady(gate));
        var shutdown = new FakeReadiness();
        var handoff = new FakeHandoff { Request = Supervise.HandoffRequest.Serialize("1.2.4") };
        var log = new RecordingLog();

        var run = Run(launcher, log, new FakeTimeProvider(), CancellationToken.None, handoff: handoff, shutdown: shutdown);
        await WaitUntil(() => log.Messages().Contains("superviseChildReady"));
        shutdown.Set();
        gate.SetResult(childCode);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Single(launcher.Starts);
        Assert.Empty(handoff.Calls);
        var last = log.Entries[^1];
        Assert.Equal("superviseShutdown", last.Msg);
        Assert.Equal(childCode, last.Data!["exitCode"]);
        Assert.DoesNotContain("supervisorChildExited", log.Messages());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_shutdown_event_ends_a_backoff_wait_without_the_next_start(bool startThrows)
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(startThrows ? Step.Throw(new Win32Exception("no file")) : Step.Exit(-1));
        var shutdown = new FakeReadiness();
        var log = new RecordingLog();

        var run = Run(launcher, log, time, CancellationToken.None, shutdown: shutdown);
        await WaitUntil(() => log.Messages().Any(msg => msg is "supervisorChildExited" or "superviseChildStartFailed"));
        await SettleTimer(time, log);
        shutdown.Set();

        // The clock does not move: only the event ends the wait.
        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Single(launcher.Starts);
        Assert.Equal("superviseShutdown", log.Entries[^1].Msg);
    }

    [Fact]
    public async Task A_start_that_throws_after_the_shutdown_event_is_no_failed_start()
    {
        var shutdown = new FakeReadiness();
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception("no file"))) { BeforeStart = shutdown.Set };
        var log = new RecordingLog();

        var code = await Run(launcher, log, new FakeTimeProvider(), CancellationToken.None, shutdown: shutdown);

        Assert.Equal(0, code);
        Assert.Equal(["superviseShutdown"], log.Messages());
    }

    [Fact]
    public async Task A_handoff_that_fails_after_the_shutdown_event_ends_the_run_and_restores_the_task()
    {
        var shutdown = new FakeReadiness();
        var handoff = new FakeHandoff
        {
            Request = Supervise.HandoffRequest.Serialize("1.2.4"),
            ExitedAtStart = 0,
            ReadyWhen = _ =>
            {
                shutdown.Set();
                return false;
            },
        };
        var launcher = new FakeLauncher(Step.ReadyExit((int)ExitCode.ApplyVersion));
        var log = new RecordingLog();

        var code = await Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, shutdown: shutdown);

        Assert.Equal(0, code);
        Assert.Single(launcher.Starts);
        Assert.StartsWith(@"repoint MediaStation-Test|C:\install\1.2.3\", handoff.Calls[^1], StringComparison.Ordinal);
        Assert.Contains("superviseHandoffFailed", log.Messages());
        Assert.Equal("superviseShutdown", log.Entries[^1].Msg);
        Assert.DoesNotContain("supervisorChildExited", log.Messages());
    }

    [Fact]
    public async Task A_shutdown_on_probation_leaves_the_probation_file_and_the_rejected_list_as_they_are()
    {
        // Two failed starts in the file: one more would roll back.
        var probation = new FakeProbation { Text = Supervise.ProbationFile.Serialize(new Supervise.ProbationRecord("1.2.3", Previous, 2)) };
        var rejected = new FakeRejected();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.Wait(gate));
        var shutdown = new FakeReadiness();
        var handoff = new FakeHandoff();
        var log = new RecordingLog();

        var run = Run(launcher, log, new CountingTimeProvider(), CancellationToken.None, handoff: handoff, rejected: rejected, probation: probation, shutdown: shutdown);
        await WaitUntil(() => log.Messages().Contains("superviseChildStarted"));
        var (text, written, deletes) = (probation.Text, probation.Written.Count, probation.Deletes);
        shutdown.Set();
        gate.SetResult(0);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Equal(text, probation.Text);
        Assert.Equal(written, probation.Written.Count);
        Assert.Equal(deletes, probation.Deletes);
        Assert.Empty(rejected.Written);
        Assert.Empty(handoff.Calls);
        Assert.DoesNotContain("superviseRollback", log.Messages());
    }
}
