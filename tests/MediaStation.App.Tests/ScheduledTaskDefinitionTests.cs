using System.Security.Principal;
using System.Xml.Linq;
using MediaStation.App.Platform.System;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 6.2 (AD-32): the task of <c>--register</c> as the real Task Scheduler object writes it. The definition is only an object in memory: the
/// folder is a stand-in that keeps the XML, so no task is read, made or changed.
/// </summary>
public sealed class ScheduledTaskDefinitionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_real_scheduler_object_accepts_the_definition(bool logonEnabled)
    {
        const string exe = @"C:\app folder\1.2.0\MediaStation.exe";
        const string folder = @"C:\app folder\1.2.0";
        var user = WindowsIdentity.GetCurrent().Name;
        var service = new DefinitionOnly();

        ScheduledTaskRegistration.Register(() => service, "MediaStation-Test", exe, folder, user, logonEnabled);

        var task = XDocument.Parse(Assert.IsType<string>(service.Folder.Xml)).Root!;
        var trigger = Assert.Single(Child(task, "Triggers").Elements());
        Assert.Equal(("LogonTrigger", user), (trigger.Name.LocalName, Child(trigger, "UserId").Value));
        // The scheduler can leave out a value that is the default.
        Assert.Equal(logonEnabled ? "true" : "false", Text(trigger, "Enabled") ?? "true");

        var action = Assert.Single(Child(task, "Actions").Elements());
        Assert.Equal(
            ("Exec", exe, "--supervise", folder),
            (action.Name.LocalName, Child(action, "Command").Value, Child(action, "Arguments").Value, Child(action, "WorkingDirectory").Value));

        var principal = Assert.Single(Child(task, "Principals").Elements());
        Assert.Equal((user, "InteractiveToken"), (Child(principal, "UserId").Value, Child(principal, "LogonType").Value));
        Assert.Equal("LeastPrivilege", Text(principal, "RunLevel") ?? "LeastPrivilege");

        var settings = Child(task, "Settings");
        Assert.Equal(
            ("PT0S", "4", "false", "false"),
            (Child(settings, "ExecutionTimeLimit").Value, Child(settings, "Priority").Value,
                Child(settings, "DisallowStartIfOnBatteries").Value, Child(settings, "StopIfGoingOnBatteries").Value));
        Assert.Equal("IgnoreNew", Text(settings, "MultipleInstancesPolicy") ?? "IgnoreNew");
        Assert.Equal("true", Text(settings, "Enabled") ?? "true");
    }

    private static XElement Child(XElement parent, string name) => Assert.Single(parent.Elements(), element => element.Name.LocalName == name);

    private static string? Text(XElement parent, string name) => parent.Elements().SingleOrDefault(element => element.Name.LocalName == name)?.Value;

    /// <summary>The real service for a new definition, and a stand-in for the folder of the tasks.</summary>
    internal sealed class DefinitionOnly
    {
        private readonly dynamic _service = ScheduledTaskAction.CreateService();

        public KeptXml Folder { get; } = new();

        public void Connect() => _service.Connect();

        public object NewTask(int flags) => _service.NewTask(flags);

        public KeptXml GetFolder(string path) => Folder;
    }

    internal sealed class KeptXml
    {
        public string? Xml { get; private set; }

        public void RegisterTaskDefinition(string name, dynamic definition, int flags, object? user, object? password, int logonType) =>
            Xml = (string)definition.XmlText;
    }
}
