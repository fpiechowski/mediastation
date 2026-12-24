using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>
/// The effective order of the tiles (AD-24): the registry, with the tiles of each tab in the order of <c>order.&lt;category&gt;</c>. One rule for the
/// snapshot, the <c>settings</c> message and the check of a request.
/// </summary>
public static class TileOrder
{
    /// <summary>
    /// A stable sort: the key is the place of the <c>appId</c> in the list of its own tab, and a tile with no place goes after the placed ones, in the
    /// order of the registry. An <c>appId</c> of the list that the tab does not have counts for nothing.
    /// </summary>
    public static IEnumerable<T> Apply<T>(
        IEnumerable<T> tiles,
        Func<T, string> appId,
        Func<T, AppCategory> category,
        IReadOnlyDictionary<AppCategory, IReadOnlyList<string>> order)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        ArgumentNullException.ThrowIfNull(appId);
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(order);

        var places = new Dictionary<(AppCategory, string), int>();
        foreach (var (tab, list) in order)
        {
            for (var place = 0; place < list.Count; place++)
            {
                places.TryAdd((tab, list[place]), place);
            }
        }

        return tiles.OrderBy(tile => places.GetValueOrDefault((category(tile), appId(tile)), int.MaxValue));
    }
}
