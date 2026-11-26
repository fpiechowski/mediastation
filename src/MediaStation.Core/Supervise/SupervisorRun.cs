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
    /// <exception cref="Exception">Any failure to start the child; <see cref="SupervisorRun"/> logs it and tries again after a backoff.</exception>
    IChildProcess Start(string exePath, string workingDirectory);
}

/// <summary>
/// The readiness event of the supervisor (AD-17, ticket 11.11): a manual-reset event the supervisor creates and the child sets once, after
/// the first snapshot of the home screen. The adapter in App wraps the named <c>EventWaitHandle</c>.
/// </summary>
public interface IReadinessEvent
{
    /// <summary>Clears the event; the supervisor does it before every start of the child.</summary>
    void Reset();

    bool IsSet { get; }

    /// <summary>Completes when the event is set; a cancelled token ends the wait with <see cref="OperationCanceledException"/>.</summary>
    Task WaitAsync(CancellationToken cancellationToken);
}

/// <summary>The platform side of the handoff (ticket 11.11): the request file, the scheduled task and the new supervisor process.</summary>
public interface IHandoffPort
{
    /// <summary>The text of <c>staging\handoff-&lt;supervisorPid&gt;.json</c>, which the call also deletes; <c>null</c> when there is none.</summary>
    string? ReadRequest(int supervisorPid);

    bool FileExists(string path);

    /// <summary>Points the single action of the task at another exe; it changes nothing else of the task.</summary>
    /// <exception cref="Exception">Any failure; the handoff is then abandoned.</exception>
    void RepointTask(string taskName, string exePath, string arguments, string workingDirectory);

    /// <summary>
    /// Starts the new supervisor and returns its pid. It must outlive this process: whether a plain process start survives the end of the task instance
    /// is shown by run H of <c>tools/check-supervise.ps1</c> (the new supervisor alive 30 s after the old one ended); if it does not, the start needs a breakaway from the job of the task.
    /// </summary>
    /// <exception cref="Exception">Any failure; the task is then pointed back at this version.</exception>
    int StartSupervisor(string exePath, string workingDirectory, IReadOnlyList<string> arguments);
}

public sealed record SupervisorPorts(IChildLauncher Launcher, IReadinessEvent Readiness, IHandoffPort Handoff);

/// <summary>What the supervisor knows about itself: its exe, folder, pid and installation (<c>null</c> without <c>install.json</c>).</summary>
public sealed record SupervisorContext(string ExePath, string WorkingDirectory, int SupervisorPid, InstallContext? Install);

/// <summary>
/// The whole run of <c>--supervise</c> (AD-2): start the child from the supervisor's own version folder, wait for it and,
/// when it failed, start it again after a backoff (<see cref="SupervisorBackoff"/>; a child that reported readiness resets
/// it). The run ends with an intended exit code of the child, which is then the code of the supervisor, or with the handoff
/// (child code <see cref="ExitCode.ApplyVersion"/>): the supervisor points the scheduled task at the new version folder, starts a
/// new supervisor from it and ends with 0 (AD-17). One child at a time: the next one starts after the previous one has ended.
/// </summary>
public static class SupervisorRun
{
    public const string Src = "supervise";

    public static async Task<int> RunAsync(
        SupervisorPorts ports,
        ILog log,
        TimeProvider time,
        SupervisorContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ports);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrEmpty(context.ExePath);
        ArgumentException.ThrowIfNullOrEmpty(context.WorkingDirectory);

        var backoff = new SupervisorBackoff();
        while (true)
        {
            ports.Readiness.Reset();

            IChildProcess child;
            try
            {
                child = ports.Launcher.Start(context.ExePath, context.WorkingDirectory);
            }
            catch (Exception ex)
            {
                // A start that throws never reported readiness, so it extends the running sequence of failures.
                var (delay, attempt) = backoff.Next(childWasReady: false);
                log.Error(
                    Src,
                    "superviseChildStartFailed",
                    ex,
                    new Dictionary<string, object?>
                    {
                        ["exePath"] = context.ExePath,
                        ["restartInMs"] = (int)delay.TotalMilliseconds,
                        ["attempt"] = attempt,
                    });
                await Task.Delay(delay, time, cancellationToken).ConfigureAwait(false);
                continue;
            }

            int exitCode;
            int pid;
            bool ready;
            using (child)
            {
                pid = child.Id;
                log.Info(Src, "superviseChildStarted", new Dictionary<string, object?> { ["pid"] = pid });
                (exitCode, ready) = await WaitForChildAsync(child, ports.Readiness, log, pid, cancellationToken).ConfigureAwait(false);
            }

            if (exitCode == (int)ExitCode.ApplyVersion && TryHandoff(ports, log, context, pid))
            {
                return 0;
            }

            if (!SupervisorBackoff.ShouldRestart(exitCode))
            {
                log.Info(
                    Src,
                    "superviseChildExited",
                    new Dictionary<string, object?> { ["pid"] = pid, ["exitCode"] = exitCode });
                return exitCode;
            }

            var (restartDelay, restartAttempt) = backoff.Next(ready);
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

    /// <summary>
    /// Waits for the exit of the child and notes its readiness once (<c>superviseChildReady</c>), also when the event was set only
    /// just before the exit.
    /// </summary>
    private static async Task<(int ExitCode, bool Ready)> WaitForChildAsync(
        IChildProcess child,
        IReadinessEvent readiness,
        ILog log,
        int pid,
        CancellationToken cancellationToken)
    {
        using var stopWaiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var exitTask = child.WaitForExitAsync(cancellationToken);
        var readyTask = readiness.WaitAsync(stopWaiting.Token);
        var ready = false;
        try
        {
            var first = await Task.WhenAny(exitTask, readyTask).ConfigureAwait(false);
            if (ReferenceEquals(first, readyTask) && readyTask.IsCompletedSuccessfully)
            {
                ready = true;
                log.Info(Src, "superviseChildReady", new Dictionary<string, object?> { ["pid"] = pid });
            }

            var exitCode = await exitTask.ConfigureAwait(false);
            if (!ready && readiness.IsSet)
            {
                ready = true;
                log.Info(Src, "superviseChildReady", new Dictionary<string, object?> { ["pid"] = pid });
            }

            return (exitCode, ready);
        }
        finally
        {
            await stopWaiting.CancelAsync().ConfigureAwait(false);
            try
            {
                await readyTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // The wait ended because the child did; nothing to report.
            }
        }
    }

    /// <summary>
    /// The handoff after the exit code <see cref="ExitCode.ApplyVersion"/> (AD-17): read the request, plan, point the task at the new
    /// version folder, start the new supervisor with <c>--rollback-to</c>. True when the new supervisor runs and this one is to end;
    /// false after <c>superviseHandoffFailed</c> (the task is then back on this version) and the caller restarts the same version.
    /// </summary>
    private static bool TryHandoff(SupervisorPorts ports, ILog log, SupervisorContext context, int childPid)
    {
        string? requestText;
        try
        {
            requestText = ports.Handoff.ReadRequest(context.SupervisorPid);
        }
        catch (Exception ex)
        {
            return Fail(log, childPid, "noRequest", version: null, ex);
        }

        if (requestText is null || HandoffRequest.Parse(requestText) is not RequestParse<string>.Parsed request)
        {
            return Fail(log, childPid, "noRequest", version: null);
        }

        var version = request.Value;
        log.Info(Src, "superviseHandoffRequested", new Dictionary<string, object?> { ["pid"] = childPid, ["version"] = version });

        var planResult = SupervisorHandoff.Plan(context.Install, version, ports.Handoff.FileExists);
        if (planResult is not HandoffResult.Planned planned)
        {
            return Fail(log, childPid, ((HandoffResult.Rejected)planResult).Reason, version);
        }

        var plan = planned.Plan;
        try
        {
            ports.Handoff.RepointTask(plan.TaskName, plan.ExePath, plan.Arguments, plan.WorkingDirectory);
        }
        catch (Exception ex)
        {
            return Fail(log, childPid, "taskRepointFailed", version, ex);
        }

        log.Info(Src, "superviseTaskRepointed", new Dictionary<string, object?> { ["taskName"] = plan.TaskName, ["exe"] = plan.ExePath });

        int newPid;
        try
        {
            newPid = ports.Handoff.StartSupervisor(plan.ExePath, plan.WorkingDirectory, SupervisorHandoff.NewSupervisorArguments(plan.RollbackTo));
        }
        catch (Exception ex)
        {
            // The task must not stay on a version whose supervisor did not start: point it back at this one.
            try
            {
                ports.Handoff.RepointTask(plan.TaskName, context.ExePath, SupervisorHandoff.TaskArguments, context.WorkingDirectory);
                log.Info(Src, "superviseTaskRepointed", new Dictionary<string, object?> { ["taskName"] = plan.TaskName, ["exe"] = context.ExePath });
            }
            catch (Exception restoreEx)
            {
                log.Error(Src, "superviseTaskRestoreFailed", restoreEx, new Dictionary<string, object?> { ["taskName"] = plan.TaskName, ["exe"] = context.ExePath });
            }

            return Fail(log, childPid, "startFailed", version, ex);
        }

        log.Info(
            Src,
            "superviseHandoff",
            new Dictionary<string, object?>
            {
                ["fromVersion"] = plan.RollbackTo,
                ["toVersion"] = version,
                ["supervisorPid"] = newPid,
                ["rollbackTo"] = plan.RollbackTo,
            });
        return true;
    }

    private static bool Fail(ILog log, int childPid, string reason, string? version, Exception? exception = null)
    {
        var data = new Dictionary<string, object?> { ["pid"] = childPid, ["reason"] = reason };
        if (version is not null)
        {
            data["version"] = version;
        }

        log.Error(Src, "superviseHandoffFailed", exception, data);
        return false;
    }
}
