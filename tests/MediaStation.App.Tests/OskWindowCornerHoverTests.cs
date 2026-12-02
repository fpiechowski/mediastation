using System.Diagnostics;
using MediaStation.App.Platform.Input;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Tests;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.22 (AD-8, "Narożniki", DW-288): the cursor clip must not reach the corners of the keyboard window rectangle that lie outside its rounded region.
/// A cursor standing there is over the page underneath (the system routes the move by the region), and the hover of a thumbnail under the window starts its
/// preview. The clip is the window rectangle narrowed by the corner inset measured on the real region, so every pixel of the clip belongs to the window.
/// The real <c>ClipCursor</c> is never called here: the apply seam records the rectangle.
/// </summary>
// One collection with the other keyboard window tests: loading the XAML of the window on parallel STA threads races inside WPF packaging.
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
public class OskWindowCornerHoverTests
{
    /// <summary>A <see cref="PointerInput"/> with the real measurement over the real window; the clip is recorded, not applied.</summary>
    private sealed class Seam
    {
        public Seam(OskWindow window)
        {
            Routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, window.Hwnd));
            Pointer = new PointerInput(
                new InputClock(),
                Routing,
                error => throw new InvalidOperationException($"Unexpected report {error.Operation} {error.ErrorCode}"),
                foreground: AlwaysManagedForeground.Instance,
                readSystemClip: () => Applied,
                apply: clip =>
                {
                    Applied = clip;
                    return true;
                },
                isManaged: () => true,

                // The clip engages with the cursor inside the window (ticket 8.23); the default read would take the real cursor of the machine.
                readCursor: () =>
                {
                    var rectangle = Rectangle(window);
                    return new ScreenPoint((rectangle.Left + rectangle.Right) / 2, (rectangle.Top + rectangle.Bottom) / 2);
                });
            Pointer.SyncClip();
        }

        public ScreenRectangle? Applied { get; private set; }

        public InputRoutingState Routing { get; } = new();

        public PointerInput Pointer { get; }
    }

    /// <summary>The window rectangle in physical pixels, the same measurement the clip uses.</summary>
    private static ScreenRectangle Rectangle(OskWindow window)
    {
        using var dpi = PerMonitorDpiScope.Enter();
        Assert.True(PInvoke.GetWindowRect((HWND)(nint)window.Hwnd, out var rect));
        return new ScreenRectangle(rect.left, rect.top, rect.right, rect.bottom);
    }

    /// <summary>The root window under a screen point (physical pixels), as the system routes a mouse move there.</summary>
    private static HWND RootAt(int x, int y)
    {
        using var dpi = PerMonitorDpiScope.Enter();
        var under = PInvoke.WindowFromPoint(new global::System.Drawing.Point(x, y));
        return under.IsNull ? under : PInvoke.GetAncestor(under, GET_ANCESTOR_FLAGS.GA_ROOT);
    }

    /// <summary>The window on the main screen, shown and topmost without being activated (a precondition of every point test: nothing may cover it).</summary>
    private static void WithWindow(Action<OskWindow> body)
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            try
            {
                window.CreateHandle();
                window.Reposition();
                window.Show();
                window.UpdateLayout();
                Assert.True(
                    PInvoke.SetWindowPos(
                        (HWND)(nint)window.Hwnd,
                        HWND.HWND_TOPMOST,
                        0,
                        0,
                        0,
                        0,
                        SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW));
                body(window);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static void AssertWindowIsOnTop(OskWindow window)
    {
        var rectangle = Rectangle(window);
        var root = RootAt((rectangle.Left + rectangle.Right) / 2, (rectangle.Top + rectangle.Bottom) / 2);
        Assert.True(root == (HWND)(nint)window.Hwnd, $"The keyboard window is covered at the center of {rectangle} (the root there is 0x{(nint)root:X}): the test cannot judge the clip.");
    }

    /// <summary>Every pixel of the border of the clip belongs to the keyboard window: the cursor stopped by the clip cannot stand over the page.</summary>
    private static void AssertClipPerimeterIsOnTheWindow(OskWindow window, Seam seam)
    {
        var clip = seam.Applied ?? throw new Xunit.Sdk.XunitException("No clip was applied for the keyboard window.");
        var hwnd = (HWND)(nint)window.Hwnd;
        var misses = new List<string>();

        void Probe(int x, int y)
        {
            if (RootAt(x, y) != hwnd)
            {
                misses.Add($"({x},{y})");
            }
        }

        for (var x = clip.Left; x < clip.Right; x++)
        {
            Probe(x, clip.Top);
            Probe(x, clip.Bottom - 1);
        }

        for (var y = clip.Top; y < clip.Bottom; y++)
        {
            Probe(clip.Left, y);
            Probe(clip.Right - 1, y);
        }

        Assert.True(
            misses.Count == 0,
            $"{misses.Count} pixels of the clip {clip} (window {Rectangle(window)}) are not over the keyboard window, first: {string.Join(' ', misses.Take(8))}.");
    }

    [Fact]
    public void Every_pixel_of_the_clip_border_is_over_the_keyboard_window()
    {
        WithWindow(window =>
        {
            AssertWindowIsOnTop(window);
            AssertClipPerimeterIsOnTheWindow(window, new Seam(window));
        });
    }

    [Fact]
    public void With_the_variants_row_open_every_pixel_of_the_clip_border_is_over_the_taller_window()
    {
        WithWindow(window =>
        {
            var model = new OskPanelModel();
            model.PointAt(OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Letter && key.Text == "z"));
            model.Apply(new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 1));
            var view = model.View;
            Assert.True(view.VariantsOpen);
            var seam = new Seam(window);
            var before = Rectangle(window);

            window.Present(view);
            window.UpdateLayout();
            Assert.True(Rectangle(window).Bottom - Rectangle(window).Top > before.Bottom - before.Top, "The variants row must make the window taller.");

            // The next mouse event measures again: the clip follows the taller window with the region of the moment.
            seam.Pointer.SyncClip();
            AssertWindowIsOnTop(window);
            AssertClipPerimeterIsOnTheWindow(window, seam);
        });
    }

    [Fact]
    public void The_clip_is_the_window_rectangle_drawn_in_by_one_inset_while_the_window_rectangle_stays_the_click_gate()
    {
        WithWindow(window =>
        {
            var seam = new Seam(window);
            var rectangle = Rectangle(window);
            var clip = seam.Applied ?? throw new Xunit.Sdk.XunitException("No clip was applied.");
            var inset = clip.Left - rectangle.Left;

            Assert.InRange(inset, 1, MaxInset(rectangle));
            Assert.Equal(new ScreenRectangle(rectangle.Left + inset, rectangle.Top + inset, rectangle.Right - inset, rectangle.Bottom - inset), clip);
            Assert.Equal(rectangle, seam.Pointer.Clip);
            Assert.Equal(rectangle, seam.Pointer.ClickClip);
        });
    }

    [Fact]
    public void The_inset_of_the_real_region_is_between_one_pixel_and_the_radius_and_a_window_without_a_region_has_none()
    {
        WithWindow(window =>
        {
            var rect = WindowRect(window);
            var inset = PointerInput.CornerInsetOf((HWND)(nint)window.Hwnd, in rect);
            Assert.InRange(inset, 1, MaxInset(Rectangle(window)));

            Assert.NotEqual(0, PInvoke.SetWindowRgn((HWND)(nint)window.Hwnd, default, true));
            Assert.Equal(0, PointerInput.CornerInsetOf((HWND)(nint)window.Hwnd, in rect));

            // The whole measurement agrees: no region, the clip is the rectangle (the click rule of ticket 8.18 holds the corners).
            var seam = new Seam(window);
            Assert.Equal(Rectangle(window), seam.Applied);
        });
    }

    [Fact]
    public void A_measurement_that_fails_in_GDI_has_no_inset_and_does_not_throw()
    {
        // A handle that is not a window: GetWindowRgn fails, so there is no region to measure (the matrix row "GDI fails": no inset, no exception to the hook).
        var rect = new RECT { left = 0, top = 0, right = 3392, bottom = 664 };

        Assert.Equal(0, PointerInput.CornerInsetOf(default, in rect));
        Assert.Equal(0, PointerInput.CornerInsetOf((HWND)(nint)0x7FFFFFF0, in rect));
    }

    [Fact]
    public void A_region_at_half_scale_has_no_inset_because_it_is_not_a_measurement_of_this_rectangle()
    {
        // A region that lags behind the window (the DPI of the open window changed, and Reposition has not run yet): here it is half the rectangle. App is
        // PerMonitorV2, so the region and the rectangle are in the same physical pixels at every scale (AD-8): no measurement, the rectangle rule of ticket 8.18
        // holds and every key stays clickable.
        WithWindow(window =>
        {
            var rect = WindowRect(window);
            var width = rect.right - rect.left;
            var height = rect.bottom - rect.top;
            Assert.NotEqual(0, PInvoke.SetWindowRgn((HWND)(nint)window.Hwnd, PInvoke.CreateRoundRectRgn(0, 0, (width / 2) + 1, (height / 2) + 1, 22, 22), true));

            Assert.Equal(0, PointerInput.CornerInsetOf((HWND)(nint)window.Hwnd, in rect));
            Assert.Equal(Rectangle(window), new Seam(window).Applied);
        });
    }

    [Fact]
    public void A_region_that_has_not_grown_with_the_window_has_no_inset_until_it_does()
    {
        // The variants row makes the window taller before its region follows: for that moment the clip is the rectangle (the click rule swallows the part
        // without a region), and the next measurement after SetWindowRgn narrows it.
        WithWindow(window =>
        {
            var rect = WindowRect(window);
            var width = rect.right - rect.left;
            var height = rect.bottom - rect.top;
            Assert.NotEqual(0, PInvoke.SetWindowRgn((HWND)(nint)window.Hwnd, PInvoke.CreateRoundRectRgn(0, 0, width + 1, height - 50 + 1, 44, 44), true));
            var seam = new Seam(window);

            Assert.Equal(0, PointerInput.CornerInsetOf((HWND)(nint)window.Hwnd, in rect));
            Assert.Equal(Rectangle(window), seam.Applied);

            Assert.NotEqual(0, PInvoke.SetWindowRgn((HWND)(nint)window.Hwnd, PInvoke.CreateRoundRectRgn(0, 0, width + 1, height + 1, 44, 44), true));
            seam.Pointer.SyncClip();

            Assert.NotEqual(Rectangle(window), seam.Applied);
            Assert.InRange(seam.Applied!.Left - Rectangle(window).Left, 1, MaxInset(Rectangle(window)));
        });
    }

    [Fact]
    public void Repeated_measurements_do_not_leak_a_region_each_and_cost_a_fraction_of_the_hook_budget()
    {
        // The measurement runs in the WH_MOUSE_LL callback for every mouse event: a leaked region per call would exhaust the GDI objects of the process, and a
        // slow call would make the system drop the hook. The average cost of one call is recorded in the plan; the bound here is generous on purpose.
        WithWindow(window =>
        {
            var hwnd = (HWND)(nint)window.Hwnd;
            var rect = WindowRect(window);
            var process = new HANDLE(Process.GetCurrentProcess().Handle);
            Assert.True(PointerInput.CornerInsetOf(hwnd, in rect) > 0);
            var before = PInvoke.GetGuiResources(process, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);

            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 1000; i++)
            {
                PointerInput.CornerInsetOf(hwnd, in rect);
            }

            watch.Stop();
            var after = PInvoke.GetGuiResources(process, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);
            var microseconds = watch.Elapsed.TotalMicroseconds / 1000;
            TestContext.Current.SendDiagnosticMessage($"CornerInsetOf: {microseconds:F1} us per call over 1000 calls.");

            Assert.True(after - before < 30, $"GDI objects grew from {before} to {after} over 1000 measurements.");
            Assert.True(microseconds < 1000, $"One measurement took {microseconds:F1} us on average.");
        });
    }

    /// <summary>The largest inset the real region can need: its radius in physical pixels (22 DIPs of a 1696 DIP wide panel), rounded up.</summary>
    private static int MaxInset(ScreenRectangle rectangle) => (int)Math.Ceiling(22.0 * (rectangle.Right - rectangle.Left) / 1696);

    private static RECT WindowRect(OskWindow window)
    {
        using var dpi = PerMonitorDpiScope.Enter();
        Assert.True(PInvoke.GetWindowRect((HWND)(nint)window.Hwnd, out var rect));
        return rect;
    }
}
