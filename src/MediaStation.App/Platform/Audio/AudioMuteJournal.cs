using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Audio;

/// <summary>
/// One process whose audio session the AudioRouter muted (AD-5, AD-13): the three fields of <c>audio-muted.json</c> and nothing else.
/// <see cref="StartTime"/> is the creation time of the process in UTC; with <see cref="Pid"/> it tells the same process from a later one
/// that got the pid back (AD-15).
/// </summary>
internal sealed record AudioMuteJournalEntry(int Pid, DateTimeOffset StartTime, string Exe);

/// <summary>The outcome of reading the journal file.</summary>
internal abstract record AudioMuteJournalRead
{
    /// <summary>There is no file: nothing was muted by an earlier instance.</summary>
    public sealed record Missing : AudioMuteJournalRead;

    /// <summary>The entries of the file.</summary>
    public sealed record Entries(IReadOnlyList<AudioMuteJournalEntry> Items) : AudioMuteJournalRead;

    /// <summary>The file exists but is not a journal (bad JSON, not an array, an object with a missing or an extra field, locked).</summary>
    public sealed record Unreadable(string Reason) : AudioMuteJournalRead;
}

/// <summary>The place the journal lives in; the file one is <see cref="AudioMuteJournalFile"/>.</summary>
internal interface IAudioMuteJournalStore
{
    AudioMuteJournalRead Read();

    /// <summary>Replaces the whole journal. Throws when the write fails; the previous journal must stay intact then.</summary>
    void Write(IReadOnlyList<AudioMuteJournalEntry> entries);
}

/// <summary>The JSON of the journal: an array of objects with exactly <c>pid</c>, <c>startTime</c> and <c>exe</c> (AD-13).</summary>
internal static class AudioMuteJournalFormat
{
    private const string PidField = "pid";
    private const string StartTimeField = "startTime";
    private const string ExeField = "exe";

    public static string Serialize(IReadOnlyList<AudioMuteJournalEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        using var stream = new global::System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartArray();
            foreach (var entry in entries)
            {
                writer.WriteStartObject();
                writer.WriteNumber(PidField, entry.Pid);
                writer.WriteString(StartTimeField, entry.StartTime.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
                writer.WriteString(ExeField, entry.Exe);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return global::System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The entries of <paramref name="json"/>, or the reason it is not a journal. Any other field than the three, or one missing, is not one.</summary>
    public static AudioMuteJournalRead Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return new AudioMuteJournalRead.Unreadable("badJson");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return new AudioMuteJournalRead.Unreadable("notArray");
            }

            var items = new List<AudioMuteJournalEntry>();
            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (!TryParseEntry(element, out var entry))
                {
                    return new AudioMuteJournalRead.Unreadable("badEntry");
                }

                items.Add(entry);
            }

            return new AudioMuteJournalRead.Entries(items);
        }
    }

    private static bool TryParseEntry(JsonElement element, out AudioMuteJournalEntry entry)
    {
        entry = null!;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        int? pid = null;
        DateTimeOffset? start = null;
        string? exe = null;
        var fields = 0;
        foreach (var property in element.EnumerateObject())
        {
            fields++;
            switch (property.Name)
            {
                case PidField when property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out var number) && number > 0:
                    pid = number;
                    break;
                case StartTimeField when property.Value.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(property.Value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed):
                    start = parsed.ToUniversalTime();
                    break;
                case ExeField when property.Value.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(property.Value.GetString()):
                    exe = property.Value.GetString();
                    break;
                default:
                    return false;
            }
        }

        if (fields != 3 || pid is null || start is null || exe is null)
        {
            return false;
        }

        entry = new AudioMuteJournalEntry(pid.Value, start.Value, exe);
        return true;
    }
}

/// <summary>
/// The journal of the sessions the AudioRouter muted (AD-5, "Awaria MediaStation a wyciszenie zapamiętane przez Windows"): Windows remembers a
/// mute per exe path, so a crash can leave <c>msedge.exe</c> or <c>Moonlight.exe</c> muted outside MediaStation. Pure logic over a store and
/// an identity source, so it is testable without Win32. It writes only when the set of muted pids changes, never on a scan without a change.
/// The entries of the earlier instance stay in the file until <see cref="CompleteCleanup"/>: every write is the old entries plus the own ones.
/// Used only from the <c>audio-router</c> thread.
/// </summary>
internal sealed class AudioMuteJournal
{
    /// <summary>Source of the journal's log entries, the same as the AudioRouter's.</summary>
    private const string Src = AudioRouterEngine.Src;

    private readonly IAudioMuteJournalStore _store;
    private readonly IProcessIdentitySource _identities;
    private readonly ILog _log;
    private readonly Dictionary<int, AudioMuteJournalEntry> _own = [];
    private List<AudioMuteJournalEntry> _stale = [];
    private bool _needsWrite;
    private bool _writeFailureLogged;

    public AudioMuteJournal(IAudioMuteJournalStore store, IProcessIdentitySource identities, ILog log)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(identities);
        ArgumentNullException.ThrowIfNull(log);

        _store = store;
        _identities = identities;
        _log = log;

        switch (SafeRead())
        {
            case AudioMuteJournalRead.Entries entries:
                _stale = [.. entries.Items];
                break;
            case AudioMuteJournalRead.Unreadable unreadable:
                // Nothing to clean from it; the next write replaces the broken file.
                _needsWrite = true;
                _log.Warn(Src, "audioMuteJournalUnreadable", new Dictionary<string, object?> { ["reason"] = unreadable.Reason });
                break;
        }
    }

    /// <summary>The pids with an entry of this instance.</summary>
    public IReadOnlyCollection<int> OwnPids => _own.Keys;

    /// <summary>The entries of the earlier instance that no cleanup has handled yet.</summary>
    public IReadOnlyList<AudioMuteJournalEntry> Stale => _stale;

    /// <summary>
    /// Brings the journal to <paramref name="mutedPids"/>: a pid that is new gets its identity read once and is written, a pid that is gone is dropped.
    /// A process that cannot be identified (gone, no access) stays out. No write when the set did not change.
    /// </summary>
    public void Update(IReadOnlyCollection<int> mutedPids)
    {
        ArgumentNullException.ThrowIfNull(mutedPids);

        var changed = false;
        foreach (var gone in _own.Keys.Where(pid => !mutedPids.Contains(pid)).ToArray())
        {
            _own.Remove(gone);
            changed = true;
        }

        foreach (var pid in mutedPids)
        {
            if (_own.ContainsKey(pid))
            {
                continue;
            }

            if (SafeIdentity(pid) is { } identity)
            {
                _own[pid] = new AudioMuteJournalEntry(pid, identity.StartTime, identity.Exe);
                changed = true;
            }
        }

        if (changed || _needsWrite)
        {
            Write();
        }
    }

    /// <summary>The entries of the earlier instance, and none any more: the cleanup now owns them.</summary>
    public IReadOnlyList<AudioMuteJournalEntry> TakeStale()
    {
        var taken = _stale;
        _stale = [];

        // The file still holds them, so the journal is rewritten when the cleanup completes.
        _needsWrite |= taken.Count > 0;
        return taken;
    }

    /// <summary>The journal after the cleanup: only the entries of this instance.</summary>
    public void CompleteCleanup()
    {
        if (_needsWrite)
        {
            Write();
        }
    }

    private void Write()
    {
        // An entry of the earlier instance that this one muted again (same pid and start) is the own entry, written once.
        var entries = _stale
            .Where(old => !_own.TryGetValue(old.Pid, out var own) || own.StartTime != old.StartTime)
            .Concat(_own.Values.OrderBy(entry => entry.Pid))
            .ToArray();
        try
        {
            _store.Write(entries);
            _needsWrite = false;
            _writeFailureLogged = false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The old file stays; the next update retries, and the log gets one entry until a write succeeds.
            _needsWrite = true;
            if (!_writeFailureLogged)
            {
                _writeFailureLogged = true;
                _log.Warn(Src, "audioMuteJournalWriteFailed", error: ex);
            }
        }
    }

    private AudioMuteJournalRead SafeRead()
    {
        try
        {
            return _store.Read();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new AudioMuteJournalRead.Unreadable(ex.GetType().Name);
        }
    }

    private ProcessIdentity? SafeIdentity(int pid)
    {
        try
        {
            return _identities.TryGet(pid);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
