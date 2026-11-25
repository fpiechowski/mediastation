using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using CloseOutcome = MediaStation.Core.Orchestrator.CloseOutcome;
using PauseOutcome = MediaStation.Core.Orchestrator.PauseOutcome;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 12.3 (AD-10, "Dokument spoza aplikacji", DW-160): an adoption whose main frame URL is outside the manifest's
/// <c>matches</c> (<c>edge://newtab/</c>, <c>about:blank</c>, the MSN start page) gets no question and no reload, but one
/// <c>Page.navigate</c> to <c>startUrl</c> and the reload's wait for <c>hello</c>; a reconnect or Renew before the first
/// <c>hello</c> checks the origin again. Names start with <c>ForeignDocument_</c>, so this file can run on its own.
/// </summary>
public partial class BrowserHostTests
{
    private const string NewTab = "edge://newtab/";

    private const string MsnStartPage = "https://ntp.msn.com/edge/ntp?locale=pl-PL&x=1";

    private const string NavigateErrorText = "net::ERR_NAME_NOT_RESOLVED";

    private static JsonElement[] Navigations(FakeTransport transport) =>
        transport.Sent.Where(m => m.GetProperty("method").GetString() == "Page.navigate").ToArray();

    private static LogEntry[] Entries(Harness h, string msg) => h.Log.Entries.Where(e => e.Msg == msg).ToArray();

    /// <summary>Adoption of a kiosk on <paramref name="url"/>, up to the moment its one navigation is sent.</summary>
    private static async Task<FakeProcess> AdoptForeign(Harness h, string url = NewTab)
    {
        h.Transport.FrameUrl = url;
        var orphan = await Adopt(h);
        await Eventually(() => Navigations(h.Transport).Length == 1);
        return orphan;
    }

    private static void AssertForeignProbed(Harness h, string origin)
    {
        var entry = Assert.Single(AdoptionProbed(h));
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal(AppId, entry.Data!["appId"]);
        Assert.Equal("foreign", entry.Data["result"]);
        Assert.Equal("navigate", entry.Data["action"]);
        Assert.Equal(origin, entry.Data["origin"]);
        Assert.Equal(4, entry.Data.Count);
    }

    private static void AssertNavigatedToTheStartUrl(FakeTransport transport)
    {
        var navigate = Assert.Single(Navigations(transport));
        var parameters = navigate.GetProperty("params");
        Assert.Equal(["url"], parameters.EnumerateObject().Select(p => p.Name));
        Assert.Equal(StartUrl, parameters.GetProperty("url").GetString());
    }

    private static void ArmNavigationFailure(FakeTransport transport, string failure)
    {
        if (failure == "errorText")
        {
            transport.NavigateResult = $$"""{"frameId":"F1","loaderId":"L2","errorText":"{{NavigateErrorText}}"}""";
        }
        else if (failure == "exception")
        {
            transport.FailMethod = "Page.navigate";
        }
    }

    // ── New tab page, about:blank, MSN ────────────────────────────────────────

    [Theory]
    [InlineData(NewTab, "edge:")]
    [InlineData("about:blank", "about:")]
    [InlineData(MsnStartPage, "https://ntp.msn.com")]
    public async Task ForeignDocument_new_tab_or_blank_gets_one_navigation_to_the_start_url_and_hello_gives_one_ready_session(string url, string origin)
    {
        using var h = new Harness();
        await AdoptForeign(h, url);
        var navigated = await h.WaitLog("pageNavigated");

        AssertForeignProbed(h, origin);
        Assert.Equal(LogLevel.Info, navigated.Level);
        Assert.Equal(AppId, navigated.Data!["appId"]);
        Assert.Equal("adoption", navigated.Data["trigger"]);
        Assert.Equal(2, navigated.Data.Count);

        // No question and no reload: the setup, the frame tree and one navigation to the start URL.
        Assert.Equal([.. ReconnectSetup, "Page.navigate"], h.Transport.Methods());
        AssertNavigatedToTheStartUrl(h.Transport);
        await Task.Delay(100, Ct);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.Equal([OrphanAttached], h.PostedWithSessionReady);

        // The start page of the service commits and its PageRuntime says hello.
        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        Assert.Equal([OrphanAttached, new PageSessionReady(AppId)], h.PostedWithSessionReady);
        Assert.Single(Navigations(h.Transport));
        Assert.Equal(0, Reloads(h.Transport));
        Assert.Empty(Evaluates(h.Transport));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageReloaded" or "pageNavigateFailed" || e.Level is LogLevel.Warn or LogLevel.Error);
        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("adoptionProbed") < messages.IndexOf("pageNavigated"));
        Assert.True(messages.IndexOf("pageNavigated") < messages.IndexOf("pageHello"));
        Assert.True(messages.IndexOf("pageHello") < messages.IndexOf("pageSessionReady"));

        // The origin only: never the path or the query of the foreign page, and never the start URL.
        Assert.DoesNotContain(h.Log.Entries, e => e.Data is { } data && data.Values.Any(v => v is string s
            && (s.Contains("newtab", StringComparison.Ordinal) || s.Contains("blank", StringComparison.Ordinal)
                || s.Contains("/edge", StringComparison.Ordinal) || s.Contains("x=1", StringComparison.Ordinal)
                || s.Contains("netflix.com", StringComparison.Ordinal))));
    }

    // ── No hello and a navigation error ───────────────────────────────────────

    [Theory]
    [InlineData("none")]
    [InlineData("errorText")]
    [InlineData("exception")]
    public async Task ForeignDocument_without_hello_is_one_cdp_lost_exactly_at_the_deadline_from_the_navigation(string failure)
    {
        using var h = new Harness();
        ArmNavigationFailure(h.Transport, failure);

        var orphan = await AdoptForeign(h);
        var navigateAt = h.Time.GetUtcNow();
        var navigated = await h.WaitLog(failure == "none" ? "pageNavigated" : "pageNavigateFailed");
        if (failure != "none")
        {
            Assert.Equal(LogLevel.Warn, navigated.Level);
            Assert.Equal(AppId, navigated.Data!["appId"]);
            Assert.Equal("adoption", navigated.Data["trigger"]);
            Assert.Equal(failure == "errorText" ? NavigateErrorText : "nope", navigated.Data["reason"]);
            Assert.Equal(3, navigated.Data.Count);
            Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageNavigated");
        }

        var lost = await AssertLostExactlyAtTheDeadline(h, navigateAt, posted: 1);

        Assert.Equal(failure == "none" ? "helloTimeout" : "navigateFailed", lost.Data!["reason"]);
        Assert.Equal("adoption", lost.Data["trigger"]);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.Single(Navigations(h.Transport));
        Assert.Equal(0, Reloads(h.Transport));
        Assert.True(h.Transport.Disposed);
        Assert.False(orphan.HasExited);
    }

    [Theory]
    [InlineData("errorText")]
    [InlineData("exception")]
    public async Task ForeignDocument_hello_that_comes_despite_the_navigation_error_is_ready_without_cdp_lost(string failure)
    {
        using var h = new Harness();
        ArmNavigationFailure(h.Transport, failure);

        await AdoptForeign(h);
        await h.WaitLog("pageNavigateFailed");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        Assert.Equal(1, h.SessionReadyCount);
        Assert.False(h.Transport.Disposed);
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("exit")]
    public async Task ForeignDocument_stop_or_process_exit_during_the_wait_ends_it_without_cdp_lost(string end)
    {
        using var h = new Harness();
        var orphan = await AdoptForeign(h);
        await h.WaitLog("pageNavigated");

        int posted;
        if (end == "stop")
        {
            h.Host.Stop(new StopApp(8, AppId));
            await h.WaitPosted(3);
            Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(1));
            posted = 3;
        }
        else
        {
            orphan.Exit(0);
            await h.WaitPosted(2);
            Assert.Equal(new ProcessExited(AppId), h.Posted[1]);
            posted = 2;
        }

        await AssertQuietAfterMinute(h, posted);
        Assert.Equal(0, h.SessionReadyCount);
    }

    [Fact]
    public async Task ForeignDocument_without_hello_fails_the_tile_and_restart_from_the_menu_opens_the_app_again()
    {
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        var fresh = new FakeTransport();
        Harness? harness = null;
        var connects = 0;
        using var h = harness = new Harness(connect: (_, _) =>
            Task.FromResult<ICdpTransport?>(Interlocked.Increment(ref connects) == 1 ? harness!.Transport : fresh));
        h.Transport.FrameUrl = NewTab;
        var orphan = h.AddOrphan();
        var pump = new J4Pump(h, orchestrator);
        h.Host.Probe(probe);
        await h.WaitLog("probeExisting");
        await Eventually(() => Navigations(h.Transport).Length == 1);
        var navigateAt = h.Time.GetUtcNow();
        await pump.Feed(1);
        Assert.Equal(AppLifecycleState.Background, pump.State);

        h.Time.Advance(navigateAt.AddSeconds(30) - h.Time.GetUtcNow());
        await pump.Feed(2);
        Assert.Equal(new CdpLost(AppId), h.Posted[1]);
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
    }

    /// <summary>
    /// Ticket 12.7 (AD-14): after no <c>hello</c> the tile is <c>Failed</c> with the channel detached, so a close from the menu
    /// drops <c>prepareClose</c> with <c>noChannel</c> on <c>info</c> and stops the kiosk the usual way.
    /// </summary>
    [Fact]
    public async Task ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info()
    {
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        using var h = new Harness();
        h.Transport.FrameUrl = NewTab;
        var orphan = h.AddOrphan();
        var pump = new J4Pump(h, orchestrator) { RealPrepareClose = true };
        h.Host.Probe(probe);
        await h.WaitLog("probeExisting");
        await Eventually(() => Navigations(h.Transport).Length == 1);
        var navigateAt = h.Time.GetUtcNow();
        await pump.Feed(1);

        h.Time.Advance(navigateAt.AddSeconds(30) - h.Time.GetUtcNow());
        await pump.Feed(2);
        Assert.Equal(new CdpLost(AppId), h.Posted[1]);
        Assert.Equal("helloTimeout", Assert.Single(Entries(h, "cdpLost")).Data!["reason"]);
        Assert.Equal(AppLifecycleState.Failed, pump.State);

        pump.Handle(new CloseApp(AppId));
        var prepare = Assert.Single(pump.Prepares);
        Assert.True(prepare.AppFailed);
        var dropped = await WaitPrepareCloseDropped(h, prepare.CmdId);
        await FeedUntil(h, pump, AppLifecycleState.NotRunning);

        Assert.Equal(LogLevel.Info, dropped.Level);
        Assert.Equal("noChannel", dropped.Data!["reason"]);
        Assert.Equal(new PagePrepareCloseDropped(AppId, prepare.CmdId, "noChannel"), h.Posted[2]);
        Assert.Equal(AppLifecycleState.NotRunning, pump.State);
        Assert.True(orphan.HasExited);
        Assert.Empty(h.Launcher.Starts);
        await pump.AssertQuiet();
    }

    // ── Ticket 12.12: close, restart and keys while waiting for hello ─────────

    /// <summary>
    /// Adoption of a kiosk on the new tab page through the real Orchestrator, held in the wait for <c>hello</c>: the one
    /// <c>Page.navigate</c> has no reply yet, the tile is <c>Background</c> and the page answers <c>Runtime.evaluate</c> with
    /// no PageRuntime (<c>noRuntime</c>). The first connect is the adoption's, any later one (a restart) gets <paramref name="fresh"/>.
    /// </summary>
    /// <remarks>
    /// With <paramref name="appDocumentReload"/> the kiosk is on the app's own page without PageRuntime instead: the adoption question
    /// gives <c>noRuntime</c>, so the host takes the DW-56 <c>Page.reload</c>, which is held, and waits for <c>hello</c> the same way.
    /// </remarks>
    private static async Task<(Harness Harness, J4Pump Pump, FakeProcess Orphan)> AdoptForeignWaitingForHello(FakeTransport fresh, bool appDocumentReload = false)
    {
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        Harness? harness = null;
        var connects = 0;
        var h = harness = new Harness(connect: (_, _) =>
            Task.FromResult<ICdpTransport?>(Interlocked.Increment(ref connects) == 1 ? harness!.Transport : fresh));
        h.Transport.FrameUrl = appDocumentReload ? "https://www.netflix.com/watch/1" : NewTab;
        h.Transport.HoldMethod = appDocumentReload ? "Page.reload" : "Page.navigate";
        h.Transport.EvaluateResult = EvaluateNull;
        var orphan = h.AddOrphan();
        var pump = new J4Pump(h, orchestrator) { RealPrepareClose = true, RealPauseAndBack = true };
        h.Host.Probe(probe);
        await h.WaitLog("probeExisting");
        await Eventually(() => h.Transport.HeldCount == 1);
        await pump.Feed(1);
        Assert.Equal(AppLifecycleState.Background, pump.State);
        Assert.Equal(0, h.SessionReadyCount);
        return (h, pump, orphan);
    }

    /// <summary>
    /// Ticket 12.12 (AD-14, R4): a close or restart from the menu while the adoption waits for <c>hello</c> is an expected path,
    /// so the undelivered <c>prepareClose</c> is <c>info</c> with <c>reason: adoptionPending</c> (in the entry, the Event and the
    /// Orchestrator's <c>closeResolved</c>), and the kiosk stops or restarts the usual way.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForeignDocument_close_or_restart_while_waiting_for_hello_logs_the_dropped_prepare_close_as_info(bool restart)
    {
        using var fresh = new FakeTransport();
        var (h, pump, orphan) = await AdoptForeignWaitingForHello(fresh);
        using var _ = h;

        pump.Handle(restart ? new RestartApp(AppId) : new CloseApp(AppId));
        var prepare = Assert.Single(pump.Prepares);
        Assert.False(prepare.AppFailed);
        var dropped = await WaitPrepareCloseDropped(h, prepare.CmdId);
        var target = restart ? AppLifecycleState.Foreground : AppLifecycleState.NotRunning;
        await FeedUntil(h, pump, target);

        Assert.Equal(LogLevel.Info, dropped.Level);
        Assert.Equal("adoptionPending", DropReason(dropped));
        Assert.Equal(4, dropped.Data!.Count);
        Assert.Equal(new PagePrepareCloseDropped(AppId, prepare.CmdId, "adoptionPending"), h.Posted[1]);
        var close = Assert.Single(pump.Closes);
        Assert.Equal(CloseOutcome.Dropped, close.Outcome);
        Assert.Equal("adoptionPending", close.Reason);
        Assert.False(close.AppFailed);
        AppLifecycleState[] states = restart
            ? [AppLifecycleState.Background, AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground]
            : [AppLifecycleState.Background, AppLifecycleState.Stopping, AppLifecycleState.NotRunning];
        Assert.Equal(states, pump.States);
        Assert.True(orphan.HasExited);
        Assert.Equal(restart ? 1 : 0, h.Launcher.Starts.Count);
        Assert.Single(pump.Stops);
        Assert.Single(Navigations(h.Transport));
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
        await pump.AssertQuiet();

        // Past every host deadline: the stopped wait for hello gives no late cdpLost or pageNavigateFailed either.
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    /// <summary>
    /// Ticket 12.12 (AD-14, R4): OK on the tile brings the adopted kiosk to <c>Foreground</c> while it still waits for <c>hello</c>;
    /// a key then finds no PageRuntime, which is expected there, so <c>pageActionDropped</c> is <c>info</c> with
    /// <c>reason: adoptionPending</c>. Once <c>hello</c> gives a ready session, the same drop is a warning again.
    /// </summary>
    [Fact]
    public async Task ForeignDocument_key_while_waiting_for_hello_logs_the_dropped_action_as_info_and_after_hello_as_warn()
    {
        using var fresh = new FakeTransport();
        var (h, pump, _) = await AdoptForeignWaitingForHello(fresh);
        using var _h = h;

        pump.Handle(new LaunchApp(AppId));
        Assert.Equal(AppLifecycleState.Foreground, pump.State);
        pump.Handle(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 1));
        pump.Handle(new Action(ActionKind.Down, ActionPhase.Press, ActionSource.Remote, 2));
        Assert.Equal(2, pump.Actions.Count);
        await Eventually(() => Entries(h, "pageActionDropped").Length == 2);

        var window = Entries(h, "pageActionDropped");
        Assert.All(window, e =>
        {
            Assert.Equal(LogLevel.Info, e.Level);
            Assert.Equal("adoptionPending", e.Data!["reason"]);
            Assert.Equal(5, e.Data.Count);
        });
        // Deliveries are fire-and-forget, so their entries may come in any order.
        Assert.Equal(
            pump.Actions.Select(a => (a.CmdId, a.Key)),
            window.Select(e => ((long)e.Data!["cmdId"]!, (PageActionKey)e.Data["key"]!)).OrderBy(e => e.Item1));
        Assert.Equal([PageActionKey.Ok, PageActionKey.Down], pump.Actions.Select(a => a.Key));
        Assert.All(pump.Actions, a => Assert.True(a.AdoptionPending));
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);

        // The navigation commits and PageRuntime says hello: the page session is ready, so a later drop is a failure again.
        h.Transport.ReleaseHeld();
        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        pump.Handle(new PageSessionReady(AppId));
        pump.Handle(new Action(ActionKind.Up, ActionPhase.Press, ActionSource.Remote, 3));
        await Eventually(() => Entries(h, "pageActionDropped").Length == 3);

        var after = Entries(h, "pageActionDropped")[2];
        Assert.Equal(LogLevel.Warn, after.Level);
        Assert.Equal("noRuntime", after.Data!["reason"]);
        Assert.Equal(PageActionKey.Up, (PageActionKey)after.Data["key"]!);
        Assert.Equal(AppLifecycleState.Foreground, pump.State);
    }

    /// <summary>
    /// DW-189 (AD-14, R4): after OK on the adopted tile, Back and then Home while the adoption waits for <c>hello</c> find no PageRuntime,
    /// which is expected there, so <c>pageBackDropped</c>, <c>pagePauseDropped</c> (entry and Event) and the Orchestrator's
    /// <c>pauseResolved</c> carry <c>reason: adoptionPending</c> and the host entries are <c>info</c>. After <c>hello</c> the pause that the
    /// ready session gets in <c>Background</c> is a warning again when it finds no page. The Back deadline is the Orchestrator's and the
    /// pump runs no timers; Home ends that wait.
    /// </summary>
    [Fact]
    public async Task ForeignDocument_back_and_home_while_waiting_for_hello_log_the_dropped_back_and_pause_as_info_and_after_hello_as_warn()
    {
        using var fresh = new FakeTransport();
        var (h, pump, _) = await AdoptForeignWaitingForHello(fresh);
        using var _h = h;

        pump.Handle(new LaunchApp(AppId));
        Assert.Equal(AppLifecycleState.Foreground, pump.State);
        pump.Handle(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 1));
        var back = Assert.IsType<SendPageBack>(Assert.Single(pump.PausesAndBacks));
        await Eventually(() => Entries(h, "pageBackDropped").Length == 1);

        pump.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 2));
        Assert.Equal(AppLifecycleState.Background, pump.State);
        var pause = Assert.Single(pump.PausesAndBacks.OfType<SendPagePause>());
        await pump.Feed(2);

        var backDropped = Assert.Single(Entries(h, "pageBackDropped"));
        Assert.Equal(LogLevel.Info, backDropped.Level);
        Assert.Equal("adoptionPending", backDropped.Data!["reason"]);
        Assert.Equal(back.CmdId, backDropped.Data["cmdId"]);
        var pauseDropped = Assert.Single(Entries(h, "pagePauseDropped"));
        Assert.Equal(LogLevel.Info, pauseDropped.Level);
        Assert.Equal("adoptionPending", pauseDropped.Data!["reason"]);
        Assert.Equal(new PagePauseDropped(AppId, pause.CmdId, "adoptionPending"), h.Posted[1]);
        var resolved = Assert.Single(pump.PauseResolutions);
        Assert.Equal(PauseOutcome.Dropped, resolved.Outcome);
        Assert.Equal("adoptionPending", resolved.Reason);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);

        // The navigation commits and PageRuntime says hello: the ready session in Background gets its pause, and a drop is a failure again.
        h.Transport.ReleaseHeld();
        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        pump.Handle(new PageSessionReady(AppId));
        await Eventually(() => Entries(h, "pagePauseDropped").Length == 2);

        var after = Entries(h, "pagePauseDropped")[1];
        Assert.Equal(LogLevel.Warn, after.Level);
        Assert.Equal("noRuntime", after.Data!["reason"]);
        Assert.Equal(AppLifecycleState.Background, pump.State);
    }

    /// <summary>
    /// DW-191 (AD-14, ticket 11.5): OK on the tile comes before the probe's fact, so the Orchestrator is in <c>Starting</c> when the fact
    /// <c>adopted: true</c> arrives. The tile goes to <c>Foreground</c> with the adoption window up, so a key, Back, Home and a close while the
    /// adoption waits for <c>hello</c> are <c>info</c> entries with <c>reason: adoptionPending</c> and <c>result</c> of the delivery, and nothing is a warning.
    /// </summary>
    [Fact]
    public async Task ForeignDocument_ok_before_the_probe_fact_gets_the_window_and_key_back_home_and_close_in_it_are_info()
    {
        using var fresh = new FakeTransport();
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        Harness? harness = null;
        var connects = 0;
        using var h = harness = new Harness(connect: (_, _) =>
            Task.FromResult<ICdpTransport?>(Interlocked.Increment(ref connects) == 1 ? harness!.Transport : fresh));
        h.Transport.FrameUrl = NewTab;
        h.Transport.HoldMethod = "Page.navigate";
        h.Transport.EvaluateResult = EvaluateNull;
        h.AddOrphan();
        var pump = new J4Pump(h, orchestrator) { RealPrepareClose = true, RealPauseAndBack = true };

        h.Host.Probe(probe);
        await h.WaitLog("probeExisting");
        pump.Handle(new LaunchApp(AppId));
        Assert.Equal(AppLifecycleState.Starting, pump.State);
        await Eventually(() => h.Transport.HeldCount == 1);
        await pump.Feed(1);

        // The probe's fact of the adopted process arrives in Starting: the tile is in Foreground, with the window.
        Assert.True(Assert.IsType<AppWindowAttached>(h.Posted[0]).Adopted);
        Assert.Equal(AppLifecycleState.Foreground, pump.State);
        pump.Handle(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 1));
        pump.Handle(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 2));
        await Eventually(() => Entries(h, "pageActionDropped").Length == 1 && Entries(h, "pageBackDropped").Length == 1);
        Assert.All(pump.Actions, a => Assert.True(a.AdoptionPending));
        Assert.True(Assert.Single(pump.PausesAndBacks.OfType<SendPageBack>()).AdoptionPending);

        pump.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 3));
        Assert.Equal(AppLifecycleState.Background, pump.State);
        await Eventually(() => Entries(h, "pagePauseDropped").Length == 1);
        await pump.Feed(h.Posted.Count);
        pump.Handle(new CloseApp(AppId));
        var prepare = Assert.Single(pump.Prepares);
        Assert.True(prepare.AdoptionPending);
        await WaitPrepareCloseDropped(h, prepare.CmdId);
        await FeedUntil(h, pump, AppLifecycleState.NotRunning);

        foreach (var entry in new[] { "pageActionDropped", "pageBackDropped", "pagePauseDropped", "pagePrepareCloseDropped" }.SelectMany(name => Entries(h, name)))
        {
            Assert.Equal(LogLevel.Info, entry.Level);
            Assert.Equal("adoptionPending", entry.Data!["reason"]);
            Assert.Equal("noRuntime", entry.Data["result"]);
        }

        Assert.Equal(PauseOutcome.Dropped, Assert.Single(pump.PauseResolutions).Outcome);
        Assert.Equal("adoptionPending", Assert.Single(pump.Closes).Reason);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    /// <summary>
    /// Ticket 12.12 on the DW-56 path: the kiosk is on the app's own page without PageRuntime, so the adoption reloads it and waits for
    /// <c>hello</c>; a close from the menu in that wait is the same expected path, <c>info</c> with <c>reason: adoptionPending</c>.
    /// </summary>
    [Fact]
    public async Task AppDocument_close_while_the_dw56_reload_waits_for_hello_logs_the_dropped_prepare_close_as_info()
    {
        using var fresh = new FakeTransport();
        var (h, pump, orphan) = await AdoptForeignWaitingForHello(fresh, appDocumentReload: true);
        using var _ = h;
        Assert.Equal(1, Reloads(h.Transport));
        Assert.Empty(Navigations(h.Transport));

        pump.Handle(new CloseApp(AppId));
        var prepare = Assert.Single(pump.Prepares);
        var dropped = await WaitPrepareCloseDropped(h, prepare.CmdId);
        await FeedUntil(h, pump, AppLifecycleState.NotRunning);

        Assert.Equal(LogLevel.Info, dropped.Level);
        Assert.Equal("adoptionPending", DropReason(dropped));
        var close = Assert.Single(pump.Closes);
        Assert.Equal(CloseOutcome.Dropped, close.Outcome);
        Assert.Equal("adoptionPending", close.Reason);
        Assert.True(orphan.HasExited);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
        await pump.AssertQuiet();
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    // ── Reconnect and Renew before the first hello ────────────────────────────

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task ForeignDocument_reconnect_before_hello_on_a_foreign_tree_navigates_once_more_with_the_adoption_trigger(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameUrl = MsnStartPage };
        h.Reconnects.Enqueue(next);
        await AdoptForeign(h);
        await h.WaitLog("pageNavigated");

        await Reconnect(h, h.Transport, trigger);
        await Eventually(() => Navigations(next).Length == 1);
        var foreign = await h.WaitLog("cdpDocumentForeign");
        await Eventually(() => Entries(h, "pageNavigated").Length == 2);

        Assert.Equal(LogLevel.Info, foreign.Level);
        Assert.Equal(AppId, foreign.Data!["appId"]);
        Assert.Equal(trigger, foreign.Data["trigger"]);
        Assert.Equal("https://ntp.msn.com", foreign.Data["origin"]);
        Assert.Equal(3, foreign.Data.Count);
        Assert.Equal([.. ReconnectSetup, "Page.navigate"], next.Methods());
        AssertNavigatedToTheStartUrl(next);
        Assert.All(Entries(h, "pageNavigated"), e => Assert.Equal("adoption", e.Data!["trigger"]));
        Assert.Single(Navigations(h.Transport));
        Assert.Single(AdoptionProbed(h));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpDocumentReplaced" or "pageReloaded");
        Assert.Equal(0, h.SessionReadyCount);
        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("cdpReconnected") < messages.IndexOf("cdpDocumentForeign"));

        await NavigateAndSettle(next, "L2");
        next.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        Assert.Equal(1, h.SessionReadyCount);
        Assert.Single(Navigations(next));
        next.Dispose();
    }

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task ForeignDocument_reconnect_before_hello_without_hello_is_one_cdp_lost_from_its_own_navigation(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameUrl = NewTab };
        h.Reconnects.Enqueue(next);
        await AdoptForeign(h);
        await h.WaitLog("pageNavigated");

        var navigateAt = await Reconnect(h, h.Transport, trigger);
        await Eventually(() => Entries(h, "pageNavigated").Length == 2);
        var lost = await AssertLostExactlyAtTheDeadline(h, navigateAt, posted: 1);

        Assert.Equal("helloTimeout", lost.Data!["reason"]);
        Assert.Equal("adoption", lost.Data["trigger"]);
        Assert.True(next.Disposed);
        Assert.Single(Navigations(next));
    }

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task ForeignDocument_reconnect_before_hello_on_an_app_tree_takes_the_dw56_path(string trigger)
    {
        using var h = new Harness();

        // The app's page with another document than the adoption's reference (the foreign page, L1): the DW-56 reload.
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await AdoptForeign(h);
        await h.WaitLog("pageNavigated");

        await ReconnectAndReload(h, h.Transport, next, trigger);
        var reloaded = await h.WaitLog("pageReloaded");

        Assert.Equal(trigger, reloaded.Data!["trigger"]);
        Assert.Equal([.. ReconnectSetup, "Page.reload"], next.Methods());
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpDocumentReplaced");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpDocumentForeign");
        Assert.Empty(Navigations(next));

        next.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);
        next.Dispose();
    }

    [Theory]
    [InlineData(Dropped, """{"frameTree":{"frame":{"id":"main","loaderId":"L2"}}}""")]
    [InlineData(Dropped, """{"frameTree":{"frame":{"id":"main","loaderId":"L2","url":7}}}""")]
    [InlineData(Dropped, """{"frameTree":{"frame":{"id":"main","loaderId":"L2","url":""}}}""")]
    [InlineData(Renewed, """{"frameTree":{"frame":{"id":"main","loaderId":"L2"}}}""")]
    [InlineData(Renewed, """{"frameTree":{"frame":{"id":"main","loaderId":"L2","url":7}}}""")]
    [InlineData(Renewed, """{"frameTree":{"frame":{"id":"main","loaderId":"L2","url":""}}}""")]
    public async Task ForeignDocument_reconnect_before_hello_on_a_tree_without_a_usable_url_takes_the_dw56_path(string trigger, string tree)
    {
        using var h = new Harness();

        // The origin is unknown, so the reconnect compares loaderId like DW-56: L2 is not the adoption's reference (L1).
        var next = new FakeTransport { FrameTreeResult = tree };
        h.Reconnects.Enqueue(next);
        await AdoptForeign(h);
        await h.WaitLog("pageNavigated");

        await ReconnectAndReload(h, h.Transport, next, trigger);
        await h.WaitLog("pageReloaded");

        Assert.Equal([.. ReconnectSetup, "Page.reload"], next.Methods());
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpDocumentReplaced");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpDocumentForeign");
        Assert.Empty(Navigations(next));
        next.Dispose();
    }

    [Fact]
    public async Task ForeignDocument_reconnect_after_the_navigation_committed_on_the_app_document_is_the_same_document()
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await AdoptForeign(h);
        await NavigateAndSettle(h.Transport, "L2");

        await Reconnect(h, h.Transport);
        await h.WaitSessionReady(1);
        await AssertQuietAfterMinute(h, posted: 1);

        Assert.Equal(ReconnectSetup, next.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpDocumentForeign" or "cdpDocumentReplaced");
        next.Dispose();
    }

    [Theory]
    [InlineData(Dropped)]
    [InlineData(Renewed)]
    public async Task ForeignDocument_after_hello_a_reconnect_does_not_check_the_origin(string trigger)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2", FrameUrl = NewTab };
        h.Reconnects.Enqueue(next);
        await AdoptForeign(h);
        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);

        await Reconnect(h, h.Transport, trigger);
        await h.WaitSessionReady(2);
        await AssertQuietAfterMinute(h, posted: 1);

        Assert.Equal(ReconnectSetup, next.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpDocumentForeign");
        Assert.Single(Entries(h, "pageNavigated"));
        next.Dispose();
    }

    // ── Pending navigation ────────────────────────────────────────────────────

    [Fact]
    public async Task ForeignDocument_pending_navigation_blocks_neither_actions_nor_start_nor_stop()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.navigate";
        h.Transport.FrameUrl = NewTab;
        var orphan = h.AddOrphan();
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitLog("probeExisting");
        await Eventually(() => h.Transport.HeldCount == 1);

        h.Host.SendAction(SendUp());
        await h.WaitLog("pageActionDelivered");

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(3);
        Assert.Equal([OrphanAttached, OrphanAttached, new CommandCompleted(7)], h.Posted);
        Assert.Single(h.Log.Entries, e => e.Msg == "startReusedAdopted");
        Assert.Equal(0, h.SessionReadyCount);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(5);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(3));

        // The reply after Stop has no effect: no ready session and no CdpLost.
        h.Transport.ReleaseHeld();
        await AssertQuietAfterMinute(h, posted: 5);

        Assert.Equal(0, h.SessionReadyCount);
        Assert.Single(Navigations(h.Transport));
        Assert.True(orphan.HasExited);
        Assert.Empty(h.Launcher.Starts);
    }

    // ── The whole way on the real Orchestrator ────────────────────────────────

    [Fact]
    public async Task ForeignDocument_on_the_orchestrator_gets_pause_after_hello()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        using var h = new Harness();
        await AdoptForeign(h);

        var adopted = orchestrator.Handle(Assert.Single(h.PostedWithSessionReady));
        Assert.DoesNotContain(adopted.Commands, c => c is SendPagePause);

        await NavigateAndSettle(h.Transport, "L2");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);

        var ready = orchestrator.Handle(h.PostedWithSessionReady[1]);
        var pause = Assert.IsType<SendPagePause>(Assert.Single(ready.Commands.OfType<SendPagePause>()));
        h.Host.SendPause(pause);
        await h.WaitLog("pagePauseDelivered");

        var evaluate = Assert.Single(Evaluates(h.Transport));
        Assert.Equal("pause", EnvelopeOf(evaluate).GetProperty("type").GetString());
        Assert.Equal(1, h.SessionReadyCount);
    }

    // ── Document of the app and an unknown origin ─────────────────────────────

    [Theory]
    [InlineData("noRuntime", "reload")]
    [InlineData("unhandled", "ready")]
    public async Task ForeignDocument_app_document_keeps_the_question_and_never_navigates(string result, string action)
    {
        using var h = new Harness();
        h.Transport.FrameUrl = "https://www.netflix.com/watch/1";
        h.Transport.EvaluateResults.Enqueue(result == "noRuntime" ? EvaluateNull : EvaluateString(result));

        await Adopt(h);
        if (result == "noRuntime")
        {
            await Eventually(() => Reloads(h.Transport) == 1);
        }
        else
        {
            await h.WaitSessionReady(1);
        }

        await Task.Delay(100, Ct);
        AssertAdoptionProbed(h, result, action, LogLevel.Info);
        string[] expected = result == "noRuntime" ? [.. AdoptSetup, "Page.reload"] : AdoptSetup;
        Assert.Equal(expected, h.Transport.Methods());
        Assert.Empty(Navigations(h.Transport));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageNavigated" or "cdpDocumentForeign");
    }

    [Theory]
    [InlineData("""{"frameTree":{"frame":{"id":"main","loaderId":"L1"}}}""")]
    [InlineData("""{"frameTree":{"frame":{"id":"main","loaderId":"L1","url":7}}}""")]
    [InlineData("""{"frameTree":{"frame":{"id":"main","loaderId":"L1","url":""}}}""")]
    [InlineData("error")]
    public async Task ForeignDocument_unknown_origin_takes_the_question_path(string tree)
    {
        using var h = new Harness();
        if (tree == "error")
        {
            h.Transport.FailMethod = "Page.getFrameTree";
        }
        else
        {
            h.Transport.FrameTreeResult = tree;
        }

        h.Transport.EvaluateResults.Enqueue(EvaluateString("unhandled"));
        await Adopt(h);
        await h.WaitSessionReady(1);

        AssertAdoptionProbed(h, "unhandled", "ready", LogLevel.Info);
        Assert.Equal(AdoptSetup, h.Transport.Methods());
        Assert.Empty(Navigations(h.Transport));
    }

    // ── Bad manifest ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData("""{ "service": "netflix", "matches": ["https://www.netflix.com"], "startUrl": "https://www.netflix.com/browse", "driverVersion": "0.0.0" }""", "ścieżki")]
    [InlineData("""{ "service": "netflix", "matches": ["https://www.netflix.com/*"], "startUrl": "https://ntp.msn.com/", "driverVersion": "0.0.0" }""", "nie pasuje")]
    public async Task ForeignDocument_bad_manifest_fails_the_adoption_and_the_start_as_page_asset_invalid(string manifest, string reasonPart)
    {
        using (var h = new Harness())
        {
            h.Files[ManifestPath] = manifest;
            h.Transport.FrameUrl = NewTab;
            await Adopt(h);
            await h.WaitPosted(2);

            Assert.Equal([OrphanAttached, new CdpLost(AppId)], h.Posted);
            var unavailable = await h.WaitLog("cdpUnavailable");
            Assert.Equal("pageAssetInvalid", unavailable.Data!["reason"]);
            Assert.Equal(ManifestPath, unavailable.Data["file"]);
            Assert.Contains(reasonPart, (string)unavailable.Data["detail"]!, StringComparison.Ordinal);
            Assert.Equal(0, h.ConnectCalls);
            Assert.Empty(h.Transport.Sent);
        }

        using (var h = new Harness())
        {
            h.Files[ManifestPath] = manifest;
            h.Host.Start(new StartApp(7, AppId));
            await h.WaitPosted(1);

            Assert.Empty(h.Launcher.Starts);
            var failure = StartFailure(h);
            Assert.Equal("pageAssetInvalid", failure.Data!["reason"]);
            Assert.Contains(reasonPart, (string)failure.Data["detail"]!, StringComparison.Ordinal);
        }
    }
}
