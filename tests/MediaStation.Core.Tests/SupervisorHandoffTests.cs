using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>The pure plan of the handoff (AD-17, ticket 11.11): the task command, the new supervisor's arguments and the reasons it is refused.</summary>
public class SupervisorHandoffTests
{
    private static readonly InstallContext Install = new(@"C:\i", "1.0.0", "MediaStation-Test");

    private static HandoffResult Plan(string version = "1.0.1", InstallContext? install = null, Func<string, bool>? exists = null) =>
        SupervisorHandoff.Plan(install ?? Install, version, exists ?? (_ => true));

    [Fact]
    public void The_plan_repoints_the_named_task_at_the_exe_of_the_new_version_with_only_the_supervise_flag()
    {
        var planned = Assert.IsType<HandoffResult.Planned>(Plan());

        Assert.Equal(
            new HandoffPlan("MediaStation-Test", @"C:\i\1.0.1\MediaStation.exe", @"C:\i\1.0.1", "--supervise", "1.0.0"),
            planned.Plan);
    }

    [Fact]
    public void The_new_supervisor_gets_supervise_and_the_version_to_return_to_as_separate_arguments()
    {
        Assert.Equal(["--supervise", "--rollback-to", "1.0.0"], SupervisorHandoff.NewSupervisorArguments("1.0.0"));
        Assert.Equal("--supervise", SupervisorHandoff.TaskArguments);
    }

    [Fact]
    public void The_plan_of_a_rollback_has_the_same_task_command_and_a_new_supervisor_with_only_the_supervise_flag()
    {
        var planned = Assert.IsType<HandoffResult.Planned>(SupervisorHandoff.PlanRollback(Install with { CurrentVersion = "1.0.1" }, "1.0.0", _ => true));

        Assert.Equal(new HandoffPlan("MediaStation-Test", @"C:\i\1.0.0\MediaStation.exe", @"C:\i\1.0.0", "--supervise", null), planned.Plan);
        Assert.Equal(["--supervise"], planned.Plan.SupervisorArguments);
    }

    [Fact]
    public void The_new_supervisor_of_a_plain_handoff_still_returns_to_the_current_version()
    {
        var planned = Assert.IsType<HandoffResult.Planned>(Plan());

        Assert.Equal(["--supervise", "--rollback-to", "1.0.0"], planned.Plan.SupervisorArguments);
    }

    [Theory]
    [InlineData("1.0.1", ApplyVersionTarget.SameVersion)]
    [InlineData("1.0.0", ApplyVersionTarget.NoExe)]
    [InlineData("..", ApplyVersionTarget.NotInInstallRoot)]
    public void A_rollback_to_the_current_version_a_missing_exe_or_a_path_is_refused(string rollbackTo, string reason)
    {
        // Only the exe of "1.0.0" is missing; the other names are refused before the disk is asked.
        var result = SupervisorHandoff.PlanRollback(Install with { CurrentVersion = "1.0.1" }, rollbackTo, path => !path.Contains(@"\1.0.0\", StringComparison.Ordinal));

        Assert.Equal(new HandoffResult.Rejected(reason), result);
    }

    [Fact]
    public void A_rollback_without_an_installation_or_a_task_name_has_no_plan()
    {
        Assert.Equal(new HandoffResult.Rejected(ApplyVersionTarget.NotInstalled), SupervisorHandoff.PlanRollback(null, "1.0.0", _ => true));
        Assert.Equal(new HandoffResult.Rejected(SupervisorHandoff.NoTaskName), SupervisorHandoff.PlanRollback(Install with { TaskName = null }, "1.0.0", _ => true));
    }

    [Fact]
    public void The_task_name_comes_only_from_the_install_context()
    {
        var planned = Assert.IsType<HandoffResult.Planned>(Plan(install: Install with { TaskName = "Other" }));

        Assert.Equal("Other", planned.Plan.TaskName);
    }

    [Fact]
    public void An_install_root_with_a_trailing_separator_gives_the_same_plan()
    {
        var planned = Assert.IsType<HandoffResult.Planned>(Plan(install: Install with { InstallRoot = @"C:\i\" }));

        Assert.Equal(@"C:\i\1.0.1\MediaStation.exe", planned.Plan.ExePath);
    }

    [Theory]
    [InlineData("1.0.0", ApplyVersionTarget.SameVersion)]
    [InlineData("..", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"..\1.0.1", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData("x", ApplyVersionTarget.InvalidVersionName)]
    [InlineData("1.0", ApplyVersionTarget.InvalidVersionName)]
    public void A_version_the_rules_refuse_gives_no_plan(string version, string reason)
    {
        Assert.Equal(new HandoffResult.Rejected(reason), Plan(version));
    }

    [Fact]
    public void A_version_folder_without_an_exe_gives_no_plan()
    {
        Assert.Equal(new HandoffResult.Rejected(ApplyVersionTarget.NoExe), Plan(exists: _ => false));
    }

    [Fact]
    public void An_exe_without_install_json_does_no_handoff()
    {
        Assert.Equal(new HandoffResult.Rejected(ApplyVersionTarget.NotInstalled), SupervisorHandoff.Plan(null, "1.0.1", _ => true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Install_json_without_a_task_name_does_no_handoff(string? taskName)
    {
        Assert.Equal(new HandoffResult.Rejected(SupervisorHandoff.NoTaskName), Plan(install: Install with { TaskName = taskName }));
    }

    [Fact]
    public void A_running_folder_that_is_not_a_version_name_does_no_handoff_because_there_is_nothing_to_roll_back_to()
    {
        Assert.Equal(
            new HandoffResult.Rejected(SupervisorHandoff.InvalidCurrentVersion),
            Plan(install: Install with { CurrentVersion = "bin" }));
    }
}
