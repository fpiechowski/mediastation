using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    [Fact]
    public async Task Stop_closes_cdp_window_and_tree_then_reports_exit_and_completion()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);
        await Task.Delay(100, Ct);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.True(h.Transport.Disposed);
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.Equal(1, h.Process.KillCalls);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "processExited" or "cdpClosed");
        Assert.Equal(4, h.Posted.Count);
    }

    [Fact]
    public async Task Stop_without_a_session_still_reports_exit_and_completion()
    {
        using var h = new Harness();

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(2);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted);
    }

    [Fact]
    public async Task Process_exit_not_caused_by_stop_reports_process_exited()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Process.Exit(0);
        await h.WaitPosted(3);

        Assert.Equal(new ProcessExited(AppId), h.Posted[2]);
        Assert.Contains(h.Log.Entries, e => e.Msg == "processExited");
    }

    [Fact]
    public async Task Stop_kills_the_tree_when_the_window_ignores_close_for_3_seconds()
    {
        using var h = new Harness();
        h.Process.IgnoreClose = true;
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Host.Stop(new StopApp(8, AppId));
        await Eventually(() => h.Process.TimedWaits == 1);
        h.Time.Advance(TimeSpan.FromMilliseconds(2_900));
        await Task.Delay(100, Ct);
        Assert.Equal(2, h.Posted.Count);
        Assert.Equal(0, h.Process.KillCalls);

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.Equal(1, h.Process.KillCalls);
        Assert.True(h.Process.HasExited);
    }

    [Fact]
    public async Task Stop_waits_for_the_root_to_exit_after_killing_the_tree()
    {
        using var h = new Harness();
        h.Process.IgnoreClose = true;
        h.Process.IgnoreKill = true;
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Host.Stop(new StopApp(8, AppId));
        await Eventually(() => h.Process.TimedWaits == 1);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await Eventually(() => h.Process.TimedWaits == 2);
        Assert.Equal(1, h.Process.KillCalls);
        h.Time.Advance(TimeSpan.FromSeconds(2));
        await Task.Delay(100, Ct);
        Assert.Equal(2, h.Posted.Count);

        h.Process.Exit(1);
        await h.WaitPosted(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "processKillTimedOut");
    }

    [Fact]
    public async Task Stop_gives_up_waiting_for_the_root_after_5_seconds()
    {
        using var h = new Harness();
        h.Process.IgnoreClose = true;
        h.Process.IgnoreKill = true;
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Host.Stop(new StopApp(8, AppId));
        await Eventually(() => h.Process.TimedWaits == 1);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await Eventually(() => h.Process.TimedWaits == 2);
        h.Time.Advance(TimeSpan.FromMilliseconds(4_900));
        await Task.Delay(100, Ct);
        Assert.Equal(2, h.Posted.Count);

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.False(h.Process.HasExited);
        var timedOut = h.Log.Entries.Single(e => e.Msg == "processKillTimedOut");
        Assert.Equal(LogLevel.Warn, timedOut.Level);
        Assert.Equal(4242, timedOut.Data!["pid"]);
    }

    // ── Story 6.8: DW-3 — ProcessExited najwyżej raz na proces ───────────────

    [Fact]
    public async Task Stop_after_the_watcher_reported_the_exit_posts_only_completion()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        h.Process.Exit(0);
        await h.WaitPosted(3);
        Assert.Equal(new ProcessExited(AppId), h.Posted[2]);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);
        await Task.Delay(100, Ct);

        Assert.Equal(new CommandCompleted(8), h.Posted[3]);
        Assert.Equal(4, h.Posted.Count);
        var already = await h.WaitLog("exitAlreadyReported");
        Assert.Equal(LogLevel.Info, already.Level);
        Assert.Equal(AppId, already.Data!["appId"]);
        Assert.Equal(8L, Convert.ToInt64(already.Data!["cmdId"]));
    }

    /// <summary>
    /// DW-3, kolejność: watcher zajął wyjście i właśnie wysyła <see cref="ProcessExited"/>, gdy przychodzi Stop. Wynik
    /// Stopu nie może wyprzedzić faktu watchera, bo Orchestrator domknąłby stop na <see cref="CommandCompleted"/>,
    /// a spóźniony <see cref="ProcessExited"/> trafiłby w nowy start.
    /// </summary>
    [Fact]
    public async Task Stop_during_the_watchers_exit_post_completes_only_after_that_exit()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        h.BeforePost = message =>
        {
            if (message is ProcessExited)
            {
                entered.Set();
                release.Wait(Wait, Ct);
            }
        };

        h.Process.Exit(0);
        Assert.True(entered.Wait(Wait, Ct));
        h.Host.Stop(new StopApp(8, AppId));
        await Task.Delay(200, Ct);
        release.Set();
        await h.WaitPosted(4);
        await Task.Delay(100, Ct);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.Single(h.Posted.OfType<ProcessExited>());
        Assert.Contains(h.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }
}
