using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class SupervisedChildTests
{
    [Theory]
    [InlineData("1", true)]
    [InlineData("4242", true)]
    [InlineData("2147483647", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("abc", false)]
    [InlineData("0", false)]
    [InlineData("-5", false)]
    [InlineData("+5", false)]
    [InlineData(" 5", false)]
    [InlineData("5 ", false)]
    [InlineData("1.5", false)]
    [InlineData("99999999999", false)]
    public void Only_a_positive_integer_marks_a_supervised_child(string? value, bool expected)
    {
        Assert.Equal(expected, SupervisedChild.IsSupervised(value));
    }

    [Fact]
    public void The_variable_name_is_the_documented_one()
    {
        Assert.Equal("MEDIASTATION_SUPERVISOR_PID", SupervisedChild.EnvironmentVariable);
    }

    [Fact]
    public void The_ready_event_is_named_by_the_pid_of_the_supervisor_in_the_session_namespace()
    {
        Assert.Equal(@"Local\MediaStation.Ready.4242", SupervisedChild.ReadyEventName(4242));
    }

    [Fact]
    public void The_config_blocked_event_is_named_by_the_pid_of_the_supervisor_in_the_session_namespace()
    {
        Assert.Equal(@"Local\MediaStation.ConfigBlocked.4242", SupervisedChild.ConfigBlockedEventName(4242));
        Assert.NotEqual(SupervisedChild.ReadyEventName(4242), SupervisedChild.ConfigBlockedEventName(4242));
    }

    [Theory]
    [InlineData("4242", 4242)]
    [InlineData("1", 1)]
    [InlineData(null, null)]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData("abc", null)]
    public void The_supervisor_pid_is_read_with_the_same_rule_as_the_supervised_mark(string? value, int? expected)
    {
        Assert.Equal(expected, SupervisedChild.SupervisorPid(value));
        Assert.Equal(expected is not null, SupervisedChild.IsSupervised(value));
    }
}
