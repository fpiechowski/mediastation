using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MediaStation.App.Platform.Audio;
using MediaStation.App.Platform.System;
using MediaStation.Core.Install;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Setup;

/// <summary>One process of the installation, known by its pid, its creation time and the full path of its program.</summary>
internal sealed record OwnProcess(int Pid, DateTimeOffset StartTime, string Exe);

/// <summary>What one look at the processes gives.</summary>
/// <param name="Own">The processes of the install folder, without the one that looks.</param>
/// <param name="Unreadable">Live processes of the same name whose program cannot be read; they are never ended.</param>
internal sealed record ProcessScan(IReadOnlyList<OwnProcess> Own, IReadOnlyList<int> Unreadable);

/// <summary>The processes that <c>--shutdown</c> sees and ends.</summary>
internal interface IInstallProcesses
{
    ProcessScan Scan(string installRoot);

    /// <summary>The pids of <paramref name="processes"/> that are ended first (<see cref="OwnProcesses.IsSupervisor"/>).</summary>
    IReadOnlySet<int> Supervisors(IReadOnlyList<OwnProcess> processes);

    /// <summary>Ends the process, only when its pid still names the same process of the install folder. A process that is gone is no error.</summary>
    void Kill(string installRoot, OwnProcess process);
}

/// <summary>
/// The processes of the computer, also those of other Windows sessions. The name <c>MediaStation</c> only narrows the list: a process counts and is
/// ended by the full path of its program (<see cref="OwnProcesses.IsOwn"/>), and the kill holds a handle and compares the creation time, so a pid that Windows gave to another process
/// is never hit.
/// </summary>
/// <param name="identities">Reads the creation time and the program path of a pid.</param>
/// <param name="candidates">The pids to look at; a test gives only processes that it started itself, so that it can never reach the real app.</param>
internal sealed class InstallProcesses(IProcessIdentitySource identities, Func<IReadOnlyList<int>> candidates) : IInstallProcesses
{
    public static InstallProcesses Create() => new(new Win32ProcessIdentity(), () => PidsOf(VersionFolder.ProcessName));

    /// <summary>
    /// The folder of the program of <paramref name="pid"/> as Windows names it, from the same source as the paths that <see cref="Scan"/> compares.
    /// The path that a process was started with can differ (a junction, a <c>subst</c> drive, a short name), and then no process would be its own.
    /// <c>null</c> when it cannot be read, or when the program is not <c>MediaStation.exe</c>.
    /// </summary>
    public static string? ProgramFolder(IProcessIdentitySource identities, int pid) =>
        identities.TryGet(pid)?.Exe is { } exe && string.Equals(Path.GetFileName(exe), VersionFolder.ExeName, StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(exe)
            : null;

    public ProcessScan Scan(string installRoot)
    {
        var own = new List<OwnProcess>();
        var unreadable = new List<int>();
        foreach (var pid in candidates())
        {
            if (pid == Environment.ProcessId)
            {
                continue;
            }

            if (identities.TryGet(pid) is not { } identity)
            {
                if (IsAlive(pid))
                {
                    unreadable.Add(pid);
                }
            }
            else if (OwnProcesses.IsOwn(installRoot, identity.Exe))
            {
                own.Add(new OwnProcess(pid, identity.StartTime, identity.Exe));
            }
        }

        return new ProcessScan(own, unreadable);
    }

    public IReadOnlySet<int> Supervisors(IReadOnlyList<OwnProcess> processes)
    {
        var lines = new Dictionary<int, string>();
        try
        {
            foreach (var line in ProcessCommandLines.All())
            {
                lines[line.Pid] = line.CommandLine;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Without WMI every process counts as a supervisor, so all are ended in one round.
        }

        return processes
            .Where(process => OwnProcesses.IsSupervisor(WindowsCommandLine.Arguments(lines.GetValueOrDefault(process.Pid))))
            .Select(process => process.Pid)
            .ToHashSet();
    }

    public void Kill(string installRoot, OwnProcess own)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(own.Pid);
        }
        catch (ArgumentException)
        {
            return; // Gone already.
        }

        using (process)
        {
            // The open handle holds the pid: from here to the kill it cannot name another process.
            _ = process.SafeHandle;
            if (identities.TryGet(own.Pid) is not { } now || now.StartTime != own.StartTime || !OwnProcesses.IsOwn(installRoot, now.Exe))
            {
                return;
            }

            process.Kill(entireProcessTree: false);
        }
    }

    private static IReadOnlyList<int> PidsOf(string name)
    {
        var processes = Process.GetProcessesByName(name);
        try
        {
            return [.. processes.Select(process => process.Id)];
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    private static bool IsAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
