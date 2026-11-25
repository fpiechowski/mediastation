using System.Diagnostics;
using MediaStation.App.Platform.Audio;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>The last chance before an unhandled exception ends the process (AD-5): the 500 ms budget holds also when the unmuting hangs.</summary>
public class LastChanceUnmuteTests
{
    [Fact]
    public void The_budget_is_500_milliseconds()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(500), LastChanceUnmute.Budget);
    }

    [Fact]
    public void A_quick_unmuting_completes_and_is_logged_as_info_with_its_elapsed_time()
    {
        var log = new RecordingLog();
        var calls = 0;
        var chance = new LastChanceUnmute(() => { calls++; return true; }, log);

        var outcome = chance.Run();

        Assert.Equal("completed", outcome);
        Assert.Equal(1, calls);
        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "lastChanceUnmute");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal(AudioRouterEngine.Src, entry.Src);
        Assert.Equal("completed", entry.Data!["outcome"]);
        Assert.InRange((long)entry.Data["elapsedMs"]!, 0, 500);
    }

    [Fact]
    public void An_unmuting_that_hangs_ends_at_the_budget_on_a_background_thread()
    {
        var log = new RecordingLog();
        using var release = new ManualResetEventSlim();
        var worker = (Thread?)null;
        var chance = new LastChanceUnmute(
            () =>
            {
                worker = Thread.CurrentThread;
                release.Wait(TimeSpan.FromSeconds(10));
                return true;
            },
            log);
        var watch = Stopwatch.StartNew();

        var outcome = chance.Run();
        watch.Stop();

        Assert.Equal("timedOut", outcome);
        Assert.InRange(watch.ElapsedMilliseconds, 400, 750);
        Assert.NotNull(worker);
        Assert.NotEqual(Environment.CurrentManagedThreadId, worker.ManagedThreadId);
        Assert.True(worker.IsBackground);
        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "lastChanceUnmute");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("timedOut", entry.Data!["outcome"]);
        Assert.InRange((long)entry.Data["elapsedMs"]!, 400, 750);
        release.Set();
    }

    [Fact]
    public void An_unmuting_that_throws_is_a_failure_and_never_an_exception()
    {
        var log = new RecordingLog();
        var chance = new LastChanceUnmute(() => throw new InvalidOperationException("audio service"), log);

        var outcome = chance.Run();

        Assert.Equal("failed", outcome);
        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "lastChanceUnmute");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("failed", entry.Data!["outcome"]);
    }

    [Fact]
    public void An_unmuting_that_leaves_a_session_muted_is_a_failure()
    {
        var chance = new LastChanceUnmute(() => false, new RecordingLog());

        Assert.Equal("failed", chance.Run());
    }

    [Fact]
    public void The_second_call_does_nothing()
    {
        var log = new RecordingLog();
        var calls = 0;
        var chance = new LastChanceUnmute(() => { calls++; return true; }, log);

        chance.Run();
        var second = chance.Run();

        Assert.Null(second);
        Assert.Equal(1, calls);
        Assert.Single(log.Entries, candidate => candidate.Msg == "lastChanceUnmute");
    }

    [Fact]
    public void Two_callers_at_once_run_the_unmuting_once()
    {
        var calls = 0;
        var chance = new LastChanceUnmute(() => { Interlocked.Increment(ref calls); Thread.Sleep(50); return true; }, new RecordingLog());
        using var start = new ManualResetEventSlim();
        var outcomes = new string?[2];
        var threads = Enumerable.Range(0, 2)
            .Select(index => new Thread(() => { start.Wait(); outcomes[index] = chance.Run(); }))
            .ToArray();
        foreach (var thread in threads)
        {
            thread.Start();
        }

        start.Set();
        foreach (var thread in threads)
        {
            thread.Join();
        }

        Assert.Equal(1, calls);
        Assert.Single(outcomes, outcome => outcome is not null);
    }

    [Fact]
    public void A_log_that_throws_does_not_stop_the_process_end()
    {
        var chance = new LastChanceUnmute(() => true, new ThrowingLog());

        Assert.Equal("completed", chance.Run());
    }

    private sealed class ThrowingLog : ILog
    {
        public void Write(LogLevel level, string src, string msg, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null) =>
            throw new IOException("log is gone");
    }
}
