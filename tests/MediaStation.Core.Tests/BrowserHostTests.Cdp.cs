using System.Collections.Concurrent;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    // ── CdpTargets ────────────────────────────────────────────────────────────

    [Fact]
    public void Target_is_the_first_loopback_page_that_is_not_devtools()
    {
        const string json = """
            [
              { "type": "service_worker", "url": "https://x/", "webSocketDebuggerUrl": "ws://127.0.0.1:9222/devtools/page/SW" },
              { "type": "page", "url": "devtools://devtools/bundled/inspector.html", "webSocketDebuggerUrl": "ws://127.0.0.1:9222/devtools/page/DT" },
              { "type": "page", "url": "about:blank", "webSocketDebuggerUrl": "ws://127.0.0.1:9222/devtools/page/P1" },
              { "type": "page", "url": "about:blank", "webSocketDebuggerUrl": "ws://127.0.0.1:9222/devtools/page/P2" }
            ]
            """;

        Assert.Equal(new Uri("ws://127.0.0.1:9222/devtools/page/P1"), CdpTargets.PageWebSocketUrl(json, 9222));
    }

    [Theory]
    [InlineData("ws://0.0.0.0:9222/devtools/page/P")]
    [InlineData("ws://localhost:9222/devtools/page/P")]
    [InlineData("ws://192.168.1.5:9222/devtools/page/P")]
    [InlineData("ws://127.0.0.1:9223/devtools/page/P")]
    [InlineData("wss://127.0.0.1:9222/devtools/page/P")]
    [InlineData("ws://user@127.0.0.1:9222/devtools/page/P")]
    [InlineData("not a url")]
    public void Non_loopback_or_other_port_websocket_is_rejected(string url)
    {
        var json = $$"""[ { "type": "page", "url": "about:blank", "webSocketDebuggerUrl": "{{url}}" } ]""";

        Assert.Null(CdpTargets.PageWebSocketUrl(json, 9222));
    }

    [Theory]
    [InlineData("")]
    [InlineData("junk")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""[ { "type": "page", "url": "about:blank" } ]""")]
    public void Unusable_list_gives_no_target(string json)
    {
        Assert.Null(CdpTargets.PageWebSocketUrl(json, 9222));
    }

    [Fact]
    public void List_uri_is_loopback_http()
    {
        Assert.Equal(new Uri("http://127.0.0.1:9222/json/list"), CdpTargets.ListUri(9222));
    }

    // ── CdpSession ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Session_refuses_runtime_enable_before_sending_anything()
    {
        using var transport = new FakeTransport();
        using var session = new CdpSession(transport, (_, _) => { });
        session.Start();

        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SendAsync("Runtime.enable", cancellationToken: Ct));
        Assert.Empty(transport.Sent);
    }

    [Fact]
    public async Task Session_correlates_replies_by_increasing_id_and_turns_error_into_exception()
    {
        using var transport = new FakeTransport { FailMethod = "Page.enable" };
        using var session = new CdpSession(transport, (_, _) => { });
        session.Start();

        var result = await session.SendAsync("Page.navigate", new Dictionary<string, object?> { ["url"] = StartUrl }, Ct);
        var error = await Assert.ThrowsAsync<CdpException>(() => session.SendAsync("Page.enable", cancellationToken: Ct));

        Assert.Equal("F1", result.GetProperty("frameId").GetString());
        Assert.Contains("nope", error.Message, StringComparison.Ordinal);
        Assert.Equal([1L, 2L], transport.Sent.Select(m => m.GetProperty("id").GetInt64()));
    }

    [Fact]
    public async Task Session_delivers_events_and_signals_close()
    {
        using var transport = new FakeTransport();
        var events = new ConcurrentQueue<string>();
        using var session = new CdpSession(transport, (method, _) => events.Enqueue(method));
        session.Start();

        transport.Push("""{ "method": "Page.loadEventFired", "params": { "timestamp": 1 } }""");
        transport.Push("junk");
        await Eventually(() => events.Count == 1);
        transport.Close();
        await session.Closed.WaitAsync(Wait, Ct);

        Assert.Equal(["Page.loadEventFired"], events);
        await Assert.ThrowsAsync<CdpException>(() => session.SendAsync("Page.enable", cancellationToken: Ct));
    }

    [Fact]
    public async Task Cdp_that_never_answers_fails_with_cdp_unavailable_after_the_deadline_and_keeps_the_process()
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);
        h.Time.Advance(TimeSpan.FromSeconds(14));
        await Task.Delay(100, Ct);
        Assert.Single(h.Posted);

        h.Time.Advance(TimeSpan.FromSeconds(1));
        await h.WaitPosted(2);

        // Rozróżnienie AD-13: okno najpierw, potem CdpUnavailable; bez ProcessExited i bez zabicia procesu.
        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandFailed(7, ErrorCode.CdpUnavailable)], h.Posted);
        var warn = h.Log.Entries.Single(e => e.Msg == "cdpUnavailable");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(9222, warn.Data!["cdpPort"]);
        Assert.Equal("notConnected", warn.Data["reason"]);
        Assert.Equal(CurrentVersion, warn.Data["browserVersion"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "processExited" or "cdpAbandoned" or "browserStartFailed");
        Assert.Equal(0, h.Process.KillCalls);
        Assert.False(h.Process.HasExited);
    }

    [Fact]
    public async Task Connector_returning_no_transport_is_cdp_unavailable()
    {
        using var h = new Harness(connect: (_, _) => Task.FromResult<ICdpTransport?>(null));

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new CommandFailed(7, ErrorCode.CdpUnavailable), h.Posted[1]);
    }

    [Fact]
    public async Task Process_exit_while_connecting_reports_exit_first_then_abandons_cdp_without_warning()
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        h.Process.Exit(0);
        await h.WaitPosted(3);

        // Rozróżnienie AD-13: wyjście procesu w trakcie czekania na CDP to ProcessExited, a nie CdpUnavailable.
        Assert.Equal(
            [new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new ProcessExited(AppId), new CommandFailed(7, ErrorCode.Unexpected)],
            h.Posted);
        Assert.Equal(LogLevel.Info, (await h.WaitLog("cdpAbandoned")).Level);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpUnavailable");
    }

    [Fact]
    public async Task Error_reply_during_setup_is_cdp_unavailable_with_setup_failed()
    {
        using var h = new Harness();
        h.Transport.FailMethod = "Page.enable";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        AssertSetupFailed(h);
        Assert.Equal(["Runtime.addBinding", "Page.enable"], h.Transport.Methods());
    }

    [Fact]
    public async Task Send_on_a_closed_socket_during_setup_is_cdp_unavailable_with_setup_failed()
    {
        using var h = new Harness();
        h.Transport.SendThrows = new ObjectDisposedException("ClientWebSocket");

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        AssertSetupFailed(h);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Stop_during_cdp_connect_fails_the_start_without_cdp_unavailable()
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);
        await Task.Delay(100, Ct);

        Assert.Equal(new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), h.Posted[0]);
        AssertStoppedDuringStart(h, expectedPosted: 4);
    }

    [Fact]
    public async Task Connector_on_an_unused_loopback_port_returns_null_when_cancelled()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromSeconds(1));
        var started = DateTime.UtcNow;

        var transport = await CdpConnector.ConnectAsync(port, cts.Token);

        Assert.Null(transport);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(8));
    }

    [Fact]
    public async Task Navigate_error_text_is_a_warning_with_the_safe_url_and_the_start_still_completes()
    {
        using var h = new Harness();
        h.Files[ManifestPath] = """{ "service": "netflix", "matches": ["https://www.netflix.com/*"], "startUrl": "https://www.netflix.com/browse?token=secret#x", "driverVersion": "0.0.0" }""";
        h.Transport.NavigateResult = """{"frameId":"F1","errorText":"net::ERR_NAME_NOT_RESOLVED"}""";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new CommandCompleted(7), h.Posted[1]);
        var warn = h.Log.Entries.Single(e => e.Msg == "pageNavigateFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(StartUrl, warn.Data!["url"]);
        Assert.Equal("net::ERR_NAME_NOT_RESOLVED", warn.Data["errorText"]);
    }

    [Fact]
    public async Task Slow_navigation_reply_does_not_count_against_the_cdp_deadline()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.navigate";

        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Transport.HeldCount > 0);
        h.Time.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(100, Ct);
        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false)], h.Posted);

        h.Transport.ReleaseHeld();
        await h.WaitPosted(2);

        Assert.Equal(new CommandCompleted(7), h.Posted[1]);
        Assert.Contains(h.Log.Entries, e => e.Msg == "cdpConnected");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpUnavailable");
    }

    [Fact]
    public async Task Setup_reply_missing_at_the_deadline_is_cdp_unavailable_with_setup_failed()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.enable";

        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Transport.Methods().Contains("Page.enable"));
        h.Time.Advance(TimeSpan.FromSeconds(15));
        await h.WaitPosted(2);

        AssertSetupFailed(h);
        Assert.Equal(["Runtime.addBinding", "Page.enable"], h.Transport.Methods());
    }

    [Fact]
    public async Task Stop_while_a_setup_reply_is_outstanding_fails_the_start_as_stopped()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.enable";
        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Transport.Methods().Contains("Page.enable"));

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);
        await Task.Delay(100, Ct);

        Assert.Equal(new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), h.Posted[0]);
        AssertStoppedDuringStart(h, expectedPosted: 4);
        Assert.True(h.Transport.Disposed);
    }

    [Fact]
    public async Task Process_exit_during_cdp_setup_reports_exit_first_then_abandons_cdp_without_warning()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.enable";
        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Transport.Methods().Contains("Page.enable"));

        h.Process.Exit(0);
        await h.WaitPosted(3);

        Assert.Equal(
            [new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new ProcessExited(AppId), new CommandFailed(7, ErrorCode.Unexpected)],
            h.Posted);
        Assert.Equal(LogLevel.Info, (await h.WaitLog("cdpAbandoned")).Level);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.True(h.Transport.Disposed);
    }

    [Fact]
    public async Task Cdp_deadline_counts_from_launch_including_the_window_search()
    {
        var windowUp = false;
        var polls = 0;
        using var h = new Harness(
            findWindow: _ =>
            {
                Interlocked.Increment(ref polls);
                return Volatile.Read(ref windowUp) ? Window : null;
            },
            connect: async (_, token) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return null;
            });

        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => Volatile.Read(ref polls) >= 1);
        h.Time.Advance(TimeSpan.FromSeconds(10));
        Volatile.Write(ref windowUp, true);
        for (var i = 0; i < 40 && h.Posted.Count == 0; i++)
        {
            await Task.Delay(5, Ct);
            h.Time.Advance(TimeSpan.FromMilliseconds(100));
        }

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false)], h.Posted);
        h.Time.Advance(Harness.T0 + TimeSpan.FromMilliseconds(14_900) - h.Time.GetUtcNow());
        await Task.Delay(100, Ct);
        Assert.Single(h.Posted);

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(2);

        Assert.Equal(new CommandFailed(7, ErrorCode.CdpUnavailable), h.Posted[1]);
    }

    [Fact]
    public async Task Get_version_mismatch_is_a_warning_and_the_start_completes()
    {
        using var h = new Harness();
        h.Transport.VersionResult = """{"product":"Edg/157.0.4400.10"}""";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)], h.Posted);
        var mismatch = h.Log.Entries.Single(e => e.Msg == "browserVersionMismatch");
        Assert.Equal(LogLevel.Warn, mismatch.Level);
        Assert.Equal(AppId, mismatch.Data!["appId"]);
        Assert.Equal(CurrentVersion, mismatch.Data["expected"]);
        Assert.Equal("157.0.4400.10", mismatch.Data["actual"]);
        Assert.Equal("157.0.4400.10", h.Log.Entries.Single(e => e.Msg == "cdpConnected").Data!["browserVersion"]);
        Assert.Equal(StartSetup, h.Transport.Methods());
    }

    [Fact]
    public async Task Chrome_product_is_confirmed_like_edge()
    {
        using var h = new Harness();
        h.Transport.VersionResult = "{\"product\":\"Chrome/" + CurrentVersion + "\"}";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(CurrentVersion, h.Log.Entries.Single(e => e.Msg == "cdpConnected").Data!["browserVersion"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    [Fact]
    public async Task Get_version_error_reply_is_unconfirmed_and_the_start_completes()
    {
        using var h = new Harness();
        h.Transport.FailMethod = "Browser.getVersion";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)], h.Posted);
        var unconfirmed = h.Log.Entries.Single(e => e.Msg == "browserVersionUnconfirmed");
        Assert.Equal(LogLevel.Warn, unconfirmed.Level);
        Assert.Equal(AppId, unconfirmed.Data!["appId"]);
        Assert.Contains("nope", (string)unconfirmed.Data["reason"]!, StringComparison.Ordinal);
        Assert.Equal("unknown", h.Log.Entries.Single(e => e.Msg == "cdpConnected").Data!["browserVersion"]);
        Assert.Equal(StartSetup, h.Transport.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpUnavailable" or "browserVersionMismatch");
    }

    [Theory]
    [InlineData("""{"product":"Edge"}""")]
    [InlineData("""{"product":"Edg/garbage"}""")]
    [InlineData("""{"product":null}""")]
    [InlineData("{}")]
    public async Task Unparsable_product_is_unconfirmed_and_the_start_completes(string result)
    {
        using var h = new Harness();
        h.Transport.VersionResult = result;

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new CommandCompleted(7), h.Posted[1]);
        Assert.Equal("unparsableProduct", h.Log.Entries.Single(e => e.Msg == "browserVersionUnconfirmed").Data!["reason"]);
        Assert.Equal("unknown", h.Log.Entries.Single(e => e.Msg == "cdpConnected").Data!["browserVersion"]);
    }

    // Ticket 11.8: `--smoke` fails on a mismatch, so the host posts the result of the one comparison before the start command completes.
    [Fact]
    public async Task Version_mismatch_is_posted_as_a_fact_before_the_start_completes()
    {
        using var h = new Harness();
        h.Transport.VersionResult = """{"product":"Edg/157.0.4400.10"}""";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var confirmed = Assert.Single(h.PostedAll.OfType<BrowserVersionConfirmed>());
        Assert.Equal(new BrowserVersionConfirmed(AppId, CurrentVersion, "157.0.4400.10", Mismatch: true), confirmed);
        Assert.True(h.PostedAll.ToList().IndexOf(confirmed) < h.PostedAll.ToList().IndexOf(new CommandCompleted(7)));
    }

    [Fact]
    public async Task Equal_version_is_posted_as_a_fact_without_a_mismatch()
    {
        using var h = new Harness();

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new BrowserVersionConfirmed(AppId, CurrentVersion, CurrentVersion, Mismatch: false), Assert.Single(h.PostedAll.OfType<BrowserVersionConfirmed>()));
    }

    [Fact]
    public async Task Unconfirmed_version_is_posted_with_a_null_actual_and_no_mismatch()
    {
        using var h = new Harness();
        h.Transport.FailMethod = "Browser.getVersion";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new BrowserVersionConfirmed(AppId, CurrentVersion, null, Mismatch: false), Assert.Single(h.PostedAll.OfType<BrowserVersionConfirmed>()));
    }

    [Fact]
    public async Task Unknown_expected_version_is_posted_with_the_actual_one_and_no_mismatch()
    {
        // AD-13: a version that could not be read before the start proves no difference, so the flag stays down and smoke goes on.
        using var h = new Harness();
        h.ExeVersion = null;

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new BrowserVersionConfirmed(AppId, null, CurrentVersion, Mismatch: false), Assert.Single(h.PostedAll.OfType<BrowserVersionConfirmed>()));
    }

    [Fact]
    public async Task Unparsable_product_is_posted_with_a_null_actual_and_no_mismatch()
    {
        using var h = new Harness();
        h.Transport.VersionResult = """{"product":"Edg/garbage"}""";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new BrowserVersionConfirmed(AppId, CurrentVersion, null, Mismatch: false), Assert.Single(h.PostedAll.OfType<BrowserVersionConfirmed>()));
    }

    [Fact]
    public async Task Get_version_reply_missing_at_the_deadline_posts_no_version_fact()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Browser.getVersion";

        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Transport.Methods().Contains("Browser.getVersion"));
        h.Time.Advance(TimeSpan.FromSeconds(15));
        await h.WaitPosted(2);

        Assert.DoesNotContain(h.PostedAll, message => message is BrowserVersionConfirmed);
    }

    [Fact]
    public async Task Get_version_reply_missing_at_the_deadline_is_cdp_unavailable_with_setup_failed()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Browser.getVersion";

        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Transport.Methods().Contains("Browser.getVersion"));
        h.Time.Advance(TimeSpan.FromSeconds(15));
        await h.WaitPosted(2);

        AssertSetupFailed(h);
        Assert.Equal(StartSetup[..4], h.Transport.Methods());
        Assert.Equal(CurrentVersion, h.Log.Entries.Single(e => e.Msg == "cdpUnavailable").Data!["browserVersion"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "browserVersionUnconfirmed");
    }

    // ── Granice AD-1 w repo ───────────────────────────────────────────────────

    [Fact]
    public void No_playwright_package_in_any_project_or_web_package()
    {
        var root = RepoRoot();
        var projects = new[] { "src", "tests", "tools" }
            .SelectMany(dir => Directory.EnumerateFiles(Path.Combine(root, dir), "*.csproj", SearchOption.AllDirectories))
            .Append(Path.Combine(root, "web", "package.json"))
            .ToList();

        Assert.Contains(projects, p => p.EndsWith("MediaStation.App.csproj", StringComparison.Ordinal));
        foreach (var project in projects)
        {
            Assert.DoesNotContain("playwright", File.ReadAllText(project), StringComparison.OrdinalIgnoreCase);
        }
    }

    // `--remote-allow-origins` nie może wystąpić nigdzie (także w komentarzu); pozostałe zakazy AD-1 sprawdzamy jako
    // literał tekstowy w kodzie (z otwierającym cudzysłowem), bo komentarze je wymieniają.
    [Theory]
    [InlineData("--remote-allow-origins")]
    [InlineData("\"--remote-debugging-address")]
    [InlineData("\"--enable-automation")]
    public void Forbidden_cdp_literal_is_absent_from_app_sources(string literal)
    {
        var src = Path.Combine(RepoRoot(), "src");
        var offenders = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains(literal, StringComparison.Ordinal))
            .ToList();

        Assert.Empty(offenders);
    }

    // AD-1: `Runtime.evaluate` tylko jako transport AD-7, jedno wyrażenie w jednym pliku hosta.
    [Fact]
    public void Runtime_evaluate_literal_is_in_exactly_one_app_source_file_exactly_once()
    {
        const string literal = "\"Runtime.evaluate\"";
        var src = Path.Combine(RepoRoot(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (File: f, Count: File.ReadAllText(f).Split(literal).Length - 1))
            .Where(hit => hit.Count > 0)
            .ToList();

        var (file, count) = Assert.Single(hits);
        Assert.Equal("BrowserHost.Transport.cs", Path.GetFileName(file));
        Assert.Equal(1, count);
    }

    // AD-1: `Input.dispatchKeyEvent` tylko dla klawiszy z zamkniętej listy, w jednym pliku hosta.
    [Fact]
    public void Dispatch_key_literal_is_in_exactly_one_app_source_file_exactly_once()
    {
        const string literal = "\"Input.dispatchKeyEvent\"";
        var src = Path.Combine(RepoRoot(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (File: f, Count: File.ReadAllText(f).Split(literal).Length - 1))
            .Where(hit => hit.Count > 0)
            .ToList();

        var (file, count) = Assert.Single(hits);
        Assert.Equal("BrowserHost.TrustedKeys.cs", Path.GetFileName(file));
        Assert.Equal(1, count);
    }
}
