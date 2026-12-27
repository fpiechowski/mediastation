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
    [InlineData("sunshine", "https-idle", 0)]
    [InlineData("sunshine", "https-running", 7)]
    [InlineData("vibepollo", "https-idle", 0)]
    [InlineData("vibepollo", "https-running", 7)]
    public void A_fixture_gives_the_computer_its_current_game_and_its_https_port(string set, string reply, int game)
    {
        // Only Vibepollo has currentgameuuid, also an empty one.
        Assert.Equal(new ServerInfoReply(Uuid, game, 47984, set == "vibepollo"), ServerInfoReply.Parse(FakeMoonlightHost.Fixture(set, reply)));
    }

    [Theory]
    [InlineData("sunshine")]
    [InlineData("vibepollo")]
    public void A_refused_client_gets_no_reply(string set)
    {
        Assert.Null(ServerInfoReply.Parse(FakeMoonlightHost.Fixture(set, "https-refused")));
    }

    [Theory]
    [InlineData("sunshine", "1", 1)]
    [InlineData("vibepollo", "65535", 65535)]
    [InlineData("sunshine", "0", null)]
    [InlineData("vibepollo", "65536", null)]
    [InlineData("sunshine", "-1", null)]
    [InlineData("vibepollo", "https", null)]
    [InlineData("sunshine", "", null)]
    public void Only_a_port_in_range_is_an_https_port(string set, string text, int? port)
    {
        var body = Encoding.UTF8.GetString(FakeMoonlightHost.Fixture(set, "idle"))
            .Replace("<HttpsPort>47984</HttpsPort>", $"<HttpsPort>{text}</HttpsPort>", StringComparison.Ordinal);

        Assert.Equal(port, ServerInfoReply.Parse(Encoding.UTF8.GetBytes(body))!.HttpsPort);
    }

    [Theory]
    [InlineData(7, false, "game")]
    [InlineData(7, true, "game")]
    [InlineData(0, false, "none")]
    [InlineData(0, true, "noneown")]
    public void Over_https_a_zero_is_no_game_or_no_game_of_this_device(int current, bool hidesOtherGames, string kind)
    {
        var game = RunningGame.FromHttpsServerInfo(current, hidesOtherGames);

        Assert.Equal(kind, game.Kind.ToString().ToLowerInvariant());
        Assert.Equal(kind == "game" ? current : null, game.GameId);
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
