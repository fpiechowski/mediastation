using System.ComponentModel;
using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class SupervisorRunTests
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

        var code = await SupervisorRun.RunAsync(launcher, log, new FakeTimeProvider(), Exe, Folder, CancellationToken.None);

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

        var run = SupervisorRun.RunAsync(launcher, log, time, Exe, Folder, CancellationToken.None);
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

        var run = SupervisorRun.RunAsync(launcher, log, time, Exe, Folder, CancellationToken.None);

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
    public async Task A_child_that_lived_for_the_stable_period_resets_the_sequence()
    {
        var time = new CountingTimeProvider();
        var longLived = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeLauncher(Step.Exit(-1), Step.Exit(-1), Step.Wait(longLived), Step.Exit(0));
        var log = new RecordingLog();

        var run = SupervisorRun.RunAsync(launcher, log, time, Exe, Folder, CancellationToken.None);
        await AdvanceThroughFailure(time, log, launcher, failures: 1, expectedStarts: 2);
        await AdvanceThroughFailure(time, log, launcher, failures: 2, expectedStarts: 3);

        // The third child lives for 60 s (the threshold), then fails: the next failure is attempt 1 again.
        time.Advance(SupervisorBackoff.StableAfter);
        longLived.SetResult(-1);
        await AdvanceThroughFailure(time, log, launcher, failures: 3, expectedStarts: 4);

        Assert.Equal(0, await run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        var failures = log.Entries.Where(entry => entry.Msg == "supervisorChildExited").ToArray();
        Assert.Equal([1, 2, 1], failures.Select(entry => entry.Data!["attempt"]));
        Assert.Equal([1000, 2000, 1000], failures.Select(entry => entry.Data!["restartInMs"]));
    }

    [Fact]
    public async Task A_start_that_throws_is_logged_with_the_backoff_and_tried_again()
    {
        var time = new CountingTimeProvider();
        var launcher = new FakeLauncher(Step.Throw(new Win32Exception("no file")), Step.Throw(new FileNotFoundException("gone")), Step.Exit(0));
        var log = new RecordingLog();

        var run = SupervisorRun.RunAsync(launcher, log, time, Exe, Folder, CancellationToken.None);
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

        await SupervisorRun.RunAsync(launcher, new RecordingLog(), new FakeTimeProvider(), Exe, Folder, CancellationToken.None);

        Assert.Equal((Exe, Folder), Assert.Single(launcher.Starts));
    }

    [Fact]
    public async Task The_log_has_started_then_exited_with_the_pid_and_the_code()
    {
        var log = new RecordingLog();

        await SupervisorRun.RunAsync(new FakeLauncher(Step.Exit(6)) { FirstPid = 4242 }, log, new FakeTimeProvider(), Exe, Folder, CancellationToken.None);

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

        var run = SupervisorRun.RunAsync(launcher, log, time, Exe, Folder, CancellationToken.None);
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

        var run = SupervisorRun.RunAsync(launcher, log, time, Exe, Folder, cts.Token);
        await WaitUntil(() => log.Messages().Contains("supervisorChildExited"));
        await SettleTimer(time, log);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Patience, TestContext.Current.CancellationToken));
        Assert.Single(launcher.Starts);
    }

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

        public int TimersCreated => Volatile.Read(ref _timersCreated);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Interlocked.Increment(ref _timersCreated);
            return base.CreateTimer(callback, state, dueTime, period);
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

        public static Step Wait(TaskCompletionSource<int> gate) => new WaitStep(gate);
    }

    private sealed record ExitStep(int Code) : Step;

    private sealed record ThrowStep(Exception Error) : Step;

    private sealed record WaitStep(TaskCompletionSource<int> Gate) : Step;

    private sealed class FakeLauncher(params Step[] steps) : IChildLauncher
    {
        private readonly Queue<Step> _steps = new(steps);
        private readonly object _gate = new();

        public List<(string Exe, string Folder)> Starts { get; } = [];

        public List<FakeChild> Children { get; } = [];

        public int FirstPid { get; init; } = 100;

        public int StartedWhileAnotherWasAlive { get; private set; }

        public IChildProcess Start(string exePath, string workingDirectory)
        {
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
                var child = new FakeChild(FirstPid + Children.Count, task);
                Children.Add(child);
                return child;
            }
        }
    }

    private sealed class FakeChild(int id, Task<int> exit) : IChildProcess
    {
        public int Id { get; } = id;

        public bool Disposed { get; private set; }

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => exit;

        public void Dispose() => Disposed = true;
    }
}
