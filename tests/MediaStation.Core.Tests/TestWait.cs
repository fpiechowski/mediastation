using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The waits of the host tests, in one place (ticket 5.2; DW-463, DW-466, DW-434). Two kinds of limit:
/// <list type="bullet">
/// <item>A wait for real work of other threads (a fact, a log entry, a timer) ends on the wall clock, and its limit is only a guard against a hang
/// (<see cref="HangGuard"/>). It is long, so a gate that loads every core cannot turn a slow machine into a red test. A green run does not wait for
/// it: the loop ends when the condition holds.</item>
/// <item>A loop that moves a fake clock ends on fake time: it fails when the limit of fake time has passed, so the speed of the machine does not
/// change that limit (the pattern of <c>MoonlightHostTests.Rig.AdvanceUntil</c>, DW-420). The speed can still matter for a host that did not finish
/// its work: the exact bound is at <see cref="AdvanceUntilAsync"/> (DW-485).</item>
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
    /// Moves <paramref name="time"/> in <see cref="FakeStep"/> steps until <paramref name="done"/> holds. The loop ends on fake time: it fails only
    /// when <paramref name="limit"/> of fake time has passed, however slow the machine runs the steps.
    /// <para>
    /// The exact bound (DW-485): the loop does not know the deadlines of the host, so the clock also moves when the host has not registered its next
    /// deadline yet. For each step the host gets only the pause of the loop: a requested 2 ms here and 5 ms in <see cref="AdvanceUntil"/>; the system
    /// timer sets the real length, which can be longer. A deadline that the host registers n steps late passes n steps late; a deadline that the host
    /// already has passes without a wait for the host. So the loop can fail when the host does not finish its work within
    /// (<paramref name="limit"/> / <see cref="FakeStep"/>) pauses.
    /// </para>
    /// <para>
    /// When the clock must not pass a deadline of the code under test, use <see cref="AdvanceUntilLimit"/>. Where the fake clock of the test records
    /// its timers (<c>HasTimerDueAt</c> in <c>BrowserHostTests</c>), the test can also wait for the timer of the host before each step.
    /// </para>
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

    /// <summary>The blocking form of <see cref="AdvanceUntilAsync"/>, with the same exact bound and a requested pause of 5 ms for each step.</summary>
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
