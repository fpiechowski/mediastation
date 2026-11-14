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
        public Rig(InputMode mode = InputMode.Osk, long? clipHwnd = 0x1234)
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
                isManaged: () => Managed);
        }

        public InputRoutingState Routing { get; } = new();

        public PointerInput Pointer { get; }

        public List<string> Order { get; } = [];

        public List<(string Operation, int? Code)> Reports { get; } = [];

        public ScreenRectangle? SystemClip { get; set; } = Screen;

        public bool Managed { get; set; } = true;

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
}
