using System.Collections.Concurrent;
using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 5.1: the real <c>WebSocketCdpTransport</c> and the real <c>CdpConnector</c> under the real <see cref="BrowserHost"/>, on a loopback
/// socket of <see cref="LoopbackCdpServer"/>. The CDP replies still come from <see cref="FakeTransport"/>, relayed by the server, so the bytes
/// go through the socket. They close the gaps of <c>check-browserhost-cdp-reset#4</c>, <c>check-browserhost-action#2</c> and
/// <c>check-browserhost-reconnect#4</c> in the coverage map; the live part (a reset of the connection of a live Edge, native keys) stays in the live checks.
/// </summary>
public partial class BrowserHostTests
{
    /// <summary>A server whose each connection is answered by a new <see cref="FakeTransport"/>, collected in <paramref name="channels"/> in order.</summary>
    private static LoopbackCdpServer NewLoopbackServer(out ConcurrentQueue<FakeTransport> channels)
    {
        var collected = new ConcurrentQueue<FakeTransport>();
        channels = collected;
        return new LoopbackCdpServer(() =>
        {
            var channel = new FakeTransport();
            collected.Enqueue(channel);
            return channel;
        });
    }

    /// <summary>The host with the same connect functions as <c>CompositionRoot</c>, for the app whose CDP port is the port of <paramref name="server"/>.</summary>
    private static Harness LoopbackHarness(LoopbackCdpServer server) => new(
        connect: CdpConnector.ConnectAsync,
        reconnect: (endpoint, token) => CdpConnector.ReconnectAsync(endpoint, endpoint.Port, token),
        app: Netflix with { CdpPort = server.Port });

    /// <summary>Runs <paramref name="close"/> and waits for the next <c>cdpClosed</c> entry; returns the moment of it on the clock of the test.</summary>
    private static async Task<(LogEntry Closed, DateTimeOffset At)> WaitCdpClosed(Harness h, Func<Task> close)
    {
        var before = h.Log.Entries.Count(e => e.Msg == "cdpClosed");
        await close();
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "cdpClosed") == before + 1);
        return (h.Log.Entries.Last(e => e.Msg == "cdpClosed"), h.Time.GetUtcNow());
    }

    // E02-REQ-09, E02-REQ-11: the real connector of a website tile skips the dialog of Edge, and its list has only the page of the tile.
    [Fact]
    public async Task The_real_connector_of_a_website_skips_an_edge_dialog_and_lists_the_page()
    {
        await using var server = NewLoopbackServer(out _);
        server.FirstPageUrl = "edge://sync-confirmation-dialog/";
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromSeconds(30));

        using var transport = await CdpConnector.ConnectAsync(server.Port, website: true, cts.Token);

        Assert.Equal(server.PageEndpoint, transport!.Endpoint);
        Assert.Empty(server.RejectedUpgradePaths);
        Assert.Equal([server.PageEndpoint], await CdpConnector.ListPagesAsync(server.Port, cts.Token) ?? []);
    }

    [Fact]
    public async Task The_page_list_of_an_unused_loopback_port_is_a_failed_read()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        Assert.Null(await CdpConnector.ListPagesAsync(port, Ct));
    }

    [Fact]
    public async Task A_tcp_reset_of_the_real_cdp_socket_is_reported_as_cdp_closed_and_the_host_reconnects_to_the_same_target()
    {
        await using var server = NewLoopbackServer(out var channels);
        using var h = LoopbackHarness(server);
        await Started(h);

        var first = Assert.Single(server.Connections);
        Assert.True(
            LoopbackCdpServer.TcpTableHasConnection(first.ServerPort, first.ClientPort),
            "The live CDP socket of the host is not in the TCP table.");

        var (closed, closedAt) = await WaitCdpClosed(h, () =>
        {
            first.Reset();
            return Task.CompletedTask;
        });

        Assert.Equal(LogLevel.Info, closed.Level);
        Assert.Equal(AppId, closed.Data!["appId"]);
        Assert.Equal(30d, closed.Data["timeoutSeconds"]);
        await TestWait.UntilAsync(
            () => !LoopbackCdpServer.TcpTableHasConnection(first.ServerPort, first.ClientPort),
            () => $"A row of the CDP connection (server port {first.ServerPort}, client port {first.ClientPort}) is still in the TCP table: the server closed it, but did not reset it.",
            ct: Ct);

        // One real attempt, on the path of the target of the first connection.
        await StepToAttempt(h, closedAt, 250, 1);
        var reconnected = await h.WaitLog("cdpReconnected");

        Assert.Equal(LogLevel.Info, reconnected.Level);
        Assert.Equal(AppId, reconnected.Data!["appId"]);
        Assert.Equal(1, reconnected.Data["attempts"]);
        Assert.Equal(250L, reconnected.Data["elapsedMs"]);
        Assert.Equal("cdpClosed", reconnected.Data["trigger"]);
        Assert.Equal(server.PageEndpoint, Assert.Single(h.ReconnectEndpoints));
        Assert.Equal(2, server.Connections.Count);
        Assert.Empty(server.RejectedUpgradePaths);

        var second = channels.Last();
        Assert.Equal(2, channels.Count);
        await Eventually(() => second.Methods().Length == ReconnectSetup.Length);
        Assert.Equal(ReconnectSetup, second.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpLost");
        Assert.DoesNotContain(h.PostedAll, message => message is CdpLost);
        Assert.Equal(0, h.Process.KillCalls);
    }

    [Fact]
    public async Task An_action_evaluate_goes_over_the_real_websocket_to_the_loopback_server_and_its_handled_reply_comes_back()
    {
        await using var server = NewLoopbackServer(out _);
        using var h = LoopbackHarness(server);
        await Started(h);
        var connection = Assert.Single(server.Connections);

        (PageActionKey Key, bool Repeat)[] actions =
        [
            (PageActionKey.Up, false),
            (PageActionKey.Down, false),
            (PageActionKey.Left, false),
            (PageActionKey.Right, false),
            (PageActionKey.Ok, false),
            (PageActionKey.Right, true),
        ];
        for (var i = 0; i < actions.Length; i++)
        {
            h.Host.SendAction(new SendPageAction(21 + i, AppId, actions[i].Key, actions[i].Repeat, AdoptionPending: false));

            // The host logs `pageActionDelivered` only after the page answered `handled`: the reply made the round trip over the socket.
            await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageActionDelivered") == i + 1);
        }

        var evaluates = connection.Received
            .Select(frame => JsonSerializer.Deserialize<JsonElement>(frame))
            .Where(frame => frame.GetProperty("method").GetString() == EvaluateMethod)
            .ToArray();
        Assert.Equal(actions.Length, evaluates.Length);
        for (var i = 0; i < actions.Length; i++)
        {
            var parameters = evaluates[i].GetProperty("params");
            Assert.Equal(["expression", "returnByValue", "silent"], parameters.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.True(parameters.GetProperty("returnByValue").GetBoolean());
            Assert.True(parameters.GetProperty("silent").GetBoolean());
            Assert.Equal(
                BrowserHost.DeliverExpression(PageProtocol.InboundEnvelope("action", IdOf(evaluates[i]), new PageAction(actions[i].Key, actions[i].Repeat))),
                parameters.GetProperty("expression").GetString());
            Assert.Equal(actions[i].Key.ToString().ToLowerInvariant(), KeyOf(evaluates[i]));
            Assert.Equal(actions[i].Repeat, EnvelopeOf(evaluates[i]).GetProperty("payload").GetProperty("repeat").GetBoolean());
        }

        var delivered = h.Log.Entries.Where(e => e.Msg == "pageActionDelivered").ToArray();
        Assert.Equal(actions.Select(a => (object?)a.Key), delivered.Select(e => e.Data!["key"]));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageActionDropped");
        Assert.DoesNotContain(connection.Received, frame => JsonSerializer.Deserialize<JsonElement>(frame).GetProperty("method").GetString() == "Runtime.enable");
    }

    [Fact]
    public async Task A_port_that_listens_without_the_target_gives_cdp_lost_and_no_cdp_reconnected()
    {
        await using var server = NewLoopbackServer(out _);
        using var h = LoopbackHarness(server);
        await Started(h);
        var first = Assert.Single(server.Connections);

        // The target is gone and the port still listens; the host sees a close frame, not a reset.
        server.RemoveTarget();
        var (_, closedAt) = await WaitCdpClosed(h, () => first.CloseWithFrameAsync(Ct));

        var schedule = NeverBackScheduleMs;
        for (var i = 0; i < schedule.Length; i++)
        {
            await StepToAttempt(h, closedAt, schedule[i], i + 1);

            // Each attempt is a real upgrade request answered with status 500, so the attempt is over when the server has seen it.
            await Eventually(() => server.RejectedUpgradePaths.Count == i + 1);
        }

        Assert.Equal(schedule.Select(ms => closedAt.AddMilliseconds(ms)), h.ReconnectAt);
        Assert.All(server.RejectedUpgradePaths, path => Assert.Equal(server.TargetPath, path));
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
        Assert.Equal("cdpClosed", lost.Data["trigger"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpReconnected");
        Assert.Single(server.Connections);
        Assert.Equal(0, h.Process.KillCalls);
    }
}
