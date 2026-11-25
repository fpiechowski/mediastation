using MediaStation.App.Supervise;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Tests;

/// <summary>
/// The supervisor starts its child with no arguments (AD-2): a child that got <c>--supervise</c> would become a supervisor
/// itself and start children without end. The launcher port of Core has no argument parameter; this pins the adapter. The
/// child learns that it is supervised from the environment, which is the only channel it has.
/// </summary>
public class SuperviseStartInfoTests
{
    private const string Exe = @"C:\install\1.2.3\MediaStation.exe";
    private const string Folder = @"C:\install\1.2.3";

    [Fact]
    public void The_child_gets_the_same_exe_no_arguments_and_its_own_folder()
    {
        var info = SuperviseMode.CreateStartInfo(Exe, Folder, 4242);

        Assert.Equal(Exe, info.FileName);
        Assert.Equal(string.Empty, info.Arguments);
        Assert.Empty(info.ArgumentList);
        Assert.Equal(Folder, info.WorkingDirectory);
        Assert.False(info.UseShellExecute);
    }

    [Fact]
    public void The_child_gets_the_pid_of_the_supervisor_in_its_environment()
    {
        var info = SuperviseMode.CreateStartInfo(Exe, Folder, 4242);

        Assert.Equal("4242", info.Environment[SupervisedChild.EnvironmentVariable]);
        Assert.True(SupervisedChild.IsSupervised(info.Environment[SupervisedChild.EnvironmentVariable]));
    }
}
