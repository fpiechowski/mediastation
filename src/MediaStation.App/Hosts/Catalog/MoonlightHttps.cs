using System;
using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// <c>GET /serverinfo</c> over HTTPS with the client key of Moonlight (AD-29). The server must have exactly the certificate of the store. The key is in its
/// container only while the connection runs: the HTTP client ends first, then the container goes, then the answer comes back. Nothing here sends another
/// request, and no exception text leaves this class.
/// </summary>
internal sealed class MoonlightHttps : IMoonlightHttps
{
    private readonly MoonlightClientKey _key;

    /// <param name="key">The owner of the key container; <see cref="Dispose"/> disposes it.</param>
    public MoonlightHttps(MoonlightClientKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        _key = key;
    }

    public async Task<MoonlightHttpsAnswer> AskAsync(MoonlightHttpsQuestion question, CancellationToken limit)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (DerOf(question.ServerCertificatePem) is not { } serverCertificate)
        {
            return MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.ServerCertificate);
        }

        MoonlightClientKey.Connection? connection;
        try
        {
            connection = _key.Open(question.Client.CertificatePem, question.Client.KeyPem);
        }
        catch (CryptographicException)
        {
            return MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.KeyStore);
        }

        if (connection is null)
        {
            return MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.KeyRejected);
        }

        using (connection)
        {
            var otherCertificate = false;
            Socket? socket = null;

            // A cancelled request does not end a TLS handshake that has started: .NET keeps it for some seconds, past the life of the key container.
            // The socket therefore ends with the limit.
            using var end = limit.Register(() => Volatile.Read(ref socket)?.Dispose());
            try
            {
                using var client = CreateClient(
                    connection.Certificate,
                    serverCertificate,
                    SslProtocols.None,
                    () => otherCertificate = true,
                    async (context, _) =>
                    {
                        var opened = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                        Volatile.Write(ref socket, opened);
                        await opened.ConnectAsync(context.DnsEndPoint, limit).ConfigureAwait(false);
                        return new NetworkStream(opened, ownsSocket: true);
                    });
                var url = new UriBuilder(Uri.UriSchemeHttps, question.Host, question.Port, "serverinfo").Uri;
                var reply = await MoonlightCatalog.RequestAsync(client, url, question.Uuid, limit).ConfigureAwait(false);
                return reply?.CurrentGame is { } game
                    ? MoonlightHttpsAnswer.Of(game, reply.HidesOtherGames)
                    : MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.Response);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return MoonlightHttpsAnswer.Failed(
                    otherCertificate ? MoonlightHttpsFailure.ServerCertificate
                    : limit.IsCancellationRequested ? MoonlightHttpsFailure.Timeout
                    : MoonlightHttpsFailure.Connect);
            }
            finally
            {
                socket?.Dispose();
            }
        }
    }

    public void Dispose() => _key.Dispose();

    /// <summary>A chain build that reads nothing from the network.</summary>
    internal static X509ChainPolicy OfflineChainPolicy() => new()
    {
        DisableCertificateDownloads = true,
        RevocationMode = X509RevocationMode.NoCheck,
    };

    /// <summary>
    /// A client with no proxy, no redirect, no cookie and no kept connection. It accepts only a server certificate that is equal, byte for byte, to
    /// <paramref name="serverCertificate"/>, and tells <paramref name="otherCertificate"/> when it refuses one. With a null
    /// <paramref name="clientCertificate"/> it sends none. The client has no time limit of its own.
    /// </summary>
    internal static HttpClient CreateClient(
        X509Certificate2? clientCertificate,
        byte[] serverCertificate,
        SslProtocols protocols,
        System.Action? otherCertificate = null,
        Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>>? connect = null)
    {
        var ssl = new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = protocols,
            CertificateChainPolicy = OfflineChainPolicy(),
            RemoteCertificateValidationCallback = (_, presented, _, _) =>
            {
                var same = presented is not null && presented.GetRawCertData().AsSpan().SequenceEqual(serverCertificate);
                if (!same)
                {
                    otherCertificate?.Invoke();
                }

                return same;
            },
        };
        if (clientCertificate is not null)
        {
            ssl.LocalCertificateSelectionCallback = (_, _, _, _, _) => clientCertificate;
        }

        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.Zero,
            SslOptions = ssl,
            ConnectCallback = connect,
        };
        return new HttpClient(handler, disposeHandler: true) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
    }

    // The certificate of the server as the store has it, or null when there is none that can be read.
    private static byte[]? DerOf(string? pem)
    {
        if (string.IsNullOrEmpty(pem))
        {
            return null;
        }

        try
        {
            using var certificate = X509Certificate2.CreateFromPem(pem);
            return certificate.RawData;
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            return null;
        }
    }
}
