using System;

namespace MediaStation.App.Shell;

/// <summary>
/// A monitor as the keyboard window needs it (AD-9, ticket 11.16, DW-236): its rectangle in DIPs, in the space of the WPF <c>Left</c> and <c>Top</c> of a window of this
/// process, and <paramref name="DpiScale"/>, the scale (1 = 96 dpi) of the window of the shell that stands on it. A plain value, so the placement is tested with
/// fake monitors.
/// </summary>
public readonly record struct OskMonitor(double Left, double Top, double Width, double Height, double DpiScale)
{
    /// <summary>
    /// The monitor of the rectangle <paramref name="left"/>, <paramref name="top"/>, <paramref name="right"/>, <paramref name="bottom"/> in pixels (<c>rcMonitor</c>)
    /// at <paramref name="scale"/> (<c>GetDpiForWindow</c> of the shell window divided by the DPI of 100%, which the Win32 adapter knows): every coordinate, the origin
    /// too, divided by the scale. Pure, so a test can pin it for an origin that is not 0 and for a negative one.
    /// </summary>
    internal static OskMonitor FromPixels(int left, int top, int right, int bottom, double scale)
    {
        return new OskMonitor(left / scale, top / scale, (right - left) / scale, (bottom - top) / scale, scale);
    }
}

/// <summary>The rounded region of the keyboard window in device pixels: its size and the radius of its corners (<see cref="OskPlacement.RegionPx"/>).</summary>
public readonly record struct OskRegionPx(int Width, int Height, int Radius);

/// <summary>Where the keyboard window sits on the screen, in DIPs, and the scale of the stage it was computed from.</summary>
public readonly record struct OskPlacement(double Left, double Top, double Width, double Height, double Scale)
{
    /// <summary>
    /// The placement of the panel on a <paramref name="screenWidth"/> x <paramref name="screenHeight"/> screen (AD-9): the same arithmetic as <c>fitStage</c> in
    /// <c>web/shell</c> (the largest stage that fits, centered; <c>scale = min(w / stageWidth, h / stageHeight)</c>), then the panel is the stage width minus the
    /// gutter on each side, with its bottom <paramref name="safeY"/> stage pixels above the bottom of the stage. Pure, so a test can pin it.
    /// </summary>
    public static OskPlacement Compute(
        double screenWidth,
        double screenHeight,
        double stageWidth,
        double stageHeight,
        double gutter,
        double safeY,
        double panelWidth,
        double panelHeight)
    {
        var scale = Math.Min(screenWidth / stageWidth, screenHeight / stageHeight);
        var stageX = (screenWidth - (stageWidth * scale)) / 2;
        var stageY = (screenHeight - (stageHeight * scale)) / 2;
        return new OskPlacement(
            stageX + (gutter * scale),
            stageY + ((stageHeight - safeY - panelHeight) * scale),
            panelWidth * scale,
            panelHeight * scale,
            scale);
    }

    /// <summary>
    /// The placement of the panel on <paramref name="monitor"/> (the monitor of the shell, DW-236): <see cref="Compute"/> on the size of the monitor, moved by its
    /// <see cref="OskMonitor.Left"/> and <see cref="OskMonitor.Top"/>. On the primary monitor at the origin it equals <see cref="Compute"/> on the primary screen.
    /// </summary>
    public static OskPlacement OnMonitor(
        OskMonitor monitor,
        double stageWidth,
        double stageHeight,
        double gutter,
        double safeY,
        double panelWidth,
        double panelHeight)
    {
        var placement = Compute(monitor.Width, monitor.Height, stageWidth, stageHeight, gutter, safeY, panelWidth, panelHeight);
        return placement with { Left = placement.Left + monitor.Left, Top = placement.Top + monitor.Top };
    }

    /// <summary>
    /// The region of the window of <paramref name="placement"/> in device pixels at <paramref name="dpiScale"/> (the scale of the monitor the window stands on, not of
    /// the place it was parked at): the size of the window and the radius <paramref name="radiusStage"/> (a stage pixel value) scaled by the stage and by the DPI, all
    /// rounded to whole pixels. Pure arithmetic of what <c>RoundCorners</c> asked the system for before DW-236, now with the right scale.
    /// </summary>
    public static OskRegionPx RegionPx(OskPlacement placement, double radiusStage, double dpiScale) =>
        new(
            (int)Math.Round(placement.Width * dpiScale),
            (int)Math.Round(placement.Height * dpiScale),
            (int)Math.Round(radiusStage * placement.Scale * dpiScale));
}
