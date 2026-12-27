using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// The kill test of <see cref="MoonlightHttpsSpikeTests"/> starts one more process of the test exe, and <see cref="SupervisorKillTests"/> counts all
/// such processes. So the tests of this collection do not run beside other tests.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TlsSpikeCollection
{
    public const string Name = "TlsSpike";
}

/// <summary>
/// Spike of ticket 3.1 (E03-REQ-12, INV-8), on the code of the product since ticket 3.3: .NET reads <c>/serverinfo</c> over HTTPS with a client key that
/// stays in a named CNG container only for the time of the connection. All keys, certificates and servers are made at run time on <c>127.0.0.1</c>. Each
/// test has its own container names and deletes each container that it makes.
/// </summary>
[Collection(TlsSpikeCollection.Name)]
public class MoonlightHttpsSpikeTests
{
    internal const string ClientSubject = "CN=NVIDIA GameStream Client";

    internal const string ServerSubject = "CN=Sunshine Gamestream Host";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // E03-REQ-12 a
    [Theory]
    [InlineData(SslProtocols.Tls12, 2048)]
    [InlineData(SslProtocols.Tls13, 2048)]
    [InlineData(SslProtocols.Tls12, 4096)]
    [InlineData(SslProtocols.Tls13, 4096)]
    public async Task A_client_key_in_a_named_container_reads_serverinfo(SslProtocols protocol, int keySize)
    {
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        using var key = NewKey(NewPair(ClientSubject, keySize), NewContainerName());
        await using var host = new LoopbackTlsServer(server.Certificate, key.Certificate, protocol);
        using var client = Client(key.Certificate, server.Certificate, protocol);

        var body = await client.GetStringAsync(host.ServerInfo, Ct);

        Assert.Equal(LoopbackTlsServer.Body, body);
        Assert.Contains("<currentgame>7</currentgame>", body, StringComparison.Ordinal);
        Assert.Equal(key.Certificate.RawData, Assert.Single(host.SeenClientCertificates));
        Assert.Equal(protocol, Assert.Single(host.NegotiatedProtocols));
    }

    // E03-REQ-12 b
    [Theory]
    [InlineData(SslProtocols.Tls12)]
    [InlineData(SslProtocols.Tls13)]
    public async Task Another_server_certificate_with_the_same_name_gets_no_request(SslProtocols protocol)
    {
        var name = NewContainerName();
        using var paired = NewKey(NewPair(ServerSubject), NewContainerName());
        using var other = NewKey(NewPair(ServerSubject), NewContainerName());
        Assert.Equal(paired.Certificate.Subject, other.Certificate.Subject);
        using (var key = NewKey(NewPair(ClientSubject), name))
        {
            await using var host = new LoopbackTlsServer(other.Certificate, key.Certificate, protocol);
            using var client = Client(key.Certificate, paired.Certificate, protocol);

            var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetStringAsync(host.ServerInfo, Ct));

            Assert.IsType<AuthenticationException>(error.InnerException);
            await ConnectionEndedAsync(host);
            // .NET checks the server after the TLS handshake, so the server has the public certificate of the client, and no request.
            Assert.Contains(LoopbackTlsServer.ClientCertificateEvent, host.Events);
            Assert.DoesNotContain(LoopbackTlsServer.RequestEvent, host.Events);
        }

        Assert.False(CngKey.Exists(name));
    }

    // E03-REQ-12 c
    [Theory]
    [InlineData(SslProtocols.Tls12)]
    [InlineData(SslProtocols.Tls13)]
    public async Task The_test_server_refuses_a_client_without_a_certificate(SslProtocols protocol)
    {
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        using var expected = X509Certificate2.CreateFromPem(NewPair(ClientSubject).Certificate);
        await using var host = new LoopbackTlsServer(server.Certificate, expected, protocol);
        using var client = Client(null, server.Certificate, protocol);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetStringAsync(host.ServerInfo, Ct));

        await ConnectionEndedAsync(host);
        Assert.Contains(LoopbackTlsServer.NoClientCertificateEvent, host.Events);
        Assert.DoesNotContain(LoopbackTlsServer.RequestEvent, host.Events);
    }

    // INV-8 a
    [Fact]
    public async Task Dispose_leaves_no_container_and_no_certificate_in_the_user_stores()
    {
        var name = NewContainerName();
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        string thumbprint;
        using (var key = NewKey(NewPair(ClientSubject), name))
        {
            await using var host = new LoopbackTlsServer(server.Certificate, key.Certificate);
            using var client = Client(key.Certificate, server.Certificate, SslProtocols.None);
            Assert.Equal(LoopbackTlsServer.Body, await client.GetStringAsync(host.ServerInfo, Ct));
            Assert.True(CngKey.Exists(name));
            thumbprint = key.Certificate.Thumbprint;
        }

        Assert.False(CngKey.Exists(name));
        foreach (var storeName in new[] { StoreName.My, StoreName.CertificateAuthority, StoreName.Root })
        {
            using var store = new X509Store(storeName, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);
            Assert.Empty(store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false));
        }
    }

    // INV-8 b
    [Fact]
    public void The_container_file_has_no_plain_prime_and_the_key_cannot_be_exported()
    {
        var name = NewContainerName();
        var pair = NewPair(ClientSubject);
        using var key = NewKey(pair, name);
        using var container = CngKey.Open(name);
        var bytes = File.ReadAllBytes(ContainerFile(name));
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pair.Key);
        var parameters = rsa.ExportParameters(includePrivateParameters: true);

        // The public modulus is in the file, so this is the file of this key and the search can find a number.
        Assert.True(Holds(bytes, parameters.Modulus!), "The container file does not hold the public modulus.");
        Assert.False(Holds(bytes, parameters.P!), "The container file holds the prime P in plain text.");
        Assert.False(Holds(bytes, parameters.Q!), "The container file holds the prime Q in plain text.");
        Assert.False(Holds(bytes, parameters.D!), "The container file holds the private exponent D in plain text.");
        Assert.Equal(CngExportPolicies.None, container.ExportPolicy);
    }

    // INV-8 c
    [Fact]
    public async Task A_killed_process_leaves_the_container_and_the_sweep_at_the_start_removes_it()
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "MediaStation.App.Tests.exe");
        Assert.True(File.Exists(exe), "The exe of the test project is missing: " + exe);
        var name = NewContainerName();
        var pair = NewPair(ClientSubject);
        var folder = Directory.CreateTempSubdirectory("ms-tls-spike-");
        Process? child = null;
        try
        {
            var neighbour = NewContainerName();
            using var server = NewKey(NewPair(ServerSubject), neighbour);
            using var expected = X509Certificate2.CreateFromPem(pair.Certificate);
            await using (var silent = new LoopbackTlsServer(server.Certificate, expected, answers: false))
            {
                await File.WriteAllTextAsync(Path.Combine(folder.FullName, TlsClientStandIn.ClientCertificateFile), pair.Certificate, Ct);
                await File.WriteAllTextAsync(Path.Combine(folder.FullName, TlsClientStandIn.ClientKeyFile), pair.Key, Ct);
                await File.WriteAllBytesAsync(Path.Combine(folder.FullName, TlsClientStandIn.ServerCertificateFile), server.Certificate.RawData, Ct);
                await File.WriteAllLinesAsync(Path.Combine(folder.FullName, TlsClientStandIn.TargetFile), [silent.ServerInfo.AbsoluteUri, name], Ct);
                var info = new ProcessStartInfo(exe)
                {
                    WorkingDirectory = AppContext.BaseDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                info.Environment[TlsClientStandIn.FolderVariable] = folder.FullName;
                info.Environment[SupervisorStandIn.StartupHooksVariable] = Path.Combine(AppContext.BaseDirectory, "MediaStation.App.Tests.dll");
                child = Process.Start(info)!;

                await TestWait.UntilAsync(
                    () => child.HasExited || silent.Events.Contains(LoopbackTlsServer.RequestEvent),
                    () => "The server got no request from the client process. Events: " + string.Join(", ", silent.Events),
                    ct: Ct);
                if (child.HasExited)
                {
                    Assert.Fail($"The client process ended with code {child.ExitCode} before the test killed it. Events: {string.Join(", ", silent.Events)}");
                }

                Assert.True(CngKey.Exists(name));

                child.Kill(entireProcessTree: false);
                await TestWait.UntilAsync(() => child.HasExited, () => "The client process did not end after Kill.", ct: Ct);
                Assert.True(CngKey.Exists(name)); // What a crash leaves.
            }

            var log = new RecordingLog();
            using var owner = new MoonlightClientKey(name, log);
            owner.SweepAtStart();
            Assert.False(CngKey.Exists(name));
            Assert.True(CngKey.Exists(neighbour)); // The sweep deletes the exact name only.
            owner.SweepAtStart(); // Nothing to delete: no error and no entry.
            Assert.Empty(log.Entries);

            using var key = NewKey(pair, name);
            await using var host = new LoopbackTlsServer(server.Certificate, key.Certificate);
            using var client = Client(key.Certificate, server.Certificate, SslProtocols.None);
            Assert.Equal(LoopbackTlsServer.Body, await client.GetStringAsync(host.ServerInfo, Ct));
        }
        finally
        {
            if (child is not null)
            {
                if (!child.HasExited)
                {
                    child.Kill(entireProcessTree: false);
                    child.WaitForExit(TestWait.HangGuard);
                }

                child.Dispose();
            }

            try
            {
                TransientClientKey.Sweep(name);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }
    }

    // E03-REQ-12 d
    [Fact]
    public async Task Five_requests_at_once_on_one_container_get_five_answers()
    {
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        using var key = NewKey(NewPair(ClientSubject), NewContainerName());
        await using var host = new LoopbackTlsServer(server.Certificate, key.Certificate);
        using var client = Client(key.Certificate, server.Certificate, SslProtocols.None);

        var bodies = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.GetStringAsync(host.ServerInfo, Ct)));

        Assert.Equal(Enumerable.Repeat(LoopbackTlsServer.Body, 5), bodies);
        Assert.Equal(5, host.Events.Count(e => e == LoopbackTlsServer.RequestEvent));
    }

    // E03-REQ-12 e
    [Theory]
    [InlineData("PRIVATE KEY")]
    [InlineData("RSA PRIVATE KEY")]
    public async Task Each_PEM_form_of_an_RSA_key_gives_a_working_key(string label)
    {
        var pair = NewPair(ClientSubject);
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pair.Key);
        var keyPem = label == "PRIVATE KEY" ? pair.Key : rsa.ExportRSAPrivateKeyPem();
        Assert.StartsWith($"-----BEGIN {label}-----", keyPem, StringComparison.Ordinal);
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        using var key = NewKey((pair.Certificate, keyPem), NewContainerName());
        await using var host = new LoopbackTlsServer(server.Certificate, key.Certificate);
        using var client = Client(key.Certificate, server.Certificate, SslProtocols.None);

        Assert.Equal(LoopbackTlsServer.Body, await client.GetStringAsync(host.ServerInfo, Ct));
    }

    // E03-REQ-12 e
    [Theory]
    [InlineData("PRIVATE KEY")]
    [InlineData("EC PRIVATE KEY")]
    public void A_key_that_is_not_RSA_gives_null_and_no_container(string label)
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var keyPem = label == "PRIVATE KEY" ? ec.ExportPkcs8PrivateKeyPem() : ec.ExportECPrivateKeyPem();
        Assert.StartsWith($"-----BEGIN {label}-----", keyPem, StringComparison.Ordinal);
        using var certificate = new CertificateRequest(ClientSubject, ec, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));
        var name = NewContainerName();
        try
        {
            Assert.Null(TransientClientKey.Create(certificate.ExportCertificatePem(), keyPem, name));
            Assert.False(CngKey.Exists(name));
        }
        finally
        {
            TransientClientKey.Sweep(name);
        }
    }

    /// <summary>The recipe for ticket 3.3: a mismatched pair is rejected, and no container with the private key stays.</summary>
    [Fact]
    public void A_key_that_does_not_fit_the_certificate_gives_null_and_no_container()
    {
        var name = NewContainerName();
        try
        {
            Assert.Null(TransientClientKey.Create(NewPair(ClientSubject).Certificate, NewPair(ClientSubject).Key, name));
            Assert.False(CngKey.Exists(name));
        }
        finally
        {
            TransientClientKey.Sweep(name);
        }
    }

    [Fact]
    public void A_key_that_does_not_fit_the_certificate_leaves_the_container_that_has_the_name()
    {
        var name = NewContainerName();
        using var key = NewKey(NewPair(ClientSubject), name);
        var before = PublicBlob(name);

        Assert.Null(TransientClientKey.Create(NewPair(ClientSubject).Certificate, NewPair(ClientSubject).Key, name));

        Assert.Equal(before, PublicBlob(name));
    }

    /// <summary>A name without the prefix can be a key of another program. The name here is not in the store, so a missing check deletes nothing.</summary>
    [Fact]
    public void A_name_without_the_prefix_is_refused()
    {
        var name = $"Other.{Guid.NewGuid():N}";
        var pair = NewPair(ClientSubject);

        Assert.Throws<ArgumentException>(() => TransientClientKey.Sweep(name));
        Assert.Throws<ArgumentException>(() => TransientClientKey.Create(pair.Certificate, pair.Key, name)?.Dispose());
    }

    /// <summary>Windows can refuse the delete. The key must not look deleted then: the next Dispose tries again.</summary>
    [Fact]
    public void Dispose_that_cannot_delete_the_container_throws_and_the_next_one_deletes_it()
    {
        var name = NewContainerName();
        var key = NewKey(NewPair(ClientSubject), name);
        try
        {
            using (new FileStream(ContainerFile(name), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.ThrowsAny<CryptographicException>(key.Dispose);
                Assert.True(CngKey.Exists(name));
            }

            key.Dispose();
            Assert.False(CngKey.Exists(name));
        }
        finally
        {
            TransientClientKey.Sweep(name);
        }
    }

    /// <summary>The time limit of ticket 3.3 can end a request while the host is silent.</summary>
    [Fact]
    public async Task A_cancelled_request_leaves_no_container_and_the_next_one_connects()
    {
        var name = NewContainerName();
        var pair = NewPair(ClientSubject);
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        using (var key = NewKey(pair, name))
        {
            await using var silent = new LoopbackTlsServer(server.Certificate, key.Certificate, answers: false);
            using var client = Client(key.Certificate, server.Certificate, SslProtocols.None);
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            var request = client.GetStringAsync(silent.ServerInfo, cancel.Token);
            await TestWait.UntilAsync(
                () => silent.Events.Contains(LoopbackTlsServer.RequestEvent),
                () => "The server got no request. Events: " + string.Join(", ", silent.Events),
                ct: Ct);

            await cancel.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        }

        Assert.False(CngKey.Exists(name));
        using var again = NewKey(pair, name);
        await using var host = new LoopbackTlsServer(server.Certificate, again.Certificate);
        using var next = Client(again.Certificate, server.Certificate, SslProtocols.None);
        Assert.Equal(LoopbackTlsServer.Body, await next.GetStringAsync(host.ServerInfo, Ct));
    }

    /// <summary>
    /// The stop of the test server can come at each point of its accept loop, also between two accepts. The rounds do not force that point; they show
    /// that a stop right after a connection does not throw and does not hang.
    /// </summary>
    [Fact]
    public async Task The_test_server_stops_while_connections_come()
    {
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        for (var round = 0; round < 50; round++)
        {
            var host = new LoopbackTlsServer(server.Certificate, server.Certificate);
            using var first = new TcpClient();
            using var second = new TcpClient();
            await first.ConnectAsync(IPAddress.Loopback, host.ServerInfo.Port, Ct);
            await second.ConnectAsync(IPAddress.Loopback, host.ServerInfo.Port, Ct);
            await host.DisposeAsync();
        }
    }

    /// <summary>A crash can leave a container, and ticket 3.3 uses one fixed name: a new key must replace the old one.</summary>
    [Fact]
    public async Task A_new_key_replaces_a_container_that_has_the_name()
    {
        var name = NewContainerName();
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        using (var leftover = NewKey(NewPair(ClientSubject), name))
        {
            using var key = NewKey(NewPair(ClientSubject), name);
            await using var host = new LoopbackTlsServer(server.Certificate, key.Certificate);
            using var client = Client(key.Certificate, server.Certificate, SslProtocols.None);

            Assert.Equal(LoopbackTlsServer.Body, await client.GetStringAsync(host.ServerInfo, Ct));
        }

        Assert.False(CngKey.Exists(name));
    }

    /// <summary>
    /// The next round of ticket 3.3 makes the container again in the same process, with the same name and certificate, after the last one was deleted.
    /// .NET keeps TLS credentials for a certificate, so this must be a fact and not a guess. A real host can let a session resume, so both cases run.
    /// </summary>
    [Theory]
    [InlineData(SslProtocols.Tls12, false)]
    [InlineData(SslProtocols.Tls13, false)]
    [InlineData(SslProtocols.Tls12, true)]
    [InlineData(SslProtocols.Tls13, true)]
    public async Task The_same_name_and_certificate_connect_again_after_Dispose(SslProtocols protocol, bool allowResume)
    {
        var name = NewContainerName();
        var pair = NewPair(ClientSubject);
        using var server = NewKey(NewPair(ServerSubject), NewContainerName());
        using var expected = X509Certificate2.CreateFromPem(pair.Certificate);
        await using var host = new LoopbackTlsServer(server.Certificate, expected, protocol, allowResume: allowResume);

        for (var round = 1; round <= 3; round++)
        {
            using var key = NewKey(pair, name);
            using var client = Client(key.Certificate, server.Certificate, protocol);
            Assert.Equal(LoopbackTlsServer.Body, await client.GetStringAsync(host.ServerInfo, Ct));
        }

        Assert.False(CngKey.Exists(name));
    }

    internal static string NewContainerName() => $"MediaStation.Test.{Guid.NewGuid():N}";

    private static byte[] PublicBlob(string name)
    {
        using var container = CngKey.Open(name);
        return container.Export(CngKeyBlobFormat.GenericPublicBlob);
    }

    internal static string ContainerFile(string name)
    {
        using var container = CngKey.Open(name);
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Crypto", "Keys", container.UniqueName!);
    }

    /// <summary>A self-signed certificate and its RSA key as PEM text.</summary>
    internal static (string Certificate, string Key) NewPair(string subject, int keySize = 2048)
    {
        using var rsa = RSA.Create(keySize);
        var request = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));
        return (certificate.ExportCertificatePem(), rsa.ExportPkcs8PrivateKeyPem());
    }

    // The client of the product, with a limit so that a test that fails does not hang.
    private static HttpClient Client(X509Certificate2? clientCertificate, X509Certificate2 serverCertificate, SslProtocols protocols)
    {
        var client = MoonlightHttps.CreateClient(clientCertificate, serverCertificate.RawData, protocols);
        client.Timeout = TestWait.HangGuard;
        return client;
    }

    internal static TransientClientKey NewKey((string Certificate, string Key) pair, string name) =>
        TransientClientKey.Create(pair.Certificate, pair.Key, name) ?? throw new InvalidOperationException("The test pair has no RSA key.");

    private static Task ConnectionEndedAsync(LoopbackTlsServer host) => TestWait.UntilAsync(
        () => host.Events.Contains(LoopbackTlsServer.EndEvent),
        () => "The server did not end the connection. Events: " + string.Join(", ", host.Events),
        ct: Ct);

    private static bool Holds(byte[] file, byte[] number) =>
        file.AsSpan().IndexOf(number) >= 0 || file.AsSpan().IndexOf(Enumerable.Reverse(number).ToArray()) >= 0;
}
