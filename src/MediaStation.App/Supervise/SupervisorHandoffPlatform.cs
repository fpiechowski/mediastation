using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Platform.System;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>The readiness event of the supervisor (AD-17): a named manual-reset event, created in the supervisor and set by its child.</summary>
public sealed class NamedReadinessEvent : IReadinessEvent, IDisposable
{
    private readonly EventWaitHandle _event;

    public NamedReadinessEvent(int supervisorPid)
    {
        _event = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, SupervisedChild.ReadyEventName(supervisorPid));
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
/// <see cref="ScheduledTaskAction"/> and the start of the new supervisor. The pure parts (the command and the arguments) are
/// <see cref="SupervisorHandoff"/>; <see cref="CreateSupervisorStartInfo"/> is the one pure function here.
/// </summary>
public sealed class SupervisorHandoffPlatform(string stagingDir) : IHandoffPort
{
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

    public int StartSupervisor(string exePath, string workingDirectory, IReadOnlyList<string> arguments)
    {
        using var process = Process.Start(CreateSupervisorStartInfo(exePath, workingDirectory, arguments))
            ?? throw new InvalidOperationException("The system did not start the new supervisor.");
        return process.Id;
    }

    /// <summary>
    /// How the new supervisor starts: the exe of the new version, in its folder, with the arguments as a list (no shell, so nothing is quoted by hand)
    /// and without the supervisor variable (a supervisor is nobody's child).
    /// </summary>
    public static ProcessStartInfo CreateSupervisorStartInfo(string exePath, string workingDirectory, IReadOnlyList<string> arguments)
    {
        var info = new ProcessStartInfo(exePath)
        {
            UseShellExecute = false,
            WorkingDirectory = workingDirectory,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment.Remove(SupervisedChild.EnvironmentVariable);
        return info;
    }
}

