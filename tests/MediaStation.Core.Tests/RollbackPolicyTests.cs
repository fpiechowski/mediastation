using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>The policy of the rollback (AD-17, ticket 11.12): three failed starts in a row, the end of the probation at the first readiness, and the limit of time.</summary>
public class RollbackPolicyTests
{
    private static RollbackPolicy Policy(string? rollbackTo = "1.0.0", bool installed = true, TimeProvider? time = null, int failedStarts = 0) =>
        new(rollbackTo, installed, time ?? new FakeTimeProvider(), failedStarts);

    // The count that comes from the probation file (AD-17, ticket 14.3, DW-328).

    [Fact]
    public void A_count_of_two_from_the_file_makes_the_first_failed_start_roll_back()
    {
        var policy = Policy(failedStarts: 2);

        Assert.Equal(2, policy.FailedStarts);
        Assert.Equal(new RollbackDecision.RollBack("1.0.0", 3), policy.OnFailedStart());
    }

    [Fact]
    public void A_count_of_one_from_the_file_leaves_one_restart_before_the_rollback()
    {
        var policy = Policy(failedStarts: 1);

        Assert.IsType<RollbackDecision.Restart>(policy.OnFailedStart());
        Assert.Equal(new RollbackDecision.RollBack("1.0.0", 3), policy.OnFailedStart());
    }

    [Fact]
    public void A_count_above_the_limit_is_cut_to_the_limit_and_a_negative_count_to_zero()
    {
        var high = Policy(failedStarts: 7);
        var negative = Policy(failedStarts: -4);

        Assert.Equal(3, high.FailedStarts);
        Assert.Equal(new RollbackDecision.RollBack("1.0.0", 3), high.OnFailedStart());
        Assert.Equal(0, negative.FailedStarts);
        Assert.IsType<RollbackDecision.Restart>(negative.OnFailedStart());
    }

    [Fact]
    public void The_version_to_go_back_to_is_exposed_and_a_count_from_the_file_changes_nothing_without_a_probation()
    {
        Assert.Equal("1.0.0", Policy().RollbackTo);
        Assert.Null(Policy(rollbackTo: null).RollbackTo);

        var inactive = Policy(rollbackTo: null, failedStarts: 2);
        Assert.False(inactive.IsActive);
        Assert.IsType<RollbackDecision.Restart>(inactive.OnFailedStart());
    }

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
