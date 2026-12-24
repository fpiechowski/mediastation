using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.4 (AD-1, AD-7, AD-9, AD-14): <c>osk{active}</c> goes to the page like every <c>SendPage*</c> (levels of an undelivered one by <c>adoptionPending</c>),
/// and a character of the keyboard goes through CDP <c>Input.insertText</c> without a trace of its text anywhere.
/// </summary>
public partial class BrowserHostTests
{
    private const string InsertTextMethod = "Input.insertText";

    /// <summary>A marker that would show up in a log entry if the host ever logged the typed text.</summary>
    private const string TypedMarker = "zqxj";

    private static SendPageOsk SendOskCommand(long cmdId = 21, bool active = true, bool adoptionPending = false) => new(cmdId, AppId, active, adoptionPending);

    private static JsonElement[] InsertTexts(FakeTransport transport) =>
        transport.Sent.Where(m => m.GetProperty("method").GetString() == InsertTextMethod).ToArray();

    private static async Task<LogEntry> WaitOskDropped(Harness h, long cmdId)
    {
        await Eventually(() => h.Log.Entries.Any(e => e.Msg == "pageOskDropped" && Equals(e.Data!["cmdId"], cmdId)));
        return h.Log.Entries.First(e => e.Msg == "pageOskDropped" && Equals(e.Data!["cmdId"], cmdId));
    }

    // ── osk{active} to the page ───────────────────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Osk_command_sends_an_osk_envelope_with_the_o_infix_and_logs_delivered(bool active)
    {
        using var h = new Harness();
        await Started(h);

        h.Host.SendOsk(SendOskCommand(active: active));
        var delivered = await h.WaitLog("pageOskDelivered");

        var evaluate = Assert.Single(Evaluates(h.Transport));
        var envelope = EnvelopeOf(evaluate);
        Assert.Equal(PageProtocol.OskType, envelope.GetProperty("type").GetString());
        Assert.Equal(active, envelope.GetProperty("payload").GetProperty("active").GetBoolean());
        Assert.EndsWith("-o21", envelope.GetProperty("id").GetString(), StringComparison.Ordinal);
        Assert.Equal(LogLevel.Info, delivered.Level);
        Assert.Equal(AppId, delivered.Data!["appId"]);
        Assert.Equal(active, delivered.Data["active"]);
    }

    /// <summary>With <c>adoptionPending</c> an <c>osk</c> that does not reach the page is <c>info</c> with <c>reason: adoptionPending</c>; an answer of a live page keeps its warning.</summary>
    [Theory]
    [InlineData("noSession", true, "Info", "adoptionPending")]
    [InlineData("noChannel", true, "Info", "adoptionPending")]
    [InlineData("noRuntime", true, "Info", "adoptionPending")]
    [InlineData("sendFailed", true, "Info", "adoptionPending")]
    [InlineData("version", true, "Warn", "version")]
    [InlineData("error", true, "Warn", "error")]
    [InlineData("exception", true, "Warn", "exception")]
    [InlineData("unhandled", true, "Warn", "unhandled")]
    [InlineData("noSession", false, "Warn", "noSession")]
    [InlineData("noChannel", false, "Warn", "noChannel")]
    [InlineData("noRuntime", false, "Warn", "noRuntime")]
    [InlineData("sendFailed", false, "Warn", "sendFailed")]
    public async Task Osk_drop_with_adoption_pending_is_info_only_when_the_page_was_not_reached(string result, bool adoptionPending, string level, string reason)
    {
        using var h = new Harness();
        var posted = await ArrangeDelivery(h, result);

        h.Host.SendOsk(SendOskCommand(adoptionPending: adoptionPending));
        var dropped = await WaitOskDropped(h, 21);

        Assert.Equal(level, dropped.Level.ToString());
        Assert.Equal(reason, DropReason(dropped));
        Assert.Equal(AppId, dropped.Data!["appId"]);
        Assert.Equal(5, dropped.Data.Count);
        Assert.Equal(result, dropped.Data["result"]);
        await Task.Delay(50, Ct);
        Assert.Equal(posted, h.Posted.Count);
    }

    // ── TextSink web ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Insert_text_sends_exactly_one_insert_text_with_the_character_and_logs_nothing_about_it()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.InsertText(AppId, TypedMarker);
        await Eventually(() => InsertTexts(h.Transport).Length == 1);

        var sent = Assert.Single(InsertTexts(h.Transport));
        var parameters = sent.GetProperty("params");
        Assert.Equal(["text"], parameters.EnumerateObject().Select(p => p.Name));
        Assert.Equal(TypedMarker, parameters.GetProperty("text").GetString());
        await Task.Delay(50, Ct);
        AssertNoLogHoldsTheText(h);
    }

    [Fact]
    public async Task Insert_text_keeps_the_order_of_the_calls()
    {
        using var h = new Harness();
        await Started(h);

        foreach (var letter in "abcdef")
        {
            h.Host.InsertText(AppId, letter.ToString());
        }

        await Eventually(() => InsertTexts(h.Transport).Length == 6);
        Assert.Equal(
            ["a", "b", "c", "d", "e", "f"],
            InsertTexts(h.Transport).Select(sent => sent.GetProperty("params").GetProperty("text").GetString()));
    }

    [Theory]
    [InlineData("noSession")]
    [InlineData("noChannel")]
    [InlineData("sendFailed")]
    public async Task Insert_text_without_a_session_a_channel_or_a_reply_is_one_warn_without_the_text(string reason)
    {
        using var h = new Harness();
        if (reason == "noChannel")
        {
            h.Reconnects.Enqueue(new FakeTransport());
            await Started(h);
            await Drop(h, h.Transport);
        }
        else if (reason == "sendFailed")
        {
            await Started(h);
            h.Transport.FailMethod = InsertTextMethod;
        }

        h.Host.InsertText(AppId, TypedMarker);
        var dropped = await h.WaitLog("textInsertDropped");

        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(reason, dropped.Data!["reason"]);
        Assert.Equal(AppId, dropped.Data["appId"]);
        Assert.Equal(2, dropped.Data.Count);
        await Task.Delay(50, Ct);
        AssertNoLogHoldsTheText(h);
        Assert.Single(h.Log.Entries, entry => entry.Msg == "textInsertDropped");
    }

    // ── The renderer does not answer (ticket 8.8, DW-237) ─────────────────────

    [Fact]
    public async Task Insert_text_without_a_reply_is_cancelled_after_two_seconds_and_logged_as_a_timeout_without_the_text()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = InsertTextMethod;

        h.Host.InsertText(AppId, TypedMarker);
        await Eventually(() => InsertTexts(h.Transport).Length == 1);
        h.Time.Advance(TimeSpan.FromMilliseconds(1_900));
        await Task.Delay(50, Ct);
        Assert.DoesNotContain(h.Log.Entries, entry => entry.Msg == "textInsertDropped");

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        var dropped = await h.WaitLog("textInsertDropped");

        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal("timeout", dropped.Data!["reason"]);
        Assert.Equal(AppId, dropped.Data["appId"]);
        Assert.Equal(2, dropped.Data.Count);

        // The answer that comes after the deadline changes nothing.
        h.Transport.ReleaseHeld();
        await Task.Delay(50, Ct);
        Assert.Single(h.Log.Entries, entry => entry.Msg == "textInsertDropped");
        AssertNoLogHoldsTheText(h);
    }

    [Fact]
    public async Task A_reply_within_two_seconds_is_not_a_timeout()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = InsertTextMethod;

        var due = h.Time.GetUtcNow() + TimeSpan.FromSeconds(2);
        h.Host.InsertText(AppId, TypedMarker);
        await Eventually(() => h.Transport.HeldCount == 1);
        Assert.True(h.Time.HasActiveTimerDueAt(due)); // the barrier below is not empty
        h.Time.Advance(TimeSpan.FromMilliseconds(1_900));
        // The answer comes late in real time, as under load. The host disposes its 2 s timer only after it took the answer (DW-583).
        _ = Task.Delay(h.Transport.ReplyDelay, Ct).ContinueWith(_ => h.Transport.ReleaseHeld(), TaskScheduler.Default);
        await Eventually(() => !h.Time.HasActiveTimerDueAt(due));
        h.Time.Advance(TimeSpan.FromSeconds(5));
        await Task.Delay(50, Ct);

        Assert.DoesNotContain(h.Log.Entries, entry => entry.Msg == "textInsertDropped");
    }

    [Fact]
    public async Task Delete_backward_without_a_reply_is_cancelled_after_two_seconds_as_one_timeout_for_the_pair()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.HoldMethod = DispatchKeyMethod;

        h.Host.DeleteBackward(AppId);
        await Eventually(() => KeyEvents(h.Transport).Length == 2);
        h.Time.Advance(TimeSpan.FromMilliseconds(1_900));
        await Task.Delay(50, Ct);
        Assert.DoesNotContain(h.Log.Entries, entry => entry.Msg == "textInsertDropped");

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        var dropped = await h.WaitLog("textInsertDropped");
        await Task.Delay(50, Ct);

        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal("timeout", dropped.Data!["reason"]);
        Assert.Equal(2, dropped.Data.Count);
        Assert.Single(h.Log.Entries, entry => entry.Msg == "textInsertDropped");
    }

    [Fact]
    public async Task The_deadline_does_not_cancel_a_send_waiting_for_the_session_gate_so_no_half_of_a_deletion_is_lost()
    {
        using var h = new Harness();
        await Started(h);
        var write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Transport.PendingWrite = write.Task;

        // A slow socket: the character holds the session's send gate, and both halves of the deletion wait behind it.
        h.Host.InsertText(AppId, TypedMarker);
        await Eventually(() => InsertTexts(h.Transport).Length == 1);
        h.Host.DeleteBackward(AppId);
        h.Time.Advance(TimeSpan.FromSeconds(2));
        await Eventually(() => h.Log.Entries.Count(entry => entry.Msg == "textInsertDropped") == 2);
        Assert.All(h.Log.Entries.Where(entry => entry.Msg == "textInsertDropped"), entry => Assert.Equal("timeout", entry.Data!["reason"]));
        Assert.Empty(KeyEvents(h.Transport));

        // The write ends: the deletion still goes out whole, rawKeyDown and keyUp, and nothing more is logged.
        h.Transport.PendingWrite = null;
        write.SetResult();
        await Eventually(() => KeyEvents(h.Transport).Length == 2);
        await Task.Delay(50, Ct);
        Assert.Equal(2, h.Log.Entries.Count(entry => entry.Msg == "textInsertDropped"));
        Assert.DoesNotContain(h.Log.Entries, entry => entry.Msg == "textInsertFailed");
        AssertNoLogHoldsTheText(h);
    }

    [Fact]
    public async Task A_failed_send_stays_send_failed_and_is_not_taken_for_a_timeout()
    {
        using var h = new Harness();
        await Started(h);
        h.Transport.FailMethod = InsertTextMethod;

        h.Host.InsertText(AppId, TypedMarker);
        var dropped = await h.WaitLog("textInsertDropped");

        Assert.Equal("sendFailed", dropped.Data!["reason"]);
    }

    [Fact]
    public async Task A_space_goes_through_insert_text_as_one_character_and_not_as_a_key_event()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.InsertText(AppId, " ");
        await Eventually(() => InsertTexts(h.Transport).Length == 1);

        var parameters = Assert.Single(InsertTexts(h.Transport)).GetProperty("params");
        Assert.Equal(["text"], parameters.EnumerateObject().Select(p => p.Name));
        Assert.Equal(" ", parameters.GetProperty("text").GetString());
        Assert.Empty(KeyEvents(h.Transport));
    }

    // ── "Usuń": DeleteBackward (ticket 8.5, AD-1) ─────────────────────────────

    private static string[] SentInputLabels(FakeTransport transport) =>
        transport.Sent
            .Where(m => m.GetProperty("method").GetString() is InsertTextMethod or DispatchKeyMethod)
            .Select(m =>
            {
                var parameters = m.GetProperty("params");
                return m.GetProperty("method").GetString() == InsertTextMethod
                    ? "insertText " + parameters.GetProperty("text").GetString()
                    : parameters.GetProperty("type").GetString() + " " + parameters.GetProperty("code").GetString();
            })
            .ToArray();

    [Fact]
    public async Task Delete_backward_sends_one_raw_key_down_and_one_key_up_of_backspace_without_text_and_logs_nothing()
    {
        using var h = new Harness();
        await Started(h);
        var logged = h.Log.Entries.Count;

        h.Host.DeleteBackward(AppId);
        await Eventually(() => KeyEvents(h.Transport).Length == 2);

        var events = KeyEvents(h.Transport);
        AssertEvent(events[0], ("type", "rawKeyDown"), ("key", "Backspace"), ("code", "Backspace"), ("windowsVirtualKeyCode", 8), ("nativeVirtualKeyCode", 8), ("modifiers", 0));
        AssertEvent(events[1], ("type", "keyUp"), ("key", "Backspace"), ("code", "Backspace"), ("windowsVirtualKeyCode", 8), ("nativeVirtualKeyCode", 8), ("modifiers", 0));
        Assert.DoesNotContain("Runtime.enable", h.Transport.Methods());
        await Task.Delay(50, Ct);
        Assert.Equal(logged, h.Log.Entries.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg.StartsWith("trustedKey", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("noSession")]
    [InlineData("noChannel")]
    [InlineData("sendFailed")]
    public async Task Delete_backward_without_a_session_a_channel_or_a_reply_is_one_warn_without_a_trusted_key_entry(string reason)
    {
        using var h = new Harness();
        if (reason == "noChannel")
        {
            h.Reconnects.Enqueue(new FakeTransport());
            await Started(h);
            await Drop(h, h.Transport);
        }
        else if (reason == "sendFailed")
        {
            await Started(h);
            h.Transport.FailMethod = DispatchKeyMethod;
        }

        h.Host.DeleteBackward(AppId);
        var dropped = await h.WaitLog("textInsertDropped");

        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(reason, dropped.Data!["reason"]);
        Assert.Equal(AppId, dropped.Data["appId"]);
        Assert.Equal(2, dropped.Data.Count);
        await Task.Delay(50, Ct);
        Assert.Single(h.Log.Entries, entry => entry.Msg == "textInsertDropped");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg.StartsWith("trustedKey", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_character_a_deletion_and_a_character_go_out_in_the_order_of_the_calls_and_the_backspace_pair_is_not_split()
    {
        using var h = new Harness();
        await Started(h);

        h.Host.InsertText(AppId, "a");
        h.Host.DeleteBackward(AppId);
        h.Host.InsertText(AppId, "b");
        await Eventually(() => SentInputLabels(h.Transport).Length == 4);

        Assert.Equal(["insertText a", "rawKeyDown Backspace", "keyUp Backspace", "insertText b"], SentInputLabels(h.Transport));
    }

    // The calls start the sends synchronously, so a write that is still pending holds the queue in the order the calls came.
    [Fact]
    public async Task The_order_of_characters_and_deletions_holds_while_the_first_write_is_pending()
    {
        using var h = new Harness();
        await Started(h);
        var write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Transport.PendingWrite = write.Task;

        h.Host.InsertText(AppId, "a");
        h.Host.DeleteBackward(AppId);
        h.Host.InsertText(AppId, "b");
        h.Host.DeleteBackward(AppId);
        Assert.Equal(["insertText a"], SentInputLabels(h.Transport));

        write.SetResult();
        await Eventually(() => SentInputLabels(h.Transport).Length == 6);

        Assert.Equal(
            ["insertText a", "rawKeyDown Backspace", "keyUp Backspace", "insertText b", "rawKeyDown Backspace", "keyUp Backspace"],
            SentInputLabels(h.Transport));
    }

    [Fact]
    public async Task A_page_cannot_reach_delete_backward_a_trusted_key_request_for_backspace_is_rejected_without_cdp()
    {
        using var h = new Harness();
        await Started(h);
        var methods = h.Transport.Methods().Length;

        h.Transport.PushBinding("__msBridge", TrustedKeyEnvelope("Backspace"));
        var rejected = await h.WaitLog("trustedKeyRejected");
        await LoopIsAlive(h);

        Assert.Equal("notAllowed", rejected.Data!["reason"]);
        Assert.Equal(methods, h.Transport.Methods().Length);
        Assert.Empty(KeyEvents(h.Transport));
    }

    [Fact]
    public void Missing_web_text_sink_logs_a_deletion_as_one_warn_without_text_and_does_not_throw()
    {
        var log = new RecordingLog();
        var sink = new MediaStation.App.Hosts.MissingWebTextSink(log);

        var thrown = Record.Exception(() => sink.DeleteBackward("netflix"));

        Assert.Null(thrown);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("textInsertDropped", entry.Msg);
        Assert.Equal(["appId", "reason"], entry.Data!.Keys);
        Assert.Equal("noTextSink", entry.Data["reason"]);
    }

    [Fact]
    public void Missing_web_text_sink_is_one_warn_without_the_text_and_does_not_throw()
    {
        var log = new RecordingLog();
        var sink = new MediaStation.App.Hosts.MissingWebTextSink(log);

        var thrown = Record.Exception(() => sink.InsertText("netflix", "x"));

        Assert.Null(thrown);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("textInsertDropped", entry.Msg);
        Assert.Equal(["appId", "reason"], entry.Data!.Keys);
        Assert.Equal("netflix", entry.Data["appId"]);
        Assert.Equal("noTextSink", entry.Data["reason"]);
        Assert.DoesNotContain(log.Entries, e => e.Msg == "x" || e.Data!.Values.Any(v => v is "x"));
    }

    private static void AssertNoLogHoldsTheText(Harness h) =>
        Assert.DoesNotContain(
            h.Log.Entries,
            entry => entry.Msg.Contains(TypedMarker, StringComparison.Ordinal)
                || entry.Data is { } data && data.Values.Any(value => value is string text && text.Contains(TypedMarker, StringComparison.Ordinal)));

    // AD-1: Input.insertText only for the text sink of the keyboard, in one host file.
    [Fact]
    public void Insert_text_literal_is_in_exactly_one_app_source_file_exactly_once()
    {
        const string literal = "\"Input.insertText\"";
        var src = Path.Combine(RepoRoot(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (File: f, Count: File.ReadAllText(f).Split(literal).Length - 1))
            .Where(hit => hit.Count > 0)
            .ToList();

        var (file, count) = Assert.Single(hits);
        Assert.Equal("BrowserHost.TextSink.cs", Path.GetFileName(file));
        Assert.Equal(1, count);
    }
}
