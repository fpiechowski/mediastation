using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace MediaStation.App.Hosts;

/// <summary><see cref="IHostProcess"/> on <see cref="Process"/>; operations on an exited process do not throw.</summary>
internal sealed class SystemHostProcess(Process process) : IHostProcess
{
    public int Id { get; } = process.Id;

    /// <summary>Starts a process with <see cref="Process.Start(ProcessStartInfo)"/>; <c>null</c> when the system did not start one.</summary>
    public static IHostProcess? Start(ProcessStartInfo info) =>
        Process.Start(info) is { } started ? new SystemHostProcess(started) : null;

    /// <summary>
    /// The live process with the given PID for adoption (story 6.5), or <c>null</c> when there is none, it has already exited or it
    /// cannot be handled (no access).
    /// </summary>
    public static IHostProcess? Open(int pid)
    {
        Process? opened = null;
        try
        {
            opened = Process.GetProcessById(pid);
            if (opened.HasExited)
            {
                opened.Dispose();
                return null;
            }

            return new SystemHostProcess(opened);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            opened?.Dispose();
            return null;
        }
    }

    /// <summary>The time between two reads of the end of a process that Windows does not let wait for.</summary>
    private static readonly TimeSpan ExitReadInterval = TimeSpan.FromMilliseconds(250);

    public bool HasExited
    {
        get
        {
            try
            {
                return process.HasExited;
            }
            catch (InvalidOperationException)
            {
                // The process object was released (DW-391).
                return true;
            }
            catch (Win32Exception)
            {
                // Windows denies the read (a program with higher rights): an unknown state is not an end (ticket 2.12).
                return false;
            }
        }
    }

    public int? ExitCode
    {
        get
        {
            try
            {
                return process.HasExited ? process.ExitCode : null;
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                return null;
            }
        }
    }

    public Task WaitForExitAsync(CancellationToken cancellationToken) =>
        WaitOrReadExitAsync(process.WaitForExitAsync, () => process.HasExited, cancellationToken);

    /// <summary>
    /// Waits with <paramref name="wait"/>. The wait of .NET opens the process with full rights, and Windows can refuse them but still give the read: then
    /// <paramref name="hasExited"/> is read every 250 ms until the process ends or the wait is cancelled. A read that throws goes to the caller.
    /// </summary>
    internal static async Task WaitOrReadExitAsync(Func<CancellationToken, Task> wait, Func<bool> hasExited, CancellationToken cancellationToken)
    {
        try
        {
            await wait(cancellationToken).ConfigureAwait(false);
        }
        catch (Win32Exception)
        {
            while (!hasExited())
            {
                await Task.Delay(ExitReadInterval, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public void Dispose() => process.Dispose();

    // The process has already exited or has no window: the tree kill is left.
    public void CloseMainWindow() => IgnoreRefusal(() => process.CloseMainWindow());

    // The process has already exited (stop is idempotent), or Windows refuses a process of the tree (DW-387).
    public void KillTree() => IgnoreRefusal(() => process.Kill(entireProcessTree: true));

    /// <summary>
    /// Runs an operation on a process and swallows what Windows throws for one that has ended or that it refuses: also the
    /// <see cref="AggregateException"/> of a tree kill with a process that could not be killed (DW-387).
    /// </summary>
    internal static void IgnoreRefusal(System.Action operation)
    {
        try
        {
            operation();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
        }
    }
}
