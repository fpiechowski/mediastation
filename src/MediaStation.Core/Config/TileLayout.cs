using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Config;

/// <summary>
/// The default places of the computers of Moonlight between the entries of the registry (AD-29). The order of the user goes over it (<see cref="TileOrder"/>).
/// </summary>
public static class TileLayout
{
    /// <summary>
    /// The entries of the registry with the computers: a computer comes after every entry, and a new one at the end. With the built-in registry the
    /// <see cref="MoonlightComputer.Leading"/> computers stand before the tile of the whole Moonlight application.
    /// </summary>
    public static IReadOnlyList<T> Arrange<T>(
        IReadOnlyList<T> apps, IReadOnlyList<MoonlightComputer> computers, Func<MoonlightComputer, T> tile, Func<T, bool> isWholeApp, bool builtInRegistry)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(computers);
        ArgumentNullException.ThrowIfNull(tile);
        ArgumentNullException.ThrowIfNull(isWholeApp);

        if (computers.Count == 0)
        {
            return apps;
        }

        var whole = -1;
        for (var i = 0; builtInRegistry && i < apps.Count && whole < 0; i++)
        {
            whole = isWholeApp(apps[i]) ? i : -1;
        }

        var tiles = new List<T>(apps);
        if (whole >= 0)
        {
            tiles.InsertRange(whole, computers.Where(static computer => computer.Leading).Select(tile));
        }

        tiles.AddRange(computers.Where(computer => whole < 0 || !computer.Leading).Select(tile));
        return tiles;
    }
}
