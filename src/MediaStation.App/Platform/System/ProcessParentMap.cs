using System;
using System.Collections.Generic;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The <c>pid → ppid</c> map of a process snapshot, shared by <see cref="ProcessRoots"/> and the audio layer
/// (<c>ProcessTreeMatcher.ToParentMap</c>), so the host layer does not depend on the audio layer (ticket 11.20, F10).
/// </summary>
internal static class ProcessParentMap
{
    /// <summary>The map of <paramref name="pairs"/> (<c>pid → ppid</c>); a repeated <c>pid</c> takes its last entry.</summary>
    public static IReadOnlyDictionary<int, int> From(IEnumerable<KeyValuePair<int, int>> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);

        var map = new Dictionary<int, int>();
        foreach (var (pid, parent) in pairs)
        {
            map[pid] = parent;
        }

        return map;
    }
}
