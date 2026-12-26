using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// The client side of the spike of ticket 3.1. <see cref="CreateClient"/> is the HTTP client that the Notes of the ticket give to ticket 3.3.
/// When <see cref="FolderVariable"/> is set, the exe of this test project is also a client process that the test can kill while its request waits
/// (the same startup hook as <see cref="SupervisorStandIn"/>). Without the variable it does nothing. The test sets the variable only in the
/// environment of the process that it starts.
/// </summary>
internal static class TlsClientStandIn
{
    /// <summary>The folder of the test with the four files below.</summary>
    public const string FolderVariable = "MEDIASTATION_TEST_TLS_CLIENT";

    public const string ClientCertificateFile = "client.pem";

    public const string ClientKeyFile = "client.key";

    public const string ServerCertificateFile = "server.cer";

    /// <summary>Two lines: the URL to read and the name of the key container.</summary>
    public const string TargetFile = "target.txt";

    /// <summary>The longest wait of the client process for an answer, so a test that fails does not leave a process that runs for ever.</summary>
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds(60);

    internal static void Start()
    {
        var folder = Environment.GetEnvironmentVariable(FolderVariable);
        if (!string.IsNullOrEmpty(folder))
        {
            Environment.Exit(RunAsync(folder).GetAwaiter().GetResult());
        }
    }

    /// <summary>A chain build that reads nothing from the network.</summary>
    public static X509ChainPolicy OfflineChainPolicy() => new()
    {
        DisableCertificateDownloads = true,
        RevocationMode = X509RevocationMode.NoCheck,
    };

    /// <summary>
    /// A client with no proxy, no redirect and no kept connection. It accepts only a server certificate that is equal, byte for byte, to
    /// <paramref name="serverCertificate"/>. With a null <paramref name="clientCertificate"/> it sends none.
    /// </summary>
    public static HttpClient CreateClient(X509Certificate2? clientCertificate, X509Certificate2 serverCertificate, SslProtocols protocols)
    {
        var expected = serverCertificate.RawData;
        var ssl = new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = protocols,
            CertificateChainPolicy = OfflineChainPolicy(),
            RemoteCertificateValidationCallback = (_, presented, _, _) => presented is not null && presented.GetRawCertData().AsSpan().SequenceEqual(expected),
        };
        if (clientCertificate is not null)
        {
            ssl.LocalCertificateSelectionCallback = (_, _, _, _, _) => clientCertificate;
        }

        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.Zero,
            SslOptions = ssl,
        };
        return new HttpClient(handler) { Timeout = TestWait.HangGuard };
    }

    private static async Task<int> RunAsync(string folder)
    {
        var target = await File.ReadAllLinesAsync(Path.Combine(folder, TargetFile));
        using var key = TransientClientKey.Create(
            await File.ReadAllTextAsync(Path.Combine(folder, ClientCertificateFile)),
            await File.ReadAllTextAsync(Path.Combine(folder, ClientKeyFile)),
            target[1]);
        if (key is null)
        {
            return 2;
        }

        using var serverCertificate = X509CertificateLoader.LoadCertificateFromFile(Path.Combine(folder, ServerCertificateFile));
        using var client = CreateClient(key.Certificate, serverCertificate, SslProtocols.None);
        client.Timeout = Guard;
        try
        {
            await client.GetStringAsync(target[0]);
            return 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return 1; // The server is gone or silent. The end of this method deletes the container.
        }
    }
}
