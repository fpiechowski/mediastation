using System.Diagnostics;
using MediaStation.App.Platform.Input;
using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Tests;
using Microsoft.Extensions.Time.Testing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.18 (AD-8, "Narożniki"): the seam hook → <c>PointerStroke</c> → <c>InputPolicy.OnPointer</c> over the real keyboard window. The cursor clip was the
/// whole window rectangle (since ticket 8.22 it is drawn in from the corners, and this rule stays the net for a cursor that is not held by it: the clip lifted
/// by another process, a region that does not match the window), but the window is clipped to a rounded region, so a click at a corner of the rectangle lands outside the window and the system hands
/// it to the page underneath (which then drops the focus of the field and closes the keyboard). The click gate must swallow it; a click inside the region
/// must pass to the keyboard window.
/// </summary>
// One collection with the other keyboard window tests: loading the XAML of the window on parallel STA threads races inside WPF packaging.
[Collection("ForegroundHarness")]
public class OskWindowCornerClickTests
{
    private sealed class Seam
    {
        public Seam(OskWindow window)
        {
            Routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, window.Hwnd));
            Pointer = new PointerInput(
                new InputClock(),
                Routing,
                (operation, code) => throw new InvalidOperationException($"Unexpected report {operation} {code}"),
                foreground: null,
                measure: _ => new ClipWindowState(Rectangle(window), Visible: true, Minimized: false, OnMonitor: true),
                readSystemClip: () => Rectangle(window),
                apply: _ => true);
            Policy = new InputPolicy(
                new InputConfig([], []),
                new FakeTimeProvider(new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero)),
                Routing);
        }

        public InputRoutingState Routing { get; } = new();

        public PointerInput Pointer { get; }

        public InputPolicy Policy { get; }

        /// <summary>A left click at the point through the hook sequence: the swallow decision of the press and of the release.</summary>
        public (bool Down, bool Up) Click(int x, int y)
        {
            var down = Pointer.Process(PInvoke.WM_LBUTTONDOWN, x, y, mouseData: 0, flags: 0, time: 1000, extraInfo: 0)
                ?? throw new InvalidOperationException("No stroke for the press.");
            var downDecision = Policy.OnPointer(down, Pointer.Clip);
            var up = Pointer.Process(PInvoke.WM_LBUTTONUP, x, y, mouseData: 0, flags: 0, time: 1050, extraInfo: 0)
                ?? throw new InvalidOperationException("No stroke for the release.");
            var upDecision = Policy.OnPointer(up, Pointer.Clip);
            return (downDecision.Swallow, upDecision.Swallow);
        }
    }

    /// <summary>
    /// The same sequence after a park and a reopen (ticket 8.20): the keyboard closed over a blocked page and the cursor stands at the park point, left of and
    /// above the window; the osk row is back and the first clip waits for the restore sync. The cursor seams are stubbed (the defaults would move the real
    /// cursor of the machine), the click region is the real one of the window.
    /// </summary>
    private sealed class ReopenedSeam
    {
        public ReopenedSeam(OskWindow window)
        {
            var rectangle = Rectangle(window);
            ParkPoint = new ScreenPoint(rectangle.Left - 40, rectangle.Top - 40);
            Cursor = new ScreenPoint((rectangle.Left + rectangle.Right) / 2, (rectangle.Top + rectangle.Bottom) / 2);
            Routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, window.Hwnd));
            Pointer = new PointerInput(
                new InputClock(),
                Routing,
                (operation, code) => throw new InvalidOperationException($"Unexpected report {operation} {code}"),
                foreground: null,
                measure: _ => new ClipWindowState(Rectangle(window), Visible: true, Minimized: false, OnMonitor: true),
                readSystemClip: () => SystemClip,
                apply: clip =>
                {
                    SystemClip = clip ?? new ScreenRectangle(-10_000, -10_000, 10_000, 10_000);
                    return true;
                },
                readCursor: () => Cursor,
                moveCursor: point =>
                {
                    Moved.Add(point);
                    Cursor = point;
                    return true;
                },
                parkPointOf: _ => ParkPoint,
                requestSync: () => true);
            Policy = new InputPolicy(
                new InputConfig([], []),
                new FakeTimeProvider(new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero)),
                Routing);

            // The keyboard was open over the cursor, closes over a blocked web page (the cursor is parked) and opens again.
            Pointer.SyncClip();
            Routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2, null));
            Pointer.SyncClip();
            Assert.Equal(ParkPoint, Cursor);
            Moved.Clear();
            Routing.Apply(new SetInputRouting(3, InputMode.Osk, null, PointerPolicy.Allowed, 3, window.Hwnd));
        }

        public ScreenPoint ParkPoint { get; }

        public ScreenPoint Cursor { get; private set; }

        public ScreenRectangle SystemClip { get; private set; } = new(-10_000, -10_000, 10_000, 10_000);

        public List<ScreenPoint> Moved { get; } = [];

        public InputRoutingState Routing { get; } = new();

        public PointerInput Pointer { get; }

        public InputPolicy Policy { get; }

        /// <summary>A left click at the point through the hook sequence, with the click gate the hub hands to the policy.</summary>
        public (bool Down, bool Up) Click(int x, int y)
        {
            var down = Pointer.Process(PInvoke.WM_LBUTTONDOWN, x, y, mouseData: 0, flags: 0, time: 1000, extraInfo: 0)
                ?? throw new InvalidOperationException("No stroke for the press.");
            var downDecision = Policy.OnPointer(down, Pointer.ClickClip);
            var up = Pointer.Process(PInvoke.WM_LBUTTONUP, x, y, mouseData: 0, flags: 0, time: 1050, extraInfo: 0)
                ?? throw new InvalidOperationException("No stroke for the release.");
            var upDecision = Policy.OnPointer(up, Pointer.ClickClip);
            return (downDecision.Swallow, upDecision.Swallow);
        }
    }

    /// <summary>The window rectangle in physical pixels, the same measurement the clip uses.</summary>
    private static ScreenRectangle Rectangle(OskWindow window)
    {
        using var dpi = PerMonitorDpiScope.Enter();
        Assert.True(PInvoke.GetWindowRect((HWND)(nint)window.Hwnd, out var rect));
        return new ScreenRectangle(rect.left, rect.top, rect.right, rect.bottom);
    }

    private static void WithWindow(Action<OskWindow> body)
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            try
            {
                window.CreateHandle();
                window.Show();
                window.UpdateLayout();
                body(window);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static (string Name, int X, int Y)[] Corners(ScreenRectangle rectangle) =>
    [
        ("top-left", rectangle.Left, rectangle.Top),
        ("top-right", rectangle.Right - 1, rectangle.Top),
        ("bottom-left", rectangle.Left, rectangle.Bottom - 1),
        ("bottom-right", rectangle.Right - 1, rectangle.Bottom - 1),
    ];

    private static (string Name, int X, int Y)[] InsideTheWindow(OskWindow window, ScreenRectangle rectangle)
    {
        var centerX = (rectangle.Left + rectangle.Right) / 2;
        var centerY = (rectangle.Top + rectangle.Bottom) / 2;

        // The center of a key (the layout is in DIPs of the window; the rectangle is in physical pixels).
        var scale = (rectangle.Right - rectangle.Left) / window.ActualWidth;
        var key = window.CenterOf(OskPanelModel.Rows.SelectMany(row => row).Single(k => k.Kind == OskKeyKind.Letter && k.Text == "p"))
            ?? throw new InvalidOperationException("The key is not drawn.");
        return
        [
            ("center", centerX, centerY),
            ("center of the key p", rectangle.Left + (int)Math.Round(key.X * scale), rectangle.Top + (int)Math.Round(key.Y * scale)),
            ("top edge", centerX, rectangle.Top),
            ("bottom edge", centerX, rectangle.Bottom - 1),
            ("left edge", rectangle.Left, centerY),
            ("right edge", rectangle.Right - 1, centerY),
        ];
    }

    private static void AssertCornersSwallowedAndInsidePassing(OskWindow window)
    {
        var seam = new Seam(window);
        var rectangle = Rectangle(window);

        foreach (var (name, x, y) in Corners(rectangle))
        {
            Assert.True(seam.Click(x, y) is (true, true), $"The click in the {name} corner ({x},{y}) of {rectangle} must be swallowed with its release.");
        }

        foreach (var (name, x, y) in InsideTheWindow(window, rectangle))
        {
            Assert.True(seam.Click(x, y) is (false, false), $"The click on the {name} ({x},{y}) of {rectangle} must reach the keyboard window.");
        }
    }

    [Fact]
    public void A_click_in_each_rounded_corner_of_the_clip_is_swallowed_and_a_click_inside_the_window_passes()
    {
        WithWindow(AssertCornersSwallowedAndInsidePassing);
    }

    [Fact]
    public void With_the_variants_row_open_the_corners_of_the_taller_window_are_swallowed_too()
    {
        WithWindow(window =>
        {
            var model = new OskPanelModel();
            model.PointAt(OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Letter && key.Text == "z"));
            model.Apply(new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 1));
            var view = model.View;
            Assert.True(view.VariantsOpen);
            var before = Rectangle(window);

            window.Present(view);
            window.UpdateLayout();

            Assert.True(Rectangle(window).Bottom - Rectangle(window).Top > before.Bottom - before.Top, "The variants row must make the window taller.");
            AssertCornersSwallowedAndInsidePassing(window);
        });
    }

    [Fact]
    public void After_a_park_and_a_reopen_a_click_at_the_park_point_is_swallowed_and_does_not_move_the_cursor_in_the_hook()
    {
        WithWindow(window =>
        {
            var seam = new ReopenedSeam(window);

            Assert.True(
                seam.Click(seam.ParkPoint.X, seam.ParkPoint.Y) is (true, true),
                $"The click at the park point {seam.ParkPoint} of the reopened keyboard must be swallowed with its release.");
            Assert.Empty(seam.Moved);
            Assert.Null(seam.Pointer.Clip);
            Assert.Equal(Rectangle(window), seam.Pointer.ClickClip);

            // The requested sync brings the cursor back into the window and then clips it.
            seam.Pointer.SyncClip();
            Assert.Equal(Rectangle(window), seam.Pointer.Clip);
            Assert.Single(seam.Moved);
        });
    }

    [Fact]
    public void After_a_park_and_a_reopen_a_click_in_the_corner_is_swallowed_and_a_click_on_a_key_passes()
    {
        WithWindow(window =>
        {
            var rectangle = Rectangle(window);

            // The cursor was moved into the corner since the park: the clip comes at once and the region rule of 8.18 decides.
            var corner = new ReopenedSeam(window);
            var (name, x, y) = Corners(rectangle)[0];
            Assert.True(corner.Click(x, y) is (true, true), $"The click in the {name} corner ({x},{y}) after the reopen must be swallowed with its release.");
            Assert.Empty(corner.Moved);

            var key = new ReopenedSeam(window);
            var (keyName, keyX, keyY) = InsideTheWindow(window, rectangle)[1];
            Assert.True(key.Click(keyX, keyY) is (false, false), $"The click on the {keyName} ({keyX},{keyY}) after the reopen must reach the keyboard window.");
            Assert.Empty(key.Moved);
        });
    }

    [Fact]
    public void A_window_without_a_region_is_its_rectangle_so_a_click_in_the_corner_passes_to_it()
    {
        WithWindow(window =>
        {
            Assert.NotEqual(0, PInvoke.SetWindowRgn((HWND)(nint)window.Hwnd, default, true));
            var seam = new Seam(window);
            var rectangle = Rectangle(window);

            foreach (var (name, x, y) in Corners(rectangle))
            {
                Assert.True(seam.Click(x, y) is (false, false), $"Without a region the {name} corner ({x},{y}) is part of the window and must pass.");
            }
        });
    }

    [Fact]
    public void A_region_at_another_scale_is_no_measurement_so_the_rectangle_rule_keeps_every_key_clickable()
    {
        // App is SYSTEM_AWARE: the region is in the window's own DPI, the rectangle in physical pixels. After the monitor scale went from 100% to 200% in the
        // session the region is half the rectangle; testing physical offsets against it would swallow the clicks on the keys of the right and bottom of the
        // window, so the hit test answers unknown and the rectangle rule of before 8.18 holds (AD-8, "Narożniki", DW-11).
        WithWindow(window =>
        {
            var rectangle = Rectangle(window);
            var width = rectangle.Right - rectangle.Left;
            var height = rectangle.Bottom - rectangle.Top;
            Assert.NotEqual(0, PInvoke.SetWindowRgn((HWND)(nint)window.Hwnd, PInvoke.CreateRoundRectRgn(0, 0, (width / 2) + 1, (height / 2) + 1, 40, 40), true));
            var seam = new Seam(window);

            foreach (var (name, x, y) in InsideTheWindow(window, rectangle).Concat(Corners(rectangle)))
            {
                Assert.True(seam.Click(x, y) is (false, false), $"With the region at half scale the click on the {name} ({x},{y}) of {rectangle} must reach the window.");
            }
        });
    }

    [Fact]
    public void A_region_not_yet_grown_with_the_window_is_tested_as_is_because_the_system_routes_the_click_by_it()
    {
        // The variants row makes the window taller before its region follows: for that moment the system hands a click below the old region to the page,
        // so the gate must swallow it, and a click inside the old region still passes.
        WithWindow(window =>
        {
            var rectangle = Rectangle(window);
            var width = rectangle.Right - rectangle.Left;
            var height = rectangle.Bottom - rectangle.Top;
            Assert.NotEqual(0, PInvoke.SetWindowRgn((HWND)(nint)window.Hwnd, PInvoke.CreateRectRgn(0, 0, width, height - 50), true));
            var seam = new Seam(window);
            var centerX = (rectangle.Left + rectangle.Right) / 2;

            Assert.True(seam.Click(centerX, rectangle.Bottom - 10) is (true, true), "A click below the region that has not grown yet must be swallowed.");
            Assert.True(seam.Click(centerX, rectangle.Top + 10) is (false, false), "A click inside the region must reach the window.");
        });
    }

    [Fact]
    public void Repeated_clicks_in_the_corners_do_not_leak_a_region_each()
    {
        // The hit test creates a region per press and must delete it: a leak would exhaust the GDI objects of the process after thousands of clicks
        // and the unknown answer would then silently bring back the rectangle rule.
        WithWindow(window =>
        {
            var seam = new Seam(window);
            var corners = Corners(Rectangle(window));
            var process = new HANDLE(Process.GetCurrentProcess().Handle);
            seam.Click(corners[0].X, corners[0].Y);
            var before = PInvoke.GetGuiResources(process, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);

            for (var i = 0; i < 300; i++)
            {
                var (_, x, y) = corners[i % corners.Length];
                seam.Click(x, y);
            }

            var after = PInvoke.GetGuiResources(process, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);
            Assert.True(after - before < 30, $"GDI objects grew from {before} to {after} over 300 corner clicks.");
        });
    }
}
