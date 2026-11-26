using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MediaStation.App.Platform.System;

/// <summary>
/// Points the one action of a scheduled task at another exe (AD-17, ticket 11.11) through the Task Scheduler COM object (<c>Schedule.Service</c>, late bound):
/// the trigger, the principal and the settings are the ones the task already has, because the definition is read, changed in its action only and registered
/// again as an update with the interactive-token logon. Not CsWin32: the scripting interface of the scheduler needs only five calls and late binding
/// does not need generated VARIANT plumbing. A task with another number or type of actions is refused (an exception), never changed.
/// </summary>
[SupportedOSPlatform("windows")]
public static class ScheduledTaskAction
{
    private const int TaskActionExec = 0;
    private const int TaskUpdate = 4;
    private const int TaskLogonInteractiveToken = 3;

    public static void Repoint(string taskName, string exePath, string arguments, string workingDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(taskName);
        ArgumentException.ThrowIfNullOrEmpty(exePath);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrEmpty(workingDirectory);

        var type = Type.GetTypeFromProgID("Schedule.Service") ?? throw new InvalidOperationException("The Task Scheduler COM class is not registered.");
        dynamic service = Activator.CreateInstance(type)!;
        try
        {
            service.Connect();
            dynamic folder = service.GetFolder("\\");
            dynamic task = folder.GetTask(taskName);
            dynamic definition = task.Definition;
            dynamic actions = definition.Actions;
            int count = actions.Count;
            if (count != 1)
            {
                throw new InvalidOperationException($"The task has {count} actions; exactly one is expected.");
            }

            dynamic action = actions[1];
            int actionType = action.Type;
            if (actionType != TaskActionExec)
            {
                throw new InvalidOperationException($"The action of the task is of type {actionType}, not an executable.");
            }

            action.Path = exePath;
            action.Arguments = arguments;
            action.WorkingDirectory = workingDirectory;
            folder.RegisterTaskDefinition(taskName, definition, TaskUpdate, null, null, TaskLogonInteractiveToken);
        }
        finally
        {
            if (Marshal.IsComObject(service))
            {
                Marshal.ReleaseComObject(service);
            }
        }
    }
}
