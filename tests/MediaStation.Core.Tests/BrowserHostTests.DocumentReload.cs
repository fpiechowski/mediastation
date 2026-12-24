using System.Collections.Concurrent;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using CloseOutcome = MediaStation.Core.Orchestrator.CloseOutcome;
using CloseResolved = MediaStation.Core.Orchestrator.CloseResolved;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.3 (AD-10, DW-56): dokument podmieniony w przerwie CDP. Odniesienie <c>loaderId</c>, jeden <c>Page.reload</c>,
/// czekanie na <c>hello</c> i <see cref="CdpLost"/> po terminie liczonym od reloadu, także przez J4 na prawdziwym
/// Orchestratorze. Nazwy zaczynają się od <c>Document_</c>, żeby mutacje z planu dało się uruchomić samym tym plikiem.
/// </summary>
public partial class BrowserHostTests
{
    private const string Dropped = "cdpClosed";
    private const string Renewed = "renewSession";

    /// <summary>Start, a nawigacja startowa ustawia odniesienie na <paramref name="loaderId"/>.</summary>
    private static async Task StartOnDocument(Harness h, string loaderId = "L1")
    {
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        await NavigateAndSettle(h.Transport, loaderId);
    }

    /// <summary>Nawigacja głównej ramki; odświeżenie bindingu idzie po zapisie odniesienia, więc jest dowodem obsługi zdarzenia.</summary>
    private static async Task NavigateAndSettle(FakeTransport transport, string loaderId)
    {
        var before = transport.Methods().Length;
        transport.Push(NavigatedTo(loaderId));
        await Eventually(() => transport.Methods().Length == before + 1);
    }

    /// <summary>Przerwa danym wyzwalaczem; zwraca chwilę, od której liczy się backoff.</summary>
    private static async Task<DateTimeOffset> Interrupt(Harness h, FakeTransport current, string trigger)
    {
        if (trigger == Dropped)
        {
            return await Drop(h, current);
        }

        var at = h.Time.GetUtcNow();
        var before = h.Log.Entries.Count(e => e.Msg == "renewSession");
        h.Host.Renew(new RenewSession(2, AppId));
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "renewSession") == before + 1);
        Assert.Equal("renewing", h.Log.Entries.Last(e => e.Msg == "renewSession").Data!["outcome"]);
        return at;
    }

    /// <summary>Przerwa i pierwsza próba 250 ms później; zwraca chwilę tej próby, czyli też reloadu, jeśli dojdzie do niego.</summary>
    private static async Task<DateTimeOffset> InterruptAndAttempt(Harness h, FakeTransport current, string trigger = Dropped)
    {
        var attempts = h.ReconnectAttempts;
        var at = await Interrupt(h, current, trigger);
        await StepToAttempt(h, at, 250, attempts + 1);
        return at.AddMilliseconds(250);
    }

    /// <summary>Jak <see cref="InterruptAndAttempt"/>, z czekaniem na udany reconnect bez podmiany albo przed reloadem.</summary>
    private static async Task<DateTimeOffset> Reconnect(Harness h, FakeTransport current, string trigger = Dropped)
    {
        var before = h.Log.Entries.Count(e => e.Msg == "cdpReconnected");
        var at = await InterruptAndAttempt(h, current, trigger);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "cdpReconnected") == before + 1);
        return at;
    }

    /// <summary>
    /// An interruption that ends with a reload on <paramref name="next"/>; returns the time of the reload. It also waits until the host handled
    /// the reply (<c>pageReloaded</c> or <c>pageReloadFailed</c>), because the sent request alone does not protect a clock jump to the deadline:
    /// a reply on its way then gives <c>reloadFailed</c> and not <c>helloTimeout</c> (DW-541). It does not wait when the reply is held
    /// (<c>HoldMethod</c> on <c>Page.reload</c>).
    /// </summary>
    private static async Task<DateTimeOffset> ReconnectAndReload(Harness h, FakeTransport current, FakeTransport next, string trigger = Dropped)
    {
        var answers = ReloadAnswers(h);
        var at = await Reconnect(h, current, trigger);
        await Eventually(() => next.Methods().Contains("Page.reload"));
        if (next.HoldMethod != "Page.reload")
        {
            await Eventually(() => ReloadAnswers(h) > answers);
        }

        return at;
    }

    private static int ReloadAnswers(Harness h) => h.Log.Entries.Count(e => e.Msg is "pageReloaded" or "pageReloadFailed");

    private static int Reloads(FakeTransport transport) => transport.Methods().Count(m => m == "Page.reload");

    /// <summary>Upływ 60 s na zegarze testu nie daje żadnego nowego faktu ani <c>cdpLost</c>.</summary>
    private static async Task AssertQuietAfterMinute(Harness h, int posted)
    {
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(150, Ct);
        Assert.Equal(posted, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpLost");
    }

    /// <summary>Tuż przed terminem liczonym od reloadu jest cisza, a dokładnie na nim idzie jeden <see cref="CdpLost"/>.</summary>
    private static async Task<LogEntry> AssertLostExactlyAtTheDeadline(Harness h, DateTimeOffset reloadAt, int posted)
    {
        h.Time.Advance(reloadAt.AddMilliseconds(29_900) - h.Time.GetUtcNow());
        await Task.Delay(150, Ct);
        Assert.Equal(posted, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpLost");

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(posted + 1);
        Assert.Equal(new CdpLost(AppId), h.Posted[posted]);
        var lost = await h.WaitLog("cdpLost");
        Assert.Equal(LogLevel.Warn, lost.Level);
        Assert.Equal(AppId, lost.Data!["appId"]);
        Assert.Equal(30d, lost.Data["timeoutSeconds"]);

        // Jeden fakt: kolejny upływ czasu nic nie dokłada.
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(150, Ct);
        Assert.Equal(posted + 1, h.Posted.Count);
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpLost");
        return lost;
    }

    // ── Ten sam dokument ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task Document_same_after_push_state_is_not_reloaded_and_nothing_waits_for_hello(string trigger)
    {
        using var h = new Harness();
        // pushState zmienia URL drzewa, ale nie dokument: porównanie musi patrzeć na loaderId.
        var next = new FakeTransport { FrameTreeResult = """{"frameTree":{"frame":{"id":"main","loaderId":"L1","url":"https://www.netflix.com/watch/1"}}}""" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        await Reconnect(h, h.Transport, trigger);
        await AssertQuietAfterMinute(h, posted: 2);

        Assert.Equal(ReconnectSetup, next.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpDocumentReplaced" or "pageReloaded" or "pageReloadFailed");
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
        Assert.False(next.Disposed);
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Document_child_frame_navigation_does_not_move_the_reference()
    {
        using var h = new Harness();
        var next = new FakeTransport();
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        // Odpowiedź bez żądania jako bariera: jej odbiór znaczy, że zdarzenie przed nią jest w pełni obsłużone.
        var delivered = h.Transport.Delivered;
        h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"child","parentId":"main","loaderId":"C1","url":"https://www.netflix.com/frame"}}}""");
        h.Transport.Push("""{"id":0,"result":{}}""");
        await Eventually(() => h.Transport.Delivered >= delivered + 2);

        await Reconnect(h, h.Transport);
        await Task.Delay(100, Ct);

        Assert.Equal(ReconnectSetup, next.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpDocumentReplaced");
    }

    [Fact]
    public async Task Document_adopted_channel_navigation_moves_the_reference()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L7" };
        h.Reconnects.Enqueue(next);
        await Adopt(h);
        await NavigateAndSettle(h.Transport, "L7");

        await Reconnect(h, h.Transport);
        await Task.Delay(100, Ct);

        Assert.Equal(ReconnectSetup, next.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpDocumentReplaced");
    }

    // ── Inny dokument ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Document_navigation_without_a_loader_id_does_not_move_the_reference()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        var before = h.Transport.Methods().Length;
        h.Transport.Push(MainFrameNavigated);
        await Eventually(() => h.Transport.Methods().Length == before + 1);

        await ReconnectAndReload(h, h.Transport, next);

        Assert.Equal(1, Reloads(next));
    }

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task Document_replaced_gets_one_reload_and_hello_ends_the_wait(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        var after = new FakeTransport { FrameLoaderId = "L3" };
        h.Reconnects.Enqueue(next);
        h.Reconnects.Enqueue(after);
        await StartOnDocument(h);

        var reloadAt = await ReconnectAndReload(h, h.Transport, next, trigger);
        var reloaded = await h.WaitLog("pageReloaded");

        Assert.Equal([.. ReconnectSetup, "Page.reload"], next.Methods());
        Assert.Equal(trigger, h.Log.Entries.Single(e => e.Msg == "cdpReconnected").Data!["trigger"]);
        var replaced = Assert.Single(h.Log.Entries, e => e.Msg == "cdpDocumentReplaced");
        Assert.Equal(LogLevel.Info, replaced.Level);
        Assert.Equal(AppId, replaced.Data!["appId"]);
        Assert.Equal(trigger, replaced.Data["trigger"]);
        Assert.Equal(trigger, reloaded.Data!["trigger"]);
        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("cdpReconnected") < messages.IndexOf("cdpDocumentReplaced"));
        Assert.True(messages.IndexOf("cdpDocumentReplaced") < messages.IndexOf("pageReloaded"));

        // Dokument z reloadu: nawigacja przesuwa odniesienie, a hello kończy czekanie.
        await NavigateAndSettle(next, "L3");
        next.PushBinding("__msBridge", HelloPayload);
        var hello = await h.WaitLog("pageHello");
        Assert.Equal(false, hello.Data!["webdriver"]);
        h.Time.Advance(reloadAt.AddSeconds(30) - h.Time.GetUtcNow());
        await AssertQuietAfterMinute(h, posted: 2);
        Assert.Equal(1, Reloads(next));
        Assert.False(next.Disposed);

        // Nazwa dokumentu przeładowanego jest już znana: następna przerwa bez nowego dokumentu niczego nie przeładowuje.
        await Reconnect(h, next, trigger);
        await Task.Delay(100, Ct);
        Assert.Equal(ReconnectSetup, after.Methods());

        Assert.DoesNotContain(h.Log.Entries, e => e.Msg != "appLaunch" && e.Msg != "cdpConnected" && e.Data is { } data && data.Values.Any(v => v is string s && s.Contains("netflix.com", StringComparison.Ordinal)));
        Assert.DoesNotContain("Runtime.enable", next.Methods());
    }

    [Fact]
    public async Task Document_committed_before_the_script_registration_reply_is_reloaded()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", HoldMethod = "Page.addScriptToEvaluateOnNewDocument" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        await InterruptAndAttempt(h, h.Transport);
        await Eventually(() => next.Methods().Contains("Page.addScriptToEvaluateOnNewDocument"));

        // Rejestracja jeszcze bez odpowiedzi, więc ten dokument nie ma skryptu: odniesienie stoi. Odczyt drzewa czeka na nią.
        await NavigateAndSettle(next, "L2");
        Assert.DoesNotContain("Page.getFrameTree", next.Methods());
        next.ReleaseHeld();
        await h.WaitLog("pageReloaded");

        Assert.Equal(1, Reloads(next));
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpDocumentReplaced");
    }

    [Fact]
    public async Task Document_committed_after_the_install_before_the_tree_reply_is_not_reloaded()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", HoldMethod = "Page.getFrameTree" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        await InterruptAndAttempt(h, h.Transport);
        await Eventually(() => next.Methods().Contains("Page.getFrameTree"));

        await NavigateAndSettle(next, "L2");
        next.ReleaseHeld();
        await h.WaitLog("cdpReconnected");
        await AssertQuietAfterMinute(h, posted: 2);

        Assert.Equal(0, Reloads(next));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpDocumentReplaced");
    }

    [Fact]
    public async Task Document_tree_is_read_after_the_install_on_the_new_session()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        await ReconnectAndReload(h, h.Transport, next);

        Assert.Equal(["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument", "Page.getFrameTree", "Page.reload"], next.Methods());
    }

    // ── Brak mostu po reloadzie ───────────────────────────────────────────────

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task Document_reload_without_hello_is_one_cdp_lost_exactly_after_the_timeout_from_the_reload(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        var reloadAt = await ReconnectAndReload(h, h.Transport, next, trigger);
        await h.WaitLog("pageReloaded");

        // Reload zawsze zatwierdza dokument, ale samo zatwierdzenie to nie most: czekanie kończy dopiero hello.
        await NavigateAndSettle(next, "L3");
        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);

        Assert.Equal("helloTimeout", lost.Data!["reason"]);
        Assert.Equal(trigger, lost.Data["trigger"]);

        // Kanał zdjęty i zamknięty, a jego zamknięcie nie zaczyna kolejnej pętli.
        Assert.True(next.Disposed);
        Assert.Equal(1, h.ReconnectAttempts);
        await AssertRenewSkipped(h, "noCdp", posted: 3);
        Assert.Equal(1, Reloads(next));
    }

    [Fact]
    public async Task Document_reload_error_logs_the_reason_and_waits_to_the_deadline()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", FailMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        var failed = await h.WaitLog("pageReloadFailed");

        Assert.Equal(LogLevel.Warn, failed.Level);
        Assert.Equal("nope", failed.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageReloaded");
        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);
        Assert.Equal("reloadFailed", lost.Data!["reason"]);
        Assert.True(next.Disposed);
        Assert.Equal(1, Reloads(next));
    }

    [Fact]
    public async Task Document_hello_that_comes_despite_the_reload_error_is_no_failure()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", FailMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloadFailed");
        next.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");
        await h.WaitSessionReady(1);

        await AssertQuietAfterMinute(h, posted: 2);
        Assert.Equal(1, h.SessionReadyCount);
        Assert.False(next.Disposed);
    }

    [Fact]
    public async Task Document_reload_reply_that_never_comes_is_cdp_lost_at_the_deadline()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", HoldMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        h.Time.Advance(reloadAt.AddMilliseconds(29_900) - h.Time.GetUtcNow());
        await Task.Delay(150, Ct);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageReloadFailed");
        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);

        // DW-203: a failure entry at the deadline and the reason of the failed send, not `helloTimeout`.
        var failed = Assert.Single(h.Log.Entries, e => e.Msg == "pageReloadFailed");
        Assert.Equal(LogLevel.Warn, failed.Level);
        Assert.Equal(AppId, failed.Data!["appId"]);
        Assert.Equal("cdpClosed", failed.Data["trigger"]);
        Assert.Equal("reloadTimeout", failed.Data["reason"]);
        Assert.Equal(3, failed.Data.Count);
        Assert.Equal("reloadFailed", lost.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageReloaded");
        Assert.True(next.Disposed);
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("exit")]
    public async Task Document_reload_reply_that_never_comes_then_stop_or_exit_gives_neither_failure_nor_cdp_lost(string end)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", HoldMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        await ReconnectAndReload(h, h.Transport, next);

        var posted = h.Posted.Count;
        if (end == "stop")
        {
            h.Host.Stop(new StopApp(8, AppId));
            await h.WaitPosted(posted + 2);
        }
        else
        {
            h.Process.Exit(0);
            await h.WaitPosted(posted + 1);
        }

        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(150, Ct);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageReloadFailed" or "cdpLost");
    }

    [Fact]
    public async Task Document_hello_ahead_of_the_reload_reply_ends_the_wait_without_cdp_lost()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", HoldMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);

        await ReconnectAndReload(h, h.Transport, next);
        next.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");

        await AssertQuietAfterMinute(h, posted: 2);
        Assert.False(next.Disposed);
    }

    [Theory]
    [InlineData("__msBridge", """{"v":1,"type":"bogus","id":null,"payload":{}}""")]
    [InlineData("__msBridge", """{"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""")]
    [InlineData("__msBridge", """{"v":1,"type":"hello","id":"7","payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""")]
    [InlineData("__msBridge", "junk")]
    [InlineData("__other", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""")]
    public async Task Document_bad_envelope_during_the_wait_does_not_end_it(string binding, string payload)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding(binding, payload);
        await h.WaitLog("pageMessageRejected");

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageHello");
    }

    // `screen` może przyjść ze starego dokumentu, więc czekanie kończy dopiero `hello` nowego.
    [Fact]
    public async Task Document_screen_during_the_wait_is_logged_and_does_not_end_it()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", """{"v":1,"type":"screen","id":null,"payload":{"name":"browse","root":true}}""");
        await h.WaitLog("pageScreen");

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageHello" or "pageMessageRejected");
    }

    // `backResult` też może przyjść ze starego dokumentu, więc idzie do Orchestratora, a czekania nie kończy.
    [Fact]
    public async Task Document_back_result_during_the_wait_is_logged_and_does_not_end_it()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        h.Host.SendBack(SendBackCommand());
        await h.WaitLog("pageBackDelivered");
        var id = IdOf(Assert.Single(Evaluates(h.Transport)));
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", BackResult(id, true));
        await h.WaitLog("pageBackResult");
        await h.WaitPosted(3);
        Assert.Equal(new PageBackAnswered(AppId, 21, true), h.Posted[2]);

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 3);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageHello" or "pageMessageRejected");
    }

    // ── Inne zakończenia czekania ─────────────────────────────────────────────

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task Document_channel_closing_with_the_reload_reply_held_is_settled_by_the_next_reconnect(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", HoldMethod = "Page.reload" };
        var after = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        h.Reconnects.Enqueue(after);
        await StartOnDocument(h);
        await ReconnectAndReload(h, h.Transport, next);

        await ReconnectAndReload(h, next, after, trigger);
        await h.WaitLog("pageReloaded");
        after.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");
        await AssertQuietAfterMinute(h, posted: 2);

        Assert.True(next.Disposed);
        Assert.Equal(1, Reloads(next));
        Assert.Equal(1, Reloads(after));
        Assert.Single(h.Log.Entries, e => e.Msg == "pageReloaded");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageReloadFailed");
    }

    [Fact]
    public async Task Document_stop_during_the_wait_ends_it_without_cdp_lost()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        // Proces żyje przez okno łaski Stopu: gdyby Stop liczył się jak termin, CdpLost poszedłby już teraz.
        h.Process.IgnoreClose = true;
        h.Host.Stop(new StopApp(8, AppId));
        await Eventually(() => h.Process.TimedWaits >= 1);
        await Task.Delay(150, Ct);
        Assert.Equal(2, h.Posted.Count);
        Assert.False(h.Process.HasExited);

        h.Time.Advance(TimeSpan.FromSeconds(3));
        await h.WaitPosted(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        await AssertQuietAfterMinute(h, posted: 4);
    }

    [Fact]
    public async Task Document_process_exit_during_the_wait_ends_it_without_cdp_lost()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        h.Process.Exit(0);
        await h.WaitPosted(3);

        Assert.Equal(new ProcessExited(AppId), h.Posted[2]);
        await AssertQuietAfterMinute(h, posted: 3);
    }

    [Fact]
    public async Task Document_deadline_after_the_process_died_but_before_the_watcher_saw_it_is_no_cdp_lost()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        h.Process.ExitedUnseen = true;
        await AssertQuietAfterMinute(h, posted: 2);

        Assert.False(next.Disposed);
    }

    /// <summary>
    /// Zerwanie albo Renew po reloadzie, przed <c>frameNavigated</c>: odniesienie stoi, więc następny reconnect znów widzi
    /// inny dokument i wysyła swój jeden reload, a pierwsze czekanie nie daje <see cref="CdpLost"/>.
    /// </summary>
    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task Document_outage_during_the_wait_is_settled_by_the_next_reconnect_with_its_own_reload(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        var after = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        h.Reconnects.Enqueue(after);
        await StartOnDocument(h);
        var firstReloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        var secondReloadAt = await ReconnectAndReload(h, next, after, trigger);

        Assert.True(next.Disposed);
        Assert.Equal(1, Reloads(next));
        Assert.Equal([.. ReconnectSetup, "Page.reload"], after.Methods());
        Assert.True(secondReloadAt > firstReloadAt);
        Assert.Equal(2, h.Log.Entries.Count(e => e.Msg == "cdpDocumentReplaced"));

        // Termin pierwszego czekania mija, a liczy się tylko drugie, które kończy hello.
        after.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");
        await AssertQuietAfterMinute(h, posted: 2);
        Assert.Equal(1, Reloads(after));
    }

    [Fact]
    public async Task Document_second_wait_without_hello_is_one_cdp_lost_counted_from_its_own_reload()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        var after = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        h.Reconnects.Enqueue(after);
        await StartOnDocument(h);
        var firstReloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        h.Time.Advance(TimeSpan.FromSeconds(20));
        var secondReloadAt = await ReconnectAndReload(h, next, after);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageReloaded") == 2);

        Assert.Equal(firstReloadAt.AddSeconds(20).AddMilliseconds(250), secondReloadAt);
        await AssertLostExactlyAtTheDeadline(h, secondReloadAt, posted: 2);
        Assert.True(after.Disposed);
    }

    [Fact]
    public async Task Document_page_version_rejection_during_the_wait_ends_it_without_cdp_lost()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", HelloV2);
        await h.WaitPosted(3);

        Assert.Equal(new PageVersionRejected(AppId, 2), h.Posted[2]);
        await AssertQuietAfterMinute(h, posted: 3);
    }

    // ── Odczyt drzewa ramek na reconnekcie ────────────────────────────────────

    [Theory]
    [InlineData("error")]
    [InlineData("{}")]
    [InlineData("""{"frameTree":{}}""")]
    [InlineData("""{"frameTree":{"frame":{"id":"main"}}}""")]
    [InlineData("""{"frameTree":{"frame":{"id":"main","loaderId":""}}}""")]
    [InlineData("""{"frameTree":{"frame":{"id":"main","loaderId":7}}}""")]
    [InlineData("""{"frameTree":[]}""")]
    public async Task Document_unread_frame_tree_on_reconnect_is_a_failed_attempt_and_the_loop_goes_on(string result)
    {
        using var h = new Harness();
        var failing = new FakeTransport { FrameLoaderId = "L2" };
        if (result == "error")
        {
            failing.FailMethod = "Page.getFrameTree";
        }
        else
        {
            failing.FrameTreeResult = result;
        }

        var good = new FakeTransport();
        h.Reconnects.Enqueue(failing);
        h.Reconnects.Enqueue(good);
        await StartOnDocument(h);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await Eventually(() => failing.Disposed);
        Assert.Equal(ReconnectSetup, failing.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpReconnected" or "cdpDocumentReplaced");

        await StepToAttempt(h, closedAt, 750, 2);
        var reconnected = await h.WaitLog("cdpReconnected");

        Assert.Equal(2, reconnected.Data!["attempts"]);
        Assert.Equal(ReconnectSetup, good.Methods());
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Document_tree_reply_that_never_comes_ends_in_the_reconnect_loop_cdp_lost()
    {
        using var h = new Harness();
        var held = new FakeTransport { HoldMethod = "Page.getFrameTree" };
        h.Reconnects.Enqueue(held);
        await StartOnDocument(h);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await Eventually(() => held.Methods().Contains("Page.getFrameTree"));
        h.Time.Advance(closedAt.AddSeconds(30) - h.Time.GetUtcNow());
        await h.WaitPosted(3);

        Assert.Equal(new CdpLost(AppId), h.Posted[2]);
        var lost = await h.WaitLog("cdpLost");
        Assert.Equal(1, lost.Data!["attempts"]);
        Assert.DoesNotContain("reason", lost.Data.Keys);
        await Eventually(() => held.Disposed);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpReconnected");
    }

    // ── Adopcja i pierwszy reconnect bez znanego dokumentu ────────────────────

    [Fact]
    public async Task Document_first_reconnect_without_a_known_document_saves_it_and_the_next_one_compares()
    {
        using var h = new Harness();
        var first = new FakeTransport { FrameLoaderId = "L5" };
        var same = new FakeTransport { FrameLoaderId = "L5" };
        var other = new FakeTransport { FrameLoaderId = "L6" };
        h.Reconnects.Enqueue(first);
        h.Reconnects.Enqueue(same);
        h.Reconnects.Enqueue(other);

        // Start bez nawigacji z loaderId: odniesienie jest null.
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        await Reconnect(h, h.Transport);
        await Task.Delay(100, Ct);
        Assert.Equal(ReconnectSetup, first.Methods());

        await Reconnect(h, first);
        await Task.Delay(100, Ct);
        Assert.Equal(ReconnectSetup, same.Methods());

        await ReconnectAndReload(h, same, other);
        Assert.Equal(1, Reloads(other));
    }

    [Fact]
    public async Task Document_adoption_saves_the_reference_without_a_reload_and_a_later_reconnect_compares()
    {
        using var h = new Harness();
        var same = new FakeTransport();
        var other = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(same);
        h.Reconnects.Enqueue(other);
        await Adopt(h);

        Assert.Equal(AdoptSetup, h.Transport.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpDocumentReplaced" or "pageReloaded" or "frameTreeUnread");

        await Reconnect(h, h.Transport, Renewed);
        await Task.Delay(100, Ct);
        Assert.Equal(ReconnectSetup, same.Methods());

        await ReconnectAndReload(h, same, other, Renewed);
        Assert.Equal(1, Reloads(other));
    }

    [Theory]
    [InlineData("error")]
    [InlineData("{}")]
    [InlineData("""{"frameTree":{"frame":{"id":"main"}}}""")]
    public async Task Document_unread_frame_tree_on_adoption_warns_and_leaves_a_ready_session(string result)
    {
        using var h = new Harness();
        if (result == "error")
        {
            h.Transport.FailMethod = "Page.getFrameTree";
        }
        else
        {
            h.Transport.FrameTreeResult = result;
        }

        var first = new FakeTransport { FrameLoaderId = "L5" };
        var other = new FakeTransport { FrameLoaderId = "L6" };
        h.Reconnects.Enqueue(first);
        h.Reconnects.Enqueue(other);
        await Adopt(h);

        var unread = Assert.Single(h.Log.Entries, e => e.Msg == "frameTreeUnread");
        Assert.Equal(LogLevel.Warn, unread.Level);
        Assert.Equal(AppId, unread.Data!["appId"]);
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpConnected");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
        Assert.Equal(AdoptSetup, h.Transport.Methods());

        // Pierwsze odnowienie bez znanego dokumentu tylko zapisuje odniesienie, a następne porównuje.
        await Reconnect(h, h.Transport, Renewed);
        await h.WaitSessionReady(2);
        await Task.Delay(100, Ct);
        Assert.Equal(2, h.SessionReadyCount);
        Assert.Equal(ReconnectSetup, first.Methods());
        await ReconnectAndReload(h, first, other, Renewed);
        Assert.Equal(1, Reloads(other));
    }

    [Fact]
    public async Task Document_tree_reply_held_on_adoption_goes_the_setup_failed_path()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.getFrameTree";
        h.AddOrphan();
        h.Host.Probe(new ProbeExisting(1, AppId));
        await Eventually(() => h.Transport.Methods().Contains("Page.getFrameTree"));

        h.Time.Advance(TimeSpan.FromSeconds(15));
        await h.WaitPosted(2);

        Assert.Equal([OrphanAttached, new CdpLost(AppId)], h.Posted);
        Assert.Equal("setupFailed", (await h.WaitLog("cdpUnavailable")).Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "frameTreeUnread");
    }

    // ── Failed i J4 ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Document_reload_without_hello_fails_the_tile_and_j4_restores_the_app(bool background)
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        // The reply of the reload comes late: the clock jump below is safe only after the host handled it (DW-541).
        var next = new FakeTransport { FrameLoaderId = "L2", DelayMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        var pump = new J4Pump(h);
        await pump.Launch();
        var first = transports.Last();
        await NavigateAndSettle(first, "L1");
        if (background)
        {
            pump.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
            Assert.Equal(AppLifecycleState.Background, pump.State);
        }

        var reloadAt = await ReconnectAndReload(h, first, next);
        Assert.Equal(1, Reloads(next));
        h.Time.Advance(reloadAt.AddSeconds(30) - h.Time.GetUtcNow());
        await pump.Feed(3);
        Assert.Equal(new CdpLost(AppId), h.Posted[2]);
        Assert.Equal("helloTimeout", Assert.Single(h.Log.Entries, e => e.Msg == "cdpLost").Data!["reason"]);
        Assert.Equal(AppLifecycleState.Failed, pump.State);

        pump.Handle(new RestartApp(AppId));
        await pump.Feed(7);

        Assert.Equal(AppLifecycleState.Foreground, pump.State);
        Assert.Equal(2, h.Launcher.Starts.Count);
        Assert.True(h.Process.HasExited);
        Assert.False(h.Launcher.Processes[1].HasExited);
        Assert.Equal(StartSetup, transports.Last().Methods());
        await pump.AssertQuiet();
        next.Dispose();
    }

    /// <summary>
    /// Step 3 of <c>check-browserhost-reload</c> without the live browser: a reload that brings no <c>hello</c> fails the tile
    /// (<c>cdpLost</c> with reason <c>helloTimeout</c>, the channel is closed), and a J4 restart then goes through the real
    /// <c>prepareClose</c>: no channel is left, so the host drops it with reason <c>noChannel</c> on <c>info</c> (AD-14), the
    /// Orchestrator resolves the close as <c>dropped</c> and the new root says <c>hello</c>.
    /// </summary>
    [Fact]
    public async Task Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        // The reply of the reload comes late: the clock jump below is safe only after the host handled it (DW-541).
        var next = new FakeTransport { FrameLoaderId = "L2", DelayMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        var pump = new J4Pump(h) { RealPrepareClose = true };
        await pump.Launch();
        var first = transports.Last();
        await NavigateAndSettle(first, "L1");

        var reloadAt = await ReconnectAndReload(h, first, next);
        Assert.Equal(1, Reloads(next));
        h.Time.Advance(reloadAt.AddSeconds(30) - h.Time.GetUtcNow());
        await pump.Feed(3);
        Assert.Equal(new CdpLost(AppId), h.Posted[2]);
        Assert.Equal(AppLifecycleState.Failed, pump.State);
        var lost = await h.WaitLog("cdpLost");
        Assert.Equal(LogLevel.Warn, lost.Level);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
        await Eventually(() => next.Disposed);
        var failedAt = pump.Fed;

        pump.Handle(new RestartApp(AppId));
        var prepare = Assert.Single(pump.Prepares);
        Assert.True(prepare.AppFailed);
        var dropped = await WaitPrepareCloseDropped(h, prepare.CmdId);
        await FeedUntil(h, pump, AppLifecycleState.Foreground);
        transports.Last().PushBinding("__msBridge", HelloPayload);
        var hello = await h.WaitLog("pageHello");

        Assert.Equal("noChannel", DropReason(dropped));
        Assert.Equal(LogLevel.Info, dropped.Level);
        Assert.Equal(new PagePrepareCloseDropped(AppId, prepare.CmdId, "noChannel"), h.Posted[failedAt]);
        Assert.Equal(new CloseResolved(AppId, prepare.CmdId, CloseOutcome.Dropped, "noChannel", AppFailed: true), Assert.Single(pump.Closes));
        Assert.DoesNotContain("Runtime.evaluate", next.Methods());
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
            ],
            pump.States);
        Assert.True(h.Process.HasExited);
        Assert.Equal(1, h.Process.KillCalls);
        Assert.False(h.Launcher.Processes[1].HasExited);
        Assert.Equal(2, h.Launcher.Starts.Count);
        Assert.Equal(false, hello.Data!["webdriver"]);
        Assert.Single(h.Log.Entries, e => e.Msg == "pageHello");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pagePrepareCloseDropped" && e.Level != LogLevel.Info);
        await pump.AssertQuiet();
        next.Dispose();
    }

    [Fact]
    public async Task Document_cdp_lost_of_an_adopted_session_restarts_through_j4_without_reuse()
    {
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        var fresh = new FakeTransport();
        Harness? harness = null;
        var connects = 0;
        using var h = harness = new Harness(connect: (_, _) =>
            Task.FromResult<ICdpTransport?>(Interlocked.Increment(ref connects) == 1 ? harness!.Transport : fresh));
        // The reply of the reload comes late: the clock jump below is safe only after the host handled it (DW-541).
        var next = new FakeTransport { FrameLoaderId = "L2", DelayMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        var orphan = h.AddOrphan();
        var pump = new J4Pump(h, orchestrator);
        h.Host.Probe(probe);
        await h.WaitLog("probeExisting");
        await pump.Feed(1);
        Assert.Equal(AppLifecycleState.Background, pump.State);

        var reloadAt = await ReconnectAndReload(h, h.Transport, next, Renewed);
        h.Time.Advance(reloadAt.AddSeconds(30) - h.Time.GetUtcNow());
        await pump.Feed(2);
        Assert.Equal(new CdpLost(AppId), h.Posted[1]);
        Assert.Equal("helloTimeout", Assert.Single(h.Log.Entries, e => e.Msg == "cdpLost").Data!["reason"]);
        Assert.Equal(AppLifecycleState.Failed, pump.State);

        pump.Handle(new RestartApp(AppId));
        await pump.Feed(6);

        Assert.Equal(AppLifecycleState.Foreground, pump.State);
        Assert.True(orphan.HasExited);
        Assert.Single(h.Launcher.Starts);
        Assert.Equal(StartSetup, fresh.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "startReusedAdopted");
        await pump.AssertQuiet();
        fresh.Dispose();
        next.Dispose();
    }

    [Fact]
    public async Task Document_cdp_lost_of_an_adopted_session_leaves_no_channel_for_a_reusing_start()
    {
        var fresh = new FakeTransport();
        Harness? harness = null;
        var connects = 0;
        using var h = harness = new Harness(connect: (_, _) =>
            Task.FromResult<ICdpTransport?>(Interlocked.Increment(ref connects) == 1 ? harness!.Transport : fresh));
        // The reply of the reload comes late: the clock jump below is safe only after the host handled it (DW-541).
        var next = new FakeTransport { FrameLoaderId = "L2", DelayMethod = "Page.reload" };
        h.Reconnects.Enqueue(next);
        var orphan = await Adopt(h);

        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        h.Time.Advance(reloadAt.AddSeconds(30) - h.Time.GetUtcNow());
        await h.WaitPosted(2);
        Assert.Equal(new CdpLost(AppId), h.Posted[1]);
        Assert.Equal("helloTimeout", Assert.Single(h.Log.Entries, e => e.Msg == "cdpLost").Data!["reason"]);

        // Sesja jest gotowa i ma żywy korzeń, ale po CdpLost z reloadu nie ma kanału: Start idzie ścieżką 6.4.
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(4);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)], h.Posted.Skip(2));
        Assert.True(orphan.HasExited);
        Assert.Single(h.Launcher.Starts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "startReusedAdopted");
        fresh.Dispose();
    }
}
