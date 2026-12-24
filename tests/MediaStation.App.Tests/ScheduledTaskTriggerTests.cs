using System.IO;
using MediaStation.App.Platform.System;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Tests;

/// <summary>E01-REQ-11 (ticket 1.8, AD-32): the start with Windows is <c>Enabled</c> of the "at logon" trigger of the task, over a fake Task Scheduler.</summary>
public class ScheduledTaskTriggerTests
{
    private const string Task = FakeScheduler.TaskName;

    private static FakeScheduler With(params FakeTrigger[] triggers) => new() { Task = FakeDefinition.Installed(triggers) };

    private static FakeTrigger Logon(bool enabled) => new() { Type = FakeDefinition.Logon, Enabled = enabled };

    private static FakeTrigger Boot(bool enabled) => new() { Type = FakeDefinition.Boot, Enabled = enabled };

    private static bool[] Enabled(FakeScheduler scheduler) => [.. Enumerable.Range(1, scheduler.Task!.Triggers.Count).Select(i => scheduler.Task.Triggers[i].Enabled)];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_value_is_the_state_of_the_logon_trigger(bool enabled)
    {
        Assert.Equal((enabled, (AutostartProblem?)null), ScheduledTaskTrigger.Read(With(Boot(!enabled), Logon(enabled)).Create, Task));
    }

    [Fact]
    public void With_two_logon_triggers_the_start_is_on_when_one_is_on()
    {
        Assert.Equal((true, (AutostartProblem?)null), ScheduledTaskTrigger.Read(With(Logon(false), Logon(true)).Create, Task));
        Assert.Equal((false, (AutostartProblem?)null), ScheduledTaskTrigger.Read(With(Logon(false), Logon(false)).Create, Task));
    }

    [Fact]
    public void A_task_without_a_logon_trigger_or_turned_off_as_a_whole_is_unavailable()
    {
        var bootOnly = With(Boot(true));
        var disabled = With(Logon(true));
        disabled.Task!.Settings.Enabled = false;

        Assert.Equal((false, AutostartProblem.TaskUnavailable), ScheduledTaskTrigger.Read(bootOnly.Create, Task));
        Assert.Equal((false, AutostartProblem.TaskUnavailable), ScheduledTaskTrigger.Read(disabled.Create, Task));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_change_sets_each_logon_trigger_and_no_other(bool enabled)
    {
        var scheduler = With(Logon(!enabled), Boot(!enabled), Logon(!enabled));

        ScheduledTaskTrigger.Set(scheduler.Create, Task, enabled);

        Assert.Equal([enabled, !enabled, enabled], Enabled(scheduler));
        var registration = Assert.Single(scheduler.Registrations);
        Assert.Equal((Task, 4, 3), (registration.Name, registration.Flags, registration.LogonType));
    }

    [Fact]
    public void A_missing_task_is_the_exception_of_the_scheduler()
    {
        var scheduler = new FakeScheduler { Task = null };

        Assert.ThrowsAny<FileNotFoundException>(() => ScheduledTaskTrigger.Read(scheduler.Create, Task));
        Assert.ThrowsAny<FileNotFoundException>(() => ScheduledTaskTrigger.Set(scheduler.Create, Task, true));
        Assert.Empty(scheduler.Registrations);
    }
}
