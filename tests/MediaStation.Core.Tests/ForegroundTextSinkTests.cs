using System.Diagnostics;
using MediaStation.App.Platform.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// The <c>foreground</c> text route (AD-8, AD-9, AD-13; ticket 8.7) without Win32: the queue and its one thread, the foreground comparison right before every
/// send, the closed list of reasons of a dropped item, a log without the text, an exception that never leaves the thread, and a no-op after <c>Dispose</c>.
/// The delegates are fakes, so what is checked here is the sink and not <c>SendInput</c> (that is the live test with Notepad in <c>MediaStation.App.Tests</c>).
/// </summary>
public class ForegroundTextSinkTests
{
    private const long Target = 0x2A2A;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Fake delegates of the sink: every call is one entry of <see cref="Calls"/>, in the order the sink made it.</summary>
    private sealed class Rig
    {
        private readonly object _gate = new();
        private readonly List<string> _calls = [];
        private readonly List<TimeSpan> _times = [];
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public Rig(TimeSpan? minGap = null)
        {
            Sink = new ForegroundTextSink(IsForeground, SendText, SendKey, Log, minGap);
        }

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
            }
        }
    }

    private static Rig Started()
    {
        var rig = new Rig();
        rig.Sink.Start();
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
        using var _ = rig.Sink;

        rig.Sink.TypeText(Target, "ą");
        WaitForLog(rig, 1);

        Assert.Equal(["check:2A2A", "text:ą"], rig.Calls);
        Assert.NotEqual(Environment.CurrentManagedThreadId, rig.CallThread);
    }

    [Fact]
    public void A_space_goes_the_same_way_as_a_letter()
    {
        var rig = Started();
        using var _ = rig.Sink;

        rig.Sink.TypeText(Target, " ");
        WaitForLog(rig, 1);

        Assert.Equal(["check:2A2A", "text: "], rig.Calls);
    }

    [Fact]
    public void A_surrogate_pair_is_one_send_with_both_units()
    {
        var rig = Started();
        using var _ = rig.Sink;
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
        using var _ = rig.Sink;

        rig.Sink.EraseBackward(Target);
        WaitForLog(rig, 1);

        Assert.Equal(["check:2A2A", "key:8"], rig.Calls);
        Assert.Equal(0x08, ForegroundTextSink.VkBack);
    }

    [Fact]
    public void Every_send_has_its_own_check_right_before_it_and_the_order_of_calls_is_kept()
    {
        var rig = Started();
        using var _ = rig.Sink;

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
        using var _ = rig.Sink;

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
        using var _ = rig.Sink;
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
        using var _ = rig.Sink;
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
        using var _ = rig.Sink;

        rig.Sink.TypeText(0x99, "a");
        WaitForLog(rig, 1);

        Assert.Equal(["check:99"], rig.Calls);
        Assert.Equal(ForegroundTextSink.ForegroundMismatch, rig.Log.Entries[0].Data!["reason"]);
    }

    [Fact]
    public void Fewer_events_than_needed_is_a_send_failed_warn_for_text_and_for_erase()
    {
        var rig = Started();
        using var _ = rig.Sink;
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
        using var _ = rig.Sink;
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
        using var _ = rig.Sink;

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
        rig.Sink.Dispose();

        Assert.Empty(rig.Calls);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public void A_null_text_is_a_no_op_like_an_empty_one()
    {
        var rig = Started();

        var thrown = Record.Exception(() => rig.Sink.TypeText(Target, null!));
        rig.Sink.Dispose();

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
        rig.Sink.Start();
        using var _ = rig.Sink;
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
        rig.Sink.Start();
        using var _ = rig.Sink;

        var watch = Stopwatch.StartNew();
        rig.Sink.TypeText(Target, "a");
        WaitForLog(rig, 1);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"the first key waited {watch.Elapsed}");
        Assert.Equal(TimeSpan.FromMilliseconds(10), ForegroundTextSink.DefaultMinGap);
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
        rig.Sink.Dispose();

        Assert.True(elapsed < TimeSpan.FromSeconds(2), $"the callers waited {elapsed}");
    }

    [Fact]
    public async Task Dispose_drops_the_items_queued_behind_a_blocked_send()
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

        // Dispose is waiting for the thread that is stuck in the first send: it cannot finish before the release.
        var dispose = Task.Run(rig.Sink.Dispose, TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.False(dispose.IsCompleted, "Dispose returned while the send was still blocked");
        release.Set();
        await dispose.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.True(dispose.IsCompletedSuccessfully, "Dispose did not finish after the send returned");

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
    }

    [Fact]
    public void Dispose_without_start_does_not_throw_and_a_second_start_is_an_error_of_the_caller()
    {
        var never = new Rig();
        Assert.Null(Record.Exception(never.Sink.Dispose));

        var rig = Started();
        using var _ = rig.Sink;
        Assert.Throws<InvalidOperationException>(rig.Sink.Start);
    }

    [Fact]
    public void The_sink_is_the_port_of_the_core()
    {
        Assert.IsAssignableFrom<IForegroundTextSink>(new Rig().Sink);
    }
}
