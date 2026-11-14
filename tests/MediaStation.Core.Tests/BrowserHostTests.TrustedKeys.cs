using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.13 (AD-1, AD-7): prośba strony o zaufany klawisz. Host wykonuje przez CDP tylko klawisze z zamkniętej listy, parami
/// <c>keyDown</c> + <c>keyUp</c>, które nie przeplatają się przy spóźnionych odpowiedziach, a wartość spoza listy nie trafia do logu.
/// </summary>
public partial class BrowserHostTests
{
    private const string DispatchKeyMethod = "Input.dispatchKeyEvent";

    private const string HelloEnvelope = """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""";

    private static string TrustedKeyEnvelope(string key) =>
        JsonSerializer.Serialize(new { v = 1, type = "trustedKey", id = (string?)null, payload = new { key } });

    private static JsonElement[] KeyEvents(FakeTransport transport) =>
        transport.Sent.Where(m => m.GetProperty("method").GetString() == DispatchKeyMethod).ToArray();

    private static string[] KeyEventLabels(FakeTransport transport) =>
        KeyEvents(transport)
            .Select(e => e.GetProperty("params").GetProperty("type").GetString() + " " + e.GetProperty("params").GetProperty("code").GetString())
            .ToArray();

    /// <summary>Pętla odbioru żyje i obsłużyła wszystko, co przyszło przed tą kopertą.</summary>
    private static async Task LoopIsAlive(Harness h)
    {
        var hellos = h.Log.Entries.Count(e => e.Msg == "pageHello");
        h.Transport.PushBinding("__msBridge", HelloEnvelope);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageHello") > hellos);
    }

    private static void AssertEvent(JsonElement sent, params (string Name, object Value)[] expected)
    {
        var parameters = sent.GetProperty("params");
        Assert.Equal(
            expected.Select(p => p.Name).Order(StringComparer.Ordinal),
            parameters.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        foreach (var (name, value) in expected)
        {
            var actual = parameters.GetProperty(name);
            if (value is int number)
            {
                Assert.Equal(number, actual.GetInt32());
            }
            else
            {
                Assert.Equal((string)value, actual.GetString());
            }
        }
    }

    // ── Lista ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Trusted_key_list_holds_exactly_the_keys_of_the_player()
    {
        Assert.Equal(["ArrowLeft", "ArrowRight", "Space"], BrowserHost.TrustedKeys.Keys.Order(StringComparer.Ordinal));
    }

    // AD-1 (ticket 8.5): the key list has two parts that do not overlap; Backspace belongs to the keyboard window alone.
    [Fact]
    public void The_osk_part_of_the_key_list_is_exactly_backspace_and_does_not_overlap_the_page_part()
    {
        Assert.Equal(["Backspace"], BrowserHost.OskKeys.Keys);
        Assert.Empty(BrowserHost.OskKeys.Keys.Intersect(BrowserHost.TrustedKeys.Keys, StringComparer.Ordinal));
        var backspace = BrowserHost.OskKeys["Backspace"];
        Assert.Equal(("Backspace", "Backspace", 8, (string?)null), (backspace.Key, backspace.Code, backspace.Vk, backspace.Text));
    }

    // ── Klawisz z listy ───────────────────────────────────────────────────────

    [Fact]
    public async Task Space_sends_key_down_with_text_and_key_up_without_and_logs_dispatched()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        var dispatched = await h.WaitLog("trustedKeyDispatched");

        var events = KeyEvents(h.Transport);
        Assert.Equal(2, events.Length);
        AssertEvent(events[0], ("type", "keyDown"), ("key", " "), ("code", "Space"), ("windowsVirtualKeyCode", 32), ("nativeVirtualKeyCode", 32), ("modifiers", 0), ("text", " "), ("unmodifiedText", " "));
        AssertEvent(events[1], ("type", "keyUp"), ("key", " "), ("code", "Space"), ("windowsVirtualKeyCode", 32), ("nativeVirtualKeyCode", 32), ("modifiers", 0));

        Assert.Equal(LogLevel.Info, dispatched.Level);
        Assert.Equal("browser", dispatched.Src);
        Assert.Equal(AppId, dispatched.Data!["appId"]);
        Assert.Equal("Space", dispatched.Data["key"]);
        Assert.Equal(2, dispatched.Data.Count);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain("Runtime.enable", h.Transport.Methods());
    }

    [Theory]
    [InlineData("ArrowLeft", 37)]
    [InlineData("ArrowRight", 39)]
    public async Task Arrow_sends_raw_key_down_and_key_up_without_text_and_logs_dispatched(string key, int vk)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope(key));
        var dispatched = await h.WaitLog("trustedKeyDispatched");

        var events = KeyEvents(h.Transport);
        Assert.Equal(2, events.Length);
        AssertEvent(events[0], ("type", "rawKeyDown"), ("key", key), ("code", key), ("windowsVirtualKeyCode", vk), ("nativeVirtualKeyCode", vk), ("modifiers", 0));
        AssertEvent(events[1], ("type", "keyUp"), ("key", key), ("code", key), ("windowsVirtualKeyCode", vk), ("nativeVirtualKeyCode", vk), ("modifiers", 0));
        Assert.Equal(key, dispatched.Data!["key"]);
    }

    // ── Odrzucenia ────────────────────────────────────────────────────────────

    public static TheoryData<string> NotAllowedKeys =>
    [
        "Escape",
        "Backspace",
        "backspace",
        "f",
        "Enter",
        "m",
        "ArrowUp",
        "ArrowDown",
        "space",
        "SPACE",
        "arrowleft",
        "Space ",
        " ",
        "",
        new string('x', 1000),
    ];

    [Theory]
    [MemberData(nameof(NotAllowedKeys))]
    public async Task Key_outside_the_list_is_rejected_without_cdp_and_its_value_stays_out_of_the_log(string key)
    {
        using var h = new Harness();
        await Started(h);
        var methods = h.Transport.Methods().Length;

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope(key));
        var rejected = await h.WaitLog("trustedKeyRejected");
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal("browser", rejected.Src);
        Assert.Equal(AppId, rejected.Data!["appId"]);
        Assert.Equal("notAllowed", rejected.Data["reason"]);
        Assert.Equal(2, rejected.Data.Count);
        Assert.Equal(methods, h.Transport.Methods().Length);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "trustedKeyDispatched" or "trustedKeyDropped" or "pageMessageRejected");
        Assert.Equal(2, h.Posted.Count);
    }

    [Theory]
    [InlineData("""{"v":1,"type":"trustedKey","id":"7","payload":{"key":"Space"}}""", "id")]
    [InlineData("""{"v":1,"type":"trustedKey","id":null,"payload":{}}""", "payload")]
    [InlineData("""{"v":1,"type":"trustedKey","id":null,"payload":{"key":5}}""", "payload")]
    [InlineData("""{"v":1,"type":"trustedKey","id":null,"payload":{"key":null}}""", "payload")]
    [InlineData("""{"v":1,"type":"trustedKey","id":null,"payload":null}""", "payload")]
    public async Task Bad_envelope_is_rejected_with_its_reason_and_sends_nothing(string payload, string reason)
    {
        using var h = new Harness();
        await Started(h);
        var methods = h.Transport.Methods().Length;

        h.Transport.PushBinding("__msBridge", payload);
        var rejected = await h.WaitLog("pageMessageRejected");
        await LoopIsAlive(h);

        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.Equal(methods, h.Transport.Methods().Length);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "trustedKeyDispatched" or "trustedKeyRejected" or "trustedKeyDropped");
    }

    // ── Kolejność ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Pairs_do_not_interleave_with_replies_held_and_the_loop_stays_alive()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = DispatchKeyMethod;

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("ArrowRight"));
        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        await Eventually(() => KeyEvents(h.Transport).Length == 4);

        Assert.Equal(["rawKeyDown ArrowRight", "keyUp ArrowRight", "keyDown Space", "keyUp Space"], KeyEventLabels(h.Transport));
        // Host nie czeka na odpowiedź na pętli, która ją dostarcza.
        await LoopIsAlive(h);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "trustedKeyDispatched");

        h.Transport.ReleaseHeld();
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "trustedKeyDispatched") == 2);
        // Kolejność wpisów nie jest kontraktem: kontynuacje odpowiedzi biegną równolegle.
        Assert.Equal(
            ["ArrowRight", "Space"],
            h.Log.Entries.Where(e => e.Msg == "trustedKeyDispatched").Select(e => (string)e.Data!["key"]!).Order(StringComparer.Ordinal));
    }

    // Para startuje bez `await`, więc jej kolejność trzyma `_sendGate` sesji, gdy zapis trwa.
    [Fact]
    public async Task Pairs_keep_their_order_when_the_first_write_is_pending()
    {
        using var h = new Harness();
        await Started(h);
        var write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Transport.PendingWrite = write.Task;

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("ArrowRight"));
        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        await LoopIsAlive(h);

        Assert.Equal(["rawKeyDown ArrowRight"], KeyEventLabels(h.Transport));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "trustedKeyDispatched");

        write.SetResult();
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "trustedKeyDispatched") == 2);

        Assert.Equal(["rawKeyDown ArrowRight", "keyUp ArrowRight", "keyDown Space", "keyUp Space"], KeyEventLabels(h.Transport));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "trustedKeyDropped");
    }

    [Fact]
    public async Task Each_request_is_one_pair_in_order_of_arrival()
    {
        using var h = new Harness();
        await Started(h);
        const int count = 40;

        for (var i = 0; i < count; i++)
        {
            h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope(i % 2 == 0 ? "ArrowRight" : "ArrowLeft"));
        }

        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "trustedKeyDispatched") == count);

        var expected = Enumerable.Range(0, count).SelectMany(i =>
        {
            var key = i % 2 == 0 ? "ArrowRight" : "ArrowLeft";
            return new[] { $"rawKeyDown {key}", $"keyUp {key}" };
        });
        Assert.Equal(expected, KeyEventLabels(h.Transport));
    }

    // ── Brak kanału i błędy CDP ───────────────────────────────────────────────

    // Na drodze zdarzenia `IsCurrent` sprawdza to samo tuż wcześniej, więc wyścigu ze Stopem nie da się wywołać z transportu. Świeża sesja nie ma kanału.
    [Fact]
    public async Task No_channel_is_dropped_without_a_buffer()
    {
        using var h = new Harness();
        await Started(h);
        var methods = h.Transport.Methods().Length;
        var sessionType = typeof(BrowserHost).GetNestedType("Session", BindingFlags.NonPublic)!;
        var session = Activator.CreateInstance(sessionType, AppId, false);
        var handler = typeof(BrowserHost).GetMethod("OnTrustedKey", BindingFlags.NonPublic | BindingFlags.Instance)!;

        handler.Invoke(h.Host, [session, new PageTrustedKey("Space")]);

        var dropped = await h.WaitLog("trustedKeyDropped");
        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(AppId, dropped.Data!["appId"]);
        Assert.Equal("Space", dropped.Data["key"]);
        Assert.Equal("noChannel", dropped.Data["reason"]);
        Assert.Equal(3, dropped.Data.Count);
        Assert.Equal(methods, h.Transport.Methods().Length);
    }

    [Fact]
    public async Task Cdp_error_reply_is_dropped_once_with_send_failed_without_its_text_and_the_loop_stays_alive()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.FailMethod = DispatchKeyMethod;

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        var dropped = await h.WaitLog("trustedKeyDropped");
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(AppId, dropped.Data!["appId"]);
        Assert.Equal("Space", dropped.Data["key"]);
        Assert.Equal("sendFailed", dropped.Data["reason"]);
        Assert.Equal(3, dropped.Data.Count);
        Assert.DoesNotContain(dropped.Data.Values, value => value is string text && text.Contains("nope", StringComparison.Ordinal));
        Assert.Single(h.Log.Entries, e => e.Msg == "trustedKeyDropped");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "trustedKeyDispatched" or "browserCommandFailed");
        Assert.Equal(2, KeyEvents(h.Transport).Length);
    }

    [Fact]
    public async Task Session_closing_with_the_replies_outstanding_is_dropped_with_send_failed()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = DispatchKeyMethod;
        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("ArrowRight"));
        await Eventually(() => KeyEvents(h.Transport).Length == 2);

        await Drop(h, h.Transport);

        var dropped = await h.WaitLog("trustedKeyDropped");
        Assert.Equal("sendFailed", dropped.Data!["reason"]);
        Assert.Equal("ArrowRight", dropped.Data["key"]);
        Assert.Equal(2, KeyEvents(h.Transport).Length);
    }

    [Theory]
    [InlineData(typeof(ObjectDisposedException))]
    [InlineData(typeof(OperationCanceledException))]
    public async Task Failed_send_is_dropped_with_send_failed(Type thrown)
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = thrown == typeof(ObjectDisposedException) ? new ObjectDisposedException("socket") : new OperationCanceledException();

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        var dropped = await h.WaitLog("trustedKeyDropped");
        h.Transport.SendThrows = null;
        await LoopIsAlive(h);

        Assert.Equal("sendFailed", dropped.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "browserCommandFailed");
    }

    [Fact]
    public async Task Other_send_failure_logs_command_failed_and_the_loop_stays_alive()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.SendThrows = new FormatException("x");

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        var failed = await h.WaitLog("browserCommandFailed");
        h.Transport.SendThrows = null;
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal(AppId, failed.Data!["appId"]);
        Assert.Equal("Space", failed.Data["key"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "trustedKeyDropped");
    }

    // ── Stara sesja i czekanie po reloadzie ───────────────────────────────────

    [Fact]
    public async Task Request_of_a_replaced_session_does_nothing()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: (_, _) =>
        {
            var transport = new FakeTransport { DeliverAfterDispose = true };
            transports.Enqueue(transport);
            return Task.FromResult<ICdpTransport?>(transport);
        });
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        h.Host.Start(new StartApp(8, AppId));
        await h.WaitPosted(4);
        var (stale, current) = (transports.First(), transports.Last());

        var delivered = stale.Delivered;
        stale.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        stale.PushBinding("__msBridge", TrustedKeyEnvelope("Escape"));
        await Eventually(() => stale.Delivered >= delivered + 2);
        await Task.Delay(100, Ct);

        Assert.Empty(KeyEvents(stale));
        Assert.Empty(KeyEvents(current));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "trustedKeyDispatched" or "trustedKeyRejected" or "trustedKeyDropped");

        // Bieżąca sesja działa dalej.
        current.PushBinding("__msBridge", TrustedKeyEnvelope("Space"));
        await h.WaitLog("trustedKeyDispatched");
        Assert.Equal(2, KeyEvents(current).Length);
        Assert.Empty(KeyEvents(stale));
        stale.Close();
        current.Close();
    }

    // Prośba może przyjść ze starego dokumentu, więc czekanie kończy dopiero `hello` nowego.
    [Theory]
    [InlineData("Space", "trustedKeyDispatched")]
    [InlineData("Escape", "trustedKeyRejected")]
    public async Task Request_during_the_wait_after_a_reload_does_not_end_it(string key, string entry)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", TrustedKeyEnvelope(key));
        await h.WaitLog(entry);

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: 2);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageHello" or "pageMessageRejected");
    }
}
