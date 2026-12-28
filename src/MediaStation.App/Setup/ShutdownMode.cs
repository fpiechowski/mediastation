using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;

namespace MediaStation.App.Setup;

/// <summary>
/// <c>--shutdown</c> (AD-32): closes the processes of one install folder. It sets the shutdown event, waits 15 s, ends the supervisors that are left
/// and then the other processes. A version older than the event has none, so its processes are ended at once, in the same order. No process
/// outside the install folder is killed. The event is one per Windows session (AD-32), so an app of another folder that waits for it also ends.
/// </summary>
internal static class ShutdownMode
{
    public static readonly TimeSpan CloseLimit = TimeSpan.FromSeconds(15);

    /// <summary>How long the mode waits for a killed process to leave the list.</summary>
    public static readonly TimeSpan KillLimit = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(200);

    private const string Src = "setup";

    public static async Task<ExitCode> RunAsync(string installRoot, string eventName, IInstallProcesses processes, TimeProvider time, ILog log)
    {
        ArgumentNullException.ThrowIfNull(installRoot);
        ArgumentException.ThrowIfNullOrEmpty(eventName);
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(log);

        var scan = processes.Scan(installRoot);
        foreach (var pid in scan.Unreadable)
        {
            log.Warn(Src, "shutdownProcessSkipped", new Dictionary<string, object?> { ["pid"] = pid });
        }

        if (scan.Own.Count == 0)
        {
            log.Info(Src, "shutdownNothingToDo", new Dictionary<string, object?> { ["installRoot"] = installRoot });
            return ExitCode.Ok;
        }

        // Only a running process of this version or a newer one has made the event.
        var shutdown = OpenEvent(eventName, log);
        try
        {
            var left = scan.Own;
            if (shutdown is not null)
            {
                log.Info(Src, "shutdownRequested", new Dictionary<string, object?> { ["processes"] = left.Count });
                shutdown.Set();
                left = await WaitForExitAsync(installRoot, scan.Own, processes, time, CloseLimit).ConfigureAwait(false);
            }

            if (left.Count > 0)
            {
                var supervisors = processes.Supervisors(left);
                Kill(installRoot, left.Where(process => supervisors.Contains(process.Pid)), processes, log);

                // A new list: a child can have started between the two looks.
                var rest = processes.Scan(installRoot).Own;
                Kill(installRoot, rest, processes, log);
                left = await WaitForExitAsync(installRoot, [.. left, .. rest], processes, time, KillLimit).ConfigureAwait(false);
            }

            if (left.Count > 0)
            {
                log.Error(Src, "shutdownFailed", data: new Dictionary<string, object?>
                {
                    ["processes"] = left.Select(process => $"{process.Pid} {process.Exe}").ToArray(),
                });
                return ExitCode.ShutdownFailed;
            }

            log.Info(Src, "shutdownDone");
            return ExitCode.Ok;
        }
        finally
        {
            // The event is manual-reset: a process that starts later must not find it set.
            shutdown?.Reset();
            shutdown?.Dispose();
        }
    }

    private static void Kill(string installRoot, IEnumerable<OwnProcess> targets, IInstallProcesses processes, ILog log)
    {
        foreach (var target in targets)
        {
            var data = new Dictionary<string, object?> { ["pid"] = target.Pid, ["path"] = target.Exe };
            try
            {
                log.Warn(Src, "shutdownKill", data);
                processes.Kill(installRoot, target);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                log.Warn(Src, "shutdownKillFailed", data, ex);
            }
        }
    }

    /// <summary>The event, or <c>null</c> when there is none or when its owner refuses it: nobody can then be asked to close, and the kill is next.</summary>
    private static EventWaitHandle? OpenEvent(string eventName, ILog log)
    {
        try
        {
            return EventWaitHandle.TryOpenExisting(eventName, out var shutdown) ? shutdown : null;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            log.Warn(Src, "shutdownEventUnavailable", error: ex);
            return null;
        }
    }

    /// <summary>
    /// The processes that still run at the limit, or an empty list as soon as there are none. A process of <paramref name="known"/> that Windows still
    /// lists but whose program cannot be read any more is ending: it can hold its files, so it counts as running.
    /// </summary>
    private static async Task<IReadOnlyList<OwnProcess>> WaitForExitAsync(
        string installRoot, IReadOnlyList<OwnProcess> known, IInstallProcesses processes, TimeProvider time, TimeSpan limit)
    {
        var start = time.GetTimestamp();
        while (true)
        {
            var scan = processes.Scan(installRoot);
            IReadOnlyList<OwnProcess> own = [.. scan.Own, .. known.Where(process => scan.Unreadable.Contains(process.Pid)).DistinctBy(process => process.Pid)];
            if (own.Count == 0 || time.GetElapsedTime(start) >= limit)
            {
                return own;
            }

            await Task.Delay(Poll, time).ConfigureAwait(false);
        }
    }
}
