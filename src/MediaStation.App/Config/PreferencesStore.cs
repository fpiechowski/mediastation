using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using MediaStation.App.Supervise;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Config;

/// <summary>
/// The only writer of <c>config\preferences.json</c> (AD-24), with one queue and one thread. It is closed until <see cref="OpenWrites"/>: before the first
/// readiness nothing in <c>config\</c> may change, because a rollback must find the config of the previous version (AD-17). A write reads the file from
/// disk, applies the change with <see cref="SettingsReducer"/>, writes a temporary file with a flush to disk and replaces the file; the previous content
/// stays in <c>.bak</c>. No value of a choice goes to the log.
/// </summary>
internal sealed class PreferencesStore : IPreferencesPort, IDisposable
{
    public const string Src = "config";

    private static readonly TimeSpan StopBudget = TimeSpan.FromSeconds(5);

    private readonly string _configDir;
    private readonly string _path;
    private readonly bool _hasTechnicalFile;
    private readonly IReadOnlyList<(string File, byte[] Bytes)> _loaded;
    private readonly LastGoodCopy _lastGood;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly System.Action? _beforeReplace;
    private readonly BlockingCollection<System.Action> _jobs = [];
    private readonly Thread _thread;
    private volatile bool _open;

    /// <param name="loaded">The files that this start read, as bytes: the last good copy takes them, not a second read.</param>
    /// <param name="beforeReplace">Test seam: runs after the temporary file is complete and before it replaces the file.</param>
    public PreferencesStore(
        string configDir,
        bool hasTechnicalFile,
        IReadOnlyList<(string File, byte[] Bytes)> loaded,
        Action<IOrchestratorMessage> post,
        ILog log,
        System.Action? beforeReplace = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(configDir);
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _configDir = configDir;
        _path = Path.Combine(configDir, Preferences.FileName);
        _hasTechnicalFile = hasTechnicalFile;
        _loaded = loaded;
        _lastGood = new LastGoodCopy(configDir, log);
        _post = post;
        _log = log;
        _beforeReplace = beforeReplace;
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

    /// <summary>Ends the queue and waits, with a time limit, for the queued writes.</summary>
    public void Dispose()
    {
        if (_jobs.IsAddingCompleted)
        {
            return;
        }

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
            var file = ReadFile(out var error);
            if (file is null)
            {
                Fail(command.CmdId, error!);
                return;
            }

            var changed = SettingsReducer.Apply(file, command.Change);
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(SettingsReducer.Serialize(changed));
            Replace(bytes);

            _post(new PreferencesChanged(command.CmdId, PreferencesReader.Read(changed, _hasTechnicalFile).Preferences!));
            _lastGood.Write(Preferences.FileName, bytes);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command.CmdId, ex.GetType().Name);
        }
    }

    // The file as it is on disk now, so a change that a person made between two writes stays. A missing file is an empty object.
    private JsonObject? ReadFile(out string? error)
    {
        string text;
        try
        {
            text = File.ReadAllText(_path);
        }
        catch (FileNotFoundException)
        {
            error = null;
            return [];
        }
        catch (DirectoryNotFoundException)
        {
            error = null;
            return [];
        }

        var file = PreferencesReader.Parse(text, out var parseError);
        error = parseError?.Reason;
        return file;
    }

    private void Replace(byte[] bytes)
    {
        Directory.CreateDirectory(_configDir);
        var backup = _path + ".bak";
        var existed = File.Exists(_path);
        try
        {
            var temporary = AtomicFile.WriteTemporary(_path, bytes);
            _beforeReplace?.Invoke();
            if (File.Exists(_path))
            {
                File.Replace(temporary, _path, backup);
            }
            else
            {
                File.Move(temporary, _path);
            }
        }
        catch
        {
            // File.Replace can fail after it moved the old file to the backup; the file comes back from there. Without a file before the write, the backup is an older one.
            Recover(existed ? backup : null);
            throw;
        }
    }

    private void Recover(string? backup)
    {
        try
        {
            // The restore comes first: the handle that stopped the replace can also stop the delete of the temporary file.
            if (backup is not null && !File.Exists(_path) && File.Exists(backup))
            {
                File.Copy(backup, _path);
            }

            File.Delete(AtomicFile.TemporaryPath(_path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Warn(Src, "preferencesRecoveryFailed", new Dictionary<string, object?> { ["reason"] = ex.GetType().Name });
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
