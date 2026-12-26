using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>The tile choices in <c>preferences.json</c> and the home screen with them (ticket 1.5; AD-24, AD-25).</summary>
public class TilePreferencesTests
{
    private static JsonObject Json(string json) => JsonNode.Parse(json)!.AsObject();

    private static void AssertJson(string expected, JsonObject actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), actual.ToJsonString());

    [Fact]
    public void The_reader_takes_hidden_and_ignores_bad_entries_with_their_path()
    {
        var read = PreferencesReader.Read(
            Json("""{ "tiles": { "a": { "hidden": true }, "b": { "hidden": false, "order": 2 }, "c": { "order": 1 }, "d": 5, "e": { "hidden": "yes" } } }"""),
            hasTechnicalFile: true);

        Assert.True(read.Preferences!.IsHidden("a"));
        Assert.False(read.Preferences!.IsHidden("b"));
        Assert.False(read.Preferences!.IsHidden("c"));
        Assert.Equal(["a", "b"], read.Preferences!.Tiles.Keys.Order());
        Assert.Equal(["$.tiles.d", "$.tiles.e.hidden"], read.Ignored);
    }

    [Fact]
    public void Tiles_that_are_not_an_object_are_ignored()
    {
        var read = PreferencesReader.Read(Json("""{ "tiles": [] }"""), hasTechnicalFile: true);

        Assert.Empty(read.Preferences!.Tiles);
        Assert.Equal(["$.tiles"], read.Ignored);
    }

    [Fact]
    public void Preferences_with_the_same_tiles_are_equal()
    {
        var file = Json("""{ "tiles": { "a": { "hidden": true } } }""");

        var first = PreferencesReader.Read(file, true).Preferences!;
        var second = PreferencesReader.Read(file, true).Preferences!;

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, first with { Tiles = new Dictionary<string, TilePreference> { ["a"] = new(false) } });
    }

    [Fact]
    public void A_tile_change_writes_only_hidden_and_keeps_the_other_fields()
    {
        var file = Json("""{ "schemaVersion": 1, "extra": 1, "tiles": { "a": { "hidden": false, "order": 3 }, "b": { "hidden": true } } }""");

        var changed = SettingsReducer.Apply(file, new TileHiddenPreference("a", true));

        AssertJson("""{ "schemaVersion": 1, "extra": 1, "tiles": { "a": { "hidden": true, "order": 3 }, "b": { "hidden": true } } }""", changed);
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 1 }""")]
    [InlineData("""{ "schemaVersion": 1, "tiles": 5 }""")]
    [InlineData("""{ "schemaVersion": 1, "tiles": { "a": null } }""")]
    public void A_tile_change_makes_the_missing_objects(string file)
    {
        var changed = SettingsReducer.Apply(Json(file), new TileHiddenPreference("a", false));

        AssertJson("""{ "schemaVersion": 1, "tiles": { "a": { "hidden": false } } }""", changed);
    }

    [Fact]
    public void The_start_values_go_in_before_the_change_and_do_not_cover_the_file()
    {
        var start = new Preferences(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null));

        var changed = SettingsReducer.Apply(Json("""{ "userName": "Ola" }"""), new TileHiddenPreference("a", true), start);

        AssertJson("""{ "schemaVersion": 1, "language": "pl", "userName": "Ola", "wizard": { "state": "done" }, "tiles": { "a": { "hidden": true } } }""", changed);
    }

    // AD-25: a tile with no choice of the user takes the default of its entry, so a name or an elevated run is no choice.
    [Fact]
    public void Without_a_choice_of_hidden_the_default_of_the_entry_decides()
    {
        var preferences = PreferencesReader.Read(
            Json("""{ "tiles": { "a": { "elevated": true }, "b": { "title": "Kino" }, "c": { "hidden": false, "title": "Kino" }, "d": { "hidden": true } } }"""),
            hasTechnicalFile: true).Preferences!;

        foreach (var appId in new[] { "a", "b", "missing" })
        {
            Assert.False(preferences.IsHidden(appId));
            Assert.True(preferences.IsHidden(appId, byDefault: true));
        }

        Assert.False(preferences.IsHidden("c", byDefault: true));
        Assert.True(preferences.IsHidden("d"));
    }

    // ── elevated of a program (ticket 2.10, E02-REQ-20) ───────────────────────

    [Fact]
    public void The_reader_takes_elevated_and_ignores_a_bad_one_with_its_path()
    {
        var read = PreferencesReader.Read(
            Json("""{ "tiles": { "a": { "elevated": true }, "b": { "elevated": false }, "kodi": { "elevated": "tak", "hidden": true }, "c": { "hidden": true, "title": "Kino" } } }"""),
            hasTechnicalFile: true);

        Assert.True(read.Preferences!.IsElevated("a"));
        Assert.False(read.Preferences!.IsElevated("b"));
        Assert.False(read.Preferences!.IsElevated("kodi"));
        Assert.True(read.Preferences!.IsHidden("kodi"));
        Assert.False(read.Preferences!.IsElevated("c"));
        Assert.Equal(["$.tiles.kodi.elevated"], read.Ignored);
    }

    [Fact]
    public void Preferences_that_differ_only_in_elevated_are_not_equal()
    {
        var with = PreferencesReader.Read(Json("""{ "tiles": { "a": { "hidden": false, "elevated": true } } }"""), true).Preferences!;
        var without = PreferencesReader.Read(Json("""{ "tiles": { "a": { "hidden": false } } }"""), true).Preferences!;

        Assert.NotEqual(with, without);
    }

    [Theory]
    [InlineData(true, """{ "schemaVersion": 1, "tiles": { "a": { "hidden": true, "elevated": true, "order": 3 } } }""")]
    [InlineData(false, """{ "schemaVersion": 1, "tiles": { "a": { "hidden": true, "order": 3 } } }""")]
    public void A_change_of_elevated_writes_only_true_and_keeps_the_other_fields(bool elevated, string expected)
    {
        var file = Json("""{ "schemaVersion": 1, "tiles": { "a": { "hidden": true, "order": 3, "elevated": true } } }""");

        var changed = SettingsReducer.Apply(file, new TileElevatedPreference("a", elevated));

        AssertJson(expected, changed);
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 1 }""")]
    [InlineData("""{ "schemaVersion": 1, "tiles": { "b": { "hidden": true } } }""")]
    public void No_change_writes_elevated_false(string file)
    {
        var changed = SettingsReducer.Apply(Json(file), new TileElevatedPreference("a", false));

        AssertJson(file, changed);
    }

    [Fact]
    public void A_new_program_removes_elevated_of_its_tile_in_the_same_write()
    {
        var file = Json("""
            { "schemaVersion": 1, "ownApps": [ { "id": "program-0000abcd", "title": "Kodi", "program": { "exe": "a.exe", "args": [] } } ],
              "tiles": { "program-0000abcd": { "title": "Kino", "elevated": true }, "plex": { "elevated": true } } }
            """);

        var changed = SettingsReducer.Apply(file, new ProgramPreference("program-0000abcd", "VLC", "v.exe", [], null));

        AssertJson(
            """
            { "schemaVersion": 1, "ownApps": [ { "id": "program-0000abcd", "title": "VLC", "program": { "exe": "v.exe", "args": [] } } ],
              "tiles": { "program-0000abcd": { "title": "Kino" }, "plex": { "elevated": true } } }
            """,
            changed);
    }

    // ── The name of a tile (ticket 1.7) ───────────────────────────────────────

    [Fact]
    public void The_reader_takes_a_title_of_40_characters_and_ignores_a_bad_one_with_its_path()
    {
        var long40 = new string('a', 40);
        var read = PreferencesReader.Read(
            Json($$"""{ "tiles": { "a": { "title": "{{long40}}" }, "b": { "hidden": true, "title": "{{long40}}b" }, "c": { "hidden": true, "title": 5 }, "d": { "title": "  " } } }"""),
            hasTechnicalFile: true);

        var preferences = read.Preferences!;
        Assert.Equal(long40, preferences.TitleOf("a", "Registry"));
        Assert.False(preferences.IsHidden("a"));
        Assert.True(preferences.IsHidden("b"));
        Assert.Equal("Registry", preferences.TitleOf("b", "Registry"));
        Assert.True(preferences.IsHidden("c"));
        Assert.Equal("Registry", preferences.TitleOf("c", "Registry"));
        // An entry with an empty title and nothing else holds no choice.
        Assert.Equal(["a", "b", "c"], preferences.Tiles.Keys.Order());
        Assert.Equal(["$.tiles.b.title", "$.tiles.c.title"], read.Ignored);
    }

    [Fact]
    public void A_title_change_writes_only_the_title_and_an_empty_one_removes_it()
    {
        var file = Json("""{ "schemaVersion": 1, "tiles": { "a": { "hidden": true, "order": 3 } } }""");

        var titled = SettingsReducer.Apply(file, new TileTitlePreference("a", "Kino"));

        AssertJson("""{ "schemaVersion": 1, "tiles": { "a": { "hidden": true, "order": 3, "title": "Kino" } } }""", titled);
        AssertJson(
            """{ "schemaVersion": 1, "tiles": { "a": { "hidden": true, "order": 3 } } }""",
            SettingsReducer.Apply(titled, new TileTitlePreference("a", "")));
        AssertJson("""{ "schemaVersion": 1 }""", SettingsReducer.Apply(Json("""{ "schemaVersion": 1 }"""), new TileTitlePreference("a", "")));
    }

    [Fact]
    public void A_name_change_writes_userName()
    {
        var changed = SettingsReducer.Apply(Json("""{ "schemaVersion": 1, "userName": "Eliza" }"""), new UserNamePreference(""));

        AssertJson("""{ "schemaVersion": 1, "userName": "" }""", changed);
    }

    [Fact]
    public void No_typed_value_is_in_a_ToString()
    {
        Assert.DoesNotContain("Zosia", new TilePreference(false, "Zosia").ToString());
        Assert.DoesNotContain("Zosia", new TileTitlePreference("a", "Zosia").ToString());
        Assert.DoesNotContain("Zosia", new UserNamePreference("Zosia").ToString());
    }

    // ── The home screen ───────────────────────────────────────────────────────

    private static string Fixture(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MediaStation.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine([directory!.FullName, "tests", "fixtures", .. parts]);
    }

    private static LoadedConfig LoadV030()
    {
        var config = Directory.CreateTempSubdirectory("ms-tiles-").FullName;
        try
        {
            foreach (var file in Directory.GetFiles(Fixture("config-v0.3.0")))
            {
                File.Copy(file, Path.Combine(config, Path.GetFileName(file)));
            }

            return ConfigLoader.Load(config, new RecordingLog()).Result.Config!;
        }
        finally
        {
            Directory.Delete(config, recursive: true);
        }
    }

    /// <summary>AD-25, "Proof": with no tile hidden the home screen is the one of v0.3.0.</summary>
    [Fact]
    public void Without_a_hidden_tile_the_first_snapshot_is_the_one_from_before_the_change()
    {
        var snapshot = ShellSnapshotFactory.FromConfig(new ConfigResult(LoadV030(), []), rev: 0);

        var expected = JsonNode.Parse(File.ReadAllText(Fixture("home-before-1.5", "snapshot.json")))!;
        OrchestratorTestSupport.IconsAsImageRefs(expected);
        var node = JsonNode.Parse(ContractJson.Serialize(snapshot))!;
        OrchestratorTestSupport.RemoveNullUnavailableReasons(node);
        OrchestratorTestSupport.RemoveEmptyComputerMembers(node);
        OrchestratorTestSupport.RemoveNullConfigRecovery(node);
        Assert.True(JsonNode.DeepEquals(expected, node), node.ToJsonString());
    }

    [Fact]
    public void A_hidden_tile_is_in_no_snapshot_from_the_first_one()
    {
        var loaded = LoadV030();
        var config = loaded with
        {
            Preferences = loaded.Preferences with { Tiles = new Dictionary<string, TilePreference> { ["netflix"] = new(true) } },
        };

        var first = ShellSnapshotFactory.FromConfig(new ConfigResult(config, []), rev: 0);
        var started = new CoreOrchestrator(config, new FakeTimeProvider()).Handle(new OrchestratorStarted()).Snapshot!;

        Assert.Equal(["moonlight-pc", "plex"], first.Apps.Select(app => app.AppId));
        Assert.Equal(["moonlight-pc", "plex"], started.Apps.Select(app => app.AppId));
    }
}
