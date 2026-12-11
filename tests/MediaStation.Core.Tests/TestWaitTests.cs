using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The negative tests of <see cref="TestWait"/> (ticket 5.2): a condition that never holds ends each loop with an assertion in finite time, and the
/// fake-clock loops do not depend on the speed of the machine. The wall-clock loops run on a clock that jumps over the guard, so a test takes
/// milliseconds, not the guard.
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
    public void The_hang_guard_of_a_wait_for_real_work_is_not_shorter_than_30_seconds()
    {
        Assert.True(TestWait.HangGuard >= TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task UntilAsync_fails_with_the_name_of_the_condition_when_the_wall_clock_passes_the_guard()
    {
        var watch = Stopwatch.StartNew();

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(
            () => TestWait.UntilAsync(() => false, () => "never held condition", JumpingClock(), ct: TestContext.Current.CancellationToken));

        Assert.Contains("never held condition", failure.Message);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
    }

    [Fact]
    public void Until_fails_with_the_name_of_the_condition_when_the_wall_clock_passes_the_guard()
    {
        var watch = Stopwatch.StartNew();

        var failure = Assert.Throws<Xunit.Sdk.FailException>(() => TestWait.Until(() => false, () => "never held condition", JumpingClock()));

        Assert.Contains("never held condition", failure.Message);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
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
        var watch = Stopwatch.StartNew();

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(
            () => TestWait.AdvanceUntilAsync(time, () => false, TimeSpan.FromSeconds(2), () => "never held condition", TestContext.Current.CancellationToken));

        Assert.Contains("did not hold within", failure.Message);
        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(TimeSpan.FromSeconds(2), time.GetUtcNow() - start);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"took {watch.Elapsed}");
    }

    [Fact]
    public void AdvanceUntil_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var start = time.GetUtcNow();
        var watch = Stopwatch.StartNew();

        var failure = Assert.Throws<Xunit.Sdk.FailException>(() => TestWait.AdvanceUntil(time, () => false, TimeSpan.FromSeconds(2), () => "never held condition"));

        Assert.Contains("did not hold within", failure.Message);
        Assert.Contains("never held condition", failure.Message);
        Assert.Equal(TimeSpan.FromSeconds(2), time.GetUtcNow() - start);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"took {watch.Elapsed}");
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
