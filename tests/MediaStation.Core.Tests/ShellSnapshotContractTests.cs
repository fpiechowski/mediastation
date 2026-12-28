using System.Text.Json;
using System.Text.Json.Nodes;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

public class ShellSnapshotContractTests
{
    private static readonly ShellSnapshot ErrorSnapshot = new(
        7,
        ShellScreen.ConfigError,
        [new ConfigError("settings.json", null, "brak pliku"), new ConfigError("input.json", "$.a", "nieczytelny JSON")],
        [],
        null,
        false,
        UpdateSnapshot.None,
        "",
        false,
        null);

    private static readonly ShellSnapshot PlaceholderSnapshot = new(
        1,
        ShellScreen.Placeholder,
        [],
        [new AppSnapshot("netflix", AppCategory.Video, AppLifecycleState.NotRunning, "Netflix", new ImageRef(ImageHost.Icons, "netflix.png"), AppType.Web, null, null, null)],
        new FocusRequest(FocusRequest.DefaultTarget, 1),
        false,
        UpdateSnapshot.None,
        "Ola",
        false,
        null);

    [Fact]
    public void Serializes_camel_case_enum_as_string_and_explicit_null()
    {
        var json = ContractJson.Serialize(ErrorSnapshot);

        Assert.Equal(
            """{"rev":7,"screen":"configError","configErrors":[{"file":"settings.json","path":null,"reason":"brak pliku"},{"file":"input.json","path":"$.a","reason":"nieczytelny JSON"}],"apps":[],"focusRequest":null,"shellOsk":false,"update":{"available":false,"version":null,"phase":"idle"},"userName":"","computersUnreadable":false,"configRecovery":null}""",
            json);
    }

    [Fact]
    public void Shell_osk_true_serializes_as_a_boolean_after_the_focus_request_and_round_trips()
    {
        var snapshot = PlaceholderSnapshot with { ShellOsk = true };

        var json = ContractJson.Serialize(snapshot);

        Assert.EndsWith("""focusRequest":{"target":"default","seq":1,"gameId":null},"shellOsk":true,"update":{"available":false,"version":null,"phase":"idle"},"userName":"Ola","computersUnreadable":false,"configRecovery":null}""", json, StringComparison.Ordinal);
        Assert.True(ContractJson.Deserialize<ShellSnapshot>(json)!.ShellOsk);
        var schema = JsonNode.Parse(ContractJson.ExportSchema())!.AsObject();
        Assert.Equal("boolean", schema["properties"]!["shellOsk"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void The_config_error_screen_serializes_its_recovery_part_and_round_trips()
    {
        var snapshot = ErrorSnapshot with { ConfigRecovery = new ConfigRecoverySnapshot(SettingsLanguage.En, "C:/data/config", ConfigRecoveryAction.StartOver, false) };

        var json = ContractJson.Serialize(snapshot);

        Assert.EndsWith("""computersUnreadable":false,"configRecovery":{"language":"en","folder":"C:/data/config","firstAction":"startOver","restarting":false}}""", json, StringComparison.Ordinal);
        Assert.Equal(snapshot.ConfigRecovery, ContractJson.Deserialize<ShellSnapshot>(json)!.ConfigRecovery);
        Assert.DoesNotContain("data", snapshot.ConfigRecovery!.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("data", snapshot.ToString(), StringComparison.Ordinal);
        var schema = JsonNode.Parse(ContractJson.ExportSchema())!.AsObject();
        Assert.Contains("configRecovery", schema["required"]!.AsArray().Select(node => node!.GetValue<string>()));
    }

    [Fact]
    public void Round_trips()
    {
        var back = ContractJson.Deserialize<ShellSnapshot>(ContractJson.Serialize(ErrorSnapshot));

        Assert.NotNull(back);
        Assert.Equal(ErrorSnapshot.Rev, back.Rev);
        Assert.Equal(ErrorSnapshot.Screen, back.Screen);
        Assert.Equal(ErrorSnapshot.ConfigErrors, back.ConfigErrors);
        Assert.Equal(ErrorSnapshot.Apps, back.Apps);
        Assert.Equal(ErrorSnapshot.FocusRequest, back.FocusRequest);
    }

    [Fact]
    public void Placeholder_screen_serializes_apps_and_focus_request()
    {
        var json = ContractJson.Serialize(PlaceholderSnapshot);

        Assert.Equal(
            """{"rev":1,"screen":"placeholder","configErrors":[],"apps":[{"appId":"netflix","category":"video","state":"notRunning","title":"Netflix","icon":{"host":"icons","file":"netflix.png"},"type":"web","contentTitle":null,"unavailableReason":null,"computer":null,"otherGameTitle":null,"pinnedGame":null}],"focusRequest":{"target":"default","seq":1,"gameId":null},"shellOsk":false,"update":{"available":false,"version":null,"phase":"idle"},"userName":"Ola","computersUnreadable":false,"configRecovery":null}""",
            json);
        var back = ContractJson.Deserialize<ShellSnapshot>(json);
        Assert.NotNull(back);
        Assert.Equal(PlaceholderSnapshot.Rev, back.Rev);
        Assert.Equal(PlaceholderSnapshot.Screen, back.Screen);
        Assert.Equal(PlaceholderSnapshot.ConfigErrors, back.ConfigErrors);
        Assert.Equal(PlaceholderSnapshot.Apps, back.Apps);
        Assert.Equal(PlaceholderSnapshot.FocusRequest, back.FocusRequest);
    }

    [Fact]
    public void Missing_icon_serializes_as_explicit_null_and_round_trips()
    {
        var snapshot = PlaceholderSnapshot with
        {
            Apps = [new AppSnapshot("plex", AppCategory.Game, AppLifecycleState.Background, "Plex", null, AppType.Native, null, null, null)],
        };

        var json = ContractJson.Serialize(snapshot);

        Assert.Contains("\"title\":\"Plex\",\"icon\":null,\"type\":\"native\",\"contentTitle\":null,\"unavailableReason\":null,\"computer\":null,\"otherGameTitle\":null,\"pinnedGame\":null}", json);
        var back = ContractJson.Deserialize<ShellSnapshot>(json);
        Assert.NotNull(back);
        Assert.Equal(snapshot.Apps, back.Apps);
    }

    [Fact]
    public void Content_title_is_followed_by_the_unavailable_reason_and_round_trips()
    {
        var snapshot = PlaceholderSnapshot with
        {
            Apps = [new AppSnapshot("netflix", AppCategory.Video, AppLifecycleState.Background, "Netflix", new ImageRef(ImageHost.Icons, "netflix.png"), AppType.Web, "Serial", null, null)],
        };

        var json = ContractJson.Serialize(snapshot);

        Assert.Contains("\"type\":\"web\",\"contentTitle\":\"Serial\",\"unavailableReason\":null,\"computer\":null,\"otherGameTitle\":null,\"pinnedGame\":null}", json);
        var back = ContractJson.Deserialize<ShellSnapshot>(json);
        Assert.NotNull(back);
        Assert.Equal(snapshot.Apps, back.Apps);
    }

    [Fact]
    public void App_without_content_title_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<ShellSnapshot>(
            """{"rev":1,"screen":"placeholder","configErrors":[],"apps":[{"appId":"netflix","category":"video","state":"notRunning","title":"Netflix","icon":null,"type":"web"}],"focusRequest":null,"shellOsk":false}"""));
    }

    [Theory]
    [InlineData(UnavailableReason.ProgramMissing, "programMissing")]
    [InlineData(UnavailableReason.EdgeMissing, "edgeMissing")]
    public void Unavailable_reason_serializes_as_camel_case_and_round_trips(UnavailableReason reason, string expected)
    {
        var snapshot = PlaceholderSnapshot with
        {
            Apps = [new AppSnapshot("netflix", AppCategory.Video, AppLifecycleState.Unavailable, "Netflix", null, AppType.Web, null, reason, null)],
        };

        var json = ContractJson.Serialize(snapshot);

        Assert.Contains($"\"contentTitle\":null,\"unavailableReason\":\"{expected}\",\"computer\":null,\"otherGameTitle\":null,\"pinnedGame\":null}}", json);
        Assert.Equal(snapshot.Apps, ContractJson.Deserialize<ShellSnapshot>(json)!.Apps);
        var schema = ContractJson.ExportSchema();
        Assert.Contains($"\"{expected}\"", schema, StringComparison.Ordinal);
    }

    [Fact]
    public void App_without_unavailable_reason_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<ShellSnapshot>(
            """{"rev":1,"screen":"placeholder","configErrors":[],"apps":[{"appId":"netflix","category":"video","state":"notRunning","title":"Netflix","icon":null,"type":"web","contentTitle":null}],"focusRequest":null,"shellOsk":false,"update":{"available":false,"version":null,"phase":"idle"},"userName":""}"""));
    }

    [Fact]
    public void Envelope_wraps_snapshot()
    {
        var json = ContractJson.Serialize(Envelope.Snapshot(PlaceholderSnapshot));

        Assert.Equal(
            """{"v":1,"type":"snapshot","payload":{"rev":1,"screen":"placeholder","configErrors":[],"apps":[{"appId":"netflix","category":"video","state":"notRunning","title":"Netflix","icon":{"host":"icons","file":"netflix.png"},"type":"web","contentTitle":null,"unavailableReason":null,"computer":null,"otherGameTitle":null,"pinnedGame":null}],"focusRequest":{"target":"default","seq":1,"gameId":null},"shellOsk":false,"update":{"available":false,"version":null,"phase":"idle"},"userName":"Ola","computersUnreadable":false,"configRecovery":null}}""",
            json);
    }

    // A session of a game in the background (AD-30): the tile of its computer says so; without one the field is an explicit null.
    [Fact]
    public void The_computer_of_a_tile_has_its_session_or_an_explicit_null()
    {
        var tile = new AppSnapshot("host-a", AppCategory.Game, AppLifecycleState.NotRunning, "TEST-PC-1", null, AppType.Moonlight, null, null,
            new ComputerSnapshot(ComputerState.On, null, new ComputerSession(null, true)));

        var json = ContractJson.Serialize(PlaceholderSnapshot with { Apps = [tile, tile with { Computer = new ComputerSnapshot(ComputerState.Off, null) }] });

        Assert.Contains("""computer":{"state":"on","game":null,"session":{"title":null,"gameEnded":true}},"otherGameTitle":null,"pinnedGame":null}""", json);
        Assert.Contains("""computer":{"state":"off","game":null,"session":null},"otherGameTitle":null,"pinnedGame":null}""", json);
        Assert.Equal(tile, ContractJson.Deserialize<ShellSnapshot>(json)!.Apps[0]);
    }

    // Ticket 3.9 (AD-26): the tile of a pinned game has its game; every other tile says so with explicit nulls.
    [Fact]
    public void The_tile_of_a_pinned_game_round_trips_and_other_tiles_have_explicit_nulls()
    {
        var pinned = new AppSnapshot("game-0000000a", AppCategory.Game, AppLifecycleState.Failed, "TEST-GAME-1", null, AppType.Moonlight, null, null, null,
            "TEST-GAME-2", new PinnedGameSnapshot("host-a", 1, ComputerState.On, true, false));

        var json = ContractJson.Serialize(PlaceholderSnapshot with { Apps = [PlaceholderSnapshot.Apps[0], pinned] });

        Assert.Contains("\"computer\":null,\"otherGameTitle\":null,\"pinnedGame\":null}", json);
        Assert.Contains(
            "\"otherGameTitle\":\"TEST-GAME-2\",\"pinnedGame\":{\"hostId\":\"host-a\",\"gameId\":1,\"computer\":\"on\",\"running\":true,\"gameEnded\":false}}", json);
        Assert.Equal(pinned, ContractJson.Deserialize<ShellSnapshot>(json)!.Apps[1]);
    }

    [Fact]
    public void Ready_envelope_parses_with_null_payload()
    {
        var envelope = ContractJson.Deserialize<Envelope<JsonElement?>>("""{"v":1,"type":"ready","payload":null}""");

        Assert.NotNull(envelope);
        Assert.Equal(Envelope.Version, envelope.V);
        Assert.Equal(Envelope.ReadyType, envelope.Type);
        Assert.Null(envelope.Payload);
    }

    [Fact]
    public void Envelope_with_additional_id_field_is_accepted()
    {
        var envelope = ContractJson.Deserialize<Envelope<JsonElement?>>("""{"v":1,"type":"ready","id":"x1","payload":null}""");

        Assert.NotNull(envelope);
        Assert.Equal(Envelope.ReadyType, envelope.Type);
    }

    [Fact]
    public void Envelope_with_pascal_case_type_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<Envelope<JsonElement?>>("""{"v":1,"Type":"ready","payload":null}"""));
    }

    [Fact]
    public void Read_options_are_strict_and_writing_options_stay_lenient()
    {
        Assert.NotSame(ContractJson.Options, ContractJson.ReadOptions);
        Assert.True(ContractJson.Options.PropertyNameCaseInsensitive);
        Assert.False(ContractJson.ReadOptions.PropertyNameCaseInsensitive);
        Assert.True(ContractJson.ReadOptions.IsReadOnly);
    }

    [Theory]
    [InlineData("""{"rev":1,"screen":"placeholder","configErrors":[],"focusRequest":null,"shellOsk":false}""")]
    [InlineData("""{"rev":1,"screen":"placeholder","configErrors":[],"apps":[],"shellOsk":false}""")]
    [InlineData("""{"rev":1,"screen":"placeholder","configErrors":[],"apps":[],"focusRequest":null}""")]
    public void Missing_property_is_rejected(string json)
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<ShellSnapshot>(json));
    }

    [Fact]
    public void Integer_enum_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<ShellSnapshot>(
            """{"rev":1,"screen":0,"configErrors":[],"apps":[],"focusRequest":null,"shellOsk":false}"""));
    }

    [Fact]
    public void Unknown_app_lifecycle_state_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<ShellSnapshot>(
            """{"rev":1,"screen":"placeholder","configErrors":[],"apps":[{"appId":"netflix","category":"video","state":"sleeping"}],"focusRequest":null,"shellOsk":false}"""));
    }

    [Fact]
    public void Schema_requires_rev_screen_config_errors_apps_focus_request_and_shell_osk()
    {
        var schema = JsonNode.Parse(ContractJson.ExportSchema())!.AsObject();

        var properties = schema["properties"]!.AsObject();
        Assert.True(properties.ContainsKey("rev"));
        Assert.True(properties.ContainsKey("screen"));
        Assert.True(properties.ContainsKey("configErrors"));
        Assert.True(properties.ContainsKey("apps"));
        Assert.True(properties.ContainsKey("focusRequest"));
        Assert.True(properties.ContainsKey("shellOsk"));

        var required = schema["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
        Assert.Equal(["rev", "screen", "configErrors", "apps", "focusRequest", "shellOsk", "update", "userName", "computersUnreadable", "configRecovery"], required);

        Assert.Equal("integer", properties["rev"]!["type"]!.GetValue<string>());
        var screens = properties["screen"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
        Assert.Equal(["placeholder", "configError"], screens);
    }

    [Fact]
    public void Schema_describes_update_as_available_nullable_version_and_a_phase_enum_in_order()
    {
        var schema = JsonNode.Parse(ContractJson.ExportSchema())!;
        var update = schema["properties"]!["update"]!;
        var resolved = update["$ref"] is { } reference
            ? schema["$defs"]![reference.GetValue<string>().Split('/')[^1]]!
            : update;

        Assert.Equal("UpdateSnapshot", resolved["title"]!.GetValue<string>());
        Assert.Equal(["available", "version", "phase"], resolved["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        Assert.Equal("boolean", resolved["properties"]!["available"]!["type"]!.GetValue<string>());
        Assert.Equal(["string", "null"], resolved["properties"]!["version"]!["type"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        var phase = resolved["properties"]!["phase"]!;
        var phaseSchema = phase["$ref"] is { } phaseRef ? schema["$defs"]![phaseRef.GetValue<string>().Split('/')[^1]]! : phase;
        Assert.Equal(["idle", "downloading", "applying", "failed"], phaseSchema["enum"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
    }

    [Fact]
    public void Schema_marks_config_error_path_as_nullable_and_required()
    {
        var schema = JsonNode.Parse(ContractJson.ExportSchema())!;
        var item = schema["properties"]!["configErrors"]!["items"]!;

        Assert.Equal("ConfigError", item["title"]!.GetValue<string>());
        var pathTypes = item["properties"]!["path"]!["type"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
        Assert.Equal(["string", "null"], pathTypes);
        var required = item["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
        Assert.Equal(["file", "path", "reason"], required);
    }

    [Fact]
    public void Schema_describes_apps_and_focus_request()
    {
        var schema = JsonNode.Parse(ContractJson.ExportSchema())!;
        var properties = schema["properties"]!;

        var app = properties["apps"]!["items"]!;
        Assert.Equal("AppSnapshot", app["title"]!.GetValue<string>());
        Assert.Equal(
            ["appId", "category", "state", "title", "icon", "type", "contentTitle", "unavailableReason", "computer", "otherGameTitle", "pinnedGame"],
            app["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        var icon = app["properties"]!["icon"]!;
        Assert.Equal(["object", "null"], icon["type"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        Assert.Equal(["host", "file"], icon["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        Assert.Equal(["icons", "images"], icon["properties"]!["host"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        var contentTitleTypes = app["properties"]!["contentTitle"]!["type"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
        Assert.Equal(["string", "null"], contentTitleTypes);
        var appType = app["properties"]!["type"]!;
        Assert.Equal("AppType", appType["title"]!.GetValue<string>());
        Assert.Equal(["web", "moonlight", "native", "website"], appType["enum"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        var category = app["properties"]!["category"]!;
        Assert.Equal("AppCategory", category["title"]!.GetValue<string>());
        Assert.Equal(["video", "audio", "game"], category["enum"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        var state = app["properties"]!["state"]!;
        Assert.Equal("AppLifecycleState", state["title"]!.GetValue<string>());
        Assert.Equal(
            ["notRunning", "starting", "foreground", "background", "stopping", "failed", "unavailable"],
            state["enum"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());

        var focus = properties["focusRequest"]!;
        Assert.Equal("FocusRequest", focus["title"]!.GetValue<string>());
        Assert.Equal(["object", "null"], focus["type"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        Assert.Equal(["target", "seq"], focus["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
    }
}
