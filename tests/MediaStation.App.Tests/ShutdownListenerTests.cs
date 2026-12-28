using MediaStation.App.Setup;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>Ticket 6.2 (AD-32): the running app ends when the shutdown event is set. Each test has its own event.</summary>
public sealed class ShutdownListenerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_set_event_ends_the_app_once(bool setBeforeTheStart)
    {
        var name = $@"Local\MediaStation.Test.Shutdown.{Guid.NewGuid():N}";
        using var shutdown = new EventWaitHandle(setBeforeTheStart, EventResetMode.ManualReset, name);
        using var done = new ManualResetEventSlim();
        var calls = 0;
        var log = new RecordingLog();

        using var listener = new ShutdownListener(
            name,
            () =>
            {
                Interlocked.Increment(ref calls);
                done.Set();
            },
            log);
        shutdown.Set();

        Assert.True(done.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
        Assert.Equal(1, Volatile.Read(ref calls));
        Assert.Equal(["shutdownRequested"], log.Messages());
    }
}
