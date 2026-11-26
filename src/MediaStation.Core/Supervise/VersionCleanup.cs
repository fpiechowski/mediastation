using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaStation.Core.Supervise;

/// <summary>A folder the cleanup left alone although it is old or rejected, and why (<see cref="VersionCleanup.ProcessRunning"/>, <see cref="VersionCleanup.ProcessPathUnknown"/>).</summary>
public sealed record CleanupSkip(string Version, string Reason);

/// <summary>The result of <see cref="VersionCleanup.Plan"/>: the current and the previous version, the folders to delete and the folders left alone on purpose.</summary>
public sealed record CleanupPlan(string Current, string? Previous, IReadOnlyList<string> Remove, IReadOnlyList<CleanupSkip> Skipped);

/// <summary>
/// Which version folders the supervisor deletes after a good start (AD-17, ticket 11.12): C is the current version, P the previous one, the highest version
/// below C that is not on the list of rejected versions. A folder is deleted when it is neither C nor P and is below C or rejected. A higher version that is
/// not rejected stays (an unpacked update, or the way back after a downgrade). The guard: nothing is deleted under a folder with a live process, and nothing
/// at all when the path of a MediaStation process is unknown. Pure: no disk, no processes.
/// </summary>
public static class VersionCleanup
{
    public const string ProcessRunning = "processRunning";
    public const string ProcessPathUnknown = "processPathUnknown";

    /// <param name="folderNames">The direct subfolders of the install root (names that are not version names are ignored).</param>
    /// <param name="busyVersions">The names of the version folders a live process runs from.</param>
    /// <param name="pathsUnknown">True when a MediaStation process has no readable path.</param>
    public static CleanupPlan Plan(
        string currentVersion,
        IEnumerable<string> folderNames,
        IReadOnlyList<RejectedVersion> rejected,
        IReadOnlyCollection<string> busyVersions,
        bool pathsUnknown)
    {
        ArgumentNullException.ThrowIfNull(currentVersion);
        ArgumentNullException.ThrowIfNull(folderNames);
        ArgumentNullException.ThrowIfNull(rejected);
        ArgumentNullException.ThrowIfNull(busyVersions);

        var candidates = folderNames.Where(VersionFolder.IsValidName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var valid = VersionFolder.IsValidName(currentVersion);

        // Without a valid current version nothing can be older or "previous": delete nothing.
        string? previous = null;
        if (valid)
        {
            foreach (var name in candidates)
            {
                if (VersionOrder.Compare(name, currentVersion) < 0
                    && !RejectedVersions.Contains(rejected, name)
                    && (previous is null || VersionOrder.Compare(name, previous) > 0))
                {
                    previous = name;
                }
            }
        }

        var remove = new List<string>();
        var skipped = new List<CleanupSkip>();
        foreach (var name in candidates.Where(name => valid
            && !Same(name, currentVersion)
            && !(previous is not null && Same(name, previous))
            && (VersionOrder.Compare(name, currentVersion) < 0 || RejectedVersions.Contains(rejected, name))))
        {
            if (pathsUnknown)
            {
                skipped.Add(new CleanupSkip(name, ProcessPathUnknown));
            }
            else if (busyVersions.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                skipped.Add(new CleanupSkip(name, ProcessRunning));
            }
            else
            {
                remove.Add(name);
            }
        }

        return new CleanupPlan(currentVersion, previous, remove, skipped);
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
