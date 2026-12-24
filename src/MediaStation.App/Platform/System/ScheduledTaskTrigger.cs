using System;
using System.Runtime.Versioning;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The "at logon" triggers of the scheduled task (E01-REQ-11, AD-32): the only value of the start with Windows. It uses the same scheduler object as
/// <see cref="ScheduledTaskAction"/>. A change sets <c>Enabled</c> of each trigger of that type and registers the definition as an update, so the action,
/// the account, the other triggers and the settings stay. It never creates a task and never turns on a task that is off as a whole.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ScheduledTaskTrigger
{
    private const int TaskTriggerLogon = 9;

    /// <summary>
    /// The state of the task: on when one "at logon" trigger is on; <see cref="AutostartProblem.TaskUnavailable"/> when the whole task is off or has no such
    /// trigger. A task that is not there, or that cannot be read, is an exception of the scheduler.
    /// </summary>
    public static (bool Enabled, AutostartProblem? Problem) Read(Func<object> createService, string taskName)
    {
        var state = (Enabled: false, Problem: (AutostartProblem?)AutostartProblem.TaskUnavailable);
        ScheduledTaskAction.WithRootFolder(createService, folder =>
        {
            dynamic task = folder.GetTask(taskName);
            bool taskEnabled = task.Enabled;
            dynamic triggers = task.Definition.Triggers;
            int count = triggers.Count;
            var found = false;
            var enabled = false;
            for (var index = 1; index <= count; index++)
            {
                dynamic trigger = triggers[index];
                int type = trigger.Type;
                if (type == TaskTriggerLogon)
                {
                    found = true;
                    bool on = trigger.Enabled;
                    enabled |= on;
                }
            }

            // With the whole task off no trigger starts anything, so the true state is off.
            state = taskEnabled && found ? (enabled, null) : (false, AutostartProblem.TaskUnavailable);
        });
        return state;
    }

    /// <summary>Gives each "at logon" trigger the value <paramref name="enabled"/> and registers the task again.</summary>
    public static void Set(Func<object> createService, string taskName, bool enabled) =>
        ScheduledTaskAction.WithRootFolder(createService, folder =>
        {
            dynamic task = folder.GetTask(taskName);
            dynamic definition = task.Definition;
            dynamic triggers = definition.Triggers;
            int count = triggers.Count;
            for (var index = 1; index <= count; index++)
            {
                dynamic trigger = triggers[index];
                int type = trigger.Type;
                if (type == TaskTriggerLogon)
                {
                    trigger.Enabled = enabled;
                }
            }

            ScheduledTaskAction.Register(folder, taskName, (object)definition);
        });
}
