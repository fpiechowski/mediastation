using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Tests;

/// <summary>The rules of a list of games (AD-29). All titles are made up.</summary>
public class MoonlightGameListTests
{
    [Theory]
    [InlineData("\u200bTEST-GAME-1", "TEST-GAME-1")]
    [InlineData("  TEST\u00ad-GAME-2 \u200e ", "TEST-GAME-2")]
    [InlineData("\u0001TEST\u2028-GAME\u2029-3\u0009", "TEST-GAME-3")]
    [InlineData("TEST GAME 4", "TEST GAME 4")]
    [InlineData("\u200b\u200b", "")]
    public void The_title_loses_the_invisible_characters_and_the_spaces_at_the_ends(string raw, string clean) =>
        Assert.Equal(clean, MoonlightGameList.CleanTitle(raw));

    [Fact]
    public void The_false_entry_of_Vibepollo_says_that_the_list_is_denied_and_is_not_a_game()
    {
        var (games, denied) = MoonlightGameList.Accept([new(114514, "TEST-DENIED"), new(3, "TEST-GAME-3")]);

        Assert.True(denied);
        Assert.Equal([new MoonlightGame(3, "TEST-GAME-3")], games);
    }

    [Fact]
    public void A_second_entry_of_one_id_is_dropped_and_the_order_stays()
    {
        var (games, denied) = MoonlightGameList.Accept([new(2, "TEST-GAME-2"), new(1, "TEST-GAME-1"), new(2, "TEST-GAME-9")]);

        Assert.False(denied);
        Assert.Equal([new MoonlightGame(2, "TEST-GAME-2"), new MoonlightGame(1, "TEST-GAME-1")], games);
    }

    [Fact]
    public void A_game_hides_its_title_in_ToString() =>
        Assert.DoesNotContain("TEST-GAME", new MoonlightGame(1, "TEST-GAME-1", true, "cover.png").ToString());
}
