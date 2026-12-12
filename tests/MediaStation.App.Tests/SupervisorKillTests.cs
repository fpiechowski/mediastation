using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text.Json;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// check-install#6 without the window (ticket 5.6): a real supervisor (<see cref="SupervisorStandIn"/>, the real <see cref="SupervisorRun"/>) starts a real child,
/// and the test ends the supervisor the way <c>Stop-Process</c> does, with no tree. The child must live on and nothing new may start.
/// Every process of the test has no window and ends in <c>finally</c>.
/// </summary>
public class SupervisorKillTests
{
    /// <summary>
    /// The time the test looks at the processes after the kill: it observes that nothing happens, so it is not a limit of a wait. It is five times the first
    /// backoff of the supervisor (<see cref="SupervisorBackoff.InitialDelay"/>, 1 s); the live check looks for 10 s.
    /// </summary>
    private static readonly TimeSpan QuietWindow = 5 * SupervisorBackoff.InitialDelay;

    [Fact]
    public async Task Killing_the_supervisor_leaves_its_child_running_and_starts_nothing_new()
    {
        var ct = TestContext.Current.CancellationToken;
        var exe = Path.Combine(AppContext.BaseDirectory, "MediaStation.App.Tests.exe");
        Assert.True(File.Exists(exe), "The exe of the test project is missing: " + exe);
        var folder = Path.Combine(Path.GetTempPath(), "ms-supervisor-kill-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var logPath = Path.Combine(folder, SupervisorStandIn.SupervisorLogFile);
        Process? supervisor = null;
        Process? child = null;
        try
        {
            // Processes of this exe that were there before the test (another run from the same output folder): they are not part of the sets below.
            var foreign = ImageProcesses(exe, new HashSet<int>()).Select(p => p.Id).ToHashSet();
            var info = new ProcessStartInfo(exe)
            {
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            info.Environment[SupervisorStandIn.FolderVariable] = folder;
            info.Environment[SupervisorStandIn.StartupHooksVariable] = Path.Combine(AppContext.BaseDirectory, "MediaStation.App.Tests.dll");
            info.Environment.Remove(SupervisedChild.EnvironmentVariable);
            supervisor = Process.Start(info)!;

            await TestWait.UntilAsync(
                () => supervisor.HasExited || ReadLog(logPath).Any(e => e.Msg == "superviseChildReady"),
                () => "The supervisor did not report a ready child. Log: " + LogText(logPath),
                ct: ct);
            if (supervisor.HasExited)
            {
                Assert.Fail($"The supervisor ended with code {supervisor.ExitCode} before its child was ready. Log: {LogText(logPath)}");
            }

            var started = ReadLog(logPath).Where(e => e.Msg == "superviseChildStarted").ToList();
            var childPid = Assert.Single(started).Pid ?? throw new InvalidOperationException("superviseChildStarted has no pid.");
            Assert.Contains(ReadLog(logPath), e => e.Msg == "superviseChildReady" && e.Pid == childPid);
            child = Process.GetProcessById(childPid);

            var before = ImageProcesses(exe, foreign);
            Assert.Equal(new[] { supervisor.Id, childPid }.Order(), before.Select(p => p.Id).Order());
            Assert.Equal(supervisor.Id, before.Single(p => p.Id == childPid).ParentId);

            supervisor.Kill(entireProcessTree: false);
            await TestWait.UntilAsync(() => supervisor.HasExited, () => "The supervisor did not end after Kill.", ct: ct);
            await Task.Delay(QuietWindow, ct);

            child.Refresh();
            Assert.False(child.HasExited, "The child of the killed supervisor ended.");
            Assert.Equal([childPid], ImageProcesses(exe, foreign).Select(p => p.Id).ToList());
            Assert.Single(ReadLog(logPath), e => e.Msg == "superviseChildStarted");
        }
        finally
        {
            // The supervisor first, so it cannot start the child again; then every child it logged; then the folder. Each step runs when the one before it throws.
            try
            {
                await EndAsync(supervisor);
            }
            finally
            {
                try
                {
                    await EndChildrenAsync(child, logPath);
                }
                finally
                {
                    DeleteFolder(folder);
                }
            }
        }
    }

    /// <summary>Ends <paramref name="known"/> and every other child that the supervisor logged as started, so a supervisor that started a second child leaves none behind.</summary>
    private static async Task EndChildrenAsync(Process? known, string logPath)
    {
        var knownId = known?.Id;
        await EndAsync(known);
        foreach (var pid in ReadLog(logPath).Where(e => e.Msg == "superviseChildStarted" && e.Pid is not null).Select(e => e.Pid!.Value).Distinct().Where(pid => pid != knownId))
        {
            Process other;
            try
            {
                other = Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                continue; // The child has ended already.
            }

            await EndAsync(other);
        }
    }

    private static void DeleteFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The folder of a test in the temp folder; a handle that a scanner holds is no failure of the test.
        }
    }

    private static async Task EndAsync(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: false);
            }

            await TestWait.UntilAsync(() => process.HasExited, () => $"Process {process.Id} did not end.");
        }
        catch (InvalidOperationException)
        {
            // The process has ended already.
        }
        finally
        {
            process.Dispose();
        }
    }

    /// <summary>The processes whose image is <paramref name="exe"/> (the full path, case-insensitive), without the process of the test and the pids in <paramref name="ignore"/>.</summary>
    private static List<(int Id, int ParentId)> ImageProcesses(string exe, ISet<int> ignore)
    {
        var result = new List<(int Id, int ParentId)>();
        var name = Path.GetFileName(exe).Replace("'", "''", StringComparison.Ordinal);
        using var searcher = new ManagementObjectSearcher($"SELECT ProcessId, ParentProcessId, ExecutablePath FROM Win32_Process WHERE Name = '{name}'");
        using var rows = searcher.Get();
        foreach (var row in rows)
        {
            using (row)
            {
                var id = (int)(uint)row["ProcessId"];
                if (id != Environment.ProcessId && !ignore.Contains(id) && string.Equals((string?)row["ExecutablePath"], exe, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add((id, (int)(uint)row["ParentProcessId"]));
                }
            }
        }

        return result;
    }

    private static List<(string Msg, int? Pid)> ReadLog(string path)
    {
        var entries = new List<(string Msg, int? Pid)>();
        if (!File.Exists(path))
        {
            return entries;
        }

        foreach (var line in ReadLines(path))
        {
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                int? pid = root.TryGetProperty("data", out var data) && data.TryGetProperty("pid", out var value) && value.TryGetInt32(out var number) ? number : null;
                entries.Add((root.GetProperty("msg").GetString() ?? string.Empty, pid));
            }
            catch (JsonException)
            {
                // The supervisor is writing this line right now; the next read sees it whole.
            }
        }

        return entries;
    }

    private static string LogText(string path) => File.Exists(path) ? string.Join(" | ", ReadLines(path)) : "(no file)";

    private static List<string> ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var lines = new List<string>();
        while (reader.ReadLine() is { Length: > 0 } line)
        {
            lines.Add(line);
        }

        return lines;
    }
}
