using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>
/// <c>MediaStation.exe --apply-version &lt;path&gt;</c> (AD-17, ticket 11.11): the author's way to apply a version without the Updater, the same
/// path as <c>ApplyUpdate</c>. It checks the target against its own install root (the current version is not rejected: the author may run the exe of
/// any version), leaves <see cref="ApplyVersionRequest.FileName"/> in <c>staging\</c> and waits until the running child has taken it (the file
/// is gone). It does not switch anything itself: the child ends with <see cref="ExitCode.ApplyVersion"/> and its supervisor does the handoff.
/// All its entries use the source <see cref="Src"/>.
/// </summary>
public sealed class ApplyVersionRunner
{
    public const string Src = "applyVersion";

    private readonly InstallContext? _install;
    private readonly string _stagingDir;
    private readonly Func<string, bool> _fileExists;
    private readonly TimeProvider _time;
    private readonly ILog _log;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _poll;

    public ApplyVersionRunner(
        InstallContext? install,
        string stagingDir,
        Func<string, bool> fileExists,
        TimeProvider time,
        ILog log,
        TimeSpan? timeout = null,
        TimeSpan? poll = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(stagingDir);
        ArgumentNullException.ThrowIfNull(fileExists);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(log);

        _install = install;
        _stagingDir = stagingDir;
        _fileExists = fileExists;
        _time = time;
        _log = log;
        _timeout = timeout ?? TimeSpan.FromSeconds(10);
        _poll = poll ?? TimeSpan.FromMilliseconds(100);
    }

    public async Task<int> RunAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);

        var target = ApplyVersionTarget.Resolve(path, _install, _fileExists, rejectCurrent: false);
        if (target is not ApplyVersionTarget.Accepted accepted)
        {
            _log.Error(
                Src,
                "applyVersionRejected",
                error: null,
                data: new Dictionary<string, object?> { ["path"] = path, ["reason"] = ((ApplyVersionTarget.Rejected)target).Reason });
            return (int)ExitCode.ApplyVersionFailed;
        }

        var file = Path.Combine(_stagingDir, ApplyVersionRequest.FileName);
        try
        {
            Directory.CreateDirectory(_stagingDir);
            var temp = file + ".tmp";
            File.WriteAllText(temp, ApplyVersionRequest.Serialize(accepted.VersionDir));
            File.Move(temp, file, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error(
                Src,
                "applyVersionRejected",
                ex,
                new Dictionary<string, object?> { ["path"] = path, ["reason"] = "writeFailed" });
            return (int)ExitCode.ApplyVersionFailed;
        }

        var started = _time.GetTimestamp();
        while (File.Exists(file))
        {
            if (_time.GetElapsedTime(started) >= _timeout)
            {
                TryDelete(file);
                _log.Error(Src, "applyVersionUndelivered", error: null, data: new Dictionary<string, object?> { ["path"] = path, ["version"] = accepted.Version });
                return (int)ExitCode.ApplyVersionFailed;
            }

            await Task.Delay(_poll, _time, cancellationToken).ConfigureAwait(false);
        }

        _log.Info(Src, "applyVersionDelivered", new Dictionary<string, object?> { ["path"] = path, ["version"] = accepted.Version });
        return (int)ExitCode.Ok;
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be deleted is left for the watcher of the next child to discard at its start.
        }
    }
}

/// <summary>Runs <see cref="ApplyVersionRunner"/> off the UI thread and shuts the application down with its code; no <c>stop</c> entry is written for this mode.</summary>
public static class ApplyVersionMode
{
    public static void Start(Application app, ILog log, InstallContext? install, string stagingDir, string path)
    {
        // Task.Run: the wait must not block the dispatcher, which has to stay free to run the Shutdown below.
        _ = Task.Run(async () =>
        {
            int code;
            try
            {
                code = await new ApplyVersionRunner(install, stagingDir, File.Exists, TimeProvider.System, log)
                    .RunAsync(path, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                log.Error(ApplyVersionRunner.Src, "applyVersionFailed", ex);
                code = (int)ExitCode.ApplyVersionFailed;
            }

            await app.Dispatcher.InvokeAsync(() => app.Shutdown(code));
        });
    }
}
