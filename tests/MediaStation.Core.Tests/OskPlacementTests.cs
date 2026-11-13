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
}
