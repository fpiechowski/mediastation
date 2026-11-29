using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MediaStation.App.Platform.System;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>
/// The version folders of the install root on the disk (AD-17, ticket 11.12): the adapter of <see cref="IVersionFolders"/>. The guard of the cleanup lives here and
/// in <see cref="VersionCleanup"/>: a folder is listed only when it is a plain directory (no junction or symbolic link), a folder counts as busy when the image of any live
/// process lies under it (WMI through <see cref="ProcessImagePaths"/>; a name proves nothing), a MediaStation process without a readable path makes the whole answer
/// "unknown", and <see cref="Delete"/> accepts only a folder with a version name that lies directly in the install root of this store.
/// </summary>
public sealed class VersionFolderStore : IVersionFolders
{
    private readonly string? _installRoot;
    private readonly Func<IReadOnlyList<KeyValuePair<int, string>>> _imagePaths;
    private readonly Func<IReadOnlyCollection<int>> _mediaStationPids;

    /// <param name="installRoot">The install root of the running exe; <c>null</c> without <c>install.json</c>, and then nothing can be deleted.</param>
    /// <param name="imagePaths">Pairs <c>(pid, image path)</c> of the live processes; WMI by default.</param>
    /// <param name="mediaStationPids">The pids of the processes named <c>MediaStation</c>; <see cref="Process.GetProcessesByName(string)"/> by default.</param>
    public VersionFolderStore(
        string? installRoot,
        Func<IReadOnlyList<KeyValuePair<int, string>>>? imagePaths = null,
        Func<IReadOnlyCollection<int>>? mediaStationPids = null)
    {
        _installRoot = installRoot is null ? null : VersionFolder.NormalizeRoot(installRoot);
        _imagePaths = imagePaths ?? ProcessImagePaths.All;
        _mediaStationPids = mediaStationPids ?? MediaStationPids;
    }

    public IReadOnlyList<string> List(string installRoot)
    {
        var root = new DirectoryInfo(VersionFolder.NormalizeRoot(installRoot));
        if (!root.Exists)
        {
            return [];
        }

        return root.EnumerateDirectories()
            .Where(directory => (directory.Attributes & FileAttributes.ReparsePoint) == 0)
            .Select(directory => directory.Name)
            .ToList();
    }

    public BusyVersions Busy(string installRoot)
    {
        var prefix = VersionFolder.NormalizeRoot(installRoot) + "\\";
        var paths = _imagePaths();
        var busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<int>();
        foreach (var (pid, path) in paths)
        {
            known.Add(pid);
            var normalized = path.Replace('/', '\\');
            if (!normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var rest = normalized[prefix.Length..];
            var cut = rest.IndexOf('\\', StringComparison.Ordinal);
            var name = cut < 0 ? rest : rest[..cut];
            if (VersionFolder.IsValidName(name))
            {
                busy.Add(name);
            }
        }

        // A MediaStation process that WMI gave no path for may run from any folder: nothing can be proved, so nothing is deleted.
        var unknown = _mediaStationPids().Any(pid => !known.Contains(pid));
        return new BusyVersions(busy, unknown);
    }

    public void Delete(string versionDir)
    {
        var directory = VersionFolder.NormalizeRoot(versionDir);
        var name = Path.GetFileName(directory);
        var parent = Path.GetDirectoryName(directory);
        if (_installRoot is null
            || parent is null
            || !string.Equals(VersionFolder.NormalizeRoot(parent), _installRoot, StringComparison.OrdinalIgnoreCase)
            || !VersionFolder.IsValidName(name))
        {
            throw new InvalidOperationException("The folder is not a version folder directly in the install root.");
        }

        var info = new DirectoryInfo(directory);
        if (!info.Exists)
        {
            return;
        }

        if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidOperationException("The version folder is a reparse point.");
        }

        Directory.Delete(directory, recursive: true);
    }

    private static IReadOnlyCollection<int> MediaStationPids()
    {
        var processes = Process.GetProcessesByName(VersionFolder.ProcessName);
        try
        {
            return processes.Select(process => process.Id).ToList();
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }
}

/// <summary>The list of rejected versions as a file in the data root (AD-17, ticket 11.12). The write is atomic: a temporary file, then a move over the old one.</summary>
public sealed class RejectedVersionsFile(string path) : IRejectedVersionsFile
{
    public string? Read() => File.Exists(path) ? File.ReadAllText(path) : null;

    public void Write(string text)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        AtomicFile.WriteAllText(path, text);
    }
}

/// <summary>
/// The time of the newest change in the config folder (AD-17, tickets 14.4 and 14.15, DW-376): the latest of the write time of the folder and the write time and creation time of every file directly in the folder (files in subfolders are not looked at).
/// A file copied from another computer keeps its old write time but gets a new creation time; a file moved in keeps both times but changes the write time of the folder. The write time of the folder counts only when the folder holds a file; it also moves when an entry is added, removed or renamed (a subfolder too), which counts as a change of the config.
/// Not seen: a file overwritten in place by a file with an older write time (NTFS keeps the creation time and does not touch the folder); DW-399.
/// <c>null</c> when the folder does not exist or holds no file. A failure to read throws; <see cref="SupervisorRun"/> logs it.
/// </summary>
public sealed class ConfigFolderStamp(string configDir) : IConfigStamp
{
    public DateTimeOffset? LatestWrite()
    {
        if (!Directory.Exists(configDir))
        {
            return null;
        }

        DateTime? latest = null;
        foreach (var file in Directory.EnumerateFiles(configDir, "*", SearchOption.TopDirectoryOnly))
        {
            latest = Latest(latest, File.GetLastWriteTimeUtc(file));
            latest = Latest(latest, File.GetCreationTimeUtc(file));
        }

        if (latest is not null)
        {
            latest = Latest(latest, Directory.GetLastWriteTimeUtc(configDir));
        }

        return latest is { } value ? new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)) : null;
    }

    private static DateTime Latest(DateTime? current, DateTime candidate) => current is { } value && value >= candidate ? value : candidate;
}

/// <summary>The probation file in the data root (AD-17, ticket 14.3, DW-328). The write is atomic, like the list of rejected versions; a missing file is no failure of <see cref="Delete"/>.</summary>
public sealed class ProbationFileStore(string path) : IProbationFile
{
    public string? Read() => File.Exists(path) ? File.ReadAllText(path) : null;

    public void Write(string text)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        AtomicFile.WriteAllText(path, text);
    }

    public void Delete()
    {
        try
        {
            File.Delete(path);
        }
        catch (DirectoryNotFoundException)
        {
            // No data root yet means no file; a missing file is no failure, and neither is a missing folder.
        }
    }
}
