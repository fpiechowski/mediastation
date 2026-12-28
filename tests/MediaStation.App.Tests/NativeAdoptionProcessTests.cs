using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Native;
using MediaStation.App.Platform.System;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;
using Windows.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// The adoption of a <c>native</c> program on a real process without a window (ticket 2.11): a copy of Windows PowerShell in a folder with a space.
/// The process list, the command line, its split, the parent map and the desktop are the real sources; only the window list is a fake.
/// </summary>
public class NativeAdoptionProcessTests
{
    private const string AppId = "program-00000001";

    // Windows gives this pid to the System process.
    private const int SystemPid = 4;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_host_adopts_the_running_program_by_its_path_and_arguments()
    {
        // The program inherits the rights of this process: a CI runner has administrator rights, a normal user has not. Measured here and
        // not with `ProcessElevation`, which is what the host uses.
        using var identity = WindowsIdentity.GetCurrent();
        var administrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        var folder = Path.Combine(Path.GetTempPath(), "ms adopt " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        IHostProcess? started = null;
        try
        {
            var exe = Path.Combine(folder, "powershell.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), exe);
            var script = Path.Combine(folder, "wait.ps1");
            File.WriteAllText(script, "[Console]::In.ReadLine()");
            string[] args = ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "one", "two words", @"--path=C:\a b\", "say \"hi\""];
            var entry = new NativeApp(AppId, AppCategory.Video, "Wait", string.Empty, exe) { Args = args };
            var windows = new OneWindow();
            var first = new Run(entry, windows, profiles: folder, info =>
            {
                info.CreateNoWindow = true;
                info.RedirectStandardInput = true;
                started = SystemHostProcess.Start(info);
                windows.Pid = started!.Id;
                return started;
            });

            first.Port.Start(new StartApp(1, AppId));
            await first.WaitFacts(2);
            Assert.Equal([new AppWindowAttached(AppId, OneWindow.Hwnd, started!.Id, Adopted: false, administrator), new CommandCompleted(1)], first.Facts);

            var line = Assert.Single(ProcessCommandLines.All(), process => process.Pid == started.Id).CommandLine;
            Assert.Equal(args, WindowsCommandLine.Arguments(line));

            // The rule on the real process tree: with the program in the role of MediaStation, this test process is above it and is no root.
            // With the System process in that role, which is not below the test process, it is one.
            Assert.Contains(Environment.ProcessId, RootsOf(Environment.ProcessId, ownPid: SystemPid));
            Assert.DoesNotContain(Environment.ProcessId, RootsOf(Environment.ProcessId, ownPid: started.Id));

            // As after a restart of MediaStation: a new host with the same entry.
            var next = new Run(entry, windows, profiles: folder);
            next.Port.Probe(new ProbeExisting(2, AppId));
            await next.WaitFacts(1);
            Assert.Equal([new AppWindowAttached(AppId, OneWindow.Hwnd, started.Id, Adopted: true, administrator)], next.Facts);

            var other = new Run(entry with { Args = [.. args[..^1], "say \"ho\""] }, windows, profiles: folder);
            other.Port.Probe(new ProbeExisting(3, AppId));
            await other.WaitSearch();
            Assert.Empty(other.Facts);
        }
        finally
        {
            if (started is not null)
            {
                started.KillTree();
                await started.WaitForExitAsync(Ct).WaitAsync(TestWait.HangGuard, Ct);
            }

            await DeleteAsync(folder);
        }
    }

    /// <summary>
    /// Ticket 2.12 (BUG-01, BUG-04, BUG-07): the real wrapper on a process with the rights that a program with higher rights gives: the read of its state
    /// only. Windows refuses the kill and the wait on it, so each stop fails, and the end is seen by the reads every 250 ms.
    /// </summary>
    [Fact]
    public async Task A_program_that_windows_does_not_let_end_fails_each_stop_and_its_later_end_is_reported()
    {
        // A token with SeDebugPrivilege passes over the rights of the child, and a CI runner with administrator rights can have it enabled.
        try
        {
            Process.LeaveDebugMode();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1300)
        {
            // ERROR_NOT_ALL_ASSIGNED: the token does not hold the privilege.
        }

        var folder = Path.Combine(Path.GetTempPath(), "ms refuse " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        Process? child = null;
        try
        {
            var exe = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            var script = Path.Combine(folder, "wait.ps1");
            File.WriteAllText(script, "[Console]::Out.WriteLine('ready'); [Console]::In.ReadLine()");
            var entry = new NativeApp(AppId, AppCategory.Video, "Wait", string.Empty, exe) { Args = ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script] };
            var windows = new OneWindow();
            var run = new Run(
                entry,
                windows,
                profiles: folder,
                info =>
                {
                    info.CreateNoWindow = true;
                    info.RedirectStandardInput = true;
                    info.RedirectStandardOutput = true;
                    child = Process.Start(info)!;

                    // Only a program that runs already: a process that loses its rights while it starts can fail to start.
                    Assert.Equal("ready", child.StandardOutput.ReadLine());
                    AllowOnlyTheRead(child);
                    windows.Pid = child.Id;
                    return SystemHostProcess.Open(child.Id);
                },
                stoppingTimeout: TimeSpan.FromSeconds(4));
            run.Port.Start(new StartApp(1, AppId));
            await run.WaitFacts(2);
            Assert.IsType<CommandCompleted>(run.Facts[1]);

            // Windows refuses here what it refuses for a program with higher rights: the wait throws, the read does not.
            using (var opened = Process.GetProcessById(child!.Id))
            {
                Assert.Equal(5, (await Assert.ThrowsAsync<Win32Exception>(() => opened.WaitForExitAsync(Ct).WaitAsync(TestWait.HangGuard, Ct))).NativeErrorCode);
                Assert.False(opened.HasExited);
            }

            run.Port.Stop(new StopApp(2, AppId));
            await run.WaitFacts(3);
            Assert.Equal(new CommandFailed(2, ErrorCode.Unexpected), run.Facts[2]);
            run.Port.Stop(new StopApp(3, AppId));
            await run.WaitFacts(4);
            Assert.Equal(new CommandFailed(3, ErrorCode.Unexpected), run.Facts[3]);
            Assert.False(child.HasExited);

            await child.StandardInput.WriteLineAsync();
            await run.WaitFacts(5);
            Assert.Equal(AppId, Assert.IsType<ProcessExited>(run.Facts[4]).AppId);

            run.Port.Stop(new StopApp(4, AppId));
            await run.WaitFacts(6);
            Assert.Equal(new CommandCompleted(4), run.Facts[5]);
        }
        finally
        {
            if (child is not null)
            {
                // The handle of the start keeps its full rights.
                child.Kill();
                await child.WaitForExitAsync(Ct).WaitAsync(TestWait.HangGuard, Ct);
                child.Dispose();
            }

            await DeleteAsync(folder);
        }
    }

    /// <summary>Everyone gets the read of the state and the right to wait (<c>PROCESS_QUERY_LIMITED_INFORMATION</c>, <c>SYNCHRONIZE</c>), and nothing more.</summary>
    private static void AllowOnlyTheRead(Process process)
    {
        const uint daclSecurityInformation = 4;
        var descriptor = new RawSecurityDescriptor("D:P(A;;0x101000;;;WD)");
        var bytes = new byte[descriptor.BinaryLength];
        descriptor.GetBinaryForm(bytes, 0);
        if (!SetKernelObjectSecurity(process.SafeHandle, daclSecurityInformation, bytes))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetKernelObjectSecurity(SafeHandle handle, uint securityInformation, byte[] securityDescriptor);

    // Windows can hold the image file for a moment after the process has exited.
    private static async Task DeleteAsync(string folder)
    {
        var deadline = DateTime.UtcNow + TestWait.HangGuard;
        while (true)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && DateTime.UtcNow < deadline)
            {
                await Task.Delay(100, Ct);
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_command_line_gives_no_arguments_list(string? line) => Assert.Null(WindowsCommandLine.Arguments(line));

    [Theory]
    [InlineData("program.exe")]
    [InlineData("\"C:\\a b\\x.exe\"")]
    [InlineData("C:\\WINDOWS\\Explorer.EXE ")]
    public void A_line_with_the_program_only_gives_an_empty_list(string line) => Assert.Equal([], WindowsCommandLine.Arguments(line));

    [Fact]
    public void The_desktop_process_is_an_explorer_and_no_root_or_unknown_without_a_shell_window()
    {
        // Windows itself says whether there is a desktop, so a lookup that always gives null does not pass on a machine with one.
        if (PInvoke.GetShellWindow().IsNull)
        {
            Assert.Null(DesktopShell.ProcessId());
            return;
        }

        var pid = Assert.NotNull(DesktopShell.ProcessId());
        using var process = Process.GetProcessById(pid);
        Assert.Equal("explorer", process.ProcessName, ignoreCase: true);
        Assert.DoesNotContain(pid, RootsOf(pid, Environment.ProcessId));
    }

    /// <summary>The roots for an entry with the path and the arguments of the live process <paramref name="pid"/>, from the real sources.</summary>
    private static IReadOnlyList<int> RootsOf(int pid, int ownPid)
    {
        var processes = ProcessCommandLines.All();
        var target = Assert.Single(processes, process => process.Pid == pid);
        var foreign = new ForeignProcesses(@"C:\MS\profiles", static () => @"C:\MS\Moonlight.exe", ownPid, DesktopShell.ProcessId);
        return NativeAdoption.Roots(
            processes,
            Win32ProcessSnapshot.ParentMap(),
            Path.GetFullPath(target.ExecutablePath),
            Assert.IsAssignableFrom<IReadOnlyList<string>>(WindowsCommandLine.Arguments(target.CommandLine)),
            moonlightRegistered: false,
            foreign,
            WindowsCommandLine.Arguments);
    }

    /// <summary>One host with the real sources of the composition root; only the windows are a fake.</summary>
    private sealed class Run
    {
        private readonly object _gate = new();
        private readonly List<IOrchestratorMessage> _facts = [];
        private int _searches;

        public Run(NativeApp entry, IWindowApi windows, string profiles, Func<ProcessStartInfo, IHostProcess?>? start = null, TimeSpan? stoppingTimeout = null)
        {
            Port = new NativeAppHost(
                new RecordingLog(),
                Post,
                windows,
                Win32ProcessSnapshot.ParentMap,
                ListProcesses,
                start ?? SystemHostProcess.Start,
                SystemHostProcess.Open,
                static _ => false,
                TimeProvider.System,
                TimeSpan.FromSeconds(20),
                stoppingTimeout ?? TimeSpan.FromSeconds(45),
                WindowsCommandLine.Arguments,
                new ForeignProcesses(Path.Combine(profiles, "profiles"), () => Path.Combine(profiles, "Moonlight.exe"), Environment.ProcessId, DesktopShell.ProcessId),
                NativeExe.Find,
                ProcessElevation.Read,
                static _ => throw new NotSupportedException(),
                static _ => throw new NotSupportedException(),
                static _ => throw new NotSupportedException());
            Port.SetRegistry(new SetAppRegistry(0) { Entries = [entry] });
        }

        public NativeAppHost Port { get; }

        public IReadOnlyList<IOrchestratorMessage> Facts
        {
            get
            {
                lock (_gate)
                {
                    return _facts.ToArray();
                }
            }
        }

        public Task WaitFacts(int count) =>
            TestWait.UntilAsync(() => Facts.Count >= count, () => $"Expected {count} facts, got: {string.Join(", ", Facts)}.", ct: Ct);

        /// <summary>Waits until the host has the process list, and then gives it the time for a fact (a silent probe posts nothing to wait for).</summary>
        public async Task WaitSearch()
        {
            await TestWait.UntilAsync(() => Volatile.Read(ref _searches) > 0, () => "The probe did not take the process list.", ct: Ct);
            await Task.Delay(500, Ct);
        }

        private IReadOnlyList<ProcessCommandLine> ListProcesses()
        {
            var processes = ProcessCommandLines.All();
            Interlocked.Increment(ref _searches);
            return processes;
        }

        private void Post(IOrchestratorMessage message)
        {
            lock (_gate)
            {
                _facts.Add(message);
            }
        }
    }

    /// <summary>A window list with one window of the process <see cref="Pid"/>; the host has no right to any other member (AD-14).</summary>
    private sealed class OneWindow : IWindowApi
    {
        public const long Hwnd = 1001;

        private volatile int _pid;

        public int Pid
        {
            get => _pid;
            set => _pid = value;
        }

        public IReadOnlyList<WindowInfo> EnumerateTopLevel() => _pid == 0 ? [] : [new WindowInfo(Hwnd, _pid, "WaitWindow", Visible: true, HasOwner: false)];

        public bool IsWindow(long hwnd) => throw new NotSupportedException();

        public bool IsIconic(long hwnd) => throw new NotSupportedException();

        public bool IsVisible(long hwnd) => throw new NotSupportedException();

        public string? AppUserModelId(long hwnd) => throw new NotSupportedException();

        public bool IsCloaked(long hwnd) => throw new NotSupportedException();

        public bool IsChromiumKiosk(long hwnd) => throw new NotSupportedException();

        public bool ShowAsync(long hwnd, WindowShow show) => throw new NotSupportedException();

        public bool RaiseAsync(long hwnd) => throw new NotSupportedException();

        public bool ShowOskWindow(long hwnd) => throw new NotSupportedException();

        public bool SetForeground(long hwnd) => throw new NotSupportedException();

        public bool SimulateAlt() => throw new NotSupportedException();

        public bool SetForegroundAttached(long hwnd) => throw new NotSupportedException();

        public ForegroundWindow GetForeground() => throw new NotSupportedException();
    }
}
