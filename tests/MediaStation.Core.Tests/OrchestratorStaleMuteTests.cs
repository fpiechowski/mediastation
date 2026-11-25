using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// The cleanup of the mutes an earlier instance left behind (AD-5): when the Orchestrator asks the AudioRouter for it. The end of the adoption window after the
/// start (AD-14): 10 s after the start, again every second while an adoption waits for its page or a leave waits for its pause, and in the end 60 s after the start.
/// </summary>
public class OrchestratorStaleMuteTests
{
    private const long TimerId = StaleMuteCleanupPolicy.TimerId;

    private static ScheduleTimer CheckAt(DateTimeOffset due) => new(0, TimerId, StaleMuteCleanupPolicy.TimerOwner, due);

    [Fact]
    public void The_policy_constants_are_ten_seconds_one_second_and_sixty_seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), StaleMuteCleanupPolicy.FirstCheck);
        Assert.Equal(TimeSpan.FromSeconds(1), StaleMuteCleanupPolicy.Recheck);
        Assert.Equal(TimeSpan.FromSeconds(60), StaleMuteCleanupPolicy.Latest);
    }

    [Theory]
    [InlineData(10, false, false, true)]
    [InlineData(10, true, false, false)]
    [InlineData(10, false, true, false)]
    [InlineData(10, true, true, false)]
    [InlineData(59.9, true, true, false)]
    [InlineData(60, true, true, true)]
    [InlineData(61, true, false, true)]
    public void The_policy_clears_when_nothing_waits_or_at_the_ceiling(double seconds, bool adoptionPending, bool leavePending, bool expected)
    {
        Assert.Equal(expected, StaleMuteCleanupPolicy.ShouldClear(TimeSpan.FromSeconds(seconds), adoptionPending, leavePending));
    }

    [Fact]
    public void The_start_plans_the_first_check_without_shifting_a_command_or_timer_number()
    {
        var orchestrator = Create();

        var result = orchestrator.Handle(new OrchestratorStarted());

        Assert.Equal(CheckAt(T0.AddSeconds(10)), Assert.Single(result.Commands.OfType<ScheduleTimer>()));

        // The next command and timer still have the numbers they had before the cleanup existed.
        var launch = orchestrator.Handle(new LaunchApp("netflix"));
        Assert.Equal(new StartApp(4, "netflix"), launch.Commands.OfType<StartApp>().Single());
        Assert.Equal(new ScheduleTimer(5, 1, "netflix", T0.AddSeconds(30)), launch.Commands.OfType<ScheduleTimer>().Single());
    }

    [Fact]
    public void The_check_with_nothing_waiting_sends_the_cleanup_command_once()
    {
        var time = new FakeTimeProvider(T0);
        var (orchestrator, _) = Started(time);
        time.Advance(TimeSpan.FromSeconds(10));

        var result = orchestrator.Handle(new TimerElapsed(TimerId));

        Assert.Equal(new ClearStaleAudioMutes(4), Assert.Single(result.Commands));
        Assert.Null(result.Snapshot);

        // A late timer of the same id changes nothing.
        time.Advance(TimeSpan.FromSeconds(1));
        var late = orchestrator.Handle(new TimerElapsed(TimerId));
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
    }

    [Fact]
    public void A_second_start_plans_no_second_cleanup()
    {
        var time = new FakeTimeProvider(T0);
        var (orchestrator, _) = Started(time);
        time.Advance(TimeSpan.FromSeconds(10));
        orchestrator.Handle(new TimerElapsed(TimerId));

        var again = orchestrator.Handle(new OrchestratorStarted());

        Assert.DoesNotContain(again.Commands, command => command is ScheduleTimer);
        time.Advance(TimeSpan.FromSeconds(60));
        Assert.Empty(orchestrator.Handle(new TimerElapsed(TimerId)).Commands);
    }

    [Fact]
    public void A_timer_of_another_id_does_not_trigger_the_cleanup()
    {
        var time = new FakeTimeProvider(T0);
        var (orchestrator, _) = Started(time);
        time.Advance(TimeSpan.FromSeconds(10));

        var result = orchestrator.Handle(new TimerElapsed(99));

        Assert.DoesNotContain(result.Commands, command => command is ClearStaleAudioMutes);
    }

    [Fact]
    public void An_adoption_that_waits_for_its_page_moves_the_check_by_a_second_until_it_ends()
    {
        var time = new FakeTimeProvider(T0);
        var (orchestrator, _) = Started(time);
        var adopted = orchestrator.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        var pauseTimer = adopted.Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == "pause");

        time.Advance(TimeSpan.FromSeconds(10));
        var first = orchestrator.Handle(new TimerElapsed(TimerId));
        time.Advance(TimeSpan.FromSeconds(1));
        var second = orchestrator.Handle(new TimerElapsed(TimerId));

        Assert.Equal(CheckAt(T0.AddSeconds(11)), Assert.Single(first.Commands));
        Assert.Equal(CheckAt(T0.AddSeconds(12)), Assert.Single(second.Commands));

        // The page answers, so the adoption no longer waits; the leave waits for its pause until the deadline.
        orchestrator.Handle(new PageSessionReady("netflix"));
        time.Advance(TimeSpan.FromSeconds(1));
        var leaving = orchestrator.Handle(new TimerElapsed(TimerId));
        Assert.Equal(CheckAt(T0.AddSeconds(13)), Assert.Single(leaving.Commands));

        orchestrator.Handle(new TimerElapsed(pauseTimer.TimerId));
        time.Advance(TimeSpan.FromSeconds(1));
        var done = orchestrator.Handle(new TimerElapsed(TimerId));

        Assert.IsType<ClearStaleAudioMutes>(Assert.Single(done.Commands));
    }

    [Fact]
    public void The_cleanup_goes_at_the_ceiling_even_when_an_adoption_still_waits()
    {
        var time = new FakeTimeProvider(T0);
        var (orchestrator, _) = Started(time);
        orchestrator.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        time.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(CheckAt(T0.AddSeconds(60)), Assert.Single(orchestrator.Handle(new TimerElapsed(TimerId)).Commands));

        time.Advance(TimeSpan.FromSeconds(1));
        var result = orchestrator.Handle(new TimerElapsed(TimerId));

        Assert.IsType<ClearStaleAudioMutes>(Assert.Single(result.Commands));
    }

    [Fact]
    public void A_moonlight_adoption_leaves_nothing_waiting_so_the_first_check_clears()
    {
        var time = new FakeTimeProvider(T0);
        var orchestrator = new CoreOrchestrator(WebAndMoonlight(), time);
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new AppWindowAttached("moonlight-pc", 0x3C4D, 5555, Adopted: false));
        time.Advance(TimeSpan.FromSeconds(10));

        var result = orchestrator.Handle(new TimerElapsed(TimerId));

        Assert.IsType<ClearStaleAudioMutes>(Assert.Single(result.Commands));
    }
}
