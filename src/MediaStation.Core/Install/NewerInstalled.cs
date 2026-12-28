using System;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Install;

/// <summary>
/// The rule of <c>--register --check</c> (AD-32): is the version that the scheduled task runs newer than this exe. The version of the task is
/// the name of the folder of its program. A task whose program is not a <c>MediaStation.exe</c> in a version folder, or whose file is gone,
/// installs nothing newer, so it does not stop an installation.
/// </summary>
public static class NewerInstalled
{
    /// <summary>The version name of an informational version (the text without the build metadata after <c>+</c>); <c>null</c> when it is none.</summary>
    public static string? OwnVersion(string? informationalVersion)
    {
        var version = informationalVersion?.Split('+', 2)[0];
        return VersionFolder.IsValidName(version) ? version : null;
    }

    /// <param name="actionPath">The program of the action of the task, with or without quotes; <c>null</c> without a task or without one such action.</param>
    /// <param name="ownVersion">The version of this exe (<see cref="OwnVersion"/>).</param>
    /// <param name="fileExists">Does the file exist.</param>
    public static bool Is(string? actionPath, string ownVersion, Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(ownVersion);
        ArgumentNullException.ThrowIfNull(fileExists);

        if (actionPath is null)
        {
            return false;
        }

        var path = actionPath.Trim().Trim('"').Replace('/', '\\');
        var parts = path.Split('\\');
        if (parts.Length < 2 || !string.Equals(parts[^1], VersionFolder.ExeName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var version = parts[^2];
        return VersionFolder.IsValidName(version) && fileExists(path) && VersionOrder.Compare(version, ownVersion) > 0;
    }
}
