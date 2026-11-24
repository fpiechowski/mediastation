using System.Diagnostics;
using MediaStation.App.Platform.Input;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// The shared <c>SendInput</c> queue (AD-8, AD-9; ticket 10.9, DW-247, DW-251) without Win32: one order of calls and one thread for every producer, the least gap
/// between two sends that really happened, an item that throws costing only itself, and one bounded wait in <c>Dispose</c> with a <c>warn</c> when it runs out.
/// The items are fakes, so what is checked here is the queue and not <c>SendInput</c>.
/// </summary>
public class InputInjectionQueueTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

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

    /// <summary>One entry per run of an item: its name, when it ran on the clock of the rig, and the thread that ran it.</summary>
    private sealed class Runs
    {
        private readonly object _gate = new();
        private readonly List<(string Name, TimeSpan At, string? Thread)> _runs = [];
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public IReadOnlyList<(string Name, TimeSpan At, string? Thread)> All
        {
            get
            {
                lock (_gate)
                {
                    return _runs.ToArray();
                }
            }
        }

        /// <summary>An item that records itself and answers whether a send was tried.</summary>
        public Func<bool> Item(string name, bool sent = true) => () =>
        {
            lock (_gate)
            {
                _runs.Add((name, _clock.Elapsed, Thread.CurrentThread.Name));
            }

            return sent;
        };
    }

    [Fact]
    public void Items_of_two_threads_run_in_the_order_of_the_calls_on_one_thread_with_the_gap_between_them()
    {
        var gap = TimeSpan.FromMilliseconds(60);
        var runs = new Runs();
        using var queue = new InputInjectionQueue(new RecordingLog(), gap);
        queue.Start();

        // A SendKey of one producer and a character of the other, called one after another from two threads in a known order.
        var names = new[] { "key-1", "char-1", "key-2", "char-2", "key-3", "char-3" };
        for (var index = 0; index < names.Length; index++)
        {
            var name = names[index];
            var producer = new Thread(() => queue.Enqueue(runs.Item(name)));
            producer.Start();
            producer.Join();
        }

        Assert.True(WaitFor(() => runs.All.Count == names.Length), "the queue did not run every item");
        var all = runs.All;
        Assert.Equal(names, all.Select(run => run.Name));
        Assert.All(all, run => Assert.Equal("input-injection", run.Thread));
        var tolerance = TimeSpan.FromMilliseconds(5);
        for (var index = 1; index < all.Count; index++)
        {
            Assert.True(all[index].At - all[index - 1].At >= gap - tolerance, $"item {index} ran {all[index].At - all[index - 1].At} after the previous one");
        }
    }

    [Fact]
    public void An_item_that_sent_nothing_does_not_restart_the_gap()
    {
        var gap = TimeSpan.FromMilliseconds(300);
        var runs = new Runs();
        using var queue = new InputInjectionQueue(new RecordingLog(), gap);
        queue.Start();

        queue.Enqueue(runs.Item("sent"));
        queue.Enqueue(runs.Item("rejected", sent: false));
        queue.Enqueue(runs.Item("after-rejected"));

        Assert.True(WaitFor(() => runs.All.Count == 3), "the queue did not run every item");
        var all = runs.All;
        Assert.Equal(["sent", "rejected", "after-rejected"], all.Select(run => run.Name));
        Assert.True(all[1].At - all[0].At >= gap - TimeSpan.FromMilliseconds(5), "the item after a send did not wait the gap");

        // The rejected item sent nothing, so the next item is measured from the send before it and has already waited long enough.
        Assert.True(all[2].At - all[1].At < gap / 2, $"the item after a rejected one waited {all[2].At - all[1].At}");
    }

    [Fact]
    public void The_first_item_does_not_wait_for_the_gap()
    {
        var runs = new Runs();
        using var queue = new InputInjectionQueue(new RecordingLog(), TimeSpan.FromSeconds(5));
        queue.Start();

        var watch = Stopwatch.StartNew();
        queue.Enqueue(runs.Item("a"));

        Assert.True(WaitFor(() => runs.All.Count == 1), "the first item did not run");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"the first item waited {watch.Elapsed}");
        Assert.Equal(TimeSpan.FromMilliseconds(10), InputInjectionQueue.DefaultMinGap);
        Assert.Equal(TimeSpan.FromSeconds(10), InputInjectionQueue.DefaultShutdownTimeout);
    }

    [Fact]
    public void An_item_that_throws_costs_only_itself()
    {
        var runs = new Runs();
        var log = new RecordingLog();
        using var queue = new InputInjectionQueue(log, TimeSpan.Zero);
        queue.Start();

        queue.Enqueue(() => throw new InvalidOperationException("boom"));
        queue.Enqueue(runs.Item("after"));

        Assert.True(WaitFor(() => runs.All.Count == 1), "the thread did not survive an item that threw");
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Enqueue_never_waits_for_a_blocked_item()
    {
        var log = new RecordingLog();
        using var release = new ManualResetEventSlim();
        using var queue = new InputInjectionQueue(log, TimeSpan.Zero);
        queue.Start();
        queue.Enqueue(() =>
        {
            release.Wait(Timeout);
            return true;
        });

        var watch = Stopwatch.StartNew();
        queue.Enqueue(() => true);
        queue.Enqueue(() => true);
        var elapsed = watch.Elapsed;
        release.Set();

        Assert.True(elapsed < TimeSpan.FromSeconds(2), $"the callers waited {elapsed}");
    }

    [Fact]
    public void Dispose_with_a_hung_item_returns_after_the_budget_with_one_warn()
    {
        var budget = TimeSpan.FromMilliseconds(200);
        var log = new RecordingLog();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var queue = new InputInjectionQueue(log, TimeSpan.Zero, budget);
        queue.Start();
        queue.Enqueue(() =>
        {
            entered.Set();
            release.Wait(Timeout);
            return true;
        });
        Assert.True(entered.Wait(Timeout, TestContext.Current.CancellationToken), "the hung item did not start");

        var watch = Stopwatch.StartNew();
        queue.Dispose();
        var elapsed = watch.Elapsed;
        release.Set();

        Assert.True(elapsed >= budget - TimeSpan.FromMilliseconds(20), $"Dispose returned after {elapsed}, before the budget");
        Assert.True(elapsed < TimeSpan.FromSeconds(5), $"Dispose waited {elapsed}");
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal(InputInjectionQueue.Src, entry.Src);
        Assert.Equal("inputInjectionShutdownTimedOut", entry.Msg);
        Assert.Equal(["timeoutMs"], entry.Data!.Keys);
        Assert.Equal(200L, entry.Data["timeoutMs"]);

        // A second Dispose neither waits again nor logs again.
        queue.Dispose();
        Assert.Single(log.Entries);
    }

    [Fact]
    public void A_normal_dispose_logs_nothing_and_drops_what_was_not_sent()
    {
        var runs = new Runs();
        var log = new RecordingLog();
        var queue = new InputInjectionQueue(log, TimeSpan.FromMilliseconds(200));
        queue.Start();

        queue.Enqueue(runs.Item("first"));
        Assert.True(WaitFor(() => runs.All.Count == 1), "the first item did not run");
        queue.Enqueue(runs.Item("dropped-1"));
        queue.Enqueue(runs.Item("dropped-2"));
        queue.Dispose();

        Assert.Empty(log.Entries);
        Assert.Equal(["first"], runs.All.Select(run => run.Name));
    }

    [Fact]
    public void After_dispose_enqueue_is_a_no_op_and_dispose_twice_is_safe()
    {
        var runs = new Runs();
        var queue = new InputInjectionQueue(new RecordingLog());
        queue.Start();
        queue.Dispose();

        var thrown = Record.Exception(() =>
        {
            queue.Enqueue(runs.Item("late"));
            queue.Dispose();
        });

        Assert.Null(thrown);
        Thread.Sleep(100);
        Assert.Empty(runs.All);
    }

    [Fact]
    public void Dispose_without_start_does_not_throw_and_a_second_start_is_an_error_of_the_caller()
    {
        var never = new InputInjectionQueue(new RecordingLog());
        Assert.Null(Record.Exception(never.Dispose));
        Assert.Throws<ObjectDisposedException>(never.Start);

        using var queue = new InputInjectionQueue(new RecordingLog());
        queue.Start();
        Assert.Throws<InvalidOperationException>(queue.Start);
    }

    [Fact]
    public void A_negative_gap_or_budget_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new InputInjectionQueue(new RecordingLog(), TimeSpan.FromMilliseconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InputInjectionQueue(new RecordingLog(), null, TimeSpan.FromMilliseconds(-1)));
    }

    /// <summary>
    /// The two real producers on one queue (DW-251): a <c>SendKey</c> of the pump and a character of the sink, called in a known order from two threads, reach
    /// their delegates in that order, from one thread, at least the gap apart.
    /// </summary>
    [Fact]
    public void A_send_key_and_a_character_of_the_two_adapters_share_one_order_and_one_gap()
    {
        var gap = TimeSpan.FromMilliseconds(60);
        var runs = new Runs();
        var log = new RecordingLog();
        using var queue = new InputInjectionQueue(log, gap);
        queue.Start();
        using var sink = new ForegroundTextSink(
            queue,
            _ => true,
            text =>
            {
                runs.Item($"text:{text}")();
                return true;
            },
            vk =>
            {
                runs.Item($"key:{vk}")();
                return true;
            },
            log);
        using var pump = new KeyInjectionPump(
            queue,
            vk =>
            {
                runs.Item($"sendkey:{vk}")();
                return true;
            },
            log);

        var calls = new (string Name, global::System.Action Call)[]
        {
            ("sendkey:65", () => pump.Execute(new MediaStation.Core.Contracts.SendKey(1, 65))),
            ("text:a", () => sink.TypeText(0x10, "a")),
            ("sendkey:66", () => pump.Execute(new MediaStation.Core.Contracts.SendKey(2, 66))),
            ("key:8", () => sink.EraseBackward(0x10)),
            ("sendkey:67", () => pump.Execute(new MediaStation.Core.Contracts.SendKey(3, 67))),
            ("text:b", () => sink.TypeText(0x10, "b")),
        };
        foreach (var (_, call) in calls)
        {
            var producer = new Thread(() => call());
            producer.Start();
            producer.Join();
        }

        Assert.True(WaitFor(() => runs.All.Count == calls.Length), "the queue did not run every item");
        var all = runs.All;
        Assert.Equal(calls.Select(call => call.Name), all.Select(run => run.Name));
        Assert.All(all, run => Assert.Equal("input-injection", run.Thread));
        for (var index = 1; index < all.Count; index++)
        {
            Assert.True(all[index].At - all[index - 1].At >= gap - TimeSpan.FromMilliseconds(5), $"send {index} came {all[index].At - all[index - 1].At} after the previous one");
        }
    }
}
