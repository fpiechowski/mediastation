using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Tickets 2.1 and 2.3: an own website tile in the BrowserHost (AD-31): start, port, Back, the messages of its small script and
/// reconnect. The adoption is in <c>BrowserHostTests.WebsiteAdoption.cs</c>.
/// </summary>
public partial class BrowserHostTests
{
    private const string SiteId = "site-0a1b2c3d";
    private const string SiteUrl = "https://kino.example/start";
    private static readonly WebsiteApp Site = new(SiteId, AppCategory.Video, "Kino domowe", SiteUrl);
    private static readonly string[] WebsiteStart =
        ["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument", "Browser.getVersion", "Page.navigate"];

    private const string SiteHello = """{"v":1,"type":"hello","id":null,"payload":{"service":"website","driverVersion":null,"webdriver":false}}""";

    private const string SiteNavigated = """{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://kino.example/start"}}}""";

    private const string SiteChildNavigated = """{"method":"Page.frameNavigated","params":{"frame":{"id":"child","parentId":"main","url":"https://kino.example/frame"}}}""";

    private static void AssertWebsiteBinding(JsonElement message)
    {
        Assert.Equal("Runtime.addBinding", message.GetProperty("method").GetString());
        var parameters = message.GetProperty("params");
        Assert.Equal("__msBridge", parameters.GetProperty("name").GetString());
        Assert.Equal("__msWebsite", parameters.GetProperty("executionContextName").GetString());
    }

    private static void AssertWebsiteScript(JsonElement message)
    {
        Assert.Equal("Page.addScriptToEvaluateOnNewDocument", message.GetProperty("method").GetString());
        var parameters = message.GetProperty("params");
        Assert.Equal("__msWebsite", parameters.GetProperty("worldName").GetString());
        Assert.Equal("(function (__msPageConfig) {\n(config) => {}\n})({\"binding\":\"__msBridge\"});", parameters.GetProperty("source").GetString());
    }

    private static FakeTransport SiteTransport(int port = 9220) => new() { Endpoint = new Uri($"ws://127.0.0.1:{port}/devtools/page/{FakeTransport.TargetId}") };

    private static Harness SiteHarness(FakeTransport transport, IReadOnlyList<AppEntry>? apps = null, Func<BrowserKind, string?>? resolve = null) =>
        new(resolve: resolve, connect: (_, _) => Task.FromResult<ICdpTransport?>(transport), apps: apps ?? [Site]);

    private static async Task<Harness> StartedSite(FakeTransport transport)
    {
        var h = SiteHarness(transport);
        h.Host.Start(new StartApp(1, SiteId));
        await h.WaitPosted(2);
        return h;
    }

    private static int Port(IReadOnlyList<string> args) =>
        int.Parse(args.Single(a => a.StartsWith("--remote-debugging-port=", StringComparison.Ordinal)).Split('=')[1], System.Globalization.CultureInfo.InvariantCulture);

    private static void AssertNoAddressOrName(Harness h)
    {
        var texts = h.Log.Entries.SelectMany(e => e.Data?.Values ?? []).Select(v => v is IEnumerable<string> many ? string.Join(' ', many) : v?.ToString() ?? string.Empty);
        Assert.DoesNotContain(texts, text => text.Contains("kino.example", StringComparison.OrdinalIgnoreCase) || text.Contains("Kino domowe", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_website_tile_starts_Edge_on_a_free_port_with_only_its_small_script_and_navigates()
    {
        var transport = SiteTransport();
        var kinds = new System.Collections.Concurrent.ConcurrentQueue<BrowserKind>();
        using var h = SiteHarness(transport, resolve: kind =>
        {
            kinds.Enqueue(kind);
            return Exe;
        });

        h.Host.Start(new StartApp(7, SiteId));
        await h.WaitPosted(2);

        Assert.Equal([new AppWindowAttached(SiteId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)], h.Posted);
        Assert.Equal([BrowserKind.Edge], kinds);
        var args = Assert.Single(h.Launcher.Starts).Args;
        Assert.Contains($"--user-data-dir={Path.Combine(ProfilesDir, SiteId)}", args);
        Assert.Contains("--remote-debugging-port=9220", args);
        Assert.Contains("--kiosk", args);
        Assert.Equal("about:blank", args[^1]);
        Assert.Equal(9220, h.ConnectedPort);
        Assert.Equal(WebsiteStart, transport.Methods());
        AssertWebsiteBinding(transport.Sent[0]);
        AssertWebsiteScript(transport.Sent[2]);
        Assert.Equal(SiteUrl, transport.Sent[^1].GetProperty("params").GetProperty("url").GetString());
        var connected = h.Log.Entries.Single(e => e.Msg == "cdpConnected");
        Assert.Equal(["appId", "browserVersion", "cdpPort"], connected.Data!.Keys.Order(StringComparer.Ordinal));
        AssertNoAddressOrName(h);
    }

    // AD-25, E02-REQ-12: a page of a later registry starts without a restart, and the navigation gets the canonical address.
    [Fact]
    public async Task A_page_of_a_new_registry_starts_and_navigates_to_the_canonical_form_of_its_address()
    {
        var transport = SiteTransport();
        using var h = SiteHarness(transport, [Netflix]);
        h.Host.SetRegistry(new SetAppRegistry(0) { Entries = [Netflix, Site with { Url = "HTTPS://KINO.example" }] });

        h.Host.Start(new StartApp(1, SiteId));
        await h.WaitPosted(2);

        Assert.Equal("https://kino.example/", transport.Sent[^1].GetProperty("params").GetProperty("url").GetString());
    }

    // INV-5, AD-25: a tile added while Netflix runs gives its host a new registry; the running session does not feel it.
    [Fact]
    public async Task A_new_registry_leaves_a_running_Netflix_alone()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        var sent = h.Transport.Sent.Count;

        h.Host.SetRegistry(new SetAppRegistry(0) { Entries = [Netflix, Site] });
        await Task.Delay(50, Ct);

        Assert.Equal(2, h.Posted.Count);
        Assert.Equal(sent, h.Transport.Sent.Count);
        Assert.False(h.Transport.Disposed);
        h.Host.Renew(new RenewSession(8, AppId));
        Assert.Equal("renewing", (await h.WaitLog("renewSession")).Data!["outcome"]);
        h.Host.Stop(new StopApp(9, AppId));
        await h.WaitPosted(4);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(9)], h.Posted.Skip(2));
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.Single(h.Launcher.Starts);
    }

    // E02-REQ-12: the open page stays where it is, also when its channel comes back after the change.
    [Fact]
    public async Task A_new_address_does_not_navigate_the_running_page_not_even_after_a_reconnect()
    {
        var first = SiteTransport();
        using var h = await StartedSite(first);
        var second = SiteTransport();
        h.Reconnects.Enqueue(second);

        h.Host.SetRegistry(new SetAppRegistry(0) { Entries = [Site with { Url = "https://nowe.example" }] });
        h.Host.Renew(new RenewSession(2, SiteId));
        await h.WaitLog("renewSession");
        await Eventually(() => h.Time.HasTimerDueAt(h.Time.GetUtcNow().AddMilliseconds(250)));
        h.Time.Advance(TimeSpan.FromMilliseconds(250));
        await h.WaitSessionReady(1);

        Assert.Equal(WebsiteStart, first.Methods());
        Assert.Equal(InstallSetup, second.Methods());
        Assert.Single(h.Launcher.Starts);
    }

    [Fact]
    public async Task The_port_of_a_website_is_none_of_apps_json_and_has_no_listener()
    {
        var transport = SiteTransport(9221);
        using var h = SiteHarness(transport, [Netflix with { CdpPort = 9224 }, Site]);
        h.BusyPorts[9220] = true;

        h.Host.Start(new StartApp(1, SiteId));
        await h.WaitPosted(2);

        Assert.Equal(9221, Port(Assert.Single(h.Launcher.Starts).Args));
    }

    [Fact]
    public async Task Without_a_free_port_the_start_fails_with_port_in_use_and_starts_no_process()
    {
        using var h = SiteHarness(SiteTransport(), [Netflix, Site]);
        for (var port = 9220; port <= 9239; port++)
        {
            if (port != Netflix.CdpPort)
            {
                h.BusyPorts[port] = true;
            }
        }

        h.Host.Start(new StartApp(3, SiteId));
        await h.WaitPosted(1);

        Assert.Equal([new CommandFailed(3, ErrorCode.PortInUse)], h.Posted);
        Assert.Empty(h.Launcher.Starts);
        var failed = h.Log.Entries.Single(e => e.Msg == "browserStartFailed");
        Assert.Equal("noFreePort", failed.Data!["reason"]);
        AssertNoAddressOrName(h);
    }

    [Fact]
    public async Task Two_websites_that_start_together_get_different_ports()
    {
        var other = new WebsiteApp("site-ffffffff", AppCategory.Audio, "Radio", "https://radio.example/");
        using var h = new Harness(connect: (port, _) => Task.FromResult<ICdpTransport?>(SiteTransport(port)), apps: [Site, other]);

        h.Host.Start(new StartApp(1, SiteId));
        h.Host.Start(new StartApp(2, other.Id));
        await Eventually(() => h.Posted.OfType<CommandCompleted>().Count() == 2);

        var ports = h.Launcher.Starts.Select(s => Port(s.Args)).Order().ToArray();
        Assert.Equal([9220, 9221], ports);
    }

    [Theory]
    [InlineData("net::ERR_NAME_NOT_RESOLVED", true)]
    [InlineData("https://kino.example/start failed", false)]
    public async Task A_failed_navigation_completes_the_start_and_logs_only_a_browser_error_name(string errorText, bool logged)
    {
        var transport = SiteTransport();
        transport.NavigateResult = JsonSerializer.Serialize(new Dictionary<string, string> { ["frameId"] = "F1", ["errorText"] = errorText });

        using var h = await StartedSite(transport);

        Assert.Contains(new CommandCompleted(1), h.Posted);
        var warn = h.Log.Entries.Single(e => e.Msg == "pageNavigateFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(logged ? ["appId", "errorText"] : ["appId"], warn.Data!.Keys.Order(StringComparer.Ordinal));
        if (logged)
        {
            Assert.Equal(errorText, warn.Data["errorText"]);
        }

        AssertNoAddressOrName(h);
    }

    [Theory]
    [InlineData("Runtime.addBinding")]
    [InlineData("Page.enable")]
    [InlineData("Page.addScriptToEvaluateOnNewDocument")]
    [InlineData("Page.navigate")]
    public async Task A_failed_setup_is_cdp_unavailable_without_the_text_of_the_error(string method)
    {
        var transport = SiteTransport();
        transport.FailMethod = method;
        using var h = SiteHarness(transport);

        h.Host.Start(new StartApp(5, SiteId));
        await h.WaitPosted(2);

        Assert.Contains(new CommandFailed(5, ErrorCode.CdpUnavailable), h.Posted);
        var failed = h.Log.Entries.Single(e => e.Msg == "cdpUnavailable");
        Assert.Null(failed.Data!["detail"]);
        Assert.Equal(9220, failed.Data["cdpPort"]);
        AssertNoAddressOrName(h);
    }

    [Theory]
    [InlineData("""{"v":1,"type":"trustedKey","id":null,"payload":{"key":"Space"}}""")]
    [InlineData("""{"v":1,"type":"playback","id":null,"payload":{"playing":true}}""")]
    [InlineData("""{"v":1,"type":"action","id":null,"payload":{"key":"ok"}}""")]
    [InlineData("""{"v":1,"type":"screen","id":null,"payload":{"screen":"browse"}}""")]
    [InlineData("""{"v":2,"type":"hello","id":null,"payload":{}}""")]
    [InlineData("""{"v":1,"type":"textFocus","id":null,"payload":{"active":"true"}}""")]
    [InlineData("kino.example")]
    public async Task A_message_of_the_page_of_a_website_gives_no_event_and_no_command(string payload)
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);
        var posted = h.PostedAll.Count;
        var sent = transport.Sent.Count;

        transport.PushBinding("__msBridge", payload);
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(SiteId, rejected.Data!["appId"]);
        Assert.Equal("notAllowed", rejected.Data["reason"]);
        Assert.Equal(posted, h.PostedAll.Count);
        Assert.Equal(sent, transport.Sent.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageHello" or "pageTextFocus" or "pageVersionRejected");
        AssertNoAddressOrName(h);
    }

    [Fact]
    public async Task A_call_of_another_binding_is_not_allowed()
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);

        transport.PushBinding("__other", SiteHello);
        var rejected = await h.WaitLog("pageMessageRejected");

        Assert.Equal("notAllowed", rejected.Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageHello");
    }

    [Fact]
    public async Task The_hello_of_the_script_makes_the_session_ready_and_logs_only_the_app()
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);

        transport.PushBinding("__msBridge", SiteHello);
        await h.WaitSessionReady(1);

        Assert.Contains(new PageSessionReady(SiteId), h.PostedAll);
        Assert.Equal(["appId"], h.Log.Entries.Single(e => e.Msg == "pageHello").Data!.Keys);
        Assert.Equal(WebsiteStart, transport.Methods());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_text_field_of_the_page_reaches_the_orchestrator_without_its_content(bool active)
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);

        transport.PushBinding("__msBridge", TextFocusEnvelope($$"""{"active":{{(active ? "true" : "false")}},"text":"tajne"}"""));
        await h.WaitPosted(3);

        Assert.Equal(new PageTextFocusReported(SiteId, active), h.Posted[2]);
        var entry = h.Log.Entries.Single(e => e.Msg == "pageTextFocus");
        Assert.Equal(["active", "appId"], entry.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(WebsiteStart, transport.Methods());
    }

    [Fact]
    public async Task A_new_document_of_the_main_frame_gets_the_binding_again_and_a_child_frame_does_not()
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);

        transport.Push(SiteChildNavigated);
        transport.Push(SiteNavigated);
        await Eventually(() => transport.Methods().Length == WebsiteStart.Length + 1);
        await Task.Delay(50, Ct);

        Assert.Equal(WebsiteStart.Length + 1, transport.Methods().Length);
        AssertWebsiteBinding(transport.Sent[^1]);
    }

    [Fact]
    public async Task A_binding_that_cannot_be_added_again_is_a_warning_without_the_text_of_the_error()
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);
        transport.FailMethod = "Runtime.addBinding";

        transport.Push(SiteNavigated);
        var warn = await h.WaitLog("bindingRefreshFailed");

        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(["appId"], warn.Data!.Keys);
    }

    [Theory]
    [InlineData(null, "pageAssetMissing")]
    [InlineData(" ", "pageAssetInvalid")]
    public async Task Without_the_script_of_a_website_the_start_fails_and_starts_no_process(string? source, string reason)
    {
        using var h = SiteHarness(SiteTransport());
        if (source is null)
        {
            h.Files.TryRemove(WebsiteScriptPath, out _);
        }
        else
        {
            h.Files[WebsiteScriptPath] = source;
        }

        h.Host.Start(new StartApp(3, SiteId));
        await h.WaitPosted(1);

        Assert.Equal([new CommandFailed(3, ErrorCode.Unexpected)], h.Posted);
        var failed = h.Log.Entries.Single(e => e.Msg == "browserStartFailed");
        Assert.Equal(reason, failed.Data!["reason"]);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal(0, h.ConnectCalls);
        AssertNoAddressOrName(h);
    }

    private const string History = """{"currentIndex":2,"entries":[{"id":1,"url":"about:blank"},{"id":2,"url":"https://kino.example/start"},{"id":3,"url":"https://kino.example/b"}]}""";

    [Fact]
    public async Task Back_goes_to_the_previous_entry_of_the_history()
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);
        transport.HistoryResult = History;

        h.Host.NavigateBack(new NavigateBack(9, SiteId));
        await Eventually(() => h.Posted.OfType<PageBackAnswered>().Any());

        Assert.Equal(new PageBackAnswered(SiteId, 9, Handled: true), h.Posted.OfType<PageBackAnswered>().Single());
        Assert.Equal(["Page.getNavigationHistory", "Page.navigateToHistoryEntry"], transport.Methods()[WebsiteStart.Length..]);
        Assert.Equal(2, transport.Sent[^1].GetProperty("params").GetProperty("entryId").GetInt32());
    }

    [Theory]
    [InlineData("""{"currentIndex":1,"entries":[{"id":1,"url":"about:blank"},{"id":2,"url":"https://kino.example/start"}]}""")]
    [InlineData("""{"currentIndex":0,"entries":[{"id":1,"url":"about:blank"}]}""")]
    public async Task Back_on_the_first_page_answers_not_handled_and_moves_nothing(string history)
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);
        transport.HistoryResult = history;

        h.Host.NavigateBack(new NavigateBack(9, SiteId));
        await Eventually(() => h.Posted.OfType<PageBackAnswered>().Any());

        Assert.Equal(new PageBackAnswered(SiteId, 9, Handled: false), h.Posted.OfType<PageBackAnswered>().Single());
        Assert.Equal(["Page.getNavigationHistory"], transport.Methods()[WebsiteStart.Length..]);
    }

    [Theory]
    [InlineData("error", "sendFailed")]
    [InlineData("shape", "badReply")]
    [InlineData("noSession", "noSession")]
    public async Task A_Back_that_cannot_be_done_is_a_warning_and_no_answer(string failure, string reason)
    {
        var transport = SiteTransport();
        using var h = failure == "noSession" ? SiteHarness(transport) : await StartedSite(transport);
        if (failure == "error")
        {
            transport.FailMethod = "Page.getNavigationHistory";
        }
        else if (failure == "shape")
        {
            transport.HistoryResult = "{}";
        }

        h.Host.NavigateBack(new NavigateBack(9, SiteId));
        var dropped = await h.WaitLog("navigateBackDropped");

        Assert.Equal(LogLevel.Warn, dropped.Level);
        Assert.Equal(["appId", "cmdId", "reason"], dropped.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(reason, dropped.Data["reason"]);
        Assert.Empty(h.Posted.OfType<PageBackAnswered>());
    }

    [Fact]
    public async Task A_history_that_comes_after_the_deadline_moves_nothing()
    {
        var transport = SiteTransport();
        using var h = await StartedSite(transport);
        transport.HistoryResult = History;
        transport.HoldMethod = "Page.getNavigationHistory";

        h.Host.NavigateBack(new NavigateBack(9, SiteId));
        await Eventually(() => transport.HeldCount == 1);
        h.Time.Advance(TimeSpan.FromMilliseconds(500));
        var dropped = await h.WaitLog("navigateBackDropped");
        var delivered = transport.Delivered;
        transport.ReleaseHeld();
        await Eventually(() => transport.Delivered == delivered + 1);
        await Task.Delay(50, Ct);

        Assert.Equal("timeout", dropped.Data!["reason"]);
        Assert.Empty(h.Posted.OfType<PageBackAnswered>());
        Assert.DoesNotContain("Page.navigateToHistoryEntry", transport.Methods());
    }

    [Fact]
    public async Task A_dropped_channel_of_a_website_comes_back_without_a_document_check()
    {
        var first = SiteTransport();
        using var h = await StartedSite(first);
        var second = SiteTransport();
        h.Reconnects.Enqueue(second);

        var closedAt = await Drop(h, first);
        h.Host.NavigateBack(new NavigateBack(9, SiteId));
        await StepToAttempt(h, closedAt, 250, 1);
        await h.WaitSessionReady(1);

        Assert.Equal("noChannel", (await h.WaitLog("navigateBackDropped")).Data!["reason"]);
        Assert.Equal(InstallSetup, second.Methods());
        AssertWebsiteBinding(second.Sent[0]);
        AssertWebsiteScript(second.Sent[2]);
        Assert.Contains(new PageSessionReady(SiteId), h.PostedAll);
    }

    [Fact]
    public async Task A_renew_of_a_website_reconnects_like_a_drop()
    {
        var first = SiteTransport();
        using var h = await StartedSite(first);
        var second = SiteTransport();
        h.Reconnects.Enqueue(second);

        h.Host.Renew(new RenewSession(2, SiteId));
        var renewed = await h.WaitLog("renewSession");
        await Eventually(() => h.Time.HasTimerDueAt(h.Time.GetUtcNow().AddMilliseconds(250)));
        h.Time.Advance(TimeSpan.FromMilliseconds(250));
        await h.WaitSessionReady(1);

        Assert.Equal("renewing", renewed.Data!["outcome"]);
        Assert.Equal(InstallSetup, second.Methods());
    }

    [Theory]
    [InlineData("""{"currentIndex":2,"entries":[{"id":1},{"id":2},{"id":3}]}""", 2L)]
    [InlineData("""{"currentIndex":1,"entries":[{"id":4,"url":"https://a.example/"},{"id":5}]}""", 4L)]
    [InlineData("""{"currentIndex":2,"entries":[{"id":1,"url":"about:blank"},{"id":2,"url":"about:blank"},{"id":3}]}""", 2L)]
    public void The_history_step_is_the_entry_before_the_current_one(string reply, long entryId) =>
        Assert.Equal(new BrowserHost.HistoryStep(entryId), BrowserHost.PreviousPage(Parse(reply)));

    [Theory]
    [InlineData("""{"currentIndex":0,"entries":[]}""")]
    [InlineData("""{"currentIndex":-1,"entries":[]}""")]
    [InlineData("""{"currentIndex":1,"entries":[{"id":1,"url":"about:blank"},{"id":2}]}""")]
    public void The_first_page_has_no_step(string reply) =>
        Assert.Equal(new BrowserHost.HistoryStep(null), BrowserHost.PreviousPage(Parse(reply)));

    [Theory]
    [InlineData("""[]""")]
    [InlineData("""{"entries":[]}""")]
    [InlineData("""{"currentIndex":"1","entries":[]}""")]
    [InlineData("""{"currentIndex":1,"entries":{}}""")]
    [InlineData("""{"currentIndex":1,"entries":[{"id":1}]}""")]
    [InlineData("""{"currentIndex":1,"entries":[1,2]}""")]
    [InlineData("""{"currentIndex":2,"entries":[{"id":1},{"url":"https://a.example/"},{"id":3}]}""")]
    public void A_reply_of_another_shape_gives_nothing(string reply) =>
        Assert.Null(BrowserHost.PreviousPage(Parse(reply)));

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
