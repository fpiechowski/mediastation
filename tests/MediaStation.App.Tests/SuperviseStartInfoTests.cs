using System.Diagnostics;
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

    /// <summary>
    /// The 120 s limit of readiness (AD-17, ticket 11.12) ends the process of the child and only it: the browsers and Moonlight the child started live on until
    /// the next child adopts them. A fake child cannot show that, so this one is real: a shell with a long-running process under it.
    /// </summary>
    [Fact]
    public async Task Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive()
    {
        using var shell = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 60 127.0.0.1 > nul")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;
        var grandchildId = 0;
        try
        {
            for (var attempt = 0; attempt < 100 && grandchildId == 0; attempt++)
            {
                grandchildId = FindChildOf(shell.Id);
                if (grandchildId == 0)
                {
                    await Task.Delay(100, TestContext.Current.CancellationToken);
                }
            }

            Assert.NotEqual(0, grandchildId);

            new SuperviseMode.ProcessChild(shell).Kill();

            Assert.True(shell.WaitForExit(10_000));
            using var grandchild = Process.GetProcessById(grandchildId);
            Assert.False(grandchild.HasExited);
        }
        finally
        {
            if (grandchildId != 0)
            {
                try
                {
                    using var grandchild = Process.GetProcessById(grandchildId);
                    grandchild.Kill();
                }
                catch (ArgumentException)
                {
                    // The process has ended already.
                }
            }
        }
    }

    private static int FindChildOf(int parentId)
    {
        using var searcher = new System.Management.ManagementObjectSearcher($"SELECT ProcessId FROM Win32_Process WHERE ParentProcessId = {parentId}");
        using var rows = searcher.Get();
        foreach (var row in rows)
        {
            using (row)
            {
                return (int)(uint)row["ProcessId"];
            }
        }

        return 0;
    }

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
