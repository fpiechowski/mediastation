using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.1 (E02-REQ-04): the <c>ownApps</c> field of <c>preferences.json</c> and the registry that it gives (AD-24, AD-26).</summary>
public sealed class OwnAppsTests
{
    private const string Id = "site-0a1b2c3d";

    private static string Entry(
        string id = "\"site-0a1b2c3d\"",
        string type = "\"website\"",
        string category = "\"video\"",
        string title = "\"Kino\"",
        string url = "\"https://kino.example/start\"",
        string extra = "") =>
        $$"""{ "id": {{id}}, "type": {{type}}, "category": {{category}}, "title": {{title}}, "url": {{url}}{{extra}} }""";

    private static PreferencesRead Read(string ownApps) => PreferencesReader.Read($$"""{ "ownApps": {{ownApps}} }""", hasTechnicalFile: true);

    [Fact]
    public void A_good_entry_is_a_website_tile_without_an_icon_and_with_the_pointer_allowed()
    {
        var read = Read($"[ {Entry()}, {Entry(id: "\"site-ffffffff\"", category: "\"game\"", title: "\"Gra\"", url: "\"HTTP://Gra.example\"")} ]");

        Assert.Empty(read.Ignored);
        Assert.Equal(
            [
                new WebsiteApp(Id, AppCategory.Video, "Kino", "https://kino.example/start"),
                new WebsiteApp("site-ffffffff", AppCategory.Game, "Gra", "HTTP://Gra.example"),
            ],
            read.Preferences!.OwnApps);
        Assert.All(read.Preferences.OwnApps, app =>
        {
            Assert.Equal(PointerPolicy.Allowed, Assert.IsType<WebsiteApp>(app).Pointer);
            Assert.Equal(AppType.Website, AppEntry.AppTypeOf(app));
        });
    }

    [Theory]
    [InlineData("id", "\"site-XYZ\"")]
    [InlineData("id", "\"site-0a1b2c3\"")]
    [InlineData("id", "\"site-0A1B2C3D\"")]
    [InlineData("id", "\"site-0a1b2c3d\\n\"")]
    [InlineData("id", "7")]
    [InlineData("type", "\"native\"")]
    [InlineData("type", "null")]
    [InlineData("category", "\"Video\"")]
    [InlineData("category", "\"film\"")]
    [InlineData("title", "\"\"")]
    [InlineData("title", "\"   \"")]
    [InlineData("title", "\"12345678901234567890123456789012345678901\"")]
    [InlineData("title", "5")]
    [InlineData("url", "\"ftp://a.example\"")]
    [InlineData("url", "\"https://u:p@a.example\"")]
    [InlineData("url", "\"https://u@a.example\"")]
    [InlineData("url", "\"javascript:1\"")]
    [InlineData("url", "\"a.example\"")]
    [InlineData("url", "5")]
    public void An_entry_with_a_bad_field_is_skipped_with_the_path_of_that_field(string field, string value)
    {
        var entry = JsonNode.Parse(Entry())!.AsObject();
        entry[field] = JsonNode.Parse(value);

        var read = Read($"[ {entry.ToJsonString()}, {Entry(id: "\"site-ffffffff\"")} ]");

        Assert.Equal([$"$.ownApps[0].{field}"], read.Ignored);
        Assert.Equal("site-ffffffff", Assert.Single(read.Preferences!.OwnApps).Id);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("type")]
    [InlineData("category")]
    [InlineData("title")]
    [InlineData("url")]
    public void A_missing_field_is_a_bad_field(string field)
    {
        var entry = JsonNode.Parse(Entry())!.AsObject();
        entry.Remove(field);

        var read = Read($"[ {entry.ToJsonString()} ]");

        Assert.Equal([$"$.ownApps[0].{field}"], read.Ignored);
        Assert.Empty(read.Preferences!.OwnApps);
    }

    [Theory]
    [InlineData(2048, true)]
    [InlineData(2049, false)]
    public void The_address_has_at_most_2048_characters(int length, bool accepted)
    {
        const string Start = "https://a.example/";

        var read = Read($"[ {Entry(url: $"\"{Start}{new string('a', length - Start.Length)}\"")} ]");

        Assert.Equal(accepted ? 1 : 0, read.Preferences!.OwnApps.Count);
        Assert.Equal(accepted ? [] : ["$.ownApps[0].url"], read.Ignored);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("\"site\"")]
    [InlineData("null")]
    public void A_field_that_is_no_list_gives_no_own_tile(string value)
    {
        var read = Read(value);

        Assert.Equal(["$.ownApps"], read.Ignored);
        Assert.Empty(read.Preferences!.OwnApps);
    }

    [Fact]
    public void An_element_that_is_no_object_is_skipped()
    {
        var read = Read($"[ 1, null, {Entry()} ]");

        Assert.Equal(["$.ownApps[0]", "$.ownApps[1]"], read.Ignored);
        Assert.Equal(Id, Assert.Single(read.Preferences!.OwnApps).Id);
    }

    [Fact]
    public void A_second_entry_with_the_same_id_is_skipped_and_the_first_stays()
    {
        var read = Read($"[ {Entry()}, {Entry(title: "\"Drugi\"")} ]");

        Assert.Equal(["$.ownApps[1].id"], read.Ignored);
        Assert.Equal("Kino", Assert.Single(read.Preferences!.OwnApps).Title);
    }

    [Fact]
    public void A_bad_entry_does_not_take_its_id()
    {
        var read = Read($"[ {Entry(url: "\"ftp://a.example\"")}, {Entry()} ]");

        Assert.Equal(["$.ownApps[0].url"], read.Ignored);
        Assert.Equal(Id, Assert.Single(read.Preferences!.OwnApps).Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData(", \"icon\": null")]
    [InlineData(", \"icon\": \"kino.png\"")]
    [InlineData(", \"icon\": 5")]
    public void A_website_has_no_picture_whatever_its_icon_field(string extra)
    {
        var read = Read($"[ {Entry(extra: extra)} ]");

        Assert.Empty(read.Ignored);
        Assert.Equal(string.Empty, Assert.Single(read.Preferences!.OwnApps).Icon);
    }

    // Ticket 2.6 (E02-REQ-16): the entry of a program.
    private const string ProgramId = "program-0a1b2c3d";

    private static readonly string Picture = new string('a', 64) + ".png";

    private static string Native(string id = ProgramId, string program = """{ "exe": "C:\\Kodi\\kodi.exe", "args": ["-fs", "two words"] }""", string extra = "") =>
        $$"""{ "id": "{{id}}", "type": "native", "category": "video", "title": "Kodi", "program": {{program}}{{extra}} }""";

    [Fact]
    public void A_good_native_entry_is_a_program_tile_with_its_picture()
    {
        var read = Read($"[ {Native(extra: $", \"icon\": \"{Picture}\"")}, {Native(id: "program-ffffffff", program: """{ "exe": "plex.exe" }""")} ]");

        Assert.Empty(read.Ignored);
        Assert.Equal(
            [
                new NativeApp(ProgramId, AppCategory.Video, "Kodi", Picture, @"C:\Kodi\kodi.exe") { Args = ["-fs", "two words"] },
                new NativeApp("program-ffffffff", AppCategory.Video, "Kodi", string.Empty, "plex.exe"),
            ],
            read.Preferences!.OwnApps);
    }

    [Theory]
    [InlineData("""null""")]
    [InlineData(""" "C:\\Kodi\\kodi.exe" """)]
    [InlineData("""{ }""")]
    [InlineData("""{ "exe": "" }""")]
    [InlineData("""{ "exe": "  " }""")]
    [InlineData("""{ "exe": 5 }""")]
    [InlineData("""{ "exe": "a.exe", "args": "-fs" }""")]
    [InlineData("""{ "exe": "a.exe", "args": [1] }""")]
    [InlineData("""{ "exe": "a.exe", "args": [null] }""")]
    [InlineData("""{ "aumid": "Store.App_1!App" }""")]
    public void A_native_entry_with_a_bad_program_is_skipped(string program)
    {
        var read = Read($"[ {Native(program: program)}, {Entry()} ]");

        Assert.Equal(["$.ownApps[0].program"], read.Ignored);
        Assert.Equal(Id, Assert.Single(read.Preferences!.OwnApps).Id);
    }

    [Fact]
    public void A_native_entry_without_a_program_is_skipped()
    {
        var entry = JsonNode.Parse(Native())!.AsObject();
        entry.Remove("program");

        Assert.Equal(["$.ownApps[0].program"], Read($"[ {entry.ToJsonString()} ]").Ignored);
    }

    [Theory]
    [InlineData("\"..\\\\x.png\"")]
    [InlineData("5")]
    [InlineData("\"kodi.png\"")]
    [InlineData("\"\"")]
    public void A_bad_picture_leaves_the_tile_without_one(string icon)
    {
        var read = Read($"[ {Native(extra: $", \"icon\": {icon}")} ]");

        Assert.Equal(["$.ownApps[0].icon"], read.Ignored);
        Assert.Equal(string.Empty, Assert.IsType<NativeApp>(Assert.Single(read.Preferences!.OwnApps)).Icon);
    }

    [Theory]
    [InlineData("site-0a1b2c3d", "$.ownApps[0].type")]
    [InlineData("app-0a1b2c3d", "$.ownApps[0].id")]
    [InlineData("program-XYZ", "$.ownApps[0].id")]
    public void The_shape_of_the_id_gives_the_type(string id, string ignored)
    {
        Assert.Equal([ignored], Read($"[ {Native(id: id)} ]").Ignored);
    }

    [Fact]
    public void A_website_with_the_id_of_a_program_is_skipped()
    {
        Assert.Equal(["$.ownApps[0].type"], Read($"[ {Entry(id: $"\"{ProgramId}\"")} ]").Ignored);
    }

    [Fact]
    public void A_long_name_of_windows_stays_whole()
    {
        var name = new string('n', 60);
        var entry = JsonNode.Parse(Native())!.AsObject();
        entry["title"] = name;

        var read = Read($"[ {entry.ToJsonString()} ]");

        Assert.Empty(read.Ignored);
        Assert.Equal(name, Assert.Single(read.Preferences!.OwnApps).Title);
    }

    [Fact]
    public void A_new_program_replaces_the_program_name_and_picture_and_keeps_the_rest()
    {
        var file = JsonNode.Parse($$"""{ "ownApps": [ {{Native(extra: $", \"icon\": \"{Picture}\", \"extra\": true")}} ] }""")!.AsObject();

        var changed = SettingsReducer.Apply(file, new ProgramPreference(ProgramId, "VLC", @"C:\VLC\vlc.exe", [], null));

        var expected = $$"""{ "id": "{{ProgramId}}", "type": "native", "category": "video", "title": "VLC", "program": { "exe": "C:\\VLC\\vlc.exe", "args": [] }, "extra": true }""";
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), changed["ownApps"]![0]), changed.ToJsonString());
    }

    [Fact]
    public void No_field_and_an_empty_list_give_the_same_preferences()
    {
        var without = PreferencesReader.Read("{}", hasTechnicalFile: true);
        var empty = Read("[]");

        Assert.Empty(without.Preferences!.OwnApps);
        Assert.Equal(without.Preferences, empty.Preferences);
        Assert.Empty(empty.Ignored);
    }

    [Fact]
    public void The_address_and_the_name_are_in_no_text_of_the_preferences()
    {
        var preferences = Read($"[ {Entry()} ]").Preferences!;

        var texts = preferences + " " + Assert.Single(preferences.OwnApps);

        Assert.DoesNotContain("Kino", texts, StringComparison.Ordinal);
        Assert.DoesNotContain("kino.example", texts, StringComparison.Ordinal);
        Assert.Contains("OwnApps = 1", texts, StringComparison.Ordinal);
    }

    [Fact]
    public void The_registry_takes_the_own_tiles_after_apps_json_and_apps_json_wins_an_id()
    {
        var file = new AppsConfig([new NativeApp(Id, AppCategory.Video, "Plex", "plex.png", "plex.exe")]);
        var own = new WebsiteApp("site-ffffffff", AppCategory.Audio, "Radio", "https://radio.example/");

        var (registry, skipped) = AppRegistry.Compose(file, [new WebsiteApp(Id, AppCategory.Video, "Kino", "https://kino.example/"), own]);

        Assert.Equal([file.Apps[0], own], registry.Apps);
        Assert.Equal([Id], skipped);
    }

    [Fact]
    public void Without_a_tile_to_add_the_registry_is_the_one_of_apps_json()
    {
        var file = BuiltInConfig.Apps;

        var (registry, skipped) = AppRegistry.Compose(file, []);

        Assert.Same(file, registry);
        Assert.Empty(skipped);
    }

    // Ticket 2.2 (AD-24): the two writes of a website tile keep the other entries and the fields that this version does not know.
    [Fact]
    public void A_new_page_goes_to_the_end_of_ownApps_and_keeps_the_rest_of_the_file()
    {
        var file = JsonNode.Parse($$"""{ "future": 1, "ownApps": [ {{Entry(extra: ", \"extra\": true")}}, "text" ] }""")!.AsObject();

        var changed = SettingsReducer.Apply(file, new OwnWebsitePreference("site-ffffffff", AppCategory.Audio, "Radio", "https://radio.example"));

        var expected = $$"""
            { "future": 1, "ownApps": [ {{Entry(extra: ", \"extra\": true")}}, "text",
              { "id": "site-ffffffff", "type": "website", "category": "audio", "title": "Radio", "url": "https://radio.example" } ] }
            """;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), WithoutSchemaVersion(changed)), changed.ToJsonString());
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "ownApps": 5 }""")]
    public void A_new_page_makes_the_list_that_the_file_does_not_have(string text)
    {
        var changed = SettingsReducer.Apply(JsonNode.Parse(text)!.AsObject(), new OwnWebsitePreference(Id, AppCategory.Video, "Kino", "https://kino.example"));

        var read = PreferencesReader.Read(changed.ToJsonString(), hasTechnicalFile: true);
        Assert.Equal([new WebsiteApp(Id, AppCategory.Video, "Kino", "https://kino.example")], read.Preferences!.OwnApps);
    }

    [Fact]
    public void A_new_address_changes_only_the_url_of_the_entry_of_its_id()
    {
        var other = Entry(id: "\"site-ffffffff\"", title: "\"Gra\"");
        var file = JsonNode.Parse($$"""{ "ownApps": [ {{Entry(extra: ", \"extra\": true")}}, {{other}}, 7, { "id": 7 } ] }""")!.AsObject();

        var changed = SettingsReducer.Apply(file, new WebsiteUrlPreference(Id, "https://nowe.example"));

        var expected = $$"""{ "ownApps": [ {{Entry(url: "\"https://nowe.example\"", extra: ", \"extra\": true")}}, {{other}}, 7, { "id": 7 } ] }""";
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), WithoutSchemaVersion(changed)), changed.ToJsonString());
    }

    private static JsonObject WithoutSchemaVersion(JsonObject file)
    {
        file.Remove("schemaVersion");
        return file;
    }
}
