using System;
using System.IO;
using System.Runtime.Versioning;
using MediaStation.Core.Cli;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The whole scheduled task of an installation (AD-32) for <c>--register</c> and <c>--launch</c>, through the same scheduler object as
/// <see cref="ScheduledTaskAction"/>. This is the one place with the shape of the task: one "at logon" trigger of the user, the action
/// <c>&lt;exe&gt; --supervise</c> in its folder, the interactive session without elevation, no time limit, priority 4, no battery condition and
/// a second start ignored.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ScheduledTaskRegistration
{
    private const int TaskActionExec = 0;
    private const int TaskTriggerLogon = 9;
    private const int TaskCreateOrUpdate = 6;
    private const int TaskLogonInteractiveToken = 3;
    private const int TaskRunLevelLimited = 0;
    private const int TaskInstancesIgnoreNew = 2;

    private const int FileNotFound = unchecked((int)0x80070002);

    /// <summary><c>SCHED_E_ALREADY_RUNNING</c>: the task runs and ignores a second start.</summary>
    private const int AlreadyRunning = unchecked((int)0x8004131F);

    /// <summary>What an existing task says.</summary>
    /// <param name="ActionPath">The program of the action; <c>null</c> when the task does not have exactly one action that runs a program.</param>
    /// <param name="LogonEnabled">True when one "at logon" trigger is on; <c>null</c> without such a trigger.</param>
    public sealed record Existing(string? ActionPath, bool? LogonEnabled);

    /// <summary>The task of that name, or <c>null</c> when there is none. A task that cannot be read is an exception of the scheduler.</summary>
    public static Existing? Read(Func<object> createService, string taskName)
    {
        Existing? existing = null;
        try
        {
            ScheduledTaskAction.WithRootFolder(createService, folder =>
            {
                dynamic task = folder.GetTask(taskName);
                dynamic definition = task.Definition;

                string? path = null;
                dynamic actions = definition.Actions;
                int actionCount = actions.Count;
                if (actionCount == 1)
                {
                    dynamic action = actions[1];
                    int actionType = action.Type;
                    if (actionType == TaskActionExec)
                    {
                        path = (string?)action.Path;
                    }
                }

                bool? enabled = null;
                dynamic triggers = definition.Triggers;
                int count = triggers.Count;
                for (var index = 1; index <= count; index++)
                {
                    dynamic trigger = triggers[index];
                    int type = trigger.Type;
                    if (type == TaskTriggerLogon)
                    {
                        bool on = trigger.Enabled;
                        enabled = (enabled ?? false) || on;
                    }
                }

                existing = new Existing(path, enabled);
            });
        }
        catch (Exception ex) when (ex is FileNotFoundException || ex.HResult == FileNotFound)
        {
            return null;
        }

        return existing;
    }

    /// <summary>Makes the task, or replaces a task of that name. It never touches a task of another name.</summary>
    public static void Register(Func<object> createService, string taskName, string exePath, string workingDirectory, string userId, bool logonEnabled) =>
        ScheduledTaskAction.WithService(createService, (service, folder) =>
        {
            dynamic definition = service.NewTask(0);

            dynamic principal = definition.Principal;
            principal.UserId = userId;
            principal.LogonType = TaskLogonInteractiveToken;
            principal.RunLevel = TaskRunLevelLimited;

            // The defaults of the scheduler differ: a limit of 72 h, priority 7 (the child inherits it) and no start on battery.
            dynamic settings = definition.Settings;
            settings.ExecutionTimeLimit = "PT0S";
            settings.Priority = 4;
            settings.DisallowStartIfOnBatteries = false;
            settings.StopIfGoingOnBatteries = false;
            settings.MultipleInstances = TaskInstancesIgnoreNew;

            dynamic trigger = definition.Triggers.Create(TaskTriggerLogon);
            trigger.UserId = userId;
            trigger.Enabled = logonEnabled;

            dynamic action = definition.Actions.Create(TaskActionExec);
            action.Path = exePath;
            action.Arguments = CliArgs.SuperviseFlag;
            action.WorkingDirectory = workingDirectory;

            folder.RegisterTaskDefinition(taskName, definition, TaskCreateOrUpdate, null, null, TaskLogonInteractiveToken);
        });

    /// <summary>Runs the task on demand, also when its "at logon" trigger is off. A task that already runs is a success.</summary>
    public static void Run(Func<object> createService, string taskName) =>
        ScheduledTaskAction.WithRootFolder(createService, folder =>
        {
            dynamic task = folder.GetTask(taskName);
            try
            {
                task.Run(null);
            }
            catch (Exception ex) when (ex.HResult == AlreadyRunning)
            {
                // Nothing to start.
            }
        });
}
