using System;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The corner inset of the cursor clip (ticket 8.22, AD-8 "Narożniki"): how far the clip is drawn in from each side of the keyboard window rectangle so that
/// its four corner pixels lie in the window region. The rectangle reaches the corners of the rounded window that are outside the region; a cursor standing
/// there is over the page underneath, whose thumbnail under the window would start its hover preview (DW-288). The region is convex, so a clip whose four
/// corners are in it lies in the window as a whole. No Win32: the region test is the <c>inRegion</c> seam, in window coordinates.
/// </summary>
internal static class ClipCornerInset
{
    /// <summary>
    /// The smallest <c>d</c> in <c>0..min(width, height) / 4</c> for which the four corner pixels of the rectangle drawn in by <c>d</c> on every side,
    /// <c>(d,d)</c>, <c>(width-1-d,d)</c>, <c>(d,height-1-d)</c> and <c>(width-1-d,height-1-d)</c>, are all in the region (<paramref name="inRegion"/> takes
    /// window coordinates). <c>0</c> when no such <c>d</c> exists, so the caller keeps the whole rectangle (the click rule of ticket 8.18 holds the corners then).
    /// </summary>
    internal static int Of(int width, int height, Func<int, int, bool> inRegion)
    {
        ArgumentNullException.ThrowIfNull(inRegion);
        if (width <= 0 || height <= 0)
        {
            return 0;
        }

        var limit = Math.Min(width, height) / 4;
        for (var d = 0; d <= limit; d++)
        {
            if (inRegion(d, d)
                && inRegion(width - 1 - d, d)
                && inRegion(d, height - 1 - d)
                && inRegion(width - 1 - d, height - 1 - d))
            {
                return d;
            }
        }

        return 0;
    }
}
