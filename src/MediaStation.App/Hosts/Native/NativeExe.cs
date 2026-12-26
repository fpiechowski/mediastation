using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MediaStation.App.Hosts.Native;

/// <summary>
/// The file that the start of a <c>native</c> entry would run (AD-31, DW-390): one rule for the search of a live process and for the availability check.
/// It follows the order of <c>CreateProcess</c>, because the start runs with <c>UseShellExecute = false</c>: a rooted path as it is, any other value in the
/// folder of MediaStation, the current folder, <c>System32</c>, <c>Windows\System</c>, <c>Windows</c> and the folders of <c>PATH</c>. A path is tried as
/// it is, and without an extension also with <c>.exe</c>. A bare name without an extension is tried only with <c>.exe</c>, as <c>CreateProcess</c> does.
/// Spaces at the ends of the value and quotes around it are not part of the name, because <c>Process.Start</c> takes such a value too (INV-7).
/// </summary>
internal static class NativeExe
{
    // ERROR_INVALID_NAME as an HRESULT: no file can have this name.
    private const int InvalidName = unchecked((int)0x8007007B);

    /// <summary>
    /// The full path of the first existing file that <paramref name="exe"/> names, or <c>null</c> when there is none. A candidate that cannot be read is
    /// the answer only when no later candidate is a file for sure.
    /// </summary>
    public static string? Find(string exe) => Find(exe, SearchFolders(Environment.GetEnvironmentVariable("PATH")), IsFile);

    /// <summary><see cref="Find(string)"/> with the folders and the file check of a test.</summary>
    internal static string? Find(string exe, IEnumerable<string> folders, Func<string, bool?> isFile)
    {
        ArgumentNullException.ThrowIfNull(exe);
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(isFile);

        exe = exe.Trim();
        if (exe.Length > 1 && exe[0] == '"' && exe[^1] == '"')
        {
            exe = exe[1..^1];
        }

        if (exe.Length == 0)
        {
            return null;
        }

        var bases = Path.IsPathRooted(exe) ? [exe] : folders.Where(folder => folder.Length > 0).Select(folder => Path.Combine(folder, exe));
        var bare = Path.GetFileName(exe) == exe;
        string? unknown = null;
        foreach (var candidate in bases)
        {
            var full = FullPath(candidate);
            string[] names = Path.HasExtension(full) ? [full] : bare ? [full + ".exe"] : [full, full + ".exe"];
            foreach (var name in names)
            {
                switch (isFile(name))
                {
                    case true:
                        return name;
                    case null:
                        unknown ??= name;
                        break;
                }
            }
        }

        // No file for sure: a candidate that nothing is known about counts as present, so the check never hides a tile it does not know about.
        return unknown;
    }

    /// <summary>
    /// Whether <paramref name="path"/> is a file. Only a missing file, a missing folder, a name that no file can have and a folder say no. A file that cannot be read, or a drive that does
    /// not answer, gives <c>null</c>: nothing is known.
    /// </summary>
    internal static bool? IsFile(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.Directory) == 0;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or IOException { HResult: InvalidName })
        {
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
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

    /// <summary>The folders of a search, in order; <paramref name="pathVariable"/> is the value of <c>PATH</c>.</summary>
    internal static List<string> SearchFolders(string? pathVariable)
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
        folders.AddRange((pathVariable ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => folder.Trim('"')));
        return folders;
    }
}
