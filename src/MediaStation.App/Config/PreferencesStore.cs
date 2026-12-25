using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Supervise;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Config;

/// <summary>
/// The only writer of <c>config\preferences.json</c> (AD-24), with one queue and one thread. It is closed until <see cref="OpenWrites"/>: before the first
/// readiness nothing in <c>config\</c> may change, because a rollback must find the config of the previous version (AD-17). A write is these steps (AD-24,
/// ticket 1.5): read the file from disk and apply the change with <see cref="SettingsReducer"/>; write <c>.tmp</c> with a flush to disk; write the bytes it
/// just read to <c>.bak</c>; move <c>.tmp</c> over the file in one step. The name of the file is never gone, so a write that stops leaves the whole old
/// content or the whole new content. No value of a choice goes to the log. With a <see cref="RemovedProfileCleaner"/>, the profile of a removed website tile
/// goes after its write, and after <see cref="OpenWrites"/> each name of <c>removedProfiles</c> on disk is tried again (AD-25).
/// </summary>
internal sealed class PreferencesStore : IPreferencesPort, IDisposable
{
    public const string Src = "config";

    private static readonly TimeSpan StopBudget = TimeSpan.FromSeconds(5);

    /// <summary>The tries of the move over the file, and the pause between them: another program can hold the file open for a moment (AD-24).</summary>
    private const int MoveTries = 3;

    private static readonly TimeSpan MovePause = TimeSpan.FromMilliseconds(200);

    private readonly string _configDir;
    private readonly string _path;
    private readonly bool _hasTechnicalFile;
    private readonly IReadOnlyList<(string File, byte[] Bytes)> _loaded;
    private readonly LastGoodCopy _lastGood;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly TimeProvider _time;
    private readonly System.Action? _atStep;
    private readonly RemovedProfileCleaner? _profiles;
    private readonly BlockingCollection<System.Action> _jobs = [];
    private readonly Thread _thread;
    private volatile bool _open;

    /// <param name="loaded">The files that this start read, as bytes: the last good copy takes them, not a second read.</param>
    /// <param name="time">The clock of the pauses between the tries of the move.</param>
    /// <param name="atStep">Test seam: runs before each step of a write and after the last one.</param>
    /// <param name="profiles">Deletes the profiles of removed tiles; the store stops it. Without it, the names stay in the file.</param>
    public PreferencesStore(
        string configDir,
        bool hasTechnicalFile,
        IReadOnlyList<(string File, byte[] Bytes)> loaded,
        Action<IOrchestratorMessage> post,
        ILog log,
        TimeProvider time,
        System.Action? atStep = null,
        RemovedProfileCleaner? profiles = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(configDir);
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(time);

        _configDir = configDir;
        _path = Path.Combine(configDir, Preferences.FileName);
        _hasTechnicalFile = hasTechnicalFile;
        _loaded = loaded;
        _lastGood = new LastGoodCopy(configDir, log);
        _post = post;
        _log = log;
        _time = time;
        _atStep = atStep;
        _profiles = profiles;
        _thread = new Thread(Run) { IsBackground = true, Name = "preferences-store" };
        _thread.Start();
    }

    /// <summary>Opens the writes, once, after the readiness signal; the first job of the queue is the last good copy of the loaded files.</summary>
    public void OpenWrites()
    {
        if (_open)
        {
            return;
        }

        _open = true;
        Enqueue(() =>
        {
            foreach (var (file, bytes) in _loaded)
            {
                _lastGood.Write(file, bytes);
            }

            CleanListedProfiles();
        });
    }

    public void Apply(ApplyPreferenceChange command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!_open)
        {
            Fail(command.CmdId, "writesClosed");
            return;
        }

        if (!Enqueue(() => Write(command)))
        {
            Fail(command.CmdId, "stopped");
        }
    }

    /// <summary>Stops the deleting of profiles, then ends the queue and waits, with a time limit, for the queued writes.</summary>
    public void Dispose()
    {
        if (_jobs.IsAddingCompleted)
        {
            return;
        }

        _profiles?.Dispose();
        _jobs.CompleteAdding();
        if (!_thread.Join(StopBudget))
        {
            _log.Warn(Src, "preferencesStoreStopTimeout");
        }
    }

    private bool Enqueue(System.Action job)
    {
        try
        {
            _jobs.Add(job);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void Run()
    {
        foreach (var job in _jobs.GetConsumingEnumerable())
        {
            job();
        }
    }

    // Nothing may leave this method: the thread is the port, and a port does not throw (AD-4).
    private void Write(ApplyPreferenceChange command)
    {
        try
        {
            _atStep?.Invoke();
            var file = ReadFile(out var previous, out var error);
            if (file is null)
            {
                Fail(command.CmdId, error!);
                return;
            }

            var changed = SettingsReducer.Apply(file, command.Change, command.Initial);
            var bytes = Bytes(changed);
            Replace(bytes, previous);
            _atStep?.Invoke();

            _post(new PreferencesChanged(command.CmdId, PreferencesReader.Read(changed, _hasTechnicalFile).Preferences!));
            _lastGood.Write(Preferences.FileName, bytes);
            if (command.Change is TileRemovedPreference { WithProfile: true } removed)
            {
                Clean(removed.AppId);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command.CmdId, ex.GetType().Name);
        }
    }

    private void Clean(string appId) => _profiles?.Remove(appId, () => Enqueue(() => Forget(appId)));

    // The names that the last starts left (AD-25), from the file on disk. A name with an entry in ownApps stays: a person put the tile back.
    private void CleanListedProfiles()
    {
        if (_profiles is null)
        {
            return;
        }

        try
        {
            if (ReadFile(out _, out var error) is not { } file)
            {
                _log.Warn(Src, "removedProfilesUnread", new Dictionary<string, object?> { ["reason"] = error });
                return;
            }

            foreach (var appId in PreferencesReader.Read(file, _hasTechnicalFile).Preferences!.RemovedProfiles)
            {
                if (!SettingsReducer.HasOwnEntry(file, appId))
                {
                    Clean(appId);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, "removedProfilesUnread", new Dictionary<string, object?> { ["reason"] = ex.GetType().Name });
        }
    }

    // The folder is gone, so the name leaves the list (AD-25). No PreferencesChanged: no screen shows the list, and no request waits for it.
    private void Forget(string appId)
    {
        try
        {
            if (ReadFile(out var previous, out var error) is not { } file)
            {
                ForgetFailed(appId, error!);
                return;
            }

            var changed = SettingsReducer.ForgetProfile(file, appId);
            if (JsonNode.DeepEquals(file, changed))
            {
                return;
            }

            var bytes = Bytes(changed);
            Replace(bytes, previous);
            _lastGood.Write(Preferences.FileName, bytes);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            ForgetFailed(appId, ex.GetType().Name);
        }
    }

    private void ForgetFailed(string appId, string reason) =>
        _log.Warn(Src, "removedProfileForgetFailed", new Dictionary<string, object?> { ["appId"] = appId, ["reason"] = reason });

    private static byte[] Bytes(JsonObject file) => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(SettingsReducer.Serialize(file));

    // The file as it is on disk now, so a change that a person made between two writes stays. A missing file is an empty object, and then there are no previous bytes.
    private JsonObject? ReadFile(out byte[]? previous, out string? error)
    {
        try
        {
            previous = File.ReadAllBytes(_path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            previous = null;
            error = null;
            return [];
        }

        using var text = new StreamReader(new MemoryStream(previous), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var file = PreferencesReader.Parse(text.ReadToEnd(), out var parseError);
        error = parseError?.Reason;
        return file;
    }

    private void Replace(byte[] bytes, byte[]? previous)
    {
        Directory.CreateDirectory(_configDir);
        var backup = _path + ".bak";
        try
        {
            _atStep?.Invoke();
            var temporary = AtomicFile.WriteTemporary(_path, bytes);
            if (previous is not null)
            {
                _atStep?.Invoke();
                AtomicFile.WriteAllBytes(backup, previous);
            }

            _atStep?.Invoke();
            Move(temporary);
        }
        catch
        {
            // The old file is still in place, because only the last step touches its name.
            Delete(AtomicFile.TemporaryPath(_path));
            Delete(AtomicFile.TemporaryPath(backup));
            throw;
        }
    }

    // One move over the file (AD-24). Another program (an antivirus, an editor) can hold the file open, so the move has a few tries.
    private void Move(string temporary)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temporary, _path, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < MoveTries && ex is IOException or UnauthorizedAccessException)
            {
                Task.Delay(MovePause, _time).GetAwaiter().GetResult();
            }
        }
    }

    private void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Warn(Src, "preferencesTemporaryLeft", new Dictionary<string, object?> { ["reason"] = ex.GetType().Name });
        }
    }

    private void Fail(long cmdId, string reason)
    {
        _log.Warn(Src, "preferencesWriteFailed", new Dictionary<string, object?>
        {
            ["cmdId"] = cmdId,
            ["file"] = Preferences.FileName,
            ["reason"] = reason,
        });
        _post(new CommandFailed(cmdId, ErrorCode.PreferencesWriteFailed));
    }
}
