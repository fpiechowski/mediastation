using System;
using System.Collections.Generic;
using MediaStation.Core.Cli;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Install;

/// <summary>
/// Which processes <c>--shutdown</c> may end (AD-32), and which of them first. A process is its own only by the full path of its program:
/// <c>&lt;install root&gt;\&lt;version name&gt;\MediaStation.exe</c>. The name of a process alone never makes it one.
/// </summary>
public static class OwnProcesses
{
    public static bool IsOwn(string installRoot, string? exePath)
    {
        ArgumentNullException.ThrowIfNull(installRoot);

        var root = VersionFolder.NormalizeRoot(installRoot);
        if (root.Length == 0 || exePath is null)
        {
            return false;
        }

        var path = exePath.Replace('/', '\\');
        if (!path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Exactly two parts below the root: a deeper path, or a folder whose name is no version, is a program of somebody else.
        var parts = path[(root.Length + 1)..].Split('\\');
        return parts.Length == 2
            && VersionFolder.IsValidName(parts[0])
            && string.Equals(parts[1], VersionFolder.ExeName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True when the process is ended before the others: a supervisor (the first argument is <c>--supervise</c>), so that no child starts again.
    /// A command line that cannot be read (<c>null</c>) counts as a supervisor: to end it early costs nothing, a missed supervisor restarts its child.
    /// </summary>
    public static bool IsSupervisor(IReadOnlyList<string>? arguments) =>
        arguments is null || (arguments.Count > 0 && arguments[0] == CliArgs.SuperviseFlag);
}
