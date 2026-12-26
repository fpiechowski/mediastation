using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The negative tests of <see cref="TestWait"/> (ticket 5.2): a condition that never holds ends each loop with an assertion in finite time, and the
/// limit of a fake-clock loop does not depend on the speed of the machine. The wall-clock loops run on an injected clock that jumps over the guard,
/// so a test takes milliseconds, not the guard. No test here compares measured wall-clock time with a limit: the number of checks of the condition
/// shows where a loop ends on the injected or fake clock. It does not measure the length of the real pause between two checks (backlog-60).
/// </summary>
public class TestWaitTests
{
    private static readonly TimeSpan Jump = TestWait.HangGuard + TimeSpan.FromSeconds(1);

    private static Func<DateTime> JumpingClock()
    {
        var wall = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
        return () => wall = wall.Add(Jump);
    }

    [Fact]
    public void StepUntil_goes_to_the_deadline_after_the_guard_and_fails_when_the_condition_never_holds()
    {
        var time = new SteppedTime(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        var deadline = time.GetUtcNow() + TimeSpan.FromSeconds(1);

        var failure = Assert.Throws<Xunit.Sdk.FailException>(() => time.StepUntil(() => false, deadline, () => "never held condition", JumpingClock()));

        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(deadline, time.GetUtcNow());
    }

    [Fact]
    public void The_hang_guard_of_a_wait_for_real_work_is_not_shorter_than_30_seconds()
    {
        Assert.True(TestWait.HangGuard >= TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// A wall clock that stands 1 tick before the guard for <paramref name="before"/> reads and then 1 tick after it. The first read sets the
    /// deadline. The last value also ends a loop with a wrong, longer limit, so a regression is a red test and not a hang.
    /// </summary>
    private static Func<DateTime> GuardEdgeClock(int before)
    {
        var start = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
        var reads = 0;
        return () => reads++ switch
        {
            0 => start,
            var n when n <= before => start + TestWait.HangGuard - TimeSpan.FromTicks(1),
            var n when n == before + 1 => start + TestWait.HangGuard + TimeSpan.FromTicks(1),
            _ => start + (TestWait.HangGuard * 10),
        };
    }

    [Fact]
    public async Task UntilAsync_fails_with_the_name_of_the_condition_when_the_wall_clock_passes_the_guard()
    {
        var checks = 0;

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(
            () => TestWait.UntilAsync(() => ++checks < 0, () => "never held condition", JumpingClock(), ct: TestContext.Current.CancellationToken));

        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(1, checks);
    }

    [Fact]
    public void Until_fails_with_the_name_of_the_condition_when_the_wall_clock_passes_the_guard()
    {
        var checks = 0;

        var failure = Assert.Throws<Xunit.Sdk.FailException>(() => TestWait.Until(() => ++checks < 0, () => "never held condition", JumpingClock()));

        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(1, checks);
    }

    [Fact]
    public async Task UntilAsync_waits_until_just_before_the_guard_and_fails_just_after_it()
    {
        var checks = 0;

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(
            () => TestWait.UntilAsync(() => ++checks < 0, () => "never held condition", GuardEdgeClock(before: 5), ct: TestContext.Current.CancellationToken));

        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(6, checks);
    }

    [Fact]
    public void Until_waits_until_just_before_the_guard_and_fails_just_after_it()
    {
        var checks = 0;

        var failure = Assert.Throws<Xunit.Sdk.FailException>(
            () => TestWait.Until(() => ++checks < 0, () => "never held condition", GuardEdgeClock(before: 5)));

        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(6, checks);
    }

    [Fact]
    public async Task UntilAsync_returns_at_once_when_the_condition_holds_whatever_the_wall_clock_says()
    {
        await TestWait.UntilAsync(() => true, () => "held", JumpingClock(), ct: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var start = time.GetUtcNow();
        var checks = 0;

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(
            () => TestWait.AdvanceUntilAsync(time, () => ++checks < 0, TimeSpan.FromSeconds(1), () => "never held condition", TestContext.Current.CancellationToken));

        Assert.Contains("did not hold within", failure.Message);
        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(TimeSpan.FromSeconds(1), time.GetUtcNow() - start);
        Assert.Equal(11, checks);
    }

    [Fact]
    public void AdvanceUntil_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var start = time.GetUtcNow();
        var checks = 0;

        var failure = Assert.Throws<Xunit.Sdk.FailException>(() => TestWait.AdvanceUntil(time, () => ++checks < 0, TimeSpan.FromSeconds(1), () => "never held condition"));

        Assert.Contains("did not hold within", failure.Message);
        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(TimeSpan.FromSeconds(1), time.GetUtcNow() - start);
        Assert.Equal(11, checks);
    }

    // The exact bound of the fake-clock loops (DW-485): the clock also moves before the host registered its deadline, so a deadline that is
    // registered late passes late by the same number of steps. The host of these tests registers a 300 ms timer at the sixth check, at 500 ms.

    [Fact]
    public async Task AdvanceUntilAsync_counts_a_deadline_from_the_fake_time_of_its_registration()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var start = time.GetUtcNow();
        var fired = false;
        ITimer? deadline = null;
        var checks = 0;

        await TestWait.AdvanceUntilAsync(
            time,
            () =>
            {
                if (++checks == 6)
                {
                    deadline = time.CreateTimer(_ => fired = true, null, TimeSpan.FromMilliseconds(300), Timeout.InfiniteTimeSpan);
                }

                return fired;
            },
            TimeSpan.FromSeconds(2),
            () => "late deadline",
            TestContext.Current.CancellationToken);

        deadline?.Dispose();
        Assert.Equal(TimeSpan.FromMilliseconds(800), time.GetUtcNow() - start);
    }

    [Fact]
    public void AdvanceUntil_counts_a_deadline_from_the_fake_time_of_its_registration()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var start = time.GetUtcNow();
        var fired = false;
        ITimer? deadline = null;
        var checks = 0;

        TestWait.AdvanceUntil(
            time,
            () =>
            {
                if (++checks == 6)
                {
                    deadline = time.CreateTimer(_ => fired = true, null, TimeSpan.FromMilliseconds(300), Timeout.InfiniteTimeSpan);
                }

                return fired;
            },
            TimeSpan.FromSeconds(2),
            () => "late deadline");

        deadline?.Dispose();
        Assert.Equal(TimeSpan.FromMilliseconds(800), time.GetUtcNow() - start);
    }

    [Fact]
    public void AdvanceUntilLimit_stops_the_clock_before_its_limit_and_fails_on_the_wall_clock_when_the_condition_never_holds()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var start = time.GetUtcNow();
        var limit = TimeSpan.FromSeconds(1);
        var wall = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
        var reads = 0;

        // The wall clock stands still for 30 reads (the clock of the test reaches its stop) and then jumps over the guard.
        var failure = Assert.Throws<Xunit.Sdk.FailException>(
            () => TestWait.AdvanceUntilLimit(time, start, () => false, limit, () => "never held condition", () => ++reads < 30 ? wall : wall = wall.Add(Jump)));

        Assert.Contains("never held condition", failure.Message);
        Assert.True(time.GetUtcNow() - start < limit, "the clock must stop before the limit");
        Assert.Equal(limit - TestWait.FakeStep, time.GetUtcNow() - start);
    }

    /// <summary>A machine so slow that each check takes a long time still moves the fake clock over the whole span: the loop does not read the wall clock.</summary>
    [Fact]
    public void AdvanceUntil_moves_the_whole_span_on_a_slow_machine()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var until = time.GetUtcNow() + TimeSpan.FromSeconds(15);

        TestWait.AdvanceUntil(
            time,
            () =>
            {
                Thread.Sleep(3);
                return time.GetUtcNow() >= until;
            },
            TimeSpan.FromSeconds(15),
            () => "slow machine");

        Assert.Equal(until, time.GetUtcNow());
    }
}
