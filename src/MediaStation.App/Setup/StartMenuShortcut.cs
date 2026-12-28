using System;
using System.IO;
using System.Runtime.InteropServices;
using MediaStation.Core.Cli;
using MediaStation.Core.Install;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;

namespace MediaStation.App.Setup;

/// <summary>
/// The shortcut of the default installation in the Start menu (AD-32): <c>&lt;exe&gt; --launch</c>. The folder comes from the caller: the Programs
/// folder of the user in the product, a temporary folder in a test. The Shell reads and writes the file (<c>IShellLinkW</c>).
/// </summary>
internal static class StartMenuShortcut
{
    private const int TargetCapacity = 32768;

    public static string PathIn(string programsFolder) => Path.Combine(programsFolder, InstallDefaults.ShortcutFile);

    /// <summary>The program of the shortcut as the file says it, or <c>null</c> when there is no shortcut.</summary>
    public static string? ReadTarget(string programsFolder)
    {
        var path = PathIn(programsFolder);
        if (!File.Exists(path))
        {
            return null;
        }

        var link = (IShellLinkW)new ShellLink();
        try
        {
            return Target(link, path);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    /// <summary>Makes the shortcut, or replaces it.</summary>
    public static void Write(string programsFolder, string exePath)
    {
        Directory.CreateDirectory(programsFolder);
        var link = (IShellLinkW)new ShellLink();
        try
        {
            Save(link, exePath, PathIn(programsFolder));
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    private static unsafe void Save(IShellLinkW link, string exePath, string shortcutPath)
    {
        fixed (char* target = exePath)
        fixed (char* arguments = CliArgs.LaunchFlag)
        fixed (char* folder = Path.GetDirectoryName(exePath))
        fixed (char* description = InstallDefaults.DisplayName)
        fixed (char* file = shortcutPath)
        {
            link.SetPath(target);
            link.SetArguments(arguments);
            link.SetWorkingDirectory(folder);
            link.SetDescription(description);
            ((IPersistFile)link).Save(file, true);
        }
    }

    private static unsafe string Target(IShellLinkW link, string shortcutPath)
    {
        fixed (char* file = shortcutPath)
        {
            ((IPersistFile)link).Load(file, STGM.STGM_READ);
        }

        var buffer = new char[TargetCapacity];
        fixed (char* start = buffer)
        {
            // SLGP_RAWPATH: the text of the file, without a search for a moved target.
            link.GetPath(start, buffer.Length, (WIN32_FIND_DATAW*)null, (uint)SLGP_FLAGS.SLGP_RAWPATH);
            return new string(start);
        }
    }
}
