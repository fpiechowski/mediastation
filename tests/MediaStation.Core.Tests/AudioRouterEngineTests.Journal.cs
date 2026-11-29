using MediaStation.App.Platform.Audio;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// The journal of the muted sessions in the engine (AD-5, AD-13) and the cleanup after a crash: when the journal is written, what the cleanup does with each
/// kind of entry, and the unmuting of everything before the process dies.
/// </summary>
public partial class AudioRouterEngineTests
{
    // Live processes of the tree of the journal tests: 100 -> 200 -> 300 and under it 22; outside the tree 21, 900 and 31 (31 is gone).
    private static readonly KeyValuePair<int, int>[] JournalProcesses =
    [
        new(1, 0), new(100, 1), new(200, 100), new(300, 200), new(22, 100), new(21, 1), new(900, 1),
    ];

    private static AudioMuteJournalEntry JournalEntry(int pid)
    {
        var identity = FakeIdentities.IdentityOf(pid);
        return new AudioMuteJournalEntry(pid, identity.StartTime, identity.Exe);
    }

    private static (AudioRouterEngine Engine, FakeBackend Backend, RecordingLog Log, FakeJournalStore Store, FakeIdentities Identities) CreateJournaled(
        params AudioMuteJournalEntry[] stale)
    {
        var log = new RecordingLog();
        var backend = new FakeBackend { Processes = JournalProcesses };
        var store = new FakeJournalStore { Initial = new AudioMuteJournalRead.Entries(stale) };
        var identities = new FakeIdentities().Live(100, 200, 300, 22, 21, 900, 13);
        var engine = new AudioRouterEngine(() => backend, () => backend.Processes, log, new AudioMuteJournal(store, identities, log), identities);
        return (engine, backend, log, store, identities);
    }

    [Fact]
    public void Muting_a_tree_writes_the_journal_once_with_a_process_per_muted_pid()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        backend.Add("a", pid: 200);
        backend.Add("b", pid: 300);
        backend.Add("foreign", pid: 900);

        engine.Execute(new MuteProcessTree(1, 100));

        Assert.Equal([JournalEntry(200), JournalEntry(300)], Assert.Single(store.Writes));
    }

    [Fact]
    public void Scans_without_a_change_of_the_muted_set_write_nothing()
    {
        var (engine, backend, _, store, identities) = CreateJournaled();
        backend.Add("a", pid: 200);
        engine.Execute(new MuteProcessTree(1, 100));
        var lookups = identities.Lookups;

        for (var scan = 0; scan < 5; scan++)
        {
            engine.Sweep();
        }

        Assert.Single(store.Writes);
        Assert.Equal(lookups, identities.Lookups);
    }

    [Fact]
    public void A_new_session_in_a_muted_tree_is_written_by_the_scan_that_mutes_it()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        backend.Add("a", pid: 200);
        engine.Execute(new MuteProcessTree(1, 100));

        backend.Add("b", pid: 300);
        engine.Sweep();
        engine.Sweep();

        Assert.Equal(2, store.Writes.Count);
        Assert.Equal([JournalEntry(200), JournalEntry(300)], store.Last);
    }

    [Fact]
    public void A_second_session_of_a_pid_already_in_the_journal_writes_nothing()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        backend.Add("a", pid: 200);
        engine.Execute(new MuteProcessTree(1, 100));

        backend.Add("a2", pid: 200);
        engine.Sweep();

        Assert.Single(store.Writes);
    }

    [Theory]
    [InlineData("unmute")]
    [InlineData("forget")]
    [InlineData("rootDies")]
    [InlineData("dispose")]
    public void The_entry_goes_when_the_mute_ends_in_any_way(string how)
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        var session = backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));
        Assert.Equal([JournalEntry(300)], store.Last);

        switch (how)
        {
            case "unmute":
                engine.Execute(new UnmuteProcessTree(2, 100));
                break;
            case "forget":
                engine.Execute(new ForgetProcessTree(2, 100));
                break;
            case "rootDies":
                backend.Processes = [new(1, 0), new(900, 1), new(300, 200), new(200, 100)];
                engine.Sweep();
                break;
            default:
                engine.Dispose();
                break;
        }

        Assert.False(session.Muted);
        Assert.Equal(2, store.Writes.Count);
        Assert.Empty(store.Last);
    }

    [Fact]
    public void A_session_that_leaves_the_mixer_while_its_process_lives_keeps_the_pid_in_the_journal()
    {
        // DW-321: the mute of a live process stays in the journal after its session is gone, so a crash now still leaves an entry to clean up.
        var (engine, backend, _, store, identities) = CreateJournaled();
        var session = backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));
        var lookups = identities.Lookups;

        backend.Sessions.Remove(session);
        engine.Sweep();
        engine.Sweep();

        Assert.Equal([JournalEntry(300)], store.Last);
        Assert.Single(store.Writes);
        Assert.Equal(lookups, identities.Lookups);
    }

    [Theory]
    [InlineData("unmute")]
    [InlineData("forget")]
    [InlineData("rootDies")]
    [InlineData("dispose")]
    public void The_pid_kept_after_its_session_left_goes_when_the_mute_ends_in_any_way(string how)
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        var session = backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));
        backend.Sessions.Remove(session);
        engine.Sweep();
        Assert.Equal([JournalEntry(300)], store.Last);
        Assert.Single(store.Writes);

        switch (how)
        {
            case "unmute":
                engine.Execute(new UnmuteProcessTree(2, 100));
                break;
            case "forget":
                engine.Execute(new ForgetProcessTree(2, 100));
                break;
            case "rootDies":
                backend.Processes = [new(1, 0), new(900, 1), new(300, 200), new(200, 100)];
                engine.Sweep();
                break;
            default:
                engine.Dispose();
                break;
        }

        Assert.Equal(2, store.Writes.Count);
        Assert.Empty(store.Last);
    }

    [Theory]
    [InlineData("unmute")]
    [InlineData("dispose")]
    public void The_pid_kept_after_its_session_left_goes_with_the_mute_while_another_session_stays(string how)
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        var gone = backend.Add("a", pid: 300);
        var stays = backend.Add("b", pid: 22);
        engine.Execute(new MuteProcessTree(1, 100));
        backend.Sessions.Remove(gone);
        engine.Sweep();
        Assert.Equal([JournalEntry(22), JournalEntry(300)], store.Last);
        Assert.Single(store.Writes);

        if (how == "unmute")
        {
            engine.Execute(new UnmuteProcessTree(2, 100));
        }
        else
        {
            engine.Dispose();
        }

        Assert.False(stays.Muted);
        Assert.Equal(2, store.Writes.Count);
        Assert.Empty(store.Last);
    }

    [Fact]
    public void A_process_that_ends_muted_stays_in_the_journal_and_the_cleanup_after_a_crash_reports_it()
    {
        var (engine, backend, _, store, identities) = CreateJournaled();
        var session = backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));

        backend.Sessions.Remove(session);
        identities.Gone(300);
        backend.Processes = [new(1, 0), new(100, 1), new(200, 100), new(22, 100), new(21, 1), new(900, 1)];
        engine.Sweep();
        Assert.Equal([JournalEntry(300)], store.Last);

        // The crash: no Dispose. The next instance reads the last write, and the process is not there any more.
        var (next, nextBackend, nextLog, nextStore, nextIdentities) = CreateJournaled([.. store.Last]);
        nextIdentities.Gone(300);
        var ghost = nextBackend.Add("a", pid: 300);
        ghost.Muted = true;

        Assert.Null(next.Execute(new ClearStaleAudioMutes(5)));

        Assert.True(ghost.Muted);
        Assert.Equal(0, ghost.SetCalls);
        var warning = Assert.Single(nextLog.Entries, entry => entry.Msg == "audioStaleMuteUnrecoverable");
        Assert.Equal(FakeIdentities.IdentityOf(300).Exe, warning.Data!["exe"]);
        AssertCleanup(nextLog, entries: 1, cleared: 0, kept: 0, unrecoverable: 1);
        Assert.Empty(Assert.Single(nextStore.Writes));
    }

    [Fact]
    public void The_cleanup_after_a_crash_unmutes_a_live_process_whose_session_had_left_the_mixer()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        var session = backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));
        backend.Sessions.Remove(session);
        engine.Sweep();

        // The crash: no Dispose. The process lives on, its session is back and still muted, and no rule holds it.
        var (next, nextBackend, nextLog, nextStore, _) = CreateJournaled([.. store.Last]);
        var back = nextBackend.Add("a", pid: 300);
        back.Muted = true;

        Assert.Null(next.Execute(new ClearStaleAudioMutes(5)));

        Assert.False(back.Muted);
        var cleared = Assert.Single(nextLog.Entries, entry => entry.Msg == "audioStaleMuteCleared");
        Assert.Equal(300, cleared.Data!["pid"]);
        AssertCleanup(nextLog, entries: 1, cleared: 1, kept: 0, unrecoverable: 0);
        Assert.Empty(Assert.Single(nextStore.Writes));
    }

    [Fact]
    public void A_pid_kept_after_its_session_left_is_not_written_again_when_a_session_comes_back()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        var session = backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));
        backend.Sessions.Remove(session);
        engine.Sweep();

        var back = backend.Add("b", pid: 300);
        engine.Sweep();
        engine.Sweep();

        Assert.True(back.Muted);
        Assert.Single(store.Writes);
        Assert.Equal([JournalEntry(300)], store.Last);

        // The new session rules the pid now: when it ends with the rule, the pid goes with it.
        engine.Execute(new UnmuteProcessTree(2, 100));
        Assert.Empty(store.Last);
    }

    [Fact]
    public void An_unmute_rule_and_a_foreign_session_never_reach_the_journal()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        backend.Add("a", pid: 300).Muted = true;
        var foreign = backend.Add("foreign", pid: 900);
        foreign.Muted = true;

        engine.Execute(new UnmuteProcessTree(1, 100));

        Assert.Empty(store.Writes);
        Assert.True(foreign.Muted);
    }

    [Fact]
    public void A_session_found_already_muted_under_a_mute_rule_is_in_the_journal()
    {
        // The earlier instance muted it and crashed: the rule holds the mute now, so a second crash must not leave it alone either.
        var (engine, backend, _, store, _) = CreateJournaled();
        backend.Add("a", pid: 300).Muted = true;

        engine.Execute(new MuteProcessTree(1, 100));

        Assert.Equal([JournalEntry(300)], Assert.Single(store.Writes));
    }

    [Fact]
    public void A_process_that_cannot_be_identified_is_muted_but_kept_out_of_the_journal()
    {
        var (engine, backend, _, store, identities) = CreateJournaled();
        identities.Gone(300);
        var session = backend.Add("a", pid: 300);

        var error = engine.Execute(new MuteProcessTree(1, 100));

        Assert.Null(error);
        Assert.True(session.Muted);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void An_unavailable_audio_service_does_not_touch_the_journal()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));
        backend.EnumerateThrows = true;

        engine.Sweep();

        Assert.Single(store.Writes);
    }

    [Fact]
    public void The_cleanup_unmutes_a_live_process_outside_every_rule_tree_and_clears_the_journal()
    {
        var (engine, backend, log, store, _) = CreateJournaled(JournalEntry(21));
        var stale = backend.Add("stale", pid: 21);
        stale.Muted = true;
        var foreign = backend.Add("foreign", pid: 900);
        foreign.Muted = true;

        var error = engine.Execute(new ClearStaleAudioMutes(5));

        Assert.Null(error);
        Assert.False(stale.Muted);
        Assert.True(foreign.Muted);
        Assert.Equal(0, foreign.SetCalls);
        var cleared = Assert.Single(log.Entries, entry => entry.Msg == "audioStaleMuteCleared");
        Assert.Equal(LogLevel.Info, cleared.Level);
        Assert.Equal(21, cleared.Data!["pid"]);
        Assert.Equal(1, cleared.Data["sessions"]);
        AssertCleanup(log, entries: 1, cleared: 1, kept: 0, unrecoverable: 0);
        Assert.Empty(Assert.Single(store.Writes));
    }

    [Fact]
    public void The_cleanup_unmutes_every_session_of_the_process_and_restores_channels_to_full()
    {
        var (engine, backend, log, _, _) = CreateJournaled(JournalEntry(21));
        var simple = backend.Add("a", pid: 21);
        simple.Muted = true;
        var channels = backend.Add("b", pid: 21);
        channels.SimpleVolume = false;
        channels.Channels = [0f, 0f];

        engine.Execute(new ClearStaleAudioMutes(5));

        Assert.False(simple.Muted);
        Assert.Equal([1f, 1f], channels.Channels);
        Assert.Equal(2, Assert.Single(log.Entries, entry => entry.Msg == "audioStaleMuteCleared").Data!["sessions"]);
    }

    [Fact]
    public void The_cleanup_leaves_a_process_inside_a_tree_with_a_rule_to_the_rule()
    {
        var (engine, backend, log, store, _) = CreateJournaled(JournalEntry(22));
        var inTree = backend.Add("a", pid: 22);
        inTree.Muted = true;
        engine.Execute(new MuteProcessTree(1, 100));
        store.Writes.Clear();

        engine.Execute(new ClearStaleAudioMutes(5));

        Assert.True(inTree.Muted);
        var kept = Assert.Single(log.Entries, entry => entry.Msg == "audioStaleMuteKeptByRule");
        Assert.Equal(LogLevel.Info, kept.Level);
        Assert.Equal(22, kept.Data!["pid"]);
        Assert.Equal(100, kept.Data["rootPid"]);
        Assert.DoesNotContain(log.Entries, entry => entry.Msg == "audioStaleMuteCleared");
        AssertCleanup(log, entries: 1, cleared: 0, kept: 1, unrecoverable: 0);

        // Only the own entry is left: the muting process is the one the rule holds now.
        Assert.Equal([JournalEntry(22)], store.Last);
    }

    [Fact]
    public void The_cleanup_reports_a_dead_process_once_and_does_not_try_to_repair_it()
    {
        var (engine, backend, log, store, _) = CreateJournaled(JournalEntry(31));
        var session = backend.Add("ghost", pid: 31);
        session.Muted = true;

        engine.Execute(new ClearStaleAudioMutes(5));

        var warning = Assert.Single(log.Entries, entry => entry.Msg == "audioStaleMuteUnrecoverable");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(FakeIdentities.IdentityOf(31).Exe, warning.Data!["exe"]);
        Assert.True(session.Muted);
        Assert.Equal(0, session.SetCalls);
        AssertCleanup(log, entries: 1, cleared: 0, kept: 0, unrecoverable: 1);
        Assert.Empty(Assert.Single(store.Writes));
    }

    [Fact]
    public void The_cleanup_treats_a_pid_with_another_start_time_as_a_dead_process()
    {
        var (engine, backend, log, _, identities) = CreateJournaled(JournalEntry(21));
        identities.Reused(21, FakeIdentities.Epoch.AddHours(3));
        var newOwner = backend.Add("someone else", pid: 21);
        newOwner.Muted = true;

        engine.Execute(new ClearStaleAudioMutes(5));

        Assert.True(newOwner.Muted);
        Assert.Equal(0, newOwner.SetCalls);
        Assert.Single(log.Entries, entry => entry.Msg == "audioStaleMuteUnrecoverable");
        AssertCleanup(log, entries: 1, cleared: 0, kept: 0, unrecoverable: 1);
    }

    [Fact]
    public void The_cleanup_counts_each_kind_of_entry_and_writes_the_summary_also_for_none()
    {
        var (engine, backend, log, _, _) = CreateJournaled(JournalEntry(21), JournalEntry(22), JournalEntry(31));
        backend.Add("a", pid: 21).Muted = true;
        backend.Add("b", pid: 22).Muted = true;
        engine.Execute(new MuteProcessTree(1, 100));

        engine.Execute(new ClearStaleAudioMutes(5));

        AssertCleanup(log, entries: 3, cleared: 1, kept: 1, unrecoverable: 1);

        var (quiet, _, quietLog, store, _) = CreateJournaled();
        Assert.Null(quiet.Execute(new ClearStaleAudioMutes(6)));
        AssertCleanup(quietLog, entries: 0, cleared: 0, kept: 0, unrecoverable: 0);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void The_journal_keeps_the_stale_entries_until_the_cleanup_and_the_cleanup_leaves_only_the_own_ones()
    {
        var (engine, backend, _, store, _) = CreateJournaled(JournalEntry(21));
        backend.Add("stale", pid: 21).Muted = true;
        backend.Add("a", pid: 300);

        engine.Execute(new MuteProcessTree(1, 100));

        Assert.Equal([JournalEntry(21), JournalEntry(300)], store.Last);

        engine.Execute(new ClearStaleAudioMutes(5));

        Assert.Equal([JournalEntry(300)], store.Last);
    }

    [Fact]
    public void A_cleanup_that_cannot_reach_the_audio_service_keeps_the_entries_for_the_next_instance()
    {
        var (engine, backend, _, store, _) = CreateJournaled(JournalEntry(21));
        backend.EnumerateThrows = true;

        var error = engine.Execute(new ClearStaleAudioMutes(5));

        Assert.Equal(ErrorCode.AudioUnavailable, error);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void A_session_that_throws_during_the_cleanup_is_reported_and_the_next_entry_still_gets_its_turn()
    {
        // A lost device throws from the session between the enumeration and the call: the entry is reported, and the cleanup goes on and completes.
        var (engine, backend, log, store, _) = CreateJournaled(JournalEntry(21), JournalEntry(900));
        backend.Add("broken", pid: 21).Failure = DeviceInvalidated();
        var next = backend.Add("next", pid: 900);
        next.Muted = true;

        var error = engine.Execute(new ClearStaleAudioMutes(5));

        Assert.Null(error);
        Assert.False(next.Muted);
        var warning = Assert.Single(log.Entries, entry => entry.Msg == "audioStaleMuteUnrecoverable");
        Assert.Equal(FakeIdentities.IdentityOf(21).Exe, warning.Data!["exe"]);
        AssertCleanup(log, entries: 2, cleared: 1, kept: 0, unrecoverable: 1);
        Assert.Empty(Assert.Single(store.Writes));
    }

    [Fact]
    public void Without_a_journal_the_cleanup_command_is_a_no_op()
    {
        var (engine, backend, log) = Create();
        var session = backend.Add("a", pid: 21);
        session.Muted = true;

        Assert.Null(engine.Execute(new ClearStaleAudioMutes(5)));

        Assert.True(session.Muted);
        Assert.DoesNotContain(log.Entries, entry => entry.Msg.StartsWith("audioStaleMute", StringComparison.Ordinal));
    }

    [Fact]
    public void Unmuting_everything_ends_the_rules_unmutes_the_sessions_and_keeps_the_backend()
    {
        var (engine, backend, _, store, _) = CreateJournaled();
        var inTree = backend.Add("a", pid: 300);
        var foreign = backend.Add("foreign", pid: 900);
        foreign.Muted = true;
        engine.Execute(new MuteProcessTree(1, 100));

        var done = engine.UnmuteAll();

        Assert.True(done);
        Assert.False(inTree.Muted);
        Assert.True(foreign.Muted);
        Assert.False(engine.AnyRule);
        Assert.False(backend.Disposed);
        Assert.Empty(store.Last);

        // A session that appears after the last chance is not muted again.
        var late = backend.Add("late", pid: 200);
        engine.Sweep();
        Assert.False(late.Muted);
        Assert.True(engine.UnmuteAll());
    }

    [Fact]
    public void Unmuting_everything_reports_false_when_the_audio_service_does_not_answer()
    {
        var (engine, backend, _, _, _) = CreateJournaled();
        backend.Add("a", pid: 300);
        engine.Execute(new MuteProcessTree(1, 100));
        backend.EnumerateThrows = true;

        Assert.False(engine.UnmuteAll());
    }

    private static void AssertCleanup(RecordingLog log, int entries, int cleared, int kept, int unrecoverable)
    {
        var summary = Assert.Single(log.Entries, entry => entry.Msg == "audioStaleMuteCleanup");
        Assert.Equal(LogLevel.Info, summary.Level);
        Assert.Equal(AudioRouterEngine.Src, summary.Src);
        Assert.Equal(entries, summary.Data!["entries"]);
        Assert.Equal(cleared, summary.Data["cleared"]);
        Assert.Equal(kept, summary.Data["kept"]);
        Assert.Equal(unrecoverable, summary.Data["unrecoverable"]);
    }
}
