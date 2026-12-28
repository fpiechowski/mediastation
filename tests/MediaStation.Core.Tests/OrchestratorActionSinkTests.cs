using MediaStation.App.Platform.Input;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Konsument Actions z wątku Input (AD-8): jedno <c>action {kind, phase, source}</c> w logu, ten sam komunikat
/// w kolejce Orchestratora dokładnie raz i w tej samej kolejności, a <see cref="OrchestratorActionSink.Report"/>
/// zostaje wyłącznie w logu.
/// </summary>
public class OrchestratorActionSinkTests
{
    [Fact]
    public void Deliver_logs_one_action_and_posts_the_same_message_in_order()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();

        // Liczba wpisów w chwili przekazania dowodzi, że log powstaje przed kolejką.
        var entriesAtPost = new List<int>();
        var sink = new OrchestratorActionSink(log, message =>
        {
            entriesAtPost.Add(log.Entries.Count);
            posted.Add(message);
        }, new InputRoutingState());

        var first = new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1);
        var second = new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 2);
        sink.Deliver(first);
        sink.Deliver(second);

        var entries = log.Entries;
        Assert.Equal(2, entries.Count);
        Assert.All(entries, entry =>
        {
            Assert.Equal(LogLevel.Info, entry.Level);
            Assert.Equal(LogActionSink.Src, entry.Src);
            Assert.Equal("action", entry.Msg);
            Assert.Equal(["kind", "phase", "source"], entry.Data!.Keys.ToArray());
        });
        Assert.Equal(ActionKind.Home, entries[0].Data!["kind"]);
        Assert.Equal(ActionKind.Ok, entries[1].Data!["kind"]);
        Assert.Equal(new IOrchestratorMessage[] { first, second }, posted);
        Assert.Equal(new[] { 1, 2 }, entriesAtPost);
    }

    [Fact]
    public void Action_from_the_pump_is_logged_once_and_posted_once()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var sink = new OrchestratorActionSink(log, posted.Add, new InputRoutingState());
        var pump = new ActionPump(sink, sink);
        pump.Start();

        var action = new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Keyboard, 7);
        pump.Queue.Enqueue(action);

        WaitFor(() => log.Entries.Count >= 1, "the action entry did not appear");
        pump.Dispose();

        // Pompa domyka resztę kolejki w Dispose, więc po nim oba kanały są kompletne.
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal(LogActionSink.Src, entry.Src);
        Assert.Equal("action", entry.Msg);
        Assert.Equal(ActionKind.Ok, entry.Data!["kind"]);
        Assert.Equal(ActionPhase.Press, entry.Data["phase"]);
        Assert.Equal(ActionSource.Keyboard, entry.Data["source"]);
        Assert.Equal(new IOrchestratorMessage[] { action }, posted);
    }

    [Fact]
    public void A_button_of_the_learning_is_posted_once_and_leaves_no_entry()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var sink = new OrchestratorActionSink(log, posted.Add, new InputRoutingState());
        var button = new RawButtonObserved(1, ButtonSource.Key, null, ButtonPress.Short, false) { Code = 0xB3 };

        sink.Observe(button);

        Assert.Same(button, Assert.Single(posted));
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Report_logs_the_hub_error_and_posts_nothing()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var sink = new OrchestratorActionSink(log, posted.Add, new InputRoutingState());

        sink.Report(new InputHubError(InputHubOperations.ActionSink, null));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(LogActionSink.Src, entry.Src);
        Assert.Equal("inputHubError", entry.Msg);
        Assert.Equal(InputHubOperations.ActionSink, entry.Data!["operation"]);
        Assert.Empty(posted);
    }

    private static InputRoutingState RoutingIn(InputMode mode)
    {
        var routing = new InputRoutingState();
        Assert.True(routing.Apply(new SetInputRouting(1, mode, mode == InputMode.App ? AppType.Web : null, PointerPolicy.Blocked, 1)));
        return routing;
    }

    [Fact]
    public void In_osk_mode_every_panel_action_is_posted_in_order_and_leaves_no_action_entry()
    {
        var log = new RecordingLog();
        var posted = new List<IOrchestratorMessage>();
        var sink = new OrchestratorActionSink(log, posted.Add, RoutingIn(InputMode.Osk));

        var sent = new List<Action>();
        foreach (var kind in new[] { ActionKind.Up, ActionKind.Down, ActionKind.Left, ActionKind.Right, ActionKind.Ok, ActionKind.Back })
        {
            foreach (var phase in Enum.GetValues<ActionPhase>())
            {
                sent.Add(new Action(kind, phase, ActionSource.Gamepad, sent.Count));
            }
        }

        foreach (var action in sent)
        {
            sink.Deliver(action);
        }

        Assert.Equal(sent.Cast<IOrchestratorMessage>(), posted);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void A_post_failure_in_osk_mode_still_reaches_the_pump_as_before()
    {
        var log = new RecordingLog();
        var sink = new OrchestratorActionSink(log, _ => throw new InvalidOperationException("post"), RoutingIn(InputMode.Osk));

        Assert.Throws<InvalidOperationException>(() => sink.Deliver(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 1)));
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Routing_is_required()
    {
        Assert.Throws<ArgumentNullException>(() => new OrchestratorActionSink(new RecordingLog(), _ => { }, null!));
    }

    private static void WaitFor(Func<bool> condition, string failure) => TestWait.Until(condition, () => failure, pollMs: 10);
}
