using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Platform.System;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>The readiness event of the supervisor (AD-17): a named manual-reset event, created in the supervisor and set by its child. The config-blocked event of ticket 14.4 is the same class with another name.</summary>
public sealed class NamedReadinessEvent : IReadinessEvent, IDisposable
{
    private readonly EventWaitHandle _event;

    public NamedReadinessEvent(int supervisorPid)
        : this(SupervisedChild.ReadyEventName(supervisorPid))
    {
    }

    public NamedReadinessEvent(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        _event = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, name);
    }

    /// <summary>An event that the caller opened; this object disposes it.</summary>
    public NamedReadinessEvent(EventWaitHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);

        _event = handle;
    }

    public void Reset() => _event.Reset();

    public bool IsSet => _event.WaitOne(0);

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = ThreadPool.RegisterWaitForSingleObject(
            _event,
            static (state, _) => ((TaskCompletionSource)state!).TrySetResult(),
            completion,
            Timeout.Infinite,
            executeOnlyOnce: true);
        try
        {
            using (cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken)))
            {
                await completion.Task.ConfigureAwait(false);
            }
        }
        finally
        {
            wait.Unregister(null);
        }
    }
    public void Dispose() => _event.Dispose();
}

/// <summary>
/// The platform side of the handoff (AD-17, ticket 11.11): the request file of the child, the scheduled task through
/// <see cref="ScheduledTaskAction"/> and the start of the new supervisor. The pure parts are <see cref="SupervisorHandoff"/> (the command and the arguments)
/// and <see cref="SupervisorStart"/> (the data of the start, ticket 14.2). <paramref name="starter"/> is the call of <c>CreateProcess</c>; a test gives its own.
/// </summary>
public sealed class SupervisorHandoffPlatform(string stagingDir, Func<SupervisorStartSpec, INewSupervisor>? starter = null) : IHandoffPort
{
    private readonly Func<SupervisorStartSpec, INewSupervisor> _starter = starter ?? SupervisorStart.Start;

    public string? ReadRequest(int supervisorPid)
    {
        var file = Path.Combine(stagingDir, HandoffRequest.FileName(supervisorPid));
        if (!File.Exists(file))
        {
            return null;
        }

        var text = File.ReadAllText(file);
        File.Delete(file);
        return text;
    }

    public bool FileExists(string path) => File.Exists(path);

    public void RepointTask(string taskName, string exePath, string arguments, string workingDirectory) =>
        ScheduledTaskAction.Repoint(taskName, exePath, arguments, workingDirectory);

    /// <summary>
    /// Starts the new supervisor outside the job of the task instance (<c>CREATE_BREAKAWAY_FROM_JOB</c>, AD-17, DW-356). When the job refuses (<c>ERROR_ACCESS_DENIED</c>) it starts it
    /// once more without the flag, and the result says so; any other failure goes on as the exception.
    /// </summary>
    public INewSupervisor StartSupervisor(string exePath, string workingDirectory, IReadOnlyList<string> arguments)
    {
        var environment = SupervisorStart.CurrentEnvironment();
        try
        {
            return _starter(SupervisorStart.CreateSpec(exePath, workingDirectory, arguments, environment, breakaway: true));
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == SupervisorStart.ErrorAccessDenied)
        {
            var plain = _starter(SupervisorStart.CreateSpec(exePath, workingDirectory, arguments, environment, breakaway: false));
            return new BreakawayRefusedSupervisor(plain, ex.NativeErrorCode);
        }
    }

    /// <summary>
    /// The named readiness event of the supervisor: it is only opened and closed again, so it never keeps the event alive. An event whose ACL refuses the open
    /// (<see cref="UnauthorizedAccessException"/>) exists all the same, and its existence is the proof (AD-17). Any other failure is "not there".
    /// </summary>
    public bool ReadyEventExists(int supervisorPid)
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(SupervisedChild.ReadyEventName(supervisorPid), out var handle))
            {
                return false;
            }

            handle.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>The new supervisor that was started plainly after the job refused the breakaway: the same process, with the refusal on it.</summary>
    private sealed class BreakawayRefusedSupervisor(INewSupervisor inner, int win32Error) : INewSupervisor
    {
        public int Id => inner.Id;

        public bool Breakaway => false;

        public int? BreakawayRefusedError => win32Error;

        public bool HasExited => inner.HasExited;

        public int ExitCode => inner.ExitCode;

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => inner.WaitForExitAsync(cancellationToken);

        public void Kill() => inner.Kill();

        public void Dispose() => inner.Dispose();
    }
}
