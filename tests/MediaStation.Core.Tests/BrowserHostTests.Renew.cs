using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    [Fact]
    public async Task Second_renew_after_a_successful_renew_renews_again()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        var third = new FakeTransport { Endpoint = OtherTarget };
        h.Reconnects.Enqueue(second);
        h.Reconnects.Enqueue(third);
        await Adopt(h);

        var firstAt = h.Time.GetUtcNow();
        h.Host.Renew(new RenewSession(2, AppId));
        await h.WaitLog("renewSession");
        await StepToAttempt(h, firstAt, 250, 1);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "cdpReconnected") == 1);

        await AssertRenewsAgain(h, second, third, attemptsSoFar: 1);
    }

    [Fact]
    public async Task Renew_after_a_recovered_drop_renews_again()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        var third = new FakeTransport { Endpoint = OtherTarget };
        h.Reconnects.Enqueue(second);
        h.Reconnects.Enqueue(third);
        await Adopt(h);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        Assert.Equal("cdpClosed", (await h.WaitLog("cdpReconnected")).Data!["trigger"]);

        await AssertRenewsAgain(h, second, third, attemptsSoFar: 1);
    }

    /// <summary>Po udanym reconnekcie flaga <c>Reconnecting</c> jest zdjęta: kolejne odświeżenie zamyka bieżący kanał i łączy trzeci.</summary>
    private static async Task AssertRenewsAgain(Harness h, FakeTransport current, FakeTransport next, int attemptsSoFar)
    {
        var renewsBefore = h.Log.Entries.Count(e => e.Msg == "renewSession");
        var reconnectsBefore = h.Log.Entries.Count(e => e.Msg == "cdpReconnected");
        var renewedAt = h.Time.GetUtcNow();

        h.Host.Renew(new RenewSession(3, AppId));
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "renewSession") == renewsBefore + 1);
        Assert.Equal("renewing", h.Log.Entries.Last(e => e.Msg == "renewSession").Data!["outcome"]);
        Assert.True(current.Disposed);

        await StepToAttempt(h, renewedAt, 250, attemptsSoFar + 1);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "cdpReconnected") == reconnectsBefore + 1);

        Assert.Equal("renewSession", h.Log.Entries.Last(e => e.Msg == "cdpReconnected").Data!["trigger"]);
        Assert.Equal(ReconnectSetup, next.Methods());
        Assert.All(h.ReconnectEndpoints, endpoint => Assert.Equal(h.Transport.Endpoint, endpoint));
        Assert.Equal([OrphanAttached], h.Posted);
    }

    [Fact]
    public async Task Renew_reconnects_the_adopted_session_to_its_endpoint_on_the_reconnect_schedule()
    {
        using var h = new Harness();
        var second = new FakeTransport { Endpoint = OtherTarget };
        h.Reconnects.Enqueue(null);
        h.Reconnects.Enqueue(second);
        await Adopt(h);

        var renewedAt = h.Time.GetUtcNow();
        h.Host.Renew(new RenewSession(2, AppId));
        var renew = await h.WaitLog("renewSession");
        Assert.Equal(LogLevel.Info, renew.Level);
        Assert.Equal("renewing", renew.Data!["outcome"]);
        Assert.True(h.Transport.Disposed);

        await StepToAttempt(h, renewedAt, 250, 1);
        await StepToAttempt(h, renewedAt, 750, 2);
        var reconnected = await h.WaitLog("cdpReconnected");

        Assert.Equal("renewSession", reconnected.Data!["trigger"]);
        Assert.Equal(2, reconnected.Data["attempts"]);
        Assert.Equal(750L, reconnected.Data["elapsedMs"]);
        Assert.Equal([renewedAt.AddMilliseconds(250), renewedAt.AddMilliseconds(750)], h.ReconnectAt);
        Assert.All(h.ReconnectEndpoints, endpoint => Assert.Equal(h.Transport.Endpoint, endpoint));
        Assert.Equal(ReconnectSetup, second.Methods());
        Assert.Equal(ReconnectSetup, h.Transport.Methods());
        Assert.Equal([OrphanAttached], h.Posted);

        // Zamknięty stary kanał nie zaczyna drugiej pętli (Detach zwraca dla niego false).
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpClosed");
        Assert.Equal(2, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);

        second.Push(MainFrameNavigated);
        second.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");
        await Eventually(() => second.Methods().Length == 5);
    }

    [Fact]
    public async Task Renew_of_a_started_session_reconnects_with_the_renew_trigger()
    {
        using var h = new Harness();
        var second = new FakeTransport();
        h.Reconnects.Enqueue(second);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var renewedAt = h.Time.GetUtcNow();
        h.Host.Renew(new RenewSession(2, AppId));
        Assert.Equal("renewing", (await h.WaitLog("renewSession")).Data!["outcome"]);
        await StepToAttempt(h, renewedAt, 250, 1);
        var reconnected = await h.WaitLog("cdpReconnected");

        Assert.Equal("renewSession", reconnected.Data!["trigger"]);
        Assert.Equal(StartSetup, h.Transport.Methods());
        Assert.Equal(ReconnectSetup, second.Methods());
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Renew_that_never_reconnects_is_cdp_lost_exactly_at_the_reconnect_timeout()
    {
        using var h = new Harness();
        await Adopt(h);

        var renewedAt = h.Time.GetUtcNow();
        h.Host.Renew(new RenewSession(2, AppId));
        await h.WaitLog("renewSession");
        var schedule = NeverBackScheduleMs;
        for (var i = 0; i < schedule.Length; i++)
        {
            await StepToAttempt(h, renewedAt, schedule[i], i + 1);
        }

        Assert.Equal(schedule.Select(ms => renewedAt.AddMilliseconds(ms)), h.ReconnectAt);
        h.Time.Advance(renewedAt.AddMilliseconds(29_900) - h.Time.GetUtcNow());
        await Task.Delay(100, Ct);
        Assert.Single(h.Posted);

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(2);

        Assert.Equal(new CdpLost(AppId), h.Posted[1]);
        var lost = await h.WaitLog("cdpLost");
        Assert.Equal("renewSession", lost.Data!["trigger"]);
        Assert.Equal(17, lost.Data["attempts"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpReconnected" or "cdpClosed");
    }

    [Fact]
    public async Task Renew_while_the_start_is_in_progress_is_not_ready()
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);
        await Eventually(() => h.ConnectCalls == 1);

        await AssertRenewSkipped(h, "notReady", posted: 1);
    }

    [Fact]
    public async Task Renew_during_a_reconnect_is_skipped_and_starts_no_second_loop()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        var closedAt = await Drop(h, h.Transport);

        await AssertRenewSkipped(h, "reconnecting", posted: 2);
        await StepToAttempt(h, closedAt, 250, 1);
        await StepToAttempt(h, closedAt, 750, 2);
    }

    [Fact]
    public async Task Renew_after_cdp_lost_has_no_channel_and_after_stop_no_session()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        await Drop(h, h.Transport);
        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(3);
        await h.WaitLog("cdpLost");

        await AssertRenewSkipped(h, "noCdp", posted: 3);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(5);
        h.Host.Renew(new RenewSession(3, AppId));
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "renewSession") == 2);
        Assert.Equal("noSession", h.Log.Entries.Last(e => e.Msg == "renewSession").Data!["outcome"]);
        Assert.Equal(5, h.Posted.Count);
    }

    /// <summary>Odświeżenie pominięte z danym powodem: nic nie wysłane, nic nie zgłoszone, żadnej nowej próby.</summary>
    private static async Task AssertRenewSkipped(Harness h, string outcome, int posted)
    {
        var methods = h.Transport.Methods();
        var attempts = h.ReconnectAttempts;
        var before = h.Log.Entries.Count(e => e.Msg == "renewSession");

        h.Host.Renew(new RenewSession(2, AppId));
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "renewSession") == before + 1);
        await Task.Delay(100, Ct);

        var renew = h.Log.Entries.Last(e => e.Msg == "renewSession");
        Assert.Equal(LogLevel.Info, renew.Level);
        Assert.Equal(outcome, renew.Data!["outcome"]);
        Assert.Equal(methods, h.Transport.Methods());
        Assert.Equal(attempts, h.ReconnectAttempts);
        Assert.Equal(posted, h.Posted.Count);
    }

    [Fact]
    public async Task Wake_renews_the_adopted_session_and_a_later_cdp_lost_fails_the_tile()
    {
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        using var h = new Harness();
        h.AddOrphan();
        h.Host.Probe(probe);
        await h.WaitLog("probeExisting");
        orchestrator.Handle(Assert.Single(h.Posted));

        var resumed = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        var renew = Assert.Single(resumed.Commands.OfType<RenewSession>());
        Assert.Equal(AppId, renew.AppId);
        h.Host.Renew(renew);
        Assert.Equal("renewing", (await h.WaitLog("renewSession")).Data!["outcome"]);

        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(2);
        var failed = orchestrator.Handle(Assert.IsType<CdpLost>(h.Posted[1]));

        Assert.Equal(AppLifecycleState.Failed, OrchestratorTestSupport.StateOf(failed.Snapshot!, AppId));
        Assert.Equal("renewSession", (await h.WaitLog("cdpLost")).Data!["trigger"]);
    }
}
