using System.Text.Json;
using System.Text.RegularExpressions;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.32 (AD-10, DW-72): po adopcji host pyta stronę kopertą <c>probe</c>. Wynik z listy AD-7 daje
/// <see cref="PageSessionReady"/>, <c>noRuntime</c> jeden <c>Page.reload</c> z <c>trigger: adoption</c> i gotowość dopiero z
/// <c>hello</c>, a spóźniony <c>null</c> i brak dowodu gotowość bez reloadu. Pytanie biegnie poza zadaniem sondy.
/// Nazwy zaczynają się od <c>AdoptionProbe_</c>, żeby dało się uruchomić sam ten plik.
/// </summary>
public partial class BrowserHostTests
{
    /// <summary>Odpowiedź <c>Runtime.evaluate</c> dokumentu bez PageRuntime: wyrażenie zwraca <c>d.result</c>, czyli <c>null</c>.</summary>
    private const string EvaluateNull = """{"result":{"type":"object","subtype":"null","value":null}}""";

    private static string EvaluateString(string value) => $$$"""{"result":{"type":"string","value":"{{{value}}}"}}""";

    private static LogEntry[] AdoptionProbed(Harness h) => h.Log.Entries.Where(e => e.Msg == "adoptionProbed").ToArray();

    private static void AssertAdoptionProbed(Harness h, string result, string action, LogLevel level)
    {
        var entry = Assert.Single(AdoptionProbed(h));
        Assert.Equal(level, entry.Level);
        Assert.Equal(AppId, entry.Data!["appId"]);
        Assert.Equal(result, entry.Data["result"]);
        Assert.Equal(action, entry.Data["action"]);
        Assert.Equal(3, entry.Data.Count);
    }

    /// <summary>Sonda z osieroconym korzeniem do chwili, gdy pytanie adopcji jest wysłane, a jego odpowiedź wstrzymana.</summary>
    private static async Task<FakeProcess> AdoptWithHeldQuestion(Harness h, string? result = null)
    {
        if (result is not null)
        {
            h.Transport.EvaluateResults.Enqueue(result);
        }

        h.Transport.HoldFirstEvaluate = true;
        var orphan = h.AddOrphan();
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitLog("probeExisting");
        await Eventually(() => Evaluates(h.Transport).Length == 1);
        return orphan;
    }

    // ── Zdrowy dokument ───────────────────────────────────────────────────────

    [Fact]
    public async Task AdoptionProbe_healthy_document_is_ready_only_after_the_answer_without_a_reload()
    {
        using var h = new Harness();
        await AdoptWithHeldQuestion(h, EvaluateString("unhandled"));

        // Sesja jest gotowa (sonda skończona), a PageSessionReady czeka na odpowiedź strony.
        await Task.Delay(150, Ct);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.Empty(AdoptionProbed(h));
        Assert.Equal([OrphanAttached], h.PostedWithSessionReady);

        h.Transport.ReleaseFirstEvaluate();
        await h.WaitSessionReady(1);
        await Task.Delay(100, Ct);

        AssertAdoptionProbed(h, "unhandled", "ready", LogLevel.Info);
        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
        Assert.Equal(AdoptSetup, h.Transport.Methods());
        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("adoptionProbed") < messages.IndexOf("pageSessionReady"));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageReloaded" or "cdpLost" || e.Level is LogLevel.Warn or LogLevel.Error);
    }

    [Theory]
    [InlineData("handled")]
    [InlineData("unhandled")]
    [InlineData("duplicate")]
    [InlineData("invalid")]
    [InlineData("version")]
    [InlineData("error")]
    public async Task AdoptionProbe_any_ad7_result_is_ready_without_a_reload(string result)
    {
        using var h = new Harness();
        h.Transport.EvaluateResults.Enqueue(EvaluateString(result));

        await Adopt(h);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        AssertAdoptionProbed(h, result, "ready", LogLevel.Info);
        Assert.Equal(1, h.SessionReadyCount);
        Assert.Equal(0, Reloads(h.Transport));
    }

    [Fact]
    public async Task AdoptionProbe_envelope_is_v1_probe_with_the_process_prefix_and_a_null_payload_after_the_frame_tree()
    {
        using var h = new Harness();
        await Adopt(h);
        h.Host.SendAction(SendUp());
        await h.WaitLog("pageActionDelivered");

        var methods = h.Transport.Methods().ToList();
        Assert.True(methods.IndexOf("Page.getFrameTree") < methods.IndexOf(EvaluateMethod));
        var evaluates = Evaluates(h.Transport);
        Assert.Equal(2, evaluates.Length);
        var probe = evaluates[0];
        var parameters = probe.GetProperty("params");
        Assert.True(parameters.GetProperty("returnByValue").GetBoolean());
        Assert.True(parameters.GetProperty("silent").GetBoolean());

        var envelope = EnvelopeOf(probe);
        Assert.Equal(["v", "type", "id", "payload"], envelope.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, envelope.GetProperty("v").GetInt32());
        Assert.Equal("probe", envelope.GetProperty("type").GetString());
        Assert.Equal(PageProtocol.ProbeType, envelope.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, envelope.GetProperty("payload").ValueKind);

        // The same random process prefix as `action` (AD-7); the probe has a running number, and since ticket 12.1 the action carries its `cmdId` after `-a`.
        var id = envelope.GetProperty("id").GetString()!;
        var actionId = IdOf(evaluates[1]);
        var match = Regex.Match(id, "^([0-9a-f]{32})-([0-9]+)$");
        Assert.True(match.Success, id);
        var actionMatch = Regex.Match(actionId, "^([0-9a-f]{32})-a21$");
        Assert.True(actionMatch.Success, actionId);
        Assert.Equal(match.Groups[1].Value, actionMatch.Groups[1].Value);
    }

    // ── Dokument bez PageRuntime ──────────────────────────────────────────────

    [Fact]
    public async Task AdoptionProbe_document_without_runtime_gets_one_reload_and_hello_gives_one_ready_session()
    {
        using var h = new Harness();
        h.Transport.EvaluateResults.Enqueue(EvaluateNull);

        await Adopt(h);
        await Eventually(() => Reloads(h.Transport) == 1);
        var reloaded = await h.WaitLog("pageReloaded");

        AssertAdoptionProbed(h, "noRuntime", "reload", LogLevel.Info);
        Assert.Equal("adoption", reloaded.Data!["trigger"]);
        Assert.Equal([.. AdoptSetup, "Page.reload"], h.Transport.Methods());
        await Task.Delay(100, Ct);
        Assert.Equal(0, h.SessionReadyCount);

        // Nowy dokument: nawigacja głównej ramki i `hello` z PageRuntime.
        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
        Assert.Equal(1, Reloads(h.Transport));
        Assert.Single(h.Log.Entries, e => e.Msg == "pageReloaded");
        Assert.Single(AdoptionProbed(h));
        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("pageReloaded") < messages.IndexOf("pageHello"));
        Assert.True(messages.IndexOf("pageHello") < messages.IndexOf("pageSessionReady"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdoptionProbe_reload_without_hello_is_one_cdp_lost_at_the_reconnect_deadline_without_a_ready_session(bool reloadFails)
    {
        using var h = new Harness();
        h.Transport.EvaluateResults.Enqueue(EvaluateNull);
        if (reloadFails)
        {
            h.Transport.FailMethod = "Page.reload";
        }

        var orphan = await Adopt(h);
        await Eventually(() => Reloads(h.Transport) == 1);
        await h.WaitLog(reloadFails ? "pageReloadFailed" : "pageReloaded");
        var reloadAt = h.Time.GetUtcNow();

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 1);

        Assert.Equal(reloadFails ? "reloadFailed" : "helloTimeout", lost.Data!["reason"]);
        Assert.Equal("adoption", lost.Data["trigger"]);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.Equal(1, Reloads(h.Transport));
        Assert.False(orphan.HasExited);
        AssertAdoptionProbed(h, "noRuntime", "reload", LogLevel.Info);
    }

    // ── Spóźniony null ────────────────────────────────────────────────────────

    [Theory]
    [InlineData("navigatedWithLoader")]
    [InlineData("navigatedWithoutLoader")]
    [InlineData("hello")]
    public async Task AdoptionProbe_late_null_after_a_script_document_is_ready_without_a_reload(string evidence)
    {
        using var h = new Harness();
        await AdoptWithHeldQuestion(h, EvaluateNull);

        switch (evidence)
        {
            case "navigatedWithLoader":
                await NavigateAndSettle(h.Transport, "L2");
                break;
            case "navigatedWithoutLoader":
                var before = h.Transport.Methods().Length;
                h.Transport.Push(MainFrameNavigated);
                await Eventually(() => h.Transport.Methods().Length == before + 1);
                break;
            case "hello":
                h.Transport.PushBinding("__msBridge", HelloPayload);
                await h.WaitSessionReady(1);
                break;
        }

        var ready = h.SessionReadyCount;
        h.Transport.ReleaseFirstEvaluate();
        await h.WaitLog("adoptionProbed");
        await h.WaitSessionReady(ready + 1);
        await AssertQuietAfterMinute(h, posted: 1);

        AssertAdoptionProbed(h, "noRuntime", "lateNull", LogLevel.Info);
        Assert.Equal(evidence == "hello" ? 2 : 1, h.SessionReadyCount);
        Assert.Equal(0, Reloads(h.Transport));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageReloaded");
    }

    [Theory]
    [InlineData("childFrame")]
    [InlineData("helloV2")]
    public async Task AdoptionProbe_null_after_no_script_document_evidence_still_reloads(string noise)
    {
        using var h = new Harness();
        await AdoptWithHeldQuestion(h, EvaluateNull);

        // Bariera: odpowiedź bez żądania znaczy, że zdarzenie przed nią jest w pełni obsłużone.
        var delivered = h.Transport.Delivered;
        if (noise == "childFrame")
        {
            h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"child","parentId":"main","loaderId":"C1","url":"https://www.netflix.com/frame"}}}""");
        }
        else
        {
            // Inny major `v` to nie przyjęte `hello`.
            h.Transport.PushBinding("__msBridge", HelloV2);
        }

        h.Transport.Push("""{"id":0,"result":{}}""");
        await Eventually(() => h.Transport.Delivered >= delivered + 2);

        h.Transport.ReleaseFirstEvaluate();
        await Eventually(() => Reloads(h.Transport) == 1);

        AssertAdoptionProbed(h, "noRuntime", "reload", LogLevel.Info);
        Assert.Equal(0, h.SessionReadyCount);
    }

    // ── Brak dowodu ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData("""{"result":{"type":"object","className":"Error"},"exceptionDetails":{"exceptionId":1,"text":"Uncaught"}}""", "exception")]
    [InlineData("""{"result":{"type":"string","value":"weird"}}""", "unexpected")]
    [InlineData("""{"result":{"type":"number","value":1}}""", "unexpected")]
    [InlineData("""{"result":{"type":"undefined"}}""", "unexpected")]
    [InlineData("error", "sendFailed")]
    public async Task AdoptionProbe_without_evidence_warns_and_is_ready_without_a_reload(string reply, string result)
    {
        using var h = new Harness();
        h.Transport.EvaluateResults.Enqueue(reply == "error" ? "\"error\":{\"code\":-32000,\"message\":\"Cannot find context\"}" : reply);

        await Adopt(h);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        AssertAdoptionProbed(h, result, "ready", LogLevel.Warn);
        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
        Assert.Equal(0, Reloads(h.Transport));

        // Treść strony (wartość spoza listy, tekst wyjątku albo błędu CDP) nie trafia do logu.
        Assert.DoesNotContain(h.Log.Entries, e => e.Data is { } data && data.Values.Any(v => v is string s && (s.Contains("weird") || s.Contains("Uncaught") || s.Contains("Cannot find"))));
    }

    /// <summary>
    /// DW-137: a Renew or a CDP drop while the adoption question is open on a document without the page runtime carries the question to the next channel.
    /// The answer of the replaced channel is <c>{noChannel, carried}</c> on <c>info</c> and has no effect; the reconnect asks again, the <c>null</c> of the new
    /// channel gives the one reload of the adoption, and the readiness comes with <c>hello</c> (one <see cref="PageSessionReady"/>).
    /// </summary>
    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task AdoptionProbe_question_open_on_an_interrupted_channel_is_asked_again_and_reloads_once(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport();
        next.EvaluateResults.Enqueue(EvaluateNull);
        h.Reconnects.Enqueue(next);
        await AdoptWithHeldQuestion(h, EvaluateNull);

        await InterruptAndAttempt(h, h.Transport, trigger);
        await Eventually(() => Reloads(next) == 1);
        var reloaded = await h.WaitLog("pageReloaded");

        var probed = AdoptionProbed(h);
        Assert.Equal(2, probed.Length);
        var carriedAnswer = probed[0].Data!;
        var reloadAnswer = probed[1].Data!;
        Assert.Equal(("noChannel", "carried", LogLevel.Info), (carriedAnswer["result"], carriedAnswer["action"], probed[0].Level));
        Assert.Equal(("noRuntime", "reload", LogLevel.Info), (reloadAnswer["result"], reloadAnswer["action"], probed[1].Level));
        Assert.Equal("adoption", reloaded.Data!["trigger"]);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.Equal(0, Reloads(h.Transport));

        // The new document: main frame navigation and `hello` with the page runtime.
        await NavigateAndSettle(next, "L2");
        next.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
        Assert.Equal(1, Reloads(next));
        Assert.Single(h.Log.Entries, e => e.Msg == "pageReloaded");
        Assert.Single(Evaluates(next));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpDocumentReplaced" or "cdpLost" || e.Level is LogLevel.Warn or LogLevel.Error);
    }

    /// <summary>
    /// DW-137: an accepted <c>hello</c> closes the open question, so a Renew or a drop after it on the same document reports the session ready at once and
    /// asks nothing on the new channel.
    /// </summary>
    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task AdoptionProbe_hello_closes_the_open_question_so_a_later_interruption_asks_nothing(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await AdoptWithHeldQuestion(h, EvaluateNull);
        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);

        await InterruptAndAttempt(h, h.Transport, trigger);
        await h.WaitSessionReady(2);
        await Task.Delay(150, Ct);

        Assert.Empty(Evaluates(next));
        Assert.Equal(0, Reloads(next));
        Assert.DoesNotContain(AdoptionProbed(h), e => e.Data!["action"] is "reload");
        Assert.Equal(2, h.SessionReadyCount);
    }

    /// <summary>DW-137: the carried question answered by a document with the page runtime is ready without a reload.</summary>
    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task AdoptionProbe_carried_question_answered_by_a_document_with_the_runtime_is_ready_without_a_reload(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport();
        next.EvaluateResults.Enqueue(EvaluateString("unhandled"));
        h.Reconnects.Enqueue(next);
        await AdoptWithHeldQuestion(h, EvaluateNull);

        await InterruptAndAttempt(h, h.Transport, trigger);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        var probed = AdoptionProbed(h);
        Assert.Equal(2, probed.Length);
        var carriedAnswer = probed[0].Data!;
        var readyAnswer = probed[1].Data!;
        Assert.Equal(("noChannel", "carried"), (carriedAnswer["result"], carriedAnswer["action"]));
        Assert.Equal(("unhandled", "ready", LogLevel.Info), (readyAnswer["result"], readyAnswer["action"], probed[1].Level));
        Assert.Equal(0, Reloads(next));
        Assert.Equal(0, Reloads(h.Transport));
        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
    }

    /// <summary>
    /// DW-137: a document replaced in the gap is the DW-56 case: the reconnect reloads it (its own trigger) and the open question closes, so the
    /// adoption asks nothing on the new channel and reloads no second time.
    /// </summary>
    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task AdoptionProbe_open_question_on_a_replaced_document_is_left_to_the_reload_of_the_reconnect(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L9" };
        h.Reconnects.Enqueue(next);
        await AdoptWithHeldQuestion(h, EvaluateNull);

        await InterruptAndAttempt(h, h.Transport, trigger);
        await Eventually(() => Reloads(next) == 1);
        var reloaded = await h.WaitLog("pageReloaded");

        Assert.Equal(trigger, reloaded.Data!["trigger"]);
        await Task.Delay(150, Ct);
        Assert.Empty(Evaluates(next));
        Assert.Equal(1, Reloads(next));
        Assert.Equal(0, h.SessionReadyCount);
    }

    // ── Czekające pytanie ─────────────────────────────────────────────────────

    [Fact]
    public async Task AdoptionProbe_pending_question_blocks_neither_actions_nor_start_nor_stop()
    {
        using var h = new Harness();
        var orphan = await AdoptWithHeldQuestion(h, EvaluateNull);

        h.Host.SendAction(SendUp());
        await h.WaitLog("pageActionDelivered");

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(3);
        Assert.Equal([OrphanAttached, OrphanAttached, new CommandCompleted(7)], h.Posted);
        Assert.Single(h.Log.Entries, e => e.Msg == "startReusedAdopted");
        Assert.Empty(AdoptionProbed(h));
        Assert.Equal(0, h.SessionReadyCount);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(5);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(3));

        // Odpowiedź po Stopie nie ma skutku: bez reloadu, gotowości i CdpLost.
        h.Transport.ReleaseFirstEvaluate();
        var probed = await h.WaitLog("adoptionProbed");
        await AssertQuietAfterMinute(h, posted: 5);

        Assert.Equal("noChannel", probed.Data!["result"]);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.Equal(0, Reloads(h.Transport));
        Assert.True(orphan.HasExited);
        Assert.Empty(h.Launcher.Starts);
    }

    // ── Cała droga na prawdziwym Orchestratorze ───────────────────────────────

    [Fact]
    public async Task AdoptionProbe_reloaded_document_on_the_orchestrator_gets_pause_after_hello()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        using var h = new Harness();
        h.Transport.EvaluateResults.Enqueue(EvaluateNull);
        await Adopt(h);
        await Eventually(() => Reloads(h.Transport) == 1);

        var adopted = orchestrator.Handle(Assert.Single(h.PostedWithSessionReady));
        Assert.DoesNotContain(adopted.Commands, c => c is SendPagePause);

        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);

        var ready = orchestrator.Handle(h.PostedWithSessionReady[1]);
        var pause = Assert.IsType<SendPagePause>(Assert.Single(ready.Commands.OfType<SendPagePause>()));
        h.Host.SendPause(pause);
        await h.WaitLog("pagePauseDelivered");

        var evaluates = Evaluates(h.Transport);
        Assert.Equal(2, evaluates.Length);
        Assert.Equal("pause", EnvelopeOf(evaluates[1]).GetProperty("type").GetString());
        Assert.Equal(1, h.SessionReadyCount);
    }
}
