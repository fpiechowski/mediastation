using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Tests;

/// <summary>
/// The sequence of one <c>WH_MOUSE_LL</c> event (<c>PointerInput.Process</c>, DW-244) over the seams of the constructor, without a hook: the system
/// clip is read before the clip is recomputed (the landing point of DW-220), the routing row is read once per event, and a foreign foreground releases the
/// clip without swallowing the event. The default seams run every Win32 call in the per-monitor DPI context (<see cref="PerMonitorDpiScope"/>, covered by
/// its own tests); a scale other than 96 cannot be injected into them from here, so that part stays with the live check.
/// </summary>
public class PointerInputTests
{
    private static readonly ScreenRectangle Window = new(0, 0, 100, 100);

    private static readonly ScreenRectangle Screen = new(0, 0, 3840, 2160);

    private sealed class Rig
    {
        /// <summary>The clock of the restore deferral (milliseconds), advanced by the test.</summary>
        public long Now { get; set; }

        public Rig(InputMode mode = InputMode.Osk, long? clipHwnd = 0x1234, global::System.Func<long, int, int, bool?>? hitWindow = null, bool realHitWindow = false, bool deferring = false)
        {
            Routing.Apply(new SetInputRouting(1, mode, null, PointerPolicy.Allowed, 1, clipHwnd));
            Pointer = new PointerInput(
                new InputClock(),
                Routing,
                (operation, code) => Reports.Add((operation, code)),
                foreground: null,
                measure: handle =>
                {
                    Order.Add($"measure:{handle:X}");
                    return new ClipWindowState(Window, Visible: true, Minimized: false, OnMonitor: true);
                },
                readSystemClip: () =>
                {
                    Order.Add("readClip");
                    OnReadClip?.Invoke();
                    return SystemClip;
                },
                apply: rectangle =>
                {
                    Order.Add(rectangle is null ? "apply:release" : "apply:clip");
                    SystemClip = rectangle ?? Screen;
                    return true;
                },
                isManaged: () => Managed,
                // The cursor seams are stubbed for every Rig: the default ones would move the real cursor of the machine.
                readCursor: () =>
                {
                    Order.Add("readCursor");
                    return Cursor;
                },
                moveCursor: point =>
                {
                    Order.Add($"moveCursor:{point.X},{point.Y}");
                    Cursor = point;
                    return true;
                },
                // Outside the window (0,0)-(100,100): a park point inside the keyboard does not move the cursor.
                parkPointOf: _ => new ScreenPoint(150, 2),
                requestSync: deferring
                    ? () =>
                    {
                        Order.Add("requestSync");
                        return true;
                    }
                    : null,
                nowMs: () => Now,
                // The default seam runs Win32 on the handle; a fixed small handle may name a live window of the machine, so the Rig stubs it unless asked.
                hitWindow: realHitWindow ? null : hitWindow ?? ((_, _, _) => null));
        }

        public InputRoutingState Routing { get; } = new();

        public PointerInput Pointer { get; }

        public List<string> Order { get; } = [];

        public List<(string Operation, int? Code)> Reports { get; } = [];

        public ScreenRectangle? SystemClip { get; set; } = Screen;

        public bool Managed { get; set; } = true;

        /// <summary>The cursor the stubbed <c>GetCursorPos</c> reports; <c>(50,50)</c> is inside <see cref="Window"/>.</summary>
        public ScreenPoint? Cursor { get; set; } = new ScreenPoint(50, 50);

        public global::System.Action? OnReadClip { get; set; }

        public PointerStroke? Click(int x, int y, uint message = PInvoke.WM_LBUTTONDOWN) =>
            Pointer.Process(message, x, y, mouseData: 0, flags: 0, time: 1000, extraInfo: 0);
    }

    private static InputPolicy PolicyOver(InputRoutingState routing) =>
        new(new InputConfig([], []), new FakeTimeProvider(new DateTimeOffset(2026, 11, 14, 12, 0, 0, TimeSpan.Zero)), routing);

    [Fact]
    public void A_click_outside_the_window_after_another_process_dropped_the_clip_reads_the_system_clip_before_the_clip_is_recomputed_and_is_swallowed()
    {
        var rig = new Rig();

        var stroke = rig.Click(500, 500);

        Assert.NotNull(stroke);

        // The system clip is read first (the landing point), then the clip is measured and applied; the gate reads the clip once more to see what the system kept.
        Assert.Equal(["readClip", "measure:1234", "apply:clip"], rig.Order.Take(3));

        // The landing is clipped to the clip the system held before this event (the whole screen), not to the window the recomputation then applied.
        Assert.Equal((500, 500), (stroke.LandX, stroke.LandY));
        Assert.Equal(Window, rig.Pointer.Clip);
        var decision = PolicyOver(rig.Routing).OnPointer(stroke, rig.Pointer.Clip);
        Assert.True(decision.Swallow);
    }

    [Fact]
    public void A_row_that_leaves_osk_over_a_blocked_pointer_releases_the_clip_and_then_moves_the_cursor_out_of_the_window()
    {
        var rig = new Rig();
        rig.Pointer.SyncClip();
        rig.Order.Clear();

        // Ticket 8.15: the keyboard closes over a web page; the next event of the Input thread sees the new row.
        rig.Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
        rig.Pointer.SyncClip();

        Assert.Equal(["readClip", "apply:release", "readCursor", "moveCursor:150,2"], rig.Order);
        Assert.Equal(new ScreenPoint(150, 2), rig.Cursor);
        Assert.Null(rig.Pointer.Clip);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_park_that_falls_on_a_mouse_move_is_not_made_inside_the_hook_and_runs_on_the_requested_sync()
    {
        // The event the hook passes on is applied after the callback and would put the cursor back at its point over the card (review of 8.15).
        var rig = new Rig(deferring: true);
        rig.Pointer.SyncClip();
        rig.Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
        rig.Order.Clear();

        Assert.NotNull(rig.Pointer.Process(PInvoke.WM_MOUSEMOVE, 51, 51, 0, 0, 1000, 0));

        Assert.Equal(["apply:release", "requestSync"], rig.Order.Where(entry => entry != "readClip"));
        Assert.Equal(new ScreenPoint(50, 50), rig.Cursor);

        rig.Order.Clear();
        rig.Cursor = new ScreenPoint(51, 51);
        rig.Pointer.SyncClip();

        Assert.Equal(["readCursor", "moveCursor:150,2"], rig.Order.Where(entry => entry != "readClip"));
        Assert.Equal(new ScreenPoint(150, 2), rig.Cursor);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_restore_that_falls_on_a_mouse_move_waits_for_the_requested_sync_and_comes_before_the_clip()
    {
        var rig = new Rig(deferring: true);
        rig.Pointer.SyncClip();
        rig.Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
        rig.Pointer.SyncClip();
        Assert.Equal(new ScreenPoint(150, 2), rig.Cursor);

        rig.Routing.Apply(new SetInputRouting(3, InputMode.Osk, null, PointerPolicy.Allowed, 3, 0x1234));
        rig.Order.Clear();
        rig.Pointer.Process(PInvoke.WM_MOUSEMOVE, 150, 2, 0, 0, 1000, 0);

        Assert.DoesNotContain("apply:clip", rig.Order);
        Assert.DoesNotContain(rig.Order, entry => entry.StartsWith("moveCursor", StringComparison.Ordinal));
        Assert.Contains("requestSync", rig.Order);
        Assert.Null(rig.Pointer.Clip);

        rig.Order.Clear();
        rig.Pointer.SyncClip();

        Assert.Equal(["measure:1234", "readCursor", "moveCursor:50,50", "apply:clip"], rig.Order.Where(entry => entry != "readClip"));
        Assert.Equal(new ScreenPoint(50, 50), rig.Cursor);
        Assert.Equal(Window, rig.Pointer.Clip);
    }

    /// <summary>A rig with the keyboard closed over a blocked web page (the cursor parked at (150,2), it came from (50,50)) and the osk row back, the restore deferred.</summary>
    private static Rig ReopenedAfterPark()
    {
        var rig = new Rig(deferring: true);
        rig.Pointer.SyncClip();
        rig.Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
        rig.Pointer.SyncClip();
        Assert.Equal(new ScreenPoint(150, 2), rig.Cursor);

        rig.Routing.Apply(new SetInputRouting(3, InputMode.Osk, null, PointerPolicy.Allowed, 3, 0x1234));
        rig.Order.Clear();
        return rig;
    }

    [Fact]
    public void A_press_at_the_park_point_after_the_reopen_is_swallowed_with_its_release_and_the_cursor_comes_back_on_the_sync()
    {
        // Ticket 8.20 (R5, R6): the first event of the reopened keyboard waits for the restore, so the clip is still empty in the hook; the press must not
        // reach the page under the closed keyboard (it would take the focus from the field and the keyboard would close again).
        var rig = ReopenedAfterPark();
        var policy = PolicyOver(rig.Routing);

        var down = rig.Click(150, 2);
        Assert.NotNull(down);
        Assert.True(policy.OnPointer(down, rig.Pointer.ClickClip).Swallow);

        var up = rig.Click(150, 2, PInvoke.WM_LBUTTONUP);
        Assert.NotNull(up);
        Assert.True(policy.OnPointer(up, rig.Pointer.ClickClip).Swallow);

        // Nothing moved the cursor or clipped it inside the hook; the sync was asked for once.
        Assert.DoesNotContain(rig.Order, entry => entry.StartsWith("moveCursor", StringComparison.Ordinal));
        Assert.DoesNotContain("apply:clip", rig.Order);
        Assert.Single(rig.Order, "requestSync");
        Assert.Null(rig.Pointer.Clip);
        Assert.Equal(Window, rig.Pointer.ClickClip);

        rig.Order.Clear();
        rig.Pointer.SyncClip();

        Assert.Equal(["measure:1234", "readCursor", "moveCursor:50,50", "apply:clip"], rig.Order.Where(entry => entry != "readClip"));
        Assert.Equal(Window, rig.Pointer.Clip);
        Assert.Equal(new ScreenPoint(50, 50), rig.Cursor);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_move_into_the_window_after_the_reopen_clips_at_once_and_the_press_that_follows_passes()
    {
        var rig = ReopenedAfterPark();
        var policy = PolicyOver(rig.Routing);

        // The cursor the hook reads is the one before the event; the event's own point is what shows that the user moved it.
        Assert.NotNull(rig.Pointer.Process(PInvoke.WM_MOUSEMOVE, 50, 50, 0, 0, 1000, 0));

        Assert.DoesNotContain("requestSync", rig.Order);
        Assert.DoesNotContain(rig.Order, entry => entry.StartsWith("moveCursor", StringComparison.Ordinal));
        Assert.Equal(Window, rig.Pointer.Clip);

        var down = rig.Click(50, 50);
        Assert.NotNull(down);
        Assert.False(policy.OnPointer(down, rig.Pointer.ClickClip).Swallow);
    }

    [Fact]
    public void A_deferral_that_the_timer_does_not_end_gives_way_to_the_clip_after_100_ms_without_a_move_in_the_hook()
    {
        var rig = ReopenedAfterPark();
        var policy = PolicyOver(rig.Routing);
        rig.Now = 10_000;
        Assert.NotNull(rig.Click(150, 2));
        Assert.Null(rig.Pointer.Clip);

        rig.Now = 10_100;
        var down = rig.Click(150, 2);

        Assert.NotNull(down);
        Assert.Equal(Window, rig.Pointer.Clip);
        Assert.DoesNotContain(rig.Order, entry => entry.StartsWith("moveCursor", StringComparison.Ordinal));
        Assert.True(policy.OnPointer(down, rig.Pointer.ClickClip).Swallow);
    }

    [Fact]
    public void The_hub_hands_the_click_gate_rectangle_not_the_clip_to_the_policy()
    {
        // The hub is not under test, and every test above passes ClickClip by hand: a hub that went back to Clip would reopen the bug of ticket 8.20 with
        // all of them green. A check of the source text, like the one of the composition root.
        var directory = new global::System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !global::System.IO.File.Exists(global::System.IO.Path.Combine(directory.FullName, "MediaStation.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var hub = global::System.IO.File.ReadAllText(global::System.IO.Path.Combine(directory.FullName, "src", "MediaStation.App", "Platform", "Input", "InputHub.cs"));

        Assert.Contains("_target.OnPointer(pointer, _pointer.ClickClip)", hub, StringComparison.Ordinal);
        Assert.DoesNotContain("_target.OnPointer(pointer, _pointer.Clip)", hub, StringComparison.Ordinal);
    }

    [Fact]
    public void A_row_that_leaves_osk_over_an_allowed_pointer_does_not_move_the_cursor()
    {
        var rig = new Rig();
        rig.Pointer.SyncClip();
        rig.Order.Clear();

        rig.Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Native, PointerPolicy.Allowed, 2, null));
        rig.Pointer.SyncClip();

        Assert.DoesNotContain(rig.Order, entry => entry.StartsWith("moveCursor", StringComparison.Ordinal));
        Assert.Equal(new ScreenPoint(50, 50), rig.Cursor);
    }

    [Fact]
    public void A_cursor_that_cannot_be_read_is_left_alone_without_a_report()
    {
        var rig = new Rig { Cursor = null };
        rig.Pointer.SyncClip();

        rig.Routing.Apply(new SetInputRouting(2, InputMode.Shell, null, PointerPolicy.Blocked, 2, null));
        rig.Pointer.SyncClip();

        Assert.DoesNotContain(rig.Order, entry => entry.StartsWith("moveCursor", StringComparison.Ordinal));
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_click_inside_the_window_is_not_swallowed()
    {
        var rig = new Rig();

        var stroke = rig.Click(50, 50);

        Assert.False(PolicyOver(rig.Routing).OnPointer(stroke!, rig.Pointer.Clip).Swallow);
    }

    [Fact]
    public void The_routing_row_is_read_once_per_event_so_a_row_that_changes_during_the_event_does_not_split_the_stroke_and_the_clip()
    {
        var rig = new Rig();
        rig.OnReadClip = () => rig.Routing.Apply(new SetInputRouting(2, InputMode.Shell, null, PointerPolicy.Blocked, 2, null));

        var stroke = rig.Click(500, 500);

        // The stroke was built for the osk row, so the clip follows that row: a second read would have seen shell and released the clip.
        Assert.NotNull(stroke);
        Assert.Equal(Window, rig.Pointer.Clip);
        Assert.Equal(["readClip", "measure:1234", "apply:clip"], rig.Order.Take(3));

        // The next event reads the new row and releases it.
        rig.Order.Clear();
        rig.OnReadClip = null;
        rig.Click(500, 500);
        Assert.Null(rig.Pointer.Clip);
        Assert.Contains("apply:release", rig.Order);
        Assert.DoesNotContain("apply:clip", rig.Order);
    }

    [Fact]
    public void A_foreign_foreground_releases_the_clip_and_the_event_is_not_swallowed()
    {
        var rig = new Rig();
        rig.Click(50, 50);
        Assert.Equal(Window, rig.Pointer.Clip);

        rig.Managed = false;
        var stroke = rig.Click(500, 500);

        Assert.NotNull(stroke);
        Assert.Null(rig.Pointer.Clip);
        Assert.Equal("apply:release", rig.Order[^1]);
        Assert.False(PolicyOver(rig.Routing).OnPointer(stroke, rig.Pointer.Clip).Swallow);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_message_outside_the_hook_set_gives_no_stroke_and_touches_no_seam()
    {
        var rig = new Rig();

        var stroke = rig.Pointer.Process(0x000F, 10, 10, 0, 0, 1000, 0);

        Assert.Null(stroke);
        Assert.Empty(rig.Order);
        Assert.Null(rig.Pointer.Clip);
    }

    [Fact]
    public void The_scalar_fields_map_to_the_stroke()
    {
        var rig = new Rig(InputMode.Shell, clipHwnd: null);

        var xButton = rig.Pointer.Process(PInvoke.WM_XBUTTONUP, 7, 8, mouseData: 2u << 16, flags: PInvoke.LLMHF_INJECTED, time: 1234, extraInfo: 99);
        var wheel = rig.Pointer.Process(PInvoke.WM_MOUSEWHEEL, 7, 8, mouseData: unchecked((uint)(-120 << 16)), flags: 0, time: 1235, extraInfo: 0);

        Assert.Equal(new PointerStroke(PointerMessage.ButtonUp, PointerButton.XButton2, 7, 8, 0, true, 1234, 99), xButton);
        Assert.Equal(new PointerStroke(PointerMessage.Wheel, PointerButton.None, 7, 8, -120, false, 1235), wheel);
    }

    [Fact]
    public void Every_field_of_the_hook_struct_maps_to_its_own_place_in_the_stroke()
    {
        // A distinct value in every field, so swapping any two of them in the mapping (x/y, mouseData/flags/time) changes the stroke.
        var rig = new Rig(InputMode.Shell, clipHwnd: null);
        var xButton = new MSLLHOOKSTRUCT { pt = new(7, 8), mouseData = 2u << 16, flags = PInvoke.LLMHF_INJECTED, time = 1234, dwExtraInfo = 99 };
        var wheel = new MSLLHOOKSTRUCT { pt = new(9, 11), mouseData = unchecked((uint)(-120 << 16)), flags = 0, time = 1235, dwExtraInfo = 5 };
        var xButton1 = new MSLLHOOKSTRUCT { pt = new(13, 17), mouseData = 1u << 16, flags = 0, time = 1236, dwExtraInfo = 0 };

        Assert.Equal(new PointerStroke(PointerMessage.ButtonUp, PointerButton.XButton2, 7, 8, 0, true, 1234, 99), rig.Pointer.Process(PInvoke.WM_XBUTTONUP, in xButton));
        Assert.Equal(new PointerStroke(PointerMessage.Wheel, PointerButton.None, 9, 11, -120, false, 1235, 5), rig.Pointer.Process(PInvoke.WM_MOUSEWHEEL, in wheel));
        Assert.Equal(new PointerStroke(PointerMessage.ButtonDown, PointerButton.XButton1, 13, 17, 0, false, 1236), rig.Pointer.Process(PInvoke.WM_XBUTTONDOWN, in xButton1));
    }

    [Fact]
    public void The_press_asks_the_window_after_the_system_clip_is_read_with_the_landing_point_and_the_answer_swallows_a_corner()
    {
        Rig? rig = null;
        var asked = new List<(long Handle, int X, int Y)>();
        rig = new Rig(hitWindow: (handle, x, y) =>
        {
            rig!.Order.Add("hitWindow");
            asked.Add((handle, x, y));
            return false;
        });

        // The point is inside the window rectangle (0,0)-(100,100) the clip is measured from, in a corner the window shape cuts off.
        var stroke = rig.Click(99, 0);

        Assert.NotNull(stroke);
        Assert.Equal(["readClip", "hitWindow", "measure:1234", "apply:clip"], rig.Order.Take(4));
        Assert.Equal([(0x1234L, 99, 0)], asked);
        Assert.False(stroke.LandsOnWindow);
        Assert.True(PolicyOver(rig.Routing).OnPointer(stroke, rig.Pointer.Clip).Swallow);
    }

    [Fact]
    public void The_window_is_asked_about_the_landing_point_of_a_press_whose_raw_point_is_outside_the_system_clip()
    {
        var asked = new List<(int X, int Y)>();
        var rig = new Rig(hitWindow: (_, x, y) =>
        {
            asked.Add((x, y));
            return true;
        });
        rig.SystemClip = Window;

        rig.Click(500, 500);

        Assert.Equal([(99, 99)], asked);
    }

    [Fact]
    public void A_release_a_move_and_a_wheel_do_not_ask_the_window()
    {
        var asked = 0;
        var rig = new Rig(hitWindow: (_, _, _) =>
        {
            asked++;
            return false;
        });

        rig.Click(99, 0, PInvoke.WM_LBUTTONUP);
        rig.Pointer.Process(PInvoke.WM_MOUSEMOVE, 99, 0, 0, 0, 1000, 0);
        rig.Pointer.Process(PInvoke.WM_MOUSEWHEEL, 99, 0, unchecked((uint)(120 << 16)), 0, 1000, 0);

        Assert.Equal(0, asked);
    }

    [Fact]
    public void A_row_without_a_clip_window_never_asks_the_window()
    {
        var asked = 0;
        var rig = new Rig(InputMode.Shell, clipHwnd: null, hitWindow: (_, _, _) =>
        {
            asked++;
            return false;
        });

        rig.Click(99, 0);

        Assert.Equal(0, asked);
    }

    [Fact]
    public void The_default_window_test_of_a_handle_that_does_not_exist_is_unknown_and_does_not_throw()
    {
        // 0x7FFFFFF1 is a handle no window of a session has: the rectangle cannot be read, so the answer is unknown.
        var rig = new Rig(clipHwnd: 0x7FFFFFF1, realHitWindow: true);

        var stroke = rig.Click(99, 0);

        Assert.NotNull(stroke);
        Assert.Null(stroke.LandsOnWindow);
        Assert.False(PolicyOver(rig.Routing).OnPointer(stroke, rig.Pointer.Clip).Swallow);
    }

    [Fact]
    public void The_default_cursor_seams_do_not_throw_or_report_for_a_cursor_outside_the_window()
    {
        // The default seams run real Win32 on this machine: the window sits far off every screen, so the real cursor is never inside it and is never moved.
        // The real cursor is not compared before and after: the mouse or a live check may move it while the tests run on the shared machine.
        var routing = new InputRoutingState();
        routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
        var pointer = new PointerInput(
            new InputClock(),
            routing,
            (operation, code) => throw new InvalidOperationException($"Unexpected report {operation} {code}"),
            foreground: null,
            measure: _ => new ClipWindowState(new ScreenRectangle(-30000, -30000, -29900, -29900), Visible: true, Minimized: false, OnMonitor: true),
            readSystemClip: () => Screen,
            apply: _ => true);
        pointer.SyncClip();

        routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
        pointer.SyncClip();

        Assert.Null(pointer.Clip);
    }

    [Fact]
    public void The_default_park_point_is_the_top_left_corner_of_the_monitor_of_the_window_plus_two_pixels()
    {
        var point = PointerInput.ParkPointOf(new ScreenRectangle(10, 10, 100, 100));

        Assert.NotNull(point);
        using var dpi = PerMonitorDpiScope.Enter();
        var monitor = PInvoke.MonitorFromPoint(new global::System.Drawing.Point(10, 10), global::Windows.Win32.Graphics.Gdi.MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        Assert.False(monitor.IsNull);
        var info = new global::Windows.Win32.Graphics.Gdi.MONITORINFO { cbSize = (uint)global::System.Runtime.InteropServices.Marshal.SizeOf<global::Windows.Win32.Graphics.Gdi.MONITORINFO>() };
        Assert.True(PInvoke.GetMonitorInfo(monitor, ref info));
        Assert.Equal(new ScreenPoint(info.rcMonitor.left + 2, info.rcMonitor.top + 2), point);
    }
}
