using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaStation.App.Platform.Audio;

namespace MediaStation.App.Platform.System;

/// <summary>The choice of a host app's root processes in a process snapshot, shared by <c>NativeAppHost</c> and <c>MoonlightCli</c>.</summary>
internal static class ProcessRoots
{
    /// <summary>
    /// The matching pids whose parent is not a match itself, in pid order. An app with helper processes of one image (Plex, the packaged
    /// Notepad) is adopted by its root. A repeated pid in <paramref name="parentOf"/> takes its last entry.
    /// </summary>
    public static IReadOnlyList<int> Topmost(IReadOnlySet<int> matching, IEnumerable<KeyValuePair<int, int>> parentOf)
    {
        ArgumentNullException.ThrowIfNull(matching);
        ArgumentNullException.ThrowIfNull(parentOf);

        var parents = ProcessTreeMatcher.ToParentMap(parentOf);
        return matching.Where(pid => !parents.TryGetValue(pid, out var parent) || !matching.Contains(parent)).Order().ToList();
    }

    /// <summary>The full path of <paramref name="path"/>; <c>false</c> (with an empty <paramref name="full"/>) for <c>null</c>, blank or an invalid path.</summary>
    public static bool TryFullPath(string? path, out string full)
    {
        full = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            full = Path.GetFullPath(path);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
