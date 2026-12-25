using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MediaStation.App.Hosts.Native;

/// <summary>
/// The file that the start of a <c>native</c> entry would run (AD-31, DW-390): one rule for the search of a live process and for the availability check.
/// It follows the order of <c>CreateProcess</c>, because the start runs with <c>UseShellExecute = false</c>: a rooted path as it is, any other value in the
/// folder of MediaStation, the current folder, <c>System32</c>, <c>Windows\System</c>, <c>Windows</c> and the folders of <c>PATH</c>. Each candidate is
/// tried as it is, and a name without an extension also with <c>.exe</c>.
/// </summary>
internal static class NativeExe
{
    /// <summary>The full path of the first existing file that <paramref name="exe"/> names, or <c>null</c> when there is none.</summary>
    public static string? Find(string exe) => Find(exe, SearchFolders(), IsFile);

    /// <summary><see cref="Find(string)"/> with the folders and the file check of a test.</summary>
    internal static string? Find(string exe, IEnumerable<string> folders, Func<string, bool> isFile)
    {
        ArgumentNullException.ThrowIfNull(exe);
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(isFile);

        if (exe.Length == 0)
        {
            return null;
        }

        var bases = Path.IsPathRooted(exe) ? [exe] : folders.Where(folder => folder.Length > 0).Select(folder => Path.Combine(folder, exe));
        foreach (var candidate in bases)
        {
            var full = FullPath(candidate);
            if (isFile(full))
            {
                return full;
            }

            if (!Path.HasExtension(full) && isFile(full + ".exe"))
            {
                return full + ".exe";
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="path"/> is a file. Only a missing file, a missing folder and a folder say no: a file that cannot be read, or a drive that does
    /// not answer, counts as present, so the check never hides a tile it does not know about.
    /// </summary>
    internal static bool IsFile(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.Directory) == 0;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return true;
        }
    }

    private static string FullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // A value that has no full form is checked as it is.
            return path;
        }
    }

    private static List<string> SearchFolders()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        List<string> folders =
        [
            AppContext.BaseDirectory,
            Environment.CurrentDirectory,
            Environment.SystemDirectory,
            Path.Combine(windows, "System"),
            windows,
        ];
        folders.AddRange((Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => folder.Trim('"')));
        return folders;
    }
}
