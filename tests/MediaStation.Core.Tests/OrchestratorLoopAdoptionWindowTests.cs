using System.Collections.Concurrent;
using MediaStation.App.Orchestrator;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.5 (AD-14, "Okno adopcji"): the levels and the fields of the loop's entries for the adoption window. The level follows the <c>reason</c>
/// <c>adoptionPending</c> that the Orchestrator gives to a deadline of a command sent in the window, never the flag; a window that ran out is a warning.
/// </summary>
public class OrchestratorLoopAdoptionWindowTests
{
    private static Action Act(ActionKind kind) => new(kind, ActionPhase.Press, ActionSource.Remote, 1);

    private static void WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition did not come true in 10 s.");
            Thread.Sleep(5);
        }
    }

    private static OrchestratorLoop Loop(out ConcurrentQueue<Command> dispatched, RecordingLog log)
    {
        var commands = new ConcurrentQueue<Command>();
        dispatched = commands;
        var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    commands.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        return loop;
    }

    private static long TimerId(ConcurrentQueue<Command> dispatched, string owner)
    {
        WaitFor(() => dispatched.OfType<ScheduleTimer>().Any(timer => timer.Owner == owner));
        return dispatched.OfType<ScheduleTimer>().Last(timer => timer.Owner == owner).TimerId;
    }

    /// <summary>
    /// The timer of <paramref name="owner"/> that the loop scheduled after the last <typeparamref name="TTrigger"/> command. The adoption of a window
    /// already opens a leave with its own <c>pause</c> timer (DW-189), so the plain <see cref="TimerId"/> may pick that earlier one while the
    /// loop still handles the action that the test posted. Elapsing a timer of a leave that has ended does nothing, and the wait for the log entry then runs out (DW-324).
    /// </summary>
    private static long TimerIdAfter<TTrigger>(ConcurrentQueue<Command> dispatched, string owner)
        where TTrigger : Command
    {
        ScheduleTimer? Find()
        {
            var seen = dispatched.ToArray();
            var trigger = Array.FindLastIndex(seen, command => command is TTrigger);
            return trigger < 0 ? null : seen[(trigger + 1)..].OfType<ScheduleTimer>().LastOrDefault(timer => timer.Owner == owner);
        }

        WaitFor(() => Find() is not null);
        return Find()!.TimerId;
    }

    [Fact]
    public void Back_deadline_in_the_window_is_info_with_the_adoption_reason_and_one_without_it_keeps_the_old_warning_shape()
    {
        var log = new RecordingLog();
        using var loop = Loop(out var dispatched, log);
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: true));
        loop.Post(new LaunchApp("netflix"));
        loop.Post(Act(ActionKind.Back));
        var back = TimerId(dispatched, "back");
        var cmdId = dispatched.OfType<SendPageBack>().Single().CmdId;

        loop.Post(new TimerElapsed(back));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "backTimeout"));

        var timeout = Assert.Single(log.Entries, entry => entry.Msg == "backTimeout");
        Assert.Equal(LogLevel.Info, timeout.Level);
        Assert.Equal("netflix", timeout.Data!["appId"]);
        Assert.Equal(cmdId, timeout.Data["cmdId"]);
        Assert.Equal(PageDropReasons.AdoptionPending, timeout.Data["reason"]);
        Assert.Equal(3, timeout.Data.Count);
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);

        var plainLog = new RecordingLog();
        using var plain = Loop(out var plainDispatched, plainLog);
        plain.Post(new LaunchApp("netflix"));
        plain.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        plain.Post(Act(ActionKind.Back));
        plain.Post(new TimerElapsed(TimerId(plainDispatched, "back")));
        WaitFor(() => plainLog.Entries.Any(entry => entry.Msg == "backTimeout"));

        var warning = Assert.Single(plainLog.Entries, entry => entry.Msg == "backTimeout");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(2, warning.Data!.Count);
    }

    [Fact]
    public void Pause_and_close_deadlines_in_the_window_are_info_and_the_others_stay_warnings()
    {
        var log = new RecordingLog();
        using var loop = Loop(out var dispatched, log);
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: true));
        loop.Post(new LaunchApp("netflix"));
        loop.Post(Act(ActionKind.Home));
        loop.Post(new TimerElapsed(TimerIdAfter<SendPagePause>(dispatched, "pause")));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "pauseResolved"));

        var pause = Assert.Single(log.Entries, entry => entry.Msg == "pauseResolved");
        Assert.Equal(LogLevel.Info, pause.Level);
        Assert.Equal("timeout", pause.Data!["outcome"]);
        Assert.Equal(PageDropReasons.AdoptionPending, pause.Data["reason"]);

        loop.Post(new CloseApp("netflix"));
        loop.Post(new TimerElapsed(TimerId(dispatched, "close")));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "closeResolved"));

        var close = Assert.Single(log.Entries, entry => entry.Msg == "closeResolved");
        Assert.Equal(LogLevel.Info, close.Level);
        Assert.Equal("timeout", close.Data!["outcome"]);
        Assert.Equal(PageDropReasons.AdoptionPending, close.Data["reason"]);
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);
    }

    [Fact]
    public void A_window_that_ran_out_is_one_warning_with_the_app_and_nothing_else()
    {
        var log = new RecordingLog();
        using var loop = Loop(out var dispatched, log);
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: true));
        var window = TimerId(dispatched, "adoptionWindow");
        var before = dispatched.Count;

        loop.Post(new TimerElapsed(window));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "adoptionWindowExpired"));

        var expired = Assert.Single(log.Entries, entry => entry.Msg == "adoptionWindowExpired");
        Assert.Equal(LogLevel.Warn, expired.Level);
        Assert.Equal("orchestrator", expired.Src);
        Assert.Equal("netflix", expired.Data!["appId"]);
        Assert.Single(expired.Data);
        Assert.Equal(before, dispatched.Count);
    }
}
