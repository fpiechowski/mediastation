using MediaStation.Core.Logging;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// R4/N3 of the foundation retro: the instance mutex has four outcomes and only the first had a path a test could reach.
/// Each test uses a mutex name of its own, so it never touches the real <c>Local\MediaStation.SingleInstance</c>.
/// </summary>
public class SingleInstanceTests
{
    private static string UniqueName() => @"Local\MediaStation.Test." + Guid.NewGuid().ToString("N");

    [Fact]
    public void A_free_mutex_is_taken_without_an_entry()
    {
        var log = new RecordingLog();

        var taken = SingleInstance.TryAcquire(log, UniqueName(), out var held);
        try
        {
            Assert.True(taken);
            Assert.NotNull(held);
            Assert.Empty(log.Entries);
        }
        finally
        {
            Release(held);
        }
    }

    [Fact]
    public void A_mutex_held_by_another_thread_is_refused_without_an_entry()
    {
        var name = UniqueName();
        using var owner = new OwnerThread(name);

        var log = new RecordingLog();
        var taken = SingleInstance.TryAcquire(log, name, out var held);

        Assert.False(taken);
        Assert.Null(held);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void A_name_taken_by_an_object_of_another_type_is_refused_with_mutexUnavailable()
    {
        var name = UniqueName();
        using var other = new EventWaitHandle(false, EventResetMode.ManualReset, name);

        var log = new RecordingLog();
        var taken = SingleInstance.TryAcquire(log, name, out var held);

        Assert.False(taken);
        Assert.Null(held);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("mutexUnavailable", entry.Msg);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("app", entry.Src);
    }

    [Fact]
    public void An_abandoned_mutex_is_taken_with_a_warning()
    {
        var name = UniqueName();
        // The handle stays open in the test, so the OS keeps the mutex when its owner thread ends: abandoned.
        using var keepOpen = new Mutex(initiallyOwned: false, name);
        var dead = new Thread(() => keepOpen.WaitOne());
        dead.Start();
        dead.Join();

        var log = new RecordingLog();
        var taken = SingleInstance.TryAcquire(log, name, out var held);
        try
        {
            Assert.True(taken);
            Assert.NotNull(held);
            var entry = Assert.Single(log.Entries);
            Assert.Equal("mutexAbandoned", entry.Msg);
            Assert.Equal(LogLevel.Warn, entry.Level);
        }
        finally
        {
            Release(held);
        }
    }

    private static void Release(Mutex? held)
    {
        if (held is null)
        {
            return;
        }

        held.ReleaseMutex();
        held.Dispose();
    }

    /// <summary>A thread that owns the named mutex until disposed (a mutex belongs to the thread that took it).</summary>
    private sealed class OwnerThread : IDisposable
    {
        private readonly ManualResetEventSlim _taken = new();
        private readonly ManualResetEventSlim _release = new();
        private readonly Thread _thread;

        public OwnerThread(string name)
        {
            _thread = new Thread(() =>
            {
                using var mutex = new Mutex(initiallyOwned: false, name);
                mutex.WaitOne();
                _taken.Set();
                _release.Wait();
                mutex.ReleaseMutex();
            });
            _thread.Start();
            Assert.True(_taken.Wait(TimeSpan.FromSeconds(10)), "the owner thread did not take the mutex");
        }

        public void Dispose()
        {
            _release.Set();
            _thread.Join();
            _taken.Dispose();
            _release.Dispose();
        }
    }
}
