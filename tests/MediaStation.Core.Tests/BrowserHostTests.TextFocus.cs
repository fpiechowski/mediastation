using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.20 (AD-7): fakt <c>textFocus</c> ze strony. Kształt sprawdza <see cref="PageProtocol.Parse"/>, a dobry fakt to wpis <c>pageTextFocus</c> z samym
/// <c>active</c> i <see cref="PageTextFocusReported"/>, bez kończenia czekania po reloadzie.
/// </summary>
public partial class BrowserHostTests
{
    private static string TextFocusEnvelope(string payload, string id = "null") => $$"""{"v":1,"type":"textFocus","id":{{id}},"payload":{{payload}}}""";

    // ── Parse ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void Text_focus_is_parsed(string json, bool active)
    {
        var parsed = PageProtocol.Parse(TextFocusEnvelope($$"""{"active":{{json}}}"""));

        Assert.Equal(new PageTextFocus(active), parsed.TextFocus);
        Assert.Null(parsed.Reason);
        Assert.Null(parsed.Hello);
        Assert.Null(parsed.Screen);
        Assert.Null(parsed.Playback);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"x\"")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"active":null}""")]
    [InlineData("""{"active":"true"}""")]
    [InlineData("""{"active":1}""")]
    [InlineData("""{"Active":true}""")]
    public void Text_focus_payload_that_is_not_the_record_is_rejected(string payload)
    {
        var parsed = PageProtocol.Parse(TextFocusEnvelope(payload));

        Assert.Equal("payload", parsed.Reason);
        Assert.Null(parsed.TextFocus);
    }

    [Fact]
    public void Text_focus_with_an_id_is_rejected_as_id()
    {
        Assert.Equal("id", PageProtocol.Parse(TextFocusEnvelope("""{"active":true}""", "\"7\"")).Reason);
        Assert.Equal("id", PageProtocol.Parse(TextFocusEnvelope("\"x\"", "\"7\"")).Reason);
        Assert.Equal("envelope", PageProtocol.Parse(TextFocusEnvelope("""{"active":true}""", "\"\"")).Reason);
    }

    [Fact]
    public void Extra_field_of_text_focus_is_dropped_by_the_reader()
    {
        var parsed = PageProtocol.Parse(TextFocusEnvelope("""{"active":true,"text":"tajne"}"""));

        Assert.Equal(new PageTextFocus(true), parsed.TextFocus);
        Assert.DoesNotContain("tajne", ContractJson.Serialize(parsed.TextFocus), StringComparison.Ordinal);
    }

    // ── Host ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Good_fact_is_logged_and_reaches_the_orchestrator(bool active)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", TextFocusEnvelope($$"""{"active":{{(active ? "true" : "false")}}}"""));
        var entry = await h.WaitLog("pageTextFocus");
        await h.WaitPosted(3);

        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("browser", entry.Src);
        Assert.Equal(AppId, entry.Data!["appId"]);
        Assert.Equal(active, entry.Data["active"]);
        Assert.Equal(2, entry.Data.Count);
        Assert.Equal(new PageTextFocusReported(AppId, active), h.Posted[2]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    [Fact]
    public async Task Extra_field_reaches_neither_the_event_nor_the_log()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", TextFocusEnvelope("""{"active":true,"text":"tajne"}"""));
        var entry = await h.WaitLog("pageTextFocus");
        await h.WaitPosted(3);

        Assert.Equal(["appId", "active"], entry.Data!.Keys);
        Assert.Equal(new PageTextFocusReported(AppId, true), h.Posted[2]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Data is { } data && data.Values.Any(value => value is string text && text.Contains("tajne", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("{}", "null", "payload")]
    [InlineData("null", "null", "payload")]
    [InlineData("""{"active":"tajne"}""", "null", "payload")]
    [InlineData("""{"active":true}""", "\"7\"", "id")]
    public async Task Bad_text_focus_is_rejected_without_an_event_and_without_its_content_in_the_log(string payload, string id, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", TextFocusEnvelope(payload, id));
        var rejected = await h.WaitLog("pageMessageRejected");
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.Equal(2, rejected.Data.Count);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageTextFocus");
    }

    // AD-7: gotowość sesji kasuje pamięć Orchestratora, więc musi przyjść przed pierwszym faktem nowego dokumentu, bo inaczej by go skasowała.
    [Fact]
    public async Task Session_ready_of_the_new_document_comes_before_its_text_focus()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", HelloEnvelope);
        h.Transport.PushBinding("__msBridge", TextFocusEnvelope("""{"active":true}"""));
        await h.WaitSessionReady(1);
        await h.WaitPosted(3);

        Assert.Equal(new PageSessionReady(AppId), h.PostedWithSessionReady[^2]);
        Assert.Equal(new PageTextFocusReported(AppId, true), h.PostedWithSessionReady[^1]);
    }

    // Fakt może przyjść ze starego dokumentu, więc czekanie kończy dopiero `hello` nowego.
    [Fact]
    public async Task Text_focus_during_the_wait_after_a_reload_does_not_end_it()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", TextFocusEnvelope("""{"active":true}"""));
        await h.WaitLog("pageTextFocus");
        await h.WaitPosted(3);

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 3);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
    }
}
