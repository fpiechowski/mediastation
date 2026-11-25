using System.Text.Json;
using MediaStation.App.Platform.Audio;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>A journal store in memory: what <c>Read</c> gives, and every <c>Write</c> in order (AD-5).</summary>
internal sealed class FakeJournalStore : IAudioMuteJournalStore
{
    public AudioMuteJournalRead Initial { get; set; } = new AudioMuteJournalRead.Missing();

    public List<IReadOnlyList<AudioMuteJournalEntry>> Writes { get; } = [];

    /// <summary>When set, the next writes throw it and leave <see cref="Writes"/> alone.</summary>
    public Exception? WriteFailure { get; set; }

    public IReadOnlyList<AudioMuteJournalEntry> Last => Writes[^1];

    public AudioMuteJournalRead Read() => Initial;

    public void Write(IReadOnlyList<AudioMuteJournalEntry> entries)
    {
        if (WriteFailure is not null)
        {
            throw WriteFailure;
        }

        Writes.Add([.. entries]);
    }
}

/// <summary>Identities of live processes; a pid that is not set is a process that is gone.</summary>
internal sealed class FakeIdentities : IProcessIdentitySource
{
    private readonly Dictionary<int, ProcessIdentity> _live = [];

    public static readonly DateTimeOffset Epoch = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    /// <summary>The identity <see cref="Live"/> gives a pid: a start time and an exe path that depend on it.</summary>
    public static ProcessIdentity IdentityOf(int pid) => new(Epoch.AddSeconds(pid), $@"C:\apps\p{pid}.exe");

    public int Lookups { get; private set; }

    public FakeIdentities Live(params int[] pids)
    {
        foreach (var pid in pids)
        {
            _live[pid] = IdentityOf(pid);
        }

        return this;
    }

    public FakeIdentities Gone(int pid)
    {
        _live.Remove(pid);
        return this;
    }

    public FakeIdentities Reused(int pid, DateTimeOffset newStart)
    {
        _live[pid] = new ProcessIdentity(newStart, $@"C:\apps\p{pid}.exe");
        return this;
    }

    public ProcessIdentity? TryGet(int pid)
    {
        Lookups++;
        return _live.GetValueOrDefault(pid);
    }
}

/// <summary>The journal of the muted sessions (AD-5, AD-13): its format, when it writes and the file it lives in.</summary>
public class AudioMuteJournalTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ms-audio-journal-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static AudioMuteJournalEntry EntryOf(int pid)
    {
        var identity = FakeIdentities.IdentityOf(pid);
        return new AudioMuteJournalEntry(pid, identity.StartTime, identity.Exe);
    }

    [Fact]
    public void An_entry_has_exactly_the_three_fields_and_the_start_time_keeps_every_tick()
    {
        var start = new DateTimeOffset(2026, 11, 25, 10, 11, 12, TimeSpan.Zero).AddTicks(1234567);

        var json = AudioMuteJournalFormat.Serialize([new AudioMuteJournalEntry(4321, start, @"C:\Edge\msedge.exe")]);

        using var document = JsonDocument.Parse(json);
        var item = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal(["exe", "pid", "startTime"], item.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(4321, item.GetProperty("pid").GetInt32());
        Assert.Equal(@"C:\Edge\msedge.exe", item.GetProperty("exe").GetString());
        Assert.Equal("2026-11-25T10:11:12.1234567Z", item.GetProperty("startTime").GetString());
        var back = Assert.IsType<AudioMuteJournalRead.Entries>(AudioMuteJournalFormat.Parse(json));
        Assert.Equal(start, Assert.Single(back.Items).StartTime);
    }

    [Fact]
    public void An_empty_journal_is_an_empty_array_and_reads_back_as_no_entries()
    {
        var json = AudioMuteJournalFormat.Serialize([]);

        Assert.Equal("[]", json.Trim());
        Assert.Empty(Assert.IsType<AudioMuteJournalRead.Entries>(AudioMuteJournalFormat.Parse(json)).Items);
    }

    [Theory]
    [InlineData("not json", "badJson")]
    [InlineData("", "badJson")]
    [InlineData("{}", "notArray")]
    [InlineData("""{"entries":[]}""", "notArray")]
    [InlineData("42", "notArray")]
    [InlineData("""[1]""", "badEntry")]
    [InlineData("""[{"pid":1,"startTime":"2026-11-25T10:00:00Z"}]""", "badEntry")]
    [InlineData("""[{"pid":1,"startTime":"2026-11-25T10:00:00Z","exe":"C:\\a.exe","extra":true}]""", "badEntry")]
    [InlineData("""[{"pid":1,"startTime":"2026-11-25T10:00:00Z","exe":"C:\\a.exe","exe":"C:\\b.exe"}]""", "badEntry")]
    [InlineData("""[{"pid":"1","startTime":"2026-11-25T10:00:00Z","exe":"C:\\a.exe"}]""", "badEntry")]
    [InlineData("""[{"pid":1,"startTime":"yesterday","exe":"C:\\a.exe"}]""", "badEntry")]
    [InlineData("""[{"pid":1,"startTime":"2026-11-25T10:00:00Z","exe":""}]""", "badEntry")]
    [InlineData("""[{"pid":0,"startTime":"2026-11-25T10:00:00Z","exe":"C:\\a.exe"}]""", "badEntry")]
    public void A_file_that_is_not_a_journal_is_unreadable_with_a_reason(string json, string reason)
    {
        var read = Assert.IsType<AudioMuteJournalRead.Unreadable>(AudioMuteJournalFormat.Parse(json));

        Assert.Equal(reason, read.Reason);
    }

    [Fact]
    public void Update_writes_only_when_the_set_of_muted_pids_changes()
    {
        var store = new FakeJournalStore();
        var journal = new AudioMuteJournal(store, new FakeIdentities().Live(11, 12, 13), new RecordingLog());

        journal.Update([11, 12]);
        journal.Update([11, 12]);
        journal.Update([12, 11]);
        journal.Update([11, 12]);

        var write = Assert.Single(store.Writes);
        Assert.Equal([EntryOf(11), EntryOf(12)], write);

        journal.Update([11, 12, 13]);
        journal.Update([12]);

        Assert.Equal(3, store.Writes.Count);
        Assert.Equal([EntryOf(11), EntryOf(12), EntryOf(13)], store.Writes[1]);
        Assert.Equal([EntryOf(12)], store.Last);
    }

    [Fact]
    public void The_identity_of_a_pid_is_read_once_when_it_is_added()
    {
        var identities = new FakeIdentities().Live(11);
        var journal = new AudioMuteJournal(new FakeJournalStore(), identities, new RecordingLog());

        journal.Update([11]);
        journal.Update([11]);
        journal.Update([11]);

        Assert.Equal(1, identities.Lookups);
    }

    [Fact]
    public void A_process_that_cannot_be_identified_stays_out_and_causes_no_write()
    {
        var store = new FakeJournalStore();
        var journal = new AudioMuteJournal(store, new FakeIdentities().Live(11), new RecordingLog());

        journal.Update([11, 77]);

        Assert.Equal([EntryOf(11)], Assert.Single(store.Writes));
        journal.Update([11, 77]);
        Assert.Single(store.Writes);
    }

    [Fact]
    public void Entries_of_the_earlier_instance_stay_in_every_write_until_the_cleanup_completes()
    {
        var store = new FakeJournalStore { Initial = new AudioMuteJournalRead.Entries([EntryOf(21), EntryOf(22)]) };
        var journal = new AudioMuteJournal(store, new FakeIdentities().Live(21, 22, 31), new RecordingLog());

        journal.Update([31]);

        // The own entry for pid 22 and the same start replaces the old one: one entry, not two.
        Assert.Equal([EntryOf(21), EntryOf(22), EntryOf(31)], store.Last);
        journal.Update([22, 31]);
        Assert.Equal([EntryOf(21), EntryOf(22), EntryOf(31)], store.Last);
        journal.Update([]);
        Assert.Equal([EntryOf(21), EntryOf(22)], store.Last);

        Assert.Equal([EntryOf(21), EntryOf(22)], journal.TakeStale());
        Assert.Empty(journal.TakeStale());
        journal.Update([22]);
        journal.CompleteCleanup();
        Assert.Equal([EntryOf(22)], store.Last);
    }

    [Fact]
    public void An_entry_with_the_same_pid_and_another_start_is_not_replaced_by_the_own_one()
    {
        var old = new AudioMuteJournalEntry(22, FakeIdentities.Epoch.AddDays(-1), @"C:\apps\p22.exe");
        var store = new FakeJournalStore { Initial = new AudioMuteJournalRead.Entries([old]) };
        var journal = new AudioMuteJournal(store, new FakeIdentities().Live(22), new RecordingLog());

        journal.Update([22]);

        Assert.Equal([old, EntryOf(22)], store.Last);
    }

    [Fact]
    public void A_missing_journal_has_no_stale_entries_and_the_cleanup_creates_no_file()
    {
        var store = new FakeJournalStore();
        var journal = new AudioMuteJournal(store, new FakeIdentities(), new RecordingLog());

        Assert.Empty(journal.TakeStale());
        journal.CompleteCleanup();

        Assert.Empty(store.Writes);
    }

    [Fact]
    public void An_unreadable_journal_is_reported_and_replaced_by_the_next_write()
    {
        var log = new RecordingLog();
        var store = new FakeJournalStore { Initial = new AudioMuteJournalRead.Unreadable("badJson") };
        var journal = new AudioMuteJournal(store, new FakeIdentities().Live(11), log);

        var warning = Assert.Single(log.Entries, entry => entry.Msg == "audioMuteJournalUnreadable");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal("badJson", warning.Data!["reason"]);
        Assert.Empty(journal.TakeStale());

        // Nothing changed, but the broken file is still there: the first update overwrites it.
        journal.Update([]);

        Assert.Equal([], Assert.Single(store.Writes));
    }

    [Fact]
    public void A_failed_write_is_logged_once_and_retried_by_the_next_update()
    {
        var log = new RecordingLog();
        var store = new FakeJournalStore { WriteFailure = new IOException("disk full") };
        var journal = new AudioMuteJournal(store, new FakeIdentities().Live(11, 12), log);

        journal.Update([11]);
        journal.Update([11]);
        journal.Update([11, 12]);

        var warning = Assert.Single(log.Entries, entry => entry.Msg == "audioMuteJournalWriteFailed");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Empty(store.Writes);

        store.WriteFailure = null;
        journal.Update([11, 12]);

        Assert.Equal([EntryOf(11), EntryOf(12)], Assert.Single(store.Writes));

        // A new failure after a success is a new entry.
        store.WriteFailure = new IOException("again");
        journal.Update([11]);
        Assert.Equal(2, log.Entries.Count(entry => entry.Msg == "audioMuteJournalWriteFailed"));
    }

    [Fact]
    public void A_throwing_store_or_identity_source_never_reaches_the_caller()
    {
        var log = new RecordingLog();
        var journal = new AudioMuteJournal(new ThrowingStore(), new ThrowingIdentities(), log);

        journal.Update([11]);
        journal.CompleteCleanup();

        Assert.Contains(log.Entries, entry => entry.Msg == "audioMuteJournalUnreadable");
    }

    [Fact]
    public void The_file_round_trips_and_leaves_no_temporary_file()
    {
        var path = Path.Combine(_dir, "audio-muted.json");
        var file = new AudioMuteJournalFile(path);
        Assert.IsType<AudioMuteJournalRead.Missing>(file.Read());

        file.Write([EntryOf(11), EntryOf(12)]);

        var read = Assert.IsType<AudioMuteJournalRead.Entries>(file.Read());
        Assert.Equal([EntryOf(11), EntryOf(12)], read.Items);
        Assert.False(File.Exists(file.TempPath));
        Assert.Equal((byte)'[', File.ReadAllBytes(path)[0]);
    }

    [Fact]
    public void A_write_cut_between_the_temporary_file_and_the_replace_leaves_the_old_journal()
    {
        var path = Path.Combine(_dir, "audio-muted.json");
        new AudioMuteJournalFile(path).Write([EntryOf(11)]);
        var before = File.ReadAllText(path);
        var failing = new AudioMuteJournalFile(path, beforeReplace: () => throw new IOException("power cut"));

        Assert.Throws<IOException>(() => failing.Write([EntryOf(11), EntryOf(12)]));

        Assert.Equal(before, File.ReadAllText(path));
        Assert.True(File.Exists(failing.TempPath));

        // The reader never reads the temporary file, and the next successful write replaces it.
        var read = Assert.IsType<AudioMuteJournalRead.Entries>(new AudioMuteJournalFile(path).Read());
        Assert.Equal([EntryOf(11)], read.Items);
        new AudioMuteJournalFile(path).Write([EntryOf(12)]);
        Assert.Equal([EntryOf(12)], Assert.IsType<AudioMuteJournalRead.Entries>(new AudioMuteJournalFile(path).Read()).Items);
    }

    [Fact]
    public void A_broken_file_reads_as_unreadable_and_a_locked_one_does_too()
    {
        var path = Path.Combine(_dir, "audio-muted.json");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(path, "{ not a journal");
        var file = new AudioMuteJournalFile(path);

        Assert.Equal("badJson", Assert.IsType<AudioMuteJournalRead.Unreadable>(file.Read()).Reason);

        using var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.IsType<AudioMuteJournalRead.Unreadable>(file.Read());
    }

    private sealed class ThrowingStore : IAudioMuteJournalStore
    {
        public AudioMuteJournalRead Read() => throw new InvalidOperationException("read");

        public void Write(IReadOnlyList<AudioMuteJournalEntry> entries) => throw new InvalidOperationException("write");
    }

    private sealed class ThrowingIdentities : IProcessIdentitySource
    {
        public ProcessIdentity? TryGet(int pid) => throw new InvalidOperationException("identity");
    }
}
