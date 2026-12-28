using System;
using System.Collections.Generic;
using System.IO;
using MediaStation.App.Config;
using MediaStation.App.Platform.System;
using MediaStation.App.Supervise;
using MediaStation.Core.Cli;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using Microsoft.Win32;

namespace MediaStation.App.Setup;

/// <summary>What <c>--register</c> works on. The product gives the account; a test gives its own folders, registry root and scheduler.</summary>
/// <param name="Scheduler">The Task Scheduler object.</param>
/// <param name="UserRegistry">The registry root of the "Apps" entry (<c>HKCU</c>).</param>
/// <param name="ProgramsFolder">The Programs folder of the Start menu.</param>
/// <param name="LocalApplicationData">The folder of the default install folder and of the default data root.</param>
/// <param name="UserId">The user of the task and of its trigger.</param>
/// <param name="LogFor">The log in a logs folder; the data root is known only from the arguments.</param>
/// <param name="Error">Where a reason goes, for a caller that reads no log.</param>
internal sealed record RegisterPorts(
    Func<object> Scheduler,
    RegistryKey UserRegistry,
    string ProgramsFolder,
    string LocalApplicationData,
    string UserId,
    Func<string, ILog> LogFor,
    TextWriter Error);

/// <summary>
/// <c>--register</c> (AD-32): makes or repairs the installation that holds the running exe. The order is the data folders, <c>install.json</c>, the
/// "Apps" entry and the shortcut (default installation only) and the scheduled task, last: when a step fails, the task is as it was before.
/// <c>--register --check</c> only asks whether the task runs a newer version, and writes nothing.
/// </summary>
internal static class RegisterMode
{
    private const string Src = "setup";

    /// <param name="options">The parsed arguments.</param>
    /// <param name="exeDirectory">The folder of the running exe.</param>
    /// <param name="informationalVersion">The version of the running exe.</param>
    /// <param name="ports">What the mode works on.</param>
    public static ExitCode Run(CliMode.Register options, string exeDirectory, string? informationalVersion, RegisterPorts ports)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(exeDirectory);
        ArgumentNullException.ThrowIfNull(ports);

        var taskName = options.TaskName ?? InstallDefaults.TaskName;
        return options.Check
            ? Check(taskName, informationalVersion, ports)
            : Register(options, taskName, Path.TrimEndingDirectorySeparator(Path.GetFullPath(exeDirectory)), ports);
    }

    private static ExitCode Check(string taskName, string? informationalVersion, RegisterPorts ports)
    {
        if (NewerInstalled.OwnVersion(informationalVersion) is not { } ownVersion)
        {
            ports.Error.WriteLine($"{CliArgs.RegisterFlag} {CliArgs.CheckFlag} failed: this program has no version to compare.");
            return ExitCode.RegisterFailed;
        }

        try
        {
            var existing = ScheduledTaskRegistration.Read(ports.Scheduler, taskName);
            return NewerInstalled.Is(existing?.ActionPath, ownVersion, File.Exists) ? ExitCode.NewerInstalled : ExitCode.Ok;
        }
        catch (Exception ex)
        {
            ports.Error.WriteLine($"{CliArgs.RegisterFlag} {CliArgs.CheckFlag} failed: the scheduled task cannot be read: {ex.Message}");
            return ExitCode.RegisterFailed;
        }
    }

    private static ExitCode Register(CliMode.Register options, string taskName, string versionFolder, RegisterPorts ports)
    {
        var version = Path.GetFileName(versionFolder);
        var installRoot = Path.GetDirectoryName(versionFolder);
        if (installRoot is null || !VersionFolder.IsValidName(version))
        {
            ports.Error.WriteLine($"{CliArgs.RegisterFlag} needs the program in a version folder of an installation, not in: {versionFolder}");
            return ExitCode.RegisterFailed;
        }

        var exePath = Path.Combine(versionFolder, VersionFolder.ExeName);
        var dataRoot = options.DataRoot ?? DefaultDataRoot(ports.LocalApplicationData);
        var paths = new DataPaths(dataRoot);
        var log = ports.LogFor(paths.Logs);
        var step = "dataFolders";
        try
        {
            Directory.CreateDirectory(paths.Config);
            Directory.CreateDirectory(Path.Combine(paths.Root, "data"));
            Directory.CreateDirectory(paths.Profiles);
            Directory.CreateDirectory(paths.Logs);

            step = "installFile";
            AtomicFile.WriteAllText(InstallFileReader.PathBesideVersionFolder(versionFolder), InstallFileText.Create(options.DataRoot, taskName));

            if (InstallDefaults.IsDefault(installRoot, taskName, ports.LocalApplicationData))
            {
                step = "entry";
                InstallEntry.Write(ports.UserRegistry, InstallEntry.For(version, exePath, installRoot));

                step = "shortcut";
                StartMenuShortcut.Write(ports.ProgramsFolder, exePath);
            }

            step = "task";
            var existing = ScheduledTaskRegistration.Read(ports.Scheduler, taskName);
            // Without --autostart the choice of the user stays (DW-597); a task without an "at logon" trigger starts with Windows again.
            var autostart = options.Autostart ?? existing?.LogonEnabled ?? true;
            ScheduledTaskRegistration.Register(ports.Scheduler, taskName, exePath, versionFolder, ports.UserId, autostart);

            log.Info(Src, "registered", new Dictionary<string, object?>
            {
                ["version"] = version,
                ["taskName"] = taskName,
                ["autostart"] = autostart,
                ["dataRoot"] = dataRoot,
            });
            return ExitCode.Ok;
        }
        catch (Exception ex)
        {
            log.Error(Src, "registerFailed", ex, new Dictionary<string, object?> { ["step"] = step });
            ports.Error.WriteLine($"{CliArgs.RegisterFlag} failed at the step {step}: {ex.Message}");
            return ExitCode.RegisterFailed;
        }
    }

    // A missing install.json means the default data root, and DataRootResolution is the one place that knows it.
    private static string DefaultDataRoot(string localApplicationData) =>
        ((DataRootResolution.Resolved)DataRootResolution.Resolve(new InstallFile.Missing(), localApplicationData)).DataRoot;
}
