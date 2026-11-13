using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.4 (AD-9, AD-15, AD-16): the real keyboard port over fakes of the window, the WindowManager and the text sink. One FIFO drained on the window thread,
/// visibility only through the WindowManager, a letter straight to the text sink and <see cref="OskCloseRequested"/> back to the queue, and no text in a log.
/// </summary>
public class WindowOskPortTests
{
    private const long Hwnd = 0x7777;

    private sealed class FakeSurface : IOskSurface
    {
        public long Hwnd => WindowOskPortTests.Hwnd;

        public List<string> Calls { get; } = [];

        public string? Font { get; set; } = "Roboto Flex";

        public void Reposition() => Calls.Add("reposition");

        public void Present(OskKey focus) => Calls.Add($"present:{(focus.Kind == OskKeyKind.Done ? "done" : focus.Text)}");

        public string? LoadedFontFamily() => Font;
    }

    private sealed class FakeVisibility(List<string> order) : IOskWindowVisibility
    {
        public List<(bool Show, long Hwnd, long ShowId)> Requests { get; } = [];

        public void ShowOsk(long hwnd, long showId)
        {
            order.Add($"visibility:show:{showId}");
            Requests.Add((true, hwnd, showId));
        }

        public void HideOsk(long hwnd, long showId)
        {
            order.Add($"visibility:hide:{showId}");
            Requests.Add((false, hwnd, showId));
        }
    }

    private sealed class FakeSink(List<string> order) : IWebTextSink
    {
        public List<(string AppId, string Text)> Typed { get; } = [];

        public void InsertText(string appId, string text)
        {
            order.Add($"type:{appId}");
            Typed.Add((appId, text));
        }
    }

    private sealed class Rig
    {
        public Rig()
        {
            Visibility = new FakeVisibility(Order);
            Sink = new FakeSink(Order);
            Port = new WindowOskPort(Surface, Visibility, Sink, Posted.Add, () => Now, work => Scheduled.Enqueue(work), Log);
        }

        public List<string> Order { get; } = [];

        public FakeSurface Surface { get; } = new();

        public FakeVisibility Visibility { get; }

        public FakeSink Sink { get; }

        public List<IOrchestratorMessage> Posted { get; } = [];

        public Queue<global::System.Action> Scheduled { get; } = new();

        public RecordingLog Log { get; } = new();

        public long Now { get; set; } = 10_000;

        public WindowOskPort Port { get; }

        /// <summary>The window thread: runs what was scheduled; the port must not have run any of it inline.</summary>
        public void RunWindowThread()
        {
            while (Scheduled.TryDequeue(out var work))
            {
                work();
            }
        }
    }

    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press, long ts = 10_000) => new(kind, phase, ActionSource.Remote, ts);

    private static ShowOsk ShowWeb(long showId = 1, string appId = "netflix") => new(100 + showId, OskTarget.Web(appId), showId);

    private static SendOskAction Send(long showId, Action action) => new(200, showId, action);

    // ── Threading and order ──────────────────────────────────────────────────

    [Fact]
    public void The_port_only_queues_and_never_touches_the_window_on_the_callers_thread()
    {
        var rig = new Rig();

        rig.Port.Show(ShowWeb());
        rig.Port.Deliver(Send(1, Act(ActionKind.Right)));
        rig.Port.Hide(new HideOsk(300, 1));

        Assert.Empty(rig.Surface.Calls);
        Assert.Empty(rig.Visibility.Requests);
        Assert.Single(rig.Scheduled);
    }

    [Fact]
    public void Commands_run_in_the_order_they_were_given_in_one_drain()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());
        rig.Port.Deliver(Send(1, Act(ActionKind.Right)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.Port.Hide(new HideOsk(300, 1));

        rig.RunWindowThread();

        Assert.Equal(["visibility:show:1", "type:netflix", "visibility:hide:1"], rig.Order);
        Assert.Equal([("netflix", "w")], rig.Sink.Typed);
    }

    [Fact]
    public void A_command_given_while_draining_is_taken_by_the_same_or_a_new_drain()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());
        rig.RunWindowThread();

        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        Assert.Single(rig.Scheduled);
        rig.RunWindowThread();

        Assert.Equal([("netflix", "q")], rig.Sink.Typed);
    }

    // ── Show and hide go to the WindowManager ────────────────────────────────

    [Fact]
    public void Show_draws_the_panel_with_the_focus_on_q_and_asks_the_window_manager_to_show_it()
    {
        var rig = new Rig();

        rig.Port.Show(ShowWeb(3));
        rig.RunWindowThread();

        Assert.Equal(["reposition", "present:q"], rig.Surface.Calls);
        Assert.Equal([(true, Hwnd, 3L)], rig.Visibility.Requests);
        var shown = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPanelShown");
        Assert.Equal(LogLevel.Info, shown.Level);
        Assert.Equal(3L, shown.Data!["showId"]);
        Assert.Equal(OskTargetKind.Web, shown.Data["targetKind"]);
    }

    [Fact]
    public void Hide_asks_the_window_manager_to_hide_it_and_a_stale_hide_does_not()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(2));
        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();
        rig.Visibility.Requests.Clear();

        rig.Port.Hide(new HideOsk(301, 2));
        rig.RunWindowThread();

        Assert.Equal([(false, Hwnd, 2L)], rig.Visibility.Requests);
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskHideIgnored");
    }

    [Fact]
    public void The_font_entry_is_written_once_after_the_first_show_with_the_family_the_window_loaded()
    {
        var rig = new Rig();
        rig.Surface.Font = "Segoe UI";

        rig.Port.Show(ShowWeb(1));
        rig.Port.Hide(new HideOsk(300, 1));
        rig.Port.Show(ShowWeb(2));
        rig.RunWindowThread();

        var font = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskFont");
        Assert.Equal("Roboto Flex", font.Data!["requested"]);
        Assert.Equal("Segoe UI", font.Data["loaded"]);
        Assert.True(rig.Log.Entries.ToList().FindIndex(e => e.Msg == "oskFont") > rig.Log.Entries.ToList().FindIndex(e => e.Msg == "oskPanelShown"));
    }

    // ── Actions ──────────────────────────────────────────────────────────────

    [Fact]
    public void Arrows_move_the_focus_and_redraw_without_typing()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());
        rig.Port.Deliver(Send(1, Act(ActionKind.Right)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Down, ActionPhase.Repeat)));
        rig.RunWindowThread();

        Assert.Equal(["reposition", "present:q", "present:w", "present:a"], rig.Surface.Calls);
        Assert.Empty(rig.Sink.Typed);
    }

    [Fact]
    public void Ok_on_a_letter_goes_to_the_text_sink_of_the_target_app_and_not_through_the_queue_of_the_orchestrator()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1, "netflix"));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Equal([("netflix", "q")], rig.Sink.Typed);
        Assert.Empty(rig.Posted);
    }

    [Fact]
    public void An_action_of_another_show_id_older_than_the_threshold_or_after_hide_types_nothing()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(2));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        // The age is judged when the window thread takes the Action, so the clock moves between the drains.
        rig.Now = 10_000 + ActionAge.MaxMs + 1;
        rig.Port.Deliver(Send(2, Act(ActionKind.Ok, ts: 10_000)));
        rig.RunWindowThread();
        rig.Now = 10_000;
        rig.Port.Hide(new HideOsk(300, 2));
        rig.Port.Deliver(Send(2, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Posted);
        Assert.Equal(
            [OskDropReasons.StaleShowId, OskDropReasons.Stale, OskDropReasons.Closed],
            rig.Log.Entries.Where(entry => entry.Msg == "oskActionDropped").Select(entry => (string)entry.Data!["reason"]!));
    }

    [Fact]
    public void Back_without_a_variants_row_posts_osk_close_requested_with_back_and_the_panel_does_not_hide_itself()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(4));
        rig.Port.Deliver(Send(4, Act(ActionKind.Back)));
        rig.RunWindowThread();

        Assert.Equal([new OskCloseRequested(4, OskCloseKey.Back)], rig.Posted);
        Assert.DoesNotContain(rig.Visibility.Requests, request => !request.Show);
    }

    [Fact]
    public void Ok_on_done_posts_osk_close_requested_with_done_and_types_nothing()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(5));
        for (var i = 0; i < 3; i++)
        {
            rig.Port.Deliver(Send(5, Act(ActionKind.Down)));
        }

        rig.Port.Deliver(Send(5, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Equal([new OskCloseRequested(5, OskCloseKey.Done)], rig.Posted);
        Assert.Empty(rig.Sink.Typed);
        Assert.DoesNotContain(rig.Visibility.Requests, request => !request.Show);
    }

    [Fact]
    public void A_foreground_target_has_no_sink_before_ticket_8_7_so_the_character_is_dropped_with_a_warn_without_it()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Empty(rig.Sink.Typed);
        var dropped = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(["showId", "reason"], dropped.Data!.Keys);
    }

    [Fact]
    public void No_log_entry_of_the_port_holds_the_typed_character()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());
        foreach (var key in new[] { ActionKind.Right, ActionKind.Right, ActionKind.Right })
        {
            rig.Port.Deliver(Send(1, Act(key)));
            rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        }

        rig.RunWindowThread();

        Assert.Equal(["w", "e", "r"], rig.Sink.Typed.Select(typed => typed.Text));
        Assert.All(
            rig.Log.Entries,
            entry => Assert.All(
                entry.Data?.Values ?? [],
                value => Assert.False(value is string text && text is "w" or "e" or "r")));
    }

    [Fact]
    public void Every_applied_action_leaves_one_entry_that_says_what_happened_and_never_which_key()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());
        rig.Port.Deliver(Send(1, Act(ActionKind.Right)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Back)));
        rig.RunWindowThread();

        var applied = rig.Log.Entries.Where(entry => entry.Msg == "oskActionApplied").ToList();

        Assert.Equal(3, applied.Count);
        Assert.All(applied, entry => Assert.Equal(["showId", "kind", "phase", "focusChanged", "typed", "close"], entry.Data!.Keys));
        Assert.Equal([true, false, false], applied.Select(entry => (bool)entry.Data!["focusChanged"]!));
        Assert.Equal([false, true, false], applied.Select(entry => (bool)entry.Data!["typed"]!));
        Assert.Equal([null, null, OskCloseKey.Back], applied.Select(entry => (OskCloseKey?)entry.Data!["close"]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_surface_that_throws_on_show_rolls_the_panel_back_so_no_key_reaches_an_invisible_keyboard(bool throwInReposition)
    {
        var rig = new Rig();
        var surface = new ThrowingSurface(throwInReposition);
        var port = new WindowOskPort(surface, rig.Visibility, rig.Sink, rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
        port.Show(ShowWeb());
        port.Deliver(Send(1, Act(ActionKind.Ok)));

        var thrown = Record.Exception(rig.RunWindowThread);

        Assert.Null(thrown);
        Assert.Contains(rig.Log.Entries, entry => entry.Msg == "oskCommandFailed");
        Assert.Empty(rig.Visibility.Requests);
        Assert.Empty(rig.Sink.Typed);
        Assert.Equal(OskDropReasons.Closed, Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskActionDropped").Data!["reason"]);

        // The Orchestrator still holds the show: the port asks to close it like Back, so the osk routing does not outlive a keyboard nobody sees.
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.Back)], rig.Posted);
    }

    [Fact]
    public void A_font_family_that_cannot_be_read_does_not_fail_a_show_that_succeeded()
    {
        var rig = new Rig();
        var port = new WindowOskPort(new FontThrowingSurface(), rig.Visibility, rig.Sink, rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
        port.Show(ShowWeb());

        rig.RunWindowThread();

        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskCommandFailed");
        Assert.Single(rig.Visibility.Requests);
        var font = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskFont");
        Assert.Null(font.Data!["loaded"]);
        Assert.Equal(nameof(InvalidOperationException), font.Data["error"]);
        Assert.Empty(rig.Posted);
    }

    private sealed class FontThrowingSurface : IOskSurface
    {
        public long Hwnd => WindowOskPortTests.Hwnd;

        public void Reposition()
        {
        }

        public void Present(OskKey focus)
        {
        }

        public string? LoadedFontFamily() => throw new InvalidOperationException("boom");
    }

    private sealed class ThrowingSurface(bool inReposition) : IOskSurface
    {
        public long Hwnd => WindowOskPortTests.Hwnd;

        public void Reposition()
        {
            if (inReposition)
            {
                throw new InvalidOperationException("boom");
            }
        }

        public void Present(OskKey focus)
        {
            if (!inReposition)
            {
                throw new InvalidOperationException("boom");
            }
        }

        public string? LoadedFontFamily() => null;
    }

    // ── Failure ──────────────────────────────────────────────────────────────

    [Fact]
    public void A_throwing_sink_costs_only_its_own_command()
    {
        var rig = new Rig();
        var port = new WindowOskPort(rig.Surface, rig.Visibility, new ThrowingSink(), rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
        port.Show(ShowWeb());
        port.Deliver(Send(1, Act(ActionKind.Ok)));
        port.Deliver(Send(1, Act(ActionKind.Back)));

        var thrown = Record.Exception(rig.RunWindowThread);

        Assert.Null(thrown);
        Assert.Contains(rig.Log.Entries, entry => entry.Msg == "oskCommandFailed");
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.Back)], rig.Posted);
    }

    [Fact]
    public void A_window_thread_that_is_gone_is_a_warn_and_not_an_exception()
    {
        var rig = new Rig();
        var port = new WindowOskPort(rig.Surface, rig.Visibility, rig.Sink, rig.Posted.Add, () => rig.Now, _ => throw new InvalidOperationException("dispatcher shut down"), rig.Log);

        var thrown = Record.Exception(() => port.Show(ShowWeb()));

        Assert.Null(thrown);
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPortUnavailable");
    }

    [Fact]
    public void After_dispose_the_port_takes_nothing()
    {
        var rig = new Rig();
        rig.Port.Dispose();

        rig.Port.Show(ShowWeb());

        Assert.Empty(rig.Scheduled);
    }

    private sealed class ThrowingSink : IWebTextSink
    {
        public void InsertText(string appId, string text) => throw new InvalidOperationException("boom");
    }
}
