using System;

namespace MediaStation.App.Shell;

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
}
