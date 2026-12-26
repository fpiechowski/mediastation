using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// A TLS server on <c>127.0.0.1</c> for the spike of ticket 3.1. It requires one given client certificate and answers each request as
/// <c>/serverinfo</c> does. <see cref="Events"/> tells how far each connection came. SChannel also needs a key container for the server, so the
/// caller gives a certificate of <see cref="TransientClientKey"/>.
/// </summary>
internal sealed class LoopbackTlsServer : IAsyncDisposable
{
    public const string Body = "<root status_code=\"200\"><currentgame>7</currentgame></root>";

    public const string ClientCertificateEvent = "client-certificate";

    public const string NoClientCertificateEvent = "no-client-certificate";

    public const string HandshakeEvent = "handshake";

    /// <summary>The server got at least one byte of HTTP.</summary>
    public const string RequestEvent = "request";

    /// <summary>The server is done with a connection.</summary>
    public const string EndEvent = "end";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentQueue<string> _events = new();
    private readonly ConcurrentQueue<byte[]> _seenClientCertificates = new();
    private readonly ConcurrentQueue<SslProtocols> _negotiatedProtocols = new();
    private readonly List<Task> _connections = [];
    private readonly SslServerAuthenticationOptions _options;
    private readonly bool _answers;
    private readonly Task _accept;

    /// <summary>
    /// With <paramref name="answers"/> false the server reads the request and then stays silent until it is disposed. Without
    /// <paramref name="allowResume"/> each connection is a full handshake, so the client must sign with the key of its container.
    /// </summary>
    public LoopbackTlsServer(
        X509Certificate2 certificate,
        X509Certificate2 clientCertificate,
        SslProtocols protocols = SslProtocols.None,
        bool answers = true,
        bool allowResume = false)
    {
        var expected = clientCertificate.RawData;
        _answers = answers;
        _options = new SslServerAuthenticationOptions
        {
            ServerCertificate = certificate,
            ClientCertificateRequired = true,
            EnabledSslProtocols = protocols,
            AllowTlsResume = allowResume,
            CertificateChainPolicy = TlsClientStandIn.OfflineChainPolicy(),
            RemoteCertificateValidationCallback = (_, presented, _, _) =>
            {
                var seen = presented?.GetRawCertData();
                if (seen is null)
                {
                    _events.Enqueue(NoClientCertificateEvent);
                    return false;
                }

                _events.Enqueue(ClientCertificateEvent);
                _seenClientCertificates.Enqueue(seen);
                return seen.AsSpan().SequenceEqual(expected);
            },
        };
        _listener.Start();
        _accept = AcceptAsync();
    }

    public Uri ServerInfo => new($"https://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/serverinfo");

    public IReadOnlyList<string> Events => _events.ToArray();

    public IReadOnlyList<byte[]> SeenClientCertificates => _seenClientCertificates.ToArray();

    public IReadOnlyList<SslProtocols> NegotiatedProtocols => _negotiatedProtocols.ToArray();

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        try
        {
            await _accept.WaitAsync(TestWait.HangGuard);
        }
        finally
        {
            await Task.WhenAll(_connections).WaitAsync(TestWait.HangGuard);
            _stop.Dispose();
        }
    }

    private async Task AcceptAsync()
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or SocketException or InvalidOperationException && _stop.IsCancellationRequested)
            {
                return;
            }

            _connections.Add(ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var owned = client;
        try
        {
            await using var stream = new SslStream(client.GetStream());
            await stream.AuthenticateAsServerAsync(_options, _stop.Token);
            _negotiatedProtocols.Enqueue(stream.SslProtocol);
            _events.Enqueue(HandshakeEvent);
            if (!await ReadRequestAsync(stream))
            {
                return;
            }

            if (!_answers)
            {
                await Task.Delay(Timeout.Infinite, _stop.Token);
            }

            var response = $"HTTP/1.1 200 OK\r\nContent-Length: {Body.Length}\r\nConnection: close\r\n\r\n{Body}";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), _stop.Token);
        }
        catch (Exception ex) when (ex is IOException or AuthenticationException or OperationCanceledException)
        {
            // The server refused the client, the client refused the server or ended, or the test ends: the events tell how far the connection came.
        }
        finally
        {
            _events.Enqueue(EndEvent);
        }
    }

    /// <summary>Reads to the end of the headers. Returns false when the client closes first.</summary>
    private async Task<bool> ReadRequestAsync(SslStream stream)
    {
        var buffer = new byte[4096];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), _stop.Token);
            if (read == 0)
            {
                return false;
            }

            if (length == 0)
            {
                _events.Enqueue(RequestEvent);
            }

            length += read;
            if (buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) >= 0)
            {
                return true;
            }
        }

        return false;
    }
}
