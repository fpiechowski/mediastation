using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 8.4 (AD-9): where the keyboard window sits (the stage of the shell fitted like <c>fitStage</c>) and the handle lookup the Orchestrator reads.</summary>
public class OskPlacementTests
{
    private const double StageWidth = 1920;
    private const double StageHeight = 1080;
    private const double Gutter = 112;
    private const double SafeY = 54;
    private const double PanelWidth = 1696;
    private const double PanelHeight = 332;

    private static OskPlacement Place(double width, double height) =>
        OskPlacement.Compute(width, height, StageWidth, StageHeight, Gutter, SafeY, PanelWidth, PanelHeight);

    [Theory]
    [InlineData(1920, 1080, 1.0, 0, 0)]
    [InlineData(3840, 2160, 2.0, 0, 0)]
    [InlineData(1280, 800, 0.666666666666667, 0, 40)]
    [InlineData(2560, 1080, 1.0, 320, 0)]
    public void The_panel_is_the_stage_width_minus_the_gutter_at_the_scale_and_offset_of_fit_stage(double width, double height, double scale, double stageX, double stageY)
    {
        var placement = Place(width, height);

        // The stage offsets are fixed in the data rather than recomputed with the formula under test.
        var expectedStageY = stageY;

        Assert.Equal(scale, placement.Scale, 6);
        Assert.Equal(stageX + (Gutter * scale), placement.Left, 6);
        Assert.Equal(PanelWidth * scale, placement.Width, 6);
        Assert.Equal(PanelHeight * scale, placement.Height, 6);
        Assert.Equal(expectedStageY + ((StageHeight - SafeY - PanelHeight) * scale), placement.Top, 6);

        // The bottom edge sits title-safe-y (scaled) above the bottom of the stage, and the panel is centered on the screen.
        var stageBottom = expectedStageY + (StageHeight * scale);
        Assert.Equal(SafeY * scale, stageBottom - (placement.Top + placement.Height), 6);
        Assert.Equal(width / 2, placement.Left + (placement.Width / 2), 6);
    }

    [Fact]
    public void A_wide_screen_is_letterboxed_in_x_and_a_tall_one_in_y()
    {
        var wide = Place(2560, 1080);
        var tall = Place(1280, 800);

        Assert.True(wide.Left > Gutter);
        Assert.True(tall.Top + tall.Height < 800);
        Assert.True(tall.Top > (StageHeight - SafeY - PanelHeight) * tall.Scale);
    }

    [Fact]
    public void The_lookup_knows_no_keyboard_window_until_it_is_told_and_leaves_the_shell_alone()
    {
        var managed = new ManagedWindows();
        managed.SetShell(0x500);
        var lookup = new Win32ForegroundLookup(managed);

        Assert.Equal(0, lookup.OskHwnd);
        lookup.SetOskHwnd(0x7777);

        Assert.Equal(0x7777, lookup.OskHwnd);
        Assert.Equal(0x500, lookup.ShellHwnd);
    }

    // ── Ticket 11.16 (DW-236): the panel is placed on the monitor of the shell, in the scale of that monitor ─────────────────────────────────────────────

    private const double RadiusStage = 22;

    /// <summary>Two fake monitors: A at the origin (1920x1080 DIP, scale 2), B to the right of it (1280x720 DIP, scale 1.5).</summary>
    private static readonly OskMonitor MonitorA = new(0, 0, 1920, 1080, 2);

    private static readonly OskMonitor MonitorB = new(1920, 0, 1280, 720, 1.5);

    private static OskPlacement PlaceOn(OskMonitor monitor, double panelHeight = PanelHeight) =>
        OskPlacement.OnMonitor(monitor, StageWidth, StageHeight, Gutter, SafeY, PanelWidth, panelHeight);

    [Fact]
    public void A_shell_on_the_second_monitor_puts_the_panel_on_it_in_its_scale()
    {
        var placement = PlaceOn(MonitorB);
        var scale = 2.0 / 3;

        Assert.Equal(scale, placement.Scale, 9);
        Assert.Equal(1920 + (Gutter * scale), placement.Left, 9);
        Assert.Equal((StageHeight - SafeY - PanelHeight) * scale, placement.Top, 9);
        Assert.Equal(PanelWidth * scale, placement.Width, 9);
        Assert.Equal(PanelHeight * scale, placement.Height, 9);

        // The rectangle lies inside monitor B, centered on it like the stage.
        Assert.InRange(placement.Left, MonitorB.Left, MonitorB.Left + MonitorB.Width);
        Assert.InRange(placement.Left + placement.Width, MonitorB.Left, MonitorB.Left + MonitorB.Width);
        Assert.Equal(MonitorB.Left + (MonitorB.Width / 2), placement.Left + (placement.Width / 2), 9);

        // The region is the window at the scale of B (1.5), with the corner radius scaled by the stage and by that scale: 22 * 2/3 * 1.5 = 22.
        var region = OskPlacement.RegionPx(placement, RadiusStage, MonitorB.DpiScale);
        Assert.Equal(new OskRegionPx(1696, 332, 22), region);
    }

    [Fact]
    public void A_shell_on_the_first_monitor_is_placed_and_rounded_with_its_own_scale()
    {
        var placement = PlaceOn(MonitorA);

        Assert.Equal(1.0, placement.Scale, 9);
        Assert.Equal(Gutter, placement.Left, 9);
        Assert.Equal(new OskRegionPx(3392, 664, 44), OskPlacement.RegionPx(placement, RadiusStage, MonitorA.DpiScale));
    }

    [Fact]
    public void A_shell_that_moved_between_two_shows_moves_the_next_placement_to_the_new_monitor()
    {
        var onA = PlaceOn(MonitorA);
        var onB = PlaceOn(MonitorB);

        Assert.True(onA.Left + onA.Width <= MonitorB.Left);
        Assert.True(onB.Left >= MonitorB.Left);
        Assert.NotEqual(onA.Scale, onB.Scale);
        Assert.NotEqual(
            OskPlacement.RegionPx(onA, RadiusStage, MonitorA.DpiScale),
            OskPlacement.RegionPx(onB, RadiusStage, MonitorB.DpiScale));
    }

    [Theory]
    [InlineData(1920, 1080, 1.0)]
    [InlineData(1920, 1080, 2.0)]
    [InlineData(1280, 800, 1.5)]
    [InlineData(2560, 1080, 1.25)]
    public void On_one_screen_the_monitor_of_the_shell_gives_the_placement_the_primary_screen_gave_before(double width, double height, double dpiScale)
    {
        var onMonitor = PlaceOn(new OskMonitor(0, 0, width, height, dpiScale), panelHeight: PanelHeight + 60);
        var onScreen = OskPlacement.Compute(width, height, StageWidth, StageHeight, Gutter, SafeY, PanelWidth, PanelHeight + 60);

        Assert.Equal(onScreen, onMonitor);
    }

    [Theory]
    [InlineData(0, 0, 3840, 2160, 2.0, 0, 0, 1920, 1080)]
    [InlineData(3840, 0, 5120, 720, 1.5, 2560, 0, 853.3333333333334, 480)]
    [InlineData(-1920, -100, 0, 980, 1.5, -1280, -66.66666666666667, 1280, 720)]
    [InlineData(100, 50, 1380, 770, 1.0, 100, 50, 1280, 720)]
    public void A_monitor_in_pixels_is_divided_by_the_scale_in_its_origin_and_its_size(
        int left, int top, int right, int bottom, double scale, double expectedLeft, double expectedTop, double expectedWidth, double expectedHeight)
    {
        var monitor = OskMonitor.FromPixels(left, top, right, bottom, scale);

        Assert.Equal(expectedLeft, monitor.Left, 6);
        Assert.Equal(expectedTop, monitor.Top, 6);
        Assert.Equal(expectedWidth, monitor.Width, 6);
        Assert.Equal(expectedHeight, monitor.Height, 6);
        Assert.Equal(scale, monitor.DpiScale);
    }

    [Theory]
    [InlineData(96, 1.0, 3840, 2160)]
    [InlineData(144, 1.5, 2560, 1440)]
    [InlineData(288, 3.0, 1280, 720)]
    public void A_4k_monitor_in_a_per_monitor_process_is_divided_by_the_scale_of_the_shell_at_100_150_and_300_percent(int shellDpi, double scale, double widthDip, double heightDip)
    {
        // AD-8: rcMonitor is 0,0 - 3840x2160 physical pixels, and the scale is GetDpiForWindow of the shell divided by 96.
        var monitor = OskMonitor.FromPixels(0, 0, 3840, 2160, shellDpi / 96.0);

        Assert.Equal(scale, monitor.DpiScale, 9);
        Assert.Equal(0, monitor.Left, 9);
        Assert.Equal(0, monitor.Top, 9);
        Assert.Equal(widthDip, monitor.Width, 9);
        Assert.Equal(heightDip, monitor.Height, 9);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(3.0)]
    public void The_region_in_pixels_is_the_window_in_pixels_at_each_scale(double scale)
    {
        var monitor = OskMonitor.FromPixels(0, 0, 3840, 2160, scale);

        var placement = PlaceOn(monitor);
        var region = OskPlacement.RegionPx(placement, RadiusStage, scale);

        // The region is the rectangle of the window within a pixel, so the clip measures the real region and does not fall back to the rectangle rule (ClipCornerInsetTests).
        Assert.InRange(region.Width - (placement.Width * scale), -1, 1);
        Assert.InRange(region.Height - (placement.Height * scale), -1, 1);
    }

    // ── Backlog-27 (AD-8): the step "first the monitor, then the placement" and the parking, as pure arithmetic ────────────────────────────────────────

    [Theory]
    [InlineData(1.0, 3.0, 0, 0)]
    [InlineData(1.0, 3.0, 3840, -540)]
    [InlineData(1.5, 1.0, 1920, 100)]
    [InlineData(3.0, 1.5, 0, 0)]
    public void A_window_of_another_dpi_goes_to_the_corner_of_the_monitor_in_its_own_dips(double monitorScale, double windowScale, double cornerXPx, double cornerYPx)
    {
        var monitor = new OskMonitor(cornerXPx / monitorScale, cornerYPx / monitorScale, 1920, 1080, monitorScale);

        var corner = OskPlacement.MonitorEntry(monitor, windowScale);

        // The corner in pixels is the same whatever the DPI of the window; only its DIPs follow the scale of the window.
        Assert.NotNull(corner);
        Assert.Equal(cornerXPx / windowScale, corner.Value.Left, 9);
        Assert.Equal(cornerYPx / windowScale, corner.Value.Top, 9);
        Assert.Equal(cornerXPx, corner.Value.Left * windowScale, 9);
        Assert.Equal(cornerYPx, corner.Value.Top * windowScale, 9);
    }

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(1.5, 1.5)]
    [InlineData(3.0, 3.0004)]
    [InlineData(3.0, 2.9996)]
    public void A_window_with_the_dpi_of_the_monitor_has_no_step_to_the_corner(double monitorScale, double windowScale)
    {
        Assert.Null(OskPlacement.MonitorEntry(new OskMonitor(-1920, 0, 1920, 1080, monitorScale), windowScale));
    }

    [Theory]
    [InlineData(0, 1.0, 1696)]
    [InlineData(0, 1.5, 1130.6666666666667)]
    [InlineData(0, 3.0, 565.3333333333334)]
    [InlineData(-1920, 1.0, 1696)]
    [InlineData(-1920, 1.5, 1130.6666666666667)]
    [InlineData(-3840, 3.0, 565.3333333333334)]
    public void The_parking_puts_the_right_edge_of_the_window_in_pixels_left_of_the_virtual_screen_at_each_scale(int virtualLeftPx, double windowScale, double width)
    {
        var left = OskPlacement.ParkLeft(virtualLeftPx, windowScale, width);

        Assert.Equal((virtualLeftPx / windowScale) - (2 * width), left, 9);
        var rightEdgePx = (left + width) * windowScale;
        Assert.True(rightEdgePx < virtualLeftPx, $"right edge {rightEdgePx} px, screen starts at {virtualLeftPx} px");
        Assert.Equal(virtualLeftPx - (width * windowScale), rightEdgePx, 6);
    }

    [Fact]
    public void An_unreadable_virtual_screen_parks_the_window_at_minus_32000_pixels()
    {
        var left = OskPlacement.ParkLeft(null, 1.5, 1130.6666666666667);

        Assert.Equal((-32000 / 1.5) - (2 * 1130.6666666666667), left, 9);
        Assert.True((left + 1130.6666666666667) * 1.5 < -32000);
    }

    [Fact]
    public void The_monitor_of_the_shell_wins_and_without_it_the_primary_monitor_and_without_both_a_stage_sized_monitor_at_the_dpi_of_the_window()
    {
        var shell = OskMonitor.FromPixels(3840, 0, 7680, 2160, 3.0);
        var primary = OskMonitor.FromPixels(0, 0, 1920, 1080, 1.5);

        Assert.Equal(shell, OskPlacement.ChooseMonitor(shell, primary, StageWidth, StageHeight, 1.0));
        Assert.Equal(primary, OskPlacement.ChooseMonitor(null, primary, StageWidth, StageHeight, 1.0));
        Assert.Equal(new OskMonitor(0, 0, StageWidth, StageHeight, 3.0), OskPlacement.ChooseMonitor(null, null, StageWidth, StageHeight, 3.0));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(3.0)]
    public void The_stage_sized_monitor_places_the_panel_inside_the_stage_at_each_window_dpi(double windowScale)
    {
        var monitor = OskPlacement.ChooseMonitor(null, null, StageWidth, StageHeight, windowScale);

        var placement = PlaceOn(monitor);

        Assert.Equal(1.0, placement.Scale, 9);
        Assert.Equal(Gutter, placement.Left, 9);
        Assert.InRange(placement.Left + placement.Width, 0, StageWidth);
        Assert.InRange(placement.Top + placement.Height, 0, StageHeight);
    }

    [Fact]
    public void A_change_of_the_dpi_during_the_own_placement_is_not_passed_on_and_one_outside_it_is()
    {
        var filter = new OskDpiChangeFilter();
        var raised = 0;

        filter.OnDpiChanged(() => raised++);
        filter.WhilePlacing(() => filter.OnDpiChanged(() => raised++));
        filter.OnDpiChanged(() => raised++);

        Assert.Equal(2, raised);
    }

    [Fact]
    public void The_filter_is_open_again_after_a_placement_that_throws()
    {
        var filter = new OskDpiChangeFilter();
        var raised = 0;

        Assert.Throws<InvalidOperationException>(() => filter.WhilePlacing(() => throw new InvalidOperationException("boom")));
        filter.OnDpiChanged(() => raised++);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void A_placement_on_a_monitor_of_another_dpi_moves_the_window_first_and_places_it_after_that()
    {
        var order = new List<string>();
        var monitor = OskMonitor.FromPixels(3840, 0, 7680, 2160, 3.0);

        OskPlacement.Reposition(
            monitor,
            1.0,
            (left, top) => order.Add($"move:{left}:{top}"),
            placed =>
            {
                order.Add("place");
                Assert.Equal(monitor, placed);
            });

        Assert.Equal(["move:3840:0", "place"], order);
    }

    [Fact]
    public void A_placement_on_a_monitor_of_the_same_dpi_only_places_the_window()
    {
        var order = new List<string>();
        var monitor = OskMonitor.FromPixels(0, 0, 3840, 2160, 3.0);

        OskPlacement.Reposition(monitor, 3.0, (_, _) => order.Add("move"), _ => order.Add("place"));

        Assert.Equal(["place"], order);
    }

    // ── DW-40: the screen changed under an open keyboard, so the placement is computed again for the new monitor of the shell ─────────────────────────

    [Theory]
    [InlineData(3840, 2160, 2.0)]
    [InlineData(1920, 1080, 1.0)]
    [InlineData(1280, 720, 1.0)]
    public void After_a_change_of_the_screen_the_panel_lies_inside_the_new_monitor_in_DIPs_and_in_pixels(int widthPx, int heightPx, double scale)
    {
        var monitor = OskMonitor.FromPixels(0, 0, widthPx, heightPx, scale);

        var placement = PlaceOn(monitor);
        var region = OskPlacement.RegionPx(placement, RadiusStage, monitor.DpiScale);

        Assert.True(placement.Left >= monitor.Left);
        Assert.True(placement.Top >= monitor.Top);
        Assert.True(placement.Left + placement.Width <= monitor.Left + monitor.Width);
        Assert.True(placement.Top + placement.Height <= monitor.Top + monitor.Height);
        Assert.True(region.Width <= widthPx);
        Assert.True(region.Height <= heightPx);
    }

    [Fact]
    public void The_placement_in_DIPs_is_the_same_on_3840x2160_at_200_percent_and_1920x1080_at_100_percent_and_the_region_in_pixels_follows_the_scale()
    {
        var uhd = OskMonitor.FromPixels(0, 0, 3840, 2160, 2.0);
        var hd = OskMonitor.FromPixels(0, 0, 1920, 1080, 1.0);

        var before = PlaceOn(uhd);
        var after = PlaceOn(hd);
        var back = PlaceOn(OskMonitor.FromPixels(0, 0, 3840, 2160, 2.0));

        // Both monitors are 1920x1080 DIPs, so the panel is the same in DIPs; the region in pixels is what follows the scale.
        Assert.Equal(before, back);
        Assert.Equal(before, after);
        Assert.Equal(new OskRegionPx(3392, 664, 44), OskPlacement.RegionPx(before, RadiusStage, uhd.DpiScale));
        Assert.Equal(new OskRegionPx(1696, 332, 22), OskPlacement.RegionPx(after, RadiusStage, hd.DpiScale));
    }

    [Fact]
    public void A_change_from_1920x1080_to_1280x720_at_100_percent_moves_the_panel_and_makes_it_smaller()
    {
        var hd = PlaceOn(OskMonitor.FromPixels(0, 0, 1920, 1080, 1.0));
        var smaller = PlaceOn(OskMonitor.FromPixels(0, 0, 1280, 720, 1.0));

        Assert.NotEqual(hd, smaller);
        Assert.True(smaller.Width < hd.Width);
        Assert.True(smaller.Left + smaller.Width <= 1280);
        Assert.True(smaller.Top + smaller.Height <= 720);
    }

    [Fact]
    public void The_region_is_the_window_in_pixels_and_the_radius_rounded_like_before()
    {
        // The window of 1696 x 332 DIP on a 1920 x 1080 DIP monitor at 200% (3840x2160): the pixels of the E2E of ticket 11.15 (width 3392).
        var placement = OskPlacement.Compute(1920, 1080, StageWidth, StageHeight, Gutter, SafeY, PanelWidth, PanelHeight);
        Assert.Equal(new OskRegionPx(3392, 664, 44), OskPlacement.RegionPx(placement, RadiusStage, 2));

        // Fractions round with Math.Round, as RoundCorners did before: 150.6 -> 151, 75.9 -> 76, 16.5 -> 16 (to even).
        var odd = new OskPlacement(0, 0, 100.4, 50.6, 0.5);
        Assert.Equal(new OskRegionPx(151, 76, 16), OskPlacement.RegionPx(odd, 22, 1.5));
    }
}
