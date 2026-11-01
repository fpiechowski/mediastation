using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.15 (AD-7): fakt <c>playback</c> ze strony. Kształt sprawdza <see cref="PageProtocol.Parse"/>, a dobry fakt to wpis
/// <c>pagePlayback</c> i <see cref="PagePlaybackReported"/>, także z <c>duration</c> równym 0, bez kończenia czekania po reloadzie.
/// </summary>
public partial class BrowserHostTests
{
    private const string FilmPayload = """{"state":"playing","position":12.5,"duration":5400.25,"title":"Tytuł filmu","kind":"film","videoId":"80100","seriesId":null,"season":null,"episode":null,"lastInSeason":null}""";

    private const string EpisodePayload = """{"state":"paused","position":61,"duration":1800,"title":"Tytuł serialu","kind":"episode","videoId":"80202","seriesId":"80200","season":2,"episode":3,"lastInSeason":false}""";

    private static readonly PagePlayback Film = new(PagePlaybackState.Playing, 12.5, 5400.25, "Tytuł filmu", PagePlaybackKind.Film, "80100", null, null, null, null);

    private static readonly PagePlayback Episode = new(PagePlaybackState.Paused, 61, 1800, "Tytuł serialu", PagePlaybackKind.Episode, "80202", "80200", 2, 3, false);

    private static string PlaybackEnvelope(string payload, string id = "null") => $$"""{"v":1,"type":"playback","id":{{id}},"payload":{{payload}}}""";

    /// <summary>Dobry film z jednym polem zamienionym na surowy JSON.</summary>
    private static string FilmWith(string field, string json) => System.Text.RegularExpressions.Regex.Replace(
        FilmPayload,
        $$"""("{{field}}":)("[^"]*"|[^,}]*)""",
        match => match.Groups[1].Value + json);

    private static string FilmWithout(string field) => System.Text.RegularExpressions.Regex.Replace(
        FilmPayload,
        $$"""("{{field}}":("[^"]*"|[^,}]*),?)""",
        string.Empty).Replace(",}", "}", StringComparison.Ordinal);

    // ── Parse ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Playback_of_a_film_is_parsed()
    {
        var parsed = PageProtocol.Parse(PlaybackEnvelope(FilmPayload));

        Assert.Equal(Film, parsed.Playback);
        Assert.Null(parsed.Reason);
        Assert.Null(parsed.Hello);
        Assert.Null(parsed.Screen);
    }

    [Fact]
    public void Playback_of_an_episode_is_parsed()
    {
        Assert.Equal(Episode, PageProtocol.Parse(PlaybackEnvelope(EpisodePayload)).Playback);
    }

    [Theory]
    [InlineData("playing", PagePlaybackState.Playing)]
    [InlineData("paused", PagePlaybackState.Paused)]
    [InlineData("ended", PagePlaybackState.Ended)]
    [InlineData("error", PagePlaybackState.Error)]
    public void Playback_states_are_parsed(string state, PagePlaybackState expected)
    {
        Assert.Equal(expected, PageProtocol.Parse(PlaybackEnvelope(FilmWith("state", $"\"{state}\""))).Playback!.State);
    }

    // Bramka `duration` należy do RatingPolicy, więc host niczego tu nie ocenia.
    [Theory]
    [InlineData("0", 0d)]
    [InlineData("-1", -1d)]
    public void Playback_with_a_zero_or_negative_duration_passes(string json, double expected)
    {
        Assert.Equal(expected, PageProtocol.Parse(PlaybackEnvelope(FilmWith("duration", json))).Playback!.Duration);
    }

    [Fact]
    public void Playback_with_a_null_title_passes()
    {
        Assert.Null(PageProtocol.Parse(PlaybackEnvelope(FilmWith("title", "null"))).Playback!.Title);
    }

    [Fact]
    public void Playback_ignores_extra_fields()
    {
        Assert.Equal(Film, PageProtocol.Parse(PlaybackEnvelope(FilmPayload.Replace("{", """{"x":1,""", StringComparison.Ordinal))).Playback);
    }

    public static TheoryData<string> PlaybackFields =>
    [
        "state", "position", "duration", "title", "kind", "videoId", "seriesId", "season", "episode", "lastInSeason",
    ];

    [Theory]
    [MemberData(nameof(PlaybackFields))]
    public void Playback_without_any_field_is_rejected_as_payload(string field)
    {
        Assert.Equal("payload", PageProtocol.Parse(PlaybackEnvelope(FilmWithout(field))).Reason);
    }

    [Theory]
    [InlineData("state", "null")]
    [InlineData("state", "\"Playing\"")]
    [InlineData("state", "\"PLAYING\"")]
    [InlineData("state", "\"stopped\"")]
    [InlineData("state", "\"playing,paused\"")]
    [InlineData("state", "1")]
    [InlineData("position", "null")]
    [InlineData("position", "\"1\"")]
    [InlineData("position", "\"NaN\"")]
    [InlineData("position", "-0.5")]
    [InlineData("position", "1e999")]
    [InlineData("position", "-1e999")]
    [InlineData("duration", "null")]
    [InlineData("duration", "\"1\"")]
    [InlineData("duration", "\"Infinity\"")]
    [InlineData("duration", "1e999")]
    [InlineData("duration", "-1e999")]
    [InlineData("title", "\"\"")]
    [InlineData("title", "\"   \"")]
    [InlineData("title", "5")]
    [InlineData("kind", "null")]
    [InlineData("kind", "\"Film\"")]
    [InlineData("kind", "\"movie\"")]
    [InlineData("kind", "0")]
    [InlineData("videoId", "null")]
    [InlineData("videoId", "\"\"")]
    [InlineData("videoId", "\"  \"")]
    [InlineData("videoId", "80100")]
    [InlineData("seriesId", "\"\"")]
    [InlineData("seriesId", "\" \"")]
    [InlineData("seriesId", "80100")]
    [InlineData("season", "0")]
    [InlineData("season", "-1")]
    [InlineData("season", "1.5")]
    [InlineData("season", "\"1\"")]
    [InlineData("season", "1e10")]
    [InlineData("episode", "0")]
    [InlineData("episode", "-1")]
    [InlineData("episode", "2.5")]
    [InlineData("episode", "\"1\"")]
    [InlineData("lastInSeason", "1")]
    [InlineData("lastInSeason", "\"true\"")]
    public void Playback_with_a_bad_value_is_rejected_as_payload(string field, string json)
    {
        var parsed = PageProtocol.Parse(PlaybackEnvelope(FilmWith(field, json)));

        Assert.Equal("payload", parsed.Reason);
        Assert.Null(parsed.Playback);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"playing\"")]
    [InlineData("{}")]
    public void Playback_payload_that_is_not_the_record_is_rejected(string payload)
    {
        Assert.Equal("payload", PageProtocol.Parse(PlaybackEnvelope(payload)).Reason);
    }

    [Fact]
    public void Playback_with_an_id_is_rejected_as_id()
    {
        Assert.Equal("id", PageProtocol.Parse(PlaybackEnvelope(FilmPayload, "\"7\"")).Reason);
        Assert.Equal("id", PageProtocol.Parse(PlaybackEnvelope("\"x\"", "\"7\"")).Reason);
        Assert.Equal("envelope", PageProtocol.Parse(PlaybackEnvelope(FilmPayload, "\"\"")).Reason);
    }

    // ── Host ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Good_film_is_logged_and_reaches_the_orchestrator()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", PlaybackEnvelope(FilmPayload));
        var entry = await h.WaitLog("pagePlayback");
        await h.WaitPosted(3);

        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("browser", entry.Src);
        Assert.Equal(AppId, entry.Data!["appId"]);
        Assert.Equal("playing", entry.Data["state"]);
        Assert.Equal(12.5, entry.Data["position"]);
        Assert.Equal(5400.25, entry.Data["duration"]);
        Assert.Equal("Tytuł filmu", entry.Data["title"]);
        Assert.Equal("film", entry.Data["kind"]);
        Assert.Equal("80100", entry.Data["videoId"]);
        Assert.Null(entry.Data["seriesId"]);
        Assert.Null(entry.Data["season"]);
        Assert.Null(entry.Data["episode"]);
        Assert.Null(entry.Data["lastInSeason"]);
        Assert.Equal(11, entry.Data.Count);
        Assert.Equal(new PagePlaybackReported(AppId, Film), h.Posted[2]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    [Fact]
    public async Task Good_episode_is_logged_with_its_place_in_the_series()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", PlaybackEnvelope(EpisodePayload));
        var entry = await h.WaitLog("pagePlayback");
        await h.WaitPosted(3);

        Assert.Equal("paused", entry.Data!["state"]);
        Assert.Equal("episode", entry.Data["kind"]);
        Assert.Equal("80200", entry.Data["seriesId"]);
        Assert.Equal(2, entry.Data["season"]);
        Assert.Equal(3, entry.Data["episode"]);
        Assert.Equal(false, entry.Data["lastInSeason"]);
        Assert.Equal(new PagePlaybackReported(AppId, Episode), h.Posted[2]);
    }

    [Fact]
    public async Task Fact_with_a_zero_duration_reaches_the_orchestrator()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", PlaybackEnvelope(FilmWith("duration", "0")));
        await h.WaitPosted(3);

        Assert.Equal(Film with { Duration = 0 }, Assert.IsType<PagePlaybackReported>(h.Posted[2]).Playback);
    }

    [Theory]
    [InlineData("""{"state":"playing"}""", "null", "payload")]
    [InlineData(FilmPayload, "\"7\"", "id")]
    public async Task Bad_fact_is_rejected_without_an_event_and_without_its_content_in_the_log(string payload, string id, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", PlaybackEnvelope(payload, id));
        var rejected = await h.WaitLog("pageMessageRejected");
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.Equal(2, rejected.Data.Count);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pagePlayback");
    }

    [Theory]
    [InlineData("season", "0")]
    [InlineData("position", "-1")]
    [InlineData("duration", "1e999")]
    [InlineData("title", "\"  \"")]
    public async Task Bad_value_in_a_fact_gives_no_event(string field, string json)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", PlaybackEnvelope(FilmWith(field, json)));
        var rejected = await h.WaitLog("pageMessageRejected");
        await LoopIsAlive(h);

        Assert.Equal("payload", rejected.Data!["reason"]);
        Assert.Equal(2, h.Posted.Count);
    }

    // Fakt może przyjść ze starego dokumentu, więc czekanie kończy dopiero `hello` nowego.
    [Fact]
    public async Task Fact_during_the_wait_after_a_reload_does_not_end_it()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", PlaybackEnvelope(FilmPayload));
        await h.WaitLog("pagePlayback");
        await h.WaitPosted(3);

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 3);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
    }
}
