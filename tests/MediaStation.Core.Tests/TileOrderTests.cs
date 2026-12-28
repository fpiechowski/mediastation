using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>The <c>order</c> field of <c>preferences.json</c> and the effective order of the tiles (ticket 1.6; AD-24, AD-25).</summary>
public sealed class TileOrderTests : IDisposable
{
    private readonly string _config = Directory.CreateTempSubdirectory("ms-order-").FullName;
    private readonly RecordingLog _log = new();

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private static JsonObject Json(string json) => JsonNode.Parse(json)!.AsObject();

    private static void AssertJson(string expected, JsonObject actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), actual.ToJsonString());

    private static Preferences Read(string json) => PreferencesReader.Read(Json(json), hasTechnicalFile: true).Preferences!;

    // Two tiles of Video around the two tiles of Game.
    private static LoadedConfig Config(Preferences preferences) => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("moonlight-pc", AppCategory.Game, "PC", "pc.png", "192.168.1.10", "Desktop"),
            new MoonlightApp("moonlight", AppCategory.Game, "Moonlight", "moonlight.png", null, null),
            new NativeApp("plex", AppCategory.Video, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
        ]),
        new InputConfig([], []),
        new Settings())
    {
        Preferences = preferences,
    };

    // The ids of one tab in the first snapshot, in the first snapshot of the Orchestrator and in the settings; the three are the same list.
    private static string[] Tab(Preferences preferences, AppCategory category)
    {
        var config = Config(preferences);
        var first = ShellSnapshotFactory.FromConfig(new ConfigResult(config, []), rev: 0);
        var started = new CoreOrchestrator(config, new FakeTimeProvider()).Handle(new OrchestratorStarted());
        string[] ids = [.. first.Apps.Where(app => app.Category == category).Select(app => app.AppId)];

        Assert.Equal(ids, started.Snapshot!.Apps.Where(app => app.Category == category).Select(app => app.AppId));
        Assert.Equal(
            ids,
            started.Settings!.Tiles.Where(tile => tile.Category == category && !tile.Hidden).Select(tile => tile.AppId));
        return ids;
    }

    // ── The read ──────────────────────────────────────────────────────────────

    [Fact]
    public void The_reader_takes_the_list_of_each_tab()
    {
        var read = PreferencesReader.Read(Json("""{ "order": { "video": ["plex", "netflix"], "game": [] } }"""), hasTechnicalFile: true);

        Assert.Empty(read.Ignored);
        Assert.Equal(["plex", "netflix"], read.Preferences!.Order[AppCategory.Video]);
        Assert.Empty(read.Preferences.Order[AppCategory.Game]);
        Assert.False(read.Preferences.Order.ContainsKey(AppCategory.Audio));
    }

    [Theory]
    [InlineData("""{ "order": [] }""", "$.order")]
    [InlineData("""{ "order": null }""", "$.order")]
    [InlineData("""{ "order": { "video": "plex" } }""", "$.order.video")]
    [InlineData("""{ "order": { "video": null } }""", "$.order.video")]
    [InlineData("""{ "order": { "video": ["plex", 5, "netflix"] } }""", "$.order.video[1]")]
    [InlineData("""{ "order": { "video": ["plex", null, "netflix"] } }""", "$.order.video[1]")]
    [InlineData("""{ "order": { "video": ["plex", "plex", "netflix"] } }""", "$.order.video[1]")]
    [InlineData("""{ "order": { "video": ["plex", "\ud800", "netflix"] } }""", "$.order.video[1]")]
    public void A_bad_order_is_ignored_with_its_path_and_the_good_elements_work(string file, string path)
    {
        var read = PreferencesReader.Read(Json(file), hasTechnicalFile: true);

        Assert.Equal([path], read.Ignored);
        var video = read.Preferences!.Order.GetValueOrDefault(AppCategory.Video);
        Assert.Equal(path.EndsWith(']') ? ["plex", "netflix"] : null, video);
    }

    [Fact]
    public void An_unknown_tab_is_skipped_without_an_entry()
    {
        var read = PreferencesReader.Read(Json("""{ "order": { "books": 5, "Video": ["plex"] } }"""), hasTechnicalFile: true);

        Assert.Empty(read.Ignored);
        Assert.Empty(read.Preferences!.Order);
    }

    // The reader names the tabs itself, so a tab that it does not know would lose its saved order with no entry.
    [Fact]
    public void The_reader_takes_back_the_list_that_a_change_writes_for_each_tab()
    {
        foreach (var tab in Enum.GetValues<AppCategory>())
        {
            var written = SettingsReducer.Apply(Json("{}"), new TileOrderPreference(tab, ["b", "a"]));

            var read = PreferencesReader.Read(written, hasTechnicalFile: true);

            Assert.Equal(["b", "a"], read.Preferences!.Order[tab]);
        }
    }

    [Fact]
    public void Preferences_with_the_same_order_are_equal()
    {
        const string file = """{ "order": { "video": ["plex", "netflix"] } }""";

        var first = Read(file);

        Assert.Equal(first, Read(file));
        Assert.Equal(first.GetHashCode(), Read(file).GetHashCode());
        Assert.NotEqual(first, Read("""{ "order": { "video": ["netflix", "plex"] } }"""));
        Assert.NotEqual(first, Read("{}"));
    }

    // ── The effective order ───────────────────────────────────────────────────

    [Fact]
    public void Without_a_choice_the_order_is_the_one_of_the_registry()
    {
        var preferences = Read("{}");

        Assert.Equal(["netflix", "plex"], Tab(preferences, AppCategory.Video));
        Assert.Equal(["moonlight-pc", "moonlight"], Tab(preferences, AppCategory.Game));
        var snapshot = ShellSnapshotFactory.FromConfig(new ConfigResult(Config(preferences), []), rev: 0);
        Assert.Equal(["netflix", "moonlight-pc", "moonlight", "plex"], snapshot.Apps.Select(app => app.AppId));
    }

    [Fact]
    public void The_order_of_one_tab_leaves_the_other_tabs()
    {
        var preferences = Read("""{ "order": { "video": ["plex", "netflix"] } }""");

        Assert.Equal(["plex", "netflix"], Tab(preferences, AppCategory.Video));
        Assert.Equal(["moonlight-pc", "moonlight"], Tab(preferences, AppCategory.Game));
    }

    [Fact]
    public void A_new_entry_goes_to_the_end_of_its_tab_in_the_order_of_the_file()
    {
        // Only one tile of each tab has a place; the other one is a new entry.
        var preferences = Read("""{ "order": { "video": ["plex"], "game": ["moonlight"] } }""");

        Assert.Equal(["plex", "netflix"], Tab(preferences, AppCategory.Video));
        Assert.Equal(["moonlight", "moonlight-pc"], Tab(preferences, AppCategory.Game));
    }

    [Fact]
    public void Several_new_entries_keep_the_order_of_the_file()
    {
        var order = new Dictionary<AppCategory, IReadOnlyList<string>> { [AppCategory.Video] = ["d"] };

        var result = TileOrder.Apply(["a", "b", "c", "d"], id => id, _ => AppCategory.Video, order);

        Assert.Equal(["d", "a", "b", "c"], result);
    }

    [Fact]
    public void An_old_entry_of_the_list_is_skipped_and_the_rest_keeps_its_order()
    {
        // "gone" is not in the registry, and "moonlight" is in another tab.
        var preferences = Read("""{ "order": { "video": ["gone", "plex", "moonlight", "netflix"] } }""");

        Assert.Equal(["plex", "netflix"], Tab(preferences, AppCategory.Video));
        Assert.Equal(["moonlight-pc", "moonlight"], Tab(preferences, AppCategory.Game));
    }

    [Fact]
    public void A_hidden_tile_keeps_its_place_and_stands_there_when_it_is_shown()
    {
        var order = """ "order": { "game": ["moonlight", "moonlight-pc"] } """;
        var hidden = Read($$"""{ {{order}}, "tiles": { "moonlight": { "hidden": true } } }""");

        var settings = new CoreOrchestrator(Config(hidden), new FakeTimeProvider()).Handle(new OrchestratorStarted()).Settings!;

        Assert.Equal(["moonlight", "moonlight-pc"], settings.Tiles.Where(tile => tile.Category == AppCategory.Game).Select(tile => tile.AppId));
        Assert.Equal(["moonlight-pc"], Tab(hidden, AppCategory.Game));
        Assert.Equal(["moonlight", "moonlight-pc"], Tab(Read($$"""{ {{order}} }"""), AppCategory.Game));
    }

    // ── The write ─────────────────────────────────────────────────────────────

    [Fact]
    public void A_change_of_the_order_writes_one_tab_and_keeps_the_other_fields()
    {
        var file = Json("""{ "schemaVersion": 2, "extra": 1, "order": { "books": [1], "game": ["b", "a"], "video": ["old"] } }""");

        var changed = SettingsReducer.Apply(file, new TileOrderPreference(AppCategory.Video, ["plex", "netflix"]));

        AssertJson("""{ "schemaVersion": 2, "extra": 1, "order": { "books": [1], "game": ["b", "a"], "video": ["plex", "netflix"] } }""", changed);
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 1 }""")]
    [InlineData("""{ "schemaVersion": 1, "order": 5 }""")]
    public void A_change_of_the_order_makes_the_missing_object(string file)
    {
        var changed = SettingsReducer.Apply(Json(file), new TileOrderPreference(AppCategory.Game, ["a"]));

        AssertJson("""{ "schemaVersion": 1, "order": { "game": ["a"] } }""", changed);
    }

    // ── The log ───────────────────────────────────────────────────────────────

    private void WriteConfig(string preferences)
    {
        File.WriteAllText(
            Path.Combine(_config, "apps.json"),
            """
            { "apps": [
              { "id": "netflix", "type": "web", "category": "video", "title": "Netflix", "icon": "netflix.png", "service": "netflix", "browser": "edge", "cdpPort": 9222 },
              { "id": "plex", "type": "native", "category": "video", "title": "Plex", "icon": "plex.png", "exe": "C:\\Plex\\Plex.exe" }
            ] }
            """);
        File.WriteAllText(Path.Combine(_config, Preferences.FileName), preferences);
    }

    [Fact]
    public void An_order_that_covers_the_registry_goes_to_the_log_by_its_key_only()
    {
        WriteConfig("""{ "order": { "video": ["plex", "netflix"] } }""");

        var load = ConfigLoader.Load(_config, _log);

        Assert.Empty(load.Result.Errors);
        var entry = Assert.Single(_log.Entries, entry => entry.Msg == "settingOverridden");
        Assert.Equal("order.video", Assert.Single(entry.Data!).Value);
        Assert.Equal("key", Assert.Single(entry.Data!).Key);
    }

    // Ticket 3.8: the chosen Moonlight covers moonlightExe of settings.json; the log has no path. The website of Moonlight has its own entry.
    [Fact]
    public void A_Moonlight_that_covers_the_settings_file_goes_to_the_log_by_its_key_only()
    {
        WriteConfig("""{ "moonlight": { "program": "C:\\Test\\Portable\\Moonlight.exe" } }""");
        File.WriteAllText(Path.Combine(_config, "settings.json"), """{ "moonlightExe": "C:\\Test\\Moonlight\\Moonlight.exe" }""");

        var load = ConfigLoader.Load(_config, _log);

        Assert.Empty(load.Result.Errors);
        var entry = Assert.Single(_log.Entries, entry => entry.Msg == "settingOverridden");
        Assert.Equal(("key", (object?)"moonlight.program"), (Assert.Single(entry.Data!).Key, Assert.Single(entry.Data!).Value));
        Assert.Equal(BuiltInConfig.LinkAppId, load.Result.Config!.LinkApp!.Id);
    }

    [Fact]
    public void A_name_of_a_tile_that_covers_the_registry_goes_to_the_log_by_its_key_only()
    {
        WriteConfig("""{ "tiles": { "plex": { "title": "Kino domowe" }, "netflix": { "title": "Netflix" } } }""");

        var load = ConfigLoader.Load(_config, _log);

        Assert.Empty(load.Result.Errors);
        var entry = Assert.Single(_log.Entries, entry => entry.Msg == "settingOverridden");
        Assert.Equal(("key", (object?)"tiles.plex.title"), (Assert.Single(entry.Data!).Key, Assert.Single(entry.Data!).Value));
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{ "order": { "video": ["netflix", "plex"], "game": ["gone"] } }""")]
    public void An_order_that_is_the_one_of_the_registry_is_not_logged(string preferences)
    {
        WriteConfig(preferences);

        var load = ConfigLoader.Load(_config, _log);

        Assert.Empty(load.Result.Errors);
        Assert.DoesNotContain(_log.Entries, entry => entry.Msg == "settingOverridden");
    }

    [Fact]
    public void A_bad_element_of_the_order_goes_to_the_log_with_its_path()
    {
        WriteConfig("""{ "order": { "video": ["plex", 1] } }""");

        var load = ConfigLoader.Load(_config, _log);

        Assert.Empty(load.Result.Errors);
        var entry = Assert.Single(_log.Entries, entry => entry.Msg == "preferenceIgnored");
        Assert.Equal("$.order.video[1]", entry.Data!["path"]);
    }
}
