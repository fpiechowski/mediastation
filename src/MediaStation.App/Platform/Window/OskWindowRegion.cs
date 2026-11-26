using System;
using System.Collections.Generic;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The rounded region of the keyboard window with the result of every call checked (AD-9, ticket 11.16, DW-236). <c>SetWindowRgn</c> takes the region over only when it
/// succeeds; when it returns 0 the region still belongs to the caller, so it is deleted here, and a region that was never created leaves nothing to delete. Either
/// failure is one <c>warn oskWindowRegionFailed</c> with the <c>step</c> (<c>create</c>, <c>set</c>) and, for <c>set</c>, <c>released</c> (the result of the delete); the window then
/// keeps the region it had (square corners on the first show) and nothing else changes. No Win32 here: the three calls come in as delegates, so the three outcomes are tested with fakes.
/// </summary>
internal static class OskWindowRegion
{
    /// <summary>Source of the keyboard log entries; the same as <c>WindowOskPort.Src</c> (a test pins the two together).</summary>
    public const string Src = "osk";

    /// <summary>
    /// Creates the region of <paramref name="widthPx"/> × <paramref name="heightPx"/> device pixels with corners of <paramref name="radiusPx"/> and hands it to the
    /// window. A width or height of 0 or less does nothing. <paramref name="create"/> takes the rectangle (left, top, right, bottom; inclusive-exclusive, hence +1
    /// on the far edges) and the two diameters of the corner ellipse and returns the region or 0; <paramref name="set"/> returns whether the system took the region
    /// over; <paramref name="delete"/> returns whether the region was released.
    /// </summary>
    public static void Apply(
        int widthPx,
        int heightPx,
        int radiusPx,
        Func<int, int, int, int, int, int, nint> create,
        Func<nint, bool> set,
        Func<nint, bool> delete,
        ILog log)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(delete);
        ArgumentNullException.ThrowIfNull(log);

        if (widthPx <= 0 || heightPx <= 0)
        {
            return;
        }

        var region = create(0, 0, widthPx + 1, heightPx + 1, radiusPx * 2, radiusPx * 2);
        if (region == 0)
        {
            log.Warn(Src, "oskWindowRegionFailed", new Dictionary<string, object?> { ["step"] = "create" });
            return;
        }

        if (set(region))
        {
            // The system owns the region now.
            return;
        }

        var released = delete(region);
        log.Warn(Src, "oskWindowRegionFailed", new Dictionary<string, object?> { ["step"] = "set", ["released"] = released });
    }
}
