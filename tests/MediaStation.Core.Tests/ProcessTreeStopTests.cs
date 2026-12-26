using System.ComponentModel;
using MediaStation.App.Hosts;
using MediaStation.Core.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// <see cref="ProcessTreeStop"/>: the close-then-kill of a host's root process that <c>NativeAppHost</c> and <c>MoonlightHost</c> share. Fake
/// process, clock and log; the rows of the ticket 10.12 matrix.
/// </summary>
public class ProcessTreeStopTests
{
    private const string Src = "host";
    private const long Hwnd = 77;

    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan KillWait = TimeSpan.FromSeconds(7);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_window_that_closes_in_the_grace_ends_the_stop_without_a_kill_or_a_log_entry()
    {
        var rig = new Rig();
        rig.Process.ExitOnPostedClose = true;

        var graceful = await rig.CloseThenKillAsync(Hwnd, postClose: true);

        Assert.True(graceful);
        Assert.Equal([Hwnd], rig.Posted);
        Assert.Equal(0, rig.Process.CloseCalls);
        Assert.Equal(0, rig.Process.KillCalls);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task A_failed_post_falls_back_to_closing_the_main_window()
    {
        var rig = new Rig();
        rig.Process.ExitOnCloseMainWindow = true;

        var graceful = await rig.CloseThenKillAsync(Hwnd, postClose: false);

        Assert.True(graceful);
        Assert.Equal([Hwnd], rig.Posted);
        Assert.Equal(1, rig.Process.CloseCalls);
        Assert.Equal(0, rig.Process.KillCalls);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task Without_a_window_nothing_is_posted_and_the_main_window_is_closed()
    {
        var rig = new Rig();
        rig.Process.ExitOnCloseMainWindow = true;

        var graceful = await rig.CloseThenKillAsync(0, postClose: true);

        Assert.True(graceful);
        Assert.Empty(rig.Posted);
        Assert.Equal(1, rig.Process.CloseCalls);
        Assert.Equal(0, rig.Process.KillCalls);
    }

    [Fact]
    public async Task A_root_alive_after_the_grace_gets_its_tree_killed_without_a_log_entry()
    {
        var rig = new Rig();
        rig.Process.ExitOnKill = true;

        var stop = rig.StartCloseThenKill(Hwnd, postClose: true);
        await rig.Process.WaitingAsync(1, Ct);
        Assert.Equal(0, rig.Process.KillCalls);
        rig.Time.Advance(Grace);
        var graceful = await stop.WaitAsync(Ct);

        Assert.False(graceful);
        Assert.Equal(1, rig.Process.KillCalls);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task A_kill_that_does_not_end_the_root_logs_one_warning_with_the_pid_and_the_kill_wait()
    {
        var rig = new Rig();

        var stop = rig.StartCloseThenKill(Hwnd, postClose: true);
        await rig.Process.WaitingAsync(1, Ct);
        rig.Time.Advance(Grace);
        await rig.Process.WaitingAsync(2, Ct);
        rig.Time.Advance(KillWait - TimeSpan.FromSeconds(1));
        Assert.False(stop.IsCompleted);
        rig.Time.Advance(TimeSpan.FromSeconds(1));
        var graceful = await stop.WaitAsync(Ct);

        Assert.False(graceful);
        Assert.Equal(1, rig.Process.KillCalls);
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal(Src, entry.Src);
        Assert.Equal("processKillTimedOut", entry.Msg);
        Assert.Equal(rig.Process.Id, entry.Data?["pid"]);
        Assert.Equal(KillWait.TotalSeconds, entry.Data?["timeoutSeconds"]);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(Win32Exception))]
    public async Task A_process_that_cannot_be_observed_is_treated_as_not_exited_in_the_grace_and_is_killed_without_a_log_entry(Type exception)
    {
        var rig = new Rig();
        rig.Process.ThrowOnTimedWait = exception;

        var graceful = await rig.CloseThenKillAsync(Hwnd, postClose: true);

        Assert.False(graceful);
        Assert.Equal(1, rig.Process.KillCalls);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task Killing_the_tree_alone_waits_for_the_root_and_logs_when_the_wait_runs_out()
    {
        var rig = new Rig();

        var stop = ProcessTreeStop.KillTreeAndWaitAsync(rig.Process, rig.Time, rig.Log, Src, KillWait);
        await rig.Process.WaitingAsync(1, Ct);
        rig.Time.Advance(KillWait);
        await stop.WaitAsync(Ct);

        Assert.Equal(1, rig.Process.KillCalls);
        Assert.Equal(["processKillTimedOut"], rig.Log.Messages());

        var quiet = new Rig();
        quiet.Process.ExitOnKill = true;
        await ProcessTreeStop.KillTreeAndWaitAsync(quiet.Process, quiet.Time, quiet.Log, Src, KillWait);

        Assert.Equal(1, quiet.Process.KillCalls);
        Assert.Empty(quiet.Log.Entries);
    }

    [Theory]
    [InlineData(typeof(AggregateException))]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(Win32Exception))]
    public async Task A_tree_kill_that_throws_still_waits_for_the_root(Type thrown)
    {
        var rig = new Rig();
        rig.Process.KillThrows = (Exception)Activator.CreateInstance(thrown)!;

        var stop = ProcessTreeStop.KillTreeAndWaitAsync(rig.Process, rig.Time, rig.Log, Src, KillWait);

        Assert.False(stop.IsFaulted, $"the tree kill threw out of the wait: {stop.Exception?.InnerException?.GetType().Name}");
        await rig.Process.WaitingAsync(1, Ct);
        rig.Process.Exit();
        await stop.WaitAsync(Ct);
        Assert.Equal(1, rig.Process.KillCalls);
        Assert.Empty(rig.Log.Entries);
    }

    /// <summary>Ticket 3.5 review (DW-385): the time a slow tree kill takes comes out of the wait after it.</summary>
    [Fact]
    public async Task A_slow_tree_kill_shortens_the_wait_after_it()
    {
        var rig = new Rig();
        rig.Process.OnKill = () => rig.Time.Advance(TimeSpan.FromSeconds(3));
        var start = rig.Time.GetTimestamp();

        var stop = ProcessTreeStop.CloseThenKillAsync(
            rig.Process, Hwnd, _ => true, rig.Time, rig.Log, Src, Grace, () => Grace + KillWait - rig.Time.GetElapsedTime(start));
        await rig.Process.WaitingAsync(1, Ct);
        rig.Time.Advance(Grace);
        await rig.Process.WaitingAsync(2, Ct);
        rig.Time.Advance(KillWait);
        await stop.WaitAsync(Ct);

        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal("processKillTimedOut", entry.Msg);
        Assert.Equal((KillWait - TimeSpan.FromSeconds(3)).TotalSeconds, entry.Data?["timeoutSeconds"]);
    }

    private sealed class Rig
    {
        public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero));

        public RecordingLog Log { get; } = new();

        public FakeProcess Process { get; } = new(4242);

        public List<long> Posted { get; } = [];

        public Task<bool> CloseThenKillAsync(long hwnd, bool postClose) => StartCloseThenKill(hwnd, postClose).WaitAsync(Ct);

        public Task<bool> StartCloseThenKill(long hwnd, bool postClose) =>
            ProcessTreeStop.CloseThenKillAsync(
                Process,
                hwnd,
                window =>
                {
                    Posted.Add(window);
                    if (postClose && Process.ExitOnPostedClose)
                    {
                        Process.Exit();
                    }

                    return postClose;
                },
                Time,
                Log,
                Src,
                Grace,
                KillWait);
    }

    private sealed class FakeProcess(int id) : IHostProcess
    {
        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _closeCalls;
        private int _killCalls;
        private int _waitCalls;

        public bool ExitOnPostedClose { get; set; }

        public bool ExitOnCloseMainWindow { get; set; }

        public bool ExitOnKill { get; set; }

        /// <summary>The exception the tree kill throws instead of ending the process (DW-387).</summary>
        public Exception? KillThrows { get; set; }

        /// <summary>Runs inside the tree kill (a slow kill moves the clock).</summary>
        public System.Action? OnKill { get; set; }

        public void Dispose()
        {
        }

        /// <summary>A wait with a cancellable token (the stop's windows, not a watcher) throws this exception, like a dead process handle.</summary>
        public Type? ThrowOnTimedWait { get; set; }

        public int Id => id;

        public bool HasExited => _exited.Task.IsCompleted;

        public int? ExitCode => HasExited ? 0 : null;

        public int CloseCalls => Volatile.Read(ref _closeCalls);

        public int KillCalls => Volatile.Read(ref _killCalls);

        public Task WaitForExitAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _waitCalls);
            if (ThrowOnTimedWait is { } type && cancellationToken.CanBeCanceled)
            {
                throw (Exception)Activator.CreateInstance(type, "no process handle")!;
            }

            return _exited.Task.WaitAsync(cancellationToken);
        }

        public void CloseMainWindow()
        {
            Interlocked.Increment(ref _closeCalls);
            if (ExitOnCloseMainWindow)
            {
                Exit();
            }
        }

        public void KillTree()
        {
            Interlocked.Increment(ref _killCalls);
            OnKill?.Invoke();
            if (KillThrows is { } failure)
            {
                throw failure;
            }

            if (ExitOnKill)
            {
                Exit();
            }
        }

        public void Exit() => _exited.TrySetResult();

        /// <summary>Returns once the stop has started its <paramref name="count"/>-th wait, so the test moves the clock only after the timer exists.</summary>
        public async Task WaitingAsync(int count, CancellationToken cancellationToken)
        {
            while (Volatile.Read(ref _waitCalls) < count)
            {
                await Task.Delay(5, cancellationToken);
            }
        }
    }
}
