using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// The real reader of the store of Moonlight behind the real catalog (ticket 3.10): a private registry hive with the fixture of the shape of the probe report,
/// and a computer on the loopback over HTTP and HTTPS.
/// </summary>
public sealed class MoonlightStoreCatalogTests : IAsyncDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ms-storecat-").FullName;
    private readonly Channel<IOrchestratorMessage> _posted = Channel.CreateUnbounded<IOrchestratorMessage>();
    private readonly RecordingLog _log = new();
    private readonly List<IDisposable> _owned = [];
    private readonly List<IAsyncDisposable> _servers = [];
    private readonly SetupHive _hive;
    private readonly string _container = MoonlightHttpsSpikeTests.NewContainerName();
    private readonly (string Certificate, string Key) _client = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ClientSubject);
    private readonly (string Certificate, string Key) _server = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ServerSubject);
    private readonly TransientClientKey _serverKey;
    private long _cmdId;

    public MoonlightStoreCatalogTests()
    {
        _hive = new SetupHive(Path.Combine(_folder, "hive.dat"));
        _serverKey = MoonlightHttpsSpikeTests.NewKey(_server, MoonlightHttpsSpikeTests.NewContainerName());
        MoonlightStoreFixture.Write(_hive.Root, _client, _server.Certificate);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Data => Path.Combine(_folder, "data");

    private string Memory => Path.Combine(Data, "moonlight-catalog.json");

    public async ValueTask DisposeAsync()
    {
        try
        {
            _owned.ForEach(owned => owned.Dispose());
            foreach (var server in _servers)
            {
                await server.DisposeAsync();
            }
        }
        finally
        {
            _serverKey.Dispose();
            TransientClientKey.Sweep(_container);
            _hive.Dispose();
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task The_computer_of_the_store_and_its_games_reach_the_port_and_its_game_comes_over_https()
    {
        var tls = Tls(FakeMoonlightHost.Fixture("vibepollo", "https-running"));
        var http = Http(FakeMoonlightHost.Fixture("vibepollo", "idle"), tls.Port);
        PointAt(http.Port);
        var catalog = Catalog();

        var stored = await ReadStoreAsync(catalog);

        Assert.Equal(MoonlightStoreStatus.Ok, stored.Status);
        var computer = Assert.Single(stored.Computers);
        Assert.Equal(($"host-{MoonlightStoreFixture.Uuid}", MoonlightStoreFixture.Name, true), (computer.HostId, computer.Name, computer.Paired));
        Assert.Equal(Enumerable.Range(1, 6).Select(n => new MoonlightGame(1000 + n, $"TEST-GAME-{n}", n == 6)), computer.Games);
        Assert.Equal(0, http.Connections);

        catalog.Ask(new AskMoonlightComputers(++_cmdId, [computer.HostId]));
        var read = Assert.IsType<MoonlightComputerRead>(await NextAsync());

        Assert.Equal((true, RunningGame.Of(7)), (read.Answered, read.Game));
        var source = Assert.Single(_log.Entries, entry => entry.Msg == "moonlightGameSource");
        Assert.Equal("https", source.Data!["source"]);
        Assert.Equal(X509Certificate2.CreateFromPem(_client.Certificate).RawData, Assert.Single(tls.SeenClientCertificates));
        AssertNoSecretInTheDataFolderOrTheLog();
    }

    // E3 (INV-4): an array that is gone is not an empty list.
    [Fact]
    public async Task A_store_that_lost_its_array_is_unreadable_and_the_memory_stays()
    {
        var catalog = Catalog();
        await ReadStoreAsync(catalog);
        var before = File.ReadAllBytes(Memory);
        _hive.Root.DeleteSubKeyTree(MoonlightStoreReader.KeyPath + @"\hosts");

        var read = await ReadStoreAsync(catalog);

        Assert.Equal((MoonlightStoreStatus.Unreadable, (MoonlightStoreError?)MoonlightStoreError.UnknownFormat), (read.Status, read.Error));
        Assert.Empty(read.Computers);
        Assert.Equal(before, File.ReadAllBytes(Memory));
    }

    // E2: a new Moonlight has no array, and MediaStation remembers no computer.
    [Fact]
    public async Task A_new_moonlight_with_no_array_is_an_empty_list()
    {
        _hive.Root.DeleteSubKeyTree(MoonlightStoreReader.KeyPath + @"\hosts");

        var read = await ReadStoreAsync(Catalog());

        Assert.Equal(MoonlightStoreStatus.Ok, read.Status);
        Assert.Empty(read.Computers);
    }

    // The loopback computer is the only address: the address of the documentation range would only run into its time limit.
    private void PointAt(int port)
    {
        using var host = _hive.Root.CreateSubKey(MoonlightStoreReader.KeyPath + @"\hosts\1");
        host.SetValue("localport", port, RegistryValueKind.DWord);
        host.SetValue("remoteaddress", "", RegistryValueKind.String);
    }

    private MoonlightCatalog Catalog()
    {
        var catalog = new MoonlightCatalog(
            new MoonlightStoreReader(_hive.Root, _log, TimeProvider.System),
            Memory,
            MoonlightCatalogFile.Load(Memory, _log),
            message => _posted.Writer.TryWrite(message),
            _log,
            new MoonlightHttps(new MoonlightClientKey(_container, _log)));
        _owned.Add(catalog);
        return catalog;
    }

    private async Task<MoonlightStoreRead> ReadStoreAsync(MoonlightCatalog catalog)
    {
        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        return Assert.IsType<MoonlightStoreRead>(await NextAsync());
    }

    private async Task<IOrchestratorMessage> NextAsync() =>
        await _posted.Reader.ReadAsync(Ct).AsTask().WaitAsync(TestWait.HangGuard, Ct);

    private FakeMoonlightHost Http(byte[] reply, int httpsPort)
    {
        var text = Encoding.UTF8.GetString(reply).Replace("<HttpsPort>47984</HttpsPort>", $"<HttpsPort>{httpsPort}</HttpsPort>", StringComparison.Ordinal);
        var host = new FakeMoonlightHost { Body = Encoding.UTF8.GetBytes(text) };
        _owned.Add(host);
        return host;
    }

    private LoopbackTlsServer Tls(byte[] reply)
    {
        var server = new LoopbackTlsServer(_serverKey.Certificate, X509Certificate2.CreateFromPem(_client.Certificate)) { Reply = reply };
        _servers.Add(server);
        return server;
    }

    private void AssertNoSecretInTheDataFolderOrTheLog()
    {
        string[] lines = [Line(_client.Key), Line(_client.Certificate), Line(_server.Certificate)];

        // JSON writes "+" of a PEM line as an escape.
        string[] keys = [.. lines, .. lines.Select(line => line.Replace("+", "\\u002B", StringComparison.Ordinal)), "PRIVATE KEY", "BEGIN CERTIFICATE"];
        foreach (var file in Directory.EnumerateFiles(Data, "*", SearchOption.AllDirectories))
        {
            var content = File.ReadAllText(file);
            Assert.All(keys, secret => Assert.DoesNotContain(secret, content, StringComparison.Ordinal));
        }

        var entries = _log.Entries.Select(entry => entry.Msg + " " + JsonSerializer.Serialize(entry.Data)).ToList();
        foreach (var secret in keys.Append(MoonlightStoreFixture.Name).Append(MoonlightStoreFixture.LocalAddress).Append("TEST-GAME").Append(_container))
        {
            Assert.All(entries, text => Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase));
        }

        static string Line(string pem) => pem.Split('\n')[3].Trim();
    }
}
