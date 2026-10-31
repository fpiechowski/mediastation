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

    private static SendPageAction SendUp(long cmdId = 21) => new(cmdId, AppId, PageActionKey.Up);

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

    // ── Wyrażenie i parametry ─────────────────────────────────────────────────

    [Fact]
    public void Deliver_expression_matches_the_fixture_shared_with_the_page_tests()
    {
        var json = PageProtocol.InboundEnvelope(PageProtocol.ActionType, "t-1", new PageAction(PageActionKey.Up));

        Assert.Equal(FixtureExpression(), BrowserHost.DeliverExpression(json));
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
            BrowserHost.DeliverExpression(PageProtocol.InboundEnvelope("action", IdOf(evaluate), new PageAction(PageActionKey.Up))),
            parameters.GetProperty("expression").GetString());

        Assert.Equal(LogLevel.Info, delivered.Level);
        Assert.Equal(AppId, delivered.Data!["appId"]);
        Assert.Equal(21L, delivered.Data["cmdId"]);
        Assert.Equal(PageActionKey.Up, delivered.Data["key"]);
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
            h.Host.SendAction(new SendPageAction(100 + i, AppId, keys[i]));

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
        h.Host.SendAction(new SendPageAction(22, AppId, PageActionKey.Down));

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
}
