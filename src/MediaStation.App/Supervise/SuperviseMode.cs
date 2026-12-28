using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using MediaStation.App.Platform.System;
using MediaStation.App.Setup;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>
/// <c>--supervise</c> (AD-2): the minimal parent process. It starts the child from its own version folder, waits for it,
/// starts it again after a failure (with a backoff) and ends with the child's intended exit code. It holds no instance mutex,
/// reads no config, loads no browser control and shows no window.
/// </summary>
public static class SuperviseMode
{
    /// <summary>
    /// Runs the supervisor off the UI thread and shuts the application down with the child's exit code (0 after a handoff).
    /// <paramref name="install"/> is <c>null</c> for an exe without <c>install.json</c>: it never does a handoff.
    /// </summary>
    public static void Start(Application app, ILog log, InstallContext? install, string stagingDir, string? rollbackTo, string rejectedVersionsFile, string probationFile, string configDir)
    {
        var exePath = Environment.ProcessPath ?? string.Empty;
        var workingDirectory = AppContext.BaseDirectory;
        var supervisorPid = Environment.ProcessId;

        // Task.Run: the wait must not block the dispatcher, which has to stay free to run the Shutdown below.
        _ = Task.Run(async () =>
        {
            int code;
            try
            {
                // The signal of the end of the Windows session (AD-17, ticket 14.14): subscribed before the first start of the child, so no end of the session is missed.
                using var sessionEnd = SessionEndSignalSource.Start(log);
                using var readiness = new NamedReadinessEvent(supervisorPid);
                using var configBlocked = new NamedReadinessEvent(SupervisedChild.ConfigBlockedEventName(supervisorPid));
                // AD-32: `--shutdown` sets this event of the session; the supervisor and its child end.
                using var shutdown = new NamedReadinessEvent(ShutdownListener.Open(InstallDefaults.ShutdownEventName, log));
                var ports = new SupervisorPorts(
                    new ProcessChildLauncher(supervisorPid),
                    readiness,
                    new SupervisorHandoffPlatform(stagingDir),
                    new RejectedVersionsFile(rejectedVersionsFile),
                    new VersionFolderStore(install?.InstallRoot),
                    new ProbationFileStore(probationFile),
                    configBlocked,
                    new ConfigFolderStamp(configDir),
                    shutdown,
                    sessionEnd);
                var context = new SupervisorContext(exePath, workingDirectory, supervisorPid, install, rollbackTo);
                code = await SupervisorRun
                    .RunAsync(ports, log, TimeProvider.System, context, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                log.Error(SupervisorRun.Src, "superviseFailed", ex);
                code = 1;
            }

            await app.Dispatcher.InvokeAsync(() => app.Shutdown(code));
        });
    }

    /// <summary>
    /// How the child is started: the same exe, no arguments (so it can never become a supervisor itself), in its own
    /// folder, without the shell. It learns that it runs under a supervisor from the environment variable that holds the
    /// supervisor's pid (<see cref="SupervisedChild.EnvironmentVariable"/>).
    /// </summary>
    public static ProcessStartInfo CreateStartInfo(string exePath, string workingDirectory, int supervisorPid)
    {
        var info = new ProcessStartInfo(exePath)
        {
            UseShellExecute = false,
            WorkingDirectory = workingDirectory,
        };
        info.Environment[SupervisedChild.EnvironmentVariable] = supervisorPid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return info;
    }

    /// <summary>Starts the child. <c>internal</c> for the test of check-install#6 (ticket 5.9), which runs the product's launcher, not a copy.</summary>
    internal sealed class ProcessChildLauncher(int supervisorPid) : IChildLauncher
    {
        public IChildProcess Start(string exePath, string workingDirectory)
        {
            var process = Process.Start(CreateStartInfo(exePath, workingDirectory, supervisorPid))
                ?? throw new Win32Exception("The system did not start the child process.");
            return new ProcessChild(process);
        }
    }

    internal sealed class ProcessChild(Process process) : IChildProcess
    {
        public int Id { get; } = process.Id;

        public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return process.ExitCode;
        }

        // The process only, not its tree: the browsers and Moonlight of the child stay for the next child to adopt (ticket 11.12).
        public void Kill() => process.Kill(entireProcessTree: false);

        public void Dispose() => process.Dispose();
    }
}
