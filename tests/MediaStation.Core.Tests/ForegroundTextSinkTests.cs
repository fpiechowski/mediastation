using System.Diagnostics;
using MediaStation.App.Platform.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// The <c>foreground</c> text route (AD-8, AD-9, AD-13; tickets 8.7 and 10.9) without Win32: the shared <see cref="InputInjectionQueue"/> and its one thread, the foreground comparison right before every
/// send, the closed list of reasons of a dropped item, a log without the text, an exception that never leaves the thread, and a no-op after <c>Dispose</c>.
/// The delegates are fakes, so what is checked here is the sink and not <c>SendInput</c> (that is the live test with Notepad in <c>MediaStation.App.Tests</c>).
/// </summary>
public class ForegroundTextSinkTests
{
    private const long Target = 0x2A2A;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Fake delegates of the sink: every call is one entry of <see cref="Calls"/>, in the order the sink made it.</summary>
    private sealed class Rig : IDisposable
    {
        private readonly object _gate = new();
        private readonly List<string> _calls = [];
        private readonly List<TimeSpan> _times = [];
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public Rig(TimeSpan? minGap = null)
        {
            Queue = new InputInjectionQueue(Log, minGap);
            Sink = new ForegroundTextSink(Queue, IsForeground, SendText, SendKey, Log);
        }

        /// <summary>The shared queue the sink sends through; a test starts it with <see cref="Start"/>.</summary>
        public InputInjectionQueue Queue { get; }

        /// <summary>Starts the queue (the sink has no thread of its own).</summary>
        public void Start() => Queue.Start();

        /// <summary>Closes the sink, then the queue, as the teardown does.</summary>
        public void Dispose()
        {
            Sink.Dispose();
            Queue.Dispose();
        }

        public string? CallThreadName { get; private set; }

        /// <summary>When each entry of <see cref="Calls"/> was made, on one clock started with the rig.</summary>
        public IReadOnlyList<TimeSpan> Times
        {
            get
            {
                lock (_gate)
                {
                    return _times.ToArray();
                }
            }
        }

        public ForegroundTextSink Sink { get; }

        public RecordingLog Log { get; } = new();

        /// <summary>What <c>isForeground</c> answers; a test sets it before the call it cares about.</summary>
        public Func<long, bool> Foreground { get; set; } = hwnd => hwnd == Target;

        public Func<string, bool> TextResult { get; set; } = _ => true;

        public Func<int, bool> KeyResult { get; set; } = _ => true;

        public int? CallThread { get; private set; }

        public IReadOnlyList<string> Calls
        {
            get
            {
                lock (_gate)
                {
                    return _calls.ToArray();
                }
            }
        }

        private bool IsForeground(long hwnd)
        {
            Record($"check:{hwnd:X}");
            return Foreground(hwnd);
        }

        private bool SendText(string text)
        {
            Record($"text:{text}");
            return TextResult(text);
        }

        private bool SendKey(int vk)
        {
            Record($"key:{vk}");
            return KeyResult(vk);
        }

        private void Record(string call)
        {
            lock (_gate)
            {
                _calls.Add(call);
                _times.Add(_clock.Elapsed);
                CallThread ??= Environment.CurrentManagedThreadId;
                CallThreadName ??= Thread.CurrentThread.Name;
            }
        }
    }

    private static Rig Started()
    {
        var rig = new Rig();
        rig.Start();
        return rig;
    }

    private static bool WaitFor(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < Timeout)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return condition();
    }

    private static void WaitForLog(Rig rig, int entries) => Assert.True(WaitFor(() => rig.Log.Entries.Count >= entries), "the sink did not log in time");

    [Fact]
    public void A_character_is_sent_in_one_call_on_the_thread_of_the_sink_after_the_foreground_check()
    {
        var rig = Started();
        using var _ = rig;

        rig.Sink.TypeText(Target, "ą");
        WaitForLog(rig, 1);

        Assert.Equal(["check:2A2A", "text:ą"], rig.Calls);
        Assert.NotEqual(Environment.CurrentManagedThreadId, rig.CallThread);
        Assert.Equal("input-injection", rig.CallThreadName);
    }

    [Fact]
    public void A_space_goes_the_same_way_as_a_letter()
    {
        var rig = Started();
        using var _ = rig;

        rig.Sink.TypeText(Target, " ");
        WaitForLog(rig, 1);

        Assert.Equal(["check:2A2A", "text: "], rig.Calls);
    }

    [Fact]
    public void A_surrogate_pair_is_one_send_with_both_units()
    {
        var rig = Started();
        using var _ = rig;
        var pair = char.ConvertFromUtf32(0x1F600);

        rig.Sink.TypeText(Target, pair);
        WaitForLog(rig, 1);

        Assert.Equal(2, pair.Length);
        Assert.Equal(["check:2A2A", $"text:{pair}"], rig.Calls);
    }

    [Fact]
    public void Erase_sends_vk_back_after_the_foreground_check()
    {
        var rig = Started();
        using var _ = rig;

        rig.Sink.EraseBackward(Target);
        WaitForLog(rig, 1);

        Assert.Equal(["check:2A2A", "key:8"], rig.Calls);
        Assert.Equal(0x08, ForegroundTextSink.VkBack);
    }

    [Fact]
    public void Every_send_has_its_own_check_right_before_it_and_the_order_of_calls_is_kept()
    {
        var rig = Started();
        using var _ = rig;

        rig.Sink.TypeText(Target, "a");
        rig.Sink.EraseBackward(Target);
        rig.Sink.TypeText(Target, "b");
        WaitForLog(rig, 3);

        Assert.Equal(["check:2A2A", "text:a", "check:2A2A", "key:8", "check:2A2A", "text:b"], rig.Calls);
    }

    [Fact]
    public void Success_is_one_info_per_call_with_the_operation_only_and_no_text()
    {
        var rig = Started();
        using var _ = rig;

        rig.Sink.TypeText(Target, "ż");
        rig.Sink.EraseBackward(Target);
        WaitForLog(rig, 2);

        Assert.All(rig.Log.Entries, entry =>
        {
            Assert.Equal(LogLevel.Info, entry.Level);
            Assert.Equal(ForegroundTextSink.Src, entry.Src);
            Assert.Equal("foregroundTextSent", entry.Msg);
            Assert.Equal(["op"], entry.Data!.Keys);
        });
        Assert.Equal(["type", "erase"], rig.Log.Entries.Select(entry => (string)entry.Data!["op"]!));
    }

    [Fact]
    public void A_foreign_foreground_window_sends_nothing_and_warns_with_the_reason_only()
    {
        var rig = Started();
        using var _ = rig;
        rig.Foreground = _ => false;

        rig.Sink.TypeText(Target, "ś");
        rig.Sink.EraseBackward(Target);
        WaitForLog(rig, 2);

        Assert.Equal(["check:2A2A", "check:2A2A"], rig.Calls);
        Assert.All(rig.Log.Entries, entry =>
        {
            Assert.Equal(LogLevel.Warn, entry.Level);
            Assert.Equal("textInsertDropped", entry.Msg);
            Assert.Equal(["reason"], entry.Data!.Keys);
            Assert.Equal(ForegroundTextSink.ForegroundMismatch, entry.Data["reason"]);
        });
    }

    [Fact]
    public void A_dropped_character_does_not_lose_the_ones_after_it()
    {
        var rig = Started();
        using var _ = rig;
        rig.Foreground = _ => false;
        rig.Sink.TypeText(Target, "a");
        WaitForLog(rig, 1);

        rig.Foreground = hwnd => hwnd == Target;
        rig.Sink.TypeText(Target, "b");
        WaitForLog(rig, 2);

        Assert.Equal(["check:2A2A", "check:2A2A", "text:b"], rig.Calls);
        Assert.Equal(["textInsertDropped", "foregroundTextSent"], rig.Log.Entries.Select(entry => entry.Msg));
    }

    [Fact]
    public void The_handle_given_with_the_call_is_the_one_that_is_checked()
    {
        var rig = Started();
        using var _ = rig;

        rig.Sink.TypeText(0x99, "a");
        WaitForLog(rig, 1);

        Assert.Equal(["check:99"], rig.Calls);
        Assert.Equal(ForegroundTextSink.ForegroundMismatch, rig.Log.Entries[0].Data!["reason"]);
    }

    [Fact]
    public void Fewer_events_than_needed_is_a_send_failed_warn_for_text_and_for_erase()
    {
        var rig = Started();
        using var _ = rig;
        rig.TextResult = _ => false;
        rig.KeyResult = _ => false;

        rig.Sink.TypeText(Target, "ó");
        rig.Sink.EraseBackward(Target);
        WaitForLog(rig, 2);

        Assert.All(rig.Log.Entries, entry =>
        {
            Assert.Equal(LogLevel.Warn, entry.Level);
            Assert.Equal("textInsertDropped", entry.Msg);
            Assert.Equal(["reason"], entry.Data!.Keys);
            Assert.Equal(ForegroundTextSink.SendFailed, entry.Data["reason"]);
        });
    }

    [Fact]
    public void An_exception_of_a_delegate_is_a_send_failed_warn_and_the_thread_lives_on()
    {
        var rig = Started();
        using var _ = rig;
        rig.Foreground = _ => throw new InvalidOperationException("boom");
        rig.Sink.TypeText(Target, "a");
        WaitForLog(rig, 1);

        rig.Foreground = hwnd => hwnd == Target;
        rig.TextResult = _ => throw new InvalidOperationException("boom");
        rig.Sink.TypeText(Target, "b");
        WaitForLog(rig, 2);

        rig.TextResult = _ => true;
        rig.Sink.TypeText(Target, "c");
        WaitForLog(rig, 3);

        Assert.Equal(
            [("textInsertDropped", ForegroundTextSink.SendFailed), ("textInsertDropped", ForegroundTextSink.SendFailed), ("foregroundTextSent", null)],
            rig.Log.Entries.Select(entry => (entry.Msg, entry.Data!.TryGetValue("reason", out var reason) ? (string?)reason : null)));
    }

    [Fact]
    public void No_log_entry_holds_the_typed_text_or_the_key()
    {
        var rig = Started();
        using var _ = rig;

        rig.Sink.TypeText(Target, "ŹŻ");
        WaitForLog(rig, 1);
        rig.Foreground = _ => false;
        rig.Sink.TypeText(Target, "ŹŻ");
        rig.Sink.EraseBackward(Target);
        WaitForLog(rig, 3);

        var logged = string.Join("|", rig.Log.Entries.SelectMany(entry => new[] { entry.Msg }.Concat((entry.Data?.Values ?? []).Select(value => value?.ToString() ?? string.Empty))));
        Assert.DoesNotContain("Ź", logged, StringComparison.Ordinal);
        Assert.DoesNotContain("Ż", logged, StringComparison.Ordinal);
        Assert.DoesNotContain("VK", logged, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_empty_text_sends_nothing_and_logs_nothing()
    {
        var rig = Started();

        rig.Sink.TypeText(Target, string.Empty);
        rig.Dispose();

        Assert.Empty(rig.Calls);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public void A_null_text_is_a_no_op_like_an_empty_one()
    {
        var rig = Started();

        var thrown = Record.Exception(() => rig.Sink.TypeText(Target, null!));
        rig.Dispose();

        Assert.Null(thrown);
        Assert.Empty(rig.Calls);
        Assert.Empty(rig.Log.Entries);
    }

    /// <summary>
    /// DW-247 (review of ticket 8.7): a backlog behind a blocked send goes out with the least gap between two sends, and the gap is waited before the foreground
    /// check, so the check still stands right before the send it guards.
    /// </summary>
    [Fact]
    public void A_backlog_is_sent_with_the_least_gap_waited_before_each_check()
    {
        var gap = TimeSpan.FromMilliseconds(80);
        var rig = new Rig(gap);
        rig.Start();
        using var _ = rig;
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        rig.TextResult = text =>
        {
            if (text == "a")
            {
                entered.Set();
                release.Wait(Timeout);
            }

            return true;
        };

        rig.Sink.TypeText(Target, "a");
        Assert.True(entered.Wait(Timeout, TestContext.Current.CancellationToken), "the first send did not start");
        rig.Sink.TypeText(Target, "b");
        rig.Sink.EraseBackward(Target);
        rig.Sink.TypeText(Target, "c");
        release.Set();
        WaitForLog(rig, 4);

        Assert.Equal(["check:2A2A", "text:a", "check:2A2A", "text:b", "check:2A2A", "key:8", "check:2A2A", "text:c"], rig.Calls);
        var times = rig.Times;
        var tolerance = TimeSpan.FromMilliseconds(5);
        for (var send = 3; send < times.Count; send += 2)
        {
            Assert.True(times[send - 1] - times[send - 2] >= gap - tolerance, $"the check of send {send / 2} came {times[send - 1] - times[send - 2]} after the previous send");
            Assert.True(times[send] - times[send - 2] >= gap - tolerance, $"send {send / 2} came {times[send] - times[send - 2]} after the previous send");
        }
    }

    [Fact]
    public void A_key_after_a_pause_longer_than_the_gap_does_not_wait()
    {
        var rig = new Rig(TimeSpan.FromSeconds(5));
        rig.Start();
        using var _ = rig;

        var watch = Stopwatch.StartNew();
        rig.Sink.TypeText(Target, "a");
        WaitForLog(rig, 1);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"the first key waited {watch.Elapsed}");
        Assert.Equal(TimeSpan.FromMilliseconds(10), InputInjectionQueue.DefaultMinGap);
    }

    /// <summary>
    /// The contract between the adapter and the queue (DW-247): the gap restarts after a send that was tried (also one that failed), and not after an item that the
    /// foreground gate rejected, so a rejected click never delays the next real send.
    /// </summary>
    [Fact]
    public void An_item_rejected_by_the_gate_does_not_restart_the_gap_and_a_failed_send_does()
    {
        var gap = TimeSpan.FromMilliseconds(300);
        var rig = new Rig(gap);
        rig.Start();
        using var _ = rig;

        // a is sent; b (another handle) is rejected by the gate; c follows the rejected b at once, measured from a, not from b.
        rig.Foreground = hwnd => hwnd != 0x99;
        rig.Sink.TypeText(Target, "a");
        rig.Sink.TypeText(0x99, "b");
        rig.Sink.TypeText(Target, "c");
        WaitForLog(rig, 3);

        var texts = rig.Calls.Select((call, index) => (call, at: rig.Times[index])).Where(entry => entry.call.StartsWith("text:", StringComparison.Ordinal)).ToArray();
        var checks = rig.Calls.Select((call, index) => (call, at: rig.Times[index])).Where(entry => entry.call.StartsWith("check:", StringComparison.Ordinal)).ToArray();
        Assert.Equal(["text:a", "text:c"], texts.Select(entry => entry.call));

        // The check of the rejected b came a gap after a; the send of c came right after that check, not another gap later.
        Assert.True(checks[1].at - texts[0].at >= gap - TimeSpan.FromMilliseconds(10), $"the rejected item ran {checks[1].at - texts[0].at} after the send");
        Assert.True(texts[1].at - checks[1].at < gap / 2, $"the send after a rejected item waited {texts[1].at - checks[1].at}");
    }

    [Fact]
    public void A_send_that_failed_still_restarts_the_gap()
    {
        var gap = TimeSpan.FromMilliseconds(200);
        var rig = new Rig(gap);
        rig.Start();
        using var _ = rig;
        rig.TextResult = text => text != "a";

        rig.Sink.TypeText(Target, "a");
        rig.Sink.TypeText(Target, "b");
        WaitForLog(rig, 2);

        var times = rig.Calls.Select((call, index) => (call, at: rig.Times[index])).Where(entry => entry.call.StartsWith("text:", StringComparison.Ordinal)).ToArray();
        Assert.Equal(["text:a", "text:b"], times.Select(entry => entry.call));
        Assert.True(times[1].at - times[0].at >= gap - TimeSpan.FromMilliseconds(10), $"the send after a failed one came {times[1].at - times[0].at} later");
    }

    [Fact]
    public void A_send_that_threw_still_restarts_the_gap()
    {
        // A SendInput that threw may have injected part of its events, so the next send still keeps the gap (Review 10.9).
        var gap = TimeSpan.FromMilliseconds(200);
        var rig = new Rig(gap);
        rig.Start();
        using var _ = rig;
        rig.TextResult = text => text == "a" ? throw new InvalidOperationException("boom") : true;

        rig.Sink.TypeText(Target, "a");
        rig.Sink.TypeText(Target, "b");
        WaitForLog(rig, 2);

        var times = rig.Calls.Select((call, index) => (call, at: rig.Times[index])).Where(entry => entry.call.StartsWith("text:", StringComparison.Ordinal)).ToArray();
        Assert.Equal(["text:a", "text:b"], times.Select(entry => entry.call));
        Assert.True(times[1].at - times[0].at >= gap - TimeSpan.FromMilliseconds(10), $"the send after one that threw came {times[1].at - times[0].at} later");
    }

    [Fact]
    public void Calls_only_queue_and_never_wait_for_a_blocked_send()
    {
        var rig = Started();
        using var release = new ManualResetEventSlim();
        rig.TextResult = _ =>
        {
            release.Wait(Timeout);
            return true;
        };

        var watch = Stopwatch.StartNew();
        rig.Sink.TypeText(Target, "a");
        rig.Sink.TypeText(Target, "b");
        rig.Sink.EraseBackward(Target);
        var elapsed = watch.Elapsed;
        release.Set();
        rig.Dispose();

        Assert.True(elapsed < TimeSpan.FromSeconds(2), $"the callers waited {elapsed}");
    }

    [Fact]
    public void Dispose_drops_the_items_queued_behind_a_blocked_send_without_waiting_for_the_thread()
    {
        var rig = Started();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        rig.TextResult = _ =>
        {
            entered.Set();
            release.Wait(Timeout);
            return true;
        };

        rig.Sink.TypeText(Target, "a");
        Assert.True(entered.Wait(Timeout, TestContext.Current.CancellationToken), "the first send did not start");
        rig.Sink.TypeText(Target, "b");
        rig.Sink.EraseBackward(Target);

        // The sink has no thread of its own to wait for: Dispose returns while the send is still blocked (the one wait belongs to the queue).
        var watch = Stopwatch.StartNew();
        rig.Sink.Dispose();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"Dispose of the sink waited {watch.Elapsed}");
        release.Set();
        rig.Queue.Dispose();

        Assert.Equal(["check:2A2A", "text:a"], rig.Calls);
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal("foregroundTextSent", entry.Msg);
        Assert.Equal("type", entry.Data!["op"]);
    }

    [Fact]
    public void After_dispose_a_call_is_a_no_op_and_dispose_twice_is_safe()
    {
        var rig = Started();
        rig.Sink.Dispose();

        var thrown = Record.Exception(() =>
        {
            rig.Sink.TypeText(Target, "a");
            rig.Sink.EraseBackward(Target);
            rig.Sink.Dispose();
        });

        Assert.Null(thrown);
        Thread.Sleep(100);
        Assert.Empty(rig.Calls);
        Assert.Empty(rig.Log.Entries);
        rig.Queue.Dispose();
    }

    [Fact]
    public void A_closed_sink_does_not_close_the_queue_for_the_other_producer()
    {
        var rig = Started();
        rig.Sink.Dispose();
        var sent = new ManualResetEventSlim();

        rig.Queue.Enqueue(() =>
        {
            sent.Set();
            return true;
        });

        Assert.True(sent.Wait(Timeout, TestContext.Current.CancellationToken), "the queue did not run the item of another producer");
        rig.Queue.Dispose();
    }

    [Fact]
    public void The_sink_is_the_port_of_the_core()
    {
        using var rig = new Rig();
        Assert.IsAssignableFrom<IForegroundTextSink>(rig.Sink);
    }
}
