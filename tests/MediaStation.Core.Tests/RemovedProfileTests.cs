using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.4 (E02-REQ-14; AD-24, AD-25): the removal of a website tile in <c>preferences.json</c> and the delete of its browser profile, with the real
/// store and cleaner on a temporary folder.
/// </summary>
public sealed class RemovedProfileTests : IDisposable
{
    private const string Site = "site-0000abcd";

    // A valid name with no folder: the cleaner works in the order of the list, so when this name is gone, every name before it is done.
    private const string Sentinel = "site-0000ffff";

    private readonly string _root = Directory.CreateTempSubdirectory("ms-profiles-").FullName;
    private readonly RecordingLog _log = new();
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];
    private readonly List<PreferencesStore> _stores = [];

    private string ConfigDir => Path.Combine(_root, "config");

    private string Profiles => Path.Combine(_root, "profiles");

    private string PreferencesPath => Path.Combine(ConfigDir, Preferences.FileName);

    public RemovedProfileTests()
    {
        Directory.CreateDirectory(ConfigDir);
        Directory.CreateDirectory(Profiles);
    }

    public void Dispose()
    {
        foreach (var store in _stores)
        {
            store.Dispose();
        }

        Directory.Delete(_root, recursive: true);
    }

    /// <summary>A clock that records each pause and ends it at once; the hook runs on the thread of the cleaner before the pause ends.</summary>
    private sealed class PausingTimeProvider(System.Action<int>? beforeEnd = null) : TimeProvider
    {
        public ConcurrentQueue<TimeSpan> Pauses { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Pauses.Enqueue(dueTime);
            beforeEnd?.Invoke(Pauses.Count);
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    private RemovedProfileCleaner Cleaner(TimeProvider? time = null) =>
        new(Profiles, BrowserPreflight.IsProfileInUse, _log, time ?? new PausingTimeProvider());

    /// <summary>A clock whose pauses never end; the event says that the first one started.</summary>
    private sealed class StuckTimeProvider(ManualResetEventSlim paused) : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, period);
            paused.Set();
            return timer;
        }
    }

    // The store takes the real clock (DW-610): a read of the test can stop the move of the store, and the pause before the next try must end. On a fake
    // clock that no test moves, the thread of the store stops for ever.
    private PreferencesStore Store(TimeProvider? time = null, TimeProvider? storeTime = null)
    {
        var store = new PreferencesStore(ConfigDir, hasTechnicalFile: true, [], _posted.Add, _log, storeTime ?? TimeProvider.System, profiles: Cleaner(time));
        _stores.Add(store);
        return store;
    }

    private void WritePreferences(string json) => File.WriteAllText(PreferencesPath, json);

    private void Listed(params string[] elements) =>
        WritePreferences($$"""{"schemaVersion":1,"wizard":{"state":"done"},"removedProfiles":[{{string.Join(',', elements)}}]}""");

    private static string Quoted(string value) => System.Text.Json.JsonSerializer.Serialize(value);

    // Windows refuses a move over an open file, also with every share, so a read can stop one try of the move of the store.
    private JsonObject OnDisk()
    {
        using var stream = new FileStream(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return (JsonObject)JsonNode.Parse(stream)!;
    }

    private bool IsListed(string name) =>
        OnDisk()["removedProfiles"] is JsonArray list && list.Any(node => node is JsonValue value && value.TryGetValue<string>(out var text) && text == name);

    private static void WaitFor(Func<bool> condition) => TestWait.Until(condition, () => "the store did not get there in time", pollMs: 10);

    private string Profile(string name)
    {
        var folder = Path.Combine(Profiles, name);
        Directory.CreateDirectory(Path.Combine(folder, "Default"));
        File.WriteAllText(Path.Combine(folder, "lockfile"), string.Empty);
        File.WriteAllText(Path.Combine(folder, "Default", "Cookies"), "cookies of " + name);
        return folder;
    }

    // Every file and folder outside config\, with the content of each file.
    private string[] Tree() =>
        [.. Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories)
            .Where(path => !path.StartsWith(ConfigDir, StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(_root, path) + (File.Exists(path) ? "=" + File.ReadAllText(path) : "\\"))
            .Order(StringComparer.Ordinal)];

    private static void CreateJunction(string link, string target)
    {
        var start = new ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/c", "mklink", "/J", link, target },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, "mklink /J failed: " + output);
    }

    private PreferencesChanged Posted() =>
        _posted.TryTake(out var message, (int)TestWait.HangGuard.TotalMilliseconds, TestContext.Current.CancellationToken)
            ? Assert.IsType<PreferencesChanged>(message)
            : throw new TimeoutException("The store posted nothing.");

    private const string Full = """
        {"schemaVersion":1,"wizard":{"state":"done"},"future":{"a":1},
         "ownApps":[{"id":"site-0000abcd","type":"website","category":"video","title":"Kino","url":"https://kino.example","extra":true},
                    {"id":"site-0000beef","type":"website","category":"audio","title":"Radio","url":"https://radio.example"}],
         "tiles":{"site-0000abcd":{"hidden":true},"netflix":{"hidden":false}},
         "order":{"video":["site-0000abcd","netflix"],"audio":["site-0000abcd","site-0000beef"],"later":["site-0000abcd"]}}
        """;

    [Fact]
    public void A_removal_is_one_write_without_the_tile_and_with_its_profile_in_the_list()
    {
        var changed = SettingsReducer.Apply((JsonObject)JsonNode.Parse(Full)!, new TileRemovedPreference(Site, WithProfile: true));

        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {"schemaVersion":1,"wizard":{"state":"done"},"future":{"a":1},
                 "ownApps":[{"id":"site-0000beef","type":"website","category":"audio","title":"Radio","url":"https://radio.example"}],
                 "tiles":{"netflix":{"hidden":false}},
                 "order":{"video":["netflix"],"audio":["site-0000beef"],"later":[]},
                 "removedProfiles":["site-0000abcd"]}
                """),
            changed), changed.ToJsonString());
    }

    [Theory]
    [InlineData("\"text\"")]
    [InlineData("{\"a\":1}")]
    public void A_list_of_the_wrong_type_is_a_new_list(string value)
    {
        var changed = SettingsReducer.Apply(
            (JsonObject)JsonNode.Parse($$"""{"removedProfiles":{{value}}}""")!, new TileRemovedPreference(Site, WithProfile: true));

        Assert.Equal("""["site-0000abcd"]""", changed["removedProfiles"]!.ToJsonString());
    }

    [Fact]
    public void A_removal_without_a_profile_lists_nothing_and_a_tab_of_a_missing_entry_changes_nothing()
    {
        var file = (JsonObject)JsonNode.Parse(Full)!;

        var removed = SettingsReducer.Apply(file, new TileRemovedPreference(Site, WithProfile: false));
        var moved = SettingsReducer.Apply(file, new TileCategoryPreference("site-00000000", AppCategory.Game, ["netflix"]));

        Assert.False(removed.ContainsKey("removedProfiles"));
        Assert.True(JsonNode.DeepEquals(file["order"], moved["order"]));
        Assert.True(JsonNode.DeepEquals(file["ownApps"], moved["ownApps"]));
    }

    [Fact]
    public void A_tab_takes_the_entry_to_the_end_of_the_new_order_and_out_of_the_other_ones()
    {
        var changed = SettingsReducer.Apply(
            (JsonObject)JsonNode.Parse(Full)!, new TileCategoryPreference(Site, AppCategory.Audio, ["site-0000beef", "plex"]));

        Assert.Equal("audio", (string)changed["ownApps"]![0]!["category"]!);
        Assert.True((bool)changed["ownApps"]![0]!["extra"]!);
        Assert.Equal("""["netflix"]""", changed["order"]!["video"]!.ToJsonString());
        Assert.Equal("""["site-0000beef","plex","site-0000abcd"]""", changed["order"]!["audio"]!.ToJsonString());
    }

    [Fact]
    public void After_the_removal_the_profile_goes_and_its_name_leaves_the_list()
    {
        Profile(Site);
        Profile("netflix");
        WritePreferences(Full);
        var store = Store();
        store.OpenWrites();

        store.Apply(new ApplyPreferenceChange(1, new TileRemovedPreference(Site, WithProfile: true)));

        var changed = Posted();
        Assert.Equal([Site], changed.Preferences.RemovedProfiles);
        Assert.DoesNotContain(changed.Preferences.OwnApps, app => app.Id == Site);
        WaitFor(() => !IsListed(Site));
        Assert.False(Directory.Exists(Path.Combine(Profiles, Site)));
        Assert.True(File.Exists(Path.Combine(Profiles, "netflix", "Default", "Cookies")));
        Assert.Contains(_log.Entries, entry => entry.Msg == "profileRemoved" && (string)entry.Data!["appId"]! == Site);
        Assert.Equal("""{"a":1}""", OnDisk()["future"]!.ToJsonString());
    }

    [Fact]
    public void A_name_in_the_list_that_is_not_a_site_id_is_ignored_and_netflix_stays()
    {
        Profile(Site);
        Profile("netflix");
        Listed(Quoted("netflix"), Quoted(Site));
        // The read of the start logs the ignored element.
        ConfigLoader.Load(ConfigDir, _log);
        var store = Store();

        store.OpenWrites();

        WaitFor(() => !IsListed(Site));
        Assert.False(Directory.Exists(Path.Combine(Profiles, Site)));
        Assert.True(File.Exists(Path.Combine(Profiles, "netflix", "Default", "Cookies")));
        Assert.True(IsListed("netflix"));
        Assert.Contains(_log.Entries, entry => entry.Msg == "preferenceIgnored" && (string)entry.Data!["path"]! == "$.removedProfiles[0]");
    }

    [Fact]
    public void No_value_of_the_list_reaches_another_folder()
    {
        Profile(Site);
        Profile("netflix");
        Profile("x");
        Directory.CreateDirectory(Path.Combine(_root, "x"));
        File.WriteAllText(Path.Combine(_root, "x", "keep.txt"), "keep");
        string[] dangerous = ["..", "..\\x", "site-0000abcd\\..\\netflix", "C:\\x", "site-0000ABCD", "site-0000abcd ", ""];
        Listed([.. dangerous.Select(Quoted), "7", Quoted(Sentinel)]);
        var before = Tree();
        var parsed = PreferencesReader.Read(File.ReadAllText(PreferencesPath), hasTechnicalFile: true);
        var store = Store();

        store.OpenWrites();

        WaitFor(() => !IsListed(Sentinel));
        Assert.Equal(before, Tree());
        Assert.Equal(Enumerable.Range(0, 8).Select(index => $"$.removedProfiles[{index}]"), parsed.Ignored);
        Assert.Equal([Sentinel], parsed.Preferences!.RemovedProfiles);
        Assert.Equal(8, ((JsonArray)OnDisk()["removedProfiles"]!).Count);
    }

    [Fact]
    public void The_cleaner_itself_takes_no_name_that_is_not_a_site_id()
    {
        Profile("netflix");
        Directory.CreateDirectory(Path.Combine(_root, "x"));
        var before = Tree();
        using var cleaner = Cleaner();
        var removed = new ConcurrentQueue<string>();
        using var done = new ManualResetEventSlim();

        foreach (var name in (string[])["..", "..\\x", "netflix", "site-0000abcd\\..\\netflix", Path.Combine(_root, "x"), ""])
        {
            cleaner.Remove(name, () => removed.Enqueue(name));
        }

        cleaner.Remove(Sentinel, done.Set);

        Assert.True(done.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));
        Assert.Empty(removed);
        Assert.Equal(before, Tree());
    }

    [Fact]
    public void A_link_goes_alone_and_its_target_stays_whole()
    {
        var outside = Path.Combine(_root, "outside");
        var inner = Path.Combine(_root, "inner");
        foreach (var folder in (string[])[outside, inner])
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "keep.txt"), "keep");
        }

        CreateJunction(Path.Combine(Profiles, Site), outside);
        var profile = Profile("site-0000beef");
        CreateJunction(Path.Combine(profile, "Default", "link"), inner);
        Listed(Quoted(Site), Quoted("site-0000beef"), Quoted(Sentinel));
        var store = Store();

        store.OpenWrites();

        WaitFor(() => !IsListed(Sentinel));
        Assert.False(Directory.Exists(Path.Combine(Profiles, Site)));
        Assert.False(Directory.Exists(profile));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(outside, "keep.txt")));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(inner, "keep.txt")));
        Assert.False(IsListed(Site));
        Assert.False(IsListed("site-0000beef"));
    }

    [Fact]
    public void A_profile_in_use_is_deleted_when_the_browser_lets_go()
    {
        var profile = Profile(Site);
        Listed(Quoted(Site));
        var held = new FileStream(Path.Combine(profile, "lockfile"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var existedAtTheLastPause = false;
        var time = new PausingTimeProvider(pause =>
        {
            if (pause == 3)
            {
                existedAtTheLastPause = File.Exists(Path.Combine(profile, "Default", "Cookies"));
                held.Dispose();
            }
        });
        var store = Store(time);

        store.OpenWrites();

        WaitFor(() => !IsListed(Site));
        Assert.True(existedAtTheLastPause);
        Assert.False(Directory.Exists(profile));
        Assert.Equal(3, time.Pauses.Count);
        Assert.All(time.Pauses, pause => Assert.Equal(TimeSpan.FromSeconds(1), pause));
    }

    [Fact]
    public void A_file_held_through_every_try_keeps_the_name_and_the_next_start_deletes_the_profile()
    {
        var profile = Profile(Site);
        WritePreferences(Full);
        var time = new PausingTimeProvider();
        using (new FileStream(Path.Combine(profile, "Default", "Cookies"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var store = Store(time);
            store.OpenWrites();
            store.Apply(new ApplyPreferenceChange(1, new TileRemovedPreference(Site, WithProfile: true)));
            Assert.Equal(1, Posted().CmdId);

            WaitFor(() => _log.Entries.Any(entry => entry.Msg == "profileRemoveFailed"));
            store.Dispose();
        }

        var failed = Assert.Single(_log.Entries, entry => entry.Msg == "profileRemoveFailed");
        Assert.Equal((LogLevel.Warn, Site, "IOException"), (failed.Level, (string)failed.Data!["appId"]!, (string)failed.Data["reason"]!));
        Assert.Equal(RemovedProfileCleaner.Tries - 1, time.Pauses.Count);
        Assert.True(IsListed(Site));
        Assert.Empty(_posted);

        Store().OpenWrites();

        WaitFor(() => !IsListed(Site));
        Assert.False(Directory.Exists(profile));
    }

    [Fact]
    public void A_removal_that_cannot_be_written_keeps_the_profile()
    {
        var profile = Profile(Site);
        WritePreferences(Full);
        var store = Store(storeTime: new PausingTimeProvider());
        store.OpenWrites();

        using (new FileStream(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            store.Apply(new ApplyPreferenceChange(1, new TileRemovedPreference(Site, WithProfile: true)));
            Assert.True(_posted.TryTake(out var message, (int)TestWait.HangGuard.TotalMilliseconds, TestContext.Current.CancellationToken));
            Assert.Equal(ErrorCode.PreferencesWriteFailed, Assert.IsType<CommandFailed>(message).ErrorCode);
        }

        store.Dispose();
        Assert.True(File.Exists(Path.Combine(profile, "Default", "Cookies")));
        Assert.DoesNotContain(_log.Entries, entry => entry.Msg == "profileRemoved");
    }

    [Fact]
    public void A_name_that_cannot_leave_the_list_stays_there_with_a_warning()
    {
        var profile = Profile(Site);
        Listed(Quoted(Site));
        var held = new FileStream(Path.Combine(profile, "lockfile"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        FileStream? preferences = null;
        var store = Store(
            new PausingTimeProvider(_ =>
            {
                preferences = new FileStream(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                held.Dispose();
            }),
            new PausingTimeProvider());

        store.OpenWrites();

        WaitFor(() => _log.Entries.Any(entry => entry.Msg == "removedProfileForgetFailed"));
        preferences!.Dispose();
        Assert.False(Directory.Exists(profile));
        Assert.True(IsListed(Site));
    }

    [Fact]
    public void The_exit_does_not_wait_for_the_tries_of_a_profile_in_use()
    {
        var profile = Profile(Site);
        Listed(Quoted(Site));
        using var held = new FileStream(Path.Combine(profile, "lockfile"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var paused = new ManualResetEventSlim();
        var store = Store(new StuckTimeProvider(paused));
        store.OpenWrites();
        Assert.True(paused.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        var watch = Stopwatch.StartNew();
        store.Dispose();

        // Without the cancel, the exit would take the whole stop budget of 5 s.
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4), "the exit waited for the pause: " + watch.Elapsed);
        Assert.True(IsListed(Site));
        Assert.DoesNotContain(_log.Entries, entry => entry.Msg == "profileRemoveFailed");
    }

    [Fact]
    public void Before_the_readiness_no_profile_goes()
    {
        var profile = Profile(Site);
        Listed(Quoted(Site));
        var store = Store();

        store.Dispose();

        Assert.True(File.Exists(Path.Combine(profile, "Default", "Cookies")));
        Assert.True(IsListed(Site));
    }

    [Fact]
    public void A_name_whose_entry_came_back_keeps_its_profile()
    {
        var profile = Profile(Site);
        WritePreferences($$"""
            {"schemaVersion":1,"wizard":{"state":"done"},"removedProfiles":["{{Site}}","{{Sentinel}}"],
             "ownApps":[{"id":"{{Site}}","type":"website"}]}
            """);
        var store = Store();

        store.OpenWrites();

        WaitFor(() => !IsListed(Sentinel));
        Assert.True(File.Exists(Path.Combine(profile, "Default", "Cookies")));
        Assert.True(IsListed(Site));
    }

    // INV-1: the delete of a profile runs on its own thread, so the queue of the store takes the next write at once.
    [Fact]
    public void A_write_does_not_wait_for_the_delete_of_a_profile()
    {
        var profile = Profile(Site);
        Listed(Quoted(Site));
        using var paused = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var held = new FileStream(Path.Combine(profile, "lockfile"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var store = Store(new PausingTimeProvider(_ =>
        {
            paused.Set();
            release.Wait(TestWait.HangGuard);
        }));
        store.OpenWrites();
        Assert.True(paused.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        store.Apply(new ApplyPreferenceChange(2, new LanguagePreference(UiLanguage.En)));

        Assert.Equal(2, Posted().CmdId);
        Assert.True(Directory.Exists(profile));
        held.Dispose();
        release.Set();
        WaitFor(() => !IsListed(Site));
        Assert.Equal("en", (string)OnDisk()["language"]!);
    }
}
