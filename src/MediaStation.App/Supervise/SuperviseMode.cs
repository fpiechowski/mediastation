using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>
/// <c>--supervise</c> (AD-2): the minimal parent process. It starts the child from its own version folder, waits for it and
/// ends with the child's exit code. It holds no instance mutex, reads no config, loads no browser control and shows no window.
/// </summary>
public static class SuperviseMode
{
    /// <summary>Runs the supervisor off the UI thread and shuts the application down with the child's exit code.</summary>
    public static void Start(Application app, ILog log)
    {
        var exePath = Environment.ProcessPath ?? string.Empty;
        var workingDirectory = AppContext.BaseDirectory;

        // Task.Run: the wait must not block the dispatcher, which has to stay free to run the Shutdown below.
        _ = Task.Run(async () =>
        {
            int code;
            try
            {
                code = await SupervisorRun
                    .RunAsync(new ProcessChildLauncher(), log, exePath, workingDirectory, CancellationToken.None)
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
    /// folder, without the shell.
    /// </summary>
    public static ProcessStartInfo CreateStartInfo(string exePath, string workingDirectory) =>
        new(exePath)
        {
            UseShellExecute = false,
            WorkingDirectory = workingDirectory,
        };

    private sealed class ProcessChildLauncher : IChildLauncher
    {
        public IChildProcess Start(string exePath, string workingDirectory)
        {
            var process = Process.Start(CreateStartInfo(exePath, workingDirectory))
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
