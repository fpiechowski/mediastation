using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 1.1 (AD-24): the read of <c>config\</c>, the only writer of <c>preferences.json</c>, the last good copy and the path through the
/// Orchestrator, on a temporary folder with a copy of the config of <c>v0.3.0</c>.
/// </summary>
public sealed class PreferencesStoreTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly string[] Technical = ["apps.json", "input.json", "settings.json"];

    private readonly string _root = Directory.CreateTempSubdirectory("ms-preferences-").FullName;
    private readonly RecordingLog _log = new();
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];
    private readonly List<PreferencesStore> _stores = [];

    private string Config => Path.Combine(_root, "config");

    private string PreferencesPath => Path.Combine(Config, Preferences.FileName);

    private string LastGood(string file) => Path.Combine(Config, "last-good", file);

    public void Dispose()
    {
        foreach (var store in _stores)
        {
            store.Dispose();
        }

        Directory.Delete(_root, recursive: true);
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
        {
            folder = folder.Parent;
        }

        return folder!.FullName;
    }

    private static string Fixture(params string[] parts) => Path.Combine([RepoRoot(), "tests", "fixtures", .. parts]);

    private void HomeFromBefore()
    {
        Directory.CreateDirectory(Config);
        foreach (var file in Technical)
        {
            File.Copy(Fixture("config-v0.3.0", file), Path.Combine(Config, file));
        }
    }

    private Dictionary<string, byte[]> TechnicalBytes() => Technical.ToDictionary(file => file, file => File.ReadAllBytes(Path.Combine(Config, file)));

    private ConfigLoad Load() => ConfigLoader.Load(Config, _log);

    private PreferencesStore Store(ConfigLoad load, System.Action? atStep = null, TimeProvider? time = null)
    {
        var store = new PreferencesStore(Config, load.HasTechnicalFile, load.Loaded, _posted.Add, _log, time ?? new FakeTimeProvider(), atStep);
        _stores.Add(store);
        return store;
    }

    // The top files of config\, which are all the files that a start reads.
    private string CopyOfConfig(int index)
    {
        var copy = Path.Combine(_root, $"copy-{index}");
        Directory.CreateDirectory(copy);
        foreach (var file in Directory.GetFiles(Config))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        return copy;
    }

    /// <summary>A clock that records each pause and ends it at once; the hook runs before the pause ends.</summary>
    private sealed class PausingTimeProvider(System.Action<int>? beforeEnd = null) : TimeProvider
    {
        public List<TimeSpan> Pauses { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Pauses.Add(dueTime);
            beforeEnd?.Invoke(Pauses.Count);
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    private IOrchestratorMessage Posted() =>
        _posted.TryTake(out var message, (int)Patience.TotalMilliseconds, TestContext.Current.CancellationToken)
            ? message
            : throw new TimeoutException("The store posted nothing.");

    private static ApplyPreferenceChange Initialize(Preferences preferences, long cmdId = 1) => new(cmdId, new InitializePreferences(preferences));

    private static readonly Preferences Named = new(UiLanguage.En, "Ola", WizardPreference.Done);

    [Fact]
    public void The_first_start_after_the_update_writes_the_three_values_once_and_keeps_the_technical_files()
    {
        HomeFromBefore();
        var before = TechnicalBytes();
        var load = Load();
        var orchestrator = new CoreOrchestrator(load.Result.Config!, new FakeTimeProvider());
        var store = Store(load);
        Assert.Equal("Eliza", orchestrator.Handle(new OrchestratorStarted()).Snapshot!.UserName);
        store.OpenWrites();

        var command = Assert.IsType<ApplyPreferenceChange>(Assert.Single(orchestrator.Handle(new ReadinessReported()).Commands));
        store.Apply(command);
        var changed = Assert.IsType<PreferencesChanged>(Posted());
        var after = orchestrator.Handle(changed);

        Assert.Empty(orchestrator.Handle(new ReadinessReported()).Commands);
        Assert.Null(after.Snapshot);
        Assert.Empty(after.Commands);
        store.Dispose();
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "schemaVersion": 1, "language": "pl", "userName": "Eliza", "wizard": { "state": "done" } }"""),
            JsonNode.Parse(File.ReadAllText(PreferencesPath))));
        Assert.NotEqual(0xEF, File.ReadAllBytes(PreferencesPath)[0]);
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
        foreach (var file in Technical)
        {
            Assert.Equal(before[file], File.ReadAllBytes(Path.Combine(Config, file)));
            Assert.Equal(before[file], File.ReadAllBytes(LastGood(file)));
        }

        Assert.Equal(File.ReadAllBytes(PreferencesPath), File.ReadAllBytes(LastGood(Preferences.FileName)));

        // The second start reads the file and writes nothing.
        var second = Load();
        Assert.Null(second.Result.Config!.InitialPreferences);
        Assert.Empty(new CoreOrchestrator(second.Result.Config, new FakeTimeProvider()).Handle(new ReadinessReported()).Commands);
    }

    [Fact]
    public void The_readiness_copies_the_choices_of_the_start_without_a_write()
    {
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, """{ "userName": "Ola" }""");
        var store = Store(Load());

        store.OpenWrites();
        store.Dispose();

        foreach (var file in Technical.Append(Preferences.FileName))
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(Config, file)), File.ReadAllBytes(LastGood(file)));
        }

        Assert.False(File.Exists(PreferencesPath + ".bak"));
    }

    // Ticket 1.5 (DW-591): a stop before any step, or after the last one, leaves the whole old or the whole new content under the name of the file.
    [Fact]
    public void A_write_that_stops_before_any_step_leaves_the_whole_old_or_the_whole_new_content()
    {
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, """{ "language": "en" }""");
        var old = Load().Result.Config!.Preferences;
        var copies = new List<string>();
        var store = Store(Load(), () => copies.Add(CopyOfConfig(copies.Count)));
        store.OpenWrites();

        // The change adds the name and the wizard, so the old and the new content differ.
        store.Apply(Initialize(Named));
        Assert.IsType<PreferencesChanged>(Posted());
        store.Dispose();

        // Before the read, the temporary file, the backup and the move, and after the move.
        Assert.Equal(5, copies.Count);
        var written = Load().Result.Config!.Preferences;
        Assert.NotEqual(old, written);
        var read = copies.Select(copy => ConfigLoader.Load(copy, _log).Result.Config!).ToArray();
        Assert.All(read, config => Assert.Null(config.InitialPreferences));
        Assert.Equal([old, old, old, old, written], read.Select(config => config.Preferences));
    }

    [Fact]
    public void A_folder_with_only_the_backup_and_the_temporary_file_is_a_new_install()
    {
        Directory.CreateDirectory(Config);
        File.WriteAllText(PreferencesPath + ".bak", """{ "userName": "Ola" }""");
        File.WriteAllText(PreferencesPath + ".tmp", """{ "userName": "Ada" }""");

        var load = Load();

        Assert.False(load.HasTechnicalFile);
        Assert.Equal(new InitializePreferences(Preferences.NewInstall), load.Result.Config!.InitialPreferences);
    }

    [Fact]
    public void A_change_with_the_start_values_writes_both_in_one_file_without_a_byte_order_mark()
    {
        HomeFromBefore();
        var store = Store(Load());
        store.OpenWrites();

        store.Apply(new ApplyPreferenceChange(1, new TileHiddenPreference("netflix", true), Named));

        Assert.IsType<PreferencesChanged>(Posted());
        store.Dispose();
        var bytes = File.ReadAllBytes(PreferencesPath);
        Assert.Equal((byte)'{', bytes[0]);
        var written = JsonNode.Parse(bytes)!;
        Assert.Equal("Ola", written["userName"]!.GetValue<string>());
        Assert.Equal("en", written["language"]!.GetValue<string>());
        Assert.True(written["tiles"]!["netflix"]!["hidden"]!.GetValue<bool>());
    }

    [Fact]
    public void A_file_held_open_for_the_first_move_is_written_at_the_second()
    {
        HomeFromBefore();
        const string Old = """{ "userName": "Ola" }""";
        File.WriteAllText(PreferencesPath, Old);
        var load = Load();
        FileStream? held = null;
        var time = new PausingTimeProvider(_ => held!.Dispose());
        var store = Store(load, time: time);
        store.OpenWrites();
        held = new FileStream(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.Read);

        store.Apply(Initialize(Named));

        Assert.IsType<PreferencesChanged>(Posted());
        store.Dispose();
        Assert.Equal([TimeSpan.FromMilliseconds(200)], time.Pauses);
        Assert.Equal("Ola", JsonNode.Parse(File.ReadAllText(PreferencesPath))!["userName"]!.GetValue<string>());
        Assert.Equal("en", JsonNode.Parse(File.ReadAllText(PreferencesPath))!["language"]!.GetValue<string>());
        Assert.Equal(Old, File.ReadAllText(PreferencesPath + ".bak"));
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
    }

    [Fact]
    public void A_file_held_open_for_all_three_moves_is_a_failed_write_that_keeps_the_old_content()
    {
        HomeFromBefore();
        const string Old = """{ "userName": "Ola" }""";
        File.WriteAllText(PreferencesPath, Old);
        var time = new PausingTimeProvider();
        var store = Store(Load(), time: time);
        store.OpenWrites();

        using (new FileStream(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            store.Apply(Initialize(Named));
            Assert.Equal(ErrorCode.PreferencesWriteFailed, Assert.IsType<CommandFailed>(Posted()).ErrorCode);
        }

        store.Dispose();
        Assert.Equal([TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(200)], time.Pauses);
        Assert.Equal(Old, File.ReadAllText(PreferencesPath));
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
    }

    [Fact]
    public void A_backup_that_cannot_be_written_is_a_failed_write_that_keeps_the_old_content()
    {
        HomeFromBefore();
        const string Old = """{ "userName": "Ola" }""";
        File.WriteAllText(PreferencesPath, Old);
        Directory.CreateDirectory(PreferencesPath + ".bak");
        var store = Store(Load());
        store.OpenWrites();

        store.Apply(Initialize(Named));

        Assert.IsType<CommandFailed>(Posted());
        store.Dispose();
        Assert.Equal(Old, File.ReadAllText(PreferencesPath));
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
        Assert.False(File.Exists(PreferencesPath + ".bak.tmp"));
    }

    [Fact]
    public void A_failed_write_without_a_file_does_not_bring_an_older_backup_back()
    {
        HomeFromBefore();
        const string Older = """{ "userName": "Ola" }""";
        File.WriteAllText(PreferencesPath + ".bak", Older);
        var steps = 0;
        var store = Store(Load(), () =>
        {
            if (++steps == 3)
            {
                throw new IOException("disk");
            }
        });
        store.OpenWrites();

        store.Apply(Initialize(Named));
        Assert.IsType<CommandFailed>(Posted());
        store.Dispose();

        Assert.False(File.Exists(PreferencesPath));
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
        Assert.Equal(Older, File.ReadAllText(PreferencesPath + ".bak"));
    }

    [Fact]
    public void A_broken_technical_file_and_broken_choices_are_both_reported()
    {
        HomeFromBefore();
        File.WriteAllText(Path.Combine(Config, "settings.json"), "{");
        File.WriteAllText(PreferencesPath, "{");

        Assert.Equal(["settings.json", Preferences.FileName], Load().Result.Errors.Select(error => error.File));
        var report = ConfigCheck.Evaluate(Config, ConfigFileReader.ReadAll(Config, [.. Technical, Preferences.FileName]));
        Assert.Equal(ExitCode.ConfigInvalid, report.Code);
        Assert.Equal(["settings.json", Preferences.FileName], report.Lines.Select(line => line.Split(':')[0]));
    }

    [Fact]
    public void A_technical_file_with_a_byte_order_mark_loads()
    {
        HomeFromBefore();
        var apps = Path.Combine(Config, "apps.json");
        File.WriteAllText(apps, File.ReadAllText(apps), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        Assert.Equal(0xEF, File.ReadAllBytes(apps)[0]);

        Assert.NotNull(Load().Result.Config);
    }

    [Fact]
    public void A_migration_write_that_fails_keeps_the_values_in_memory_and_the_next_start_writes_them()
    {
        HomeFromBefore();
        var load = Load();
        var store = Store(load, () => throw new IOException("disk"));
        store.OpenWrites();

        store.Apply(new ApplyPreferenceChange(1, load.Result.Config!.InitialPreferences!));
        Assert.IsType<CommandFailed>(Posted());
        store.Dispose();

        Assert.Equal("Eliza", ShellSnapshotFactory.FromConfig(load.Result, 0).UserName);
        Assert.False(File.Exists(PreferencesPath));
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
        Assert.Equal(load.Result.Config.InitialPreferences, Load().Result.Config!.InitialPreferences);
    }

    [Fact]
    public void The_home_screen_after_the_migration_is_the_one_from_before_the_change()
    {
        HomeFromBefore();

        var snapshot = ShellSnapshotFactory.FromConfig(Load().Result, rev: 0);

        var node = JsonSerializer.SerializeToNode(snapshot, ContractJson.Options)!.AsObject();
        Assert.Equal("Eliza", node["userName"]!.GetValue<string>());
        node.Remove("userName");
        OrchestratorTestSupport.RemoveNullUnavailableReasons(node);
        OrchestratorTestSupport.RemoveEmptyComputerMembers(node);
        OrchestratorTestSupport.RemoveNullConfigRecovery(node);
        var before = JsonNode.Parse(File.ReadAllText(Fixture("home-before-1.1", "snapshot.json")))!;
        OrchestratorTestSupport.IconsAsImageRefs(before);
        Assert.True(JsonNode.DeepEquals(before, node), node.ToJsonString());

        // The header of before greets the same name; the Shell test renders it from a property and compares the whole HTML.
        Assert.Contains($", {snapshot.UserName}<", File.ReadAllText(Fixture("home-before-1.1", "header.html")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_new_install_writes_the_pending_wizard_and_keeps_it_after_a_person_adds_apps_json()
    {
        var load = Load();
        Assert.False(load.HasTechnicalFile);
        var store = Store(load);
        store.OpenWrites();

        // Until ticket 1.4 an empty folder gives no config, so the change comes from the startup table and not from the Orchestrator.
        var start = StartupPreferences.Resolve(ConfigFileReader.Read(PreferencesPath), load.HasTechnicalFile);
        store.Apply(new ApplyPreferenceChange(1, start.Initial!));
        Assert.Equal(Preferences.NewInstall, Assert.IsType<PreferencesChanged>(Posted()).Preferences);
        File.Copy(Fixture("config-v0.3.0", "apps.json"), Path.Combine(Config, "apps.json"));

        var second = StartupPreferences.Resolve(ConfigFileReader.Read(PreferencesPath), hasTechnicalFile: true);
        Assert.Equal(Preferences.NewInstall, second.Preferences);
        Assert.Null(second.Initial);
    }

    [Fact]
    public void A_write_before_the_first_readiness_leaves_no_trace_on_disk()
    {
        HomeFromBefore();
        var store = Store(Load());
        var names = Directory.GetFileSystemEntries(Config);

        store.Apply(Initialize(Named, cmdId: 7));

        var failed = Assert.IsType<CommandFailed>(Posted());
        Assert.Equal((7, ErrorCode.PreferencesWriteFailed), (failed.CmdId, failed.ErrorCode));
        store.Dispose();
        Assert.Equal(names, Directory.GetFileSystemEntries(Config));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_disk_error_keeps_the_old_content_and_the_old_state(bool locked)
    {
        HomeFromBefore();
        const string Old = """{ "schemaVersion": 1, "userName": "Ola" }""";
        File.WriteAllText(PreferencesPath, Old);
        var load = Load();
        var orchestrator = new CoreOrchestrator(load.Result.Config!, new FakeTimeProvider());
        var rev = ((ShellSnapshot)orchestrator.Handle(new OrchestratorStarted()).Snapshot!).Rev;
        var time = new PausingTimeProvider();
        var store = Store(load, locked ? null : () => throw new IOException("disk"), time);
        store.OpenWrites();

        using (locked ? new FileStream(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.Read) : null)
        {
            store.Apply(Initialize(new Preferences(UiLanguage.Pl, "Other", WizardPreference.Done)));
            var failed = Assert.IsType<CommandFailed>(Posted());
            Assert.Equal(ErrorCode.PreferencesWriteFailed, failed.ErrorCode);
            var result = orchestrator.Handle(failed);
            Assert.Null(result.Snapshot);
            Assert.Empty(result.Commands);
        }

        store.Dispose();
        Assert.Equal(locked ? 2 : 0, time.Pauses.Count);
        Assert.Equal(Old, File.ReadAllText(PreferencesPath));
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
        var warn = _log.Entries.Single(entry => entry.Msg == "preferencesWriteFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        var change = orchestrator.Handle(new PreferencesChanged(1, load.Result.Config!.Preferences with { UserName = "Ada" }));
        Assert.Equal("Ada", change.Snapshot!.UserName);
        Assert.Equal(rev + 1, change.Snapshot.Rev);
    }

    [Fact]
    public void A_write_takes_the_content_that_is_on_disk_now_and_keeps_the_previous_one_as_bak()
    {
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, """{ "userName": "Ola" }""");
        var store = Store(Load());
        store.OpenWrites();
        const string Edited = """{ "schemaVersion": 2, "userName": "Ada", "future": { "a": 1.50 }, "tiles": {} }""";
        File.WriteAllText(PreferencesPath, Edited);

        store.Apply(Initialize(Named));

        var changed = Assert.IsType<PreferencesChanged>(Posted());
        Assert.Equal("Ada", changed.Preferences.UserName);
        store.Dispose();
        var text = File.ReadAllText(PreferencesPath);
        var file = JsonNode.Parse(text)!.AsObject();
        Assert.Equal(2, file["schemaVersion"]!.GetValue<int>());
        Assert.Contains("1.50", text, StringComparison.Ordinal);
        Assert.NotNull(file["tiles"]);
        Assert.Equal(Edited, File.ReadAllText(PreferencesPath + ".bak"));
    }

    // Ticket 2.1: the choices of an own website tile are the ones of every tile, and no write touches ownApps.
    [Fact]
    public void The_hide_the_name_and_the_order_of_an_own_tile_keep_ownApps_as_it_is()
    {
        const string OwnApps = """[ { "id": "site-0a1b2c3d", "type": "website", "category": "video", "title": "Kino", "url": "https://kino.example/", "icon": "kino.png", "future": { "a": 1.50 } }, { "id": "bad" } ]""";
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, $$"""{ "schemaVersion": 1, "wizard": { "state": "done" }, "ownApps": {{OwnApps}} }""");
        var store = Store(Load());
        store.OpenWrites();

        store.Apply(new ApplyPreferenceChange(1, new TileHiddenPreference("site-0a1b2c3d", true)));
        store.Apply(new ApplyPreferenceChange(2, new TileTitlePreference("site-0a1b2c3d", "Kino w domu")));
        store.Apply(new ApplyPreferenceChange(3, new TileOrderPreference(AppCategory.Video, ["site-0a1b2c3d", "netflix"])));

        var changed = Enumerable.Range(0, 3).Select(_ => Assert.IsType<PreferencesChanged>(Posted())).Last();
        store.Dispose();
        Assert.Equal("site-0a1b2c3d", Assert.Single(changed.Preferences.OwnApps).Id);
        var written = JsonNode.Parse(File.ReadAllText(PreferencesPath))!.AsObject();
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(OwnApps), written["ownApps"]));
        Assert.Contains("1.50", File.ReadAllText(PreferencesPath), StringComparison.Ordinal);

        var next = Load().Result.Config!;
        var settings = HostSelection.CreateOrchestrator(next, new FakeTimeProvider(), foregroundLookup: null).Handle(new OrchestratorStarted()).Settings!;
        var video = settings.Tiles.Where(tile => tile.Category == AppCategory.Video).ToArray();
        Assert.Equal(["site-0a1b2c3d", "netflix"], video.Take(2).Select(tile => tile.AppId));
        Assert.Equal(("Kino w domu", SettingsTileKind.Website, true), (video[0].Title, video[0].Kind, video[0].Hidden));
        var shown = ShellSnapshotFactory.FromConfig(Load().Result, rev: 0);
        Assert.DoesNotContain("site-0a1b2c3d", shown.Apps.Select(a => a.AppId));
    }

    [Fact]
    public void A_file_that_broke_between_two_writes_is_a_failed_write_and_stays()
    {
        HomeFromBefore();
        var store = Store(Load());
        store.OpenWrites();
        File.WriteAllText(PreferencesPath, "{");

        store.Apply(Initialize(Named));

        Assert.IsType<CommandFailed>(Posted());
        store.Dispose();
        Assert.Equal("{", File.ReadAllText(PreferencesPath));
        Assert.False(File.Exists(PreferencesPath + ".tmp"));
    }

    [Fact]
    public void A_last_good_copy_that_fails_is_a_warning_and_the_other_files_and_the_write_go_on()
    {
        HomeFromBefore();
        var load = Load();
        Directory.CreateDirectory(LastGood("input.json"));
        Directory.CreateDirectory(LastGood(Preferences.FileName));
        var store = Store(load);
        store.OpenWrites();

        store.Apply(Initialize(Named));

        Assert.IsType<PreferencesChanged>(Posted());
        store.Dispose();
        Assert.True(File.Exists(LastGood("apps.json")));
        Assert.True(File.Exists(LastGood("settings.json")));
        Assert.Equal(
            ["input.json", Preferences.FileName],
            _log.Entries.Where(entry => entry.Msg == "lastGoodCopyFailed").Select(entry => entry.Data!["file"]));
        Assert.DoesNotContain("preferencesWriteFailed", _log.Messages());
    }

    [Fact]
    public void The_last_good_copy_holds_the_bytes_of_the_start_not_of_a_later_edit()
    {
        HomeFromBefore();
        var before = TechnicalBytes();
        var store = Store(Load());
        File.AppendAllText(Path.Combine(Config, "apps.json"), "\n// later edit, not checked");

        store.OpenWrites();
        store.Dispose();

        Assert.Equal(before["apps.json"], File.ReadAllBytes(LastGood("apps.json")));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{ "userName": "a", "userName": "b" }""")]
    [InlineData("""{ "\ud800": 1 }""")]
    [InlineData("""{ "future": { "\ud800": 1 } }""")]
    public void A_broken_file_is_a_config_error_without_a_config_and_without_a_write(string text)
    {
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, text);
        var names = Directory.GetFileSystemEntries(Config);

        var load = Load();

        Assert.Null(load.Result.Config);
        Assert.Empty(load.Loaded);
        Assert.Equal(Preferences.FileName, Assert.Single(load.Result.Errors).File);
        Assert.Equal(ShellScreen.ConfigError, ShellSnapshotFactory.FromConfig(load.Result, 0).Screen);
        Assert.Contains("configError", _log.Messages());
        Assert.Equal(names, Directory.GetFileSystemEntries(Config));
        var report = ConfigCheck.Evaluate(Config, ConfigFileReader.ReadAll(Config, [.. Technical, Preferences.FileName]));
        Assert.Equal(ExitCode.ConfigInvalid, report.Code);
        Assert.StartsWith(Preferences.FileName + ":", Assert.Single(report.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_a_config_error()
    {
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, "{}");

        using var held = new FileStream(PreferencesPath, FileMode.Open, FileAccess.Read, FileShare.None);
        var load = Load();

        Assert.Null(load.Result.Config);
        Assert.Equal(Preferences.FileName, Assert.Single(load.Result.Errors).File);
    }

    [Fact]
    public void A_bad_value_is_a_log_warning_with_the_path_only_and_a_check_config_warning_with_exit_0()
    {
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, """{ "language": "tlhIngan", "userName": "Ola" }""");

        var load = Load();

        Assert.Equal("Ola", load.Result.Config!.Preferences.UserName);
        var warn = _log.Entries.Single(entry => entry.Msg == "preferenceIgnored");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal("$.language", warn.Data!["path"]);
        Assert.DoesNotContain(_log.Entries.SelectMany(entry => entry.Data?.Values ?? []), value => value is "tlhIngan" or "Ola");
        var report = ConfigCheck.Evaluate(Config, ConfigFileReader.ReadAll(Config, [.. Technical, Preferences.FileName]));
        Assert.Equal(ExitCode.Ok, report.Code);
        Assert.Equal([$"config ok: {Config}", $"warning: preferences.json: $.language: {ConfigCheck.IgnoredReason}"], report.Lines);
    }

    [Fact]
    public void Calibration_does_not_read_the_choices()
    {
        HomeFromBefore();
        File.WriteAllText(PreferencesPath, "{");

        Assert.NotNull(ConfigLoader.Load(Config, _log, calibration: true).Result.Config);
    }

    [Fact]
    public void The_change_and_its_result_round_trip_as_contract_messages()
    {
        Command command = Initialize(Named);
        Event changed = new PreferencesChanged(3, Named);

        Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(ContractJson.SerializeEnvelope(command)));
        Assert.Equal(changed, ContractJson.DeserializeEnvelope<Event>(ContractJson.SerializeEnvelope(changed)));
    }
}
