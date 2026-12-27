using System.IO;
using System.Security.Cryptography.X509Certificates;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// A client process that the test can kill while its question over HTTPS waits: when <see cref="FolderVariable"/> is set, the exe of this test project
/// asks with the code of the product (the same startup hook as <see cref="SupervisorStandIn"/>). Without the variable it does nothing. The test sets the
/// variable only in the environment of the process that it starts.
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

    private static async Task<int> RunAsync(string folder)
    {
        var target = await File.ReadAllLinesAsync(Path.Combine(folder, TargetFile));
        var url = new Uri(target[0]);
        using var serverCertificate = X509CertificateLoader.LoadCertificateFromFile(Path.Combine(folder, ServerCertificateFile));
        var client = new StoredClient(
            await File.ReadAllTextAsync(Path.Combine(folder, ClientCertificateFile)),
            await File.ReadAllTextAsync(Path.Combine(folder, ClientKeyFile)));

        // The end of this method deletes the container, when the process gets so far.
        using var https = new MoonlightHttps(new MoonlightClientKey(target[1], new RecordingLog()));
        using var limit = new CancellationTokenSource(Guard);
        var question = new MoonlightHttpsQuestion(url.Host, url.Port, "test", serverCertificate.ExportCertificatePem(), client);
        var answer = await https.AskAsync(question, limit.Token);
        return answer.Failure is null ? 0 : 1;
    }
}
