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

    public bool HasExited
    {
        get
        {
            try
            {
                return process.HasExited;
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                return true;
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

    public Task WaitForExitAsync(CancellationToken cancellationToken) => process.WaitForExitAsync(cancellationToken);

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
