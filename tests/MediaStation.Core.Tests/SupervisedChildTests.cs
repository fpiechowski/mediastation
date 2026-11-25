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
}
