using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Cli;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class SupervisorBackoffTests
{
    [Fact]
    public void Failures_of_short_lived_children_double_the_wait_up_to_the_ceiling()
    {
        var time = new FakeTimeProvider();
        var backoff = new SupervisorBackoff(time);

        var steps = new List<(int Attempt, int DelayMs)>();
        for (var i = 0; i < 9; i++)
        {
            backoff.RecordStart();
            var (delay, attempt) = backoff.Next();
            steps.Add((attempt, (int)delay.TotalMilliseconds));
        }

        Assert.Equal(
            [(1, 1000), (2, 2000), (3, 4000), (4, 8000), (5, 16000), (6, 30000), (7, 30000), (8, 30000), (9, 30000)],
            steps);
    }

    [Fact]
    public void A_hundred_failures_do_not_overflow_the_wait()
    {
        var backoff = new SupervisorBackoff(new FakeTimeProvider());

        (TimeSpan Delay, int Attempt) last = default;
        for (var i = 0; i < 100; i++)
        {
            backoff.RecordStart();
            last = backoff.Next();
        }

        Assert.Equal(100, last.Attempt);
        Assert.Equal(SupervisorBackoff.MaxDelay, last.Delay);
    }

    [Fact]
    public void A_child_that_lived_for_the_stable_period_makes_the_next_failure_attempt_one()
    {
        var time = new FakeTimeProvider();
        var backoff = new SupervisorBackoff(time);
        for (var i = 0; i < 4; i++)
        {
            backoff.RecordStart();
            backoff.Next();
        }

        backoff.RecordStart();
        time.Advance(TimeSpan.FromSeconds(60));
        var (delay, attempt) = backoff.Next();

        Assert.Equal(1, attempt);
        Assert.Equal(TimeSpan.FromSeconds(1), delay);
    }

    [Fact]
    public void A_child_that_lived_just_under_the_stable_period_continues_the_sequence()
    {
        var time = new FakeTimeProvider();
        var backoff = new SupervisorBackoff(time);
        for (var i = 0; i < 4; i++)
        {
            backoff.RecordStart();
            backoff.Next();
        }

        backoff.RecordStart();
        time.Advance(TimeSpan.FromMilliseconds(59_999));
        var (delay, attempt) = backoff.Next();

        Assert.Equal(5, attempt);
        Assert.Equal(TimeSpan.FromSeconds(16), delay);
    }

    [Fact]
    public void A_start_that_failed_at_once_counts_as_a_child_that_lived_no_time()
    {
        var time = new FakeTimeProvider();
        var backoff = new SupervisorBackoff(time);

        backoff.RecordStart();
        var first = backoff.Next();
        time.Advance(TimeSpan.FromSeconds(1));
        backoff.RecordStart();
        var second = backoff.Next();

        Assert.Equal((1, 2), (first.Attempt, second.Attempt));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(6, false)]
    [InlineData(10, false)]
    [InlineData(-1, true)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(11, true)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(-532462766, true)]
    public void Only_the_intended_exit_codes_end_the_run(int exitCode, bool restart)
    {
        Assert.Equal(restart, SupervisorBackoff.ShouldRestart(exitCode));
    }

    /// <summary>A new <see cref="ExitCode"/> value must be put on one of the two lists here, so it is never restarted (or not) by default.</summary>
    [Fact]
    public void Every_exit_code_has_a_restart_decision()
    {
        ExitCode[] intended = [ExitCode.Ok, ExitCode.InvalidArguments, ExitCode.AlreadyRunning, ExitCode.ConfigInvalid, ExitCode.InstallInvalid];
        ExitCode[] failures = [ExitCode.ShellStartFailed, ExitCode.InputHubFailed, ExitCode.SmokeFailed, ExitCode.SuperviseChildStartFailed, ExitCode.ShellProcessFailed, ExitCode.CdpUnavailable, ExitCode.PortInUse, ExitCode.ProfileInUse];

        foreach (var code in Enum.GetValues<ExitCode>())
        {
            Assert.True(intended.Contains(code) || failures.Contains(code), $"{code} has no restart decision");
            Assert.Equal(failures.Contains(code), SupervisorBackoff.ShouldRestart((int)code));
        }
    }

    [Fact]
    public void The_policy_constants_are_the_documented_ones()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), SupervisorBackoff.InitialDelay);
        Assert.Equal(TimeSpan.FromSeconds(30), SupervisorBackoff.MaxDelay);
        Assert.Equal(TimeSpan.FromSeconds(60), SupervisorBackoff.StableAfter);
    }
}
