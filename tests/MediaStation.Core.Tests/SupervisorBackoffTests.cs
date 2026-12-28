using MediaStation.Core.Cli;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class SupervisorBackoffTests
{
    [Fact]
    public void Failures_of_children_that_were_not_ready_double_the_wait_up_to_the_ceiling()
    {
        var backoff = new SupervisorBackoff();

        var steps = new List<(int Attempt, int DelayMs)>();
        for (var i = 0; i < 9; i++)
        {
            var (delay, attempt) = backoff.Next(childWasReady: false);
            steps.Add((attempt, (int)delay.TotalMilliseconds));
        }

        Assert.Equal(
            [(1, 1000), (2, 2000), (3, 4000), (4, 8000), (5, 16000), (6, 30000), (7, 30000), (8, 30000), (9, 30000)],
            steps);
    }

    [Fact]
    public void A_hundred_failures_do_not_overflow_the_wait()
    {
        var backoff = new SupervisorBackoff();

        (TimeSpan Delay, int Attempt) last = default;
        for (var i = 0; i < 100; i++)
        {
            last = backoff.Next(childWasReady: false);
        }

        Assert.Equal(100, last.Attempt);
        Assert.Equal(SupervisorBackoff.MaxDelay, last.Delay);
    }

    [Fact]
    public void A_child_that_was_ready_makes_its_failure_attempt_one()
    {
        var backoff = new SupervisorBackoff();
        for (var i = 0; i < 4; i++)
        {
            backoff.Next(childWasReady: false);
        }

        var (delay, attempt) = backoff.Next(childWasReady: true);

        Assert.Equal(1, attempt);
        Assert.Equal(TimeSpan.FromSeconds(1), delay);
    }

    [Fact]
    public void Every_failure_of_a_ready_child_is_attempt_one_without_end()
    {
        var backoff = new SupervisorBackoff();

        for (var i = 0; i < 50; i++)
        {
            var (delay, attempt) = backoff.Next(childWasReady: true);
            Assert.Equal((1, TimeSpan.FromSeconds(1)), (attempt, delay));
        }
    }

    [Fact]
    public void A_child_that_was_not_ready_after_a_ready_one_continues_from_attempt_one()
    {
        var backoff = new SupervisorBackoff();

        var sequence = new[] { true, true, false, false }.Select(ready => backoff.Next(ready).Attempt).ToArray();

        Assert.Equal([1, 1, 2, 3], sequence);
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
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(19, true)]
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
        ExitCode[] failures = [ExitCode.ShellStartFailed, ExitCode.InputHubFailed, ExitCode.SmokeFailed, ExitCode.SuperviseChildStartFailed, ExitCode.ShellProcessFailed, ExitCode.CdpUnavailable, ExitCode.PortInUse, ExitCode.ProfileInUse, ExitCode.ApplyVersion, ExitCode.ApplyVersionFailed, ExitCode.CalibrationNoPress, ExitCode.CalibrationSaveFailed,
            // The supervisor starts the child again at once, before this decision (AD-24); no end of the run either way.
            ExitCode.RestartRequested,
            // Codes of the setup modes (AD-32): the supervised child never returns them, so they keep the default.
            ExitCode.NewerInstalled, ExitCode.ShutdownFailed, ExitCode.RegisterFailed];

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
    }
}
