using System.Collections.Concurrent;
using MediaStation.App.Platform.System;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>E01-REQ-11 (ticket 1.8): the port of the start with Windows over a fake Task Scheduler, with its own queue and thread (AD-4, AD-32).</summary>
public class AutostartPortTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly FakeScheduler _scheduler = new();
    private readonly RecordingLog _log = new();
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];

    private AutostartPort Port(string? taskName = FakeScheduler.TaskName) => new(taskName, _posted.Add, _log, _scheduler.Create);

    private IOrchestratorMessage Next()
    {
        Assert.True(_posted.TryTake(out var message, Wait), "the port posts");
        return message!;
    }

    private void Task(params FakeTrigger[] triggers) => _scheduler.Task = FakeDefinition.Installed(triggers);

    [Fact]
    public void A_read_posts_what_the_task_says_on_the_thread_of_the_port()
    {
        using var port = Port();

        port.Read(new ReadAutostart(7));

        Assert.Equal(new AutostartRead(7, true, null), Next());
        Assert.NotEqual(Environment.CurrentManagedThreadId, Assert.Single(_scheduler.Threads));
        Assert.Contains(_log.Entries, entry => entry.Msg == "autostartRead");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_change_is_written_read_again_and_then_completed(bool enabled)
    {
        Task(new FakeTrigger { Type = FakeDefinition.Logon, Enabled = !enabled });
        using var port = Port();

        port.Set(new SetAutostart(3, enabled));

        Assert.Equal(new AutostartRead(3, enabled, null), Next());
        Assert.Equal(new CommandCompleted(3), Next());
        Assert.Single(_scheduler.Registrations);
        Assert.Equal(enabled, _scheduler.Task!.Triggers[1].Enabled);
    }

    [Fact]
    public void A_value_that_the_task_already_has_is_completed_without_a_write()
    {
        using var port = Port();

        port.Set(new SetAutostart(3, true));

        Assert.Equal(new AutostartRead(3, true, null), Next());
        Assert.Equal(new CommandCompleted(3), Next());
        Assert.Empty(_scheduler.Registrations);
    }

    [Fact]
    public void Without_a_task_name_the_scheduler_is_never_called()
    {
        using var port = Port(taskName: null);

        port.Read(new ReadAutostart(1));
        port.Set(new SetAutostart(2, true));

        Assert.Equal(new AutostartRead(1, false, AutostartProblem.TaskUnavailable), Next());
        Assert.Equal(new AutostartRead(2, false, AutostartProblem.TaskUnavailable), Next());
        Assert.Equal(new CommandFailed(2, ErrorCode.AutostartFailed), Next());
        Assert.Equal(0, _scheduler.Connects);
    }

    [Fact]
    public void A_task_that_is_gone_is_unavailable_and_a_change_of_it_fails_without_a_write()
    {
        _scheduler.Task = null;
        using var port = Port();

        port.Read(new ReadAutostart(1));
        port.Set(new SetAutostart(2, true));

        Assert.Equal(new AutostartRead(1, false, AutostartProblem.TaskUnavailable), Next());
        Assert.Equal(new AutostartRead(2, false, AutostartProblem.TaskUnavailable), Next());
        Assert.Equal(new CommandFailed(2, ErrorCode.AutostartFailed), Next());
        Assert.Empty(_scheduler.Registrations);
    }

    [Fact]
    public void A_task_that_cannot_be_read_is_unknown()
    {
        _scheduler.ReadFailure = new UnauthorizedAccessException("no");
        using var port = Port();

        port.Read(new ReadAutostart(1));

        Assert.Equal(new AutostartRead(1, null, AutostartProblem.Unreadable), Next());
        Assert.Contains(_log.Entries, entry => entry.Level == LogLevel.Warn && entry.Msg == "autostartReadFailed");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_change_that_Windows_refuses_or_ignores_keeps_the_state_of_the_task_with_the_reason(bool throws)
    {
        if (throws)
        {
            _scheduler.RegisterFailure = new UnauthorizedAccessException("no");
        }
        else
        {
            _scheduler.IgnoreRegistration = true;
        }

        using var port = Port();

        port.Set(new SetAutostart(4, false));

        Assert.Equal(new AutostartRead(4, true, AutostartProblem.ChangeRefused), Next());
        Assert.Equal(new CommandFailed(4, ErrorCode.AutostartFailed), Next());
        Assert.Contains(_log.Entries, entry => entry.Level == LogLevel.Warn && entry.Msg == "autostartChangeFailed");

        // A later change that succeeds drops the reason.
        _scheduler.RegisterFailure = null;
        _scheduler.IgnoreRegistration = false;
        port.Set(new SetAutostart(5, false));
        Assert.Equal(new AutostartRead(5, false, null), Next());
        Assert.Equal(new CommandCompleted(5), Next());
    }

    [Fact]
    public void A_scheduler_that_does_not_answer_holds_the_port_and_not_the_caller()
    {
        using var gate = new ManualResetEventSlim();
        _scheduler.Gate = gate;
        using var port = Port();

        port.Read(new ReadAutostart(1));
        port.Set(new SetAutostart(2, true));

        // Both calls came back and nothing is posted while the service hangs.
        Assert.False(_posted.TryTake(out _, TimeSpan.FromMilliseconds(200)));
        gate.Set();
        Assert.Equal(new AutostartRead(1, true, null), Next());
        Assert.Equal(new AutostartRead(2, true, null), Next());
        Assert.Equal(new CommandCompleted(2), Next());
    }

    [Fact]
    public void A_change_after_Dispose_fails_at_once_and_a_read_posts_nothing()
    {
        var port = Port();
        port.Dispose();
        port.Dispose();

        port.Read(new ReadAutostart(1));
        port.Set(new SetAutostart(2, true));

        Assert.Equal(new CommandFailed(2, ErrorCode.AutostartFailed), Next());
        Assert.False(_posted.TryTake(out _, TimeSpan.FromMilliseconds(200)));
        Assert.Equal(0, _scheduler.Connects);
    }
}
