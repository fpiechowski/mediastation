using System.Text;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Tests;

/// <summary>The part of a <c>serverinfo</c> reply that MediaStation reads (AD-29), on the fixtures of Sunshine and of Vibepollo (E03-REQ-21).</summary>
public class ServerInfoReplyTests
{
    private const string Uuid = "00000000-0000-4000-8000-000000000001";

    [Theory]
    [InlineData("sunshine", "idle", 0)]
    [InlineData("sunshine", "running", 7)]
    [InlineData("vibepollo", "idle", 0)]
    [InlineData("vibepollo", "running", 0)]
    public void A_fixture_gives_the_computer_and_its_current_game(string set, string reply, int game)
    {
        Assert.Equal(new ServerInfoReply(Uuid, game), ServerInfoReply.Parse(FakeMoonlightHost.Fixture(set, reply)));
    }

    [Theory]
    [InlineData("sunshine")]
    [InlineData("vibepollo")]
    public void A_reply_that_cannot_be_used_is_none(string set)
    {
        var good = Encoding.UTF8.GetString(FakeMoonlightHost.Fixture(set, "idle"));
        byte[][] bad =
        [
            [],
            Encoding.UTF8.GetBytes(good[..(good.Length / 2)]),
            Encoding.UTF8.GetBytes(good.Replace("<root ", "<!DOCTYPE root [<!ENTITY e \"x\">]><root ", StringComparison.Ordinal)),
            Encoding.UTF8.GetBytes(good.Replace("status_code=\"200\"", "status_code=\"503\"", StringComparison.Ordinal)),
            Encoding.UTF8.GetBytes(good.Replace("<root ", "<reply ", StringComparison.Ordinal).Replace("</root>", "</reply>", StringComparison.Ordinal)),
            Encoding.UTF8.GetBytes(good.Replace(Uuid, "", StringComparison.Ordinal)),
            [.. Encoding.UTF8.GetBytes(good), .. Enumerable.Repeat((byte)' ', ServerInfoReply.MaxBytes)],
        ];

        Assert.All(bad, body => Assert.Null(ServerInfoReply.Parse(body)));
    }

    [Theory]
    [InlineData(7, false, "game")]
    [InlineData(0, true, "none")]
    [InlineData(0, false, "unknown")]
    [InlineData(null, true, "unknown")]
    public void A_zero_is_no_game_only_after_a_game_was_once_seen(int? current, bool saw, string kind)
    {
        var game = RunningGame.FromServerInfo(current, saw);

        Assert.Equal(kind, game.Kind.ToString().ToLowerInvariant());
        Assert.Equal(kind == "game" ? current : null, game.GameId);
    }
}
