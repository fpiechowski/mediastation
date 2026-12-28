using System;
using System.IO;
using System.Security.Principal;
using MediaStation.App.Logging;
using MediaStation.App.Platform.System;
using MediaStation.Core.Cli;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using Microsoft.Win32;

namespace MediaStation.App.Setup;

/// <summary>
/// The dispatch of the setup modes (<c>--register</c>, <c>--shutdown</c>, <c>--launch</c>, AD-32) with the account of the user: its registry, its
/// Start menu, its scheduler. These modes end the process without a window, a mutex or a start of the app.
/// </summary>
internal static class SetupMode
{
    /// <param name="parsed">The parse of the arguments (<see cref="StartDecision.TryGetSetup"/>).</param>
    /// <param name="exeDirectory">The folder of the running exe.</param>
    /// <param name="informationalVersion">The version of the running exe.</param>
    /// <param name="resolveDataRoot">The data root from <c>install.json</c>; <c>--register</c> does not ask, so it works with a bad file.</param>
    /// <returns>The exit code of the process.</returns>
    public static int Run(CliParseResult parsed, string exeDirectory, string? informationalVersion, Func<DataRootResolution> resolveDataRoot)
    {
        ArgumentNullException.ThrowIfNull(parsed);

        if (parsed is CliParseResult.Invalid invalid)
        {
            Console.Error.WriteLine(invalid.Reason);
            return (int)ExitCode.InvalidArguments;
        }

        var mode = ((CliParseResult.Parsed)parsed).Mode;
        try
        {
            return mode switch
            {
                CliMode.Register register => (int)RegisterMode.Run(register, exeDirectory, informationalVersion, Account()),
                CliMode.Shutdown => (int)Shutdown(
                    InstallProcesses.ProgramFolder(new Win32ProcessIdentity(), Environment.ProcessId) ?? exeDirectory,
                    resolveDataRoot,
                    InstallProcesses.Create(),
                    InstallDefaults.ShutdownEventName),
                CliMode.Launch => LaunchMode.Run(resolveDataRoot(), ScheduledTaskAction.CreateService, LogIn, Console.Error),
                _ => (int)ExitCode.InvalidArguments,
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"{mode.LogName} failed: {ex.Message}");
            return mode switch
            {
                CliMode.Register => (int)ExitCode.RegisterFailed,
                CliMode.Shutdown => (int)ExitCode.ShutdownFailed,
                _ => LaunchMode.Failed,
            };
        }
    }

    /// <summary>
    /// Points the "Apps" entry and the shortcut of this user at the version that runs (<see cref="InstallEntryRefresh"/>), beside the app:
    /// the call returns at once.
    /// </summary>
    public static void RefreshInstallEntry(InstallContext install, ILog log) =>
        InstallEntryRefresh.RunInBackground(
            () =>
            {
                var account = Account();
                InstallEntryRefresh.Run(install, account.LocalApplicationData, account.UserRegistry, account.ProgramsFolder, log);
            },
            log);

    internal static RegisterPorts Account() => new(
        ScheduledTaskAction.CreateService,
        Registry.CurrentUser,
        // Without DoNotVerify a folder that is not there yet gives an empty path, and the shortcut step could not make it.
        Environment.GetFolderPath(Environment.SpecialFolder.Programs, Environment.SpecialFolderOption.DoNotVerify),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        WindowsIdentity.GetCurrent().Name,
        LogIn,
        Console.Error);

    /// <summary>
    /// <c>--shutdown</c> for the folder of the exe. A test gives its own processes and its own event, so that it never reaches the running app.
    /// </summary>
    internal static ExitCode Shutdown(
        string exeDirectory, Func<DataRootResolution> resolveDataRoot, IInstallProcesses processes, string eventName)
    {
        // The install folder holds the folder of this exe; the installer also calls this from a folder that is not yet a version.
        var installRoot = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(exeDirectory)))
            ?? throw new InvalidOperationException($"No folder above: {exeDirectory}");

        ILog log;
        switch (resolveDataRoot())
        {
            case DataRootResolution.Resolved resolved:
                log = LogIn(new DataPaths(resolved.DataRoot).Logs);
                break;
            case DataRootResolution.Invalid invalid:
                // A bad install.json must not keep the processes alive: the entries go to stderr instead of a data root.
                Console.Error.WriteLine(invalid.Reason);
                log = new JsonLinesLog(TimeProvider.System, new ErrorSink());
                break;
            default:
                throw new InvalidOperationException("Unknown data root resolution.");
        }

        // The WPF thread has a synchronization context; the task must not need it, because the thread waits here.
        return ShutdownMode
            .RunAsync(installRoot, eventName, processes, TimeProvider.System, log)
            .GetAwaiter()
            .GetResult();
    }

    private static ILog LogIn(string logsDirectory) => new JsonLinesLog(TimeProvider.System, new FileLogSink(logsDirectory));

    private sealed class ErrorSink : ILogLineSink
    {
        public void Append(string fileName, string line) => Console.Error.WriteLine(line);
    }
}
