using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>The policy of the rollback (AD-17, ticket 11.12): three failed starts in a row, the end of the probation at the first readiness, and the limit of time.</summary>
public class RollbackPolicyTests
{
    private static RollbackPolicy Policy(string? rollbackTo = "1.0.0", bool installed = true, TimeProvider? time = null) =>
        new(rollbackTo, installed, time ?? new FakeTimeProvider());

    [Fact]
    public void The_limits_are_three_starts_and_120_seconds()
    {
        Assert.Equal(3, RollbackPolicy.FailedStartsLimit);
        Assert.Equal(TimeSpan.FromSeconds(120), RollbackPolicy.ReadinessTimeout);
    }

    [Fact]
    public void Two_failed_starts_restart_and_the_third_rolls_back_to_the_given_version()
    {
        var policy = Policy();

        Assert.IsType<RollbackDecision.Restart>(policy.OnFailedStart());
        Assert.IsType<RollbackDecision.Restart>(policy.OnFailedStart());
        var third = Assert.IsType<RollbackDecision.RollBack>(policy.OnFailedStart());

        Assert.Equal(new RollbackDecision.RollBack("1.0.0", 3), third);
        Assert.Equal(3, policy.FailedStarts);
    }

    [Fact]
    public void Two_failures_and_a_readiness_end_the_probation_with_the_count_and_no_failure_after_it_rolls_back()
    {
        var policy = Policy();
        policy.OnFailedStart();
        policy.OnFailedStart();

        Assert.True(policy.IsActive);
        Assert.Equal(2, policy.OnReady());

        Assert.False(policy.IsActive);
        for (var i = 0; i < 10; i++)
        {
            Assert.IsType<RollbackDecision.Restart>(policy.OnFailedStart());
        }

        Assert.Equal(0, policy.OnReady());
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("1.0.0", false)]
    [InlineData("", true)]
    [InlineData("not-a-version", true)]
    [InlineData("..", true)]
    public void Without_a_version_to_go_back_to_or_without_an_installation_there_is_no_probation(string? rollbackTo, bool installed)
    {
        var policy = Policy(rollbackTo, installed);

        Assert.False(policy.IsActive);
        Assert.Null(policy.ReadinessDeadline());
        for (var i = 0; i < 5; i++)
        {
            Assert.IsType<RollbackDecision.Restart>(policy.OnFailedStart());
        }

        Assert.Equal(0, policy.FailedStarts);
    }

    [Fact]
    public void The_deadline_is_the_time_of_the_asking_plus_120_seconds_from_the_injected_clock_and_only_on_probation()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero));
        var policy = Policy(time: time);

        Assert.Equal(new DateTimeOffset(2026, 11, 26, 10, 2, 0, TimeSpan.Zero), policy.ReadinessDeadline());
        time.Advance(TimeSpan.FromSeconds(45));
        Assert.Equal(new DateTimeOffset(2026, 11, 26, 10, 2, 45, TimeSpan.Zero), policy.ReadinessDeadline());

        policy.OnReady();
        Assert.Null(policy.ReadinessDeadline());
    }

    [Theory]
    [InlineData("noExe")]
    [InlineData("sameVersion")]
    [InlineData("noTaskName")]
    public void A_rollback_that_the_plan_refuses_ends_the_probation_and_the_next_failure_only_restarts(string reason)
    {
        var policy = Policy();
        policy.OnFailedStart();
        policy.OnFailedStart();
        Assert.IsType<RollbackDecision.RollBack>(policy.OnFailedStart());

        policy.OnRollbackFailed(reason);

        Assert.False(policy.IsActive);
        Assert.IsType<RollbackDecision.Restart>(policy.OnFailedStart());
        Assert.Null(policy.ReadinessDeadline());
    }

    [Theory]
    [InlineData("taskRepointFailed")]
    [InlineData("startFailed")]
    [InlineData("newSupervisorExited")]
    [InlineData("newSupervisorTimeout")]
    public void A_transient_failure_of_the_rollback_keeps_the_probation_and_the_next_failed_start_rolls_back_again_with_the_count_at_the_limit(string reason)
    {
        var policy = Policy();
        policy.OnFailedStart();
        policy.OnFailedStart();
        Assert.IsType<RollbackDecision.RollBack>(policy.OnFailedStart());

        policy.OnRollbackFailed(reason);

        Assert.True(policy.IsActive);
        Assert.Equal(RollbackPolicy.FailedStartsLimit, policy.FailedStarts);
        Assert.NotNull(policy.ReadinessDeadline());
        for (var again = 0; again < 3; again++)
        {
            var decision = Assert.IsType<RollbackDecision.RollBack>(policy.OnFailedStart());
            Assert.Equal(RollbackPolicy.FailedStartsLimit, decision.FailedStarts);
            policy.OnRollbackFailed(reason);
        }

        Assert.Equal(RollbackPolicy.FailedStartsLimit, policy.FailedStarts);
    }
}
