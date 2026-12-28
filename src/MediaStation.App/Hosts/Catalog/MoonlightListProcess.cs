using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Hosts.Moonlight;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// One run of <c>list</c> of Moonlight (AD-29): no window, the bytes of the output as they are, and the error stream read away and kept nowhere. Both streams
/// are redirected: without that the client writes a log file in <c>%TEMP%</c>, and the host reads the newest one after a failed start.
/// </summary>
internal static class MoonlightListProcess
{
    internal sealed record Output(int ExitCode, byte[] Bytes);

    /// <summary>
    /// The exit code and the output of the process after its end. A cancel kills the process tree on the thread of the caller of the cancel, so the process
    /// also dies at the end of MediaStation.
    /// </summary>
    public static async Task<Output> RunAsync(MoonlightCli.MoonlightLaunch launch, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(launch);
        cancel.ThrowIfCancellationRequested();

        var info = new ProcessStartInfo(launch.Exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in launch.Args)
        {
            info.ArgumentList.Add(argument);
        }

        MoonlightCli.Apply(info, launch);

        using var process = Process.Start(info) ?? throw new InvalidOperationException("The system started no process.");
        using var kill = cancel.Register(() => KillTree(process));
        var ended = false;
        try
        {
            var bytes = new MemoryStream();
            await Task.WhenAll(
                    process.StandardOutput.BaseStream.CopyToAsync(bytes, CancellationToken.None),
                    process.StandardError.BaseStream.CopyToAsync(Stream.Null, CancellationToken.None),
                    process.WaitForExitAsync(cancel))
                .WaitAsync(cancel)
                .ConfigureAwait(false);

            // The killed process can end before the wait sees the cancel.
            cancel.ThrowIfCancellationRequested();
            ended = true;

            // The process does not close a stream that its caller took.
            process.StandardOutput.Dispose();
            process.StandardError.Dispose();
            return new Output(process.ExitCode, bytes.ToArray());
        }
        finally
        {
            if (!ended)
            {
                KillTree(process);
            }
        }
    }

    private static void KillTree(Process process) => SystemHostProcess.IgnoreRefusal(() => process.Kill(entireProcessTree: true));
}
