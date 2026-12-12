using System.Net.WebSockets;

namespace MediaStation.Core.Tests;

/// <summary>
/// The witness of <see cref="LoopbackCdpServer"/> (ticket 5.1): the TCP table tells a reset of a loopback connection from a graceful
/// close. The host sees both as <c>cdpClosed</c>, so only the witness makes the reset test of the host red when the server closes in a graceful way.
/// </summary>
public sealed class LoopbackCdpServerTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(ClientWebSocket Client, LoopbackCdpConnection Connection)> ConnectAsync(LoopbackCdpServer server)
    {
        var client = new ClientWebSocket();
        client.Options.Proxy = null;
        await client.ConnectAsync(server.PageEndpoint, Ct);
        await TestWait.UntilAsync(() => server.Connections.Count == 1, () => "The server did not register the connection.", ct: Ct);
        return (client, server.Connections[0]);
    }

    /// <summary>Reads until the connection is over: a close frame or a broken connection.</summary>
    private static async Task ReceiveUntilBrokenAsync(ClientWebSocket client)
    {
        var buffer = new byte[1024];
        try
        {
            while ((await client.ReceiveAsync(buffer, Ct)).MessageType != WebSocketMessageType.Close)
            {
            }
        }
        catch (WebSocketException)
        {
            // The connection broke with no close frame.
        }
    }

    [Fact]
    public async Task A_reset_of_a_loopback_connection_leaves_no_row_of_it_in_the_tcp_table()
    {
        await using var server = new LoopbackCdpServer();
        var (client, connection) = await ConnectAsync(server);
        using var _ = client;
        Assert.True(
            LoopbackCdpServer.TcpTableHasConnection(connection.ServerPort, connection.ClientPort),
            $"A live connection (server port {connection.ServerPort}, client port {connection.ClientPort}) is not in the TCP table: the witness is blind.");

        connection.Reset();
        await ReceiveUntilBrokenAsync(client);

        await TestWait.UntilAsync(
            () => !LoopbackCdpServer.TcpTableHasConnection(connection.ServerPort, connection.ClientPort),
            () => $"A row of the connection (server port {connection.ServerPort}, client port {connection.ClientPort}) is still in the TCP table after the reset.",
            ct: Ct);
    }

    [Fact]
    public async Task A_graceful_close_of_a_loopback_connection_leaves_a_row_of_it_in_the_tcp_table()
    {
        await using var server = new LoopbackCdpServer();
        var (client, connection) = await ConnectAsync(server);
        using var _ = client;

        connection.CloseGracefully();
        await ReceiveUntilBrokenAsync(client);

        Assert.True(
            LoopbackCdpServer.TcpTableHasConnection(connection.ServerPort, connection.ClientPort),
            $"No row of the connection (server port {connection.ServerPort}, client port {connection.ClientPort}) is in the TCP table after a graceful close: the witness cannot tell a reset from a graceful close.");
    }
}
