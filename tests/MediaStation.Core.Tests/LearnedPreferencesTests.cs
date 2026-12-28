using System.Text.Json;
using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>The list <c>remote.learned</c> of <c>preferences.json</c>: the lenient read, the write and the reset (AD-24, AD-28).</summary>
public sealed class LearnedPreferencesTests
{
    private const string Good = """{ "function": "home", "source": "key", "code": 172 }""";

    private static PreferencesRead Read(string learned) =>
        PreferencesReader.Read($$"""{ "schemaVersion": 1, "remote": { "learned": {{learned}} } }""", hasTechnicalFile: true);

    [Fact]
    public void Reads_the_entries_of_both_sources_and_every_function()
    {
        var entries = RemoteFunctions.All
            .Select((function, index) => new JsonObject
            {
                ["function"] = JsonNamingPolicy.CamelCase.ConvertName(function.ToString()),
                ["source"] = index % 2 == 0 ? "key" : "hid",
                ["code"] = 0x80 + index,
            })
            .ToArray<JsonNode?>();

        var read = Read(new JsonArray(entries).ToJsonString());

        Assert.Empty(read.Ignored);
        Assert.Equal(
            RemoteFunctions.All.Select((function, index) => new LearnedButton(function, index % 2 == 0 ? ButtonSource.Key : ButtonSource.Hid, 0x80 + index)),
            read.Preferences!.Learned);
    }

    [Theory]
    [InlineData("""{ "function": "home", "source": "key" }""")]
    [InlineData("""{ "function": "home", "source": "key", "code": "172" }""")]
    [InlineData("""{ "function": "home", "source": "key", "code": 1.5 }""")]
    [InlineData("""{ "function": "home", "source": "key", "code": 0 }""")]
    [InlineData("""{ "function": "home", "source": "key", "code": 255 }""")]
    [InlineData("""{ "function": "home", "source": "key", "code": 65 }""")]
    [InlineData("""{ "function": "home", "source": "key", "code": 8 }""")]
    [InlineData("""{ "function": "home", "source": "key", "code": 175 }""")]
    [InlineData("""{ "function": "home", "source": "hid", "code": 233 }""")]
    [InlineData("""{ "function": "home", "source": "hid", "code": 547 }""")]
    [InlineData("""{ "function": "home", "source": "hid", "code": 65536 }""")]
    [InlineData("""{ "function": "pointerToggle", "source": "key", "code": 172 }""")]
    [InlineData("""{ "function": "Home", "source": "key", "code": 172 }""")]
    [InlineData("""{ "source": "key", "code": 172 }""")]
    [InlineData("""{ "function": "home", "source": "pad", "code": 172 }""")]
    [InlineData("""{ "function": "home", "code": 172 }""")]
    [InlineData("7")]
    public void A_bad_entry_is_skipped_with_its_place_only(string entry)
    {
        var read = Read($"[{entry}, {Good}]");

        Assert.Null(read.Error);
        Assert.Equal(["$.remote.learned[0]"], read.Ignored);
        Assert.Equal([new LearnedButton(ActionKind.Home, ButtonSource.Key, 172)], read.Preferences!.Learned);
    }

    [Fact]
    public void The_first_entry_of_a_button_counts()
    {
        var read = Read($$"""[{{Good}}, { "function": "ok", "source": "key", "code": 172 }, { "function": "ok", "source": "hid", "code": 172 }]""");

        Assert.Equal(["$.remote.learned[1]"], read.Ignored);
        Assert.Equal(
            [new LearnedButton(ActionKind.Home, ButtonSource.Key, 172), new LearnedButton(ActionKind.Ok, ButtonSource.Hid, 172)],
            read.Preferences!.Learned);
    }

    [Theory]
    [InlineData("""{ "remote": 3 }""", "$.remote")]
    [InlineData("""{ "remote": { "learned": {} } }""", "$.remote.learned")]
    public void A_bad_container_gives_the_default(string text, string path)
    {
        var read = PreferencesReader.Read(text, hasTechnicalFile: true);

        Assert.Equal([path], read.Ignored);
        Assert.Empty(read.Preferences!.Learned);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "remote": {} }""")]
    [InlineData("""{ "remote": { "other": 1 } }""")]
    public void A_file_without_the_list_has_no_learned_button(string text)
    {
        var read = PreferencesReader.Read(text, hasTechnicalFile: true);

        Assert.Empty(read.Ignored);
        Assert.Empty(read.Preferences!.Learned);
    }

    [Fact]
    public void Learning_replaces_only_the_entry_of_the_same_button_and_keeps_unknown_fields()
    {
        var file = JsonNode.Parse(
            """
            { "schemaVersion": 1, "future": 1, "remote": { "note": "x", "learned": [
              { "function": "ok", "source": "key", "code": 172 },
              { "function": "ok", "source": "hid", "code": 172 },
              { "function": "back", "source": "key", "code": 166 } ] } }
            """)!.AsObject();
        var before = file.ToJsonString();

        var written = SettingsReducer.Apply(file, new LearnButtonPreference { Buttons = [new LearnedButton(ActionKind.Home, ButtonSource.Key, 172)] });

        Assert.Equal(before, file.ToJsonString());
        Assert.Equal(1, (int)written["future"]!);
        Assert.Equal("x", (string?)written["remote"]!["note"]);
        Assert.Equal(
            [
                new LearnedButton(ActionKind.Ok, ButtonSource.Hid, 172),
                new LearnedButton(ActionKind.Back, ButtonSource.Key, 166),
                new LearnedButton(ActionKind.Home, ButtonSource.Key, 172),
            ],
            PreferencesReader.Read(written.ToJsonString(), hasTechnicalFile: true).Preferences!.Learned);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "remote": 3 }""")]
    [InlineData("""{ "remote": { "learned": "x" } }""")]
    public void Learning_makes_the_list_that_is_missing_or_bad(string text)
    {
        var written = SettingsReducer.Apply(
            JsonNode.Parse(text)!.AsObject(),
            new LearnButtonPreference { Buttons = [new LearnedButton(ActionKind.Keyboard, ButtonSource.Hid, 0x221)] });

        Assert.Equal(
            [new LearnedButton(ActionKind.Keyboard, ButtonSource.Hid, 0x221)],
            PreferencesReader.Read(written.ToJsonString(), hasTechnicalFile: true).Preferences!.Learned);
    }

    [Fact]
    public void Reset_removes_only_the_learned_list()
    {
        var file = JsonNode.Parse($$"""{ "userName": "Jan", "remote": { "note": "x", "learned": [{{Good}}] } }""")!.AsObject();

        var written = SettingsReducer.Apply(file, new RemoteResetPreference());

        Assert.Equal("Jan", (string?)written["userName"]);
        Assert.Equal("""{"note":"x"}""", written["remote"]!.ToJsonString());
    }

    [Fact]
    public void Reset_without_a_list_adds_nothing()
    {
        var written = SettingsReducer.Apply(new JsonObject(), new RemoteResetPreference());

        Assert.False(written.ContainsKey("remote"));
    }

    [Fact]
    public void No_text_of_the_records_has_a_code()
    {
        const int Code = 0x9D;
        var button = new LearnedButton(ActionKind.Home, ButtonSource.Key, Code);
        var preferences = Read($$"""[{ "function": "home", "source": "key", "code": {{Code}} }]""").Preferences!;
        var change = new LearnButtonPreference { Buttons = [button] };

        foreach (var text in new[] { button.ToString(), preferences.ToString(), change.ToString(), JsonSerializer.Serialize<PreferenceChange>(change, ContractJson.Options) })
        {
            Assert.DoesNotContain(Code.ToString(System.Globalization.CultureInfo.InvariantCulture), text, StringComparison.Ordinal);
            Assert.DoesNotContain("9D", text, StringComparison.OrdinalIgnoreCase);
        }
    }
}
