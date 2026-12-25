using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Threading;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The port of the start with Windows (E01-REQ-11, AD-32) with one queue and one thread, so the Orchestrator and the UI never wait for the Task
/// Scheduler. A change reads the task, writes it only when it has another value, and reads it again: the answer is what the task says. No exception
/// leaves the port (AD-4). Without a task name (no <c>install.json</c>) the scheduler is never called.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class AutostartPort : IAutostartPort, IDisposable
{
    public const string Src = "system";

    private const int FileNotFound = unchecked((int)0x80070002);

    private static readonly TimeSpan StopBudget = TimeSpan.FromSeconds(5);

    private readonly string? _taskName;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly Func<object> _createService;
    private readonly BlockingCollection<global::System.Action> _jobs = [];
    private readonly Thread _thread;

    /// <param name="taskName">The task of the installation, or <c>null</c> without <c>install.json</c>.</param>
    /// <param name="createService">The scheduler object; a test gives a stand-in.</param>
    public AutostartPort(string? taskName, Action<IOrchestratorMessage> post, ILog log, Func<object>? createService = null)
    {
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _taskName = taskName;
        _post = post;
        _log = log;
        _createService = createService ?? ScheduledTaskAction.CreateService;
        _thread = new Thread(Run) { IsBackground = true, Name = "autostart" };
        _thread.Start();
    }

    public void Read(ReadAutostart command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(command.CmdId, () => Report(command.CmdId, ReadState()));
    }

    public void Set(SetAutostart command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!Enqueue(command.CmdId, () => Change(command)))
        {
            _post(new CommandFailed(command.CmdId, ErrorCode.AutostartFailed));
        }
    }

    /// <summary>Ends the queue and waits, with a time limit, for the queued work: a scheduler that does not answer does not hold the exit.</summary>
    public void Dispose()
    {
        if (_jobs.IsAddingCompleted)
        {
            return;
        }

        _jobs.CompleteAdding();
        if (!_thread.Join(StopBudget))
        {
            _log.Warn(Src, "autostartStopTimeout");
        }
    }

    private bool Enqueue(long cmdId, global::System.Action job)
    {
        try
        {
            _jobs.Add(() =>
            {
                try
                {
                    job();
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _log.Error(Src, "autostartCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = cmdId });
                }
            });
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void Run()
    {
        foreach (var job in _jobs.GetConsumingEnumerable())
        {
            job();
        }
    }

    private void Change(SetAutostart command)
    {
        var state = ReadState();

        // Without a readable trigger there is nothing to change; with the asked value there is nothing to write.
        if (state.Problem is null && state.Enabled != command.Enabled)
        {
            Exception? failure = null;
            try
            {
                ScheduledTaskTrigger.Set(_createService, _taskName!, command.Enabled);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                failure = ex;
            }

            state = ReadState();
            if (state.Problem is null && state.Enabled != command.Enabled)
            {
                state.Problem = AutostartProblem.ChangeRefused;
            }

            if (failure is not null || state.Problem is not null)
            {
                _log.Warn(Src, "autostartChangeFailed", new Dictionary<string, object?> { ["requested"] = command.Enabled, ["problem"] = state.Problem }, failure);
            }
        }

        Report(command.CmdId, state);
        var done = state.Enabled == command.Enabled && state.Problem is null;
        _post(done ? new CommandCompleted(command.CmdId) : new CommandFailed(command.CmdId, ErrorCode.AutostartFailed));
    }

    private void Report(long cmdId, (bool? Enabled, AutostartProblem? Problem) state)
    {
        _log.Info(Src, "autostartRead", new Dictionary<string, object?> { ["enabled"] = state.Enabled, ["problem"] = state.Problem });
        _post(new AutostartRead(cmdId, state.Enabled, state.Problem));
    }

    private (bool? Enabled, AutostartProblem? Problem) ReadState()
    {
        if (_taskName is null)
        {
            return (false, AutostartProblem.TaskUnavailable);
        }

        try
        {
            var (enabled, problem) = ScheduledTaskTrigger.Read(_createService, _taskName);
            return (enabled, problem);
        }
        catch (Exception ex) when (ex is FileNotFoundException || ex.HResult == FileNotFound)
        {
            return (false, AutostartProblem.TaskUnavailable);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, "autostartReadFailed", error: ex);
            return (null, AutostartProblem.Unreadable);
        }
    }
}
