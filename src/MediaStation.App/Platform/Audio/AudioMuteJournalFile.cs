using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MediaStation.App.Platform.Audio;

/// <summary>
/// The journal on a file (<c>&lt;data root&gt;\audio-muted.json</c>, AD-17). A write goes to <c>audio-muted.json.tmp</c> with a flush to disk and
/// replaces the journal by a move, so a write cut anywhere leaves the previous journal. A reader never reads the <c>.tmp</c> file.
/// </summary>
internal sealed class AudioMuteJournalFile : IAudioMuteJournalStore
{
    private readonly string _path;
    private readonly global::System.Action? _beforeReplace;

    /// <param name="path">The journal file.</param>
    /// <param name="beforeReplace">Test seam: runs after the temporary file is complete and before it replaces the journal.</param>
    public AudioMuteJournalFile(string path, global::System.Action? beforeReplace = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        _path = path;
        _beforeReplace = beforeReplace;
    }

    /// <summary>The temporary file a write goes through.</summary>
    internal string TempPath => _path + ".tmp";

    public AudioMuteJournalRead Read()
    {
        if (!File.Exists(_path))
        {
            return new AudioMuteJournalRead.Missing();
        }

        try
        {
            return AudioMuteJournalFormat.Parse(File.ReadAllText(_path, Encoding.UTF8));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new AudioMuteJournalRead.Unreadable(ex.GetType().Name);
        }
    }

    public void Write(IReadOnlyList<AudioMuteJournalEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(AudioMuteJournalFormat.Serialize(entries));
        using (var stream = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }

        _beforeReplace?.Invoke();
        File.Move(TempPath, _path, overwrite: true);
    }
}
