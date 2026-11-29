using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 11.16 (AD-9, DW-236): the real keyboard window is placed on the monitor of the shell and rounded in the scale of that monitor. The second monitor and a
/// mixed DPI are fakes (the seam <c>ShellMonitor</c>; there is one screen on the machine of the tests), and the window sits off every screen, so only the real
/// Win32 calls are real: the region of the window and the lookup of the monitor of a window.
/// </summary>
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
public class OskWindowPlacementTests
{
    /// <summary>The fake monitors: A is the primary one in size and scale 2, B lies to the right of the whole desktop with another size and scale.</summary>
    private static readonly OskMonitor MonitorA = new(0, 0, 1920, 1080, 2);

    private static readonly OskMonitor MonitorB = new(7000, 300, 1280, 720, 1.5);

    private static double Number(Window window, string key) => (double)window.FindResource(key);

    private static OskPlacement Expected(Window window, OskMonitor monitor) =>
        OskPlacement.OnMonitor(
            monitor,
            Number(window, "OskStageWidth"),
            Number(window, "OskStageHeight"),
            Number(window, "OskGutter"),
            Number(window, "OskSafeY"),
            Number(window, "OskPanelWidth"),
            Number(window, "OskPanelHeight"));

    private static OskRegionPx ExpectedRegion(Window window, OskPlacement placement, OskMonitor monitor) =>
        OskPlacement.RegionPx(placement, ((CornerRadius)window.FindResource("OskPanelRadius")).TopLeft, monitor.DpiScale);

    /// <summary>Runs <paramref name="body"/> with a keyboard window that has its handle (and so its chrome and region) and is closed afterwards.</summary>
    private static void WithWindow(Action<OskWindow, RecordingLog> body)
    {
        StaThread.Run(() =>
        {
            var log = new RecordingLog();
            var window = new OskWindow(log);
            try
            {
                window.CreateHandle();
                body(window, log);
            }
            finally
            {
                window.Close();
            }
        });
    }

    /// <summary>WPF snaps the position and the size of a window to whole device pixels, so a DIP value is right within one device pixel (at most 1 DIP at 100%).</summary>
    private static void Near(double expected, double actual) => Assert.InRange(actual, expected - 1, expected + 1);

    private static RECT RegionBox(OskWindow window)
    {
        var kind = PInvoke.GetWindowRgnBox(new HWND((nint)window.Hwnd), out var box);
        Assert.NotEqual(0, (int)kind);
        return box;
    }

    [Fact]
    public void A_shell_on_a_second_monitor_puts_the_window_on_it_and_rounds_it_in_the_scale_of_that_monitor()
    {
        WithWindow((window, log) =>
        {
            window.ShellMonitor = () => MonitorB;

            window.Reposition();

            var expected = Expected(window, MonitorB);
            Near(expected.Left, window.Left);
            Near(expected.Top, window.Top);
            Near(expected.Width, window.Width);
            Near(expected.Height, window.Height);
            Assert.True(window.Left >= MonitorB.Left && window.Left + window.Width <= MonitorB.Left + MonitorB.Width);

            // The region is the size of the window in the pixels of monitor B, not of the screen the window was parked at.
            var region = ExpectedRegion(window, expected, MonitorB);
            var box = RegionBox(window);
            Assert.InRange(box.right - box.left, region.Width - 1, region.Width + 1);
            Assert.InRange(box.bottom - box.top, region.Height - 1, region.Height + 1);
            Assert.Empty(log.Entries);
        });
    }

    [Fact]
    public void A_shell_that_moved_between_two_shows_moves_the_window_and_its_region_with_it()
    {
        WithWindow((window, _) =>
        {
            var monitor = MonitorA;
            window.ShellMonitor = () => monitor;

            window.Reposition();
            var firstLeft = window.Left;
            var firstBox = RegionBox(window);
            monitor = MonitorB;
            window.Reposition();

            Near(Expected(window, MonitorA).Left, firstLeft);
            Near(Expected(window, MonitorB).Left, window.Left);
            Assert.NotEqual(firstLeft, window.Left);
            var secondBox = RegionBox(window);
            Assert.NotEqual(firstBox.right - firstBox.left, secondBox.right - secondBox.left);
        });
    }

    [Fact]
    public void Without_a_seam_the_window_takes_the_primary_screen_and_logs_nothing()
    {
        WithWindow((window, log) =>
        {
            window.Reposition();

            var expected = OskPlacement.Compute(
                SystemParameters.PrimaryScreenWidth,
                SystemParameters.PrimaryScreenHeight,
                Number(window, "OskStageWidth"),
                Number(window, "OskStageHeight"),
                Number(window, "OskGutter"),
                Number(window, "OskSafeY"),
                Number(window, "OskPanelWidth"),
                Number(window, "OskPanelHeight"));
            Near(expected.Left, window.Left);
            Near(expected.Top, window.Top);
            Near(expected.Width, window.Width);
            Near(expected.Height, window.Height);
            var dpi = VisualTreeHelper.GetDpi(window).DpiScaleX;
            var box = RegionBox(window);
            Assert.InRange(box.right - box.left, (int)Math.Round(expected.Width * dpi) - 1, (int)Math.Round(expected.Width * dpi) + 1);
            Assert.Empty(log.Entries);
        });
    }

    [Fact]
    public void An_unknown_monitor_is_the_primary_screen_and_one_warn_for_each_change_into_that_state()
    {
        WithWindow((window, log) =>
        {
            OskMonitor? monitor = null;
            window.ShellMonitor = () => monitor;

            window.Reposition();
            var onPrimary = window.Left;
            window.Reposition();

            var first = Assert.Single(log.Entries);
            Assert.Equal(LogLevel.Warn, first.Level);
            Assert.Equal("osk", first.Src);
            Assert.Equal("oskMonitorUnavailable", first.Msg);
            Assert.Null(first.Data);

            monitor = MonitorB;
            window.Reposition();
            Assert.Single(log.Entries);
            Assert.NotEqual(onPrimary, window.Left);

            monitor = null;
            window.Reposition();
            window.Reposition();
            Assert.Equal(["oskMonitorUnavailable", "oskMonitorUnavailable"], log.Messages());
            Near(onPrimary, window.Left);
        });
    }

    [Fact]
    public void A_seam_that_throws_is_an_unknown_monitor_and_does_not_stop_the_show()
    {
        WithWindow((window, log) =>
        {
            window.ShellMonitor = () => throw new InvalidOperationException("no monitor");

            window.Reposition();

            Assert.Equal(["oskMonitorUnavailable"], log.Messages());
            Assert.True(window.Width > 0);
        });
    }

    [Fact]
    public void The_monitor_of_a_window_at_the_origin_is_the_primary_screen_in_dips_with_the_scale_of_the_window()
    {
        StaThread.Run(() =>
        {
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                ShowInTaskbar = false,
                ShowActivated = false,
                Left = 0,
                Top = 0,
                Width = 200,
                Height = 100,
            };
            try
            {
                var hwnd = new WindowInteropHelper(window).EnsureHandle().ToInt64();

                var monitor = Win32MonitorLookup.MonitorOf(hwnd);

                Assert.NotNull(monitor);
                Assert.Equal(VisualTreeHelper.GetDpi(window).DpiScaleX, monitor.Value.DpiScale, 6);
                Assert.Equal(0, monitor.Value.Left, 6);
                Assert.Equal(0, monitor.Value.Top, 6);
                Assert.InRange(monitor.Value.Width, SystemParameters.PrimaryScreenWidth - 1, SystemParameters.PrimaryScreenWidth + 1);
                Assert.InRange(monitor.Value.Height, SystemParameters.PrimaryScreenHeight - 1, SystemParameters.PrimaryScreenHeight + 1);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void No_handle_and_a_handle_of_no_window_give_an_unknown_monitor()
    {
        Assert.Null(Win32MonitorLookup.MonitorOf(0));
        Assert.Null(Win32MonitorLookup.MonitorOf(0x1));
    }
}
