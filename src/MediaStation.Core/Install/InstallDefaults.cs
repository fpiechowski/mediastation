using System;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Install;

/// <summary>
/// The names of an installation that the account has once (AD-32): the default install folder and task, the shutdown event, and the
/// "Apps" entry and shortcut. <c>--register</c> and the running app write the entry and the shortcut only for the default installation.
/// </summary>
public static class InstallDefaults
{
    public const string TaskName = "MediaStation";

    /// <summary>The named event that <c>--shutdown</c> sets; the supervisor and the app wait for it.</summary>
    public const string ShutdownEventName = @"Local\MediaStation.Shutdown";

    /// <summary>The key of the "Apps" entry under <c>HKCU</c>: the key that Inno Setup uses for the AppId <c>MediaStation</c>, so there is one entry.</summary>
    public const string EntryKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MediaStation_is1";

    public const string DisplayName = "MediaStation";

    /// <summary>The file of the shortcut in the Start menu.</summary>
    public const string ShortcutFile = "MediaStation.lnk";

    public static string InstallRoot(string localApplicationData)
    {
        ArgumentNullException.ThrowIfNull(localApplicationData);

        return localApplicationData.TrimEnd('\\', '/') + @"\Programs\MediaStation";
    }

    /// <summary>True only for the default install folder together with the default task (Windows ignores the case of both).</summary>
    public static bool IsDefault(string installRoot, string? taskName, string localApplicationData)
    {
        ArgumentNullException.ThrowIfNull(installRoot);

        return string.Equals(taskName, TaskName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(
                VersionFolder.NormalizeRoot(installRoot),
                VersionFolder.NormalizeRoot(InstallRoot(localApplicationData)),
                StringComparison.OrdinalIgnoreCase);
    }
}
