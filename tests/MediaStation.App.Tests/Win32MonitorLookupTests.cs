using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket backlog-27 (AD-8, "Przestrzeń współrzędnych"): the Win32 reads of <see cref="Win32MonitorLookup"/> that need no window, the primary monitor and the left edge of the
/// virtual screen, against the system's own numbers read in the per-monitor context. They only query the system: no window, no foreground, no input.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.15063.0")]
public class Win32MonitorLookupTests
{
    [Fact]
    public void The_primary_monitor_is_at_the_origin_and_its_size_in_pixels_is_the_size_of_the_primary_screen()
    {
        StaThread.Run(() =>
        {
            var monitor = Win32MonitorLookup.PrimaryMonitor();
            if (monitor is not { } primary)
            {
                // A session without a display (no monitor to read): the lookup answers null, which the window handles; nothing to compare.
                return;
            }

            int widthPx;
            int heightPx;
            using (PerMonitorDpiScope.Enter())
            {
                widthPx = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSCREEN);
                heightPx = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSCREEN);
            }

            Assert.Equal(0, primary.Left);
            Assert.Equal(0, primary.Top);
            Assert.True(primary.DpiScale >= 1, $"scale {primary.DpiScale}");
            Assert.Equal(widthPx, primary.Width * primary.DpiScale, 1);
            Assert.Equal(heightPx, primary.Height * primary.DpiScale, 1);
        });
    }

    [Fact]
    public void The_left_edge_of_the_virtual_screen_is_what_the_system_metric_says_in_the_per_monitor_context()
    {
        StaThread.Run(() =>
        {
            int expected;
            using (PerMonitorDpiScope.Enter())
            {
                expected = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_XVIRTUALSCREEN);
            }

            var edge = Win32MonitorLookup.VirtualScreenLeftPx();

            Assert.Equal(expected, edge);
            Assert.True(edge <= 0, $"the primary monitor is at 0, so the virtual screen starts at 0 or left of it, not at {edge}");
        });
    }
}
