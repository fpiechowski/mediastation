using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaStation.App.Platform.System;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Hosts.Native;

/// <summary>
/// The processes that belong to somebody else than a program tile (ticket 2.11): the folder of the browser profiles of MediaStation, the Moonlight
/// client, the MediaStation process and the process of the Windows desktop. <paramref name="MoonlightClient"/> gives the program that MediaStation starts now
/// (AD-29). <paramref name="DesktopShellPid"/> gives <c>null</c> when Windows names no desktop.
/// </summary>
internal sealed record ForeignProcesses(string ProfilesDir, Func<string> MoonlightClient, int OwnPid, Func<int?> DesktopShellPid);

/// <summary>The rule that says which live processes a <c>native</c> entry may adopt (AD-10), without any call to Windows.</summary>
internal static class NativeAdoption
{
    private const string ProfileSwitch = "--user-data-dir=";
    private const string DesktopExe = "explorer.exe";

    /// <summary>
    /// Roots of the live processes that the entry may adopt. A candidate has the image path <paramref name="exePath"/> (case-insensitive) and exactly
    /// the arguments <paramref name="args"/>, in order; a process whose command line <paramref name="splitArguments"/> cannot read is none. A candidate
    /// also belongs to nobody else: not a browser with a profile of MediaStation, not the Moonlight client while the registry has a <c>moonlight</c>
    /// entry, not MediaStation or a process above it, and not the Windows desktop or a process above it. The result is the candidates whose parent is not
    /// a candidate, in pid order: an app with helper processes of one image (Plex, the packaged Notepad) is adopted by its root. A helper of a foreign
    /// root is no root, and a snapshot without MediaStation (it failed) gives none.
    /// </summary>
    public static IReadOnlyList<int> Roots(
        IEnumerable<ProcessCommandLine> processes,
        IReadOnlyList<KeyValuePair<int, int>> parentOf,
        string exePath,
        IReadOnlyList<string> args,
        bool moonlightRegistered,
        ForeignProcesses foreign,
        Func<string, IReadOnlyList<string>?> splitArguments)
    {
        // Every candidate has the path and the arguments of the entry, so these three answers are the same for all of them.
        if (HasProfileIn(args, foreign.ProfilesDir)
            || (moonlightRegistered && IsSamePath(foreign.MoonlightClient(), exePath))
            || IsFileName(exePath, VersionFolder.ExeName))
        {
            return [];
        }

        var matching = new HashSet<int>();
        foreach (var process in processes)
        {
            if (IsSamePath(process.ExecutablePath, exePath)
                && splitArguments(process.CommandLine) is { } own
                && own.SequenceEqual(args, StringComparer.Ordinal))
            {
                matching.Add(process.Pid);
            }
        }

        // A snapshot without MediaStation has failed (it is empty then): nobody knows what is below a candidate.
        if (matching.Count == 0 || !parentOf.Any(pair => pair.Key == foreign.OwnPid))
        {
            return [];
        }

        // When Windows names no desktop, no explorer.exe is safe.
        var desktop = foreign.DesktopShellPid();
        if (desktop is null && IsFileName(exePath, DesktopExe))
        {
            return [];
        }

        // MediaStation, the desktop and every process above them: a stop kills the tree, and they are in it. The roots come first, so that a helper of
        // such a process does not become a root in its place.
        return ProcessRoots.Topmost(matching, parentOf)
            .Where(pid =>
            {
                var tree = WindowTreePicker.Descendants(pid, parentOf);
                return !tree.Contains(foreign.OwnPid) && !(desktop is { } shell && tree.Contains(shell));
            })
            .ToList();
    }

    private static bool IsSamePath(string path, string fullPath) =>
        ProcessRoots.TryFullPath(path, out var full) && string.Equals(full, fullPath, StringComparison.OrdinalIgnoreCase);

    private static bool IsFileName(string path, string name) => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase);

    // Every folder under the profiles, not the list of the apps: the profile of a removed page is still of MediaStation.
    private static bool HasProfileIn(IReadOnlyList<string> args, string profilesDir) =>
        ProcessRoots.TryFullPath(profilesDir, out var profiles)
        && args.Any(argument => argument.StartsWith(ProfileSwitch, StringComparison.OrdinalIgnoreCase)
            && ProcessRoots.TryFullPath(argument[ProfileSwitch.Length..], out var profile)
            && AsFolder(profile).StartsWith(AsFolder(profiles), StringComparison.OrdinalIgnoreCase));

    // With one separator at the end, so that "profiles-old" is not inside "profiles".
    private static string AsFolder(string path) => Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar;
}
