using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

// The pinnedGames field of preferences.json (AD-24, AD-29, ticket 3.9). All names and ids are made up.
public class PinnedGamesPreferencesTests
{
    private const string A = "host-00000000-0000-4000-8000-000000000001";
    private const string Id = "game-0000000a";

    private static Preferences Read(JsonObject file) => PreferencesReader.Read(file, hasTechnicalFile: false).Preferences!;

    private static JsonObject Entry(string id = Id, string hostId = A, object? gameId = null, string title = "TEST-GAME-1") => new()
    {
        ["id"] = id,
        ["hostId"] = hostId,
        ["gameId"] = gameId is string text ? JsonValue.Create(text) : JsonValue.Create(gameId is int number ? number : 1),
        ["title"] = title,
    };

    [Fact]
    public void A_pin_writes_the_entry_and_puts_the_id_at_the_end_of_the_tab_and_reads_back()
    {
        var file = new JsonObject { ["order"] = new JsonObject { ["game"] = new JsonArray("moonlight-b") }, ["extra"] = 1 };

        var written = SettingsReducer.Apply(file, new PinnedGamePreference(new PinnedGame(Id, A, 1, "TEST-GAME-1"), ["moonlight-b", "moonlight-c"]));

        Assert.Equal([new PinnedGame(Id, A, 1, "TEST-GAME-1")], Read(written).PinnedGames);
        Assert.Equal(["moonlight-b", "moonlight-c", Id], Read(written).Order[AppCategory.Game]);
        Assert.Equal(1, written["extra"]!.GetValue<int>());
    }

    [Fact]
    public void An_unpin_removes_the_entry_its_fields_and_its_place_and_keeps_the_others()
    {
        var file = SettingsReducer.Apply([], new PinnedGamePreference(new PinnedGame(Id, A, 1, "TEST-GAME-1"), []));
        file = SettingsReducer.Apply(file, new PinnedGamePreference(new PinnedGame("game-0000000b", A, 2, "TEST-GAME-2"), []));
        file = SettingsReducer.Apply(file, new TileTitlePreference(Id, "TEST-NAME"));

        var written = SettingsReducer.Apply(file, new TileRemovedPreference(Id, WithProfile: false));

        var preferences = Read(written);
        Assert.Equal(["game-0000000b"], preferences.PinnedGames.Select(game => game.Id));
        Assert.Equal(["game-0000000b"], preferences.Order[AppCategory.Game]);
        Assert.DoesNotContain(Id, preferences.Tiles.Keys);
        Assert.Empty(preferences.RemovedProfiles);
    }

    // DW-619: a new tile of a tab stands after the pinned games of that tab.
    [Fact]
    public void A_new_website_stands_after_a_pinned_game_of_its_tab()
    {
        var file = SettingsReducer.Apply([], new PinnedGamePreference(new PinnedGame(Id, A, 1, "TEST-GAME-1"), []));
        var site = new OwnWebsitePreference("site-0000abcd", AppCategory.Game, "TEST-SITE", "https://site.example/") { Order = [Id] };

        var written = SettingsReducer.Apply(file, site);

        Assert.Equal([Id, "site-0000abcd"], Read(written).Order[AppCategory.Game]);
    }

    [Theory]
    [InlineData("tile-1", A, 1, "TEST-GAME-1", "id")]
    [InlineData("game-0000000A", A, 1, "TEST-GAME-1", "id")]
    [InlineData(Id, "TEST-PC-1", 1, "TEST-GAME-1", "hostId")]
    [InlineData(Id, A, 0, "TEST-GAME-1", "gameId")]
    [InlineData(Id, A, "1", "TEST-GAME-1", "gameId")]
    [InlineData(Id, A, 1, " ", "title")]
    public void A_bad_entry_is_skipped_with_the_path_of_its_first_bad_field(string id, string hostId, object gameId, string title, string field)
    {
        var file = new JsonObject { ["pinnedGames"] = new JsonArray(Entry(id, hostId, gameId, title), Entry("game-0000000c", A, 3, "TEST-GAME-3")) };

        var read = PreferencesReader.Read(file, hasTechnicalFile: false);

        Assert.Equal([$"$.pinnedGames[0].{field}"], read.Ignored);
        Assert.Equal(["game-0000000c"], read.Preferences!.PinnedGames.Select(game => game.Id));
    }

    [Fact]
    public void A_second_entry_with_the_same_id_or_game_is_bad_and_a_value_of_another_kind_gives_no_games()
    {
        var file = new JsonObject
        {
            ["pinnedGames"] = new JsonArray(Entry(), Entry(gameId: 2), Entry("game-0000000b"), "TEST-TEXT"),
        };

        var read = PreferencesReader.Read(file, hasTechnicalFile: false);

        Assert.Equal(["$.pinnedGames[1].id", "$.pinnedGames[2].gameId", "$.pinnedGames[3]"], read.Ignored);
        Assert.Single(read.Preferences!.PinnedGames);

        var other = PreferencesReader.Read(new JsonObject { ["pinnedGames"] = "TEST-TEXT" }, hasTechnicalFile: false);
        Assert.Equal(["$.pinnedGames"], other.Ignored);
        Assert.Empty(other.Preferences!.PinnedGames);
    }

    [Fact]
    public void Preferences_that_differ_only_in_a_pin_are_not_equal_and_print_no_title()
    {
        var none = Read([]);
        var one = Read(new JsonObject { ["pinnedGames"] = new JsonArray(Entry()) });

        Assert.NotEqual(none, one);
        Assert.Equal(one, Read(new JsonObject { ["pinnedGames"] = new JsonArray(Entry()) }));
        Assert.DoesNotContain("TEST-GAME", one.ToString());
        Assert.DoesNotContain("TEST-GAME", one.PinnedGames[0].ToString());
        Assert.DoesNotContain("TEST-GAME", new PinnedGamePreference(one.PinnedGames[0], []).ToString());
    }
}
