using System.Text.Json.Nodes;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 12.1 (AD-7, AD-16): the page replies to <c>action</c> with <c>actionResult {target}</c> under the action's <c>id</c>
/// (<c>{prefix}-a{cmdId}</c>), and the host logs it as <c>pageActionResult</c>, so a failed smoke navigation names what each OK hit, and posts <c>PageActionAnswered</c> (ticket 11.8), which only <c>--smoke</c> reads.
/// </summary>
public partial class BrowserHostTests
{
    private static string ActionResult(string id, string target) =>
        $$$"""{"v":1,"type":"actionResult","id":"{{{id}}}","payload":{"target":"{{{target}}}"}}""";

    private static SendPageAction SendOk(long cmdId = 21) => new(cmdId, AppId, PageActionKey.Ok, AdoptionPending: false);

    // ── Contract ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("none", PageActionTarget.None)]
    [InlineData("ring", PageActionTarget.Ring)]
    [InlineData("card", PageActionTarget.Card)]
    [InlineData("header", PageActionTarget.Header)]
    [InlineData("field", PageActionTarget.Field)]
    [InlineData("modalAction", PageActionTarget.ModalAction)]
    [InlineData("modalContent", PageActionTarget.ModalContent)]
    [InlineData("tile", PageActionTarget.Tile)]
    [InlineData("screenAction", PageActionTarget.ScreenAction)]
    [InlineData("player", PageActionTarget.Player)]
    [InlineData("prompt", PageActionTarget.Prompt)]
    [InlineData("overlay", PageActionTarget.Overlay)]
    [InlineData("panel", PageActionTarget.Panel)]
    [InlineData("other", PageActionTarget.Other)]
    public void Action_result_envelope_v1_is_parsed_with_its_id(string target, PageActionTarget expected)
    {
        var parsed = PageProtocol.Parse($$"""{ "v": 1, "type": "actionResult", "id": "x-a7", "payload": { "target": "{{target}}", "extra": 1 } }""");

        Assert.Equal(new PageActionResult(expected), parsed.ActionResult);
        Assert.Equal("x-a7", parsed.Id);
        Assert.Null(parsed.Reason);
        Assert.Null(parsed.BackResult);
        Assert.Null(parsed.Hello);
    }

    [Theory]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": null, "payload": { "target": "card" } }""", "id")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": null, "payload": "x" }""", "id")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": { "target": "Card" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": { "target": "card,ring" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": { "target": "Home" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": { "target": 2 } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": { "target": null } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": { "Target": "card" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": {} }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "a", "payload": null }""", "payload")]
    [InlineData("""{ "v": 1, "type": "actionResult", "id": "", "payload": { "target": "card" } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "actionResult", "payload": { "target": "card" } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "ActionResult", "id": "a", "payload": { "target": "card" } }""", "type")]
    public void Bad_action_result_is_rejected_with_a_reason(string json, string reason)
    {
        var parsed = PageProtocol.Parse(json);

        Assert.Null(parsed.ActionResult);
        Assert.Null(parsed.Id);
        Assert.Equal(reason, parsed.Reason);
    }

    [Fact]
    public void Action_result_schema_names_the_closed_list_of_targets()
    {
        var schema = JsonNode.Parse(ContractJson.ExportSchemas()["page-action-result.schema.json"])!;
        var target = schema["properties"]!["target"]!;

        Assert.Equal("PageActionResult", schema["title"]!.GetValue<string>());
        Assert.Equal(["target"], schema["required"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal("PageActionTarget", target["title"]!.GetValue<string>());
        Assert.Equal(
            ["none", "ring", "card", "header", "field", "modalAction", "modalContent", "tile", "screenAction", "player", "prompt", "overlay", "panel", "other"],
            target["enum"]!.AsArray().Select(node => node!.GetValue<string>()));
    }

    // ── Host ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Action_id_is_the_prefix_and_the_command_id()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.SendAction(SendOk(21));
        await h.WaitLog("pageActionDelivered");

        var id = IdOf(Assert.Single(Evaluates(h.Transport)));
        Assert.EndsWith("-a21", id, StringComparison.Ordinal);
        Assert.Equal(32, id.LastIndexOf("-a", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("card")]
    [InlineData("modalAction")]
    public async Task Action_result_with_the_own_id_logs_the_target_and_posts_the_smoke_only_fact(string target)
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendAction(SendOk());
        await h.WaitLog("pageActionDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));

        h.Transport.PushBinding("__msBridge", ActionResult(id, target));
        var result = await h.WaitLog("pageActionResult");

        Assert.Equal(LogLevel.Info, result.Level);
        Assert.Equal("browser", result.Src);
        Assert.Equal(AppId, result.Data!["appId"]);
        Assert.Equal(21L, result.Data["cmdId"]);
        Assert.Equal(target, result.Data["target"]);
        Assert.Equal(3, result.Data.Count);
        await Eventually(() => h.PostedAll.Any(message => message is PageActionAnswered));
        Assert.Equal(new PageActionAnswered(AppId, 21, Enum.Parse<PageActionTarget>(target, ignoreCase: true)), h.PostedAll[^1]);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    // A prefix of an earlier run, because the document survives a MediaStation restart, and ids of other requests.
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef-a21")]
    [InlineData("a21")]
    [InlineData("-a21")]
    [InlineData("OWN-21")]
    [InlineData("OWN-b21")]
    [InlineData("OWN-a")]
    [InlineData("OWN-ax")]
    [InlineData("OWN-a-1")]
    [InlineData("OWN-a+1")]
    [InlineData("OWN-a1.5")]
    [InlineData("OWN-a99999999999999999999")]
    public async Task Action_result_with_a_foreign_or_malformed_id_is_rejected_without_an_entry(string id)
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendAction(SendOk());
        await h.WaitLog("pageActionDelivered");
        var own = IdOf(Assert.Single(Evaluates(h.Transport)));
        var prefix = own[..own.LastIndexOf("-a", StringComparison.Ordinal)];

        h.Transport.PushBinding("__msBridge", ActionResult(id.Replace("OWN", prefix, StringComparison.Ordinal), "card"));
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(AppId, rejected.Data!["appId"]);
        Assert.Equal("id", rejected.Data["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageActionResult");
        Assert.DoesNotContain(h.PostedAll, message => message is PageActionAnswered);
        Assert.Equal(2, h.Posted.Count);
    }

    [Theory]
    [InlineData("""{"v":1,"type":"actionResult","id":null,"payload":{"target":"card"}}""", "id")]
    [InlineData("""{"v":1,"type":"actionResult","id":"x-a21","payload":{"target":"Home"}}""", "payload")]
    [InlineData("""{"v":1,"type":"actionResult","id":"x-a21","payload":null}""", "payload")]
    public async Task Bad_action_result_envelope_is_rejected_with_the_reason_without_an_entry(string payload, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", payload);
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageActionResult");
        Assert.DoesNotContain(h.PostedAll, message => message is PageActionAnswered);
        Assert.Equal(2, h.Posted.Count);
    }

    // The entry carries only the kind: no text of the page reaches the log through `target`.
    [Fact]
    public async Task Action_result_entry_has_only_the_app_the_command_and_the_kind()
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendAction(SendOk(22));
        await h.WaitLog("pageActionDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));

        h.Transport.PushBinding("__msBridge", $$$"""{"v":1,"type":"actionResult","id":"{{{id}}}","payload":{"target":"card","title":"tajny tytuł"}}""");
        var result = await h.WaitLog("pageActionResult");

        Assert.Equal(["appId", "cmdId", "target"], result.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(result.Data.Values, value => value is string text && text.Contains("tajny", StringComparison.Ordinal));
        Assert.Equal(new PageActionAnswered(AppId, 22, PageActionTarget.Card), h.PostedAll[^1]);
        Assert.Equal(22L, result.Data["cmdId"]);
    }
}
