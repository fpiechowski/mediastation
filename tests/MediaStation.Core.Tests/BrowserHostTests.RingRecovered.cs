using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 13.13 (AD-7, DW-154): the <c>ringRecovered</c> fact from the page. <see cref="PageProtocol.Parse"/> checks the shape; a good fact is one <c>pageRingRecovered</c>
/// entry on <c>info</c> with <c>appId</c> and <c>during</c>, no Event and no end of the wait after a reload.
/// </summary>
public partial class BrowserHostTests
{
    private static string RingRecoveredEnvelope(string payload, string id = "null") => $$"""{"v":1,"type":"ringRecovered","id":{{id}},"payload":{{payload}}}""";

    // ── Parse ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("action", PageRingRecoveredDuring.Action)]
    [InlineData("tick", PageRingRecoveredDuring.Tick)]
    public void Ring_recovered_is_parsed(string during, PageRingRecoveredDuring expected)
    {
        var parsed = PageProtocol.Parse(RingRecoveredEnvelope($$"""{"during":"{{during}}"}"""));

        Assert.Equal(new PageRingRecovered(expected), parsed.RingRecovered);
        Assert.Null(parsed.Reason);
        Assert.Null(parsed.TextFocus);
        Assert.Null(parsed.Screen);
        Assert.Null(parsed.Hello);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"x\"")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"during":null}""")]
    [InlineData("""{"during":"Tick"}""")]
    [InlineData("""{"during":"ACTION"}""")]
    [InlineData("""{"during":"other"}""")]
    [InlineData("""{"during":""}""")]
    [InlineData("""{"during":1}""")]
    [InlineData("""{"During":"tick"}""")]
    public void Ring_recovered_payload_that_is_not_the_record_is_rejected(string payload)
    {
        var parsed = PageProtocol.Parse(RingRecoveredEnvelope(payload));

        Assert.Equal("payload", parsed.Reason);
        Assert.Null(parsed.RingRecovered);
    }

    [Fact]
    public void Ring_recovered_with_an_id_is_rejected_as_id()
    {
        Assert.Equal("id", PageProtocol.Parse(RingRecoveredEnvelope("""{"during":"tick"}""", "\"7\"")).Reason);
        Assert.Equal("id", PageProtocol.Parse(RingRecoveredEnvelope("\"x\"", "\"7\"")).Reason);
        Assert.Equal("envelope", PageProtocol.Parse(RingRecoveredEnvelope("""{"during":"tick"}""", "\"\"")).Reason);
    }

    [Fact]
    public void Extra_field_of_ring_recovered_is_dropped_by_the_reader()
    {
        var parsed = PageProtocol.Parse(RingRecoveredEnvelope("""{"during":"tick","href":"/title/1"}"""));

        Assert.Equal(new PageRingRecovered(PageRingRecoveredDuring.Tick), parsed.RingRecovered);
        Assert.DoesNotContain("/title/1", ContractJson.Serialize(parsed.RingRecovered), StringComparison.Ordinal);
    }

    // ── Host ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("action")]
    [InlineData("tick")]
    public async Task Good_fact_is_logged_on_info_without_an_event(string during)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", RingRecoveredEnvelope($$"""{"during":"{{during}}"}"""));
        var entry = await h.WaitLog("pageRingRecovered");
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("browser", entry.Src);
        Assert.Equal(AppId, entry.Data!["appId"]);
        Assert.Equal(during, entry.Data["during"]);
        Assert.Equal(2, entry.Data.Count);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    [Fact]
    public async Task Extra_field_reaches_neither_an_event_nor_the_log()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", RingRecoveredEnvelope("""{"during":"tick","href":"/title/tajne"}"""));
        var entry = await h.WaitLog("pageRingRecovered");
        await LoopIsAlive(h);

        Assert.Equal(["appId", "during"], entry.Data!.Keys);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Data is { } data && data.Values.Any(value => value is string text && text.Contains("tajne", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("{}", "null", "payload")]
    [InlineData("null", "null", "payload")]
    [InlineData("""{"during":null}""", "null", "payload")]
    [InlineData("""{"during":"Tick"}""", "null", "payload")]
    [InlineData("""{"during":"other"}""", "null", "payload")]
    [InlineData("""{"during":"tick"}""", "\"7\"", "id")]
    public async Task Bad_ring_recovered_is_rejected_without_a_fact_entry(string payload, string id, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", RingRecoveredEnvelope(payload, id));
        var rejected = await h.WaitLog("pageMessageRejected");
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.Equal(2, rejected.Data.Count);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageRingRecovered");
    }

    // The fact may come from an old document, so only the `hello` of the new one ends the wait.
    [Fact]
    public async Task Ring_recovered_during_the_wait_after_a_reload_does_not_end_it()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", RingRecoveredEnvelope("""{"during":"action"}"""));
        await h.WaitLog("pageRingRecovered");

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
    }
}
