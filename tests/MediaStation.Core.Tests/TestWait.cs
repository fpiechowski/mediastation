using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The waits of the host tests, in one place (ticket 5.2; DW-463, DW-466, DW-434). Two kinds of limit:
/// <list type="bullet">
/// <item>A wait for real work of other threads (a fact, a log entry, a timer) ends on the wall clock, and its limit is only a guard against a hang
/// (<see cref="HangGuard"/>). It is long, so a gate that loads every core cannot turn a slow machine into a red test. A green run does not wait for
/// it: the loop ends when the condition holds.</item>
/// <item>A loop that moves a fake clock ends on fake time: it fails when the limit of fake time has passed, so the speed of the machine cannot fail it
/// (the pattern of <c>MoonlightHostTests.Rig.AdvanceUntil</c>, DW-420).</item>
/// </list>
/// Every wait fails with an assertion in finite time when its condition never holds; <c>TestWaitTests</c> proves it for each loop.
/// </summary>
internal static class TestWait
{
    /// <summary>The wall-clock limit of a wait for real work; a guard against a hang, not a speed the code must reach.</summary>
    public static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(30);

    /// <summary>The step of a fake clock: the poll interval of the hosts under test.</summary>
    public static readonly TimeSpan FakeStep = TimeSpan.FromMilliseconds(100);

    /// <summary>Waits until <paramref name="condition"/> holds; fails with <paramref name="failure"/> when <paramref name="wallClock"/> passes <see cref="HangGuard"/>.</summary>
    public static async Task UntilAsync(Func<bool> condition, Func<string> failure, Func<DateTime>? wallClock = null, int pollMs = 5, CancellationToken ct = default)
    {
        var now = wallClock ?? (() => DateTime.UtcNow);
        var deadline = now() + HangGuard;
        while (!condition())
        {
            if (now() > deadline)
            {
                Assert.Fail(failure());
            }

            await Task.Delay(pollMs, ct);
        }
    }

    /// <summary>The blocking form of <see cref="UntilAsync"/>, for tests that are not async.</summary>
    public static void Until(Func<bool> condition, Func<string> failure, Func<DateTime>? wallClock = null, int pollMs = 5)
    {
        var now = wallClock ?? (() => DateTime.UtcNow);
        var deadline = now() + HangGuard;
        while (!condition())
        {
            if (now() > deadline)
            {
                Assert.Fail(failure());
            }

            Thread.Sleep(pollMs);
        }
    }

    /// <summary>
    /// Moves <paramref name="time"/> in <see cref="FakeStep"/> steps until <paramref name="done"/> holds. The loop ends on fake time: it fails when
    /// <paramref name="limit"/> of fake time has passed, however slow the machine runs the steps.
    /// </summary>
    public static async Task AdvanceUntilAsync(FakeTimeProvider time, Func<bool> done, TimeSpan limit, Func<string> failure, CancellationToken ct = default)
    {
        var deadline = time.GetUtcNow() + limit;
        while (!done())
        {
            if (time.GetUtcNow() >= deadline)
            {
                Assert.Fail($"The condition did not hold within {limit} of fake time; {failure()}");
            }

            time.Advance(FakeStep);
            await Task.Delay(2, ct);
        }
    }

    /// <summary>
    /// Moves <paramref name="time"/> in <see cref="FakeStep"/> steps until <paramref name="done"/> holds, but never to <paramref name="limit"/> of fake time
    /// since <paramref name="since"/> or past it: there the clock stops and only real time passes, so a host thread that lags under load finishes its
    /// work before the fake clock reaches a deadline of the code under test. Real time is then the only limit: it fails when <paramref name="wallClock"/>
    /// passes <see cref="HangGuard"/>.
    /// </summary>
    public static void AdvanceUntilLimit(FakeTimeProvider time, DateTimeOffset since, Func<bool> done, TimeSpan limit, Func<string> failure, Func<DateTime>? wallClock = null)
    {
        var now = wallClock ?? (() => DateTime.UtcNow);
        var deadline = now() + HangGuard;
        while (!done())
        {
            if (now() > deadline)
            {
                Assert.Fail($"The condition did not hold; {failure()}");
            }

            if (time.GetUtcNow() - since + FakeStep < limit)
            {
                time.Advance(FakeStep);
            }

            Thread.Sleep(5);
        }
    }

    /// <summary>The blocking form of <see cref="AdvanceUntilAsync"/>.</summary>
    public static void AdvanceUntil(FakeTimeProvider time, Func<bool> done, TimeSpan limit, Func<string> failure)
    {
        var deadline = time.GetUtcNow() + limit;
        while (!done())
        {
            if (time.GetUtcNow() >= deadline)
            {
                Assert.Fail($"The condition did not hold within {limit} of fake time; {failure()}");
            }

            time.Advance(FakeStep);
            Thread.Sleep(5);
        }
    }
}
