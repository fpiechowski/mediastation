using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>
    /// Ends the process of the child, and only it, not its tree (ticket 11.12): the browsers and Moonlight that the child started live until the next child adopts them.
    /// The supervisor does it when the child did not report readiness in <see cref="RollbackPolicy.ReadinessTimeout"/>.
    /// </summary>
    /// <exception cref="Exception">Any failure, for example when the child has just ended; <see cref="SupervisorRun"/> logs it.</exception>
    void Kill();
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

/// <summary>The list of rejected versions in the data root (AD-17, ticket 11.12). The adapter in App writes the file atomically.</summary>
public interface IRejectedVersionsFile
{
    /// <summary>The text of the file, or <c>null</c> when there is none.</summary>
    /// <exception cref="Exception">Any failure to read; <see cref="SupervisorRun"/> then treats the list as empty.</exception>
    string? Read();

    /// <exception cref="Exception">Any failure to write; <see cref="SupervisorRun"/> logs it and goes on with the rollback.</exception>
    void Write(string text);
}

/// <summary>The version folders a live process runs from, and whether a MediaStation process has no readable path (then nothing can be proved about any folder).</summary>
public sealed record BusyVersions(IReadOnlyCollection<string> Versions, bool PathsUnknown);

/// <summary>The version folders of the install root, for the cleanup after a good start (AD-17, ticket 11.12). The adapter in App touches the disk and the process list.</summary>
public interface IVersionFolders
{
    /// <summary>The names of the direct subfolders of the install root, without reparse points (junctions, symbolic links).</summary>
    IReadOnlyList<string> List(string installRoot);

    /// <summary>The names of the direct subfolders of the install root that hold the exe of a live process.</summary>
    BusyVersions Busy(string installRoot);

    /// <summary>Deletes a version folder with its content; the adapter checks again that the folder is directly in the install root.</summary>
    /// <exception cref="Exception">Any failure; <see cref="SupervisorRun"/> logs it and goes on with the other folders.</exception>
    void Delete(string versionDir);
}

public sealed record SupervisorPorts(
    IChildLauncher Launcher,
    IReadinessEvent Readiness,
    IHandoffPort Handoff,
    IRejectedVersionsFile Rejected,
    IVersionFolders Folders);

/// <summary>
/// What the supervisor knows about itself: its exe, folder, pid, installation (<c>null</c> without <c>install.json</c>) and the version
/// it was told to go back to (<c>--rollback-to</c>; ticket 11.12).
/// </summary>
public sealed record SupervisorContext(string ExePath, string WorkingDirectory, int SupervisorPid, InstallContext? Install, string? RollbackTo = null);

/// <summary>
/// The whole run of <c>--supervise</c> (AD-2): start the child from the supervisor's own version folder, wait for it and,
/// when it failed, start it again after a backoff (<see cref="SupervisorBackoff"/>; a child that reported readiness resets
/// it). The run ends with an intended exit code of the child, which is then the code of the supervisor, or with the handoff
/// (child code <see cref="ExitCode.ApplyVersion"/>): the supervisor points the scheduled task at the new version folder, starts a
/// new supervisor from it and ends with 0 (AD-17). One child at a time: the next one starts after the previous one has ended.
/// A supervisor that was started with <c>--rollback-to</c> is on probation (<see cref="RollbackPolicy"/>, ticket 11.12): the third start in a row
/// without readiness sends the task back to the previous version with the same handoff, and the first readiness ends the probation and, once, deletes the
/// older version folders (<see cref="VersionCleanup"/>).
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
        var run = new RunState(ports, log, time, context, new RollbackPolicy(context.RollbackTo, context.Install is not null, time));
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
                // On the third failed start the exception goes into the `superviseRollback` entry; a failed rollback falls through to the entry below, so one failure is one entry.
                if (run.Policy.OnFailedStart() is RollbackDecision.RollBack rollBack && TryRollback(run, rollBack, childPid: null, exitCode: null, startError: ex))
                {
                    return 0;
                }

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
                (exitCode, ready) = await WaitForChildAsync(run, child, pid, cancellationToken).ConfigureAwait(false);
            }

            if (exitCode == (int)ExitCode.ApplyVersion && TryHandoff(ports, log, context, pid))
            {
                return 0;
            }

            if (run.Policy.IsActive)
            {
                // On probation every end without readiness is a failed start, whatever the code: a version that does not start with this installation is bad.
                if (run.Policy.OnFailedStart() is RollbackDecision.RollBack rollBack && TryRollback(run, rollBack, pid, exitCode))
                {
                    return 0;
                }
            }
            else if (!SupervisorBackoff.ShouldRestart(exitCode))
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

    /// <summary>The state of one run: the ports, the log, the clock, the context, the rollback policy and whether the cleanup has run.</summary>
    private sealed class RunState(SupervisorPorts ports, ILog log, TimeProvider time, SupervisorContext context, RollbackPolicy policy)
    {
        public SupervisorPorts Ports { get; } = ports;

        public ILog Log { get; } = log;

        public TimeProvider Time { get; } = time;

        public SupervisorContext Context { get; } = context;

        public RollbackPolicy Policy { get; } = policy;

        public bool CleanedUp { get; set; }
    }

    /// <summary>
    /// Waits for the exit of the child and notes its readiness once (<c>superviseChildReady</c>), also when the event was set only just before the exit.
    /// On probation a child that is not ready in <see cref="RollbackPolicy.ReadinessTimeout"/> is killed (<c>superviseChildNotReady</c>); a readiness set just before the kill spares it.
    /// The first readiness ends the probation and runs the cleanup (once per run).
    /// </summary>
    private static async Task<(int ExitCode, bool Ready)> WaitForChildAsync(
        RunState run,
        IChildProcess child,
        int pid,
        CancellationToken cancellationToken)
    {
        var readiness = run.Ports.Readiness;
        using var stopWaiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var exitTask = child.WaitForExitAsync(cancellationToken);
        var readyTask = readiness.WaitAsync(stopWaiting.Token);
        var deadline = run.Policy.ReadinessDeadline();
        Task? timeoutTask = deadline is { } limit
            ? Task.Delay(Max(limit - run.Time.GetUtcNow(), TimeSpan.Zero), run.Time, stopWaiting.Token)
            : null;
        var ready = false;
        var killed = false;
        try
        {
            var first = timeoutTask is null
                ? await Task.WhenAny(exitTask, readyTask).ConfigureAwait(false)
                : await Task.WhenAny(exitTask, readyTask, timeoutTask).ConfigureAwait(false);
            if (ReferenceEquals(first, readyTask) && readyTask.IsCompletedSuccessfully)
            {
                ready = true;
                NoteReady(run, pid);
            }
            else if (ReferenceEquals(first, timeoutTask) && timeoutTask!.IsCompletedSuccessfully && !exitTask.IsCompleted)
            {
                if (readiness.IsSet)
                {
                    ready = true;
                    NoteReady(run, pid);
                }
                else
                {
                    killed = true;
                    run.Log.Warn(
                        Src,
                        "superviseChildNotReady",
                        new Dictionary<string, object?> { ["pid"] = pid, ["timeoutMs"] = (int)RollbackPolicy.ReadinessTimeout.TotalMilliseconds });
                    try
                    {
                        child.Kill();
                    }
                    catch (Exception ex)
                    {
                        run.Log.Warn(Src, "superviseChildKillFailed", new Dictionary<string, object?> { ["pid"] = pid }, ex);
                    }
                }
            }

            var exitCode = await exitTask.ConfigureAwait(false);
            if (!ready && !killed && readiness.IsSet)
            {
                ready = true;
                NoteReady(run, pid);
            }

            return (exitCode, ready);
        }
        finally
        {
            await stopWaiting.CancelAsync().ConfigureAwait(false);
            foreach (var pending in new[] { readyTask, timeoutTask })
            {
                if (pending is null)
                {
                    continue;
                }

                try
                {
                    await pending.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // The wait ended because the child did; nothing to report.
                }
            }
        }
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

    private static void NoteReady(RunState run, int pid)
    {
        run.Log.Info(Src, "superviseChildReady", new Dictionary<string, object?> { ["pid"] = pid });

        var install = run.Context.Install;
        if (run.Policy.IsActive)
        {
            var failedStarts = run.Policy.OnReady();
            run.Log.Info(
                Src,
                "superviseProbationEnded",
                new Dictionary<string, object?> { ["version"] = install?.CurrentVersion, ["failedStarts"] = failedStarts });
        }

        if (!run.CleanedUp && install is not null)
        {
            run.CleanedUp = true;
            Cleanup(run, install);
        }
    }

    /// <summary>
    /// The cleanup after the first readiness (AD-17, ticket 11.12): deletes the older and the rejected version folders of the install root, as
    /// <see cref="VersionCleanup.Plan"/> says. A failure to delete one folder is a warning and the next folder follows. Never throws.
    /// </summary>
    private static void Cleanup(RunState run, InstallContext install)
    {
        var root = install.InstallRoot.Replace('/', '\\').TrimEnd('\\');
        CleanupPlan plan;
        try
        {
            var rejected = ReadRejected(run);
            var busy = run.Ports.Folders.Busy(root);
            plan = VersionCleanup.Plan(install.CurrentVersion, run.Ports.Folders.List(root), rejected, busy.Versions, busy.PathsUnknown);
        }
        catch (Exception ex)
        {
            run.Log.Warn(Src, "superviseCleanupFailed", new Dictionary<string, object?> { ["reason"] = "listFailed" }, ex);
            return;
        }

        var removed = new List<string>();
        foreach (var name in plan.Remove)
        {
            try
            {
                run.Ports.Folders.Delete(root + "\\" + name);
                removed.Add(name);
            }
            catch (Exception ex)
            {
                run.Log.Warn(Src, "superviseCleanupFailed", new Dictionary<string, object?> { ["version"] = name }, ex);
            }
        }

        run.Log.Info(
            Src,
            "superviseCleanup",
            new Dictionary<string, object?>
            {
                ["current"] = plan.Current,
                ["previous"] = plan.Previous,
                ["removed"] = removed.ToArray(),
                ["skipped"] = plan.Skipped
                    .Select(skip => new Dictionary<string, object?> { ["version"] = skip.Version, ["reason"] = skip.Reason })
                    .ToArray(),
            });
    }

    /// <summary>The list of rejected versions; a missing, unreadable or wrong file is an empty list (<c>rejectedVersionsUnreadable</c> for the last two).</summary>
    private static IReadOnlyList<RejectedVersion> ReadRejected(RunState run)
    {
        string? text;
        try
        {
            text = run.Ports.Rejected.Read();
        }
        catch (Exception ex)
        {
            run.Log.Warn(Src, "rejectedVersionsUnreadable", new Dictionary<string, object?> { ["reason"] = "readFailed" }, ex);
            return [];
        }

        if (text is null)
        {
            return [];
        }

        var parse = RejectedVersions.Parse(text);
        if (parse is RequestParse<IReadOnlyList<RejectedVersion>>.Parsed parsed)
        {
            return parsed.Value;
        }

        var reason = ((RequestParse<IReadOnlyList<RejectedVersion>>.Invalid)parse).Reason;
        run.Log.Warn(Src, "rejectedVersionsUnreadable", new Dictionary<string, object?> { ["reason"] = reason });
        return [];
    }

    /// <summary>
    /// The rollback (AD-17, ticket 11.12): the current version goes on the list of rejected versions, then the handoff of ticket 11.11 runs for the
    /// version of <c>--rollback-to</c>, with a new supervisor that starts without <c>--rollback-to</c>. True when the new supervisor runs and this one is to end;
    /// false after <c>superviseRollbackFailed</c>: the probation ends and the caller restarts the same version.
    /// </summary>
    private static bool TryRollback(RunState run, RollbackDecision.RollBack decision, int? childPid, int? exitCode, Exception? startError = null)
    {
        var install = run.Context.Install!;
        var data = new Dictionary<string, object?>();
        if (childPid is not null)
        {
            data["pid"] = childPid;
        }

        if (exitCode is not null)
        {
            data["exitCode"] = exitCode;
        }

        data["fromVersion"] = install.CurrentVersion;
        data["toVersion"] = decision.ToVersion;
        data["failedStarts"] = decision.FailedStarts;
        run.Log.Warn(Src, "superviseRollback", data, startError);

        Reject(run, install.CurrentVersion, decision.FailedStarts);

        bool Fail(string reason, Exception? exception)
        {
            run.Policy.OnRollbackFailed();
            run.Log.Error(
                Src,
                "superviseRollbackFailed",
                exception,
                new Dictionary<string, object?> { ["reason"] = reason, ["version"] = decision.ToVersion });
            return false;
        }

        var planResult = SupervisorHandoff.PlanRollback(install, decision.ToVersion, run.Ports.Handoff.FileExists);
        if (planResult is not HandoffResult.Planned planned)
        {
            return Fail(((HandoffResult.Rejected)planResult).Reason, null);
        }

        if (!Switch(run.Ports, run.Log, run.Context, planned.Plan, Fail, out var newPid))
        {
            return false;
        }

        run.Log.Info(
            Src,
            "superviseRolledBack",
            new Dictionary<string, object?>
            {
                ["fromVersion"] = install.CurrentVersion,
                ["toVersion"] = decision.ToVersion,
                ["supervisorPid"] = newPid,
            });
        return true;
    }

    /// <summary>Writes the version on the list of rejected versions before the task is pointed away from it. A failure to read or write the list never stops the rollback.</summary>
    private static void Reject(RunState run, string version, int failedStarts)
    {
        var list = RejectedVersions.Add(ReadRejected(run), version, run.Time.GetUtcNow(), failedStarts);
        try
        {
            run.Ports.Rejected.Write(RejectedVersions.Serialize(list));
        }
        catch (Exception ex)
        {
            run.Log.Error(Src, "superviseRejectWriteFailed", ex, new Dictionary<string, object?> { ["version"] = version });
            return;
        }

        run.Log.Info(Src, "superviseVersionRejected", new Dictionary<string, object?> { ["version"] = version });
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
        if (!Switch(ports, log, context, plan, (reason, exception) => Fail(log, childPid, reason, version, exception), out var newPid))
        {
            return false;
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

    /// <summary>
    /// The step that a handoff and a rollback share: point the task at the plan's exe (<c>superviseTaskRepointed</c>) and start the new supervisor from it. When the start fails the
    /// task is pointed back at this version. A failure goes to <paramref name="fail"/> with the reason (<c>taskRepointFailed</c>, <c>startFailed</c>), which logs it and returns false.
    /// </summary>
    private static bool Switch(
        SupervisorPorts ports,
        ILog log,
        SupervisorContext context,
        HandoffPlan plan,
        Func<string, Exception?, bool> fail,
        out int newPid)
    {
        newPid = 0;
        try
        {
            ports.Handoff.RepointTask(plan.TaskName, plan.ExePath, plan.Arguments, plan.WorkingDirectory);
        }
        catch (Exception ex)
        {
            return fail("taskRepointFailed", ex);
        }

        log.Info(Src, "superviseTaskRepointed", new Dictionary<string, object?> { ["taskName"] = plan.TaskName, ["exe"] = plan.ExePath });

        try
        {
            newPid = ports.Handoff.StartSupervisor(plan.ExePath, plan.WorkingDirectory, plan.SupervisorArguments);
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

            return fail("startFailed", ex);
        }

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
