using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Supervise;

/// <summary>
/// Port of the child process the supervisor waits for (AD-2, AD-3). The adapter in App wraps
/// <see cref="System.Diagnostics.Process"/>, so <see cref="SupervisorRun"/> stays testable without processes.
/// </summary>
public interface IChildProcess : IDisposable
{
    int Id { get; }

    /// <summary>Completes with the exit code of the child, unchanged (negative codes included).</summary>
    Task<int> WaitForExitAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Starts the child. There is deliberately no argument parameter: the child runs without any argument, so it can never
/// receive <c>--supervise</c> and become a supervisor itself.
/// </summary>
public interface IChildLauncher
{
    /// <exception cref="Exception">Any failure to start the child; <see cref="SupervisorRun"/> turns it into an exit code.</exception>
    IChildProcess Start(string exePath, string workingDirectory);
}

/// <summary>
/// The whole run of <c>--supervise</c> (AD-2): start one child from the supervisor's own version folder, wait for it and
/// pass on its exit code. No restart and no backoff (a later entry of the epic adds them): a failed child ends the run.
/// </summary>
public static class SupervisorRun
{
    public const string Src = "supervise";

    public static async Task<int> RunAsync(
        IChildLauncher launcher,
        ILog log,
        string exePath,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentException.ThrowIfNullOrEmpty(exePath);
        ArgumentException.ThrowIfNullOrEmpty(workingDirectory);

        IChildProcess child;
        try
        {
            child = launcher.Start(exePath, workingDirectory);
        }
        catch (Exception ex)
        {
            log.Error(
                Src,
                "superviseChildStartFailed",
                ex,
                new Dictionary<string, object?> { ["exePath"] = exePath });
            return (int)ExitCode.SuperviseChildStartFailed;
        }

        using (child)
        {
            var pid = child.Id;
            log.Info(Src, "superviseChildStarted", new Dictionary<string, object?> { ["pid"] = pid });

            var exitCode = await child.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            log.Info(
                Src,
                "superviseChildExited",
                new Dictionary<string, object?> { ["pid"] = pid, ["exitCode"] = exitCode });
            return exitCode;
        }
    }
}
