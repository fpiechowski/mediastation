using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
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
    /// <summary>Runs the supervisor off the UI thread and shuts the application down with the child's exit code.</summary>
    public static void Start(Application app, ILog log)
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
                code = await SupervisorRun
                    .RunAsync(new ProcessChildLauncher(supervisorPid), log, TimeProvider.System, exePath, workingDirectory, CancellationToken.None)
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

    private sealed class ProcessChildLauncher(int supervisorPid) : IChildLauncher
    {
        public IChildProcess Start(string exePath, string workingDirectory)
        {
            var process = Process.Start(CreateStartInfo(exePath, workingDirectory, supervisorPid))
                ?? throw new Win32Exception("The system did not start the child process.");
            return new ProcessChild(process);
        }
    }

    private sealed class ProcessChild(Process process) : IChildProcess
    {
        public int Id { get; } = process.Id;

        public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return process.ExitCode;
        }

        public void Dispose() => process.Dispose();
    }
}
