using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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
    /// <exception cref="Exception">Any failure to start the child; <see cref="SupervisorRun"/> logs it and tries again after a backoff.</exception>
    IChildProcess Start(string exePath, string workingDirectory);
}

/// <summary>
/// The whole run of <c>--supervise</c> (AD-2): start the child from the supervisor's own version folder, wait for it and,
/// when it failed, start it again after a backoff (<see cref="SupervisorBackoff"/>). The run ends only with an intended
/// exit code of the child, which is then the code of the supervisor. One child at a time: the next one starts after the
/// previous one has ended.
/// </summary>
public static class SupervisorRun
{
    public const string Src = "supervise";

    public static async Task<int> RunAsync(
        IChildLauncher launcher,
        ILog log,
        TimeProvider time,
        string exePath,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(launcher);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentException.ThrowIfNullOrEmpty(exePath);
        ArgumentException.ThrowIfNullOrEmpty(workingDirectory);

        var backoff = new SupervisorBackoff(time);
        while (true)
        {
            backoff.RecordStart();

            IChildProcess child;
            try
            {
                child = launcher.Start(exePath, workingDirectory);
            }
            catch (Exception ex)
            {
                // A start that throws lived for no time, so it counts as a failure of the running sequence.
                var (delay, attempt) = backoff.Next();
                log.Error(
                    Src,
                    "superviseChildStartFailed",
                    ex,
                    new Dictionary<string, object?>
                    {
                        ["exePath"] = exePath,
                        ["restartInMs"] = (int)delay.TotalMilliseconds,
                        ["attempt"] = attempt,
                    });
                await Task.Delay(delay, time, cancellationToken).ConfigureAwait(false);
                continue;
            }

            int exitCode;
            int pid;
            using (child)
            {
                pid = child.Id;
                log.Info(Src, "superviseChildStarted", new Dictionary<string, object?> { ["pid"] = pid });
                exitCode = await child.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }

            if (!SupervisorBackoff.ShouldRestart(exitCode))
            {
                log.Info(
                    Src,
                    "superviseChildExited",
                    new Dictionary<string, object?> { ["pid"] = pid, ["exitCode"] = exitCode });
                return exitCode;
            }

            var (restartDelay, restartAttempt) = backoff.Next();
            log.Warn(
                Src,
                "supervisorChildExited",
                new Dictionary<string, object?>
                {
                    ["pid"] = pid,
                    ["exitCode"] = exitCode,
                    ["restartInMs"] = (int)restartDelay.TotalMilliseconds,
                    ["attempt"] = restartAttempt,
                });
            await Task.Delay(restartDelay, time, cancellationToken).ConfigureAwait(false);
        }
    }
}
