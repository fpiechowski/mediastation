using MediaStation.Core.Install;
using Microsoft.Win32;

namespace MediaStation.App.Setup;

/// <summary>The values of the "Apps" entry that MediaStation writes.</summary>
internal sealed record InstallEntryValues(string? DisplayName, string? DisplayVersion, string? DisplayIcon, string? InstallLocation);

/// <summary>
/// The "Apps" entry of the default installation (AD-32), under <see cref="InstallDefaults.EntryKey"/> of the registry root that the caller gives:
/// <c>HKCU</c> in the product, a private hive in a test. It never writes <c>UninstallString</c>: <c>--unregister</c> does not exist yet, and the key
/// belongs to the installer too.
/// </summary>
internal static class InstallEntry
{
    /// <summary>The entry, or <c>null</c> when the key is not there.</summary>
    public static InstallEntryValues? Read(RegistryKey userRegistry)
    {
        using var key = userRegistry.OpenSubKey(InstallDefaults.EntryKey);
        return key is null
            ? null
            : new InstallEntryValues(
                key.GetValue(nameof(InstallEntryValues.DisplayName)) as string,
                key.GetValue(nameof(InstallEntryValues.DisplayVersion)) as string,
                key.GetValue(nameof(InstallEntryValues.DisplayIcon)) as string,
                key.GetValue(nameof(InstallEntryValues.InstallLocation)) as string);
    }

    /// <summary>The entry that describes the version <paramref name="version"/> of the installation in <paramref name="installRoot"/>.</summary>
    public static InstallEntryValues For(string version, string exePath, string installRoot) =>
        new(InstallDefaults.DisplayName, version, exePath, installRoot);

    public static void Write(RegistryKey userRegistry, InstallEntryValues values)
    {
        using var key = userRegistry.CreateSubKey(InstallDefaults.EntryKey);
        Set(key, nameof(InstallEntryValues.DisplayName), values.DisplayName);
        Set(key, nameof(InstallEntryValues.DisplayVersion), values.DisplayVersion);
        Set(key, nameof(InstallEntryValues.DisplayIcon), values.DisplayIcon);
        Set(key, nameof(InstallEntryValues.InstallLocation), values.InstallLocation);
    }

    private static void Set(RegistryKey key, string name, string? value)
    {
        if (value is not null)
        {
            key.SetValue(name, value, RegistryValueKind.String);
        }
    }
}
