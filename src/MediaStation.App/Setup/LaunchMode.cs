using System;
using System.Collections.Generic;
using System.IO;
using MediaStation.App.Platform.System;
using MediaStation.Core.Cli;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;

namespace MediaStation.App.Setup;

/// <summary>
/// <c>--launch</c> (AD-32): the shortcut of the Start menu. It runs the scheduled task of the installation, so that the app starts under its
/// supervisor, also when the start with Windows is off. It shows no window.
/// </summary>
internal static class LaunchMode
{
    /// <summary>A failure with no code of its own (<see cref="ExitCode"/> keeps <c>1</c> free for it).</summary>
    public const int Failed = 1;

    private const string Src = "setup";

    public static int Run(DataRootResolution resolution, Func<object> scheduler, Func<string, ILog> logFor, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(logFor);
        ArgumentNullException.ThrowIfNull(error);

        if (resolution is not DataRootResolution.Resolved resolved)
        {
            error.WriteLine($"{CliArgs.LaunchFlag} failed: {((DataRootResolution.Invalid)resolution).Reason}");
            return (int)ExitCode.InstallInvalid;
        }

        var log = logFor(new DataPaths(resolved.DataRoot).Logs);
        if (resolved.Install is null)
        {
            log.Error(Src, "launchFailed", data: new Dictionary<string, object?> { ["reason"] = "no install.json" });
            error.WriteLine($"{CliArgs.LaunchFlag} failed: this program is not installed (no install.json).");
            return Failed;
        }

        var taskName = resolved.Install.TaskName ?? InstallDefaults.TaskName;
        var data = new Dictionary<string, object?> { ["taskName"] = taskName };
        try
        {
            ScheduledTaskRegistration.Run(scheduler, taskName);
            log.Info(Src, "launched", data);
            return (int)ExitCode.Ok;
        }
        catch (Exception ex)
        {
            log.Error(Src, "launchFailed", ex, data);
            error.WriteLine($"{CliArgs.LaunchFlag} failed: the scheduled task {taskName} did not start: {ex.Message}");
            return Failed;
        }
    }
}
