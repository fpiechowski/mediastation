using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text.Json;
using MediaStation.App.Platform.System;
using MediaStation.Core.Cli;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;
using Xunit.Sdk;

namespace MediaStation.App.Tests;

/// <summary>
/// <see cref="SupervisorKillTests"/> counts all processes of the test exe, and other classes start that exe as a stand-in (for example
/// <see cref="InstallScriptTests"/>). So its tests do not run beside other tests.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SupervisorKillCollection
{
    public const string Name = "SupervisorKill";
}

/// <summary>
/// check-install#6 without the window (ticket 5.6): a real supervisor (<see cref="SupervisorStandIn"/>, the real <see cref="SupervisorRun"/>) starts a real child,
/// and the test ends the supervisor the way <c>Stop-Process</c> does, with no tree. The child must live on and nothing new may start.
/// Every process of the test has no window and ends in <c>finally</c>. The supervisor starts its child with the launcher of the product (ticket 5.9), the test reads the
/// processes during the whole quiet window, and a pid is opened only when its image and start time are right.
/// </summary>
[Collection(SupervisorKillCollection.Name)]
public class SupervisorKillTests
{
    /// <summary>
    /// The time the test looks at the processes after the kill: it observes that nothing happens, so it is not a limit of a wait. It is five times the first
    /// backoff of the supervisor (<see cref="SupervisorBackoff.InitialDelay"/>, 1 s); the live check looks for 10 s.
    /// </summary>
    private static readonly TimeSpan QuietWindow = 5 * SupervisorBackoff.InitialDelay;

    /// <summary>The time between two reads of the processes in the quiet window (ticket 5.9).</summary>
    private static readonly TimeSpan SampleInterval = TimeSpan.FromMilliseconds(250);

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
        DateTimeOffset? notBefore = null;
        var bodyPassed = false;
        try
        {
            // Processes of this exe that were there before the test (another run from the same output folder): they are not part of the sets below.
            var foreign = ImageProcesses(exe, new HashSet<int>()).Select(p => p.Id).ToHashSet();
            supervisor = StartSupervisor(exe, folder, restartOnce: false);
            notBefore = (new Win32ProcessIdentity().TryGet(supervisor.Id) ?? throw new InvalidOperationException("The identity of the supervisor is not readable.")).StartTime;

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
            child = OpenOwnProcess(childPid, exe, notBefore.Value);
            if (child is null)
            {
                Assert.Fail($"Pid {childPid} of superviseChildStarted is not a process of {exe} that started after the supervisor.");
            }

            var before = ImageProcesses(exe, foreign);
            Assert.Equal(new[] { supervisor.Id, childPid }.Order(), before.Select(p => p.Id).Order());
            Assert.Equal(supervisor.Id, before.Single(p => p.Id == childPid).ParentId);

            supervisor.Kill(entireProcessTree: false);
            await TestWait.UntilAsync(() => supervisor.HasExited, () => "The supervisor did not end after Kill.", ct: ct);
            // The processes are read all through the quiet window, not once at its end: a process that lives for a part of the window must show.
            var sinceKill = Stopwatch.StartNew();
            var samples = 0;
            while (true)
            {
                await Task.Delay(SampleInterval, ct);
                samples++;
                var where = $"(read {samples}, {sinceKill.Elapsed.TotalSeconds:F2} s after the kill)";
                child.Refresh();
                Assert.False(child.HasExited, "The child of the killed supervisor ended " + where);
                Assert.Equal([childPid], ImageProcesses(exe, foreign).Select(p => p.Id).ToList());
                Assert.True(ReadLog(logPath).Count(e => e.Msg == "superviseChildStarted") == 1, "The supervisor logged a second superviseChildStarted " + where);
                if (sinceKill.Elapsed >= QuietWindow)
                {
                    break;
                }
            }

            Assert.True(samples >= 2, $"The processes were read {samples} time(s) in the quiet window; at least 2 are needed.");
            bodyPassed = true;
        }
        finally
        {
            await CleanUpAsync(supervisor, child, logPath, exe, notBefore, folder, bodyPassed);
        }
    }

    /// <summary>
    /// Ticket 4.4 (AD-24): a real child ends with <see cref="ExitCode.RestartRequested"/> after a config error, and the real supervisor reads the code through the
    /// launcher of the product and starts the next child without a backoff. The config-blocked event of the first child does not touch the second.
    /// </summary>
    [Fact]
    public async Task A_child_that_ends_with_the_restart_code_is_started_again_at_once()
    {
        var ct = TestContext.Current.CancellationToken;
        var exe = Path.Combine(AppContext.BaseDirectory, "MediaStation.App.Tests.exe");
        Assert.True(File.Exists(exe), "The exe of the test project is missing: " + exe);
        var folder = Path.Combine(Path.GetTempPath(), "ms-supervisor-restart-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var logPath = Path.Combine(folder, SupervisorStandIn.SupervisorLogFile);
        Process? supervisor = null;
        DateTimeOffset? notBefore = null;
        var bodyPassed = false;
        try
        {
            supervisor = StartSupervisor(exe, folder, restartOnce: true);
            notBefore = (new Win32ProcessIdentity().TryGet(supervisor.Id) ?? throw new InvalidOperationException("The identity of the supervisor is not readable.")).StartTime;

            await TestWait.UntilAsync(
                () => supervisor.HasExited || ReadLog(logPath).Any(e => e.Msg == "superviseChildReady"),
                () => "The supervisor did not report a ready child. Log: " + LogText(logPath),
                ct: ct);
            Assert.False(supervisor.HasExited, "The supervisor ended. Log: " + LogText(logPath));

            var log = ReadLog(logPath);
            var started = log.Where(e => e.Msg == "superviseChildStarted").Select(e => e.Pid).ToList();
            Assert.Equal(2, started.Count);
            Assert.Equal(started[0], Assert.Single(log, e => e.Msg == "superviseChildRestartRequested").Pid);
            Assert.Equal(started[1], Assert.Single(log, e => e.Msg == "superviseChildReady").Pid);
            // This entry is the one of the backoff.
            Assert.DoesNotContain(log, e => e.Msg == "supervisorChildExited");
            bodyPassed = true;
        }
        finally
        {
            await CleanUpAsync(supervisor, child: null, logPath, exe, notBefore, folder, bodyPassed);
        }
    }

    private static Process StartSupervisor(string exe, string folder, bool restartOnce)
    {
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.Environment[SupervisorStandIn.FolderVariable] = folder;
        info.Environment[SupervisorStandIn.StartupHooksVariable] = Path.Combine(AppContext.BaseDirectory, "MediaStation.App.Tests.dll");
        info.Environment.Remove(SupervisedChild.EnvironmentVariable);
        if (restartOnce)
        {
            info.Environment[SupervisorStandIn.RestartOnceVariable] = "1";
        }

        return Process.Start(info)!;
    }

    /// <summary>The supervisor first, so it cannot start the child again; then every child it logged; then the folder. Each step runs when the one before it fails.</summary>
    private static async Task CleanUpAsync(Process? supervisor, Process? child, string logPath, string exe, DateTimeOffset? notBefore, string folder, bool bodyPassed)
    {
        var childId = child?.Id; // Read before EndAsync, which disposes the process.
        var errors = await EndAllAsync([() => EndAsync(supervisor), () => EndAsync(child)]);
        var others = new List<Func<Task>>();
        try
        {
            others.AddRange(OtherChildSteps(childId, logPath, exe, notBefore));
        }
        catch (IOException ex)
        {
            errors.Add($"The log of the supervisor is not readable: {ex.Message}");
        }

        others.Add(() =>
        {
            DeleteFolder(folder);
            return Task.CompletedTask;
        });
        errors.AddRange(await EndAllAsync(others));

        // A failed cleanup is a failure of the test only when the body passed: it never hides the failure of the body.
        if (bodyPassed && errors.Count > 0)
        {
            Assert.Fail("The cleanup failed: " + string.Join("; ", errors));
        }
    }

    /// <summary>One step per child that the supervisor logged as started, except <paramref name="knownId"/>. A pid that is not a process of <paramref name="exe"/> from <paramref name="notBefore"/> gets no step.</summary>
    private static List<Func<Task>> OtherChildSteps(int? knownId, string logPath, string exe, DateTimeOffset? notBefore)
    {
        var steps = new List<Func<Task>>();
        if (notBefore is null)
        {
            return steps; // The supervisor was not started, so it logged no child.
        }

        foreach (var pid in ReadLog(logPath).Where(e => e.Msg == "superviseChildStarted" && e.Pid is not null).Select(e => e.Pid!.Value).Distinct().Where(pid => pid != knownId))
        {
            var other = OpenOwnProcess(pid, exe, notBefore.Value);
            if (other is not null)
            {
                steps.Add(() => EndAsync(other));
            }
        }

        return steps;
    }

    /// <summary>Runs every step, also after one fails. A process that has ended already (<see cref="InvalidOperationException"/>) is no error; a <see cref="Win32Exception"/> and a <see cref="FailException"/> are written to the result.</summary>
    internal static async Task<List<string>> EndAllAsync(IEnumerable<Func<Task>> steps)
    {
        var errors = new List<string>();
        foreach (var step in steps)
        {
            try
            {
                await step();
            }
            catch (InvalidOperationException)
            {
                // The process has ended already.
            }
            catch (Exception ex) when (ex is Win32Exception or FailException)
            {
                errors.Add($"{ex.GetType().Name}: {ex.Message}");
            }
        }

        return errors;
    }

    /// <summary>
    /// The process with <paramref name="pid"/>, or <c>null</c> when there is none or it is not a process of <paramref name="exe"/> (case-insensitive) that started at <paramref name="notBefore"/> or later:
    /// a pid that the system gave to another process after the child ended is not ours to kill or to read.
    /// </summary>
    internal static Process? OpenOwnProcess(int pid, string exe, DateTimeOffset notBefore)
    {
        if (pid <= 0)
        {
            return null;
        }

        Process process;
        try
        {
            process = Process.GetProcessById(pid);
        }
        catch (ArgumentException)
        {
            return null; // No process has this pid.
        }

        var identity = new Win32ProcessIdentity().TryGet(pid);
        if (identity is not null && string.Equals(identity.Exe, exe, StringComparison.OrdinalIgnoreCase) && identity.StartTime >= notBefore)
        {
            return process;
        }

        process.Dispose();
        return null;
    }

    [Fact]
    public async Task The_cleanup_runs_every_step_after_a_Win32Exception_or_a_FailException()
    {
        var ran = new List<string>();

        var errors = await EndAllAsync(
        [
            () =>
            {
                ran.Add("win32");
                throw new Win32Exception("Access is denied.");
            },
            () =>
            {
                ran.Add("fail");
                Assert.Fail("The process did not end.");
                return Task.CompletedTask;
            },
            () =>
            {
                ran.Add("ended");
                throw new InvalidOperationException("No process is associated with this object.");
            },
            () =>
            {
                ran.Add("last");
                return Task.CompletedTask;
            },
        ]);

        Assert.Equal(["win32", "fail", "ended", "last"], ran);
        Assert.Equal(2, errors.Count);
        Assert.Contains("Win32Exception", errors[0], StringComparison.Ordinal);
        Assert.Contains("FailException", errors[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_pid_is_opened_only_with_the_image_and_a_start_time_not_before_the_given_time()
    {
        var exe = Environment.ProcessPath!;
        var pid = Environment.ProcessId;

        using (var own = OpenOwnProcess(pid, exe, DateTimeOffset.UtcNow.AddDays(-1)))
        {
            Assert.NotNull(own);
            Assert.Equal(pid, own.Id);
        }

        using (var upper = OpenOwnProcess(pid, exe.ToUpperInvariant(), DateTimeOffset.UtcNow.AddDays(-1)))
        {
            Assert.NotNull(upper); // The path is compared without case.
        }

        Assert.Null(OpenOwnProcess(pid, Path.Combine(AppContext.BaseDirectory, "another-image.exe"), DateTimeOffset.UtcNow.AddDays(-1)));
        Assert.Null(OpenOwnProcess(pid, exe, DateTimeOffset.UtcNow.AddHours(1)));
        Assert.Null(OpenOwnProcess(-1, exe, DateTimeOffset.UtcNow.AddDays(-1)));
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
