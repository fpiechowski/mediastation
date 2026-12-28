using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MediaStation.App.Platform.System;

/// <summary>
/// Points the one action of a scheduled task at another exe (AD-17, ticket 11.11) through the Task Scheduler COM object (<c>Schedule.Service</c>, late bound):
/// the trigger, the principal and the settings are the ones the task already has, because the definition is read, changed in its action only and registered
/// again as an update with the interactive-token logon. Not CsWin32: the scripting interface of the scheduler needs only five calls and late binding
/// does not need generated VARIANT plumbing. A task with another number or type of actions is refused (an exception), never changed. The open of the
/// service and the registration are here for <see cref="ScheduledTaskTrigger"/> too.
/// </summary>
[SupportedOSPlatform("windows")]
public static class ScheduledTaskAction
{
    private const int TaskActionExec = 0;
    private const int TaskUpdate = 4;
    private const int TaskLogonInteractiveToken = 3;

    public static void Repoint(string taskName, string exePath, string arguments, string workingDirectory) =>
        Repoint(CreateService, taskName, exePath, arguments, workingDirectory);

    /// <summary>The same with another scheduler service, so that a test never reads or changes a real task.</summary>
    internal static void Repoint(Func<object> createService, string taskName, string exePath, string arguments, string workingDirectory)
    {
        ArgumentNullException.ThrowIfNull(createService);
        ArgumentException.ThrowIfNullOrEmpty(taskName);
        ArgumentException.ThrowIfNullOrEmpty(exePath);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrEmpty(workingDirectory);

        WithRootFolder(createService, folder =>
        {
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
            Register(folder, taskName, (object)definition);
        });
    }

    /// <summary>The scheduler COM object, not yet connected.</summary>
    internal static object CreateService()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service") ?? throw new InvalidOperationException("The Task Scheduler COM class is not registered.");
        return Activator.CreateInstance(type)!;
    }

    /// <summary>Connects a new service, runs <paramref name="work"/> on the root folder of the tasks and releases the service.</summary>
    internal static void WithRootFolder(Func<object> createService, Action<dynamic> work) =>
        WithService(createService, (_, folder) => work(folder));

    /// <summary>The same, with the service too: a new definition comes from the service (<see cref="ScheduledTaskRegistration"/>).</summary>
    internal static void WithService(Func<object> createService, Action<dynamic, dynamic> work)
    {
        var instance = createService();
        try
        {
            dynamic service = instance;
            service.Connect();
            object folder = service.GetFolder("\\");
            work(instance, folder);
        }
        finally
        {
            if (Marshal.IsComObject(instance))
            {
                Marshal.ReleaseComObject(instance);
            }
        }
    }

    /// <summary>Registers a changed definition of an existing task: an update with the interactive-token logon, so the principal stays.</summary>
    internal static void Register(dynamic folder, string taskName, object definition) =>
        folder.RegisterTaskDefinition(taskName, (dynamic)definition, TaskUpdate, null, null, TaskLogonInteractiveToken);
}
