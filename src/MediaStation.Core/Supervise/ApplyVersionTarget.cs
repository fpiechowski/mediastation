using System;
using System.Linq;
using MediaStation.Core.Config;

namespace MediaStation.Core.Supervise;

/// <summary>
/// Whether a path names a version folder this installation may switch to (AD-17: the new version comes from the install
/// root of the running exe). Pure: the only I/O is the injected <c>fileExists</c>. Core does not use
/// <c>System.IO.Path</c> (AD-3), so the path is normalised by hand: <c>/</c> becomes <c>\</c>, trailing <c>\</c> is cut, and
/// a <c>.</c> or <c>..</c> segment is refused.
/// </summary>
public abstract record ApplyVersionTarget
{
    private ApplyVersionTarget()
    {
    }

    public sealed record Accepted(string Version, string VersionDir, string ExePath) : ApplyVersionTarget;

    public sealed record Rejected(string Reason) : ApplyVersionTarget;

    public const string NotInstalled = "notInstalled";
    public const string NotAbsolute = "notAbsolute";
    public const string NotInInstallRoot = "notInInstallRoot";
    public const string InvalidVersionName = "invalidVersionName";
    public const string SameVersion = "sameVersion";
    public const string NoExe = "noExe";

    /// <param name="rejectCurrent">
    /// True when the caller knows the current version (the supervisor, the child); false for <c>--apply-version</c>, which may run
    /// from the exe of any version.
    /// </param>
    public static ApplyVersionTarget Resolve(string path, InstallContext? install, Func<string, bool> fileExists, bool rejectCurrent = true)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(fileExists);

        if (install is null)
        {
            return new Rejected(NotInstalled);
        }

        if (!WindowsPaths.IsFullyQualified(path))
        {
            return new Rejected(NotAbsolute);
        }

        var normalized = Normalize(path);
        var root = Normalize(install.InstallRoot);
        var segments = normalized.Split('\\');
        if (segments.Any(static segment => segment is "." or ".."))
        {
            return new Rejected(NotInInstallRoot);
        }

        var cut = normalized.LastIndexOf('\\');
        if (cut <= 0 || !string.Equals(normalized[..cut], root, StringComparison.OrdinalIgnoreCase))
        {
            return new Rejected(NotInInstallRoot);
        }

        var version = normalized[(cut + 1)..];
        if (!VersionFolder.IsValidName(version))
        {
            return new Rejected(InvalidVersionName);
        }

        if (rejectCurrent && string.Equals(version, install.CurrentVersion, StringComparison.OrdinalIgnoreCase))
        {
            return new Rejected(SameVersion);
        }

        var exePath = normalized + "\\" + VersionFolder.ExeName;
        return fileExists(exePath) ? new Accepted(version, normalized, exePath) : new Rejected(NoExe);
    }

    private static string Normalize(string path) => path.Replace('/', '\\').TrimEnd('\\');
}
