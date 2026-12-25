using System.Runtime.Versioning;
using MediaStation.App.Platform.System;

namespace MediaStation.App.Tests;

/// <summary>
/// AD-17 and E01-REQ-11 (ticket 1.8): the repoint of an update changes the one action of the task and nothing else, so the "at logon" trigger
/// stays as the user set it. On a fake scheduler service: no test reads or changes a real task.
/// </summary>
[SupportedOSPlatform("windows")]
public class ScheduledTaskActionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_repoint_changes_the_action_and_keeps_the_state_of_the_logon_trigger(bool enabled)
    {
        var scheduler = new FakeScheduler
        {
            Task = FakeDefinition.Installed(new FakeTrigger { Type = FakeDefinition.Logon, Enabled = enabled }),
        };

        ScheduledTaskAction.Repoint(scheduler.Create, FakeScheduler.TaskName, @"C:\app\0.4.0\MediaStation.exe", "--supervise --rollback-to 0.3.0", @"C:\app\0.4.0");

        var task = scheduler.Task!;
        var action = Assert.Single(task.Actions.Items);
        Assert.Equal(@"C:\app\0.4.0\MediaStation.exe", action.Path);
        Assert.Equal("--supervise --rollback-to 0.3.0", action.Arguments);
        Assert.Equal(@"C:\app\0.4.0", action.WorkingDirectory);

        var trigger = Assert.Single(task.Triggers.Items);
        Assert.Equal((FakeDefinition.Logon, enabled), (trigger.Type, trigger.Enabled));
        Assert.Equal((true, 3), (task.Settings.Enabled, task.Settings.RestartCount));
        Assert.Equal((@"PC\user", 0), (task.Principal.UserId, task.Principal.RunLevel));

        // An update (4) with the interactive-token logon (3) and no account of its own.
        Assert.Equal((FakeScheduler.TaskName, 4, null, null, 3), Assert.Single(scheduler.Registrations));
    }

    [Fact]
    public void A_task_with_another_number_of_actions_is_refused_and_not_written()
    {
        var scheduler = new FakeScheduler();
        scheduler.Task!.Actions.Items.Add(new FakeAction { Type = 0, Path = "other.exe" });

        Assert.Throws<InvalidOperationException>(() =>
            ScheduledTaskAction.Repoint(scheduler.Create, FakeScheduler.TaskName, "new.exe", "--supervise", "folder"));

        Assert.Empty(scheduler.Registrations);
    }
}
