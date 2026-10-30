using System.Collections.Concurrent;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    [Fact]
    public async Task Closed_cdp_socket_logs_cdp_closed_with_the_reconnect_timeout_and_posts_nothing_yet()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.Close();
        var closed = await h.WaitLog("cdpClosed");

        Assert.Equal(LogLevel.Info, closed.Level);
        Assert.Equal(AppId, closed.Data!["appId"]);
        Assert.Equal(30d, closed.Data["timeoutSeconds"]);
        Assert.True(h.Transport.Disposed);
        Assert.Equal(2, h.Posted.Count);
    }

    // ── Story 6.3: binding po nawigacji i reconnect CDP ───────────────────────

    [Fact]
    public async Task Drop_with_quick_recovery_reinstalls_on_the_same_target_without_navigate()
    {
        using var h = new Harness();
        // Inny cel w transporcie reconnectu: próby muszą iść na adres zapamiętany z pierwszego połączenia.
        var second = new FakeTransport { Endpoint = OtherTarget };
        h.Reconnects.Enqueue(null);
        h.Reconnects.Enqueue(second);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await StepToAttempt(h, closedAt, 750, 2);
        var reconnected = await h.WaitLog("cdpReconnected");

        Assert.Equal(LogLevel.Info, reconnected.Level);
        Assert.Equal(AppId, reconnected.Data!["appId"]);
        Assert.Equal(2, reconnected.Data["attempts"]);
        Assert.Equal(750L, reconnected.Data["elapsedMs"]);
        Assert.Equal([closedAt.AddMilliseconds(250), closedAt.AddMilliseconds(750)], h.ReconnectAt);
        Assert.All(h.ReconnectEndpoints, endpoint => Assert.Equal(h.Transport.Endpoint, endpoint));

        // Dokładnie trzy wywołania setupu na nowej sesji: bez Page.navigate, bez Runtime.enable, nic z przerwy.
        Assert.Equal(["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument"], second.Methods());
        Assert.Equal("__msBridge", second.Sent[0].GetProperty("params").GetProperty("name").GetString());
        Assert.StartsWith(WrappedRuntime, second.Sent[2].GetProperty("params").GetProperty("source").GetString(), StringComparison.Ordinal);
        Assert.Equal(StartSetup, h.Transport.Methods());
        Assert.DoesNotContain("Browser.getVersion", second.Methods());
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);

        // Nowa sesja działa jak pierwsza: binding po nawigacji i hello strony.
        second.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://www.netflix.com/browse"}}}""");
        second.PushBinding("__msBridge", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0.0.0","webdriver":false}}""");
        await h.WaitLog("pageHello");
        await Eventually(() => second.Methods().Length == 4);
        Assert.Equal("Runtime.addBinding", second.Methods()[3]);
    }

    [Fact]
    public async Task Drop_without_recovery_posts_cdp_lost_exactly_at_the_reconnect_timeout()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        var schedule = NeverBackScheduleMs;
        for (var i = 0; i < schedule.Length; i++)
        {
            await StepToAttempt(h, closedAt, schedule[i], i + 1);
        }

        Assert.Equal(29_750, schedule[^1]);
        Assert.Equal(schedule.Select(ms => closedAt.AddMilliseconds(ms)), h.ReconnectAt);
        h.Time.Advance(closedAt.AddMilliseconds(29_900) - h.Time.GetUtcNow());
        await Task.Delay(100, Ct);
        Assert.Equal(2, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpLost");

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(3);

        Assert.Equal(new CdpLost(AppId), h.Posted[2]);
        var lost = await h.WaitLog("cdpLost");
        Assert.Equal(LogLevel.Warn, lost.Level);
        Assert.Equal(AppId, lost.Data!["appId"]);
        Assert.Equal(30d, lost.Data["timeoutSeconds"]);
        Assert.Equal(17, lost.Data["attempts"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpReconnected");

        h.Time.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(100, Ct);
        Assert.Equal(3, h.Posted.Count);
        Assert.Equal(17, h.ReconnectAttempts);
        Assert.Equal(0, h.Process.KillCalls);
    }

    [Theory]
    [InlineData("Runtime.addBinding")]
    [InlineData("Page.enable")]
    [InlineData("Page.addScriptToEvaluateOnNewDocument")]
    public async Task Setup_failure_on_reconnect_disposes_the_transport_and_keeps_trying(string failMethod)
    {
        string[] setup = ["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument"];
        using var h = new Harness();
        var failing = new FakeTransport { FailMethod = failMethod };
        var good = new FakeTransport();
        h.Reconnects.Enqueue(failing);
        h.Reconnects.Enqueue(good);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await Eventually(() => failing.Disposed);
        await StepToAttempt(h, closedAt, 750, 2);
        var reconnected = await h.WaitLog("cdpReconnected");

        Assert.Equal(setup[..(Array.IndexOf(setup, failMethod) + 1)], failing.Methods());
        Assert.Equal(2, reconnected.Data!["attempts"]);
        Assert.Equal(["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument"], good.Methods());
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Late_transport_after_the_deadline_is_disposed_without_a_second_cdp_lost()
    {
        var pending = new TaskCompletionSource<ICdpTransport?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var h = new Harness(reconnect: (_, _) => pending.Task);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        h.Time.Advance(closedAt.AddSeconds(30) - h.Time.GetUtcNow());
        await h.WaitPosted(3);
        Assert.Equal(new CdpLost(AppId), h.Posted[2]);

        var late = new FakeTransport();
        pending.SetResult(late);
        await Eventually(() => late.Disposed);
        await Task.Delay(100, Ct);

        Assert.Empty(late.Methods());
        Assert.Equal(3, h.Posted.Count);
        Assert.Equal(1, h.ReconnectAttempts);
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpLost");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpReconnected");
    }

    [Fact]
    public async Task Stop_during_reconnect_cancels_it_and_a_late_transport_is_disposed()
    {
        var pending = new TaskCompletionSource<ICdpTransport?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokens = new ConcurrentQueue<CancellationToken>();
        using var h = new Harness(reconnect: (_, token) =>
        {
            tokens.Enqueue(token);
            return pending.Task;
        });
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.True(Assert.Single(tokens).IsCancellationRequested);
        var late = new FakeTransport();
        pending.SetResult(late);
        await Eventually(() => late.Disposed);
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        Assert.Empty(late.Methods());
        Assert.Equal(4, h.Posted.Count);
        Assert.Equal(1, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpLost" or "cdpReconnected" or "processExited");
    }

    [Fact]
    public async Task Stop_between_reconnect_attempts_ends_the_loop_with_only_the_stop_results()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.Equal(4, h.Posted.Count);
        Assert.Equal(1, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpLost");
    }

    [Fact]
    public async Task Process_exit_during_reconnect_ends_the_loop_without_cdp_lost()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        h.Process.Exit(0);
        await h.WaitPosted(3);
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        Assert.Equal(new ProcessExited(AppId), h.Posted[2]);
        Assert.Equal(3, h.Posted.Count);
        Assert.Equal(1, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpLost");
    }

    [Fact]
    public async Task Setup_reply_held_on_a_reconnected_transport_is_bounded_by_the_deadline()
    {
        using var h = new Harness();
        var held = new FakeTransport { HoldMethod = "Runtime.addBinding" };
        h.Reconnects.Enqueue(held);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await Eventually(() => held.Methods().Length == 1);
        h.Time.Advance(closedAt.AddMilliseconds(29_900) - h.Time.GetUtcNow());
        await Task.Delay(100, Ct);
        Assert.Equal(2, h.Posted.Count);
        Assert.False(held.Disposed);

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(3);

        Assert.Equal(new CdpLost(AppId), h.Posted[2]);
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpLost");
        await Eventually(() => held.Disposed);
        Assert.Equal(["Runtime.addBinding"], held.Methods());
        Assert.Equal(1, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpReconnected");
    }

    [Fact]
    public async Task Faulting_reconnect_seam_is_a_failed_attempt_and_ends_in_cdp_lost()
    {
        using var h = new Harness(reconnect: (_, _) => Task.FromException<ICdpTransport?>(new InvalidOperationException("x")));
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        var schedule = NeverBackScheduleMs;
        for (var i = 0; i < schedule.Length; i++)
        {
            await StepToAttempt(h, closedAt, schedule[i], i + 1);
        }

        h.Time.Advance(closedAt.AddSeconds(30) - h.Time.GetUtcNow());
        await h.WaitPosted(3);
        await Task.Delay(100, Ct);

        Assert.Equal(schedule.Select(ms => closedAt.AddMilliseconds(ms)), h.ReconnectAt);
        Assert.Equal(17, h.ReconnectAttempts);
        Assert.Equal(3, h.Posted.Count);
        Assert.Equal(new CdpLost(AppId), h.Posted[2]);
        Assert.Single(h.Log.Entries, e => e.Msg == "cdpLost");
        Assert.DoesNotContain(h.Log.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Main_frame_navigation_during_reconnect_setup_re_adds_the_binding_on_the_new_session()
    {
        using var h = new Harness();
        var held = new FakeTransport { HoldMethod = "Page.enable" };
        h.Reconnects.Enqueue(held);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await Eventually(() => held.Methods().Length == 2);

        // Nowa sesja jest bieżąca już w trakcie setupu, więc nawigacja głównej ramki odświeża na niej binding.
        held.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://www.netflix.com/browse"}}}""");
        await Eventually(() => held.Methods().Length == 3);
        Assert.Equal("Runtime.addBinding", held.Methods()[2]);

        held.ReleaseHeld();
        await h.WaitLog("cdpReconnected");
        await Eventually(() => held.Methods().Length == 4);

        var methods = held.Methods();
        Assert.Equal(["Runtime.addBinding", "Page.enable"], methods[..2]);
        Assert.Equal(["Page.addScriptToEvaluateOnNewDocument", "Runtime.addBinding"], methods[2..].Order(StringComparer.Ordinal));
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Next_backoff_counts_from_the_start_of_a_slow_attempt()
    {
        var pending = new TaskCompletionSource<ICdpTransport?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        using var h = new Harness(reconnect: (_, _) =>
            Interlocked.Increment(ref calls) == 1 ? pending.Task : Task.FromResult<ICdpTransport?>(null));
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);

        // Pierwsza próba trwa do 850 ms: przerwa 500 ms od jej startu (250 ms) już minęła, więc druga idzie od razu.
        h.Time.Advance(closedAt.AddMilliseconds(850) - h.Time.GetUtcNow());
        pending.SetResult(null);
        await Eventually(() => h.ReconnectAttempts == 2);

        Assert.Equal(closedAt.AddMilliseconds(850), h.ReconnectAt[1]);
    }

    [Fact]
    public async Task Stop_while_a_reconnected_transport_holds_its_setup_reply_leaves_no_live_channel()
    {
        using var h = new Harness();
        var held = new FakeTransport { HoldMethod = "Runtime.addBinding" };
        h.Reconnects.Enqueue(held);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await Eventually(() => held.Methods().Length == 1);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);
        await Eventually(() => held.Disposed);
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.Equal(4, h.Posted.Count);
        Assert.True(held.Disposed);
        Assert.Equal(["Runtime.addBinding"], held.Methods());
        Assert.Equal(1, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpReconnected" or "cdpLost");
        Assert.DoesNotContain(h.Log.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Late_transport_after_process_exit_is_disposed_and_posts_nothing_more()
    {
        var pending = new TaskCompletionSource<ICdpTransport?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var h = new Harness(reconnect: (_, _) => pending.Task);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        h.Process.Exit(0);
        await h.WaitPosted(3);
        Assert.Equal(new ProcessExited(AppId), h.Posted[2]);

        var late = new FakeTransport();
        pending.SetResult(late);
        await Eventually(() => late.Disposed);
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        Assert.Empty(late.Methods());
        Assert.Equal(3, h.Posted.Count);
        Assert.Equal(1, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpLost" or "cdpReconnected");
    }

    [Fact]
    public async Task Two_successive_drops_both_recover_on_the_same_endpoint()
    {
        using var h = new Harness();
        // Inne cele w transportach reconnectu: obie próby muszą wrócić do adresu z pierwszego połączenia.
        var second = new FakeTransport { Endpoint = OtherTarget };
        var third = new FakeTransport { Endpoint = OtherTarget };
        h.Reconnects.Enqueue(second);
        h.Reconnects.Enqueue(third);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var firstDrop = await Drop(h, h.Transport);
        await StepToAttempt(h, firstDrop, 250, 1);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "cdpReconnected") == 1);

        var secondDrop = await Drop(h, second);
        await StepToAttempt(h, secondDrop, 250, 2);
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "cdpReconnected") == 2);

        Assert.True(second.Disposed);
        Assert.Equal(["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument"], third.Methods());
        Assert.Equal([h.Transport.Endpoint, h.Transport.Endpoint], h.ReconnectEndpoints);
        Assert.Equal(2, h.Log.Entries.Count(e => e.Msg == "cdpClosed"));
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Socket_closing_during_setup_keeps_the_cdp_unavailable_path_without_reconnect()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.enable";
        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Transport.Methods().Contains("Page.enable"));

        h.Transport.Close();
        await h.WaitPosted(2);
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        AssertSetupFailed(h);
        Assert.Equal(0, h.ReconnectAttempts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpClosed" or "cdpLost");
    }

    [Fact]
    public async Task Target_outside_the_app_loopback_port_is_never_reconnected_and_ends_in_cdp_lost()
    {
        var foreign = new FakeTransport { Endpoint = new Uri("ws://127.0.0.1:9333/devtools/page/X") };
        using var h = new Harness(connect: (_, _) => Task.FromResult<ICdpTransport?>(foreign));
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        foreign.Close();
        await h.WaitLog("cdpClosed");
        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(3);

        Assert.Equal(new CdpLost(AppId), h.Posted[2]);
        Assert.Equal(0, h.ReconnectAttempts);
        foreign.Dispose();
    }

    [Fact]
    public async Task After_cdp_lost_stop_still_stops_the_live_tree()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        await Drop(h, h.Transport);
        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(3);
        Assert.False(h.Process.HasExited);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(5);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(3));
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.True(h.Process.HasExited);
    }

    [Fact]
    public async Task Home_during_the_outage_shows_the_shell_and_cdp_lost_from_the_host_fails_the_tile()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        OrchestratorTestSupport.Foreground(orchestrator, AppId);
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        await Drop(h, h.Transport);

        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.Contains(home.Commands, command => command is ShowShell);
        Assert.Equal(AppLifecycleState.Background, OrchestratorTestSupport.StateOf(home.Snapshot!, AppId));

        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(3);
        var lost = Assert.IsType<CdpLost>(h.Posted[2]);
        var failed = orchestrator.Handle(lost);
        Assert.Equal(AppLifecycleState.Failed, OrchestratorTestSupport.StateOf(failed.Snapshot!, AppId));

        var homeAfter = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 2));
        Assert.Contains(homeAfter.Commands, command => command is ShowShell);
        Assert.Equal(AppLifecycleState.Failed, OrchestratorTestSupport.StateOf(homeAfter.Snapshot!, AppId));
    }

    [Fact]
    public async Task Cdp_lost_while_foreground_fails_the_tile_and_shows_the_shell()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        OrchestratorTestSupport.Foreground(orchestrator, AppId);
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        await Drop(h, h.Transport);

        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(3);
        var failed = orchestrator.Handle(Assert.IsType<CdpLost>(h.Posted[2]));

        Assert.Equal(AppLifecycleState.Failed, OrchestratorTestSupport.StateOf(failed.Snapshot!, AppId));
        Assert.Contains(failed.Commands, command => command is ShowShell);
        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.Contains(home.Commands, command => command is ShowShell);
    }

    [Theory]
    [InlineData("ws://0.0.0.0:9222/devtools/page/X")]
    [InlineData("ws://192.168.1.10:9222/devtools/page/X")]
    [InlineData("ws://localhost:9222/devtools/page/X")]
    [InlineData("ws://127.0.0.1:9333/devtools/page/X")]
    [InlineData("wss://127.0.0.1:9222/devtools/page/X")]
    public async Task Reconnect_rejects_an_endpoint_outside_the_app_loopback_port(string url)
    {
        var started = DateTime.UtcNow;

        var transport = await CdpConnector.ReconnectAsync(new Uri(url), 9222, Ct);

        Assert.Null(transport);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Reconnect_on_an_unused_loopback_port_returns_null()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromSeconds(5));

        var transport = await CdpConnector.ReconnectAsync(new Uri($"ws://127.0.0.1:{port}/devtools/page/X"), port, cts.Token);

        Assert.Null(transport);
    }

    [Fact]
    public async Task Reconnect_opens_the_same_target_path_on_a_real_loopback_socket()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            var endpoint = new Uri($"ws://127.0.0.1:{port}/devtools/page/{FakeTransport.TargetId}");
            var server = Task.Run(() => ServeOneWebSocketEchoAsync(listener), Ct);

            using var transport = await CdpConnector.ReconnectAsync(endpoint, port, Ct);

            Assert.NotNull(transport);
            Assert.Equal(endpoint, transport.Endpoint);
            await transport.SendAsync("""{"id":1,"method":"Page.enable","params":{}}""", Ct);
            Assert.Equal("""{"id":1,"method":"Page.enable","params":{}}""", await transport.ReceiveAsync().WaitAsync(Wait, Ct));
            var request = await server.WaitAsync(Wait, Ct);
            Assert.StartsWith($"GET /devtools/page/{FakeTransport.TargetId} HTTP/1.1", request, StringComparison.Ordinal);
            Assert.DoesNotContain("\r\nOrigin:", request, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            listener.Stop();
        }
    }

    /// <summary>Minimalny serwer WebSocket na loopbacku: handshake RFC 6455, jedna wiadomość odesłana echem.</summary>
    private static async Task<string> ServeOneWebSocketEchoAsync(System.Net.Sockets.TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync(Ct);
        var stream = client.GetStream();
        var header = new List<byte>();
        var one = new byte[1];
        while (header.Count < 4 || !(header[^4] == '\r' && header[^3] == '\n' && header[^2] == '\r' && header[^1] == '\n'))
        {
            if (await stream.ReadAsync(one, Ct) == 0)
            {
                throw new IOException("Klient zamknął połączenie przed końcem nagłówków.");
            }

            header.Add(one[0]);
        }

        var request = System.Text.Encoding.ASCII.GetString([.. header]);
        var key = System.Text.RegularExpressions.Regex.Match(
            request,
            "^Sec-WebSocket-Key:\\s*(\\S+)\\s*$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Multiline).Groups[1].Value;
        var accept = Convert.ToBase64String(System.Security.Cryptography.SHA1.HashData(
            System.Text.Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(
            $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"), Ct);

        using var socket = System.Net.WebSockets.WebSocket.CreateFromStream(stream, isServer: true, subProtocol: null, keepAliveInterval: Timeout.InfiniteTimeSpan);
        var buffer = new byte[4096];
        var received = await socket.ReceiveAsync(buffer.AsMemory(), Ct);
        await socket.SendAsync(buffer.AsMemory(0, received.Count), System.Net.WebSockets.WebSocketMessageType.Text, endOfMessage: true, Ct);
        return request;
    }
}
