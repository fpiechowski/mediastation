using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Logging;

namespace MediaStation.App.Config;

/// <summary>
/// Deletes the browser profile of a removed website tile (AD-25), on its own background thread, so the queue of <see cref="PreferencesStore"/> takes the next
/// write at once. Only a folder directly in <c>profiles\</c> whose name is a site id goes, so no value of <c>removedProfiles</c> reaches another folder. A
/// profile in use or a file error gives another try; after the last one the name stays in the list, and the next start asks again. Nothing is thrown.
/// </summary>
internal sealed class RemovedProfileCleaner : IDisposable
{
    public const string Src = "config";

    /// <summary>The tries of one folder, one <see cref="Pause"/> apart: the child processes of Edge hold files for a moment after its end.</summary>
    public const int Tries = 10;

    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan StopBudget = TimeSpan.FromSeconds(5);

    private readonly string _profiles;
    private readonly Func<string, bool> _inUse;
    private readonly ILog _log;
    private readonly TimeProvider _time;
    private readonly BlockingCollection<(string AppId, System.Action Removed)> _jobs = [];
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _thread;

    /// <param name="profilesDir">The folder of the browser profiles, one per <c>appId</c>.</param>
    /// <param name="inUse">Whether a browser holds the profile folder.</param>
    /// <param name="time">The clock of the pauses between the tries.</param>
    public RemovedProfileCleaner(string profilesDir, Func<string, bool> inUse, ILog log, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrEmpty(profilesDir);
        ArgumentNullException.ThrowIfNull(inUse);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(time);

        _profiles = Path.TrimEndingDirectorySeparator(Path.GetFullPath(profilesDir));
        _inUse = inUse;
        _log = log;
        _time = time;
        _thread = new Thread(Run) { IsBackground = true, Name = "removed-profiles" };
        _thread.Start();
    }

    /// <summary>Queues the folder of <paramref name="appId"/>; <paramref name="onRemoved"/> runs on the thread of the cleaner when the folder is gone.</summary>
    public void Remove(string appId, System.Action onRemoved)
    {
        ArgumentNullException.ThrowIfNull(appId);
        ArgumentNullException.ThrowIfNull(onRemoved);

        try
        {
            _jobs.Add((appId, onRemoved));
        }
        catch (InvalidOperationException)
        {
            // The cleaner stops; the name stays in the list for the next start.
        }
    }

    /// <summary>Ends the tries that run and the queue; each name that is left stays for the next start.</summary>
    public void Dispose()
    {
        if (_jobs.IsAddingCompleted)
        {
            return;
        }

        _stop.Cancel();
        _jobs.CompleteAdding();
        _thread.Join(StopBudget);
    }

    private void Run()
    {
        foreach (var (appId, removed) in _jobs.GetConsumingEnumerable())
        {
            try
            {
                if (!_stop.IsCancellationRequested && Delete(appId))
                {
                    removed();
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Failed(appId, ex.GetType().Name);
            }
        }
    }

    // True when the folder is gone. A bad name is left alone, and its value goes to no log.
    private bool Delete(string appId)
    {
        if (!PreferencesReader.IsSiteId(appId))
        {
            return false;
        }

        var folder = Path.GetFullPath(Path.Combine(_profiles, appId));
        if (!string.Equals(Path.GetDirectoryName(folder), _profiles, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        for (var attempt = 1; ; attempt++)
        {
            if (TryDelete(folder) is not { } reason)
            {
                _log.Info(Src, "profileRemoved", new Dictionary<string, object?> { ["appId"] = appId });
                return true;
            }

            if (attempt == Tries)
            {
                Failed(appId, reason);
                return false;
            }

            try
            {
                Task.Delay(Pause, _time, _stop.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }
    }

    // Null when the folder is gone, or else why it stays.
    private string? TryDelete(string folder)
    {
        try
        {
            var info = new DirectoryInfo(folder);
            if (!info.Exists)
            {
                return null;
            }

            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                // A link goes alone; its target stays as it is.
                Directory.Delete(folder);
            }
            else if (_inUse(folder))
            {
                return "inUse";
            }
            else
            {
                // A link inside the profile is removed, not followed.
                Directory.Delete(folder, recursive: true);
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.GetType().Name;
        }
    }

    private void Failed(string appId, string reason) =>
        _log.Warn(Src, "profileRemoveFailed", new Dictionary<string, object?> { ["appId"] = appId, ["reason"] = reason });
}
