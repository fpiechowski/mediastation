using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;
using Windows.Win32;
using Windows.Win32.UI.HiDpi;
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
        public Rig(InputMode mode = InputMode.Osk, long? clipHwnd = 0x1234, global::System.Func<long, int, int, bool?>? hitWindow = null, bool realHitWindow = false)
        {
            Routing.Apply(new SetInputRouting(1, mode, null, PointerPolicy.Allowed, 1, clipHwnd));
            Pointer = new PointerInput(
                new InputClock(),
                Routing,
                error =>
                {
                    Reports.Add((error.Operation, error.ErrorCode));
                    Errors.Add(error);
                },
                foreground: AlwaysManagedForeground.Instance,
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
                // The cursor seam is stubbed for every Rig: the default one would read the real cursor of the machine.
                readCursor: () =>
                {
                    Order.Add("readCursor");
                    return Cursor;
                },
                // The default seam runs Win32 on the handle; a fixed small handle may name a live window of the machine, so the Rig stubs it unless asked.
                hitWindow: realHitWindow ? null : hitWindow ?? ((_, _, _) => null));
        }

        public InputRoutingState Routing { get; } = new();

        public PointerInput Pointer { get; }

        public List<string> Order { get; } = [];

        public List<(string Operation, int? Code)> Reports { get; } = [];

        public List<InputHubError> Errors { get; } = [];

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
        rig.Pointer.SyncClip();
        Assert.Equal(Window, rig.Pointer.Clip);

        // Another process replaces the clip: the system holds the whole screen again.
        rig.SystemClip = Screen;
        rig.Order.Clear();
        var stroke = rig.Click(500, 500);

        Assert.NotNull(stroke);

        // The system clip is read first (the landing point), then the window is measured.
        Assert.Equal(["readClip", "measure:1234"], rig.Order.Take(2));

        // The landing is clipped to the clip the system held before this event (the whole screen). The gate forgets its clip and, with the event point outside the
        // window, does not engage it again (ticket 8.23); the click gate is still the window, so the press is swallowed.
        Assert.Equal((500, 500), (stroke.LandX, stroke.LandY));
        Assert.Null(rig.Pointer.Clip);
        Assert.Equal(Window, rig.Pointer.ClickClip);
        Assert.DoesNotContain("apply:clip", rig.Order);
        var decision = PolicyOver(rig.Routing).OnPointer(stroke, rig.Pointer.ClickClip);
        Assert.True(decision.Swallow);
    }

    [Theory]
    [InlineData(500, 500)]
    [InlineData(150, 2)]
    public void Opening_the_keyboard_with_the_cursor_outside_its_window_does_not_clip_and_swallows_a_press_outside_it(int x, int y)
    {
        // Ticket 8.23 (AD-8, "Kursor stoi tam, gdzie go zostawiono"): the clip engages only when the cursor is already inside the window.
        var rig = new Rig { Cursor = new ScreenPoint(x, y) };
        var policy = PolicyOver(rig.Routing);
        rig.Pointer.SyncClip();

        Assert.DoesNotContain("apply:clip", rig.Order);
        Assert.Null(rig.Pointer.Clip);
        Assert.Equal(Window, rig.Pointer.ClickClip);

        var down = rig.Click(x, y);
        Assert.NotNull(down);
        Assert.True(policy.OnPointer(down, rig.Pointer.ClickClip).Swallow);
        var up = rig.Click(x, y, PInvoke.WM_LBUTTONUP);
        Assert.NotNull(up);
        Assert.True(policy.OnPointer(up, rig.Pointer.ClickClip).Swallow);

        Assert.DoesNotContain("apply:clip", rig.Order);
        Assert.Equal(new ScreenPoint(x, y), rig.Cursor);
        Assert.Empty(rig.Reports);
    }

    [Theory]
    [InlineData(InputMode.App, AppType.Web, PointerPolicy.Blocked)]
    [InlineData(InputMode.App, AppType.Web, PointerPolicy.Allowed)]
    [InlineData(InputMode.App, AppType.Moonlight, PointerPolicy.Blocked)]
    [InlineData(InputMode.App, AppType.Native, PointerPolicy.Allowed)]
    [InlineData(InputMode.Shell, null, PointerPolicy.Blocked)]
    [InlineData(InputMode.Shell, null, PointerPolicy.Allowed)]
    public void Closing_the_keyboard_only_releases_the_clip_and_leaves_the_cursor_where_it_is(InputMode mode, AppType? appType, PointerPolicy pointer)
    {
        var rig = new Rig();
        rig.Pointer.SyncClip();
        Assert.Equal(Window, rig.Pointer.Clip);
        rig.Order.Clear();

        rig.Routing.Apply(new SetInputRouting(2, mode, appType, pointer, 2, null));
        rig.Pointer.SyncClip();

        Assert.Equal(["readClip", "apply:release"], rig.Order);
        Assert.Equal(new ScreenPoint(50, 50), rig.Cursor);
        Assert.Null(rig.Pointer.Clip);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_row_that_leaves_osk_over_a_blocked_pointer_releases_the_clip_and_does_not_read_or_move_the_cursor()
    {
        var rig = new Rig();
        rig.Pointer.SyncClip();
        rig.Order.Clear();

        // Ticket 8.23 (replaces the park of 8.15): the keyboard closes over a web page and the cursor stays where it is.
        rig.Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
        rig.Pointer.SyncClip();

        Assert.Equal(["readClip", "apply:release"], rig.Order);
        Assert.Equal(new ScreenPoint(50, 50), rig.Cursor);
        Assert.Null(rig.Pointer.Clip);
        Assert.Null(rig.Pointer.ClickClip);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_press_and_its_release_outside_a_window_the_clip_has_not_engaged_on_are_swallowed_by_the_click_gate()
    {
        // Ticket 8.20 and 8.23 (R5, R6): the first events of a reopened keyboard come before the cursor is in the window; the press must not reach the page under
        // the keyboard (it would take the focus from the field and the keyboard would close again).
        var rig = new Rig { Cursor = new ScreenPoint(150, 2) };
        var policy = PolicyOver(rig.Routing);

        var down = rig.Click(150, 2);
        Assert.NotNull(down);
        Assert.True(policy.OnPointer(down, rig.Pointer.ClickClip).Swallow);

        var up = rig.Click(150, 2, PInvoke.WM_LBUTTONUP);
        Assert.NotNull(up);
        Assert.True(policy.OnPointer(up, rig.Pointer.ClickClip).Swallow);

        Assert.DoesNotContain("apply:clip", rig.Order);
        Assert.DoesNotContain("readCursor", rig.Order);
        Assert.Null(rig.Pointer.Clip);
        Assert.Equal(Window, rig.Pointer.ClickClip);
        Assert.Equal(new ScreenPoint(150, 2), rig.Cursor);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void A_move_into_the_window_engages_the_clip_from_the_point_of_the_event_and_the_press_that_follows_passes()
    {
        var rig = new Rig { Cursor = new ScreenPoint(150, 2) };
        var policy = PolicyOver(rig.Routing);
        rig.Pointer.SyncClip();
        Assert.Null(rig.Pointer.Clip);
        rig.Order.Clear();

        // The cursor the hook would read is the one before the event; the event's own point is what shows that the cursor is inside.
        Assert.NotNull(rig.Pointer.Process(PInvoke.WM_MOUSEMOVE, 50, 50, 0, 0, 1000, 0));

        Assert.DoesNotContain("readCursor", rig.Order);
        Assert.Equal(Window, rig.Pointer.Clip);

        var down = rig.Click(50, 50);
        Assert.NotNull(down);
        Assert.False(policy.OnPointer(down, rig.Pointer.ClickClip).Swallow);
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
    public void A_row_that_leaves_osk_over_an_allowed_pointer_only_releases_the_clip()
    {
        var rig = new Rig();
        rig.Pointer.SyncClip();
        rig.Order.Clear();

        rig.Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Native, PointerPolicy.Allowed, 2, null));
        rig.Pointer.SyncClip();

        Assert.Equal(["readClip", "apply:release"], rig.Order);
        Assert.Equal(new ScreenPoint(50, 50), rig.Cursor);
    }

    [Fact]
    public void A_cursor_that_cannot_be_read_does_not_engage_the_clip_and_is_reported_nowhere()
    {
        var rig = new Rig { Cursor = null };
        rig.Pointer.SyncClip();

        Assert.Null(rig.Pointer.Clip);
        Assert.Equal(Window, rig.Pointer.ClickClip);

        rig.Routing.Apply(new SetInputRouting(2, InputMode.Shell, null, PointerPolicy.Blocked, 2, null));
        rig.Pointer.SyncClip();

        Assert.DoesNotContain("apply:clip", rig.Order);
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

        var stroke = rig.Click(50, 50);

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
    public void The_default_cursor_read_does_not_throw_or_report_and_does_not_engage_for_a_cursor_outside_the_window()
    {
        // The default seams run real Win32 on this machine: the window sits far off every screen, so the real cursor is never inside it and the clip never engages.
        // The real cursor is not compared before and after: the mouse or a live check may move it while the tests run on the shared machine.
        var routing = new InputRoutingState();
        routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
        var pointer = new PointerInput(
            new InputClock(),
            routing,
            error => throw new InvalidOperationException($"Unexpected report {error.Operation} {error.ErrorCode}"),
            foreground: AlwaysManagedForeground.Instance,
            measure: _ => new ClipWindowState(new ScreenRectangle(-30000, -30000, -29900, -29900), Visible: true, Minimized: false, OnMonitor: true),
            readSystemClip: () => Screen,
            apply: _ => true);
        pointer.SyncClip();
        Assert.Null(pointer.Clip);

        routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
        pointer.SyncClip();

        Assert.Null(pointer.Clip);
    }

    [Fact]
    public void The_product_source_never_calls_SetCursorPos_and_does_not_import_it()
    {
        // Ticket 8.23 (AD-8, "Kursor stoi tam, gdzie go zostawiono"): the product never moves the cursor; the only move is a clip that shrinks with the window.
        // A check of the source text, because a seam that is not there cannot be stubbed in a test.
        var directory = new global::System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !global::System.IO.File.Exists(global::System.IO.Path.Combine(directory.FullName, "MediaStation.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var source = global::System.IO.Path.Combine(directory.FullName, "src");
        var separator = global::System.IO.Path.DirectorySeparatorChar;
        bool Built(string path) => path.Contains($"{separator}obj{separator}", StringComparison.Ordinal) || path.Contains($"{separator}bin{separator}", StringComparison.Ordinal);

        var lists = global::System.IO.Directory.EnumerateFiles(source, "NativeMethods.txt", global::System.IO.SearchOption.AllDirectories).Where(path => !Built(path)).ToList();
        var code = global::System.IO.Directory.EnumerateFiles(source, "*.cs", global::System.IO.SearchOption.AllDirectories).Where(path => !Built(path)).ToList();

        Assert.NotEmpty(lists);
        Assert.NotEmpty(code);
        Assert.DoesNotContain(lists, path => global::System.IO.File.ReadAllLines(path).Any(line => line.Trim() == "SetCursorPos"));
        Assert.DoesNotContain(code, path => global::System.IO.File.ReadAllText(path).Contains("SetCursorPos(", StringComparison.Ordinal));
    }

    // ── The DPI context of every seam (ticket 11.15, DW-244) ───────────────────

    private const nint SystemAwareContext = -2;

    private const nint PerMonitorAwareV2Context = -4;

    private static bool InContext(nint expected) =>
        PInvoke.AreDpiAwarenessContextsEqual(PInvoke.GetThreadDpiAwarenessContext(), new DPI_AWARENESS_CONTEXT(expected));

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows10.0.15063.0")]
    public void Every_injected_seam_runs_in_the_per_monitor_v2_context_and_the_thread_gets_its_context_back()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
        {
            return;
        }

        StaThread.Run(() =>
        {
            var original = PInvoke.SetThreadDpiAwarenessContext(new DPI_AWARENESS_CONTEXT(SystemAwareContext));
            try
            {
                var seen = new Dictionary<string, bool>();
                var routing = new InputRoutingState();
                routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
                var pointer = new PointerInput(
                    new InputClock(),
                    routing,
                    error => throw new InvalidOperationException($"Unexpected report {error.Operation}"),
                    AlwaysManagedForeground.Instance,
                    measure: _ =>
                    {
                        seen["measure"] = InContext(PerMonitorAwareV2Context);
                        return new ClipWindowState(Window, Visible: true, Minimized: false, OnMonitor: true);
                    },
                    readSystemClip: () =>
                    {
                        seen["readSystemClip"] = InContext(PerMonitorAwareV2Context);
                        return Screen;
                    },
                    apply: _ =>
                    {
                        seen["apply"] = InContext(PerMonitorAwareV2Context);
                        return true;
                    },
                    hitWindow: (_, _, _) =>
                    {
                        seen["hitWindow"] = InContext(PerMonitorAwareV2Context);
                        return true;
                    },
                    readCursor: () =>
                    {
                        seen["readCursor"] = InContext(PerMonitorAwareV2Context);
                        return new ScreenPoint(50, 50);
                    });

                // SyncClip outside the hook reads the cursor and engages the clip; the press of a click then reads the system clip and asks the region.
                pointer.SyncClip();
                Assert.NotNull(pointer.Process(PInvoke.WM_LBUTTONDOWN, 50, 50, mouseData: 0, flags: 0, time: 1000, extraInfo: 0));

                Assert.Equal(["apply", "hitWindow", "measure", "readCursor", "readSystemClip"], seen.Keys.Order(StringComparer.Ordinal));
                Assert.All(seen, pair => Assert.True(pair.Value, $"{pair.Key} ran outside the per-monitor v2 context"));

                // Outside the seams the thread is where it was.
                Assert.True(InContext(SystemAwareContext));
            }
            finally
            {
                PInvoke.SetThreadDpiAwarenessContext(original);
            }
        });
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows10.0.15063.0")]
    public void A_seam_that_throws_still_gives_the_thread_its_context_back()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
        {
            return;
        }

        StaThread.Run(() =>
        {
            var original = PInvoke.SetThreadDpiAwarenessContext(new DPI_AWARENESS_CONTEXT(SystemAwareContext));
            try
            {
                var routing = new InputRoutingState();
                routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
                var reports = new List<InputHubError>();
                var pointer = new PointerInput(
                    new InputClock(),
                    routing,
                    reports.Add,
                    AlwaysManagedForeground.Instance,
                    measure: _ => throw new InvalidOperationException("boom"),
                    readSystemClip: () => Screen,
                    apply: _ => true);

                pointer.SyncClip();

                Assert.Equal([InputHubOperations.ClipCursor], reports.Select(report => report.Operation));
                Assert.True(InContext(SystemAwareContext));
            }
            finally
            {
                PInvoke.SetThreadDpiAwarenessContext(original);
            }
        });
    }

    [Fact]
    public void A_pointer_input_without_a_foreground_probe_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => new PointerInput(new InputClock(), new InputRoutingState(), _ => { }, foreground: null!));
    }

    // ── The release that comes with a failed clip is in the report (ticket 11.15, DW-294) ──

    private static (PointerInput Pointer, InputRoutingState Routing, List<InputHubError> Reports, List<string> Calls) FailingApply(bool releaseWorks)
    {
        var routing = new InputRoutingState();
        routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
        var reports = new List<InputHubError>();
        var calls = new List<string>();
        var pointer = new PointerInput(
            new InputClock(),
            routing,
            reports.Add,
            AlwaysManagedForeground.Instance,
            measure: _ => new ClipWindowState(Window, Visible: true, Minimized: false, OnMonitor: true),
            readSystemClip: () => Screen,
            apply: rectangle =>
            {
                calls.Add(rectangle is null ? "release" : "clip");
                return rectangle is null && releaseWorks;
            },
            readCursor: () => new ScreenPoint(50, 50));
        return (pointer, routing, reports, calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_failed_clip_reports_the_result_of_the_release_that_came_with_it(bool releaseWorks)
    {
        var (pointer, _, reports, calls) = FailingApply(releaseWorks);

        pointer.SyncClip();

        var report = Assert.Single(reports);
        Assert.Equal(InputHubOperations.ClipCursor, report.Operation);
        Assert.Equal(releaseWorks, report.Released);
        Assert.Equal(["clip", "release"], calls);
    }

    [Fact]
    public void A_release_that_failed_with_the_clip_is_tried_again_by_the_next_release_and_reported_once()
    {
        var (pointer, routing, reports, calls) = FailingApply(releaseWorks: false);
        pointer.SyncClip();

        routing.Apply(new SetInputRouting(2, InputMode.Shell, null, PointerPolicy.Blocked, 2));
        pointer.SyncClip();
        pointer.SyncClip();

        // The first report is the clip with its release; the retry of the release is the same failure and adds none.
        Assert.Single(reports);
        Assert.Equal(["clip", "release", "release", "release"], calls);
    }

    [Fact]
    public void A_measure_failure_report_has_no_release_result()
    {
        var routing = new InputRoutingState();
        routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
        var reports = new List<InputHubError>();
        var pointer = new PointerInput(
            new InputClock(),
            routing,
            reports.Add,
            AlwaysManagedForeground.Instance,
            measure: _ => null,
            readSystemClip: () => Screen,
            apply: _ => true);

        pointer.SyncClip();

        Assert.Null(Assert.Single(reports).Released);
    }
}
