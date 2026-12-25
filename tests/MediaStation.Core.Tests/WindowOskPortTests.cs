using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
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

    // The thresholds of the shipped input.json, handed to the port the way CompositionRoot hands them.
    private const int LongPressMs = 600;
    private const int RepeatIntervalMs = 120;

    private sealed class FakeSurface : IOskSurface
    {
        public long Hwnd => WindowOskPortTests.Hwnd;

        public List<string> Calls { get; } = [];

        public string? Font { get; set; } = "Roboto Flex";

        public string? BodyFont { get; set; } = "Roboto Flex";

        /// <summary>Every view the port drew, in order (the hint of a keyboard without a field is part of it).</summary>
        public List<OskView> Views { get; } = [];

        public void Reposition() => Calls.Add("reposition");

        public void Present(OskView view)
        {
            Views.Add(view);
            Calls.Add($"present:{Name(view.Focus)}");
        }

        public void SetLanguage(SettingsLanguage language) => Calls.Add($"language:{language}");

        public string? LoadedFontFamily() => Font;

        public string? LoadedBodyFontFamily() => BodyFont;

        public event global::System.Action<OskPointerEvent>? Pointer;

        /// <summary>The window raises a mouse message (on the window thread).</summary>
        public void Raise(OskPointerEvent pointer) => Pointer?.Invoke(pointer);

        public bool Subscribed => Pointer is not null;

        public event global::System.Action? ScaleChanged;

        /// <summary>The window raises a change of its DPI (on the window thread; AD-8).</summary>
        public void RaiseScaleChanged() => ScaleChanged?.Invoke();

        public bool ScaleSubscribed => ScaleChanged is not null;

        /// <summary>How many times the port asked the window to place itself.</summary>
        public int Repositions => Calls.Count(call => call == "reposition");

        /// <summary>Where the system holds the cursor now (DW-339), as the window reads it at a term of the hold; <c>null</c> when it cannot be read.</summary>
        public OskPointerEvent? Cursor { get; set; }

        /// <summary>Makes the read of the cursor throw.</summary>
        public bool CursorThrows { get; set; }

        public OskPointerEvent? ReadPointer() => CursorThrows ? throw new InvalidOperationException("boom") : Cursor;
    }

    /// <summary>The one-shot timer of the window thread: the test fires it by hand, and it records what the port armed.</summary>
    private sealed class FakeHoldTimer : IOskHoldTimer
    {
        public TimeSpan? Armed { get; private set; }

        public int ArmCount { get; private set; }

        public int CancelCount { get; private set; }

        public event global::System.Action? Elapsed;

        public void Arm(TimeSpan delay)
        {
            Armed = delay;
            ArmCount++;
        }

        public void Cancel()
        {
            Armed = null;
            CancelCount++;
        }

        /// <summary>The term passed: one-shot, so the timer is idle until the port arms it again.</summary>
        public void Fire()
        {
            Armed = null;
            Elapsed?.Invoke();
        }

        public bool Subscribed => Elapsed is not null;
    }

    private sealed class FakeVisibility(List<string> order) : IOskWindowVisibility
    {
        public List<(bool Show, long Hwnd, long ShowId)> Requests { get; } = [];

        public event global::System.Action<long>? OskShowFailed;

        public bool Subscribed => OskShowFailed is not null;

        /// <summary>The WindowManager did not make the window of this show visible (on its thread).</summary>
        public void RaiseShowFailed(long showId) => OskShowFailed?.Invoke(showId);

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

    /// <summary>What a key is called in the calls of the fake: its character, or the name of the special key.</summary>
    private static string Name(OskKey key) => key.Kind switch
    {
        OskKeyKind.Done => "done",
        OskKeyKind.Delete => "delete",
        OskKeyKind.Space => "space",
        OskKeyKind.Layer => "layer",
        _ => key.Text!,
    };

    private sealed class FakeSink(List<string> order) : IWebTextSink
    {
        public List<(string AppId, string Text)> Typed { get; } = [];

        public List<string> Deleted { get; } = [];

        public void InsertText(string appId, string text)
        {
            order.Add($"type:{appId}");
            Typed.Add((appId, text));
        }

        public void DeleteBackward(string appId)
        {
            order.Add($"delete:{appId}");
            Deleted.Add(appId);
        }
    }

    private sealed class FakeForegroundSink(List<string> order) : IForegroundTextSink
    {
        public List<(long Hwnd, string Text)> Typed { get; } = [];

        public List<long> Erased { get; } = [];

        public void TypeText(long hwnd, string text)
        {
            order.Add($"ftype:{hwnd:X}");
            Typed.Add((hwnd, text));
        }

        public void EraseBackward(long hwnd)
        {
            order.Add($"ferase:{hwnd:X}");
            Erased.Add(hwnd);
        }
    }

    private sealed class FakeShellSink(List<string> order) : IShellTextSink
    {
        public List<(long ShowId, string Text)> Typed { get; } = [];

        public void InsertShellText(long showId, string text)
        {
            order.Add($"stype:{showId}");
            Typed.Add((showId, text));
        }

        public void EraseShellText(long showId) => order.Add($"serase:{showId}");
    }

    private sealed class Rig
    {
        public Rig(Func<long, long>? windowOwner = null, Func<long, bool>? isForeground = null)
        {
            Visibility = new FakeVisibility(Order);
            Sink = new FakeSink(Order);
            ForegroundSink = new FakeForegroundSink(Order);
            ShellSink = new FakeShellSink(Order);
            Port = new WindowOskPort(
                Surface,
                Visibility,
                Sink,
                ForegroundSink,
                Posted.Add,
                () => Now,
                work => Scheduled.Enqueue(work),
                Log,
                new OskHoldSettings(LongPressMs, RepeatIntervalMs, Timer),
                windowOwner,
                isForeground,
                shellSink: ShellSink);
        }

        public FakeHoldTimer Timer { get; } = new();

        public List<string> Order { get; } = [];

        public FakeSurface Surface { get; } = new();

        public FakeVisibility Visibility { get; }

        public FakeSink Sink { get; }

        public FakeForegroundSink ForegroundSink { get; }

        public FakeShellSink ShellSink { get; }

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

    /// <summary>From the first letter to "Gotowe": three rows down land on "123" (the nearest key), two keys to the right are "Spacja" and "Gotowe".</summary>
    private static readonly ActionKind[] DoneWalk = [ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Right, ActionKind.Right];

    // ── Threading and order ──────────────────────────────────────────────────

    [Fact]
    public void The_port_only_queues_and_never_touches_the_window_on_the_callers_thread()
    {
        var rig = new Rig();

        rig.Port.Show(ShowWeb());
        rig.Port.Deliver(Send(1, Act(ActionKind.Right)));
        rig.Port.Hide(new HideOsk(300, 1));

        // The window is untouched; only the hide of the current show is already at the WindowManager (ticket 8.8, DW-231).
        Assert.Empty(rig.Surface.Calls);
        Assert.Equal([(false, Hwnd, 1L)], rig.Visibility.Requests);
        Assert.Single(rig.Scheduled);
    }

    [Fact]
    public void A_language_waits_in_the_queue_of_the_window_thread_and_keeps_its_place_among_the_commands()
    {
        var rig = new Rig();

        rig.Port.SetLanguage(new SetLanguage(1, SettingsLanguage.En));
        rig.Port.Show(ShowWeb());
        rig.Port.SetLanguage(new SetLanguage(2, SettingsLanguage.Pl));
        Assert.Empty(rig.Surface.Calls);
        rig.RunWindowThread();

        Assert.Equal(["language:En", "language:Pl"], rig.Surface.Calls.Where(call => call.StartsWith("language:", StringComparison.Ordinal)).ToArray());
        Assert.Equal("language:En", rig.Surface.Calls[0]);
        Assert.Equal("language:Pl", rig.Surface.Calls[^1]);
        Assert.Contains(rig.Log.Entries, entry => entry.Msg == "oskLanguageSet");
    }

    [Fact]
    public void Commands_run_in_the_order_they_were_given_in_one_drain()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());
        rig.Port.Deliver(Send(1, Act(ActionKind.Right)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));

        rig.RunWindowThread();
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

    // ── A field of the Shell (ticket 1.7) ────────────────────────────────────

    private static ShowOsk ShowField(long showId, int length = 0) => new(100 + showId, OskTarget.Shell(OskTextField.UserName, length), showId);

    [Fact]
    public void A_field_of_the_shell_draws_the_name_row_and_gets_its_characters_through_the_shell_sink()
    {
        var rig = new Rig();
        rig.Port.Show(ShowField(4));
        rig.Port.Deliver(Send(4, Act(ActionKind.Ok)));
        rig.Port.Deliver(Send(4, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Equal(OskExtraRow.Name, rig.Surface.Views[0].ExtraRow);
        Assert.True(rig.Surface.Views[0].Caps);
        Assert.Equal([(4L, "Q"), (4L, "q")], rig.ShellSink.Typed);
        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.ForegroundSink.Typed);
        var shown = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPanelShown");
        Assert.Equal(OskTargetKind.Shell, shown.Data!["targetKind"]);
        Assert.Equal(OskTextField.UserName, shown.Data["textField"]);
    }

    // Ticket 2.2: the address field of a website gets the address row in the language of the last SetLanguage.
    [Fact]
    public void The_address_field_of_a_website_draws_the_address_row_in_the_language_of_the_texts()
    {
        var rig = new Rig();
        rig.Port.SetLanguage(new SetLanguage(1, SettingsLanguage.En));
        rig.Port.Show(new ShowOsk(105, OskTarget.Shell(OskTextField.SiteAddress, 0), 5));
        rig.RunWindowThread();

        var view = Assert.Single(rig.Surface.Views);
        Assert.Equal(OskExtraRow.Address, view.ExtraRow);
        Assert.Equal([".com", ".net"], view.ExtraKeys.Skip(7).Select(key => key.Text));
        Assert.False(view.Caps);
    }

    [Fact]
    public void Delete_over_a_field_erases_in_the_shell()
    {
        var rig = new Rig();
        rig.Port.Show(ShowField(4, length: 3));
        foreach (var kind in new[] { ActionKind.Down, ActionKind.Down, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Ok })
        {
            rig.Port.Deliver(Send(4, Act(kind)));
        }

        rig.RunWindowThread();

        // The field has text already, so the panel opens in lower case.
        Assert.False(rig.Surface.Views[0].Caps);
        Assert.Contains("serase:4", rig.Order);
        Assert.DoesNotContain(rig.Order, call => call.StartsWith("delete:", StringComparison.Ordinal) || call.StartsWith("ferase:", StringComparison.Ordinal));
    }

    [Fact]
    public void FocusOskDone_of_the_current_show_moves_the_focus_to_done()
    {
        var rig = new Rig();
        rig.Port.Show(ShowField(4));
        rig.Port.FocusDone(new FocusOskDone(500, 3));
        rig.RunWindowThread();
        Assert.Equal("present:q", rig.Surface.Calls[^1]);

        rig.Port.FocusDone(new FocusOskDone(501, 4));
        rig.RunWindowThread();

        Assert.Equal("present:done", rig.Surface.Calls[^1]);
    }

    [Fact]
    public void A_web_target_has_no_name_row()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());
        rig.RunWindowThread();

        Assert.Equal(OskExtraRow.None, rig.Surface.Views[0].ExtraRow);
        Assert.False(rig.Surface.Views[0].Caps);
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
    public void Hide_asks_the_window_manager_to_hide_it_at_once_and_a_stale_hide_does_not()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(2));
        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();
        rig.Visibility.Requests.Clear();

        // Before the window thread runs anything: the request is already at the WindowManager.
        rig.Port.Hide(new HideOsk(301, 2));

        Assert.Equal([(false, Hwnd, 2L)], rig.Visibility.Requests);
        rig.RunWindowThread();
        Assert.Equal([(false, Hwnd, 2L)], rig.Visibility.Requests);
        var ignored = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskHideIgnored");
        Assert.Equal(1L, ignored.Data!["showId"]);
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPanelHidden");
    }

    [Fact]
    public void A_second_hide_of_the_same_show_and_a_hide_of_an_unknown_show_are_ignored_and_ask_for_nothing()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(3));
        rig.RunWindowThread();
        rig.Port.Hide(new HideOsk(300, 3));
        rig.Visibility.Requests.Clear();

        rig.Port.Hide(new HideOsk(301, 3));
        rig.Port.Hide(new HideOsk(302, 9));
        rig.RunWindowThread();

        Assert.Empty(rig.Visibility.Requests);
        Assert.Equal(2, rig.Log.Entries.Count(entry => entry.Msg == "oskHideIgnored"));
    }

    // ── Hide does not wait for the window thread (ticket 8.8, DW-231, DW-237) ─

    [Fact]
    public void A_hide_that_comes_before_the_window_thread_took_the_show_skips_it_and_the_window_is_never_shown()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1));
        rig.Port.Hide(new HideOsk(300, 1));

        rig.RunWindowThread();

        Assert.Equal([(false, Hwnd, 1L)], rig.Visibility.Requests);
        Assert.Empty(rig.Surface.Calls);
        var skipped = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskShowSkipped");
        Assert.Equal(LogLevel.Info, skipped.Level);
        Assert.Equal(1L, skipped.Data!["showId"]);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg is "oskPanelShown" or "oskPanelHidden" or "oskHideIgnored");
    }

    [Fact]
    public void A_show_after_a_closed_one_is_not_skipped_and_the_requests_keep_their_order()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1));
        rig.Port.Hide(new HideOsk(300, 1));
        rig.Port.Show(ShowWeb(2));

        rig.RunWindowThread();

        Assert.Equal([(false, Hwnd, 1L), (true, Hwnd, 2L)], rig.Visibility.Requests);
        Assert.Equal(["reposition", "present:q"], rig.Surface.Calls);
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskShowSkipped");
        rig.Port.Deliver(Send(2, Act(ActionKind.Ok)));
        rig.RunWindowThread();
        Assert.Equal([("netflix", "q")], rig.Sink.Typed);
    }

    [Fact]
    public void A_hide_that_comes_while_the_panel_is_drawn_never_lets_the_show_reach_the_window_manager()
    {
        var rig = new Rig();
        var surface = new HidingSurface();
        var port = new WindowOskPort(surface, rig.Visibility, rig.Sink, rig.ForegroundSink, rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
        surface.OnPresent = () => port.Hide(new HideOsk(300, 1));
        port.Show(ShowWeb(1));

        rig.RunWindowThread();

        Assert.Equal([(false, Hwnd, 1L)], rig.Visibility.Requests);
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskShowSkipped");
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPanelHidden");
    }

    private sealed class HidingSurface : IOskSurface
    {
        public global::System.Action? OnPresent { get; set; }

        public long Hwnd => WindowOskPortTests.Hwnd;

        public void Reposition()
        {
        }

        public void Present(OskView view) => OnPresent?.Invoke();

        public string? LoadedFontFamily() => null;

        public string? LoadedBodyFontFamily() => null;

        public event global::System.Action<OskPointerEvent>? Pointer
        {
            add { }
            remove { }
        }
    }

    [Fact]
    public void Characters_queued_before_a_hide_reach_no_text_sink_and_each_leaves_a_closed_drop()
    {
        var rig = ShownRig(1);
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Right)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.Port.Hide(new HideOsk(300, 1));

        rig.RunWindowThread();

        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Sink.Deleted);
        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Equal(
            [OskDropReasons.Closed, OskDropReasons.Closed, OskDropReasons.Closed],
            rig.Log.Entries.Where(entry => entry.Msg == "oskActionDropped").Select(entry => (string)entry.Data!["reason"]!));
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskActionApplied");
    }

    [Fact]
    public void A_deletion_and_a_foreground_character_queued_before_a_hide_write_nothing()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        rig.RunWindowThread();
        Deliver(rig, 1, ActionKind.Ok);
        Deliver(rig, 1, [.. DeleteWalk, ActionKind.Ok]);
        rig.Port.Hide(new HideOsk(300, 1));

        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.ForegroundSink.Erased);
    }

    [Fact]
    public void A_click_on_the_panel_after_the_hide_and_before_the_window_thread_reset_it_types_nothing()
    {
        var rig = ShownRig(1);
        rig.Port.Hide(new HideOsk(300, 1));

        rig.Surface.Raise(Mouse(OskPointerKind.Move, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));

        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Posted);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskPointerApplied");
        var dropped = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskActionDropped");
        Assert.Equal(OskDropReasons.Closed, dropped.Data!["reason"]);
    }

    // ── A show the WindowManager did not make visible (ticket 8.8, DW-233) ────

    [Fact]
    public void A_failed_show_warns_and_asks_the_orchestrator_to_close_it_like_back()
    {
        var rig = ShownRig(4);

        rig.Visibility.RaiseShowFailed(4);

        var warned = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskShowFailed");
        Assert.Equal(LogLevel.Warn, warned.Level);
        Assert.Equal(4L, warned.Data!["showId"]);
        Assert.Equal([new OskCloseRequested(4, OskCloseKey.Back)], rig.Posted);
    }

    [Fact]
    public void A_failed_show_makes_the_panel_unusable_until_the_hide_of_the_orchestrator_arrives()
    {
        var rig = ShownRig(4);
        rig.Visibility.RaiseShowFailed(4);

        rig.Port.Deliver(Send(4, Act(ActionKind.Ok)));
        rig.RunWindowThread();
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));
        rig.Visibility.Requests.Clear();
        rig.Port.Hide(new HideOsk(300, 4));

        Assert.Empty(rig.Sink.Typed);
        Assert.Equal([(false, Hwnd, 4L)], rig.Visibility.Requests);
    }

    [Fact]
    public void A_failed_show_that_was_already_closed_only_warns()
    {
        var rig = ShownRig(4);
        rig.Port.Hide(new HideOsk(300, 4));

        rig.Visibility.RaiseShowFailed(4);

        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskShowFailed");
        Assert.Empty(rig.Posted);
    }

    [Fact]
    public void The_port_listens_to_the_visibility_failure_from_its_creation_and_stops_after_dispose()
    {
        var rig = new Rig();
        Assert.True(rig.Visibility.Subscribed);

        rig.Port.Dispose();

        Assert.False(rig.Visibility.Subscribed);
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
        foreach (var key in DoneWalk)
        {
            rig.Port.Deliver(Send(5, Act(key)));
        }

        rig.Port.Deliver(Send(5, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Equal([new OskCloseRequested(5, OskCloseKey.Done)], rig.Posted);
        Assert.Empty(rig.Sink.Typed);
        Assert.DoesNotContain(rig.Visibility.Requests, request => !request.Show);
    }

    [Fact]
    public void A_foreground_target_sends_the_character_to_the_foreground_sink_with_its_handle_and_never_to_the_web_sink()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Equal([(0x1234L, "q")], rig.ForegroundSink.Typed);
        Assert.Empty(rig.ForegroundSink.Erased);
        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Sink.Deleted);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
    }

    [Fact]
    public void A_foreground_target_without_a_handle_has_no_sink_so_the_character_is_dropped_with_a_warn_without_it()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(1, new OskTarget(OskTargetKind.Foreground, null, null), 1));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.Sink.Typed);
        var dropped = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(["showId", "reason"], dropped.Data!.Keys);
        Assert.Equal("noSink", dropped.Data["reason"]);
    }

    /// <summary>
    /// A word with a variant (long OK), a delete and a space, as D-pad Actions from the three device classes. Starting from <c>q</c>: down to <c>a</c>, long OK
    /// opens <c>ą</c>, OK types it; down to <c>z</c>, OK; long OK, right to <c>ż</c>, OK; right twice to <c>c</c>, OK; down to "Spacja", OK; up to <c>c</c>,
    /// left to <c>x</c>, OK; right six times to "Usuń", OK. The result is <c>ązżc </c>.
    /// </summary>
    private static readonly (ActionKind Kind, ActionPhase Phase)[] WordScript =
    [
        (ActionKind.Down, ActionPhase.Press),
        (ActionKind.Ok, ActionPhase.Long),
        (ActionKind.Ok, ActionPhase.Press),
        (ActionKind.Down, ActionPhase.Press),
        (ActionKind.Ok, ActionPhase.Press),
        (ActionKind.Ok, ActionPhase.Long),
        (ActionKind.Right, ActionPhase.Press),
        (ActionKind.Ok, ActionPhase.Press),
        (ActionKind.Right, ActionPhase.Press),
        (ActionKind.Right, ActionPhase.Repeat),
        (ActionKind.Ok, ActionPhase.Press),
        (ActionKind.Down, ActionPhase.Press),
        (ActionKind.Ok, ActionPhase.Press),
        (ActionKind.Up, ActionPhase.Press),
        (ActionKind.Left, ActionPhase.Press),
        (ActionKind.Ok, ActionPhase.Press),
        (ActionKind.Right, ActionPhase.Press),
        (ActionKind.Right, ActionPhase.Press),
        (ActionKind.Right, ActionPhase.Repeat),
        (ActionKind.Right, ActionPhase.Press),
        (ActionKind.Right, ActionPhase.Press),
        (ActionKind.Right, ActionPhase.Press),
        (ActionKind.Ok, ActionPhase.Press),
    ];

    private const string WordTyped = "ązżc ";

    /// <summary>The text a reader of the log gets by walking a fresh panel (it starts on <c>q</c>) through <paramref name="steps"/>.</summary>
    private static string Replay(IEnumerable<(ActionKind Kind, ActionPhase Phase)> steps)
    {
        var model = new OskPanelModel();
        var text = new global::System.Text.StringBuilder();
        foreach (var (kind, phase) in steps)
        {
            var step = model.Apply(new Action(kind, phase, ActionSource.Remote, 0));
            if (step.Text is not null)
            {
                text.Append(step.Text);
            }

            if (step.Delete && text.Length > 0)
            {
                text.Length--;
            }
        }

        return text.ToString();
    }

    private static readonly ActionKind[] PanelKinds = [ActionKind.Up, ActionKind.Down, ActionKind.Left, ActionKind.Right, ActionKind.Ok, ActionKind.Back];

    /// <summary>The <c>(kind, phase)</c> pairs the shared log holds for the panel: <c>action</c> entries of the panel keys and <c>oskActionApplied</c> entries that still carry them.</summary>
    private static List<(ActionKind Kind, ActionPhase Phase)> KindsInLog(IEnumerable<LogEntry> entries) => entries
        .Where(entry => (entry.Msg == "action" && entry.Data?["kind"] is ActionKind kind && PanelKinds.Contains(kind))
            || (entry.Msg == "oskActionApplied" && entry.Data!.ContainsKey("kind")))
        .Select(entry => ((ActionKind)entry.Data!["kind"]!, (ActionPhase)entry.Data["phase"]!))
        .ToList();

    /// <summary>Runs <see cref="WordScript"/> through the real sink and the real port on one log, with the routing already in <c>osk</c>.</summary>
    private static (Rig Rig, List<IOrchestratorMessage> Posted) TypeTheWordThroughTheSink()
    {
        var rig = new Rig();
        var posted = new List<IOrchestratorMessage>();
        var routing = new InputRoutingState();
        Assert.True(routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Blocked, 1)));
        var sink = new OrchestratorActionSink(rig.Log, posted.Add, routing);
        rig.Port.Show(ShowWeb());
        rig.RunWindowThread();

        var sources = new[] { ActionSource.Remote, ActionSource.Keyboard, ActionSource.Gamepad };
        for (var i = 0; i < WordScript.Length; i++)
        {
            var (kind, phase) = WordScript[i];
            sink.Deliver(new Action(kind, phase, sources[i % sources.Length], 10_000 + i));
        }

        foreach (var action in posted.OfType<Action>())
        {
            rig.Port.Deliver(Send(1, action));
        }

        rig.RunWindowThread();
        return (rig, posted);
    }

    [Fact]
    public void The_typed_word_cannot_be_replayed_from_the_log_of_the_sink_and_the_port_in_osk_mode()
    {
        var (rig, posted) = TypeTheWordThroughTheSink();

        // The sink wrote the word to the field, and every Action reached the Orchestrator queue.
        Assert.Equal(WordScript, posted.OfType<Action>().Select(action => (action.Kind, action.Phase)));
        Assert.Equal(WordTyped, TypedText(rig));

        // The log of the run holds no direction or key, so the walk of the panel from "q" gives nothing of the word.
        var kindsInLog = KindsInLog(rig.Log.Entries);
        Assert.True(kindsInLog.Count == 0, $"the log still holds {kindsInLog.Count} (kind, phase) pairs that replay as \"{Replay(kindsInLog)}\"");
        Assert.NotEqual(WordTyped, Replay(kindsInLog));
    }

    [Fact]
    public void Every_entry_of_the_port_in_a_whole_run_holds_only_the_fields_of_the_allowed_list()
    {
        var (rig, _) = TypeTheWordThroughTheSink();

        // Show, a rejected Action (a stale show), a pointer step and the hide, so every entry of the port is in the log.
        rig.Port.Deliver(Send(99, Act(ActionKind.Ok)));
        rig.Surface.Raise(Mouse(OskPointerKind.Move, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Move, 100, Letter("j")));
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("j")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("j")));
        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();

        var allowed = new Dictionary<string, string[]>
        {
            ["oskPanelShown"] = ["showId", "targetKind", "appId", "hwnd"],
            ["oskActionApplied"] = ["showId", "focusChanged", "typed", "deleted", "close"],
            ["oskActionDropped"] = ["showId", "reason"],
            ["oskPointerApplied"] = ["showId", "event", "focusChanged", "typed", "deleted", "close"],
            ["oskPanelHidden"] = ["showId"],
            ["oskFont"] = ["requested", "loaded", "loadedBody", "error"],
        };
        var seen = new HashSet<string>();
        var t0 = new DateTimeOffset(2026, 11, 14, 12, 0, 0, TimeSpan.Zero);
        foreach (var entry in rig.Log.Entries.Where(entry => entry.Src == WindowOskPort.Src))
        {
            var data = global::System.Text.Json.JsonDocument
                .Parse(JsonLinesLog.Format(t0, entry.Level, entry.Src, entry.Msg, entry.Data, null))
                .RootElement.GetProperty("data");
            var names = data.EnumerateObject().Select(property => property.Name).ToArray();
            Assert.True(allowed.TryGetValue(entry.Msg, out var fields), $"unexpected entry {entry.Msg}");
            Assert.All(names, name => Assert.Contains(name, fields!));
            Assert.DoesNotContain("kind", names);
            Assert.DoesNotContain("phase", names);
            Assert.DoesNotContain("key", names);
            Assert.DoesNotContain("text", names);

            // No value of an entry is a typed character either (the replacement of the old single-character assertion).
            Assert.All(
                entry.Data?.Values ?? [],
                value => Assert.False(value is string text && (text.Length == 1 || text == WordTyped)));
            seen.Add(entry.Msg);
        }

        Assert.Contains("oskPanelShown", seen);
        Assert.Contains("oskActionApplied", seen);
        Assert.Contains("oskActionDropped", seen);
        Assert.Contains("oskPointerApplied", seen);
        Assert.Contains("oskPanelHidden", seen);
    }

    /// <summary>
    /// The walks of <c>tools/fixtures/osk-replay-walks.json</c>, the fixture that <c>tools/check-run-entries.ps1</c> also runs through <c>Get-OskReplayText</c>
    /// (the PowerShell port the live check uses): every walk through the panel model of the app must give the text the fixture expects, so the port cannot drift
    /// from the model unnoticed (independent review of 8.13: one list for both sides).
    /// </summary>
    public static TheoryData<string, string, string> ReplayWalks()
    {
        var data = new TheoryData<string, string, string>();
        var path = Path.Combine(FindRepoRoot(), "tools", "fixtures", "osk-replay-walks.json");
        using var document = global::System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        foreach (var walk in document.RootElement.EnumerateArray())
        {
            data.Add(walk.GetProperty("name").GetString()!, walk.GetProperty("walk").GetString()!, walk.GetProperty("expect").GetString()!);
        }

        return data;
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }

    [Fact]
    public void The_replay_fixture_holds_every_walk_the_powershell_cases_run()
    {
        Assert.Equal(17, ReplayWalks().Count());
    }

    /// <summary>Ticket 10.10: the phrase of step F3p and the address of the Moonlight steps are the texts the ticket names, and the <c>ml-</c> walks are one session.</summary>
    [Fact]
    public void The_replay_fixture_pins_the_phrase_and_the_address_and_chains_the_moonlight_walks()
    {
        var walks = ReplayWalks().ToDictionary(row => row.Data.Item1, row => (Walk: row.Data.Item2, Expect: row.Data.Item3));

        // " pamiętniki wampirów": a space, then "pamiętniki wampirów" (the F3p check expects 20 characters, one sink call each).
        Assert.Equal(" pamiętniki wampirów", walks["fg-phrase-walk"].Expect);
        Assert.Equal(20, walks["fg-phrase-walk"].Expect.Length);
        Assert.Equal("192.0.2.10", walks["ml-address-walk"].Expect);
        Assert.Equal("192.0.2.10ł", walks["ml-address-polish-walk"].Expect);
        Assert.Equal("192.0.2.10", walks["ml-address-polish-delete-walk"].Expect);
        Assert.StartsWith(walks["ml-address-walk"].Walk + " ", walks["ml-address-polish-walk"].Walk, StringComparison.Ordinal);
        Assert.StartsWith(walks["ml-address-polish-walk"].Walk + " ", walks["ml-address-polish-delete-walk"].Walk, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(ReplayWalks))]
    public void The_walks_of_the_powershell_replay_port_give_the_same_text_in_the_panel_model(string name, string walk, string expected)
    {
        Assert.False(string.IsNullOrEmpty(name));
        var steps = walk.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => word switch
        {
            "long-ok" => (ActionKind.Ok, ActionPhase.Long),
            _ when word.StartsWith("repeat-", StringComparison.Ordinal) => (Enum.Parse<ActionKind>(word["repeat-".Length..], ignoreCase: true), ActionPhase.Repeat),
            _ => (Enum.Parse<ActionKind>(word, ignoreCase: true), ActionPhase.Press),
        });

        Assert.Equal(expected, Replay(steps));
    }

    /// <summary>The field text the fake sinks received, in order: what the typed Actions of the run came to.</summary>
    private static string TypedText(Rig rig)
    {
        var text = new global::System.Text.StringBuilder();
        var typed = 0;
        foreach (var step in rig.Order)
        {
            if (step.StartsWith("type:", StringComparison.Ordinal))
            {
                text.Append(rig.Sink.Typed[typed++].Text);
            }
            else if (step.StartsWith("delete:", StringComparison.Ordinal) && text.Length > 0)
            {
                text.Length--;
            }
        }

        return text.ToString();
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
        Assert.All(applied, entry => Assert.Equal(["showId", "focusChanged", "typed", "deleted", "close"], entry.Data!.Keys));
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
        var port = new WindowOskPort(surface, rig.Visibility, rig.Sink, rig.ForegroundSink, rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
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
        var port = new WindowOskPort(new FontThrowingSurface(), rig.Visibility, rig.Sink, rig.ForegroundSink, rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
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

        public void Present(OskView view)
        {
        }

        public string? LoadedFontFamily() => throw new InvalidOperationException("boom");

        public string? LoadedBodyFontFamily() => throw new InvalidOperationException("boom");

        public event global::System.Action<OskPointerEvent>? Pointer
        {
            add { }
            remove { }
        }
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

        public void Present(OskView view)
        {
            if (!inReposition)
            {
                throw new InvalidOperationException("boom");
            }
        }

        public string? LoadedFontFamily() => null;

        public string? LoadedBodyFontFamily() => null;

        public event global::System.Action<OskPointerEvent>? Pointer
        {
            add { }
            remove { }
        }
    }

    // ── The cursor (ticket 8.6) ──────────────────────────────────────────────

    private static OskKey Letter(string letter) =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Letter && key.Text == letter);

    private static OskPointerEvent Mouse(OskPointerKind kind, int x, OskKey? key) => new(kind, x, 10, key, kind is OskPointerKind.Move or OskPointerKind.Down);

    private static Rig ShownRig(long showId = 1)
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(showId));
        rig.RunWindowThread();
        return rig;
    }

    [Fact]
    public void The_port_listens_to_the_window_from_its_creation_and_stops_after_dispose()
    {
        var rig = new Rig();
        Assert.True(rig.Surface.Subscribed);

        rig.Port.Dispose();

        Assert.False(rig.Surface.Subscribed);
    }

    // ── Backlog-27 (AD-8, AD-9 "Zmiana ekranu"): a change of the DPI of the window is handled like a change of the screen ─────────────────────────────

    [Fact]
    public void A_change_of_the_dpi_of_an_open_keyboard_places_it_once_and_logs_oskRepositioned_through_the_queue()
    {
        var rig = ShownRig(5);
        var before = rig.Surface.Repositions;

        rig.Surface.RaiseScaleChanged();

        // Queued like a change of the screen: nothing ran on the thread of the window until it drains.
        Assert.Equal(before, rig.Surface.Repositions);
        rig.RunWindowThread();

        Assert.Equal(before + 1, rig.Surface.Repositions);
        var entry = Assert.Single(rig.Log.Entries, e => e.Msg == "oskRepositioned");
        Assert.Equal(5L, entry.Data!["showId"]);
    }

    [Fact]
    public void A_change_of_the_dpi_of_a_closed_keyboard_does_nothing()
    {
        var rig = ShownRig(1);
        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();
        var before = rig.Surface.Repositions;

        rig.Surface.RaiseScaleChanged();
        rig.RunWindowThread();

        Assert.Equal(before, rig.Surface.Repositions);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "oskRepositioned");
    }

    [Fact]
    public void A_change_of_the_dpi_under_a_show_the_window_manager_did_not_make_visible_does_nothing()
    {
        var rig = ShownRig(4);
        rig.Visibility.RaiseShowFailed(4);
        rig.RunWindowThread();
        var before = rig.Surface.Repositions;

        rig.Surface.RaiseScaleChanged();
        rig.RunWindowThread();

        Assert.Equal(before, rig.Surface.Repositions);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "oskRepositioned");
    }

    [Fact]
    public void A_change_of_the_dpi_of_a_keyboard_that_was_never_shown_does_nothing()
    {
        var rig = new Rig();

        rig.Surface.RaiseScaleChanged();
        rig.RunWindowThread();

        Assert.Equal(0, rig.Surface.Repositions);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "oskRepositioned");
    }

    [Fact]
    public void After_dispose_a_change_of_the_dpi_is_not_heard()
    {
        var rig = ShownRig(1);
        Assert.True(rig.Surface.ScaleSubscribed);

        rig.Port.Dispose();
        rig.Surface.RaiseScaleChanged();
        rig.RunWindowThread();

        Assert.False(rig.Surface.ScaleSubscribed);
        Assert.Equal(1, rig.Surface.Repositions);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "oskRepositioned");
    }

    [Fact]
    public void A_move_to_a_new_position_moves_the_focus_and_redraws_without_typing_and_the_first_message_does_not()
    {
        var rig = ShownRig();
        var calls = rig.Surface.Calls.Count;

        rig.Surface.Raise(Mouse(OskPointerKind.Move, 100, Letter("k")));
        Assert.Equal(calls, rig.Surface.Calls.Count);

        rig.Surface.Raise(Mouse(OskPointerKind.Move, 220, Letter("k")));

        Assert.Equal(["present:k"], rig.Surface.Calls.Skip(calls));
        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Posted);
    }

    [Fact]
    public void A_click_on_a_letter_goes_to_the_text_sink_of_the_target_app_and_not_through_the_orchestrator()
    {
        var rig = ShownRig();

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        Assert.Empty(rig.Sink.Typed);
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));

        Assert.Equal([("netflix", "k")], rig.Sink.Typed);
        Assert.Empty(rig.Posted);
        Assert.Contains("present:k", rig.Surface.Calls);
    }

    [Fact]
    public void A_click_on_done_posts_osk_close_requested_on_the_release_and_the_panel_does_not_hide_itself()
    {
        var rig = ShownRig(3);
        var done = OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Done);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, done));
        Assert.Empty(rig.Posted);
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, done));

        Assert.Equal([new OskCloseRequested(3, OskCloseKey.Done)], rig.Posted);
        Assert.DoesNotContain(rig.Visibility.Requests, request => !request.Show);
    }

    [Fact]
    public void A_click_on_delete_calls_delete_backward_of_the_target_app()
    {
        var rig = ShownRig();
        var delete = OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Delete);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, delete));

        Assert.Equal(["netflix"], rig.Sink.Deleted);
        Assert.Empty(rig.Sink.Typed);
    }

    [Fact]
    public void The_mouse_of_a_closed_panel_is_ignored_before_the_first_show_and_after_the_hide()
    {
        var rig = new Rig();
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));
        rig.Port.Show(ShowWeb(1));
        rig.RunWindowThread();
        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));

        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Posted);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskPointerApplied");
    }

    [Fact]
    public void A_foreground_target_gets_a_click_on_a_letter_in_the_foreground_sink_and_not_in_the_web_sink()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(100, OskTarget.Foreground(0x3C4D), 1));
        rig.RunWindowThread();

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));

        Assert.Equal([(0x3C4DL, "k")], rig.ForegroundSink.Typed);
        Assert.Empty(rig.Sink.Typed);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
    }

    [Fact]
    public void Every_step_the_cursor_took_leaves_one_entry_that_says_what_happened_and_never_which_key_or_where()
    {
        var rig = ShownRig();

        rig.Surface.Raise(Mouse(OskPointerKind.Move, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Move, 230, Letter("l")));
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 230, Letter("l")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 230, Letter("l")));

        var entries = rig.Log.Entries.Where(entry => entry.Msg == "oskPointerApplied").ToList();
        Assert.Equal(2, entries.Count);
        Assert.All(entries, entry =>
        {
            Assert.Equal(LogLevel.Info, entry.Level);
            Assert.Equal("osk", entry.Src);
            Assert.Equal(["showId", "event", "focusChanged", "typed", "deleted", "close"], entry.Data!.Keys);
        });
        Assert.Equal(OskPointerKind.Move, entries[0].Data!["event"]);
        Assert.Equal(OskPointerKind.Up, entries[1].Data!["event"]);
        Assert.Equal(true, entries[1].Data!["typed"]);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Data is not null && entry.Data.Values.Any(value => value is "l" or "k"));
    }

    [Fact]
    public void A_surface_that_throws_while_drawing_a_pointer_step_costs_only_that_message()
    {
        var rig = new Rig();
        var surface = new PresentThrowingSurface();
        var port = new WindowOskPort(surface, rig.Visibility, rig.Sink, rig.ForegroundSink, rig.Posted.Add, () => 10_000, work => rig.Scheduled.Enqueue(work), rig.Log);
        port.Show(ShowWeb(1));
        rig.RunWindowThread();
        surface.Throw = true;

        surface.Raise(Mouse(OskPointerKind.Move, 100, Letter("k")));
        surface.Raise(Mouse(OskPointerKind.Move, 230, Letter("l")));
        surface.Throw = false;
        surface.Raise(Mouse(OskPointerKind.Down, 230, Letter("w")));
        surface.Raise(Mouse(OskPointerKind.Up, 230, Letter("w")));

        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPointerFailed");
        Assert.Equal([("netflix", "w")], rig.Sink.Typed);
    }

    // ── Ticket 8.16 (AD-8, "Przytrzymanie w osk"): the hold of the left button through the one-shot timer of the window ──

    private static OskKey Special(OskKeyKind kind) =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == kind);

    private static List<LogEntryView> PointerEntries(Rig rig) =>
        rig.Log.Entries.Where(entry => entry.Msg == "oskPointerApplied").Select(entry => new LogEntryView(entry)).ToList();

    private sealed class LogEntryView(LogEntry entry)
    {
        public object? Event => entry.Data!["event"];

        public bool FocusChanged => (bool)entry.Data!["focusChanged"]!;

        public bool Typed => (bool)entry.Data!["typed"]!;

        public bool Deleted => (bool)entry.Data!["deleted"]!;

        public object? Close => entry.Data!["close"];

        public IEnumerable<string> Keys => entry.Data!.Keys;
    }

    [Fact]
    public void The_port_listens_to_the_hold_timer_from_its_creation_and_stops_after_dispose()
    {
        var rig = new Rig();
        Assert.True(rig.Timer.Subscribed);

        rig.Port.Dispose();

        Assert.False(rig.Timer.Subscribed);
    }

    [Fact]
    public void A_button_held_on_a_letter_with_variants_opens_the_row_from_the_timer_with_one_hold_entry_and_the_release_does_nothing()
    {
        var rig = ShownRig();
        var a = Letter("a");

        rig.Surface.Raise(Mouse(OskPointerKind.Move, 90, a));
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, a));

        // The port armed the timer for the threshold, on its own clock.
        Assert.Equal(TimeSpan.FromMilliseconds(LongPressMs), rig.Timer.Armed);
        Assert.Empty(PointerEntries(rig));

        rig.Now += LongPressMs;
        rig.Timer.Fire();

        var hold = Assert.Single(PointerEntries(rig), entry => Equals(entry.Event, OskPointerKind.Hold));
        Assert.True(hold.FocusChanged);
        Assert.False(hold.Typed);
        Assert.False(hold.Deleted);
        Assert.Null(hold.Close);
        Assert.Equal(["showId", "event", "focusChanged", "typed", "deleted", "close"], hold.Keys);
        Assert.Contains("present:ą", rig.Surface.Calls);
        Assert.Null(rig.Timer.Armed);

        rig.Now += 200;
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, a));

        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Posted);
        Assert.Single(PointerEntries(rig));
    }

    [Fact]
    public void A_button_held_on_delete_deletes_at_the_threshold_and_every_interval_and_the_release_ends_it()
    {
        var rig = ShownRig();
        var delete = Special(OskKeyKind.Delete);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Now += LongPressMs;
        rig.Timer.Fire();

        Assert.Equal(["netflix"], rig.Sink.Deleted);
        Assert.Equal(TimeSpan.FromMilliseconds(RepeatIntervalMs), rig.Timer.Armed);

        for (var n = 2; n <= 4; n++)
        {
            rig.Now += RepeatIntervalMs;
            rig.Timer.Fire();
            Assert.Equal(n, rig.Sink.Deleted.Count);
        }

        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, delete));
        Assert.Null(rig.Timer.Armed);
        Assert.Equal(4, rig.Sink.Deleted.Count);
        rig.Now += 500;
        rig.Timer.Fire();
        Assert.Equal(4, rig.Sink.Deleted.Count);

        var entries = PointerEntries(rig);
        Assert.Equal(4, entries.Count);
        Assert.All(entries, entry =>
        {
            Assert.Equal(OskPointerKind.Hold, entry.Event);
            Assert.True(entry.Deleted);
            Assert.False(entry.Typed);
            Assert.Equal(["showId", "event", "focusChanged", "typed", "deleted", "close"], entry.Keys);
        });
        Assert.True(entries[0].FocusChanged);
        Assert.False(entries[1].FocusChanged);
    }

    // ── DW-339: the series ends from the cursor the system holds, read at each term, when the window gets no message ──

    /// <summary>A series of "Usuń" with two deletions done (the threshold and one interval), the cursor still over the key, as the window would raise it.</summary>
    private static (Rig Rig, OskKey Delete) SeriesRunning()
    {
        var rig = ShownRig();
        var delete = Special(OskKeyKind.Delete);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Now += LongPressMs;
        rig.Timer.Fire();
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();

        Assert.Equal(2, rig.Sink.Deleted.Count);
        return (rig, delete);
    }

    private static int HoldDeletions(Rig rig) => PointerEntries(rig).Count(entry => Equals(entry.Event, OskPointerKind.Hold) && entry.Deleted);

    [Fact]
    public void A_cursor_that_left_the_window_without_a_leave_ends_the_series_at_the_next_term()
    {
        var (rig, _) = SeriesRunning();
        var before = rig.Sink.Deleted.Count;

        // The window got no MouseLeave and no Up: only the system knows the cursor is above the window now, button still down.
        rig.Surface.Cursor = new OskPointerEvent(OskPointerKind.Move, 100, -20, null, true);
        for (var n = 0; n < 10; n++)
        {
            rig.Now += RepeatIntervalMs;
            rig.Timer.Fire();
        }

        // The read comes before the Tick of the term, so the exit costs no deletion at all (the live check allows one, for a term already due).
        Assert.Equal(before, rig.Sink.Deleted.Count);
        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void A_button_let_go_outside_the_window_without_any_message_leaves_no_deletion_after_it()
    {
        var (rig, _) = SeriesRunning();
        rig.Surface.Cursor = new OskPointerEvent(OskPointerKind.Move, 100, -20, null, true);
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();
        var entries = HoldDeletions(rig);

        // The button goes up over another window: no message reaches this one, and the cursor never comes back.
        rig.Surface.Cursor = new OskPointerEvent(OskPointerKind.Move, 100, -20, null, false);
        for (var n = 0; n < 10; n++)
        {
            rig.Now += RepeatIntervalMs;
            rig.Timer.Fire();
        }

        Assert.Equal(entries, HoldDeletions(rig));
        Assert.Equal(2, rig.Sink.Deleted.Count);
        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void A_cursor_that_stays_on_delete_leaves_the_series_as_it_was_and_the_release_ends_it()
    {
        var (rig, delete) = SeriesRunning();
        var entries = PointerEntries(rig).Count;

        rig.Surface.Cursor = Mouse(OskPointerKind.Move, 100, delete);
        for (var n = 3; n <= 5; n++)
        {
            rig.Now += RepeatIntervalMs;
            rig.Timer.Fire();
            Assert.Equal(n, rig.Sink.Deleted.Count);
        }

        // Only the deletions are logged: the read of the cursor over the same key adds no entry.
        Assert.Equal(entries + 3, PointerEntries(rig).Count);
        Assert.Equal(TimeSpan.FromMilliseconds(RepeatIntervalMs), rig.Timer.Armed);

        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, delete));
        Assert.Null(rig.Timer.Armed);
        Assert.Equal(5, rig.Sink.Deleted.Count);
    }

    [Fact]
    public void A_cursor_over_another_key_ends_the_series_and_the_focus_follows_it()
    {
        var (rig, _) = SeriesRunning();
        var k = Letter("k");

        rig.Surface.Cursor = Mouse(OskPointerKind.Move, 220, k);
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();

        Assert.Equal(2, rig.Sink.Deleted.Count);
        Assert.Contains("present:k", rig.Surface.Calls);
        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void A_cursor_over_a_gap_in_the_window_ends_the_series()
    {
        var (rig, _) = SeriesRunning();

        rig.Surface.Cursor = Mouse(OskPointerKind.Move, 100, null);
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();

        Assert.Equal(2, rig.Sink.Deleted.Count);
        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void A_cursor_that_cannot_be_read_leaves_the_series_as_it_was()
    {
        var (rig, _) = SeriesRunning();

        rig.Surface.Cursor = null;
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();

        Assert.Equal(3, rig.Sink.Deleted.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(RepeatIntervalMs), rig.Timer.Armed);
    }

    [Fact]
    public void A_cursor_read_that_throws_is_logged_and_the_timer_still_waits()
    {
        var (rig, _) = SeriesRunning();

        rig.Surface.CursorThrows = true;
        rig.Now += RepeatIntervalMs;
        var thrown = Record.Exception(() => rig.Timer.Fire());

        Assert.Null(thrown);
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPointerFailed");
        Assert.Equal(2, rig.Sink.Deleted.Count);
        Assert.NotNull(rig.Timer.Armed);
    }

    [Fact]
    public void A_cursor_that_left_before_the_threshold_without_a_leave_gives_no_long_click()
    {
        var rig = ShownRig();
        var a = Letter("a");

        rig.Surface.Raise(Mouse(OskPointerKind.Move, 90, a));
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, a));

        // The cursor left before the threshold without a leave: the long click does not happen.
        rig.Surface.Cursor = new OskPointerEvent(OskPointerKind.Move, 100, -20, null, true);
        rig.Now += LongPressMs;
        rig.Timer.Fire();

        Assert.Empty(PointerEntries(rig));
        Assert.DoesNotContain("present:ą", rig.Surface.Calls);
        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void A_foreground_target_is_erased_by_the_series_of_the_mouse_through_the_foreground_sink()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(100, OskTarget.Foreground(0x3C4D), 1));
        rig.RunWindowThread();
        var delete = Special(OskKeyKind.Delete);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Now += LongPressMs;
        rig.Timer.Fire();
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();

        Assert.Equal([0x3C4DL, 0x3C4DL], rig.ForegroundSink.Erased);
        Assert.Empty(rig.Sink.Deleted);
    }

    [Fact]
    public void A_late_timer_deletes_once_and_arms_the_next_term_after_now()
    {
        var rig = ShownRig();
        var delete = Special(OskKeyKind.Delete);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Now += LongPressMs;
        rig.Timer.Fire();

        // The window thread was busy for 3.5 intervals.
        rig.Now += (3 * RepeatIntervalMs) + 60;
        rig.Timer.Fire();

        Assert.Equal(2, rig.Sink.Deleted.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(60), rig.Timer.Armed);
    }

    [Fact]
    public void A_release_on_delete_after_the_threshold_but_before_the_timer_ran_deletes_once_and_arms_no_series()
    {
        var rig = ShownRig();
        var delete = Special(OskKeyKind.Delete);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Now += LongPressMs + 20;
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, delete));

        Assert.Single(rig.Sink.Deleted);
        Assert.Null(rig.Timer.Armed);
        Assert.Equal(OskPointerKind.Hold, Assert.Single(PointerEntries(rig)).Event);
    }

    [Fact]
    public void An_ok_repeat_that_changes_nothing_leaves_no_entry_and_one_in_the_series_on_delete_deletes_with_one()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb());

        // A held OK on a letter: the long leaves its entry, the repeats after it change nothing and leave none (review of 8.16).
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok, ActionPhase.Long)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok, ActionPhase.Repeat)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok, ActionPhase.Repeat)));
        rig.RunWindowThread();
        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskActionApplied");

        // q, down to a, down to z, seven to the right is "Usuń": the long deletes, the repeat of its series deletes again, each with one entry.
        foreach (var kind in new[] { ActionKind.Down, ActionKind.Down, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right })
        {
            rig.Port.Deliver(Send(1, Act(kind)));
        }

        rig.RunWindowThread();
        var before = rig.Log.Entries.Count(entry => entry.Msg == "oskActionApplied");
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok, ActionPhase.Long)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok, ActionPhase.Repeat)));
        rig.RunWindowThread();

        Assert.Equal(2, rig.Sink.Deleted.Count);
        Assert.Equal(before + 2, rig.Log.Entries.Count(entry => entry.Msg == "oskActionApplied"));
    }

    [Fact]
    public void A_release_after_the_threshold_but_before_the_timer_ran_is_the_long_click_with_a_hold_entry()
    {
        var rig = ShownRig();
        var a = Letter("a");

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, a));
        rig.Now += LongPressMs + 20;
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, a));

        var entry = Assert.Single(PointerEntries(rig));
        Assert.Equal(OskPointerKind.Hold, entry.Event);
        Assert.True(entry.FocusChanged);
        Assert.False(entry.Typed);
        Assert.Empty(rig.Sink.Typed);
        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void A_button_held_on_done_never_closes_the_keyboard()
    {
        var rig = ShownRig();
        var done = Special(OskKeyKind.Done);

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, done));
        rig.Now += LongPressMs + 100;
        rig.Timer.Fire();
        rig.Now += 300;
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, done));

        Assert.Empty(rig.Posted);
        Assert.All(PointerEntries(rig), entry => Assert.Null(entry.Close));
    }

    [Fact]
    public void A_term_that_passes_after_hide_osk_deletes_nothing_says_closed_and_arms_no_timer()
    {
        var rig = ShownRig();
        var delete = Special(OskKeyKind.Delete);
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Now += LongPressMs;
        rig.Timer.Fire();
        Assert.Single(rig.Sink.Deleted);

        // HideOsk reaches the port on the caller's thread before the window thread has reset the panel.
        rig.Port.Hide(new HideOsk(300, 1));
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();

        Assert.Single(rig.Sink.Deleted);
        var dropped = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskActionDropped");
        Assert.Equal(OskDropReasons.Closed, dropped.Data!["reason"]);
        Assert.Null(rig.Timer.Armed);

        rig.RunWindowThread();
        Assert.Null(rig.Timer.Armed);
        Assert.Single(rig.Sink.Deleted);
    }

    [Fact]
    public void Hide_drops_the_timer_of_a_hold_in_progress()
    {
        var rig = ShownRig();
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Special(OskKeyKind.Delete)));
        Assert.NotNull(rig.Timer.Armed);

        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();

        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void The_cursor_leaving_the_window_drops_the_timer_and_nothing_is_deleted()
    {
        var rig = ShownRig();
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Special(OskKeyKind.Delete)));
        Assert.NotNull(rig.Timer.Armed);

        rig.Surface.Raise(Mouse(OskPointerKind.Leave, 0, null));

        Assert.Null(rig.Timer.Armed);
        rig.Now += LongPressMs + 100;
        rig.Timer.Fire();
        Assert.Empty(rig.Sink.Deleted);
        Assert.Empty(PointerEntries(rig));
    }

    [Fact]
    public void A_press_on_a_letter_arms_the_timer_and_a_quick_release_still_types_it_and_drops_the_timer()
    {
        var rig = ShownRig();

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        Assert.NotNull(rig.Timer.Armed);
        rig.Now += 100;
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));

        Assert.Equal([("netflix", "k")], rig.Sink.Typed);
        Assert.Null(rig.Timer.Armed);
    }

    [Fact]
    public void A_timer_that_is_a_few_milliseconds_early_deletes_nothing_and_arms_again_for_the_rest()
    {
        var rig = ShownRig();
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Special(OskKeyKind.Delete)));

        rig.Now += LongPressMs - 7;
        rig.Timer.Fire();

        Assert.Empty(rig.Sink.Deleted);
        Assert.Equal(TimeSpan.FromMilliseconds(7), rig.Timer.Armed);
    }

    [Fact]
    public void A_port_without_the_hold_settings_never_arms_a_timer_and_a_long_press_on_a_letter_is_a_click()
    {
        var rig = new Rig();

        // The rig's own port (with the hold settings) listens to the same surface; it never shows, so its panel is closed and it ignores the mouse.
        rig.Port.Dispose();
        var port = new WindowOskPort(rig.Surface, rig.Visibility, rig.Sink, rig.ForegroundSink, rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
        port.Show(ShowWeb(1));
        rig.RunWindowThread();

        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("a")));
        rig.Now += 5000;
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("a")));

        Assert.Contains(("netflix", "a"), rig.Sink.Typed);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskPointerApplied" && Equals(entry.Data!["event"], OskPointerKind.Hold));
    }

    private sealed class PresentThrowingSurface : IOskSurface
    {
        public bool Throw { get; set; }

        public long Hwnd => WindowOskPortTests.Hwnd;

        public void Reposition()
        {
        }

        public void Present(OskView view)
        {
            if (Throw)
            {
                throw new InvalidOperationException("boom");
            }
        }

        public string? LoadedFontFamily() => null;

        public string? LoadedBodyFontFamily() => null;

        public event global::System.Action<OskPointerEvent>? Pointer;

        public void Raise(OskPointerEvent pointer) => Pointer?.Invoke(pointer);
    }

    // ── "Usuń", "Spacja", "123" and the variants row (ticket 8.5) ─────────────

    /// <summary>From the first letter to "Usuń": two rows down land on z, then seven keys to the right (m is the sixth, "Usuń" the seventh).</summary>
    private static readonly ActionKind[] DeleteWalk = [ActionKind.Down, ActionKind.Down, .. Enumerable.Repeat(ActionKind.Right, 7)];

    private static void Deliver(Rig rig, long showId, params ActionKind[] keys)
    {
        foreach (var key in keys)
        {
            rig.Port.Deliver(Send(showId, Act(key)));
        }
    }

    [Fact]
    public void Ok_on_delete_calls_delete_backward_of_the_target_app_once_and_types_nothing()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1, "netflix"));
        Deliver(rig, 1, [.. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Equal(["netflix"], rig.Sink.Deleted);
        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Posted);
        var last = rig.Log.Entries.Last(entry => entry.Msg == "oskActionApplied");
        Assert.Equal(true, last.Data!["deleted"]);
        Assert.Equal(false, last.Data["typed"]);
    }

    [Fact]
    public void A_character_a_deletion_and_a_character_reach_the_sink_in_the_order_of_the_actions()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1, "netflix"));
        Deliver(rig, 1, ActionKind.Ok);
        Deliver(rig, 1, [.. DeleteWalk, ActionKind.Ok, ActionKind.Left, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Equal(["type:netflix", "delete:netflix", "type:netflix"], rig.Order.Where(entry => !entry.StartsWith("visibility", StringComparison.Ordinal)));
        Assert.Equal(["q", "m"], rig.Sink.Typed.Select(typed => typed.Text));
    }

    [Fact]
    public void Ok_on_delete_with_a_foreground_target_erases_through_the_foreground_sink_and_never_calls_the_web_sink()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        Deliver(rig, 1, [.. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Equal([0x1234L], rig.ForegroundSink.Erased);
        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.Sink.Deleted);
        Assert.Empty(rig.Sink.Typed);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
    }

    [Fact]
    public void Ok_on_delete_with_a_foreground_target_without_a_handle_has_no_sink_so_it_is_dropped_with_a_warn()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(1, new OskTarget(OskTargetKind.Foreground, null, null), 1));
        Deliver(rig, 1, [.. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Erased);
        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.Sink.Deleted);
        var dropped = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(["showId", "reason"], dropped.Data!.Keys);
        Assert.Equal("noSink", dropped.Data["reason"]);
    }

    [Fact]
    public void A_foreground_target_keeps_the_order_of_characters_and_deletions_and_logs_no_text()
    {
        var rig = new Rig();
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        Deliver(rig, 1, [ActionKind.Ok, .. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Equal(["ftype:1234", "ferase:1234"], rig.Order.Where(entry => entry.StartsWith('f')));
        Assert.All(rig.Log.Entries, entry => Assert.DoesNotContain("q", (entry.Data?.Values ?? []).OfType<string>().Where(value => value.Length == 1)));
    }

    // ── The window of a foreground target is the one that was shown (DW-250, ticket 10.9) ─────────────

    [Fact]
    public void A_foreground_target_whose_handle_keeps_its_owner_gets_the_character_and_the_deletion()
    {
        var rig = new Rig(hwnd => hwnd == 0x1234 ? 0x1000_0000_0042 : 0);
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        Deliver(rig, 1, [ActionKind.Ok, .. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Equal(["ftype:1234", "ferase:1234"], rig.Order.Where(entry => entry.StartsWith('f')));
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
    }

    [Fact]
    public void A_handle_that_now_names_a_window_of_another_owner_gets_no_character_and_no_deletion_and_a_warn_without_text()
    {
        var owner = 0x1000_0000_0042L;
        var rig = new Rig(_ => owner);
        rig.Port.Show(new ShowOsk(7, OskTarget.Foreground(0x1234), 7));
        rig.RunWindowThread();
        owner = 0x2000_0000_0043L;
        Deliver(rig, 7, [ActionKind.Ok, .. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.ForegroundSink.Erased);
        Assert.Empty(rig.Sink.Typed);
        var dropped = rig.Log.Entries.Where(entry => entry.Msg == "oskTextDropped").ToArray();
        Assert.Equal(2, dropped.Length);
        Assert.All(dropped, entry =>
        {
            Assert.Equal(LogLevel.Warn, entry.Level);
            Assert.Equal(["showId", "reason"], entry.Data!.Keys);
            Assert.Equal(7L, entry.Data["showId"]);
            Assert.Equal("targetChanged", entry.Data["reason"]);
        });

        // The first refusal closes the keyboard (ticket 11.7); the second one of the same show asks for nothing more.
        Assert.Equal([new OskCloseRequested(7, OskCloseKey.TargetLost)], rig.Posted);
    }

    [Fact]
    public void A_handle_whose_window_is_gone_after_the_show_counts_as_changed()
    {
        var owner = 0x1000_0000_0042L;
        var rig = new Rig(_ => owner);
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        rig.RunWindowThread();
        owner = 0;
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Equal("targetChanged", Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskTextDropped").Data!["reason"]);
    }

    [Fact]
    public void A_window_that_was_already_gone_at_the_show_drops_every_character_of_that_show()
    {
        var owner = 0L;
        var rig = new Rig(_ => owner);
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        rig.RunWindowThread();

        // Even when the handle names a window by the time of the click, it is not the window the person saw the keyboard for.
        owner = 0x1000_0000_0042L;
        Deliver(rig, 1, [ActionKind.Ok, .. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.ForegroundSink.Erased);
        Assert.Equal(2, rig.Log.Entries.Count(entry => entry.Msg == "oskTextDropped" && (string?)entry.Data!["reason"] == "targetChanged"));
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.TargetLost)], rig.Posted);
    }

    [Fact]
    public void A_lookup_that_throws_counts_as_changed_at_the_show_and_after_it()
    {
        var throwNow = false;
        var rig = new Rig(_ => throwNow ? throw new InvalidOperationException("lookup failed") : 0x1000_0000_0042L);
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        rig.RunWindowThread();
        throwNow = true;
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Equal("targetChanged", Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskTextDropped").Data!["reason"]);

        var throwing = new Rig(_ => throw new InvalidOperationException("lookup failed"));
        throwing.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        Deliver(throwing, 1, ActionKind.Ok);
        throwing.RunWindowThread();

        Assert.Empty(throwing.ForegroundSink.Typed);
        Assert.Equal("targetChanged", Assert.Single(throwing.Log.Entries, entry => entry.Msg == "oskTextDropped").Data!["reason"]);
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.TargetLost)], throwing.Posted);
    }

    [Fact]
    public void The_next_show_remembers_the_owner_of_its_own_window()
    {
        var owner = 0x1000_0000_0042L;
        var rig = new Rig(_ => owner);
        rig.Port.Show(new ShowOsk(1, OskTarget.Foreground(0x1234), 1));
        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();
        owner = 0x2000_0000_0043L;
        rig.Port.Show(new ShowOsk(2, OskTarget.Foreground(0x1234), 2));
        Deliver(rig, 2, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Equal([(0x1234L, "q")], rig.ForegroundSink.Typed);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.Empty(rig.Posted);
    }

    // ── The window of a foreground target is the one in front, and the first refusal closes the keyboard (DW-250, ticket 11.7) ─────────

    private const long OwnerA = 0x1000_0000_0042L;

    private static Rig ForegroundRig(Func<long, bool> isForeground, long showId = 1, Func<long, long>? owner = null)
    {
        var rig = new Rig(owner ?? (_ => OwnerA), isForeground);
        rig.Port.Show(new ShowOsk(100 + showId, OskTarget.Foreground(0x1234), showId));
        rig.RunWindowThread();
        return rig;
    }

    private static void AssertDropped(Rig rig, long showId, string reason, int count)
    {
        var dropped = rig.Log.Entries.Where(entry => entry.Msg == "oskTextDropped").ToArray();
        Assert.Equal(count, dropped.Length);
        Assert.All(dropped, entry =>
        {
            Assert.Equal(LogLevel.Warn, entry.Level);
            Assert.Equal(["showId", "reason"], entry.Data!.Keys);
            Assert.Equal(showId, entry.Data["showId"]);
            Assert.Equal(reason, entry.Data["reason"]);
        });
    }

    [Fact]
    public void A_target_in_front_gets_the_character_and_the_deletion_with_no_warn_and_no_close_request()
    {
        var rig = ForegroundRig(hwnd => hwnd == 0x1234);
        Deliver(rig, 1, [ActionKind.Ok, .. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Equal(["ftype:1234", "ferase:1234"], rig.Order.Where(entry => entry.StartsWith('f')));
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.Empty(rig.Posted);
    }

    [Fact]
    public void Another_window_in_front_gets_nothing_calls_no_sink_warns_without_text_and_asks_to_close_once_per_show()
    {
        var rig = ForegroundRig(_ => false, showId: 5);
        Deliver(rig, 5, [ActionKind.Ok, ActionKind.Ok, .. DeleteWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.ForegroundSink.Erased);
        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Sink.Deleted);
        Assert.DoesNotContain(rig.Order, entry => entry.StartsWith('f'));
        AssertDropped(rig, 5, "targetNotForeground", count: 3);
        Assert.Equal([new OskCloseRequested(5, OskCloseKey.TargetLost)], rig.Posted);
    }

    [Fact]
    public void A_changed_owner_is_judged_before_the_front_window_and_never_asks_for_it()
    {
        var owner = OwnerA;
        var asked = 0;
        var rig = ForegroundRig(
            _ =>
            {
                asked++;
                return false;
            },
            owner: _ => owner);
        owner = 0x2000_0000_0043L;
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Equal(0, asked);
        AssertDropped(rig, 1, "targetChanged", count: 1);
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.TargetLost)], rig.Posted);
    }

    [Fact]
    public void A_check_of_the_front_window_that_throws_counts_as_another_window_and_does_not_leave_the_port()
    {
        var rig = ForegroundRig(_ => throw new InvalidOperationException("lookup failed"));
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Empty(rig.ForegroundSink.Typed);
        AssertDropped(rig, 1, "targetNotForeground", count: 1);
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.TargetLost)], rig.Posted);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskCommandFailed");
    }

    [Fact]
    public void A_new_show_after_a_refusal_may_ask_to_close_again_and_a_foreground_that_came_back_types_again()
    {
        var front = false;
        var rig = ForegroundRig(_ => front, showId: 1);
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.TargetLost)], rig.Posted);

        rig.Port.Hide(new HideOsk(300, 1));
        rig.Port.Show(new ShowOsk(102, OskTarget.Foreground(0x1234), 2));
        Deliver(rig, 2, ActionKind.Ok);
        rig.RunWindowThread();
        Assert.Equal([new OskCloseRequested(1, OskCloseKey.TargetLost), new OskCloseRequested(2, OskCloseKey.TargetLost)], rig.Posted);

        front = true;
        Deliver(rig, 2, ActionKind.Ok);
        rig.RunWindowThread();
        Assert.Equal([(0x1234L, "q")], rig.ForegroundSink.Typed);
        Assert.Equal(2, rig.Posted.Count);
    }

    [Fact]
    public void A_character_after_the_hide_is_dropped_as_closed_and_asks_for_nothing()
    {
        var rig = ForegroundRig(_ => false);
        rig.Port.Hide(new HideOsk(300, 1));
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.Empty(rig.Posted);
    }

    [Fact]
    public void Web_none_and_a_foreground_without_a_handle_never_ask_whether_a_window_is_in_front()
    {
        var asked = 0;
        Func<long, bool> front = _ =>
        {
            asked++;
            return false;
        };

        var web = new Rig(_ => OwnerA, front);
        web.Port.Show(ShowWeb(1, "netflix"));
        Deliver(web, 1, ActionKind.Ok);
        web.RunWindowThread();
        Assert.Equal(["q"], web.Sink.Typed.Select(typed => typed.Text));

        var none = new Rig(_ => OwnerA, front);
        none.Port.Show(new ShowOsk(101, OskTarget.None, 1));
        Deliver(none, 1, ActionKind.Ok);
        none.RunWindowThread();

        var noSink = new Rig(_ => OwnerA, front);
        noSink.Port.Show(new ShowOsk(101, new OskTarget(OskTargetKind.Foreground, null, null), 1));
        Deliver(noSink, 1, ActionKind.Ok);
        noSink.RunWindowThread();

        Assert.Equal(0, asked);
        Assert.Empty(web.Posted);
        Assert.Empty(none.Posted);
        Assert.Empty(noSink.Posted);
        AssertDropped(noSink, 1, "noSink", count: 1);
        Assert.DoesNotContain(web.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.DoesNotContain(none.Log.Entries, entry => entry.Msg == "oskTextDropped");
        Assert.Empty(none.ForegroundSink.Typed);
        Assert.Empty(none.Sink.Typed);
    }

    [Fact]
    public void A_click_and_a_held_delete_go_through_the_same_gate_as_an_action()
    {
        var rig = ForegroundRig(_ => false, showId: 3);
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, Letter("k")));
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, Letter("k")));
        var delete = Special(OskKeyKind.Delete);
        rig.Surface.Raise(Mouse(OskPointerKind.Down, 100, delete));
        rig.Now += LongPressMs;
        rig.Timer.Fire();
        rig.Now += RepeatIntervalMs;
        rig.Timer.Fire();
        rig.Surface.Raise(Mouse(OskPointerKind.Up, 100, delete));

        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.ForegroundSink.Erased);
        AssertDropped(rig, 3, "targetNotForeground", count: 3);
        Assert.Equal([new OskCloseRequested(3, OskCloseKey.TargetLost)], rig.Posted);
    }

    [Fact]
    public void A_web_target_never_asks_for_the_owner_of_a_window()
    {
        var asked = 0;
        var rig = new Rig(_ =>
        {
            asked++;
            return 1;
        });
        rig.Port.Show(ShowWeb(1, "netflix"));
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Equal(0, asked);
        Assert.Equal(["q"], rig.Sink.Typed.Select(typed => typed.Text));
    }

    [Fact]
    public void An_action_of_another_show_id_a_stale_one_and_one_after_hide_do_not_delete()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(2));
        Deliver(rig, 2, DeleteWalk);
        rig.RunWindowThread();

        // The last key of the walk puts the focus on "Usuń"; only the OK is judged here.
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();
        rig.Now = 10_000 + ActionAge.MaxMs + 1;
        rig.Port.Deliver(Send(2, Act(ActionKind.Ok, ts: 10_000)));
        rig.RunWindowThread();
        rig.Now = 10_000;
        rig.Port.Hide(new HideOsk(300, 2));
        rig.Port.Deliver(Send(2, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Empty(rig.Sink.Deleted);
        Assert.Equal(
            [OskDropReasons.StaleShowId, OskDropReasons.Stale, OskDropReasons.Closed],
            rig.Log.Entries.Where(entry => entry.Msg == "oskActionDropped").Select(entry => (string)entry.Data!["reason"]!));
    }

    [Fact]
    public void Ok_on_space_types_one_space_through_the_text_sink()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1, "netflix"));
        Deliver(rig, 1, ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Right, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Equal([("netflix", " ")], rig.Sink.Typed);
        Assert.Empty(rig.Sink.Deleted);
    }

    [Fact]
    public void Ok_on_the_layer_key_redraws_without_typing_and_a_symbol_is_typed_as_a_character()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1, "netflix"));
        Deliver(rig, 1, ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Equal("present:layer", rig.Surface.Calls[^1]);
        Assert.Empty(rig.Sink.Typed);

        Deliver(rig, 1, ActionKind.Up, ActionKind.Up, ActionKind.Up, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Equal([("netflix", "1")], rig.Sink.Typed);
    }

    [Fact]
    public void Long_ok_opens_the_variants_row_without_typing_ok_types_the_variant_and_back_closes_the_row_without_a_close_request()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(7, "netflix"));
        rig.Port.Deliver(Send(7, Act(ActionKind.Down)));
        rig.Port.Deliver(Send(7, Act(ActionKind.Ok, ActionPhase.Long)));
        rig.RunWindowThread();

        Assert.Empty(rig.Sink.Typed);
        Assert.Equal("present:ą", rig.Surface.Calls[^1]);
        Assert.Empty(rig.Posted);

        // Back with the row open: the row closes, the focus is on a again, and nothing is typed or asked to close.
        rig.Port.Deliver(Send(7, Act(ActionKind.Back)));
        rig.RunWindowThread();
        Assert.Equal("present:a", rig.Surface.Calls[^1]);
        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Sink.Typed);

        rig.Port.Deliver(Send(7, Act(ActionKind.Ok, ActionPhase.Long)));
        rig.Port.Deliver(Send(7, Act(ActionKind.Ok)));
        rig.RunWindowThread();
        Assert.Equal([("netflix", "ą")], rig.Sink.Typed);
        Assert.Equal("present:a", rig.Surface.Calls[^1]);

        // Now there is no row, so Back asks to close the keyboard.
        rig.Port.Deliver(Send(7, Act(ActionKind.Back)));
        rig.RunWindowThread();
        Assert.Equal([new OskCloseRequested(7, OskCloseKey.Back)], rig.Posted);
    }

    [Fact]
    public void No_log_entry_holds_a_variant_a_space_or_the_word_of_a_deletion()
    {
        var rig = new Rig();
        rig.Port.Show(ShowWeb(1, "netflix"));
        rig.Port.Deliver(Send(1, Act(ActionKind.Down)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok, ActionPhase.Long)));
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Equal([("netflix", "ą")], rig.Sink.Typed);
        Assert.All(
            rig.Log.Entries,
            entry => Assert.All(
                entry.Data?.Values ?? [],
                value => Assert.False(value is string text && (text.Contains('ą', StringComparison.Ordinal) || text == "a"))));
    }

    // ── Failure ──────────────────────────────────────────────────────────────

    [Fact]
    public void A_throwing_sink_costs_only_its_own_command()
    {
        var rig = new Rig();
        var port = new WindowOskPort(rig.Surface, rig.Visibility, new ThrowingSink(), rig.ForegroundSink, rig.Posted.Add, () => rig.Now, work => rig.Scheduled.Enqueue(work), rig.Log);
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
        var port = new WindowOskPort(rig.Surface, rig.Visibility, rig.Sink, rig.ForegroundSink, rig.Posted.Add, () => rig.Now, _ => throw new InvalidOperationException("dispatcher shut down"), rig.Log);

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

    // ── The keyboard without a field (ticket 8.25, AD-8 "Klawiatura bez pola", AD-9 "Wskazówka bez pola") ──

    private static ShowOsk ShowNone(long showId = 1) => new(100 + showId, OskTarget.None, showId);

    private static SetOskTarget SetWeb(long showId = 1, string appId = "netflix", long cmdId = 400) => new(cmdId, showId, OskTarget.Web(appId));

    [Fact]
    public void Show_without_a_target_draws_the_panel_with_the_hint_and_a_show_with_a_target_without_it()
    {
        var rig = new Rig();

        rig.Port.Show(ShowNone(1));
        rig.RunWindowThread();
        rig.Port.Hide(new HideOsk(300, 1));
        rig.Port.Show(ShowWeb(2));
        rig.RunWindowThread();

        Assert.Equal([true, false], rig.Surface.Views.Select(view => view.Hint));
        Assert.Equal([(true, Hwnd, 1L), (true, Hwnd, 2L)], rig.Visibility.Requests.Where(request => request.Show));
    }

    [Fact]
    public void Characters_of_a_keyboard_without_a_target_reach_no_sink_and_leave_no_warning_but_the_panel_answers()
    {
        var rig = new Rig();
        rig.Port.Show(ShowNone(1));

        // A letter, Spacja (three keys right of the "123" key on the last row is "Spacja"), "Usuń" and a move: every one of them is applied by the panel.
        Deliver(rig, 1, ActionKind.Ok);
        Deliver(rig, 1, [.. DeleteWalk, ActionKind.Ok]);
        Deliver(rig, 1, ActionKind.Left, ActionKind.Ok);
        rig.RunWindowThread();

        Assert.Empty(rig.Sink.Typed);
        Assert.Empty(rig.Sink.Deleted);
        Assert.Empty(rig.ForegroundSink.Typed);
        Assert.Empty(rig.ForegroundSink.Erased);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Level >= LogLevel.Warn);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg is "oskTextDropped" or "oskCommandFailed");
        Assert.True(rig.Log.Entries.Count(entry => entry.Msg == "oskActionApplied") >= 3);
        Assert.Empty(rig.Posted);
    }

    [Fact]
    public void A_click_on_a_key_of_a_keyboard_without_a_target_is_applied_and_reaches_no_sink()
    {
        var rig = new Rig();
        rig.Port.Show(ShowNone(1));
        rig.RunWindowThread();
        var q = OskPanelModel.Rows[0][0];

        rig.Surface.Raise(new OskPointerEvent(OskPointerKind.Move, 10, 10, q, true));
        rig.Surface.Raise(new OskPointerEvent(OskPointerKind.Move, 12, 10, q, true));
        rig.Surface.Raise(new OskPointerEvent(OskPointerKind.Down, 12, 10, q, true));
        rig.Surface.Raise(new OskPointerEvent(OskPointerKind.Up, 12, 10, q, false));

        Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskPointerApplied");
        Assert.Empty(rig.Sink.Typed);
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Level >= LogLevel.Warn);
    }

    [Fact]
    public void Done_on_a_keyboard_without_a_target_still_asks_to_close()
    {
        var rig = new Rig();
        rig.Port.Show(ShowNone(1));

        Deliver(rig, 1, [.. DoneWalk, ActionKind.Ok]);
        rig.RunWindowThread();

        Assert.Equal([new OskCloseRequested(1, OskCloseKey.Done)], rig.Posted);
    }

    [Fact]
    public void Set_target_gives_the_open_show_a_web_target_without_a_reset_and_takes_the_hint_off()
    {
        var rig = new Rig();
        rig.Port.Show(ShowNone(1));
        Deliver(rig, 1, ActionKind.Right, ActionKind.Right);
        rig.RunWindowThread();
        rig.Surface.Calls.Clear();
        rig.Surface.Views.Clear();

        rig.Port.SetTarget(SetWeb());
        rig.RunWindowThread();

        // The window is drawn again with no hint and the focus is still on "e" (two keys right of "q"); nothing is shown or hidden again.
        var view = Assert.Single(rig.Surface.Views);
        Assert.False(view.Hint);
        Assert.Equal("e", view.Focus.Text);
        Assert.Equal(["present:e"], rig.Surface.Calls);
        Assert.Equal([(true, Hwnd, 1L)], rig.Visibility.Requests);
        Deliver(rig, 1, ActionKind.Ok);
        rig.RunWindowThread();
        Assert.Equal([("netflix", "e")], rig.Sink.Typed);
    }

    [Fact]
    public void Set_target_keeps_the_order_of_the_queue_so_an_action_sent_before_it_still_has_no_target()
    {
        var rig = new Rig();
        rig.Port.Show(ShowNone(1));
        rig.RunWindowThread();

        // One drain: the letter of the Action before the target goes nowhere, the one after it reaches the page.
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.Port.SetTarget(SetWeb());
        rig.Port.Deliver(Send(1, Act(ActionKind.Ok)));
        rig.RunWindowThread();

        Assert.Equal([("netflix", "q")], rig.Sink.Typed);
        Assert.Equal(["visibility:show:1", "type:netflix"], rig.Order);
    }

    [Fact]
    public void Set_target_of_a_stale_or_closed_show_is_dropped_with_an_entry_and_changes_nothing()
    {
        var rig = new Rig();
        rig.Port.Show(ShowNone(2));
        rig.RunWindowThread();
        rig.Surface.Views.Clear();

        rig.Port.SetTarget(SetWeb(showId: 1));
        rig.RunWindowThread();

        var stale = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskActionDropped");
        Assert.Equal(1L, stale.Data!["showId"]);
        Assert.Equal(OskDropReasons.StaleShowId, stale.Data["reason"]);
        Assert.Empty(rig.Surface.Views);
        Deliver(rig, 2, ActionKind.Ok);
        rig.RunWindowThread();
        Assert.Empty(rig.Sink.Typed);

        rig.Port.Hide(new HideOsk(301, 2));
        rig.Port.SetTarget(SetWeb(showId: 2));
        rig.RunWindowThread();
        Assert.Equal(2, rig.Log.Entries.Count(entry => entry.Msg == "oskActionDropped"));
        Assert.Equal(OskDropReasons.Closed, rig.Log.Entries.Last(entry => entry.Msg == "oskActionDropped").Data!["reason"]);
        Assert.Empty(rig.Surface.Views);
    }

    [Fact]
    public void Set_target_before_the_window_thread_took_a_hide_of_its_show_is_dropped_as_closed()
    {
        var rig = new Rig();
        rig.Port.Show(ShowNone(1));
        rig.Port.SetTarget(SetWeb());
        rig.Port.Hide(new HideOsk(300, 1));

        rig.RunWindowThread();

        Assert.Equal(OskDropReasons.Closed, Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskActionDropped").Data!["reason"]);
        Assert.Empty(rig.Surface.Views);
    }

    [Fact]
    public void Font_entry_logs_the_family_of_the_hint_too()
    {
        var rig = new Rig();
        rig.Surface.BodyFont = "Segoe UI";

        rig.Port.Show(ShowNone(1));
        rig.RunWindowThread();

        var font = Assert.Single(rig.Log.Entries, entry => entry.Msg == "oskFont");
        Assert.Equal("Roboto Flex", font.Data!["loaded"]);
        Assert.Equal("Segoe UI", font.Data["loadedBody"]);
    }

    private sealed class ThrowingSink : IWebTextSink
    {
        public void InsertText(string appId, string text) => throw new InvalidOperationException("boom");

        public void DeleteBackward(string appId) => throw new InvalidOperationException("boom");
    }
}
