using System.Collections.Concurrent;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.3 (AD-10, AD-31): the adoption of a website tile whose browser lived through a restart of MediaStation. The session
/// takes the port of the command line, sends only <c>Page.enable</c> and the script, and adds the binding with the first new document.
/// </summary>
public partial class BrowserHostTests
{
    private static readonly string SiteProfile = Path.Combine(ProfilesDir, SiteId);
    private static readonly AppWindowAttached SiteOrphanAttached = new(SiteId, Harness.OrphanHwnd, Harness.OrphanPid, Adopted: true);

    /// <summary>The CDP methods of an adopted website tile: no binding, no question to the page and no navigation.</summary>
    private static readonly string[] SiteAdoptSetup = ["Page.enable", "Page.addScriptToEvaluateOnNewDocument"];

    private const string SiteTextFocus = """{"v":1,"type":"textFocus","id":null,"payload":{"active":true}}""";

    /// <summary>A probe of the website tile with a live root; waits for the end of the probe.</summary>
    private static async Task<FakeProcess> AdoptSite(Harness h, int? port = 9231)
    {
        var orphan = h.AddOrphan(commandLine: Harness.BrowserLine(port, SiteProfile));
        h.Host.Probe(new ProbeExisting(1, SiteId));
        await h.WaitLog("probeExisting");
        return orphan;
    }

    private const string Sign = "https://login.example/";
    private const string StartsBlank = """{"currentIndex":1,"entries":[{"id":1,"url":"about:blank"},{"id":2,"url":"https://kino.example/start"}]}""";

    private static string PageTarget(string url, string id) =>
        $$"""{"type":"page","url":"{{url}}","webSocketDebuggerUrl":"ws://127.0.0.1:9231/devtools/page/{{id}}"}""";

    /// <summary>
    /// A website tile whose browser has the page list <paramref name="targets"/> (the newest first, as <c>/json/list</c> of Edge). Each
    /// connection to a page gets a new transport with the history of the page.
    /// </summary>
    private static (Harness Harness, ConcurrentQueue<FakeTransport> Opened) SiteWithPages(string[] targets, params (string Id, string History)[] histories)
    {
        var json = "[" + string.Join(',', targets) + "]";
        var opened = new ConcurrentQueue<FakeTransport>();
        FakeTransport Open(Uri uri)
        {
            var history = histories.FirstOrDefault(h => h.Id == uri.Segments[^1]).History ?? OnePage;
            var transport = new FakeTransport { Endpoint = uri, HistoryResult = history };
            if (uri.Segments[^1] == "NEW")
            {
                transport.WindowResult = WindowReply(PopupWindow, "normal");
            }

            opened.Enqueue(transport);
            return transport;
        }

        Harness? harness = null;
        harness = new Harness(
            connect: (port, _) => Task.FromResult<ICdpTransport?>(Open(CdpTargets.PageWebSocketUrl(json, port, harness!.ConnectedWebsite)!)),
            reconnect: (uri, _) => Task.FromResult<ICdpTransport?>(Open(uri)),
            apps: [Site]);
        harness.Pages = port => CdpTargets.WebsitePages(json, port);
        return (harness, opened);
    }

    /// <summary>The page that holds the adopted channel: the only one that got the script.</summary>
    private static string AdoptedPage(IEnumerable<FakeTransport> opened) =>
        Assert.Single(opened, t => t.Methods().Contains("Page.addScriptToEvaluateOnNewDocument")).Endpoint.Segments[^1];

    // E02-REQ-09, DW-601: the list of Edge has the newest target first, and an Edge dialog may stand before the page of the tile.
    [Fact]
    public async Task The_adoption_takes_the_main_page_and_not_a_new_window_or_an_edge_dialog()
    {
        var (harness, opened) = SiteWithPages(
            [PageTarget(Sign, "NEW"), PageTarget("edge://sync-confirmation-dialog/", "EDGE"), PageTarget("https://kino.example/start", "MAIN")],
            ("MAIN", StartsBlank));
        using var h = harness;

        await AdoptSite(h);

        Assert.Equal("MAIN", AdoptedPage(opened));
        Assert.DoesNotContain(opened, t => t.Endpoint.Segments[^1] == "EDGE");
        Assert.Equal([SiteOrphanAttached], h.Posted.Take(1));
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
        AssertNoAddressOrName(h);
    }

    // E02-REQ-09: the main page is the only one whose history starts with about:blank; without one such page, the last on the list.
    [Theory]
    [InlineData("NEW,MAIN", "MAIN", "MAIN")]
    [InlineData("MAIN,NEW", "MAIN", "MAIN")]
    [InlineData("NEW,MAIN", "", "MAIN")]
    [InlineData("MAIN,NEW", "", "NEW")]
    [InlineData("NEW,MAIN", "NEW,MAIN", "MAIN")]
    public async Task The_adoption_takes_the_page_that_started_blank_else_the_last_of_the_list(string list, string blank, string expected)
    {
        var (harness, opened) = SiteWithPages(
            list.Split(',').Select(id => PageTarget(Sign, id)).ToArray(),
            blank.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(id => (id, StartsBlank)).ToArray());
        using var h = harness;

        await AdoptSite(h);

        Assert.Equal(expected, AdoptedPage(opened));
        Assert.All(
            opened.Where(t => !t.Methods().Contains("Page.addScriptToEvaluateOnNewDocument")),
            t => Assert.Equal(["Page.getNavigationHistory"], t.Methods()));
    }

    // E02-REQ-09: one page of the site beside an Edge dialog: the channel goes to the page, not to the dialog.
    [Fact]
    public async Task The_adoption_of_one_page_beside_an_edge_dialog_connects_to_the_page()
    {
        var (harness, opened) = SiteWithPages(
            [PageTarget("edge://sync-confirmation-dialog/", "EDGE"), PageTarget("https://kino.example/start", "MAIN")]);
        using var h = harness;

        await AdoptSite(h);

        Assert.True(h.ConnectedWebsite);
        Assert.Equal("MAIN", AdoptedPage(opened));
    }

    // E02-REQ-09, E02-REQ-11: an adopted tile with a second window. The first fact has both windows; the observer connects the other
    // page without a binding, puts its window in full screen and makes it current; a new start reuses that view.
    [Fact]
    public async Task An_adopted_website_with_two_windows_connects_the_new_one_and_makes_it_current()
    {
        var (harness, opened) = SiteWithPages(
            [PageTarget(Sign, "NEW"), PageTarget("https://kino.example/start", "MAIN")],
            ("MAIN", StartsBlank));
        using var h = harness;
        h.Windows = _ => [PopupHandle, Harness.OrphanHwnd];
        await AdoptSite(h);
        var first = Assert.IsType<AppWindowAttached>(h.Posted[0]);
        Assert.Equal((Harness.OrphanHwnd, true), (first.Hwnd, first.Adopted));
        Assert.Equal([PopupHandle], first.OtherHwnds!);

        await ReadOnce(h);
        await Eventually(() => h.Posted.OfType<AppWindowAttached>().Count() == 2);

        var current = h.Posted.OfType<AppWindowAttached>().Last();
        Assert.Equal((PopupHandle, true), (current.Hwnd, current.Adopted));
        Assert.Equal([Harness.OrphanHwnd], current.OtherHwnds!);
        var popup = opened.Last(t => t.Endpoint.Segments[^1] == "NEW");
        Assert.Equal(
            ["Page.enable", "Page.addScriptToEvaluateOnNewDocument", "Browser.getWindowForTarget", "Browser.setWindowBounds"],
            popup.Methods());
        popup.Push(SiteNavigated);
        await Eventually(() => popup.Methods().Contains("Runtime.addBinding"));

        h.Host.Start(new StartApp(7, SiteId));
        await Eventually(() => h.Posted.OfType<CommandCompleted>().Any(done => done.CmdId == 7));

        var reused = h.Posted.OfType<AppWindowAttached>().Last();
        Assert.Equal((PopupHandle, true), (reused.Hwnd, reused.Adopted));
        Assert.Equal([Harness.OrphanHwnd], reused.OtherHwnds!);
        Assert.Empty(h.Launcher.Starts);
    }

    // E02-REQ-09: without CDP the first fact already names every window of the tile.
    [Fact]
    public async Task An_adopted_website_without_cdp_still_names_every_window()
    {
        using var h = new Harness(connect: (_, _) => Task.FromResult<ICdpTransport?>(null), apps: [Site]);
        h.Windows = _ => [SecondHandle, Harness.OrphanHwnd];

        await AdoptSite(h);

        var first = Assert.IsType<AppWindowAttached>(h.Posted[0]);
        Assert.Equal([SecondHandle], first.OtherHwnds!);
    }

    /// <summary>Starts a probe and moves the clock in steps of the list interval until the probe ends.</summary>
    private static async Task AdoptInSteps(Harness h, TimeSpan step, int steps)
    {
        h.AddOrphan(commandLine: Harness.BrowserLine(9231, SiteProfile));
        h.Host.Probe(new ProbeExisting(1, SiteId));
        for (var i = 0; i < steps; i++)
        {
            await Eventually(() => h.Time.HasActiveTimerDueAt(h.Time.GetUtcNow() + step));
            h.Time.Advance(step);
        }

        await h.WaitLog("probeExisting");
    }

    // E02-REQ-09: a failed read of the list, or a list without a page of the site, is read again.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_adoption_reads_the_list_again_until_it_has_a_page(bool failedRead)
    {
        var (harness, opened) = SiteWithPages([PageTarget("https://kino.example/start", "MAIN")]);
        using var h = harness;
        var pages = h.Pages;
        h.Pages = port => h.PageReads == 1 ? (failedRead ? null : []) : pages(port);

        await AdoptInSteps(h, TimeSpan.FromMilliseconds(250), 1);

        Assert.Equal("MAIN", AdoptedPage(opened));
        Assert.DoesNotContain(h.Posted, message => message is CdpLost);
    }

    // E02-REQ-09: without any page the adoption ends at the connect deadline.
    [Fact]
    public async Task The_adoption_without_a_page_is_cdp_lost_at_the_connect_deadline()
    {
        var (harness, opened) = SiteWithPages([PageTarget("edge://sync-confirmation-dialog/", "EDGE")]);
        using var h = harness;

        await AdoptInSteps(h, TimeSpan.FromMilliseconds(250), 60);

        Assert.Empty(opened);
        Assert.Equal([SiteOrphanAttached, new CdpLost(SiteId)], h.Posted);
        Assert.Equal("notConnected", Assert.Single(h.Log.Entries, e => e.Msg == "cdpUnavailable").Data!["reason"]);
    }

    /// <summary>A website tile with the pages NEW and MAIN (the main one, which started blank), whose connections the test makes.</summary>
    private static Harness SiteWithTwoPages(Func<string, FakeTransport, FakeTransport?> open, ConcurrentQueue<FakeTransport> opened) =>
        new(
            reconnect: (uri, _) =>
            {
                var id = uri.Segments[^1];
                var transport = open(id, new FakeTransport { Endpoint = uri, HistoryResult = id == "MAIN" ? StartsBlank : OnePage });
                if (transport is not null)
                {
                    opened.Enqueue(transport);
                }

                return Task.FromResult<ICdpTransport?>(transport);
            },
            apps: [Site])
        {
            Pages = port => [PageUri("NEW", port), PageUri("MAIN", port)],
        };

    // E02-REQ-09: a page that refuses the connection or does not answer has no blank start, and the choice goes on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_page_that_does_not_answer_does_not_stop_the_choice_of_the_main_page(bool hangs)
    {
        var opened = new ConcurrentQueue<FakeTransport>();
        using var h = SiteWithTwoPages(
            (id, transport) =>
            {
                transport.HoldMethod = id == "NEW" ? "Page.getNavigationHistory" : null;
                return id == "NEW" && !hangs ? null : transport;
            },
            opened);

        await AdoptInSteps(h, TimeSpan.FromSeconds(2), hangs ? 1 : 0);

        Assert.Equal("MAIN", AdoptedPage(opened));
        Assert.DoesNotContain(h.Posted, message => message is CdpLost);
    }

    // E02-REQ-09: the connection to the chosen page fails once: the adoption reads the list and chooses again.
    [Fact]
    public async Task A_failed_connection_to_the_chosen_page_is_tried_again()
    {
        var opened = new ConcurrentQueue<FakeTransport>();
        var mainConnects = 0;
        using var h = SiteWithTwoPages(
            (id, transport) => id == "MAIN" && Interlocked.Increment(ref mainConnects) == 2 ? null : transport,
            opened);

        await AdoptInSteps(h, TimeSpan.FromMilliseconds(250), 1);

        Assert.Equal("MAIN", AdoptedPage(opened));
        Assert.DoesNotContain(h.Posted, message => message is CdpLost);
    }

    // E02-REQ-09, DW-601: a window that opens between the read of one page and the connection does not become the main page.
    [Fact]
    public async Task A_window_that_opens_while_the_adoption_connects_is_not_the_main_page()
    {
        var opened = new ConcurrentQueue<FakeTransport>();
        FakeTransport Open(Uri uri)
        {
            var transport = new FakeTransport { Endpoint = uri, HistoryResult = uri.Segments[^1] == "MAIN" ? StartsBlank : OnePage };
            opened.Enqueue(transport);
            return transport;
        }

        using var h = new Harness(
            connect: (port, _) => Task.FromResult<ICdpTransport?>(Open(PageUri("NEW", port))),
            reconnect: (uri, _) => Task.FromResult<ICdpTransport?>(Open(uri)),
            apps: [Site]);
        h.Pages = port => h.PageReads == 1 ? [PageUri("MAIN", port)] : [PageUri("NEW", port), PageUri("MAIN", port)];

        await AdoptInSteps(h, TimeSpan.FromMilliseconds(250), 1);

        Assert.Equal("MAIN", AdoptedPage(opened));
        Assert.True(opened.First().Disposed);
    }

    // E02-REQ-07: only the pages of the first read after an adoption wait for a new document; a window that opens later has the binding.
    [Fact]
    public async Task A_window_that_opens_after_the_adoption_gets_the_binding_at_once()
    {
        var popup = new Popup("NEW");
        using var h = new Harness(
            connect: (port, _) => Task.FromResult<ICdpTransport?>(new FakeTransport { Endpoint = PageUri("MAIN", port) }),
            reconnect: (_, _) => Task.FromResult<ICdpTransport?>(popup.Connect()),
            apps: [Site]);
        h.Pages = port => [PageUri("MAIN", port)];
        h.Windows = _ => [Harness.OrphanHwnd];
        await AdoptSite(h);
        await ReadOnce(h);

        h.Pages = port => [PageUri("NEW", port), PageUri("MAIN", port)];
        h.Windows = _ => [PopupHandle, Harness.OrphanHwnd];
        await ReadOnce(h);
        await Eventually(() => popup.Opened.Count == 1 && popup.Transport.Methods().Contains("Browser.setWindowBounds"));
        await ReadOnce(h);
        await Eventually(() => h.Posted.OfType<AppWindowAttached>().Count() == 2);

        Assert.Equal("Runtime.addBinding", popup.Transport.Methods()[0]);
        popup.Transport.PushBinding("__msBridge", SiteTextFocus);
        await Eventually(() => h.Posted.Contains(new PageTextFocusReported(SiteId, true)));
    }

    // E02-REQ-09: with one page the adoption reads no history.
    [Fact]
    public async Task The_adoption_of_one_page_reads_no_history()
    {
        var (harness, opened) = SiteWithPages([PageTarget("https://kino.example/start", "MAIN")]);
        using var h = harness;

        await AdoptSite(h);

        Assert.Equal(SiteAdoptSetup, Assert.Single(opened).Methods());
    }

    [Fact]
    public async Task The_probe_adopts_a_website_on_the_port_of_its_command_line_without_a_binding_and_a_navigation()
    {
        var transport = SiteTransport(9231);
        using var h = SiteHarness(transport);

        await AdoptSite(h);

        Assert.Equal([SiteOrphanAttached], h.Posted);
        Assert.Equal(SiteAdoptSetup, transport.Methods());
        AssertWebsiteScript(transport.Sent[1]);
        Assert.Equal(9231, h.ConnectedPort);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal("adopted", h.Log.Entries.Single(e => e.Msg == "probeExisting").Data!["outcome"]);
        Assert.Equal(SiteId, h.Log.Entries.Single(e => e.Msg == "appAdopted").Data!["appId"]);
        var connected = h.Log.Entries.Single(e => e.Msg == "cdpConnected");
        Assert.Equal(["adopted", "appId", "cdpPort"], connected.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(true, connected.Data["adopted"]);
        Assert.Equal(9231, connected.Data["cdpPort"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
        AssertNoAddressOrName(h);
    }

    [Fact]
    public async Task An_adopted_website_adds_the_binding_only_with_its_first_new_document()
    {
        var transport = SiteTransport(9231);
        using var h = SiteHarness(transport);
        await AdoptSite(h);

        transport.PushBinding("__msBridge", SiteHello);
        transport.PushBinding("__msBridge", SiteTextFocus);
        transport.Push(SiteChildNavigated);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageMessageRejected") == 2);
        await Task.Delay(50, Ct);

        Assert.All(h.Log.Entries.Where(e => e.Msg == "pageMessageRejected"), e => Assert.Equal("notAllowed", e.Data!["reason"]));
        Assert.Equal([SiteOrphanAttached], h.PostedAll);
        Assert.Equal(SiteAdoptSetup, transport.Methods());

        transport.Push(SiteNavigated);
        await Eventually(() => transport.Methods().Length == SiteAdoptSetup.Length + 1);
        AssertWebsiteBinding(transport.Sent[^1]);
        transport.PushBinding("__msBridge", SiteHello);
        transport.PushBinding("__msBridge", SiteTextFocus);
        await h.WaitSessionReady(1);
        await h.WaitPosted(2);

        Assert.Equal([SiteOrphanAttached, new PageTextFocusReported(SiteId, true)], h.Posted);
        Assert.Contains(new PageSessionReady(SiteId), h.PostedAll);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_dropped_channel_of_an_adopted_website_adds_the_binding_only_after_a_new_document(bool navigated)
    {
        var first = SiteTransport(9231);
        using var h = SiteHarness(first);
        var second = SiteTransport(9231);
        h.Reconnects.Enqueue(second);
        await AdoptSite(h);
        if (navigated)
        {
            first.Push(SiteNavigated);
            await Eventually(() => first.Methods().Length == SiteAdoptSetup.Length + 1);
        }

        var closedAt = await Drop(h, first);
        await StepToAttempt(h, closedAt, 250, 1);
        await h.WaitLog("cdpReconnected");

        Assert.Equal(navigated ? InstallSetup : SiteAdoptSetup, second.Methods());
        Assert.Equal([SiteOrphanAttached], h.Posted);
    }

    [Fact]
    public async Task A_start_of_an_adopted_website_reuses_its_window_without_a_browser_and_without_cdp()
    {
        var transport = SiteTransport(9231);
        using var h = SiteHarness(transport);
        await AdoptSite(h);

        h.Host.Start(new StartApp(7, SiteId));
        await h.WaitPosted(3);

        Assert.Equal([SiteOrphanAttached, SiteOrphanAttached, new CommandCompleted(7)], h.Posted);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal(1, h.ConnectCalls);
        Assert.Equal(SiteAdoptSetup, transport.Methods());
    }

    [Fact]
    public async Task Another_website_does_not_take_the_port_of_an_adopted_one()
    {
        var other = new WebsiteApp("site-ffffffff", AppCategory.Audio, "Radio", "https://radio.example/");
        using var h = new Harness(connect: (port, _) => Task.FromResult<ICdpTransport?>(SiteTransport(port)), apps: [Site, other]);
        await AdoptSite(h, 9220);

        h.Host.Start(new StartApp(2, other.Id));
        await Eventually(() => h.Posted.OfType<CommandCompleted>().Any());

        Assert.Equal(9221, Port(Assert.Single(h.Launcher.Starts).Args));
    }

    [Theory]
    [InlineData("noPort", "noDebuggingPort")]
    [InlineData("badPort", "noDebuggingPort")]
    [InlineData("notConnected", "notConnected")]
    [InlineData("setupPage", "setupFailed")]
    [InlineData("setupScript", "setupFailed")]
    [InlineData("noScript", "pageAssetMissing")]
    public async Task An_adopted_website_without_cdp_stays_and_is_cdp_lost(string scenario, string reason)
    {
        var transport = SiteTransport(9231);
        transport.FailMethod = scenario switch
        {
            "setupPage" => "Page.enable",
            "setupScript" => "Page.addScriptToEvaluateOnNewDocument",
            _ => null,
        };
        using var h = scenario == "notConnected"
            ? new Harness(connect: (_, _) => Task.FromResult<ICdpTransport?>(null), apps: [Site])
            : SiteHarness(transport);
        if (scenario == "noScript")
        {
            h.Files.TryRemove(WebsiteScriptPath, out _);
        }

        var orphan = await AdoptSite(h, scenario switch { "noPort" => null, "badPort" => 92310, _ => 9231 });

        Assert.Equal([SiteOrphanAttached, new CdpLost(SiteId)], h.Posted);
        var warn = Assert.Single(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.Equal(reason, warn.Data!["reason"]);
        Assert.Equal(true, warn.Data["adopted"]);
        Assert.False(warn.Data.ContainsKey("detail"));
        Assert.Single(h.Log.Entries, e => e.Msg == "appAdopted");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpConnected");
        if (scenario is "noPort" or "badPort" or "noScript")
        {
            Assert.Equal(0, h.ConnectCalls);
        }

        Assert.False(orphan.HasExited);
        Assert.Equal(0, orphan.KillCalls + orphan.CloseCalls);
        AssertNoAddressOrName(h);

        // The session stays, so Close of the AppMenu ends the browser.
        h.Host.Stop(new StopApp(8, SiteId));
        await h.WaitPosted(4);
        Assert.Equal([new ProcessExited(SiteId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.True(orphan.HasExited);
    }

    [Fact]
    public async Task An_adopted_website_whose_channel_does_not_come_back_is_cdp_lost_at_30_seconds()
    {
        var transport = SiteTransport(9231);
        using var h = SiteHarness(transport);
        var orphan = await AdoptSite(h);

        await Drop(h, transport);
        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(2);

        Assert.Equal([SiteOrphanAttached, new CdpLost(SiteId)], h.Posted);
        Assert.False(orphan.HasExited);
    }

    [Fact]
    public async Task An_adopted_website_whose_setup_hangs_is_cdp_lost_at_the_connect_deadline()
    {
        var transport = SiteTransport(9231);
        transport.HoldMethod = "Page.addScriptToEvaluateOnNewDocument";
        using var h = SiteHarness(transport);
        h.AddOrphan(commandLine: Harness.BrowserLine(9231, SiteProfile));

        h.Host.Probe(new ProbeExisting(1, SiteId));
        await Eventually(() => transport.HeldCount == 1);
        h.Time.Advance(TimeSpan.FromSeconds(15));
        await h.WaitLog("probeExisting");

        Assert.Equal([SiteOrphanAttached, new CdpLost(SiteId)], h.Posted);
        var warn = Assert.Single(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.Equal("setupFailed", warn.Data!["reason"]);
        Assert.Equal(true, warn.Data["adopted"]);
    }

    [Fact]
    public async Task A_probe_of_a_website_that_fails_logs_no_text_of_the_error()
    {
        using var h = SiteHarness(SiteTransport());
        h.CommandLinesThrow = new InvalidOperationException("kino.example");

        h.Host.Probe(new ProbeExisting(1, SiteId));
        var probed = await h.WaitLog("probeExisting");

        Assert.Equal("failed", probed.Data!["outcome"]);
        var failed = h.Log.Entries.Single(e => e.Msg == "browserProbeFailed");
        Assert.Equal(LogLevel.Warn, failed.Level);
        Assert.Equal(["appId", "error"], failed.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.Empty(h.Posted);
        AssertNoAddressOrName(h);
    }

    [Theory]
    [InlineData("none", "notRunning")]
    [InlineData("noWindow", "noWindow")]
    [InlineData("session", "sessionExists")]
    public async Task The_probe_of_a_website_without_an_adoptable_browser_does_nothing(string scenario, string outcome)
    {
        using var h = SiteHarness(SiteTransport());
        if (scenario == "session")
        {
            h.Host.Start(new StartApp(7, SiteId));
            await h.WaitPosted(2);
        }

        if (scenario != "none")
        {
            h.AddOrphan(commandLine: Harness.BrowserLine(9231, SiteProfile), window: scenario != "noWindow");
        }

        h.Host.Probe(new ProbeExisting(1, SiteId));
        var probed = await h.WaitLog("probeExisting");

        Assert.Equal(outcome, probed.Data!["outcome"]);
        Assert.Equal(scenario == "session" ? 2 : 0, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "appAdopted");
        Assert.Empty(h.Opened);
    }

    [Theory]
    [InlineData("\"C:\\Edge\\msedge.exe\" --remote-debugging-port=9231 --kiosk about:blank", 9231)]
    [InlineData("msedge.exe \"--remote-debugging-port=9231\"", 9231)]
    [InlineData("msedge.exe --remote-debugging-port=92310", null)]
    [InlineData("msedge.exe --remote-debugging-port=0", null)]
    [InlineData("msedge.exe --remote-debugging-port=abc", null)]
    [InlineData("msedge.exe --remote-debugging-port=-1", null)]
    [InlineData("msedge.exe --remote-debugging-port=", null)]
    [InlineData("msedge.exe --kiosk about:blank", null)]
    [InlineData("msedge.exe --remote-debugging-port=9220 --remote-debugging-port=9231", 9231)]
    [InlineData("msedge.exe --remote-debugging-port=9220 --remote-debugging-port=x", null)]
    [InlineData("", null)]
    public void The_debugging_port_of_a_command_line_is_the_last_whole_token(string commandLine, int? port) =>
        Assert.Equal(port, BrowserLaunch.DebuggingPort(commandLine));
}
