using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.6 (AD-1, AD-7): transport host → strona. Dokładne parametry <c>Runtime.evaluate</c>, wyrażenie zgodne z
/// fixture'em czytanym też przez testy TS, kolejność wysłania, odrzucenia z powodem i brak bufora po przerwie CDP.
/// </summary>
public partial class BrowserHostTests
{
    private const string EvaluateMethod = "Runtime.evaluate";

    private static string FixtureExpression() =>
        File.ReadAllText(Path.Combine(RepoRoot(), "tools", "fixtures", "page-deliver-expression.txt")).Trim();

    private static SendPageAction SendUp(long cmdId = 21, bool adoptionPending = false) => new(cmdId, AppId, PageActionKey.Up, Repeat: false, adoptionPending);

    /// <summary>Start doprowadzony do gotowej sesji: okno i <see cref="CommandCompleted"/>.</summary>
    private static async Task Started(Harness h)
    {
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
    }

    private static JsonElement[] Evaluates(FakeTransport transport) =>
        transport.Sent.Where(m => m.GetProperty("method").GetString() == EvaluateMethod).ToArray();

    /// <summary>Koperta z wyrażenia: literał stringu JS między <c>json:</c> a <c>,result:null</c>.</summary>
    private static JsonElement EnvelopeOf(JsonElement evaluate)
    {
        var expression = evaluate.GetProperty("params").GetProperty("expression").GetString()!;
        const string head = "(()=>{const d={json:";
        Assert.StartsWith(head, expression, StringComparison.Ordinal);
        var literal = expression[head.Length..expression.IndexOf(",result:null", StringComparison.Ordinal)];
        using var document = JsonDocument.Parse(JsonSerializer.Deserialize<string>(literal)!);
        return document.RootElement.Clone();
    }

    private static string KeyOf(JsonElement evaluate) =>
        EnvelopeOf(evaluate).GetProperty("payload").GetProperty("key").GetString()!;

    private static string IdOf(JsonElement evaluate) => EnvelopeOf(evaluate).GetProperty("id").GetString()!;

    private static async Task<LogEntry> WaitDropped(Harness h, long cmdId)
    {
        await Eventually(() => h.Log.Entries.Any(e => e.Msg == "pageActionDropped" && Equals(e.Data!["cmdId"], cmdId)));
        return h.Log.Entries.First(e => e.Msg == "pageActionDropped" && Equals(e.Data!["cmdId"], cmdId));
    }

    private static string? DropReason(LogEntry entry) => entry.Data!["reason"] as string;

    private static SendPageBack SendBackCommand(long cmdId = 21, bool adoptionPending = false) => new(cmdId, AppId, adoptionPending);

    private static async Task<LogEntry> WaitBackDropped(Harness h, long cmdId)
    {
        await Eventually(() => h.Log.Entries.Any(e => e.Msg == "pageBackDropped" && Equals(e.Data!["cmdId"], cmdId)));
        return h.Log.Entries.First(e => e.Msg == "pageBackDropped" && Equals(e.Data!["cmdId"], cmdId));
    }

    private static string BackResult(string id, bool handled) =>
        $$$"""{"v":1,"type":"backResult","id":"{{{id}}}","payload":{"handled":{{{(handled ? "true" : "false")}}}}}""";

    // ── Wyrażenie i parametry ─────────────────────────────────────────────────

    [Fact]
    public void Deliver_expression_matches_the_fixture_shared_with_the_page_tests()
    {
        var json = PageProtocol.InboundEnvelope(PageProtocol.ActionType, "t-1", new PageAction(PageActionKey.Up, Repeat: false));

        Assert.Equal(FixtureExpression(), BrowserHost.DeliverExpression(json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_phase_of_the_key_reaches_the_page_and_the_log(bool repeat)
    {
        using var h = new Harness();
        await Started(h);

        h.Host.SendAction(new SendPageAction(21, AppId, PageActionKey.Right, repeat, AdoptionPending: false));
        var delivered = await h.WaitLog("pageActionDelivered");

        var envelope = EnvelopeOf(Assert.Single(Evaluates(h.Transport)));
        Assert.Equal("right", envelope.GetProperty("payload").GetProperty("key").GetString());
        Assert.Equal(repeat, envelope.GetProperty("payload").GetProperty("repeat").GetBoolean());
        Assert.Equal(repeat, delivered.Data!["repeat"]);
    }
    [Fact]
    public async Task Healthy_session_sends_one_evaluate_with_exact_params_and_logs_delivered()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.SendAction(SendUp());
        var delivered = await h.WaitLog("pageActionDelivered");

        var evaluate = Assert.Single(Evaluates(h.Transport));
        var parameters = evaluate.GetProperty("params");
        Assert.Equal(
            ["expression", "returnByValue", "silent"],
            parameters.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.True(parameters.GetProperty("returnByValue").GetBoolean());
        Assert.True(parameters.GetProperty("silent").GetBoolean());

        var envelope = EnvelopeOf(evaluate);
        Assert.Equal(1, envelope.GetProperty("v").GetInt32());
        Assert.Equal("action", envelope.GetProperty("type").GetString());
        Assert.Equal("up", envelope.GetProperty("payload").GetProperty("key").GetString());
        Assert.Equal(
            BrowserHost.DeliverExpression(PageProtocol.InboundEnvelope("action", IdOf(evaluate), new PageAction(PageActionKey.Up, Repeat: false))),
            parameters.GetProperty("expression").GetString());

        Assert.Equal(LogLevel.Info, delivered.Level);
        Assert.Equal(AppId, delivered.Data!["appId"]);
        Assert.Equal(21L, delivered.Data["cmdId"]);
        Assert.Equal(PageActionKey.Up, delivered.Data["key"]);
        Assert.Equal(false, delivered.Data["repeat"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageActionDropped");
        Assert.DoesNotContain("Runtime.enable", h.Transport.Methods());
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Id_differs_between_hosts_and_between_actions_of_one_host()
    {
        using var first = new Harness();
        using var second = new Harness();
        await Started(first);
        await Started(second);

        first.Host.SendAction(SendUp(21));
        first.Host.SendAction(SendUp(22));
        second.Host.SendAction(SendUp(21));
        await Eventually(() => Evaluates(first.Transport).Length == 2 && Evaluates(second.Transport).Length == 1);

        var ids = Evaluates(first.Transport).Concat(Evaluates(second.Transport)).Select(IdOf).ToArray();
        Assert.Equal(3, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.All(ids, id => Assert.True(id.Length > "-1".Length + 16, id));
        Assert.NotEqual(ids[0][..ids[0].LastIndexOf('-')], ids[2][..ids[2].LastIndexOf('-')]);
    }

    // ── Kolejność i brak czekania ─────────────────────────────────────────────

    [Fact]
    public async Task Each_evaluate_is_written_before_the_port_returns_in_command_order()
    {
        using var h = new Harness();
        await Started(h);
        var keys = Enumerable.Range(0, 200).Select(i => (PageActionKey)(i % 5)).ToArray();

        for (var i = 0; i < keys.Length; i++)
        {
            h.Host.SendAction(new SendPageAction(100 + i, AppId, keys[i], Repeat: false, AdoptionPending: false));

            // Wysyłka startuje na wątku wołającego: po powrocie wiadomość już jest w transporcie.
            Assert.Equal(i + 1, Evaluates(h.Transport).Length);
        }

        Assert.Equal(
            keys.Select(key => JsonNamingPolicy.CamelCase.ConvertName(key.ToString())),
            Evaluates(h.Transport).Select(KeyOf));
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageActionDelivered") == keys.Length);
    }

    [Fact]
    public async Task Held_reply_does_not_block_the_port_and_the_next_action_still_goes()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = EvaluateMethod;

        h.Host.SendAction(SendUp(21));
        h.Host.SendAction(new SendPageAction(22, AppId, PageActionKey.Down, Repeat: false, AdoptionPending: false));

        Assert.Equal(["up", "down"], Evaluates(h.Transport).Select(KeyOf));
        await Task.Delay(50, Ct);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageActionDelivered" or "pageActionDropped");

        h.Transport.ReleaseHeld();
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageActionDelivered") == 2);
    }

    // ── Odrzucenia ────────────────────────────────────────────────────────────

    [Fact]
    public async Task No_session_drops_without_throwing()
    {
        using var h = new Harness();

        var exception = Record.Exception(() => h.Host.SendAction(SendUp()));

        Assert.Null(exception);
        Assert.Equal("noSession", DropReason(await WaitDropped(h, 21)));
        Assert.Empty(h.Posted);
    }

    [Fact]
    public async Task Stopped_session_drops_and_sends_nothing()
    {
        using var h = new Harness();
        await Started(h);
        h.Process.IgnoreClose = true;
        h.Process.IgnoreKill = true;

        h.Host.Stop(new StopApp(8, AppId));
        // Stop wyrejestrowuje sesję przed zamknięciem kanału.
        await Eventually(() => h.Transport.Disposed);
        h.Host.SendAction(SendUp());

        Assert.Equal("noSession", DropReason(await WaitDropped(h, 21)));
        Assert.Empty(Evaluates(h.Transport));
        h.Process.Exit(0);
    }

    [Fact]
    public async Task Cdp_outage_drops_with_no_channel_and_nothing_goes_after_reconnect()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        h.Reconnects.Enqueue(second);
        await Started(h);

        var closedAt = await Drop(h, h.Transport);
        h.Host.SendAction(SendUp());
        var dropped = await WaitDropped(h, 21);

        Assert.Equal("noChannel", DropReason(dropped));
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Empty(Evaluates(h.Transport));

        await StepToAttempt(h, closedAt, 250, 1);
        await h.WaitLog("cdpReconnected");
        await Task.Delay(100, Ct);

        Assert.Equal(ReconnectSetup, second.Methods());
        Assert.DoesNotContain(h.Posted, m => m is CdpLost or CommandFailed);
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task After_reconnect_action_goes_on_the_new_channel_with_a_new_id()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        h.Reconnects.Enqueue(second);
        await Started(h);
        h.Host.SendAction(SendUp(21));
        await h.WaitLog("pageActionDelivered");
        var firstId = IdOf(Assert.Single(Evaluates(h.Transport)));

        await Reconnect(h, h.Transport);
        h.Host.SendAction(SendUp(22));
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageActionDelivered") == 2);

        Assert.Single(Evaluates(h.Transport));
        Assert.NotEqual(firstId, IdOf(Assert.Single(Evaluates(second))));
    }

    [Fact]
    public async Task Channel_closing_with_the_reply_outstanding_drops_with_send_failed_and_does_not_retry()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        h.Reconnects.Enqueue(second);
        await Started(h);
        h.Transport.HoldMethod = EvaluateMethod;
        h.Host.SendAction(SendUp());
        Assert.Single(Evaluates(h.Transport));

        var closedAt = await Drop(h, h.Transport);

        Assert.Equal("sendFailed", DropReason(await WaitDropped(h, 21)));
        await StepToAttempt(h, closedAt, 250, 1);
        await h.WaitLog("cdpReconnected");
        await Task.Delay(100, Ct);
        Assert.Empty(Evaluates(second));
    }

    [Fact]
    public async Task Cdp_error_reply_drops_with_send_failed()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.FailMethod = EvaluateMethod;

        h.Host.SendAction(SendUp());

        var dropped = await WaitDropped(h, 21);
        Assert.Equal("sendFailed", DropReason(dropped));
        Assert.DoesNotContain(dropped.Data!.Values, value => value is string text && text.Contains("nope", StringComparison.Ordinal));
        Assert.Single(Evaluates(h.Transport));
    }

    [Fact]
    public async Task Socket_failure_on_send_drops_with_send_failed_without_throwing()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = new ObjectDisposedException("socket");

        var exception = Record.Exception(() => h.Host.SendAction(SendUp()));

        Assert.Null(exception);
        Assert.Equal("sendFailed", DropReason(await WaitDropped(h, 21)));
        h.Transport.SendThrows = null;
    }

    [Fact]
    public async Task Send_cancelled_by_stop_or_renew_drops_with_send_failed()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = new OperationCanceledException();

        var exception = Record.Exception(() => h.Host.SendAction(SendUp()));

        Assert.Null(exception);
        Assert.Equal("sendFailed", DropReason(await WaitDropped(h, 21)));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "browserCommandFailed");
        h.Transport.SendThrows = null;
    }

    [Fact]
    public async Task Unmapped_send_failure_logs_command_failed_with_the_action_without_throwing()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = new FormatException("x");

        var exception = Record.Exception(() => h.Host.SendAction(SendUp()));

        Assert.Null(exception);
        var failed = await h.WaitLog("browserCommandFailed");
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal(21L, failed.Data!["cmdId"]);
        Assert.Equal(AppId, failed.Data["appId"]);
        Assert.Equal(PageActionKey.Up, failed.Data["key"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageActionDropped");
        h.Transport.SendThrows = null;
    }

    [Fact]
    public async Task Null_value_means_no_runtime_and_does_not_reload()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.EvaluateResult = """{"result":{"type":"object","subtype":"null","value":null}}""";

        h.Host.SendAction(SendUp());

        Assert.Equal("noRuntime", DropReason(await WaitDropped(h, 21)));
        Assert.DoesNotContain("Page.reload", h.Transport.Methods());
    }

    [Theory]
    [InlineData("unhandled")]
    [InlineData("duplicate")]
    [InlineData("invalid")]
    [InlineData("version")]
    [InlineData("error")]
    public async Task Other_page_results_drop_with_that_result(string value)
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.EvaluateResult = "{\"result\":{\"type\":\"string\",\"value\":\"" + value + "\"}}";

        h.Host.SendAction(SendUp());

        Assert.Equal(value, DropReason(await WaitDropped(h, 21)));
    }

    // Wartość spoza zbioru może nieść treść strony: do logu idzie tylko `unexpected`.
    [Theory]
    [InlineData("""{"result":{"type":"string","value":"tajna treść strony"}}""")]
    [InlineData("""{"result":{"type":"number","value":7}}""")]
    [InlineData("""{"result":{"type":"undefined"}}""")]
    [InlineData("""{"result":"handled"}""")]
    [InlineData("{}")]
    public async Task Value_outside_the_known_set_drops_as_unexpected_without_page_content(string reply)
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.EvaluateResult = reply;

        h.Host.SendAction(SendUp());

        var dropped = await WaitDropped(h, 21);
        Assert.Equal("unexpected", DropReason(dropped));
        Assert.DoesNotContain(dropped.Data!.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Exception_details_drop_as_exception_without_page_content()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.EvaluateResult = """{"result":{"type":"object","subtype":"error"},"exceptionDetails":{"text":"tajna treść strony"}}""";

        h.Host.SendAction(SendUp());

        var dropped = await WaitDropped(h, 21);
        Assert.Equal("exception", DropReason(dropped));
        Assert.DoesNotContain(dropped.Data!.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
    }

    // ── Back ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Back_sends_one_evaluate_with_exact_params_a_null_payload_and_logs_delivered()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.SendBack(SendBackCommand());
        var delivered = await h.WaitLog("pageBackDelivered");

        var evaluate = Assert.Single(Evaluates(h.Transport));
        var parameters = evaluate.GetProperty("params");
        Assert.Equal(
            ["expression", "returnByValue", "silent"],
            parameters.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.True(parameters.GetProperty("returnByValue").GetBoolean());
        Assert.True(parameters.GetProperty("silent").GetBoolean());

        var envelope = EnvelopeOf(evaluate);
        Assert.Equal(1, envelope.GetProperty("v").GetInt32());
        Assert.Equal("back", envelope.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, envelope.GetProperty("payload").ValueKind);
        Assert.EndsWith("-b21", envelope.GetProperty("id").GetString(), StringComparison.Ordinal);

        Assert.Equal(LogLevel.Info, delivered.Level);
        Assert.Equal(AppId, delivered.Data!["appId"]);
        Assert.Equal(21L, delivered.Data["cmdId"]);
        Assert.Equal(2, delivered.Data.Count);
        Assert.DoesNotContain("Runtime.enable", h.Transport.Methods());
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Back_id_differs_between_hosts_for_the_same_cmd_id()
    {
        using var first = new Harness();
        using var second = new Harness();
        await Started(first);
        await Started(second);

        first.Host.SendBack(SendBackCommand());
        second.Host.SendBack(SendBackCommand());
        await Eventually(() => Evaluates(first.Transport).Length == 1 && Evaluates(second.Transport).Length == 1);

        var a = IdOf(Evaluates(first.Transport)[0]);
        var b = IdOf(Evaluates(second.Transport)[0]);
        Assert.NotEqual(a, b);
        Assert.True(a.Length > "-b21".Length + 16, a);
    }

    [Fact]
    public async Task Back_is_written_before_the_port_returns_and_a_held_reply_does_not_block_it()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = EvaluateMethod;

        h.Host.SendBack(SendBackCommand(21));
        Assert.Single(Evaluates(h.Transport));
        h.Host.SendBack(SendBackCommand(22));
        Assert.Equal(2, Evaluates(h.Transport).Length);
        await Task.Delay(50, Ct);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageBackDelivered" or "pageBackDropped");

        h.Transport.ReleaseHeld();
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageBackDelivered") == 2);
    }

    [Fact]
    public async Task Back_without_a_session_drops_without_throwing_or_an_event()
    {
        using var h = new Harness();

        var exception = Record.Exception(() => h.Host.SendBack(SendBackCommand()));

        Assert.Null(exception);
        var dropped = await WaitBackDropped(h, 21);
        Assert.Equal("noSession", DropReason(dropped));
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(AppId, dropped.Data!["appId"]);
        Assert.Empty(h.Posted);
    }

    [Fact]
    public async Task Back_in_a_cdp_outage_drops_with_no_channel_and_nothing_goes_after_reconnect()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        h.Reconnects.Enqueue(second);
        await Started(h);

        var closedAt = await Drop(h, h.Transport);
        h.Host.SendBack(SendBackCommand());

        Assert.Equal("noChannel", DropReason(await WaitBackDropped(h, 21)));
        Assert.Empty(Evaluates(h.Transport));

        await StepToAttempt(h, closedAt, 250, 1);
        await h.WaitLog("cdpReconnected");
        await Task.Delay(100, Ct);

        Assert.Equal(ReconnectSetup, second.Methods());
        Assert.DoesNotContain(h.Posted, m => m is PageBackAnswered);
    }

    [Fact]
    public async Task Back_on_a_cdp_error_reply_drops_with_send_failed_without_an_event()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.FailMethod = EvaluateMethod;

        h.Host.SendBack(SendBackCommand());

        Assert.Equal("sendFailed", DropReason(await WaitBackDropped(h, 21)));
        Assert.Single(Evaluates(h.Transport));
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Unmapped_failure_of_back_logs_command_failed_without_throwing()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = new FormatException("x");

        var exception = Record.Exception(() => h.Host.SendBack(SendBackCommand()));

        Assert.Null(exception);
        var failed = await h.WaitLog("browserCommandFailed");
        Assert.Equal(21L, failed.Data!["cmdId"]);
        Assert.Equal(AppId, failed.Data["appId"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageBackDropped");
        h.Transport.SendThrows = null;
    }

    [Theory]
    [InlineData("""{"result":{"type":"object","subtype":"null","value":null}}""", "noRuntime")]
    [InlineData("""{"result":{"type":"string","value":"error"}}""", "error")]
    [InlineData("""{"result":{"type":"string","value":"unhandled"}}""", "unhandled")]
    [InlineData("""{"result":{"type":"string","value":"tajna treść strony"}}""", "unexpected")]
    [InlineData("""{"result":{"type":"object","subtype":"error"},"exceptionDetails":{"text":"tajna"}}""", "exception")]
    public async Task Back_result_other_than_handled_drops_with_that_reason_without_an_event(string reply, string reason)
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.EvaluateResult = reply;

        h.Host.SendBack(SendBackCommand());

        var dropped = await WaitBackDropped(h, 21);
        Assert.Equal(reason, DropReason(dropped));
        Assert.DoesNotContain(dropped.Data!.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
        Assert.DoesNotContain(h.Posted, m => m is PageBackAnswered);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Back_result_with_the_own_id_logs_and_posts_the_answer_without_page_answered(bool handled)
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendBack(SendBackCommand());
        await h.WaitLog("pageBackDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));

        h.Transport.PushBinding("__msBridge", BackResult(id, handled));
        var result = await h.WaitLog("pageBackResult");
        await h.WaitPosted(3);

        Assert.Equal(LogLevel.Info, result.Level);
        Assert.Equal("browser", result.Src);
        Assert.Equal(AppId, result.Data!["appId"]);
        Assert.Equal(21L, result.Data["cmdId"]);
        Assert.Equal(handled, result.Data["handled"]);
        Assert.Equal(3, result.Data.Count);
        Assert.Equal(new PageBackAnswered(AppId, 21, handled), h.Posted[2]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    // Prefiks poprzedniego uruchomienia, bo dokument przeżywa restart MediaStation; reszta to id, które nic nie koreluje.
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef-b21")]
    [InlineData("b21")]
    [InlineData("-b21")]
    [InlineData("OWN-21")]
    [InlineData("OWN-b")]
    [InlineData("OWN-bx")]
    [InlineData("OWN-b-1")]
    [InlineData("OWN-b+1")]
    [InlineData("OWN-b1.5")]
    [InlineData("OWN-b99999999999999999999")]
    public async Task Back_result_with_a_foreign_or_malformed_id_is_rejected_and_not_posted(string id)
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendBack(SendBackCommand());
        await h.WaitLog("pageBackDelivered");
        var own = IdOf(Assert.Single(Evaluates(h.Transport)));
        var prefix = own[..own.LastIndexOf("-b", StringComparison.Ordinal)];

        h.Transport.PushBinding("__msBridge", BackResult(id.Replace("OWN", prefix, StringComparison.Ordinal), true));
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(AppId, rejected.Data!["appId"]);
        Assert.Equal("id", rejected.Data["reason"]);
        Assert.DoesNotContain(h.Posted, m => m is PageBackAnswered);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageBackResult");
    }

    [Theory]
    [InlineData("""{"v":1,"type":"backResult","id":null,"payload":{"handled":true}}""", "id")]
    [InlineData("""{"v":1,"type":"backResult","id":"x","payload":{"handled":"tak"}}""", "payload")]
    [InlineData("""{"v":1,"type":"backResult","id":"x","payload":null}""", "payload")]
    public async Task Bad_back_result_envelope_is_rejected_with_the_reason_and_not_posted(string payload, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", payload);
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.Equal(2, h.Posted.Count);
    }

    // ── Story 7.19: `prepareClose` ────────────────────────────────────────────

    private static SendPagePrepareClose SendPrepareCloseCommand(long cmdId = 21, bool appFailed = false, bool adoptionPending = false) =>
        new(cmdId, AppId, appFailed, adoptionPending);

    /// <summary>A close from <c>Failed</c> expects no live page session, so its drop is <c>info</c>; otherwise it is a warning (AD-14).</summary>
    private static LogLevel DropLevel(bool appFailed) => appFailed ? LogLevel.Info : LogLevel.Warn;

    private static async Task<LogEntry> WaitPrepareCloseDropped(Harness h, long cmdId)
    {
        await Eventually(() => h.Log.Entries.Any(e => e.Msg == "pagePrepareCloseDropped" && Equals(e.Data!["cmdId"], cmdId)));
        return h.Log.Entries.First(e => e.Msg == "pagePrepareCloseDropped" && Equals(e.Data!["cmdId"], cmdId));
    }

    private static string CloseReady(string id) => $$$"""{"v":1,"type":"closeReady","id":"{{{id}}}","payload":null}""";

    [Fact]
    public async Task Prepare_close_sends_one_evaluate_with_a_null_payload_and_logs_delivered_without_an_event()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.SendPrepareClose(SendPrepareCloseCommand());
        var delivered = await h.WaitLog("pagePrepareCloseDelivered");

        var envelope = EnvelopeOf(Assert.Single(Evaluates(h.Transport)));
        Assert.Equal(1, envelope.GetProperty("v").GetInt32());
        Assert.Equal("prepareClose", envelope.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, envelope.GetProperty("payload").ValueKind);
        Assert.EndsWith("-c21", envelope.GetProperty("id").GetString(), StringComparison.Ordinal);
        Assert.Equal(LogLevel.Info, delivered.Level);
        Assert.Equal(AppId, delivered.Data!["appId"]);
        Assert.Equal(21L, delivered.Data["cmdId"]);
        Assert.Equal(2, delivered.Data.Count);
        Assert.DoesNotContain("Runtime.enable", h.Transport.Methods());
        Assert.Equal(StartSetup.Length + 1, h.Transport.Methods().Count());
        Assert.Equal(2, h.Posted.Count);
    }

    /// <summary>Host nie ma własnego terminu: strona bez odpowiedzi nie daje mu powodu ani do Eventu, ani do zamknięcia (AD-14).</summary>
    [Fact]
    public async Task Prepare_close_has_no_deadline_in_the_host_and_a_held_reply_blocks_neither_the_port_nor_the_process()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = EvaluateMethod;

        h.Host.SendPrepareClose(SendPrepareCloseCommand());
        Assert.Single(Evaluates(h.Transport));
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        Assert.Equal(2, h.Posted.Count);
        Assert.False(h.Process.HasExited);
        Assert.Equal(0, h.Process.KillCalls);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pagePrepareCloseDelivered" or "pagePrepareCloseDropped");

        h.Transport.ReleaseHeld();
        await h.WaitLog("pagePrepareCloseDelivered");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Prepare_close_without_a_session_drops_with_the_event(bool appFailed)
    {
        using var h = new Harness();

        var exception = Record.Exception(() => h.Host.SendPrepareClose(SendPrepareCloseCommand(appFailed: appFailed)));

        Assert.Null(exception);
        var dropped = await WaitPrepareCloseDropped(h, 21);
        Assert.Equal("noSession", DropReason(dropped));
        Assert.Equal(DropLevel(appFailed), dropped.Level);
        Assert.Equal(4, dropped.Data!.Count);
        Assert.Equal("noSession", dropped.Data["result"]);
        await h.WaitPosted(1);
        Assert.Equal(new PagePrepareCloseDropped(AppId, 21, "noSession"), Assert.Single(h.Posted));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Prepare_close_in_a_cdp_outage_drops_with_no_channel(bool appFailed)
    {
        using var h = new Harness();
        h.Reconnects.Enqueue(new FakeTransport());
        await Started(h);
        await Drop(h, h.Transport);

        h.Host.SendPrepareClose(SendPrepareCloseCommand(appFailed: appFailed));

        var dropped = await WaitPrepareCloseDropped(h, 21);
        Assert.Equal("noChannel", DropReason(dropped));
        Assert.Equal(DropLevel(appFailed), dropped.Level);
        await h.WaitPosted(3);
        Assert.Equal(new PagePrepareCloseDropped(AppId, 21, "noChannel"), h.Posted[2]);
    }

    [Fact]
    public async Task Prepare_close_on_a_cdp_error_reply_drops_with_send_failed_and_the_error_stays_out_of_the_log()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.FailMethod = EvaluateMethod;

        h.Host.SendPrepareClose(SendPrepareCloseCommand());

        var dropped = await WaitPrepareCloseDropped(h, 21);
        Assert.Equal("sendFailed", DropReason(dropped));
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(4, dropped.Data!.Count);
        Assert.Equal("sendFailed", dropped.Data["result"]);
        await h.WaitPosted(3);
        Assert.Equal(new PagePrepareCloseDropped(AppId, 21, "sendFailed"), h.Posted[2]);
    }

    [Theory]
    [InlineData("""{"result":{"type":"object","subtype":"null","value":null}}""", "noRuntime", false)]
    [InlineData("""{"result":{"type":"string","value":"error"}}""", "error", false)]
    [InlineData("""{"result":{"type":"string","value":"unhandled"}}""", "unhandled", false)]
    [InlineData("""{"result":{"type":"string","value":"tajna treść strony"}}""", "unexpected", false)]
    [InlineData("""{"result":{"type":"object","subtype":"error"},"exceptionDetails":{"text":"tajna"}}""", "exception", false)]
    [InlineData("""{"result":{"type":"string","value":"version"}}""", "version", false)]
    [InlineData("""{"result":{"type":"string","value":"version"}}""", "version", true)]
    [InlineData("""{"result":{"type":"object","subtype":"null","value":null}}""", "noRuntime", true)]
    public async Task Prepare_close_result_other_than_handled_drops_with_that_reason_and_the_event(string reply, string reason, bool appFailed)
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.EvaluateResult = reply;

        h.Host.SendPrepareClose(SendPrepareCloseCommand(appFailed: appFailed));

        var dropped = await WaitPrepareCloseDropped(h, 21);
        Assert.Equal(reason, DropReason(dropped));
        Assert.Equal(DropLevel(appFailed), dropped.Level);
        Assert.DoesNotContain(dropped.Data!.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
        await h.WaitPosted(3);
        Assert.Equal(new PagePrepareCloseDropped(AppId, 21, reason), h.Posted[2]);
    }

    [Fact]
    public async Task Unmapped_failure_of_prepare_close_logs_command_failed_without_throwing()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = new FormatException("x");

        var exception = Record.Exception(() => h.Host.SendPrepareClose(SendPrepareCloseCommand()));

        Assert.Null(exception);
        var failed = await h.WaitLog("browserCommandFailed");
        Assert.Equal(21L, failed.Data!["cmdId"]);
        h.Transport.SendThrows = null;
    }

    /// <summary>Zawieszona strona: stop po terminie zamyka sesję, a wiszące dostarczenie kończy się zdarzeniem, które Orchestrator oceni jako <c>staleAnswer</c>.</summary>
    [Fact]
    public async Task Stop_of_a_hung_page_ends_the_held_delivery_with_send_failed_after_the_stop_started()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = EvaluateMethod;
        h.Host.SendPrepareClose(SendPrepareCloseCommand());
        Assert.Single(Evaluates(h.Transport));

        h.Host.Stop(new StopApp(20, AppId));

        Assert.Equal("sendFailed", DropReason(await WaitPrepareCloseDropped(h, 21)));
        await Eventually(() => h.Posted.Contains(new PagePrepareCloseDropped(AppId, 21, "sendFailed")));
    }

    /// <summary>Nowy dokument: <c>hello</c> i <c>screen</c>, a <c>closeReady</c> z <c>id</c> żądania poprzedniego dokumentu idzie za nimi i dochodzi do Orchestratora.</summary>
    [Fact]
    public async Task Close_ready_from_the_new_document_logs_and_posts_the_answer_after_its_hello_and_screen()
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendPrepareClose(SendPrepareCloseCommand());
        await h.WaitLog("pagePrepareCloseDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));

        h.Transport.PushBinding("__msBridge", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"1","webdriver":false}}""");
        h.Transport.PushBinding("__msBridge", """{"v":1,"type":"screen","id":null,"payload":{"name":"browse","root":true}}""");
        h.Transport.PushBinding("__msBridge", CloseReady(id));
        var ready = await h.WaitLog("pageCloseReady");
        await h.WaitPosted(3);

        Assert.Equal(LogLevel.Info, ready.Level);
        Assert.Equal("browser", ready.Src);
        Assert.Equal(AppId, ready.Data!["appId"]);
        Assert.Equal(21L, ready.Data["cmdId"]);
        Assert.Equal(2, ready.Data.Count);
        Assert.Equal(new PageCloseReady(AppId, 21), h.Posted[2]);
        Assert.Equal(
            ["pagePrepareCloseDelivered", "pageHello", "pageScreen", "pageCloseReady"],
            h.Log.Entries.Select(e => e.Msg).Where(msg => msg is "pagePrepareCloseDelivered" or "pageHello" or "pageScreen" or "pageCloseReady"));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef-c21")]
    [InlineData("c21")]
    [InlineData("OWN-21")]
    [InlineData("OWN-p21")]
    [InlineData("OWN-c")]
    [InlineData("OWN-cx")]
    [InlineData("OWN-c-1")]
    [InlineData("OWN-c1.5")]
    [InlineData("OWN-c99999999999999999999")]
    public async Task Close_ready_with_a_foreign_or_malformed_id_is_rejected_and_not_posted(string id)
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendPrepareClose(SendPrepareCloseCommand());
        await h.WaitLog("pagePrepareCloseDelivered");
        var own = IdOf(Assert.Single(Evaluates(h.Transport)));
        var prefix = own[..own.LastIndexOf("-c", StringComparison.Ordinal)];

        h.Transport.PushBinding("__msBridge", CloseReady(id.Replace("OWN", prefix, StringComparison.Ordinal)));
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal("id", rejected.Data!["reason"]);
        Assert.DoesNotContain(h.Posted, m => m is PageCloseReady);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageCloseReady");
    }

    [Theory]
    [InlineData("""{"v":1,"type":"closeReady","id":null,"payload":null}""", "id")]
    [InlineData("""{"v":1,"type":"closeReady","id":"x-c21","payload":{}}""", "payload")]
    [InlineData("""{"v":1,"type":"closeReady","id":"x-c21","payload":true}""", "payload")]
    [InlineData("""{"v":1,"type":"closeReady","id":"x-c21","payload":"tak"}""", "payload")]
    public async Task Bad_close_ready_envelope_is_rejected_with_the_reason_and_not_posted(string payload, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", payload);
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.DoesNotContain(h.Posted, m => m is PageCloseReady);
    }

    [Fact]
    public void Close_ready_envelope_v1_is_parsed_with_its_id()
    {
        var parsed = PageProtocol.Parse("""{ "v": 1, "type": "closeReady", "id": "x-c7", "payload": null }""");

        Assert.True(parsed.CloseReady);
        Assert.Equal("x-c7", parsed.Id);
        Assert.Null(parsed.Reason);
        Assert.Null(parsed.Hello);
    }

    // `closeReady` nie kończy czekania po reloadzie, jak `backResult`: kończy je tylko `hello`.
    [Fact]
    public async Task Document_close_ready_during_the_wait_does_not_end_it_and_gives_no_ready_session()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        h.Host.SendPrepareClose(SendPrepareCloseCommand());
        await h.WaitLog("pagePrepareCloseDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", CloseReady(id));
        await h.WaitLog("pageCloseReady");
        await h.WaitPosted(3);

        await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 3);
        Assert.Equal(0, h.SessionReadyCount);
    }

    // ── Ticket 12.12: adoptionPending ─────────────────────────────────────────

    /// <summary>
    /// Arranges a delivery that ends in <paramref name="result"/>: no start (<c>noSession</c>), a CDP outage (<c>noChannel</c>), a CDP error
    /// reply (<c>sendFailed</c>) or the page's reply to <c>Runtime.evaluate</c>. Returns the number of host facts posted before the delivery.
    /// </summary>
    private static async Task<int> ArrangeDelivery(Harness h, string result)
    {
        if (result == "noSession")
        {
            return 0;
        }

        if (result == "noChannel")
        {
            h.Reconnects.Enqueue(new FakeTransport());
            await Started(h);
            await Drop(h, h.Transport);
            return h.Posted.Count;
        }

        await Started(h);
        if (result == "sendFailed")
        {
            h.Transport.FailMethod = EvaluateMethod;
        }
        else
        {
            h.Transport.EvaluateResult = result switch
            {
                "noRuntime" => EvaluateNull,
                "exception" => """{"result":{"type":"object","subtype":"error"},"exceptionDetails":{"text":"tajna"}}""",
                "unexpected" => EvaluateString("tajna"),
                _ => EvaluateString(result),
            };
        }

        return h.Posted.Count;
    }

    /// <summary>
    /// With <c>adoptionPending</c> a key that does not reach the page is <c>info</c> with <c>reason: adoptionPending</c>, while an answer of a
    /// live page keeps its warning and its reason; without the flag every drop is a warning as before (AD-14).
    /// </summary>
    [Theory]
    [InlineData("noSession", true, "Info", "adoptionPending")]
    [InlineData("noChannel", true, "Info", "adoptionPending")]
    [InlineData("noRuntime", true, "Info", "adoptionPending")]
    [InlineData("sendFailed", true, "Info", "adoptionPending")]
    [InlineData("version", true, "Warn", "version")]
    [InlineData("error", true, "Warn", "error")]
    [InlineData("exception", true, "Warn", "exception")]
    [InlineData("unexpected", true, "Warn", "unexpected")]
    [InlineData("unhandled", true, "Warn", "unhandled")]
    [InlineData("invalid", true, "Warn", "invalid")]
    [InlineData("duplicate", true, "Warn", "duplicate")]
    [InlineData("noSession", false, "Warn", "noSession")]
    [InlineData("noChannel", false, "Warn", "noChannel")]
    [InlineData("noRuntime", false, "Warn", "noRuntime")]
    [InlineData("sendFailed", false, "Warn", "sendFailed")]
    public async Task Action_drop_with_adoption_pending_is_info_only_when_the_page_was_not_reached(string result, bool adoptionPending, string level, string reason)
    {
        using var h = new Harness();
        var posted = await ArrangeDelivery(h, result);

        h.Host.SendAction(SendUp(adoptionPending: adoptionPending));
        var dropped = await WaitDropped(h, 21);

        Assert.Equal(level, dropped.Level.ToString());
        Assert.Equal(reason, DropReason(dropped));
        Assert.Equal(AppId, dropped.Data!["appId"]);
        Assert.Equal(PageActionKey.Up, (PageActionKey)dropped.Data["key"]!);
        Assert.Equal(6, dropped.Data.Count);
        Assert.Equal(result, dropped.Data["result"]);
        Assert.DoesNotContain(dropped.Data.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
        await Task.Delay(50, Ct);
        Assert.Equal(posted, h.Posted.Count);
    }

    /// <summary>
    /// DW-189: with <c>adoptionPending</c> a <c>pause</c> that does not reach the page is <c>info</c> with <c>reason: adoptionPending</c> in the
    /// entry and the Event, while an answer of a live page keeps its warning and reason; without the flag every drop is a warning as before.
    /// </summary>
    [Theory]
    [InlineData("noSession", true, "Info", "adoptionPending")]
    [InlineData("noChannel", true, "Info", "adoptionPending")]
    [InlineData("noRuntime", true, "Info", "adoptionPending")]
    [InlineData("sendFailed", true, "Info", "adoptionPending")]
    [InlineData("version", true, "Warn", "version")]
    [InlineData("error", true, "Warn", "error")]
    [InlineData("exception", true, "Warn", "exception")]
    [InlineData("unexpected", true, "Warn", "unexpected")]
    [InlineData("unhandled", true, "Warn", "unhandled")]
    [InlineData("noSession", false, "Warn", "noSession")]
    [InlineData("noChannel", false, "Warn", "noChannel")]
    [InlineData("noRuntime", false, "Warn", "noRuntime")]
    [InlineData("sendFailed", false, "Warn", "sendFailed")]
    public async Task Pause_drop_with_adoption_pending_is_info_only_when_the_page_was_not_reached(string result, bool adoptionPending, string level, string reason)
    {
        using var h = new Harness();
        await ArrangeDelivery(h, result);

        h.Host.SendPause(SendPauseCommand(adoptionPending: adoptionPending));
        var dropped = await WaitPauseDropped(h, 21);
        await Eventually(() => h.Posted.OfType<PagePauseDropped>().Any());

        Assert.Equal(level, dropped.Level.ToString());
        Assert.Equal(reason, DropReason(dropped));
        Assert.Equal(4, dropped.Data!.Count);
        Assert.Equal(result, dropped.Data["result"]);
        Assert.DoesNotContain(dropped.Data.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
        Assert.Equal(new PagePauseDropped(AppId, 21, reason), Assert.Single(h.Posted.OfType<PagePauseDropped>()));
    }

    /// <summary>
    /// DW-189: with <c>adoptionPending</c> a <c>back</c> that does not reach the page is <c>info</c> with <c>reason: adoptionPending</c>, while an
    /// answer of a live page keeps its warning and reason; without the flag every drop is a warning as before. Back posts no Event.
    /// </summary>
    [Theory]
    [InlineData("noSession", true, "Info", "adoptionPending")]
    [InlineData("noChannel", true, "Info", "adoptionPending")]
    [InlineData("noRuntime", true, "Info", "adoptionPending")]
    [InlineData("sendFailed", true, "Info", "adoptionPending")]
    [InlineData("version", true, "Warn", "version")]
    [InlineData("error", true, "Warn", "error")]
    [InlineData("exception", true, "Warn", "exception")]
    [InlineData("unexpected", true, "Warn", "unexpected")]
    [InlineData("unhandled", true, "Warn", "unhandled")]
    [InlineData("noSession", false, "Warn", "noSession")]
    [InlineData("noChannel", false, "Warn", "noChannel")]
    [InlineData("noRuntime", false, "Warn", "noRuntime")]
    [InlineData("sendFailed", false, "Warn", "sendFailed")]
    public async Task Back_drop_with_adoption_pending_is_info_only_when_the_page_was_not_reached(string result, bool adoptionPending, string level, string reason)
    {
        using var h = new Harness();
        var posted = await ArrangeDelivery(h, result);

        h.Host.SendBack(SendBackCommand(adoptionPending: adoptionPending));
        var dropped = await WaitBackDropped(h, 21);

        Assert.Equal(level, dropped.Level.ToString());
        Assert.Equal(reason, DropReason(dropped));
        Assert.Equal(4, dropped.Data!.Count);
        Assert.Equal(result, dropped.Data["result"]);
        Assert.DoesNotContain(dropped.Data.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
        await Task.Delay(50, Ct);
        Assert.Equal(posted, h.Posted.Count);
    }

    /// <summary>
    /// With <c>adoptionPending</c> a <c>prepareClose</c> that does not reach the page is <c>info</c> with <c>reason: adoptionPending</c> in the entry
    /// and the Event; an answer of a live page keeps its warning and reason; <c>appFailed</c> wins and keeps the reason of 12.7 (AD-14).
    /// </summary>
    [Theory]
    [InlineData("noSession", false, true, "Info", "adoptionPending")]
    [InlineData("noChannel", false, true, "Info", "adoptionPending")]
    [InlineData("noRuntime", false, true, "Info", "adoptionPending")]
    [InlineData("sendFailed", false, true, "Info", "adoptionPending")]
    [InlineData("version", false, true, "Warn", "version")]
    [InlineData("error", false, true, "Warn", "error")]
    [InlineData("exception", false, true, "Warn", "exception")]
    [InlineData("unexpected", false, true, "Warn", "unexpected")]
    [InlineData("unhandled", false, true, "Warn", "unhandled")]
    [InlineData("invalid", false, true, "Warn", "invalid")]
    [InlineData("duplicate", false, true, "Warn", "duplicate")]
    [InlineData("noSession", false, false, "Warn", "noSession")]
    [InlineData("noChannel", false, false, "Warn", "noChannel")]
    [InlineData("noRuntime", false, false, "Warn", "noRuntime")]
    [InlineData("sendFailed", false, false, "Warn", "sendFailed")]
    [InlineData("noChannel", true, false, "Info", "noChannel")]
    [InlineData("noChannel", true, true, "Info", "noChannel")]
    [InlineData("version", true, true, "Info", "version")]
    public async Task Prepare_close_drop_with_adoption_pending_is_info_only_when_the_page_was_not_reached(
        string result, bool appFailed, bool adoptionPending, string level, string reason)
    {
        using var h = new Harness();
        await ArrangeDelivery(h, result);

        h.Host.SendPrepareClose(SendPrepareCloseCommand(appFailed: appFailed, adoptionPending: adoptionPending));
        var dropped = await WaitPrepareCloseDropped(h, 21);
        await Eventually(() => h.Posted.OfType<PagePrepareCloseDropped>().Any());

        Assert.Equal(level, dropped.Level.ToString());
        Assert.Equal(reason, DropReason(dropped));
        Assert.Equal(4, dropped.Data!.Count);
        Assert.Equal(result, dropped.Data["result"]);
        Assert.DoesNotContain(dropped.Data.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
        Assert.Equal(new PagePrepareCloseDropped(AppId, 21, reason), Assert.Single(h.Posted.OfType<PagePrepareCloseDropped>()));
    }
}
