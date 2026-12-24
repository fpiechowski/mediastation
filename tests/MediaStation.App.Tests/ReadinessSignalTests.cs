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
        Assert.True(signal.Signal());
        Assert.True(supervisorEvent.WaitOne(0));
        supervisorEvent.Reset();
        Assert.True(signal.Signal());

        Assert.False(supervisorEvent.WaitOne(0), "a second signal must do nothing");
        var entry = Assert.Single(log.Entries);
        Assert.Equal("readySignaled", entry.Msg);
        Assert.Equal("app", entry.Src);
        Assert.Equal(pid, entry.Data!["supervisorPid"]);
    }

    [Fact]
    public void SignalConfigBlocked_sets_the_config_blocked_event_once_and_leaves_the_readiness_event_alone()
    {
        var pid = UniquePid();
        var log = new RecordingLog();
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, SupervisedChild.ReadyEventName(pid));
        using var blocked = new EventWaitHandle(false, EventResetMode.ManualReset, SupervisedChild.ConfigBlockedEventName(pid));
        var signal = new ReadinessSignal(pid, ReadinessSignal.OpenNamedEvent, log);

        signal.SignalConfigBlocked();
        Assert.True(blocked.WaitOne(0));
        Assert.False(ready.WaitOne(0));
        blocked.Reset();
        signal.SignalConfigBlocked();

        Assert.False(blocked.WaitOne(0), "a second signal must do nothing");
        var entry = Assert.Single(log.Entries);
        Assert.Equal("configBlockedSignaled", entry.Msg);
        Assert.Equal("app", entry.Src);
        Assert.Equal(pid, entry.Data!["supervisorPid"]);
    }

    [Fact]
    public void The_two_signals_have_a_latch_each()
    {
        var pid = UniquePid();
        var log = new RecordingLog();
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, SupervisedChild.ReadyEventName(pid));
        using var blocked = new EventWaitHandle(false, EventResetMode.ManualReset, SupervisedChild.ConfigBlockedEventName(pid));
        var signal = new ReadinessSignal(pid, ReadinessSignal.OpenNamedEvent, log);

        signal.SignalConfigBlocked();
        signal.Signal();

        Assert.True(blocked.WaitOne(0));
        Assert.True(ready.WaitOne(0));
        Assert.Equal(["configBlockedSignaled", "readySignaled"], log.Messages());
    }

    [Fact]
    public void SignalConfigBlocked_without_a_supervisor_opens_nothing_and_logs_nothing()
    {
        var log = new RecordingLog();
        var opened = 0;
        var signal = new ReadinessSignal(null, _ =>
        {
            opened++;
            return null;
        }, log);

        signal.SignalConfigBlocked();

        Assert.Equal(0, opened);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void A_missing_config_blocked_event_is_a_warning_and_the_signal_is_spent()
    {
        var pid = UniquePid();
        var log = new RecordingLog();
        var opened = 0;
        var signal = new ReadinessSignal(pid, name =>
        {
            opened++;
            Assert.Equal(SupervisedChild.ConfigBlockedEventName(pid), name);
            return null;
        }, log);

        signal.SignalConfigBlocked();
        signal.SignalConfigBlocked();

        Assert.Equal(1, opened);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("configBlockedSignalFailed", entry.Msg);
        Assert.Equal(MediaStation.Core.Logging.LogLevel.Warn, entry.Level);
        Assert.Equal("eventNotFound", entry.Data!["reason"]);
        Assert.Equal(pid, entry.Data["supervisorPid"]);
    }

    [Fact]
    public void An_opener_that_throws_on_the_config_blocked_signal_is_a_warning_and_never_reaches_the_caller()
    {
        var log = new RecordingLog();
        var signal = new ReadinessSignal(5, _ => throw new UnauthorizedAccessException("denied"), log);

        signal.SignalConfigBlocked();

        var entry = Assert.Single(log.Entries);
        Assert.Equal("configBlockedSignalFailed", entry.Msg);
        Assert.Equal("denied", entry.Data!["reason"]);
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

        Assert.True(signal.Signal());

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

        // AD-24: the writes in config\\ stay closed without the signal, also on a later call.
        Assert.False(signal.Signal());
        Assert.False(signal.Signal());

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

        Assert.False(signal.Signal());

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
    public async Task A_named_event_with_any_name_wraps_the_config_blocked_event()
    {
        var pid = UniquePid();
        using var blocked = new NamedReadinessEvent(SupervisedChild.ConfigBlockedEventName(pid));
        blocked.Reset();
        var wait = blocked.WaitAsync(CancellationToken.None);
        Assert.False(wait.IsCompleted);

        new ReadinessSignal(pid, ReadinessSignal.OpenNamedEvent, new RecordingLog()).SignalConfigBlocked();

        await wait.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(blocked.IsSet);
        Assert.Throws<ArgumentException>(() => new NamedReadinessEvent(string.Empty));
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
