using MediaStation.Core.Cli;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 6.2 (AD-32, INV-8): the arguments of the setup modes and the start decision for them.</summary>
public sealed class SetupCliTests
{
    private static CliMode Mode(params string[] args) => Assert.IsType<CliParseResult.Parsed>(CliArgs.Parse(args)).Mode;

    private static string Reason(params string[] args) => Assert.IsType<CliParseResult.Invalid>(CliArgs.Parse(args)).Reason;

    [Fact]
    public void Register_alone_asks_for_the_defaults()
    {
        var mode = Assert.IsType<CliMode.Register>(Mode("--register"));

        Assert.Equal(new CliMode.Register(), mode);
        Assert.Equal("register", mode.LogName);
    }

    [Fact]
    public void Register_takes_its_options_in_any_order()
    {
        var expected = new CliMode.Register(Check: true, DataRoot: @"D:\dane stacji\", TaskName: "MediaStation Test", Autostart: false);

        Assert.Equal(expected, Mode("--register", "--check", "--data-root", @"D:\dane stacji\", "--task-name", "MediaStation Test", "--autostart", "off"));
        Assert.Equal(expected, Mode("--register", "--autostart", "off", "--task-name", "MediaStation Test", "--data-root", @"D:\dane stacji\", "--check"));
    }

    [Fact]
    public void Autostart_on_is_on()
    {
        Assert.True(Assert.IsType<CliMode.Register>(Mode("--register", "--autostart", "on")).Autostart);
    }

    [Theory]
    [InlineData("unknown --register option: --force", "--register", "--force")]
    [InlineData("unknown --register option: x", "--register", "--check", "x")]
    [InlineData("--check given more than once", "--register", "--check", "--check")]
    [InlineData("--task-name given more than once", "--register", "--task-name", "a", "--task-name", "b")]
    [InlineData("missing value after --data-root", "--register", "--data-root")]
    [InlineData("missing value after --task-name", "--register", "--task-name")]
    [InlineData("missing value after --autostart", "--register", "--autostart")]
    public void Register_with_a_wrong_shape_is_invalid(string reason, params string[] args)
    {
        Assert.Equal(reason, Reason(args));
    }

    [Theory]
    [InlineData("--data-root", "dane")]
    [InlineData("--data-root", @"\dane")]
    [InlineData("--data-root", "D:dane")]
    [InlineData("--data-root", "")]
    [InlineData("--task-name", "")]
    [InlineData("--task-name", "  ")]
    [InlineData("--task-name", "--check")]
    [InlineData("--task-name", @"Folder\Zadanie")]
    [InlineData("--task-name", "a/b")]
    [InlineData("--autostart", "true")]
    [InlineData("--autostart", "On")]
    public void Register_with_a_wrong_value_is_invalid(string option, string value)
    {
        Assert.StartsWith(option + " needs", Reason("--register", option, value));
    }

    [Theory]
    [InlineData("--shutdown", "shutdown")]
    [InlineData("--launch", "launch")]
    public void Shutdown_and_launch_take_no_argument(string flag, string logName)
    {
        Assert.Equal(logName, Mode(flag).LogName);
        Assert.Equal("nadmiarowy argument: x", Reason(flag, "x"));
    }

    [Theory]
    [InlineData("--register", "--shutdown")]
    [InlineData("--shutdown", "--launch")]
    [InlineData("--launch", "--register")]
    [InlineData("--supervise", "--register")]
    [InlineData("--smoke", "--shutdown")]
    [InlineData("--version", "--launch")]
    public void A_second_mode_is_a_repeated_mode(string first, string second)
    {
        Assert.Equal("tryb podano więcej niż raz", Reason(first, second));
    }

    [Fact]
    public void The_setup_modes_never_take_the_instance_mutex()
    {
        static bool Mutex() => throw new InvalidOperationException("The setup modes work beside a running app.");

        Assert.Equal(new StartDecision.Register(new CliMode.Register(Check: true)), StartDecision.Decide(["--register", "--check"], Mutex));
        Assert.IsType<StartDecision.Shutdown>(StartDecision.Decide(["--shutdown"], Mutex));
        Assert.IsType<StartDecision.Launch>(StartDecision.Decide(["--launch"], Mutex));
        Assert.Equal(ExitCode.InvalidArguments, Assert.IsType<StartDecision.Exit>(StartDecision.Decide(["--shutdown", "x"], Mutex)).Code);
    }

    [Theory]
    [InlineData("--register")]
    [InlineData("--register", "--force")]
    [InlineData("--shutdown")]
    [InlineData("--shutdown", "x")]
    [InlineData("--launch")]
    public void A_setup_request_is_known_by_its_first_argument_also_when_it_is_invalid(params string[] args)
    {
        Assert.True(StartDecision.TryGetSetup(args, out var parsed));
        Assert.Equal(CliArgs.Parse(args), parsed);
        Assert.False(StartDecision.DisablesWindowGhosting(args));
    }

    [Theory]
    [InlineData]
    [InlineData("--supervise")]
    [InlineData("--smoke", "--register")]
    [InlineData("--Register")]
    [InlineData("--check")]
    public void Another_start_is_not_a_setup_request(params string[] args)
    {
        Assert.False(StartDecision.TryGetSetup(args, out var parsed));
        Assert.Null(parsed);
    }
}
