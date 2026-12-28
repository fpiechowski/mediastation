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
    /// Starts the new supervisor and returns its handle (AD-17, ticket 14.2, DW-356). It must outlive this process, so the adapter starts it with a breakaway from the job of the task
    /// instance; when the job refuses (<c>ERROR_ACCESS_DENIED</c>) it starts it once more without the breakaway and says so in <see cref="INewSupervisor.BreakawayRefusedError"/>.
    /// </summary>
    /// <exception cref="Exception">Any failure to start; the task is then pointed back at this version.</exception>
    INewSupervisor StartSupervisor(string exePath, string workingDirectory, IReadOnlyList<string> arguments);

    /// <summary>
    /// True when the named readiness event of the supervisor with this pid exists (AD-17, ticket 14.2, DW-357): the new supervisor creates it before its first child, so it proves that the
    /// new supervisor is alive and in its loop. The adapter only opens the event and closes it at once; a failure is <c>false</c>.
    /// </summary>
    bool ReadyEventExists(int supervisorPid);
}

/// <summary>
/// The new supervisor that a handoff or a rollback has started (AD-17, ticket 14.2). The adapter in App holds the process handle from <c>CreateProcess</c>, so the exit code is
/// known also when the process is already gone. The handle is not the process: <see cref="IDisposable.Dispose"/> closes the handle and leaves the process alone.
/// </summary>
public interface INewSupervisor : IDisposable
{
    int Id { get; }

    /// <summary>True when the process started outside the job of the task instance (with <c>CREATE_BREAKAWAY_FROM_JOB</c>); false after a refusal.</summary>
    bool Breakaway { get; }

    /// <summary>The Win32 error of the refused breakaway (<c>ERROR_ACCESS_DENIED</c>, 5) when the process was started once more without it; <c>null</c> otherwise.</summary>
    int? BreakawayRefusedError { get; }

    bool HasExited { get; }

    /// <summary>The exit code of the process; valid when <see cref="HasExited"/> is true.</summary>
    int ExitCode { get; }

    /// <summary>Completes with the exit code of the process, unchanged.</summary>
    Task<int> WaitForExitAsync(CancellationToken cancellationToken);

    /// <summary>Ends the process of the new supervisor, and only it: it has no child yet, because no readiness was proved.</summary>
    /// <exception cref="Exception">Any failure, for example when the process has just ended; <see cref="SupervisorRun"/> logs it.</exception>
    void Kill();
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

/// <summary>The probation file in the data root (AD-17, ticket 14.3, DW-328). The adapter in App writes it atomically.</summary>
public interface IProbationFile
{
    /// <summary>The text of the file, or <c>null</c> when there is none.</summary>
    /// <exception cref="Exception">Any failure to read; <see cref="SupervisorRun"/> tries three times, then treats the file as unreadable.</exception>
    string? Read();

    /// <summary>Writes the text over the file, atomically.</summary>
    /// <exception cref="Exception">Any failure to write; <see cref="SupervisorRun"/> logs it (<c>superviseProbationWriteFailed</c>) and goes on.</exception>
    void Write(string text);

    /// <summary>Deletes the file; a missing file is no failure.</summary>
    /// <exception cref="Exception">Any failure to delete; <see cref="SupervisorRun"/> logs it (<c>superviseProbationDeleteFailed</c>) and goes on.</exception>
    void Delete();
}

/// <summary>The time of the newest change of a technical config file (AD-17, AD-24, DW-376). The adapter in App reads the times of the three technical files only.</summary>
public interface IConfigStamp
{
    /// <summary>The newest write or creation time of a technical config file (UTC), or <c>null</c> when there is no folder or no such file.</summary>
    /// <exception cref="Exception">Any failure to read; <see cref="SupervisorRun"/> logs it (<c>superviseConfigStampFailed</c>) and skips the rule that needs the time.</exception>
    DateTimeOffset? LatestWrite();
}

/// <param name="Launcher">Starts the child.</param>
/// <param name="Readiness">The readiness event of the supervisor.</param>
/// <param name="Handoff">The platform side of the handoff.</param>
/// <param name="Rejected">The list of rejected versions.</param>
/// <param name="Folders">The version folders of the install root.</param>
/// <param name="Probation">The probation file.</param>
/// <param name="ConfigBlocked">The config-blocked event of the supervisor (AD-17, ticket 14.4): the child sets it when its home screen comes with config errors. Same type as the readiness event, another name.</param>
/// <param name="Config">The time of the newest write in <c>config\</c>.</param>
/// <param name="Shutdown">The shutdown event of <c>--shutdown</c> (AD-32): after it the run ends with 0, starts nothing and changes no file.</param>
/// <param name="SessionEnd">The signal that the Windows session ends (AD-17, ticket 14.14): after it an end of the child without readiness is no failed start.</param>
public sealed record SupervisorPorts(
    IChildLauncher Launcher,
    IReadinessEvent Readiness,
    IHandoffPort Handoff,
    IRejectedVersionsFile Rejected,
    IVersionFolders Folders,
    IProbationFile Probation,
    IReadinessEvent ConfigBlocked,
    IConfigStamp Config,
    IReadinessEvent Shutdown,
    ISessionEndSignal SessionEnd);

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
/// A child that ends with <see cref="ExitCode.RestartRequested"/> outside a probation is started again at once and is no failed start (AD-24); the next
/// first readiness also removes the <c>configErrors</c> entries of the rejected list (AD-17, DW-594).
/// The run also ends when the Windows session ends (<see cref="SupervisorPorts.SessionEnd"/>, AD-17, ticket 14.14): the signal is read after every exit of the child, before every start and when a start throws.
/// After it no end of the child is a failed start, and there is no rollback, no handoff and no restart; the probation file and the rejected list stay as they are, and the run ends with the code of the last child.
/// The run ends with <see cref="ExitCode.Ok"/> when <c>--shutdown</c> sets <see cref="SupervisorPorts.Shutdown"/> (AD-32, <c>superviseShutdown</c>): the event is read before every start,
/// after every exit of the child, when a start throws and after a failed handoff, and it ends a backoff wait. It is an end on request and no failed start.
/// </summary>
public static class SupervisorRun
{
    public const string Src = "supervise";

    /// <summary>How long the old supervisor waits for the readiness event of the new one (AD-17, ticket 14.2).</summary>
    public static readonly TimeSpan HandoffObservationTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The step of the observation: every step looks at the event, then at the process.</summary>
    public static readonly TimeSpan HandoffObservationPoll = TimeSpan.FromMilliseconds(250);

    /// <summary>The pause between the tries to read the probation file, and the number of tries (AD-17, ticket 14.3): a file that a virus scanner holds is read a moment later.</summary>
    public static readonly TimeSpan ProbationReadRetry = TimeSpan.FromMilliseconds(200);

    public const int ProbationReadAttempts = 3;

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
        var run = new RunState(ports, log, time, context, await StartProbationAsync(ports, log, time, context, cancellationToken).ConfigureAwait(false));
        int? lastPid = null;
        int? lastExitCode = null;
        while (true)
        {
            // The Windows session ends (AD-17, "Koniec sesji Windows", ticket 14.14): no new child, no failed start. The check also covers a signal that came in the backoff.
            if (ports.SessionEnd.Reason is { } endedBeforeStart)
            {
                return EndOnSessionEnd(log, endedBeforeStart, lastPid, lastExitCode);
            }

            if (ports.Shutdown.IsSet)
            {
                return EndOnShutdown(log, lastPid, lastExitCode);
            }

            ports.Readiness.Reset();
            ports.ConfigBlocked.Reset();

            IChildProcess child;
            try
            {
                child = ports.Launcher.Start(context.ExePath, context.WorkingDirectory);
            }
            catch (Exception ex)
            {
                // The session ends while the child starts: the failure of the start belongs to the shutdown, so it is no failed start and no entry of an error.
                if (ports.SessionEnd.Reason is { } endedOnStartError)
                {
                    return EndOnSessionEnd(log, endedOnStartError, lastPid, lastExitCode);
                }

                if (ports.Shutdown.IsSet)
                {
                    return EndOnShutdown(log, lastPid, lastExitCode);
                }

                // A start that throws never reported readiness, so it extends the running sequence of failures.
                // On the third failed start the exception goes into the `superviseRollback` entry; a failed rollback falls through to the entry below, so one failure is one entry.
                if (OnFailedStart(run) is RollbackDecision.RollBack rollBack
                    && await TryRollbackAsync(run, rollBack, RejectedVersions.NotReady, childPid: null, exitCode: null, cancellationToken, startError: ex).ConfigureAwait(false) is { } startRolledBackCode)
                {
                    return startRolledBackCode;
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
                await DelayOrShutdownAsync(ports, delay, time, cancellationToken).ConfigureAwait(false);
                continue;
            }

            int exitCode;
            int pid;
            bool ready;
            bool configBlocked;
            using (child)
            {
                pid = child.Id;
                log.Info(Src, "superviseChildStarted", new Dictionary<string, object?> { ["pid"] = pid });
                (exitCode, ready, configBlocked) = await WaitForChildAsync(run, child, pid, cancellationToken).ConfigureAwait(false);
            }

            lastPid = pid;
            lastExitCode = exitCode;

            // The signal is read after the exit and before the handoff and the count: a child that ends with the session never counts as a failed start and never starts a handoff.
            // A signal that comes after readiness changes nothing in the files: the readiness has already ended the probation.
            if (ports.SessionEnd.Reason is { } endedAfterExit)
            {
                return EndOnSessionEnd(log, endedAfterExit, pid, exitCode);
            }

            // `--shutdown` (AD-32): the child ended on request, so there is no count, no handoff and no restart.
            if (ports.Shutdown.IsSet)
            {
                return EndOnShutdown(log, pid, exitCode);
            }

            if (exitCode == (int)ExitCode.ApplyVersion)
            {
                if (await TryHandoffAsync(run, pid, cancellationToken).ConfigureAwait(false) is { } handoffCode)
                {
                    return handoffCode;
                }

                // The shutdown can come while the new supervisor is observed: the failed handoff is then no failed start.
                if (ports.Shutdown.IsSet)
                {
                    return EndOnShutdown(log, pid, exitCode);
                }
            }

            if (run.Policy.IsActive && exitCode != (int)ExitCode.AlreadyRunning)
            {
                // On probation every end without readiness is a failed start, whatever the code, except "another instance runs" (3), which is a deliberate end (AD-17, ticket 14.4, DW-376):
                // that code leaves through the branch below with the probation file as it is. A version that does not start with this installation is bad.
                // A config error (code 6, or the config-blocked event of the child) gives the reason `configErrors` to the rejection, any other end gives `notReady`.
                var reason = configBlocked || exitCode == (int)ExitCode.ConfigInvalid ? RejectedVersions.ConfigErrors : RejectedVersions.NotReady;
                if (OnFailedStart(run) is RollbackDecision.RollBack rollBack
                    && await TryRollbackAsync(run, rollBack, reason, pid, exitCode, cancellationToken).ConfigureAwait(false) is { } rolledBackCode)
                {
                    return rolledBackCode;
                }
            }
            else if (exitCode == (int)ExitCode.RestartRequested)
            {
                // AD-24: the restart after a choice on the config error screen. No wait and no attempt of the backoff: the child did not fail.
                run.ConfigRecovered = true;
                log.Info(
                    Src,
                    "superviseChildRestartRequested",
                    new Dictionary<string, object?> { ["pid"] = pid, ["exitCode"] = exitCode });
                continue;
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
            await DelayOrShutdownAsync(ports, restartDelay, time, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The backoff wait, which the shutdown event also ends; the loop then reads the event before it starts anything.</summary>
    private static async Task DelayOrShutdownAsync(SupervisorPorts ports, TimeSpan delay, TimeProvider time, CancellationToken cancellationToken)
    {
        using var stopWaiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var waited = Task.Delay(delay, time, stopWaiting.Token);
        var shutdown = ports.Shutdown.WaitAsync(stopWaiting.Token);
        await Task.WhenAny(waited, shutdown).ConfigureAwait(false);
        await stopWaiting.CancelAsync().ConfigureAwait(false);
        try
        {
            await Task.WhenAll(waited, shutdown).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The wait that did not end first.
        }
    }

    /// <summary>
    /// Ends the run because <c>--shutdown</c> set the event (AD-32): one entry, <c>superviseShutdown</c>, and the result 0. It touches no file and starts
    /// no process, so the probation file and the rejected list stay as they are.
    /// </summary>
    private static int EndOnShutdown(ILog log, int? pid, int? exitCode)
    {
        log.Info(Src, "superviseShutdown", new Dictionary<string, object?> { ["pid"] = pid, ["exitCode"] = exitCode });
        return (int)ExitCode.Ok;
    }

    /// <summary>
    /// Ends the run because the Windows session ends (AD-17, ticket 14.14): one entry, <c>superviseSessionEnded</c> with the pid and the exit code of the last child that ran, and that exit code as the result (0 when no child ran).
    /// It touches no file and starts no process, so the probation file and the rejected list stay as they are and the next supervisor of this version resumes the probation.
    /// </summary>
    private static int EndOnSessionEnd(ILog log, SessionEndReason reason, int? pid, int? exitCode)
    {
        log.Info(
            Src,
            "superviseSessionEnded",
            new Dictionary<string, object?>
            {
                ["pid"] = pid,
                ["exitCode"] = exitCode,
                ["reason"] = reason == SessionEndReason.Logoff ? "logoff" : "shutdown",
            });
        return exitCode ?? 0;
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

        /// <summary>A child ended with <see cref="ExitCode.RestartRequested"/> and no child has been ready since (AD-17, "Po naprawie z ekranu błędu"). In memory only.</summary>
        public bool ConfigRecovered { get; set; }
    }

    /// <summary>
    /// Waits for the exit of the child and notes its readiness once (<c>superviseChildReady</c>), also when the event was set only just before the exit.
    /// On probation a child that is not ready in <see cref="RollbackPolicy.ReadinessTimeout"/> is killed (<c>superviseChildNotReady</c>); a readiness set just before the kill spares it.
    /// On probation the child also ends at once when it sets the config-blocked event before its readiness (AD-17, ticket 14.4): <c>superviseChildConfigBlocked</c>, then the same kill, with no wait for the timeout.
    /// The first readiness ends the probation and runs the cleanup (once per run). The third result is true when the child did not become ready and the config-blocked event is set.
    /// </summary>
    private static async Task<(int ExitCode, bool Ready, bool ConfigBlocked)> WaitForChildAsync(
        RunState run,
        IChildProcess child,
        int pid,
        CancellationToken cancellationToken)
    {
        var readiness = run.Ports.Readiness;
        using var stopWaiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var exitTask = child.WaitForExitAsync(cancellationToken);
        var readyTask = readiness.WaitAsync(stopWaiting.Token);
        var configBlockedTask = run.Policy.IsActive ? run.Ports.ConfigBlocked.WaitAsync(stopWaiting.Token) : null;
        var deadline = run.Policy.ReadinessDeadline();
        Task? timeoutTask = deadline is { } limit
            ? Task.Delay(Max(limit - run.Time.GetUtcNow(), TimeSpan.Zero), run.Time, stopWaiting.Token)
            : null;
        var ready = false;
        var killed = false;
        try
        {
            var waited = new List<Task> { exitTask, readyTask };
            if (configBlockedTask is not null)
            {
                waited.Add(configBlockedTask);
            }

            if (timeoutTask is not null)
            {
                waited.Add(timeoutTask);
            }

            var first = await Task.WhenAny(waited).ConfigureAwait(false);
            if (ReferenceEquals(first, readyTask) && readyTask.IsCompletedSuccessfully)
            {
                ready = true;
                NoteReady(run, pid);
            }
            else if (!exitTask.IsCompleted
                && ((ReferenceEquals(first, timeoutTask) && timeoutTask!.IsCompletedSuccessfully)
                    || (ReferenceEquals(first, configBlockedTask) && configBlockedTask!.IsCompletedSuccessfully)))
            {
                // Readiness wins over the timeout and over the config-blocked event: a child that is ready is alive and well.
                if (readiness.IsSet)
                {
                    ready = true;
                    NoteReady(run, pid);
                }
                else
                {
                    killed = true;
                    if (ReferenceEquals(first, configBlockedTask))
                    {
                        run.Log.Warn(Src, "superviseChildConfigBlocked", new Dictionary<string, object?> { ["pid"] = pid });
                    }
                    else
                    {
                        run.Log.Warn(
                            Src,
                            "superviseChildNotReady",
                            new Dictionary<string, object?> { ["pid"] = pid, ["timeoutMs"] = (int)RollbackPolicy.ReadinessTimeout.TotalMilliseconds });
                    }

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

            return (exitCode, ready, !ready && run.Ports.ConfigBlocked.IsSet);
        }
        finally
        {
            await stopWaiting.CancelAsync().ConfigureAwait(false);
            foreach (var pending in new[] { readyTask, configBlockedTask, timeoutTask })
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

        if (install is not null)
        {
            ClearRejected(run, install);
        }

        // Only the first readiness after the repair uses the fact (DW-594).
        run.ConfigRecovered = false;

        if (!run.CleanedUp && install is not null)
        {
            run.CleanedUp = true;
            DeleteProbation(run.Ports, run.Log);
            Cleanup(run, install);
        }
    }

    /// <summary>
    /// The probation at the start of the run (AD-17, ticket 14.3, DW-328): reads the probation file (only with an installation), decides with <see cref="ProbationStart.Resolve"/>, deletes the file of
    /// another version, writes the file when the flag asks for it and returns the policy. No operation on the file throws: a failure is an entry and the run goes on.
    /// </summary>
    private static async Task<RollbackPolicy> StartProbationAsync(
        SupervisorPorts ports,
        ILog log,
        TimeProvider time,
        SupervisorContext context,
        CancellationToken cancellationToken)
    {
        if (context.Install is not { } install)
        {
            return new RollbackPolicy(context.RollbackTo, installed: false, time);
        }

        var read = await ReadProbationAsync(ports, time, cancellationToken).ConfigureAwait(false);
        if (read is ProbationRead.Unreadable unreadable)
        {
            log.Warn(Src, "superviseProbationUnreadable", new Dictionary<string, object?> { ["reason"] = unreadable.Reason }, unreadable.Exception);
        }

        var plan = ProbationStart.Resolve(context.RollbackTo, install.CurrentVersion, read);
        if (plan.StaleVersion is { } stale)
        {
            log.Info(Src, "superviseProbationStale", new Dictionary<string, object?> { ["version"] = stale });
            DeleteProbation(ports, log);
        }

        var policy = new RollbackPolicy(plan.RollbackTo, installed: true, time, plan.FailedStarts);
        if (plan.Resumed && policy.IsActive)
        {
            log.Info(
                Src,
                "superviseProbationResumed",
                new Dictionary<string, object?> { ["version"] = install.CurrentVersion, ["rollbackTo"] = plan.RollbackTo, ["failedStarts"] = policy.FailedStarts });
        }

        if (plan.Write && policy.IsActive)
        {
            WriteProbation(ports, log, new ProbationRecord(install.CurrentVersion, plan.RollbackTo!, 0));
        }

        return policy;
    }

    /// <summary>Reads the probation file, up to <see cref="ProbationReadAttempts"/> tries <see cref="ProbationReadRetry"/> apart when <c>Read</c> throws; a wrong text is unreadable at once (a write is atomic, so a second try would not help).</summary>
    private static async Task<ProbationRead> ReadProbationAsync(SupervisorPorts ports, TimeProvider time, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            string? text;
            try
            {
                text = ports.Probation.Read();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt >= ProbationReadAttempts)
                {
                    return new ProbationRead.Unreadable("readFailed", ex);
                }

                await Task.Delay(ProbationReadRetry, time, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (text is null)
            {
                return new ProbationRead.None();
            }

            return ProbationFile.Parse(text) switch
            {
                RequestParse<ProbationRecord>.Parsed parsed => new ProbationRead.Parsed(parsed.Value),
                RequestParse<ProbationRecord>.Invalid invalid => new ProbationRead.Unreadable(invalid.Reason),
                _ => new ProbationRead.Unreadable("notJson"),
            };
        }
    }

    /// <summary>Writes the probation file; a failure is <c>superviseProbationWriteFailed</c> and never stops the caller. Returns whether the file was written.</summary>
    private static bool WriteProbation(SupervisorPorts ports, ILog log, ProbationRecord record)
    {
        try
        {
            ports.Probation.Write(ProbationFile.Serialize(record));
            return true;
        }
        catch (Exception ex)
        {
            log.Warn(
                Src,
                "superviseProbationWriteFailed",
                new Dictionary<string, object?> { ["version"] = record.Version, ["rollbackTo"] = record.RollbackTo, ["failedStarts"] = record.FailedStarts },
                ex);
            return false;
        }
    }

    /// <summary>Deletes the probation file; a failure is <c>superviseProbationDeleteFailed</c> and never stops the caller.</summary>
    private static void DeleteProbation(SupervisorPorts ports, ILog log)
    {
        try
        {
            ports.Probation.Delete();
        }
        catch (Exception ex)
        {
            log.Warn(Src, "superviseProbationDeleteFailed", new Dictionary<string, object?>(), ex);
        }
    }

    /// <summary>
    /// A failed start: the policy counts it and, on probation, the file gets the new count before the backoff or the rollback (AD-17, ticket 14.3). The whole record is written, so a file that
    /// a failed handoff deleted comes back with the next failed start.
    /// </summary>
    private static RollbackDecision OnFailedStart(RunState run)
    {
        var decision = run.Policy.OnFailedStart();
        if (run.Policy.IsActive && run.Context.Install is { } install && run.Policy.RollbackTo is { } rollbackTo)
        {
            WriteProbation(run.Ports, run.Log, new ProbationRecord(install.CurrentVersion, rollbackTo, run.Policy.FailedStarts));
        }

        return decision;
    }

    /// <summary>
    /// The cleanup after the first readiness (AD-17, ticket 11.12): deletes the older and the rejected version folders of the install root, as
    /// <see cref="VersionCleanup.Plan"/> says. A failure to delete one folder is a warning and the next folder follows. Never throws.
    /// </summary>
    private static void Cleanup(RunState run, InstallContext install)
    {
        var root = VersionFolder.NormalizeRoot(install.InstallRoot);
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
    private static IReadOnlyList<RejectedVersion> ReadRejected(RunState run) => ReadRejected(run, out _);

    /// <param name="run">The run.</param>
    /// <param name="readable">False when the file exists but cannot be read or parsed; the caller then must not write the list over it (a missing file is readable and empty).</param>
    private static IReadOnlyList<RejectedVersion> ReadRejected(RunState run, out bool readable)
    {
        readable = false;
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
            readable = true;
            return [];
        }

        var parse = RejectedVersions.Parse(text);
        if (parse is RequestParse<IReadOnlyList<RejectedVersion>>.Parsed parsed)
        {
            readable = true;
            return parsed.Value;
        }

        var reason = ((RequestParse<IReadOnlyList<RejectedVersion>>.Invalid)parse).Reason;
        run.Log.Warn(Src, "rejectedVersionsUnreadable", new Dictionary<string, object?> { ["reason"] = reason });
        return [];
    }

    /// <summary>
    /// The list after a readiness (AD-17, ticket 14.4, DW-376), before the cleanup: the entry of the running version goes (<c>versionReady</c>), and so does a <c>configErrors</c> entry that is older than the
    /// newest write in <c>config\</c> (<c>configChanged</c>). Writes only when something goes, and never over an unreadable list. No operation throws: a failure is an entry and the run goes on.
    /// </summary>
    private static void ClearRejected(RunState run, InstallContext install)
    {
        var list = ReadRejected(run, out var readable);
        if (!readable || list.Count == 0)
        {
            return;
        }

        DateTimeOffset? configWrittenAt = null;
        if (list.Any(entry => entry.Reason == RejectedVersions.ConfigErrors))
        {
            try
            {
                configWrittenAt = run.Ports.Config.LatestWrite();
            }
            catch (Exception ex)
            {
                run.Log.Warn(Src, "superviseConfigStampFailed", new Dictionary<string, object?>(), ex);
            }
        }

        var cleared = RejectedVersions.ClearOnReady(list, install.CurrentVersion, configWrittenAt, run.ConfigRecovered);
        if (cleared.Removed.Count == 0)
        {
            return;
        }

        try
        {
            run.Ports.Rejected.Write(RejectedVersions.Serialize(cleared.Kept));
        }
        catch (Exception ex)
        {
            run.Log.Warn(
                Src,
                "superviseRejectClearFailed",
                new Dictionary<string, object?> { ["versions"] = cleared.Removed.Select(removed => removed.Entry.Version).ToArray() },
                ex);
            return;
        }

        foreach (var group in cleared.Removed.GroupBy(removed => removed.Reason))
        {
            run.Log.Info(
                Src,
                "superviseRejectCleared",
                new Dictionary<string, object?> { ["versions"] = group.Select(removed => removed.Entry.Version).ToArray(), ["reason"] = group.Key });
        }
    }

    /// <summary>
    /// The rollback (AD-17, ticket 11.12): the current version goes on the list of rejected versions, then the handoff of ticket 11.11 runs for the
    /// version of <c>--rollback-to</c>, with a new supervisor that starts without <c>--rollback-to</c>. Returns the code this supervisor ends with when the new
    /// supervisor runs (0, or the code of the new supervisor after a refused breakaway); <c>null</c> after <c>superviseRollbackFailed</c>: the caller restarts the same
    /// version, and <see cref="RollbackPolicy.OnRollbackFailed"/> says whether the probation goes on (ticket 14.2).
    /// </summary>
    private static async Task<int?> TryRollbackAsync(
        RunState run,
        RollbackDecision.RollBack decision,
        string reason,
        int? childPid,
        int? exitCode,
        CancellationToken cancellationToken,
        Exception? startError = null)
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

        Reject(run, install.CurrentVersion, decision.FailedStarts, reason);

        void Fail(SwitchFailure failure)
        {
            run.Policy.OnRollbackFailed(failure.Reason);
            var failed = new Dictionary<string, object?> { ["reason"] = failure.Reason, ["version"] = decision.ToVersion };
            failure.AddTo(failed);
            run.Log.Error(Src, "superviseRollbackFailed", failure.Exception, failed);

            // A refused plan ends the probation, so the file goes. A transient cause keeps the probation, with the count at the limit (AD-17, ticket 14.3, the Delete rule): the file is written
            // again, because the supervisor of the version to go back to may have started and deleted it as stale (a file of another version) before it ended.
            if (!RollbackPolicy.IsTransientFailure(failure.Reason))
            {
                DeleteProbation(run.Ports, run.Log);
            }
            else
            {
                WriteProbation(run.Ports, run.Log, new ProbationRecord(install.CurrentVersion, decision.ToVersion, RollbackPolicy.FailedStartsLimit));
            }
        }

        var planResult = SupervisorHandoff.PlanRollback(install, decision.ToVersion, run.Ports.Handoff.FileExists);
        if (planResult is not HandoffResult.Planned planned)
        {
            Fail(new SwitchFailure(((HandoffResult.Rejected)planResult).Reason));
            return null;
        }

        var next = await SwitchAsync(run, planned.Plan, Fail, cancellationToken).ConfigureAwait(false);
        if (next is null)
        {
            return null;
        }

        using (next)
        {
            run.Log.Info(
                Src,
                "superviseRolledBack",
                new Dictionary<string, object?>
                {
                    ["fromVersion"] = install.CurrentVersion,
                    ["toVersion"] = decision.ToVersion,
                    ["supervisorPid"] = next.Id,
                    ["breakaway"] = next.Breakaway,
                });

            // The new supervisor lives and starts without probation: the file of the version that was rolled back from is done (before the wait after a refused breakaway).
            DeleteProbation(run.Ports, run.Log);
            return await EndAfterSwitchAsync(run, next, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes the version on the list of rejected versions before the task is pointed away from it, with the reason of the failed start that gave the rollback (AD-17, ticket 14.4).
    /// A failure to read or write the list never stops the rollback.
    /// </summary>
    private static void Reject(RunState run, string version, int failedStarts, string reason)
    {
        var list = RejectedVersions.Add(ReadRejected(run), version, run.Time.GetUtcNow(), failedStarts, reason);
        try
        {
            run.Ports.Rejected.Write(RejectedVersions.Serialize(list));
        }
        catch (Exception ex)
        {
            run.Log.Error(Src, "superviseRejectWriteFailed", ex, new Dictionary<string, object?> { ["version"] = version });
            return;
        }

        run.Log.Info(Src, "superviseVersionRejected", new Dictionary<string, object?> { ["version"] = version, ["reason"] = reason });
    }

    /// <summary>
    /// The handoff after the exit code <see cref="ExitCode.ApplyVersion"/> (AD-17): read the request, plan, point the task at the new
    /// version folder, start the new supervisor with <c>--rollback-to</c> and wait for its readiness event. Returns the code this supervisor ends with when the new
    /// supervisor runs (0, or the code of the new supervisor after a refused breakaway); <c>null</c> after <c>superviseHandoffFailed</c> (the task is then back on
    /// this version when the new supervisor was started) and the caller restarts the same version.
    /// </summary>
    private static async Task<int?> TryHandoffAsync(RunState run, int childPid, CancellationToken cancellationToken)
    {
        var ports = run.Ports;
        var log = run.Log;
        string? requestText;
        try
        {
            requestText = ports.Handoff.ReadRequest(run.Context.SupervisorPid);
        }
        catch (Exception ex)
        {
            Fail(log, childPid, new SwitchFailure("noRequest", ex), version: null);
            return null;
        }

        if (requestText is null || HandoffRequest.Parse(requestText) is not RequestParse<string>.Parsed request)
        {
            Fail(log, childPid, new SwitchFailure("noRequest"), version: null);
            return null;
        }

        var version = request.Value;
        log.Info(Src, "superviseHandoffRequested", new Dictionary<string, object?> { ["pid"] = childPid, ["version"] = version });

        var planResult = SupervisorHandoff.Plan(run.Context.Install, version, ports.Handoff.FileExists);
        if (planResult is not HandoffResult.Planned planned)
        {
            Fail(log, childPid, new SwitchFailure(((HandoffResult.Rejected)planResult).Reason), version);
            return null;
        }

        var plan = planned.Plan;

        // The file goes before the task is pointed at the new version, so the task never points at a version without it (AD-17, ticket 14.3, the Write rule).
        var probationWritten = plan.RollbackTo is { } previous && WriteProbation(ports, log, new ProbationRecord(version, previous, 0));
        var next = await SwitchAsync(
            run,
            plan,
            failure =>
            {
                Fail(log, childPid, failure, version);
                if (probationWritten && failure.TaskOnCurrent)
                {
                    DeleteProbation(ports, log);
                }
            },
            cancellationToken).ConfigureAwait(false);
        if (next is null)
        {
            return null;
        }

        using (next)
        {
            log.Info(
                Src,
                "superviseHandoff",
                new Dictionary<string, object?>
                {
                    ["fromVersion"] = plan.RollbackTo,
                    ["toVersion"] = version,
                    ["supervisorPid"] = next.Id,
                    ["rollbackTo"] = plan.RollbackTo,
                    ["breakaway"] = next.Breakaway,
                });
            return await EndAfterSwitchAsync(run, next, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// What happens after the new supervisor has proved it is alive. Started outside the job of the task instance, it outlives this supervisor: this one ends with 0. Started
    /// inside the job after a refused breakaway (<c>superviseHandoffWaiting</c>), it would die with the instance, so this supervisor waits for its end and ends with its code (AD-17, DW-356).
    /// </summary>
    private static async Task<int> EndAfterSwitchAsync(RunState run, INewSupervisor next, CancellationToken cancellationToken)
    {
        if (next.Breakaway)
        {
            return 0;
        }

        run.Log.Info(Src, "superviseHandoffWaiting", new Dictionary<string, object?> { ["supervisorPid"] = next.Id });
        try
        {
            return await next.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            run.Log.Error(Src, "superviseHandoffWaitFailed", ex, new Dictionary<string, object?> { ["supervisorPid"] = next.Id });
            return 1;
        }
    }

    /// <summary>
    /// The step that a handoff and a rollback share: point the task at the plan's exe (<c>superviseTaskRepointed</c>), start the new supervisor from it and wait for the proof
    /// that it lives (AD-17, ticket 14.2). Returns the new supervisor on success; the caller owns it. Any failure points the task back at this version where the task was
    /// already repointed and the new supervisor started, goes to <paramref name="fail"/> with the reason (<c>taskRepointFailed</c>, <c>startFailed</c>, <c>newSupervisorExited</c>,
    /// <c>newSupervisorTimeout</c>) and returns <c>null</c>. Throws only <see cref="OperationCanceledException"/>.
    /// </summary>
    private static async Task<INewSupervisor?> SwitchAsync(
        RunState run,
        HandoffPlan plan,
        Action<SwitchFailure> fail,
        CancellationToken cancellationToken)
    {
        var ports = run.Ports;
        var log = run.Log;
        try
        {
            ports.Handoff.RepointTask(plan.TaskName, plan.ExePath, plan.Arguments, plan.WorkingDirectory);
        }
        catch (Exception ex)
        {
            fail(new SwitchFailure(RollbackPolicy.TaskRepointFailed, ex, TaskOnCurrent: true));
            return null;
        }

        log.Info(Src, "superviseTaskRepointed", new Dictionary<string, object?> { ["taskName"] = plan.TaskName, ["exe"] = plan.ExePath });

        INewSupervisor next;
        try
        {
            next = ports.Handoff.StartSupervisor(plan.ExePath, plan.WorkingDirectory, plan.SupervisorArguments);
        }
        catch (Exception ex)
        {
            fail(new SwitchFailure(RollbackPolicy.StartFailed, ex, TaskOnCurrent: RestoreTask(run, plan)));
            return null;
        }

        var proved = false;
        try
        {
            if (next.BreakawayRefusedError is { } refused)
            {
                log.Warn(Src, "superviseBreakawayRefused", new Dictionary<string, object?> { ["win32Error"] = refused });
            }

            var observation = await ObserveAsync(run, next, cancellationToken).ConfigureAwait(false);
            if (observation.Failure is { } failure)
            {
                fail(failure with { TaskOnCurrent = RestoreTask(run, plan) });
                return null;
            }

            proved = true;
            return next;
        }
        finally
        {
            if (!proved)
            {
                next.Dispose();
            }
        }
    }

    /// <summary>The task must not stay on a version whose supervisor did not prove it lives: point it back at this one (<c>superviseTaskRestoreFailed</c> when that fails too). Returns whether the task points at this version.</summary>
    private static bool RestoreTask(RunState run, HandoffPlan plan)
    {
        var context = run.Context;
        try
        {
            run.Ports.Handoff.RepointTask(plan.TaskName, context.ExePath, SupervisorHandoff.TaskArguments, context.WorkingDirectory);
            run.Log.Info(Src, "superviseTaskRepointed", new Dictionary<string, object?> { ["taskName"] = plan.TaskName, ["exe"] = context.ExePath });
            return true;
        }
        catch (Exception restoreEx)
        {
            run.Log.Error(Src, "superviseTaskRestoreFailed", restoreEx, new Dictionary<string, object?> { ["taskName"] = plan.TaskName, ["exe"] = context.ExePath });
            return false;
        }
    }

    /// <summary>The result of <see cref="ObserveAsync"/>: <c>Failure</c> is <c>null</c> when the readiness event of the new supervisor exists.</summary>
    private sealed record Observation(SwitchFailure? Failure);

    /// <summary>
    /// The proof of life (AD-17, ticket 14.2, DW-357): every step of <see cref="HandoffObservationPoll"/> looks at the event first and at the process second; the process that ended
    /// without the event is <c>newSupervisorExited</c> (with its code), and no event after <see cref="HandoffObservationTimeout"/> ends the process of the new supervisor and is <c>newSupervisorTimeout</c>.
    /// Time only from the injected <see cref="TimeProvider"/>. Never throws but <see cref="OperationCanceledException"/>.
    /// </summary>
    private static async Task<Observation> ObserveAsync(RunState run, INewSupervisor next, CancellationToken cancellationToken)
    {
        var deadline = run.Time.GetUtcNow() + HandoffObservationTimeout;
        while (true)
        {
            if (ReadyEventExists(run, next))
            {
                return new Observation(null);
            }

            if (HasExited(next, out var code))
            {
                return new Observation(new SwitchFailure(RollbackPolicy.NewSupervisorExited, null, next.Id, code));
            }

            if (run.Time.GetUtcNow() >= deadline)
            {
                try
                {
                    next.Kill();
                }
                catch (Exception ex)
                {
                    run.Log.Warn(Src, "superviseNewSupervisorKillFailed", new Dictionary<string, object?> { ["supervisorPid"] = next.Id }, ex);
                }

                return new Observation(new SwitchFailure(RollbackPolicy.NewSupervisorTimeout, null, next.Id));
            }

            await Task.Delay(HandoffObservationPoll, run.Time, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool ReadyEventExists(RunState run, INewSupervisor next)
    {
        try
        {
            return run.Ports.Handoff.ReadyEventExists(next.Id);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool HasExited(INewSupervisor next, out int exitCode)
    {
        exitCode = 0;
        try
        {
            if (!next.HasExited)
            {
                return false;
            }

            exitCode = next.ExitCode;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Why a handoff or a rollback step failed: the reason, the exception, and, once the new supervisor was started, its pid and (<c>newSupervisorExited</c>) its exit code.
    /// <paramref name="TaskOnCurrent"/> is true when the task points at this version after the failure (the repoint failed, or the task was pointed back).
    /// </summary>
    private sealed record SwitchFailure(string Reason, Exception? Exception = null, int? SupervisorPid = null, int? ExitCode = null, bool TaskOnCurrent = false)
    {
        public void AddTo(Dictionary<string, object?> data)
        {
            if (SupervisorPid is not null)
            {
                data["supervisorPid"] = SupervisorPid;
            }

            if (ExitCode is not null)
            {
                data["exitCode"] = ExitCode;
            }
        }
    }

    private static void Fail(ILog log, int childPid, SwitchFailure failure, string? version)
    {
        var data = new Dictionary<string, object?> { ["pid"] = childPid, ["reason"] = failure.Reason };
        if (version is not null)
        {
            data["version"] = version;
        }

        failure.AddTo(data);
        log.Error(Src, "superviseHandoffFailed", failure.Exception, data);
    }
}
