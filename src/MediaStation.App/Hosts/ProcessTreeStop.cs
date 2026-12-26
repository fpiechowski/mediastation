using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts;

/// <summary>
/// The close-then-kill of a host's root process, shared by <c>NativeAppHost</c> and <c>MoonlightHost</c>. The timeouts are the caller's
/// constants; the host keeps its <c>_gate</c> and the <c>Stopping</c> flags (DW-58) and calls this after marking the session.
/// </summary>
internal static class ProcessTreeStop
{
    /// <summary>
    /// Graceful close (<c>WM_CLOSE</c> posted to <paramref name="hwnd"/>, or <see cref="IHostProcess.CloseMainWindow"/> without a window or when the
    /// post fails; up to <paramref name="grace"/> for the root to exit), then killing the whole process tree and waiting up to
    /// <paramref name="killWait"/> for the root. Returns whether the root exited on its own.
    /// </summary>
    public static Task<bool> CloseThenKillAsync(
        IHostProcess process,
        long hwnd,
        Func<long, bool> postClose,
        TimeProvider time,
        ILog log,
        string src,
        TimeSpan grace,
        TimeSpan killWait) =>
        CloseThenKillAsync(process, hwnd, postClose, time, log, src, grace, () => killWait);

    /// <summary>The same close, with the wait after the kill read right after the kill: a caller with a deadline gives what is left of it then (DW-385).</summary>
    public static async Task<bool> CloseThenKillAsync(
        IHostProcess process,
        long hwnd,
        Func<long, bool> postClose,
        TimeProvider time,
        ILog log,
        string src,
        TimeSpan grace,
        Func<TimeSpan> killWait)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(postClose);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(killWait);

        if (hwnd == 0 || !postClose(hwnd))
        {
            process.CloseMainWindow();
        }

        var graceful = false;
        using (var graceSource = new CancellationTokenSource(grace, time))
        {
            try
            {
                await process.WaitForExitAsync(graceSource.Token).ConfigureAwait(false);
                graceful = true;
            }
            catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // The window did not close in time or the process cannot be observed: the tree is killed, because the session is already
                // removed and the watcher silenced.
            }
        }

        if (graceful)
        {
            return true;
        }

        await KillTreeAndWaitAsync(process, time, log, src, killWait).ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Kills the whole tree of the root and waits up to <paramref name="killWait"/> for the root; the wait that runs out logs <c>processKillTimedOut</c>
    /// (warn). A kill that throws (a process of the tree that could not be killed, DW-387) does not skip the wait: the root decides what follows.
    /// </summary>
    public static Task KillTreeAndWaitAsync(IHostProcess process, TimeProvider time, ILog log, string src, TimeSpan killWait) =>
        KillTreeAndWaitAsync(process, time, log, src, () => killWait);

    /// <summary>The same kill, with the wait read after the kill returned, so the time a slow kill takes comes out of the wait (DW-385).</summary>
    public static async Task KillTreeAndWaitAsync(IHostProcess process, TimeProvider time, ILog log, string src, Func<TimeSpan> killWait)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(killWait);

        try
        {
            process.KillTree();
        }
        catch (Exception ex) when (ex is AggregateException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // What could not be killed shows in the wait below.
        }

        var wait = killWait();
        using var killed = new CancellationTokenSource(wait, time);
        try
        {
            await process.WaitForExitAsync(killed.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            if (ex is OperationCanceledException)
            {
                log.Warn(src, "processKillTimedOut", new Dictionary<string, object?>
                {
                    ["pid"] = process.Id,
                    ["timeoutSeconds"] = wait.TotalSeconds,
                });
            }
        }
    }
}
