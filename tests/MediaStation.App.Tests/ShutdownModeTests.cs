using System.Diagnostics;
using System.IO;
using MediaStation.App.Platform.Audio;
using MediaStation.App.Platform.System;
using MediaStation.App.Setup;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 6.2 (E06-REQ-03, AD-32): <c>--shutdown</c>. The order and the times run on fake processes and artificial time. The kill runs on copies of
/// <c>PING.EXE</c> in a temporary folder; the list of the real processes is only what the test started, so no test can reach a running app. Each
/// test has its own shutdown event.
/// </summary>
public sealed class ShutdownModeTests : IDisposable
{
    private const string Root = @"C:\app";

    private readonly string _eventName = $@"Local\MediaStation.Test.Shutdown.{Guid.NewGuid():N}";
    private readonly string _folder = Directory.CreateTempSubdirectory("ms-shutdown-").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordingLog _log = new();
    private readonly List<Process> _started = [];
    private readonly FakeProcesses _processes;

    public ShutdownModeTests() => _processes = new FakeProcesses(_time, _eventName);

    public void Dispose()
    {
        foreach (var process in _started)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit();
            }

            process.Dispose();
        }

        Directory.Delete(_folder, recursive: true);
    }

    private EventWaitHandle Event(bool set = false) => new(set, EventResetMode.ManualReset, _eventName);

    private async Task<ExitCode> Shutdown()
    {
        var run = ShutdownMode.RunAsync(Root, _eventName, _processes, _time, _log);
        var guard = Stopwatch.StartNew();
        while (!run.IsCompleted)
        {
            Assert.True(guard.Elapsed < TimeSpan.FromSeconds(60), "--shutdown does not end");
            _time.Advance(ShutdownMode.Poll);
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        return await run;
    }

    [Fact]
    public async Task Without_own_processes_nothing_happens()
    {
        using var shutdown = Event(set: true);

        Assert.Equal(ExitCode.Ok, await Shutdown());

        Assert.True(shutdown.WaitOne(0));
        Assert.Empty(_processes.Kills);
    }

    [Fact]
    public async Task Processes_that_end_after_the_event_are_not_killed()
    {
        using var shutdown = Event();
        _processes.Add(1, 2);
        _processes.ExitAfterEvent = TimeSpan.FromSeconds(10);

        Assert.Equal(ExitCode.Ok, await Shutdown());

        Assert.Empty(_processes.Kills);
        Assert.False(shutdown.WaitOne(0)); // The event is reset, so a later start does not end at once.
        Assert.Contains("shutdownRequested", _log.Messages());
    }

    [Fact]
    public async Task After_15_seconds_the_supervisors_are_killed_first_and_then_the_rest()
    {
        using var shutdown = Event();
        _processes.Add(1, 2, 3);
        _processes.SupervisorPids.Add(3);

        Assert.Equal(ExitCode.Ok, await Shutdown());

        Assert.Equal([3, 1, 2], _processes.Kills.Select(kill => kill.Pid));
        Assert.All(_processes.Kills, kill => Assert.True(kill.At >= TimeSpan.FromSeconds(15), kill.At.ToString()));
        Assert.All(_processes.Kills, kill => Assert.True(kill.At < TimeSpan.FromSeconds(20), kill.At.ToString()));
        Assert.False(shutdown.WaitOne(0));
    }

    [Fact]
    public async Task A_version_without_the_event_is_killed_at_once_in_the_same_order()
    {
        _processes.Add(1, 2);
        _processes.SupervisorPids.Add(2);

        Assert.Equal(ExitCode.Ok, await Shutdown());

        Assert.Equal([2, 1], _processes.Kills.Select(kill => kill.Pid));
        Assert.All(_processes.Kills, kill => Assert.True(kill.At < TimeSpan.FromSeconds(1), kill.At.ToString()));
    }

    [Fact]
    public async Task An_event_that_windows_refuses_leaves_the_kill()
    {
        using var refused = ShutdownListenerTests.Refused(_eventName);
        _processes.Add(1);

        Assert.Equal(ExitCode.Ok, await Shutdown());

        Assert.Equal([1], _processes.Kills.Select(kill => kill.Pid));
        Assert.Contains("shutdownEventUnavailable", _log.Messages());
    }

    // A process that ends loses its path before it leaves the list, and it can still hold its files.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_process_that_is_still_ending_is_not_gone(bool ends)
    {
        _processes.Add(1);
        _processes.AfterKill = pid => _processes.Unreadable.Add(pid);
        var killed = TimeSpan.Zero;
        if (ends)
        {
            _processes.OnScan = at =>
            {
                if (_processes.Kills.Count > 0 && at - _processes.Kills[0].At >= TimeSpan.FromSeconds(1))
                {
                    _processes.Unreadable.Clear();
                    killed = at;
                }
            };
        }

        Assert.Equal(ends ? ExitCode.Ok : ExitCode.ShutdownFailed, await Shutdown());

        Assert.Equal(ends, killed >= TimeSpan.FromSeconds(1));
        Assert.Equal(!ends, _log.Messages().Contains("shutdownFailed"));
    }

    [Fact]
    public async Task A_child_that_starts_while_the_supervisor_is_killed_is_killed_too()
    {
        _processes.Add(1);
        _processes.SupervisorPids.Add(1);
        _processes.AfterKill = pid =>
        {
            if (pid == 1)
            {
                _processes.Add(7);
            }
        };

        Assert.Equal(ExitCode.Ok, await Shutdown());

        Assert.Equal([1, 7], _processes.Kills.Select(kill => kill.Pid));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_process_that_stays_is_named_in_the_log(bool killThrows)
    {
        _processes.Add(1, 2);
        _processes.Unkillable.Add(2);
        _processes.KillThrows = killThrows;

        Assert.Equal(ExitCode.ShutdownFailed, await Shutdown());

        var error = Assert.Single(_log.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal("shutdownFailed", error.Msg);
        Assert.Equal([@"2 C:\app\1.0.0\MediaStation.exe"], Assert.IsType<string[]>(error.Data?["processes"]));
        Assert.Equal(killThrows, _log.Messages().Contains("shutdownKillFailed"));
    }

    [Fact]
    public async Task A_process_whose_program_cannot_be_read_is_left_and_named()
    {
        _processes.Unreadable.Add(9);

        Assert.Equal(ExitCode.Ok, await Shutdown());

        var warn = Assert.Single(_log.Entries, entry => entry.Msg == "shutdownProcessSkipped");
        Assert.Equal((LogLevel.Warn, 9), (warn.Level, warn.Data?["pid"]));
        Assert.Empty(_processes.Kills);
    }

    [Fact]
    public async Task Only_the_processes_of_the_install_folder_die()
    {
        var root = Path.Combine(_folder, "app");
        var own = Start(Path.Combine(root, "1.0.0"));
        Process[] foreign =
        [
            Start(Path.Combine(_folder, "other", "1.0.0")),
            Start(Path.Combine(root, "1.0.0", "sub")),
            Start(Path.Combine(root, "staging")),
        ];
        var processes = OnTheStarted();

        var scan = processes.Scan(root);
        Assert.Equal([own.Id], scan.Own.Select(process => process.Pid));
        Assert.Empty(scan.Unreadable);
        Assert.Empty(processes.Supervisors(scan.Own));

        var code = await ShutdownMode.RunAsync(root, _eventName, processes, TimeProvider.System, _log);

        Assert.Equal(ExitCode.Ok, code);
        Assert.True(own.WaitForExit(TimeSpan.FromSeconds(10)));
        Assert.All(foreign, process => Assert.False(process.HasExited));
    }

    [Fact]
    public void A_pid_that_no_longer_names_the_same_process_of_the_folder_is_not_killed()
    {
        var root = Path.Combine(_folder, "app");
        var process = Start(Path.Combine(root, "1.0.0"));
        var processes = OnTheStarted();
        var own = Assert.Single(processes.Scan(root).Own);

        processes.Kill(root, own with { StartTime = own.StartTime.AddSeconds(-1) });
        processes.Kill(Path.Combine(_folder, "other"), own);

        Assert.False(process.WaitForExit(TimeSpan.FromMilliseconds(500)));

        processes.Kill(root, own);

        Assert.True(process.WaitForExit(TimeSpan.FromSeconds(10)));
    }

    // The risk of the ticket: the app starts Edge, Moonlight and programs of the user. A kill of the whole tree would end them.
    [Fact]
    public async Task A_killed_process_leaves_the_programs_that_it_started()
    {
        const int replies = 6;
        var root = Path.Combine(_folder, "app");
        var ping = Path.Combine(Environment.SystemDirectory, "PING.EXE");
        var parent = Start(Path.Combine(root, "1.0.0"), "cmd.exe", $"/d /c {ping} -n {replies} 127.0.0.1");
        // The first reply comes from the child, so it runs now.
        string? line;
        do
        {
            line = await parent.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken)
                .AsTask().WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Assert.NotNull(line);
        }
        while (!line.Contains("TTL=", StringComparison.Ordinal));

        var processes = OnTheStarted();
        processes.Kill(root, Assert.Single(processes.Scan(root).Own));
        Assert.True(parent.WaitForExit(TimeSpan.FromSeconds(10)));

        // The child holds the output pipe: it writes every other reply only when it still runs.
        var rest = await parent.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Equal(replies - 1, rest.Split('\n').Count(reply => reply.Contains("TTL=", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_running_process_with_the_supervise_argument_is_a_supervisor()
    {
        var root = Path.Combine(_folder, "app");
        // cmd.exe ignores these arguments and waits for its input.
        var supervisor = Start(Path.Combine(root, "1.0.0"), "cmd.exe", "--supervise");
        Start(Path.Combine(root, "1.1.0"), "cmd.exe", "--smoke netflix");
        var processes = OnTheStarted();

        var own = processes.Scan(root).Own;

        Assert.Equal(2, own.Count);
        Assert.Equal([supervisor.Id], processes.Supervisors(own));
    }

    [Fact]
    public void A_live_process_that_gives_no_identity_is_unreadable()
    {
        var process = Start(Path.Combine(_folder, "app", "1.0.0"));
        var processes = new InstallProcesses(new NoIdentity(), () => [process.Id, int.MaxValue - 3, Environment.ProcessId]);

        var scan = processes.Scan(Path.Combine(_folder, "app"));

        Assert.Empty(scan.Own);
        Assert.Equal([process.Id], scan.Unreadable);
    }

    // Read only: the list of the product is narrowed by the name, and only the process of the test is in the folder of the test.
    [Fact]
    public void The_list_of_the_product_has_the_running_program_of_the_folder_and_no_other()
    {
        var root = Path.Combine(_folder, "app");
        var own = Start(Path.Combine(root, "1.0.0"));
        Start(Path.Combine(_folder, "other", "1.0.0"));

        Assert.Equal([own.Id], InstallProcesses.Create().Scan(root).Own.Select(process => process.Pid));
    }

    // Windows names a program by its real path. `--shutdown` started through a junction must not say "nothing runs".
    [Fact]
    public void The_program_folder_has_the_path_that_the_list_has_also_through_a_junction()
    {
        var root = Path.Combine(_folder, "app");
        Directory.CreateDirectory(Path.Combine(root, "1.0.0"));
        var link = Path.Combine(_folder, "link");
        using (var mklink = Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c mklink /J \"{link}\" \"{root}\"") { CreateNoWindow = true, UseShellExecute = false })!)
        {
            mklink.WaitForExit();
            Assert.Equal(0, mklink.ExitCode);
        }

        try
        {
            var process = Start(Path.Combine(link, "1.0.0"));

            var folder = InstallProcesses.ProgramFolder(new Win32ProcessIdentity(), process.Id);

            Assert.Equal(Path.Combine(root, "1.0.0"), folder, ignoreCase: true);
            Assert.Equal([process.Id], OnTheStarted().Scan(Path.GetDirectoryName(folder)!).Own.Select(own => own.Pid));
        }
        finally
        {
            Directory.Delete(link); // Only the link.
        }
    }

    [Fact]
    public void Another_program_gives_no_program_folder()
    {
        Assert.Null(InstallProcesses.ProgramFolder(new Win32ProcessIdentity(), Environment.ProcessId));
    }

    private InstallProcesses OnTheStarted() => new(new Win32ProcessIdentity(), () => [.. _started.Select(process => process.Id)]);

    private Process Start(string folder, string program = "PING.EXE", string arguments = "-n 60 127.0.0.1")
    {
        Directory.CreateDirectory(folder);
        var exe = Path.Combine(folder, "MediaStation.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, program), exe);
        var process = Process.Start(new ProcessStartInfo(exe, arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;
        _started.Add(process);
        return process;
    }

    private sealed class NoIdentity : IProcessIdentitySource
    {
        public ProcessIdentity? TryGet(int pid) => null;
    }

    private sealed class FakeProcesses(FakeTimeProvider time, string eventName) : IInstallProcesses
    {
        private readonly List<OwnProcess> _alive = [];
        private readonly DateTimeOffset _start = time.GetUtcNow();

        public HashSet<int> SupervisorPids { get; } = [];

        public HashSet<int> Unkillable { get; } = [];

        public List<int> Unreadable { get; } = [];

        public List<(int Pid, TimeSpan At)> Kills { get; } = [];

        public TimeSpan? ExitAfterEvent { get; set; }

        public bool KillThrows { get; set; }

        public System.Action<int>? AfterKill { get; set; }

        /// <summary>Called at each look at the processes with the time since the start.</summary>
        public System.Action<TimeSpan>? OnScan { get; set; }

        public void Add(params int[] pids) =>
            _alive.AddRange(pids.Select(pid => new OwnProcess(pid, _start, @"C:\app\1.0.0\MediaStation.exe")));

        public ProcessScan Scan(string installRoot)
        {
            Assert.Equal(Root, installRoot);
            OnScan?.Invoke(time.GetUtcNow() - _start);
            if (ExitAfterEvent is { } delay && time.GetUtcNow() - _start >= delay && IsEventSet())
            {
                _alive.Clear();
            }

            return new ProcessScan([.. _alive], [.. Unreadable]);
        }

        public IReadOnlySet<int> Supervisors(IReadOnlyList<OwnProcess> processes) =>
            processes.Select(process => process.Pid).Where(SupervisorPids.Contains).ToHashSet();

        public void Kill(string installRoot, OwnProcess process)
        {
            Kills.Add((process.Pid, time.GetUtcNow() - _start));
            if (Unkillable.Contains(process.Pid))
            {
                if (KillThrows)
                {
                    throw new UnauthorizedAccessException("denied");
                }

                return;
            }

            _alive.RemoveAll(alive => alive.Pid == process.Pid);
            AfterKill?.Invoke(process.Pid);
        }

        private bool IsEventSet()
        {
            using var shutdown = EventWaitHandle.OpenExisting(eventName);
            return shutdown.WaitOne(0);
        }
    }
}
