using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.17 (AD-5, AD-7, AD-10): <c>pause</c> przez transport strony, <c>pauseResult</c> z korelacją po <c>id</c> i gotowość sesji po reconnekcie, reloadzie i adopcji.
/// </summary>
public partial class BrowserHostTests
{
    private static SendPagePause SendPauseCommand(long cmdId = 21, bool adoptionPending = false) => new(cmdId, AppId, adoptionPending);

    private static async Task<LogEntry> WaitPauseDropped(Harness h, long cmdId)
    {
        await Eventually(() => h.Log.Entries.Any(e => e.Msg == "pagePauseDropped" && Equals(e.Data!["cmdId"], cmdId)));
        return h.Log.Entries.First(e => e.Msg == "pagePauseDropped" && Equals(e.Data!["cmdId"], cmdId));
    }

    private static string PauseResult(string id, string paused = "true", string position = "12.5") =>
        $$$"""{"v":1,"type":"pauseResult","id":"{{{id}}}","payload":{"paused":{{{paused}}},"position":{{{position}}}}}""";

    // ── Dostarczenie ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Pause_sends_one_evaluate_with_a_null_payload_and_logs_delivered_without_an_event()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.SendPause(SendPauseCommand());
        var delivered = await h.WaitLog("pagePauseDelivered");

        var evaluate = Assert.Single(Evaluates(h.Transport));
        var envelope = EnvelopeOf(evaluate);
        Assert.Equal(1, envelope.GetProperty("v").GetInt32());
        Assert.Equal("pause", envelope.GetProperty("type").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, envelope.GetProperty("payload").ValueKind);
        Assert.EndsWith("-p21", envelope.GetProperty("id").GetString(), StringComparison.Ordinal);

        Assert.Equal(LogLevel.Info, delivered.Level);
        Assert.Equal(AppId, delivered.Data!["appId"]);
        Assert.Equal(21L, delivered.Data["cmdId"]);
        Assert.Equal(2, delivered.Data.Count);
        Assert.DoesNotContain("Runtime.enable", h.Transport.Methods());
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Pause_id_differs_between_hosts_for_the_same_cmd_id()
    {
        using var first = new Harness();
        using var second = new Harness();
        await Started(first);
        await Started(second);

        first.Host.SendPause(SendPauseCommand());
        second.Host.SendPause(SendPauseCommand());
        await Eventually(() => Evaluates(first.Transport).Length == 1 && Evaluates(second.Transport).Length == 1);

        Assert.NotEqual(IdOf(Evaluates(first.Transport)[0]), IdOf(Evaluates(second.Transport)[0]));
    }

    [Fact]
    public async Task Pause_is_written_before_the_port_returns_and_a_held_reply_does_not_block_it()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = EvaluateMethod;

        h.Host.SendPause(SendPauseCommand());
        Assert.Single(Evaluates(h.Transport));
        await Task.Delay(50, Ct);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pagePauseDelivered" or "pagePauseDropped");

        h.Transport.ReleaseHeld();
        await h.WaitLog("pagePauseDelivered");
    }

    [Fact]
    public async Task Pause_without_a_session_drops_with_the_event()
    {
        using var h = new Harness();

        var exception = Record.Exception(() => h.Host.SendPause(SendPauseCommand()));

        Assert.Null(exception);
        var dropped = await WaitPauseDropped(h, 21);
        Assert.Equal("noSession", DropReason(dropped));
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(AppId, dropped.Data!["appId"]);
        await h.WaitPosted(1);
        Assert.Equal(new PagePauseDropped(AppId, 21, "noSession"), Assert.Single(h.Posted));
    }

    [Fact]
    public async Task Pause_in_a_cdp_outage_drops_with_no_channel_and_nothing_goes_after_reconnect()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        h.Reconnects.Enqueue(second);
        await Started(h);

        var closedAt = await Drop(h, h.Transport);
        h.Host.SendPause(SendPauseCommand());

        Assert.Equal("noChannel", DropReason(await WaitPauseDropped(h, 21)));
        await h.WaitPosted(3);
        Assert.Equal(new PagePauseDropped(AppId, 21, "noChannel"), h.Posted[2]);

        await StepToAttempt(h, closedAt, 250, 1);
        await h.WaitLog("cdpReconnected");
        await Task.Delay(100, Ct);

        Assert.Equal(ReconnectSetup, second.Methods());
    }

    [Fact]
    public async Task Pause_on_a_cdp_error_reply_drops_with_send_failed_and_the_error_stays_out_of_the_log()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.FailMethod = EvaluateMethod;

        h.Host.SendPause(SendPauseCommand());

        var dropped = await WaitPauseDropped(h, 21);
        Assert.Equal("sendFailed", DropReason(dropped));
        Assert.Equal(4, dropped.Data!.Count);
        Assert.Equal("sendFailed", dropped.Data["result"]);
        await h.WaitPosted(3);
        Assert.Equal(new PagePauseDropped(AppId, 21, "sendFailed"), h.Posted[2]);
    }

    [Fact]
    public async Task Unmapped_failure_of_pause_logs_command_failed_without_throwing()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = new FormatException("x");

        var exception = Record.Exception(() => h.Host.SendPause(SendPauseCommand()));

        Assert.Null(exception);
        var failed = await h.WaitLog("browserCommandFailed");
        Assert.Equal(21L, failed.Data!["cmdId"]);
        h.Transport.SendThrows = null;
    }

    [Theory]
    [InlineData("""{"result":{"type":"object","subtype":"null","value":null}}""", "noRuntime")]
    [InlineData("""{"result":{"type":"string","value":"error"}}""", "error")]
    [InlineData("""{"result":{"type":"string","value":"unhandled"}}""", "unhandled")]
    [InlineData("""{"result":{"type":"string","value":"tajna treść strony"}}""", "unexpected")]
    [InlineData("""{"result":{"type":"object","subtype":"error"},"exceptionDetails":{"text":"tajna"}}""", "exception")]
    public async Task Pause_result_other_than_handled_drops_with_that_reason_and_the_event(string reply, string reason)
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.EvaluateResult = reply;

        h.Host.SendPause(SendPauseCommand());

        var dropped = await WaitPauseDropped(h, 21);
        Assert.Equal(reason, DropReason(dropped));
        Assert.DoesNotContain(dropped.Data!.Values, value => value is string text && text.Contains("tajna", StringComparison.Ordinal));
        await h.WaitPosted(3);
        Assert.Equal(new PagePauseDropped(AppId, 21, reason), h.Posted[2]);
    }

    // ── Odpowiedź strony ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("true", "12.5", true, 12.5)]
    [InlineData("false", "0", false, 0d)]
    [InlineData("true", "null", true, null)]
    public async Task Pause_result_with_the_own_id_logs_and_posts_the_answer(string paused, string position, bool expectedPaused, double? expectedPosition)
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendPause(SendPauseCommand());
        await h.WaitLog("pagePauseDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));

        h.Transport.PushBinding("__msBridge", PauseResult(id, paused, position));
        var result = await h.WaitLog("pagePauseResult");
        await h.WaitPosted(3);

        Assert.Equal(LogLevel.Info, result.Level);
        Assert.Equal("browser", result.Src);
        Assert.Equal(AppId, result.Data!["appId"]);
        Assert.Equal(21L, result.Data["cmdId"]);
        Assert.Equal(expectedPaused, result.Data["paused"]);
        Assert.Equal(expectedPosition, result.Data["position"]);
        Assert.Equal(4, result.Data.Count);
        Assert.Equal(new PagePauseAnswered(AppId, 21, expectedPaused, expectedPosition), h.Posted[2]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef-p21")]
    [InlineData("p21")]
    [InlineData("OWN-21")]
    [InlineData("OWN-b21")]
    [InlineData("OWN-p")]
    [InlineData("OWN-px")]
    [InlineData("OWN-p-1")]
    [InlineData("OWN-p1.5")]
    [InlineData("OWN-p99999999999999999999")]
    public async Task Pause_result_with_a_foreign_or_malformed_id_is_rejected_and_not_posted(string id)
    {
        using var h = new Harness();
        await Started(h);
        h.Host.SendPause(SendPauseCommand());
        await h.WaitLog("pagePauseDelivered");
        var own = IdOf(Assert.Single(Evaluates(h.Transport)));
        var prefix = own[..own.LastIndexOf("-p", StringComparison.Ordinal)];

        h.Transport.PushBinding("__msBridge", PauseResult(id.Replace("OWN", prefix, StringComparison.Ordinal)));
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal("id", rejected.Data!["reason"]);
        Assert.DoesNotContain(h.Posted, m => m is PagePauseAnswered);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pagePauseResult");
    }

    [Theory]
    [InlineData("""{"v":1,"type":"pauseResult","id":null,"payload":{"paused":true,"position":1}}""", "id")]
    [InlineData("""{"v":1,"type":"pauseResult","id":"x","payload":{"paused":"tak","position":1}}""", "payload")]
    [InlineData("""{"v":1,"type":"pauseResult","id":"x","payload":{"paused":true}}""", "payload")]
    [InlineData("""{"v":1,"type":"pauseResult","id":"x","payload":{"position":1}}""", "payload")]
    [InlineData("""{"v":1,"type":"pauseResult","id":"x","payload":{"paused":true,"position":"1"}}""", "payload")]
    [InlineData("""{"v":1,"type":"pauseResult","id":"x","payload":{"paused":true,"position":-1}}""", "payload")]
    [InlineData("""{"v":1,"type":"pauseResult","id":"x","payload":{"paused":true,"position":1e999}}""", "payload")]
    [InlineData("""{"v":1,"type":"pauseResult","id":"x","payload":null}""", "payload")]
    public async Task Bad_pause_result_envelope_is_rejected_with_the_reason_and_not_posted(string payload, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", payload);
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.DoesNotContain(h.Posted, m => m is PagePauseAnswered);
    }

    [Fact]
    public void Pause_result_envelope_v1_is_parsed_with_its_id()
    {
        var parsed = PageProtocol.Parse("""{ "v": 1, "type": "pauseResult", "id": "x-p7", "payload": { "paused": true, "position": 3.5, "extra": 1 } }""");

        Assert.Equal(new PagePauseResult(true, 3.5), parsed.PauseResult);
        Assert.Equal("x-p7", parsed.Id);
        Assert.Null(parsed.BackResult);
        Assert.Null(parsed.Reason);
    }

    // `pauseResult` może przyjść ze starego dokumentu, więc czekania nie kończy, a gotowości nie ma.
    [Fact]
    public async Task Document_pause_result_during_the_wait_does_not_end_it_and_gives_no_ready_session()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        h.Host.SendPause(SendPauseCommand());
        await h.WaitLog("pagePauseDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", PauseResult(id));
        await h.WaitLog("pagePauseResult");
        await h.WaitPosted(3);

        await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 3);
        Assert.Equal(0, h.SessionReadyCount);
    }

    // ── Gotowość sesji ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task Document_same_after_reconnect_reports_a_ready_session_with_any_trigger(string trigger)
    {
        using var h = new Harness();
        h.Reconnects.Enqueue(new FakeTransport { FrameTreeResult = """{"frameTree":{"frame":{"id":"main","loaderId":"L1","url":"https://www.netflix.com/watch/1"}}}""" });
        await StartOnDocument(h);
        Assert.Equal(0, h.SessionReadyCount);

        await Reconnect(h, h.Transport, trigger);
        await h.WaitSessionReady(1);

        Assert.Equal(new PageSessionReady(AppId), h.PostedWithSessionReady[^1]);
        var ready = await h.WaitLog("pageSessionReady");
        Assert.Equal(LogLevel.Info, ready.Level);
        Assert.Equal(AppId, ready.Data!["appId"]);
        await Task.Delay(100, Ct);
        Assert.Equal(1, h.SessionReadyCount);
    }

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task Document_replaced_reports_a_ready_session_only_after_the_hello_of_the_new_document(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        await ReconnectAndReload(h, h.Transport, next, trigger);
        await h.WaitLog("pageReloaded");
        await Task.Delay(100, Ct);
        Assert.Equal(0, h.SessionReadyCount);

        await NavigateAndSettle(next, "L3");
        next.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);

        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("pageHello") < messages.IndexOf("pageSessionReady"));
        await Task.Delay(100, Ct);
        Assert.Equal(1, h.SessionReadyCount);
    }

    [Fact]
    public async Task Document_replaced_without_hello_gives_no_ready_session_and_cdp_lost_as_before()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);
        Assert.Equal(0, h.SessionReadyCount);
    }

    [Fact]
    public async Task Document_page_version_rejection_during_the_wait_gives_no_ready_session()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", HelloV2);
        await h.WaitPosted(3);
        await Task.Delay(100, Ct);

        Assert.Equal(0, h.SessionReadyCount);
    }

    [Fact]
    public async Task Start_without_a_hello_reports_no_ready_session()
    {
        using var h = new Harness();
        await Started(h);
        await Task.Delay(100, Ct);

        Assert.Equal(0, h.SessionReadyCount);
    }

    // Home wysłało `pause` do starego dokumentu tuż przed zatwierdzeniem nowego, więc bez tego nowy gra w `Background`.
    [Fact]
    public async Task Hello_of_an_ordinary_navigation_reports_a_ready_session_each_time()
    {
        using var h = new Harness();
        await StartOnDocument(h);

        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);

        await NavigateAndSettle(h.Transport, "L3");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(2);

        Assert.Equal(new PageSessionReady(AppId), h.PostedWithSessionReady[^1]);
        Assert.Equal(2, h.Log.Entries.Count(e => e.Msg == "pageHello"));
        Assert.Equal(2, h.Log.Entries.Count(e => e.Msg == "pageSessionReady"));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageReloaded");
    }

    [Fact]
    public async Task Successful_adoption_reports_a_ready_session_after_the_window()
    {
        using var h = new Harness();
        h.AddOrphan();

        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitSessionReady(1);

        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
    }

    [Fact]
    public async Task Failed_adoption_reports_no_ready_session()
    {
        using var h = new Harness();
        h.AddOrphan(commandLine: Harness.BrowserLine(null));

        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitLog("probeExisting");

        Assert.Equal(0, h.SessionReadyCount);
        Assert.Contains(h.Posted, m => m is CdpLost);
    }

    // ── Cała droga na prawdziwym Orchestratorze ───────────────────────────────

    [Fact]
    public async Task Adoption_on_the_orchestrator_pauses_after_the_ready_session_and_hides_after_the_answer()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        using var h = new Harness();
        h.AddOrphan();
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitSessionReady(1);

        var adopted = orchestrator.Handle(h.PostedWithSessionReady[0]);
        Assert.DoesNotContain(adopted.Commands, c => c is MuteProcessTree or MinimizeWindow or SendPagePause);

        var ready = orchestrator.Handle(h.PostedWithSessionReady[1]);
        h.Host.SendPause(Assert.IsType<SendPagePause>(Assert.Single(ready.Commands.OfType<SendPagePause>())));
        await h.WaitLog("pagePauseDelivered");

        // Pierwsze `evaluate` to pytanie adopcji (story 7.32), drugie to `pause`.
        var evaluates = Evaluates(h.Transport);
        Assert.Equal(2, evaluates.Length);
        var id = IdOf(evaluates[1]);

        h.Transport.PushBinding("__msBridge", PauseResult(id));
        await h.WaitLog("pagePauseResult");
        await Eventually(() => h.Posted.Any(m => m is PagePauseAnswered));

        var rest = orchestrator.Handle(h.Posted.OfType<PagePauseAnswered>().Single());
        Assert.Contains(rest.Commands, c => c is MuteProcessTree { RootPid: Harness.OrphanPid });
        Assert.Contains(rest.Commands, c => c is MinimizeWindow m && m.Hwnd == Harness.OrphanHwnd);
    }
}
