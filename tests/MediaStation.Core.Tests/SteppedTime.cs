using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// A fake clock that knows the timers of the code under test, for a deadline too short for the fixed steps of <see cref="TestWait.AdvanceUntil"/>
/// (ticket 3.5): <see cref="StepUntil"/> moves the clock from timer to timer, and to the deadline only when no earlier timer came for
/// <see cref="TestWait.HangGuard"/>.
/// </summary>
internal sealed class SteppedTime(DateTimeOffset start) : FakeTimeProvider(start)
{
    private readonly ConcurrentDictionary<RecordedTimer, DateTimeOffset> _active = new();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var due = GetUtcNow() + dueTime;
        var timer = new RecordedTimer(this, base.CreateTimer(callback, state, dueTime, period));
        _active[timer] = due;
        return timer;
    }

    /// <summary>
    /// Moves the clock from timer to timer until <paramref name="done"/> holds. A timer at or after <paramref name="deadline"/> does not move the
    /// clock: only when no earlier timer came for <see cref="TestWait.HangGuard"/> the clock goes to the deadline, so code that waits past it shows
    /// what happens then. It fails when another <see cref="TestWait.HangGuard"/> passes after that.
    /// </summary>
    public void StepUntil(Func<bool> done, DateTimeOffset deadline, Func<string> failure, Func<DateTime>? wallClock = null)
    {
        var wall = wallClock ?? (() => DateTime.UtcNow);
        var quietSince = wall();
        while (!done())
        {
            var now = GetUtcNow();
            var next = _active.Values.Where(due => due > now && due < deadline).DefaultIfEmpty().Min();
            if (next != default)
            {
                Advance(next - now);
                quietSince = wall();
            }
            else if (wall() - quietSince > TestWait.HangGuard)
            {
                if (now >= deadline)
                {
                    Assert.Fail($"The condition did not hold by the deadline; {failure()}");
                }

                Advance(deadline - now);
                quietSince = wall();
            }

            Thread.Sleep(5);
        }
    }

    private sealed class RecordedTimer(SteppedTime time, ITimer inner) : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            time._active[this] = time.GetUtcNow() + dueTime;
            return inner.Change(dueTime, period);
        }

        public void Dispose()
        {
            inner.Dispose();
            time._active.TryRemove(this, out _);
        }

        public async ValueTask DisposeAsync()
        {
            await inner.DisposeAsync();
            time._active.TryRemove(this, out _);
        }
    }
}
