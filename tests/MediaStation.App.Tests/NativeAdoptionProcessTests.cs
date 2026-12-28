using System.Diagnostics;
using System.IO;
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

        public Run(NativeApp entry, IWindowApi windows, string profiles, Func<ProcessStartInfo, IHostProcess?>? start = null)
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
                TimeSpan.FromSeconds(45),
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
