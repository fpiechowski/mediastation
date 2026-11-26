using MediaStation.Core.Supervise;

namespace MediaStation.Core.Update;

/// <summary>
/// Whether this process checks for updates at all (AD-17, ticket 11.13). Only the supervised main run of an installed exe does: an exe without <c>install.json</c>
/// has no version folders to unpack into, and a build against the dev server must never replace anything. The caller gives the facts; the decision is pure.
/// </summary>
public static class UpdateGate
{
    public const string NotInstalled = "notInstalled";

    public const string DevServer = "devServer";

    public const string CurrentVersionInvalid = "currentVersionInvalid";

    /// <summary>The reason the Updater stays off, or <c>null</c> when it may run.</summary>
    public static string? Reason(InstallContext? install, bool devServer)
    {
        if (install is null)
        {
            return NotInstalled;
        }

        if (devServer)
        {
            return DevServer;
        }

        return VersionFolder.IsValidName(install.CurrentVersion) ? null : CurrentVersionInvalid;
    }
}
