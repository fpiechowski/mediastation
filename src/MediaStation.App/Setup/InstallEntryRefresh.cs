using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using Microsoft.Win32;

namespace MediaStation.App.Setup;

/// <summary>
/// Points the "Apps" entry and the shortcut of the default installation at the version that is ready (AD-32): after a self-update they still name
/// the old folder. It changes only what is there already, it writes nothing when both are right, and a failure of one does not stop the other.
/// It never throws: the app runs without them.
/// </summary>
internal static class InstallEntryRefresh
{
    private const string Src = "app";

    public static void Run(InstallContext install, string localApplicationData, RegistryKey userRegistry, string programsFolder, ILog log)
    {
        ArgumentNullException.ThrowIfNull(install);
        ArgumentNullException.ThrowIfNull(localApplicationData);
        ArgumentNullException.ThrowIfNull(userRegistry);
        ArgumentNullException.ThrowIfNull(programsFolder);
        ArgumentNullException.ThrowIfNull(log);

        // A file without a task name means the default task, as for --launch.
        if (!InstallDefaults.IsDefault(install.InstallRoot, install.TaskName ?? InstallDefaults.TaskName, localApplicationData))
        {
            return;
        }

        var exePath = Path.Combine(install.InstallRoot, install.CurrentVersion, VersionFolder.ExeName);
        var updated = new List<string>();
        Part("entry", () =>
        {
            var wanted = InstallEntry.For(install.CurrentVersion, exePath, install.InstallRoot);
            if (InstallEntry.Read(userRegistry) is not { } current || current == wanted)
            {
                return false;
            }

            InstallEntry.Write(userRegistry, wanted);
            return true;
        });
        Part("shortcut", () =>
        {
            if (StartMenuShortcut.ReadTarget(programsFolder) is not { } target
                || string.Equals(target, exePath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            StartMenuShortcut.Write(programsFolder, exePath);
            return true;
        });

        if (updated.Count > 0)
        {
            log.Info(Src, "arpUpdated", new Dictionary<string, object?>
            {
                ["version"] = install.CurrentVersion,
                ["parts"] = updated.ToArray(),
            });
        }

        void Part(string name, Func<bool> update)
        {
            try
            {
                if (update())
                {
                    updated.Add(name);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                log.Warn(Src, "arpUpdateFailed", new Dictionary<string, object?> { ["part"] = name }, ex);
            }
        }
    }

    /// <summary>Runs <paramref name="refresh"/> beside the app, on a thread that the Shell accepts (STA). An error of it is a log entry and never ends the app.</summary>
    public static void RunInBackground(System.Action refresh, ILog log)
    {
        var thread = new Thread(() =>
        {
            try
            {
                refresh();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                log.Warn(Src, "arpUpdateFailed", error: ex);
            }
        }) { IsBackground = true, Name = "installEntryRefresh" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
}
