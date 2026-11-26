using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>
/// The child's side of <c>--apply-version</c> (AD-17, ticket 11.11): watches <c>staging\</c> for <see cref="ApplyVersionRequest.FileName"/>, takes
/// the file (reads it, deletes it) and posts <see cref="ApplyVersionRequested"/>. The deletion is the receipt the CLI waits for. A file that is
/// already there at start is old (nobody waits for it): it is deleted and logged, never applied. Runs only in an installed, supervised child.
/// </summary>
public sealed class ApplyVersionRequestWatcher : IDisposable
{
    public const string Src = "update";

    private const int ReadAttempts = 3;
    private static readonly TimeSpan ReadRetryDelay = TimeSpan.FromMilliseconds(50);

    private readonly string _stagingDir;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly object _gate = new();
    private FileSystemWatcher? _watcher;

    public ApplyVersionRequestWatcher(string stagingDir, Action<IOrchestratorMessage> post, ILog log)
    {
        ArgumentException.ThrowIfNullOrEmpty(stagingDir);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _stagingDir = stagingDir;
        _post = post;
        _log = log;
    }

    public string RequestPath => Path.Combine(_stagingDir, ApplyVersionRequest.FileName);

    public void Start()
    {
        Directory.CreateDirectory(_stagingDir);
        if (File.Exists(RequestPath))
        {
            try
            {
                File.Delete(RequestPath);
                _log.Info(Src, "applyVersionRequestDiscarded");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Warn(Src, "applyVersionRequestInvalid", new Dictionary<string, object?> { ["reason"] = "staleFileLocked" }, ex);
            }
        }

        var watcher = new FileSystemWatcher(_stagingDir, ApplyVersionRequest.FileName)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime,
        };
        watcher.Created += (_, _) => Take();
        watcher.Renamed += (_, _) => Take();
        watcher.Changed += (_, _) => Take();
        watcher.EnableRaisingEvents = true;
        _watcher = watcher;
    }

    /// <summary>Reads, deletes and posts the request when it is there; safe to call from several events (only one of them finds the file).</summary>
    public void Take()
    {
        lock (_gate)
        {
            string? text = null;
            for (var attempt = 1; attempt <= ReadAttempts; attempt++)
            {
                try
                {
                    if (!File.Exists(RequestPath))
                    {
                        return;
                    }

                    text = File.ReadAllText(RequestPath);
                    File.Delete(RequestPath);
                    break;
                }
                catch (IOException) when (attempt < ReadAttempts)
                {
                    Thread.Sleep(ReadRetryDelay);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _log.Warn(Src, "applyVersionRequestInvalid", new Dictionary<string, object?> { ["reason"] = "unreadable" }, ex);
                    return;
                }
            }

            if (text is null)
            {
                return;
            }

            switch (ApplyVersionRequest.Parse(text))
            {
                case RequestParse<string>.Parsed parsed:
                    _log.Info(Src, "applyVersionRequested", new Dictionary<string, object?> { ["path"] = parsed.Value });
                    _post(new ApplyVersionRequested(parsed.Value));
                    break;
                case RequestParse<string>.Invalid invalid:
                    _log.Warn(Src, "applyVersionRequestInvalid", new Dictionary<string, object?> { ["reason"] = invalid.Reason });
                    break;
            }
        }
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }
}
