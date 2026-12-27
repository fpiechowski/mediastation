using System.Diagnostics;
using MediaStation.App.Supervise;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;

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
    /// the next child adopts them. A fake child cannot show that, so this one is real: a shell with a long-running process under it. The process under the
    /// shell is picked by its image name, not by the order of the rows: the console host (<c>conhost.exe</c>) lives under the shell too, and it is the
    /// first row. It ends with the shell when <c>Kill</c> comes before <c>ping</c> starts (DW-344, backlog-35).
    /// </summary>
    [Fact]
    public async Task Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive()
    {
        using var shell = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 600 127.0.0.1 > nul")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;
        Process? grandchild = null;
        try
        {
            var grandchildId = 0;
            var seen = new List<(int Id, string Name)>();
            var clock = Stopwatch.StartNew();
            while (grandchildId == 0 && clock.Elapsed < TimeSpan.FromSeconds(30))
            {
                seen = ChildrenOf(shell.Id);
                grandchildId = PickChildNamed(seen, "PING.EXE");
                if (grandchildId == 0)
                {
                    await Task.Delay(100, TestContext.Current.CancellationToken);
                }
            }

            Assert.True(grandchildId != 0, "PING.EXE did not appear under the shell in 30 s. Rows seen last: " + string.Join(", ", seen.Select(r => $"{r.Name}:{r.Id}")));
            grandchild = Process.GetProcessById(grandchildId);
            Assert.Equal("PING", grandchild.ProcessName, ignoreCase: true);
            Assert.False(grandchild.HasExited);

            new SuperviseMode.ProcessChild(shell).Kill();

            Assert.True(shell.WaitForExit(TestWait.HangGuard));
            grandchild.Refresh();
            Assert.False(grandchild.HasExited);
        }
        finally
        {
            KillIfAlive(grandchild, entireProcessTree: false);
            KillIfAlive(shell, entireProcessTree: true);
            grandchild?.Dispose();
        }
    }

    [Theory]
    [InlineData("conhost.exe:10,PING.EXE:20", 20)]
    [InlineData("PING.EXE:20,conhost.exe:10", 20)]
    [InlineData("conhost.exe:10", 0)]
    [InlineData("", 0)]
    [InlineData("ping.exe:20", 20)]
    public void The_grandchild_is_picked_by_its_image_name_whatever_the_order_of_the_rows(string rows, int expected)
    {
        var parsed = rows.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(row => row.Split(':'))
            .Select(parts => (Id: int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), Name: parts[0]))
            .ToList();

        Assert.Equal(expected, PickChildNamed(parsed, "PING.EXE"));
    }

    internal static int PickChildNamed(IEnumerable<(int Id, string Name)> rows, string image) =>
        rows.Where(r => string.Equals(r.Name, image, StringComparison.OrdinalIgnoreCase))
            .Select(r => r.Id)
            .FirstOrDefault();

    private static List<(int Id, string Name)> ChildrenOf(int parentId)
    {
        var children = new List<(int Id, string Name)>();
        using var searcher = new System.Management.ManagementObjectSearcher($"SELECT ProcessId, Name FROM Win32_Process WHERE ParentProcessId = {parentId}");
        using var rows = searcher.Get();
        foreach (var row in rows)
        {
            using (row)
            {
                children.Add(((int)(uint)row["ProcessId"], (string)row["Name"]));
            }
        }

        return children;
    }

    private static void KillIfAlive(Process? process, bool entireProcessTree)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree);
            }
        }
        catch (InvalidOperationException)
        {
            // The process has ended already.
        }
        catch (ArgumentException)
        {
            // The process has ended already.
        }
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
