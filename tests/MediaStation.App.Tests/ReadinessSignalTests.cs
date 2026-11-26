using System.Threading;
using MediaStation.App.Supervise;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>The readiness latch of the supervised child (AD-17, ticket 11.11), over a real named event with a unique name.</summary>
public class ReadinessSignalTests
{
    private static int UniquePid() => Environment.ProcessId + Random.Shared.Next(1_000_000, 2_000_000);

    [Fact]
    public void Signal_sets_the_event_of_the_supervisor_once_and_logs_it()
    {
        var pid = UniquePid();
        var log = new RecordingLog();
        using var supervisorEvent = new EventWaitHandle(false, EventResetMode.ManualReset, SupervisedChild.ReadyEventName(pid));
        var signal = new ReadinessSignal(pid, ReadinessSignal.OpenNamedEvent, log);

        Assert.False(supervisorEvent.WaitOne(0));
        signal.Signal();
        Assert.True(supervisorEvent.WaitOne(0));
        supervisorEvent.Reset();
        signal.Signal();

        Assert.False(supervisorEvent.WaitOne(0), "a second signal must do nothing");
        var entry = Assert.Single(log.Entries);
        Assert.Equal("readySignaled", entry.Msg);
        Assert.Equal("app", entry.Src);
        Assert.Equal(pid, entry.Data!["supervisorPid"]);
    }

    [Fact]
    public void Without_a_supervisor_nothing_is_opened_and_nothing_is_logged()
    {
        var log = new RecordingLog();
        var opened = 0;
        var signal = new ReadinessSignal(null, _ =>
        {
            opened++;
            return null;
        }, log);

        signal.Signal();

        Assert.Equal(0, opened);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void A_missing_event_is_a_warning_and_the_signal_is_spent()
    {
        var pid = UniquePid();
        var log = new RecordingLog();
        var opened = 0;
        var signal = new ReadinessSignal(pid, name =>
        {
            opened++;
            Assert.Equal(SupervisedChild.ReadyEventName(pid), name);
            return null;
        }, log);

        signal.Signal();
        signal.Signal();

        Assert.Equal(1, opened);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("readySignalFailed", entry.Msg);
        Assert.Equal(MediaStation.Core.Logging.LogLevel.Warn, entry.Level);
        Assert.Equal("eventNotFound", entry.Data!["reason"]);
        Assert.Equal(pid, entry.Data["supervisorPid"]);
    }

    [Fact]
    public void An_opener_that_throws_is_a_warning_and_never_reaches_the_caller()
    {
        var log = new RecordingLog();
        var signal = new ReadinessSignal(5, _ => throw new UnauthorizedAccessException("denied"), log);

        signal.Signal();

        var entry = Assert.Single(log.Entries);
        Assert.Equal("readySignalFailed", entry.Msg);
        Assert.Equal("denied", entry.Data!["reason"]);
    }

    [Fact]
    public void The_named_event_wrapper_reports_the_signal_of_a_child_through_its_wait()
    {
        var pid = UniquePid();
        using var readiness = new NamedReadinessEvent(pid);
        readiness.Reset();
        var wait = readiness.WaitAsync(CancellationToken.None);
        Assert.False(wait.IsCompleted);
        Assert.False(readiness.IsSet);

        new ReadinessSignal(pid, ReadinessSignal.OpenNamedEvent, new RecordingLog()).Signal();

        Assert.True(wait.Wait(TimeSpan.FromSeconds(10)));
        Assert.True(readiness.IsSet);
        readiness.Reset();
        Assert.False(readiness.IsSet);
    }

    [Fact]
    public async Task A_cancelled_wait_ends_with_a_cancellation_and_leaves_the_event_alone()
    {
        using var readiness = new NamedReadinessEvent(UniquePid());
        using var cts = new CancellationTokenSource();
        var wait = readiness.WaitAsync(cts.Token);

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        Assert.False(readiness.IsSet);
    }
}
