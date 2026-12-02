using System;

namespace MediaStation.App.Shell;

/// <summary>
/// A monitor as the keyboard window needs it (AD-9, ticket 11.16, DW-236; AD-8 "Przestrzeń współrzędnych"): its rectangle in DIPs of the scale of the monitor of the shell,
/// and <paramref name="DpiScale"/>, that scale (1 = 96 dpi): the scale of the window of the shell that stands on it (for the primary monitor taken without a shell window,
/// the effective DPI of the monitor itself). App is PerMonitorV2, so a WPF window has the DPI of its
/// own monitor, and the rectangle is in the space of the <c>Left</c> and <c>Top</c> of a window of that DPI. A window with another DPI first moves to the corner of the
/// monitor, so that WPF takes the DPI of the monitor (<see cref="MonitorEntry"/>), and only then is placed (<see cref="Reposition"/>). A plain value, so the placement is
/// tested with fake monitors.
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

    /// <summary>The largest difference of two DPI scales that still counts as the same scale: a 96 dpi step is 0.01, so this only absorbs rounding.</summary>
    private const double SameScaleTolerance = 0.001;

    /// <summary>
    /// Where a window of <paramref name="windowDpiScale"/> has to stand so that WPF gives it the DPI of <paramref name="monitor"/> (AD-8, <c>Shell/OskWindow</c>): the top
    /// left corner of the monitor, in the DIPs of the window (the pixels of the corner, <c>monitor.Left × monitor.DpiScale</c>, divided by the scale of the window), or
    /// <c>null</c> when the window already has the scale of the monitor and needs no such step. Pure, so a test can pin it.
    /// </summary>
    internal static (double Left, double Top)? MonitorEntry(OskMonitor monitor, double windowDpiScale)
    {
        if (Math.Abs(windowDpiScale - monitor.DpiScale) <= SameScaleTolerance)
        {
            return null;
        }

        return (monitor.Left * monitor.DpiScale / windowDpiScale, monitor.Top * monitor.DpiScale / windowDpiScale);
    }

    /// <summary>
    /// The <c>Left</c> that parks a window of <paramref name="windowDpiScale"/> and <paramref name="width"/> (DIPs of that scale) beyond the left edge of every screen
    /// (AD-8, <c>Shell/OskWindow</c>): the left edge of the virtual screen in physical pixels, <paramref name="virtualLeftPx"/>, in the DIPs of the window, minus two
    /// widths, so the right edge of the window in pixels lies left of <paramref name="virtualLeftPx"/>. Pure, so a test can pin it for a negative edge too.
    /// </summary>
    internal static double ParkLeft(int? virtualLeftPx, double windowDpiScale, double width) => ((virtualLeftPx ?? OffEveryScreenPx) / windowDpiScale) - (2 * width);

    /// <summary>The coordinate Windows gives a minimized window: off every screen, so <see cref="ParkLeft"/> uses it when the virtual screen cannot be read.</summary>
    internal const int OffEveryScreenPx = -32000;

    /// <summary>
    /// The monitor the panel is placed on (AD-8, <c>Shell/OskWindow</c>): the monitor of the shell when it is known, else the primary monitor of the system, else a monitor
    /// of the stage size, at the DPI of the window, at the origin. The last step is for both Win32 reads failing at once; the stage is 1920x1080, so the window still has a
    /// known size and grows upward for the variants row. Never the primary-screen sizes of WPF, which are DIPs of the system DPI, not of the window.
    /// </summary>
    internal static OskMonitor ChooseMonitor(OskMonitor? shell, OskMonitor? primary, double stageWidth, double stageHeight, double windowDpiScale) =>
        shell ?? primary ?? new OskMonitor(0, 0, stageWidth, stageHeight, windowDpiScale);

    /// <summary>
    /// The two steps of a placement on <paramref name="monitor"/> in their order (AD-8, <c>Shell/OskWindow</c>): <paramref name="moveTo"/> with <see cref="MonitorEntry"/>
    /// when the window has another DPI than the monitor, then always <paramref name="place"/> with the monitor. The window cannot be sized in the DIPs of the monitor
    /// until WPF has taken its DPI, so the move goes first; at an equal DPI there is no move. Kept apart from the window so the order is tested without one.
    /// </summary>
    internal static void Reposition(OskMonitor monitor, double windowDpiScale, Action<double, double> moveTo, Action<OskMonitor> place)
    {
        ArgumentNullException.ThrowIfNull(moveTo);
        ArgumentNullException.ThrowIfNull(place);

        if (MonitorEntry(monitor, windowDpiScale) is { } corner)
        {
            moveTo(corner.Left, corner.Top);
        }

        place(monitor);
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

/// <summary>
/// Tells a change of the DPI of the keyboard window that the system caused (the scale of its monitor changed in the session, AD-8) from the one the window caused itself
/// while it was placing itself on a monitor (<see cref="OskPlacement.Reposition"/> moves it to the corner of the monitor so that WPF takes its DPI). Only the first goes on:
/// the placement that follows the second one is already running, and the event would give a second <c>Reposition</c> and a second <c>oskRepositioned</c> entry.
/// A plain object, so the rule is tested without a window.
/// </summary>
internal sealed class OskDpiChangeFilter
{
    private bool _placing;

    /// <summary>Runs <paramref name="placement"/>; changes of the DPI reported meanwhile are the window's own, and the flag is cleared even when it throws.</summary>
    public void WhilePlacing(global::System.Action placement)
    {
        ArgumentNullException.ThrowIfNull(placement);

        _placing = true;
        try
        {
            placement();
        }
        finally
        {
            _placing = false;
        }
    }

    /// <summary>A change of the DPI of the window: <paramref name="raise"/> runs unless the window is placing itself.</summary>
    public void OnDpiChanged(global::System.Action raise)
    {
        ArgumentNullException.ThrowIfNull(raise);

        if (!_placing)
        {
            raise();
        }
    }
}
