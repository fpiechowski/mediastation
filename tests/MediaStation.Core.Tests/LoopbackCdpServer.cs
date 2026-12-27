using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MediaStation.App.Hosts.Browser;

namespace MediaStation.Core.Tests;

/// <summary>
/// A CDP server of a browser on a real loopback socket (ticket 5.1): <c>GET /json/list</c> with one page target, the RFC 6455
/// handshake on the path of that target, and a WebSocket whose frames go to an <see cref="ICdpTransport"/> of the test (its
/// replies go back). The real <see cref="WebSocketCdpTransport"/> and the real <see cref="CdpConnector"/> of the host run on it,
/// so a test sees what the host does with a reset socket, a frame on the wire and a port that listens without the target.
/// The listener binds <see cref="IPAddress.Loopback"/> on port 0 only: no desktop, no browser, no elevation.
/// </summary>
internal sealed class LoopbackCdpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Func<ICdpTransport>? _peers;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentQueue<LoopbackCdpConnection> _connections = new();
    private readonly ConcurrentQueue<string> _rejected = new();
    private readonly ConcurrentQueue<Task> _handlers = new();
    private readonly Task _accepting;
    private volatile bool _targetPresent = true;

    /// <param name="peers">Gives the transport that answers the frames of each new connection; <c>null</c> only records them.</param>
    /// <param name="targetId">The id of the page target.</param>
    public LoopbackCdpServer(Func<ICdpTransport>? peers = null, string targetId = "5F1C0A")
    {
        _peers = peers;
        TargetId = targetId;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = Task.Run(AcceptLoopAsync);
    }

    public int Port { get; }

    public string TargetId { get; }

    public string TargetPath => $"/devtools/page/{TargetId}";

    public Uri PageEndpoint => new($"ws://127.0.0.1:{Port}{TargetPath}");

    /// <summary>A page that stands before the target on <c>/json/list</c> and takes no connection, such as a dialog of Edge.</summary>
    public string? FirstPageUrl { get; set; }

    /// <summary>The WebSocket connections that passed the handshake, in order.</summary>
    public IReadOnlyList<LoopbackCdpConnection> Connections => _connections.ToArray();

    /// <summary>The paths of the upgrade requests that got a reply other than 101, in order.</summary>
    public IReadOnlyList<string> RejectedUpgradePaths => _rejected.ToArray();

    /// <summary>The target is gone: <c>/json/list</c> is <c>[]</c> and each upgrade gets status 500, but the port still listens.</summary>
    public void RemoveTarget() => _targetPresent = false;

    /// <summary>
    /// Whether the TCP table of the machine holds a row of the connection (server port, client port) in any state and either
    /// direction. A reset (linger 0) leaves no row; a graceful close leaves one (<c>TimeWait</c>).
    /// </summary>
    public static bool TcpTableHasConnection(int serverPort, int clientPort) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections().Any(row =>
            IPAddress.IsLoopback(row.LocalEndPoint.Address)
            && IPAddress.IsLoopback(row.RemoteEndPoint.Address)
            && ((row.LocalEndPoint.Port == serverPort && row.RemoteEndPoint.Port == clientPort)
                || (row.LocalEndPoint.Port == clientPort && row.RemoteEndPoint.Port == serverPort)));

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        foreach (var connection in _connections)
        {
            connection.Abort();
        }

        await Task.WhenAll([_accepting, .. _handlers]).WaitAsync(TestWait.HangGuard).ConfigureAwait(false);
        _stop.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
                _handlers.Enqueue(Task.Run(() => HandleAsync(client)));
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
        {
            // The server is disposed: no more connections.
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        var kept = false;
        try
        {
            var stream = client.GetStream();
            var request = await ReadHeadersAsync(stream, _stop.Token).ConfigureAwait(false);
            var path = request.Split(' ', 3)[1];
            var key = Regex.Match(request, "^Sec-WebSocket-Key:\\s*(\\S+)\\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline).Groups[1].Value;
            if (key.Length == 0)
            {
                await WriteAsync(stream, path == "/json/list" ? Http(200, "OK", TargetList()) : Http(404, "Not Found", string.Empty)).ConfigureAwait(false);
                return;
            }

            if (!_targetPresent || path != TargetPath)
            {
                _rejected.Enqueue(path);
                await WriteAsync(stream, Http(500, "Internal Server Error", $"No such target id: {path[(path.LastIndexOf('/') + 1)..]}")).ConfigureAwait(false);
                return;
            }

            var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await WriteAsync(stream, $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n").ConfigureAwait(false);
            var socket = WebSocket.CreateFromStream(stream, isServer: true, subProtocol: null, keepAliveInterval: Timeout.InfiniteTimeSpan);
            var connection = new LoopbackCdpConnection(client, socket, _peers?.Invoke(), _stop.Token);
            kept = true;
            _connections.Enqueue(connection);

            // The server may have been disposed after its loop over the connections: this one is not in that loop.
            if (_stop.IsCancellationRequested)
            {
                connection.Abort();
            }

            await connection.RunAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or SocketException or InvalidOperationException)
        {
            // The client went away or the server is disposed.
        }
        finally
        {
            if (!kept)
            {
                client.Dispose();
            }
        }
    }

    private string TargetList()
    {
        if (!_targetPresent)
        {
            return "[]";
        }

        var pages = new List<Dictionary<string, string>> { Target(TargetId, "https://www.netflix.com/browse") };
        if (FirstPageUrl is { } first)
        {
            pages.Insert(0, Target("FIRST", first));
        }

        return JsonSerializer.Serialize(pages);
    }

    private Dictionary<string, string> Target(string id, string url) => new()
    {
        ["id"] = id,
        ["type"] = "page",
        ["url"] = url,
        ["webSocketDebuggerUrl"] = $"ws://127.0.0.1:{Port}/devtools/page/{id}",
    };

    private static string Http(int status, string reason, string body) =>
        $"HTTP/1.1 {status} {reason}\r\nContent-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}";

    private async Task WriteAsync(Stream stream, string text) =>
        await stream.WriteAsync(Encoding.UTF8.GetBytes(text), _stop.Token).ConfigureAwait(false);

    private static async Task<string> ReadHeadersAsync(Stream stream, CancellationToken token)
    {
        var header = new List<byte>();
        var one = new byte[1];
        while (header.Count < 4 || !(header[^4] == '\r' && header[^3] == '\n' && header[^2] == '\r' && header[^1] == '\n'))
        {
            if (await stream.ReadAsync(one, token).ConfigureAwait(false) == 0)
            {
                throw new IOException("The client closed the connection before the end of its headers.");
            }

            header.Add(one[0]);
        }

        return Encoding.ASCII.GetString([.. header]);
    }
}

/// <summary>One WebSocket connection of a <see cref="LoopbackCdpServer"/>: records the text frames of the client and relays them to a peer.</summary>
internal sealed class LoopbackCdpConnection
{
    private readonly TcpClient _client;
    private readonly WebSocket _socket;
    private readonly ICdpTransport? _peer;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly ConcurrentQueue<string> _received = new();
    private readonly CancellationTokenSource _stop;

    internal LoopbackCdpConnection(TcpClient client, WebSocket socket, ICdpTransport? peer, CancellationToken serverStop)
    {
        _client = client;
        _socket = socket;
        _peer = peer;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(serverStop);
        ServerPort = ((IPEndPoint)client.Client.LocalEndPoint!).Port;
        ClientPort = ((IPEndPoint)client.Client.RemoteEndPoint!).Port;
    }

    public int ServerPort { get; }

    public int ClientPort { get; }

    /// <summary>The text messages of the client, in order; each is in this list before the peer sees it.</summary>
    public IReadOnlyList<string> Received => _received.ToArray();

    /// <summary>
    /// Resets the TCP connection: linger 0 and close send an RST and leave no row in the TCP table. The client sees a broken connection
    /// with no close frame (the <see cref="WebSocketException"/> branch of <see cref="WebSocketCdpTransport.ReceiveAsync"/>).
    /// </summary>
    public void Reset()
    {
        _client.Client.LingerState = new LingerOption(true, 0);
        _client.Client.Close();
    }

    /// <summary>Closes the TCP connection in a graceful way (FIN, no close frame, no reset): the row of the connection stays in the TCP table.</summary>
    public void CloseGracefully()
    {
        // Shutdown first: a plain close of a socket with a receive in flight can end as a reset, which this method must not be.
        _client.Client.Shutdown(SocketShutdown.Both);
        _client.Client.Close();
    }

    /// <summary>Ends the WebSocket with a close frame and then closes the socket (the close-frame branch of <see cref="WebSocketCdpTransport.ReceiveAsync"/>).</summary>
    public async Task CloseWithFrameAsync(CancellationToken token)
    {
        await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, token).ConfigureAwait(false);
        _client.Client.Close();
    }

    /// <summary>Ends the connection and its loops without ceremony (end of a test).</summary>
    public void Abort()
    {
        _stop.Cancel();
        _socket.Abort();
        _peer?.Dispose();
        _client.Dispose();
    }

    internal async Task RunAsync()
    {
        var pump = PumpAsync();
        try
        {
            await ReceiveLoopAsync().ConfigureAwait(false);
        }
        finally
        {
            // The peer ends its channel on Dispose, so the pump ends too.
            _peer?.Dispose();
            await pump.ConfigureAwait(false);
            _client.Dispose();
        }
    }

    private async Task ReceiveLoopAsync()
    {
        var buffer = new byte[64 * 1024];
        using var message = new MemoryStream();
        try
        {
            while (true)
            {
                var result = await _socket.ReceiveAsync(buffer.AsMemory(), _stop.Token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                message.Write(buffer, 0, result.Count);
                if (!result.EndOfMessage)
                {
                    continue;
                }

                var text = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                message.SetLength(0);
                _received.Enqueue(text);
                if (_peer is not null)
                {
                    await _peer.SendAsync(text, _stop.Token).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or IOException or ObjectDisposedException or OperationCanceledException or SocketException)
        {
            // The connection is broken or aborted: the loop ends.
        }
    }

    private async Task PumpAsync()
    {
        if (_peer is null)
        {
            return;
        }

        try
        {
            while (await _peer.ReceiveAsync().ConfigureAwait(false) is { } reply)
            {
                await _sendGate.WaitAsync(_stop.Token).ConfigureAwait(false);
                try
                {
                    await _socket.SendAsync(Encoding.UTF8.GetBytes(reply), WebSocketMessageType.Text, endOfMessage: true, _stop.Token).ConfigureAwait(false);
                }
                finally
                {
                    _sendGate.Release();
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or IOException or ObjectDisposedException or OperationCanceledException or SocketException or InvalidOperationException)
        {
            // The connection is broken or aborted: the pump ends.
        }
    }
}
