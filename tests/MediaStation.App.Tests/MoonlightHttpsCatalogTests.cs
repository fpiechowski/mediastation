using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Tests;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.App.Tests;

/// <summary>
/// The running game over HTTPS (ticket 3.3; AD-29) with the real catalog, the real key container and computers on the loopback over HTTP and HTTPS. Every
/// test that reads a reply runs on the fixtures of Sunshine and of Vibepollo (E03-REQ-21). All keys and certificates are made at run time, each test has
/// its own container names, and no test data is of a real computer. After each test no log entry, no posted message and no file of the data folder holds
/// the key, a certificate, the name or the address (E03-REQ-05).
/// </summary>
public sealed class MoonlightHttpsCatalogTests : IAsyncDisposable
{
    private const string Uuid1 = "00000000-0000-4000-8000-000000000001";
    private const string Uuid2 = "00000000-0000-4000-8000-000000000002";
    private const string Name = "TEST-PC-1";
    private const string Address = "127.0.0.1";

    private readonly string _data = Directory.CreateTempSubdirectory("ms-https-").FullName;
    private readonly Channel<IOrchestratorMessage> _posted = Channel.CreateUnbounded<IOrchestratorMessage>();
    private readonly List<string> _postedTexts = [];
    private readonly RecordingLog _log = new();
    private readonly FakeReader _reader = new();
    private readonly List<IDisposable> _owned = [];
    private readonly List<IAsyncDisposable> _servers = [];
    private readonly string _container = MoonlightHttpsSpikeTests.NewContainerName();
    private readonly (string Certificate, string Key) _client = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ClientSubject);
    private readonly (string Certificate, string Key) _server = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ServerSubject);
    private readonly TransientClientKey _serverKey;
    private long _cmdId;

    public MoonlightHttpsCatalogTests()
    {
        _serverKey = MoonlightHttpsSpikeTests.NewKey(_server, MoonlightHttpsSpikeTests.NewContainerName());
        _reader.Result = () => StoreRead.Ok([], new StoredClient(_client.Certificate, _client.Key));
    }

    public static TheoryData<string> Sets => ["sunshine", "vibepollo"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Memory => Path.Combine(_data, "data", "moonlight-catalog.json");

    public async ValueTask DisposeAsync()
    {
        try
        {
            _owned.ForEach(owned => owned.Dispose());
            foreach (var server in _servers)
            {
                await server.DisposeAsync();
            }

            AssertNothingLeaked();
        }
        finally
        {
            _serverKey.Dispose();
            TransientClientKey.Sweep(_container);
            Directory.Delete(_data, recursive: true);
        }
    }

    // E03-REQ-12 a
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task The_game_of_https_wins_and_the_server_saw_only_serverinfo(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port));

        var read = await AskAsync(catalog, Uuid1);

        Assert.True(read.Answered);
        Assert.Equal(RunningGame.Of(7), read.Game);
        Assert.False(CngKey.Exists(_container));
        Assert.Equal(["https"], Sources());
        Assert.Equal(["appId", "source"], Assert.Single(SourceEntries()).Data!.Keys);
        Assert.Equal($"host-{Uuid1}", Assert.Single(SourceEntries()).Data!["appId"]);
        Assert.All(http.RequestLines.Concat(tls.RequestLines), line => Assert.Equal("GET /serverinfo HTTP/1.1", line));
        Assert.Single(tls.RequestLines);
        Assert.Equal(X509Certificate2.CreateFromPem(_client.Certificate).RawData, Assert.Single(tls.SeenClientCertificates));
    }

    // E03-REQ-12: the tile of the computer says "in game" when only HTTPS knows the game.
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task The_snapshot_of_the_orchestrator_has_the_computer_on_with_its_game(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "idle"), tls.Port);
        _reader.Result = () => StoreRead.Ok([Stored(Uuid1, http.Port) with { Games = [new MoonlightGame(7, "TEST-GAME-1")] }], Client());
        var catalog = Catalog(CatalogMemory.Empty);
        var orchestrator = new CoreOrchestrator(
            new LoadedConfig(new AppsConfig([]), new InputConfig([], []), new Settings()), new FakeTimeProvider(), moonlightCatalog: true);
        ShellSnapshot? snapshot = null;

        async Task RunAsync(IOrchestratorMessage message)
        {
            var result = orchestrator.Handle(message);
            snapshot = result.Snapshot ?? snapshot;
            foreach (var command in result.Commands)
            {
                switch (command)
                {
                    case ReadMoonlightStore store:
                        catalog.ReadStore(store);
                        await RunAsync(await NextAsync());
                        break;
                    case AskMoonlightComputers ask:
                        catalog.Ask(ask);
                        await RunAsync(await NextAsync());
                        break;
                }
            }
        }

        await RunAsync(new OrchestratorStarted());
        await RunAsync(new ViewChanged(ShellView.Home, AppCategory.Game));

        var computer = Assert.Single(snapshot!.Apps, app => app.AppId == $"host-{Uuid1}").Computer!;
        Assert.Equal(ComputerState.On, computer.State);
        Assert.Equal("TEST-GAME-1", computer.Game?.Title);
    }

    // E03-REQ-12 b
    [Theory]
    [InlineData("sunshine", "sunshine", "idle")]
    [InlineData("vibepollo", "vibepollo", "idle")]
    [InlineData("sunshine", "sunshine", "running")]
    [InlineData("vibepollo", "sunshine", "running")]
    public async Task A_zero_over_https_is_no_game_also_after_a_game_over_http(string set, string httpSet, string httpReply)
    {
        var tls = Tls(Fixture(set, "https-idle"));
        var http = Http(Fixture(httpSet, httpReply), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port));

        var read = await AskAsync(catalog, Uuid1);

        // The member of the HTTPS reply decides, not the one of HTTP: the last row has a Sunshine reply over HTTP.
        Assert.Equal(set == "vibepollo" ? RunningGame.NoneOwn : RunningGame.None, read.Game);
        Assert.Equal(["https"], Sources());
        Assert.False(CngKey.Exists(_container));
    }

    // E03-REQ-12 c
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task A_server_with_another_certificate_gets_no_request(string set)
    {
        var other = MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ServerSubject);
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "idle"), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port) with { ServerCertificatePem = other.Certificate });

        var read = await AskAsync(catalog, Uuid1);

        Assert.True(read.Answered);
        Assert.Equal(RunningGame.Unknown, read.Game);
        Assert.Equal(["serverCertificate"], Sources());
        Assert.False(CngKey.Exists(_container));
        await EndedAsync(tls);
        Assert.Empty(tls.RequestLines);
        Assert.DoesNotContain(LoopbackTlsServer.RequestEvent, tls.Events);
    }

    // E03-REQ-12 c: with no certificate of the server there is no connection and no container. The name is one that Windows refuses, so an attempt to make
    // the container would say keyStore.
    [Theory]
    [InlineData("sunshine", null)]
    [InlineData("vibepollo", "")]
    [InlineData("sunshine", "not a certificate")]
    [InlineData("vibepollo", "-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----\n")]
    public async Task Without_a_readable_server_certificate_there_is_no_connection(string set, string? certificate)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var catalog = await ReadCatalogAsync(
            Stored(Uuid1, http.Port) with { ServerCertificatePem = certificate }, container: RefusedName());

        var read = await AskAsync(catalog, Uuid1);

        Assert.Equal(FallbackOfRunning(set), read.Game);
        Assert.Equal(["serverCertificate"], Sources());
        Assert.Empty(tls.Events);
    }

    // E03-REQ-12 d
    [Theory]
    [InlineData("sunshine", false, false)]
    [InlineData("vibepollo", false, false)]
    [InlineData("sunshine", true, false)]
    [InlineData("vibepollo", false, true)]
    public async Task Without_a_certificate_or_a_key_the_value_of_http_stays(string set, bool emptyCertificate, bool emptyKey)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var client = emptyCertificate ? new StoredClient("", _client.Key) : emptyKey ? new StoredClient(_client.Certificate, "") : null;
        _reader.Result = () => StoreRead.Ok([Stored(Uuid1, http.Port)], client);
        var catalog = Catalog(CatalogMemory.Empty);
        await ReadStoreAsync(catalog);

        var read = await AskAsync(catalog, Uuid1);

        Assert.True(read.Answered);
        Assert.Equal(FallbackOfRunning(set), read.Game);
        Assert.Equal(["noKey"], Sources());
        Assert.Empty(tls.Events);
        Assert.False(CngKey.Exists(_container));
    }

    // E03-REQ-12 e
    [Theory]
    [InlineData("sunshine", "ec")]
    [InlineData("vibepollo", "bad")]
    [InlineData("sunshine", "mismatch")]
    [InlineData("vibepollo", "badCertificate")]
    [InlineData("sunshine", "publicKey")]
    [InlineData("vibepollo", "publicKey")]
    public async Task A_key_that_cannot_be_used_makes_no_container_and_no_connection(string set, string kind)
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var fitting = X509Certificate2.CreateFromPem(_client.Certificate);
        var client = kind switch
        {
            "publicKey" => new StoredClient(_client.Certificate, fitting.GetRSAPublicKey()!.ExportSubjectPublicKeyInfoPem()),
            "ec" => new StoredClient(_client.Certificate, ec.ExportECPrivateKeyPem()),
            "bad" => new StoredClient(_client.Certificate, "not a key"),
            "mismatch" => new StoredClient(_client.Certificate, MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ClientSubject).Key),
            _ => new StoredClient("not a certificate", _client.Key),
        };
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        _reader.Result = () => StoreRead.Ok([Stored(Uuid1, http.Port)], client);
        var catalog = Catalog(CatalogMemory.Empty);
        await ReadStoreAsync(catalog);

        var read = await AskAsync(catalog, Uuid1);

        Assert.Equal(FallbackOfRunning(set), read.Game);
        Assert.Equal(["keyRejected"], Sources());
        Assert.Empty(tls.Events);
        Assert.False(CngKey.Exists(_container));
    }

    // E03-REQ-12 f
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task An_error_of_the_windows_key_store_keeps_the_value_of_http(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port), container: RefusedName());

        var read = await AskAsync(catalog, Uuid1);

        Assert.True(read.Answered);
        Assert.Equal(FallbackOfRunning(set), read.Game);
        Assert.Equal(["keyStore"], Sources());
        Assert.Empty(tls.Events);
    }

    // E03-REQ-12 g
    [Theory]
    [InlineData("sunshine", "closedPort")]
    [InlineData("vibepollo", "closedPort")]
    [InlineData("sunshine", "brokenHandshake")]
    [InlineData("vibepollo", "brokenHandshake")]
    [InlineData("sunshine", "refusedClient")]
    public async Task A_connection_that_fails_keeps_the_value_of_http(string set, string kind)
    {
        using var broken = new BrokenServer();
        var port = kind switch
        {
            "closedPort" => ClosedPort(),
            "brokenHandshake" => broken.Port,
            _ => Tls(Fixture(set, "https-running"), expected: MoonlightHttpsSpikeTests.NewPair(MoonlightHttpsSpikeTests.ClientSubject).Certificate).Port,
        };
        var http = Http(Fixture(set, "running"), port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port));

        var read = await AskAsync(catalog, Uuid1);

        Assert.True(read.Answered);
        Assert.Equal(FallbackOfRunning(set), read.Game);
        Assert.Equal(["connect"], Sources());
        Assert.False(CngKey.Exists(_container));
    }

    // E03-REQ-12 h
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task A_bad_reply_keeps_the_value_of_http(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var other = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port));
        var good = Text(Fixture(set, "https-running"));

        (int Status, string? Location, byte[] Reply)[] replies =
        [
            (500, null, Fixture(set, "https-running")),
            (200, null, Fixture(set, "https-refused")),
            (200, null, Bytes(good.Replace("<currentgame>7</currentgame>", "", StringComparison.Ordinal))),
            (200, null, Bytes(good.Replace(">7</currentgame>", ">busy</currentgame>", StringComparison.Ordinal))),
            (200, null, Bytes("<root status_code=\"200\"><uniqueid>")),
            (200, null, [.. Fixture(set, "https-running"), .. new byte[64 * 1024]]),
            (200, null, Fixture(set, "https-running", Uuid2)),
            (302, $"https://{Address}:{other.Port}/serverinfo", []),
        ];

        foreach (var (status, location, reply) in replies)
        {
            (tls.Status, tls.Location, tls.Reply) = (status, location, reply);
            var requests = tls.RequestLines.Count;

            var read = await AskAsync(catalog, Uuid1);

            Assert.True(read.Answered);
            Assert.Equal(FallbackOfRunning(set), read.Game);
            Assert.Equal(requests + 1, tls.RequestLines.Count);
            Assert.False(CngKey.Exists(_container));
        }

        Assert.Equal(["response"], Sources());
        Assert.Empty(other.Events);
    }

    // E03-REQ-12 i: the fake clock drives both limits. The server sees the end of the connection at once, also while the TLS handshake waits.
    [Theory]
    [InlineData("sunshine", false)]
    [InlineData("vibepollo", false)]
    [InlineData("sunshine", true)]
    [InlineData("vibepollo", true)]
    public async Task A_silent_https_server_ends_at_five_seconds_from_the_start_of_the_read(string set, bool silentHandshake)
    {
        var time = new FakeTimeProvider();
        var tls = Tls(Fixture(set, "https-running"), answers: false, silentHandshake: silentHandshake);
        var http = Http(Fixture(set, "running"), tls.Port);
        http.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port), time: time);

        catalog.Ask(new AskMoonlightComputers(++_cmdId, [MoonlightComputer.HostIdOf(Uuid1)]));
        await UntilAsync(() => !http.RequestLines.IsEmpty, "no HTTP request");
        time.Advance(TimeSpan.FromSeconds(1.9));
        http.Hold.SetResult();
        var reached = silentHandshake ? LoopbackTlsServer.HelloEvent : LoopbackTlsServer.RequestEvent;
        await UntilAsync(() => tls.Events.Contains(reached), "the HTTPS connection did not come: " + string.Join(", ", tls.Events));

        time.Advance(TimeSpan.FromSeconds(3.0));
        await Task.Delay(200, Ct);
        Assert.False(_posted.Reader.TryPeek(out _), "an answer before the limit of 5 s");
        Assert.DoesNotContain(LoopbackTlsServer.EndEvent, tls.Events);

        time.Advance(TimeSpan.FromSeconds(0.1));
        var clock = Stopwatch.StartNew();
        var read = Assert.IsType<MoonlightComputerRead>(await NextAsync());

        Assert.True(read.Answered);
        Assert.Equal(FallbackOfRunning(set), read.Game);
        Assert.Equal(["timeout"], Sources());
        Assert.False(CngKey.Exists(_container));
        await EndedAsync(tls);
        // Without the end of the socket .NET keeps a started handshake for about 5 s.
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(4));
    }

    // E03-REQ-12 j
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task A_computer_that_is_not_paired_or_does_not_answer_gets_no_https(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var unpaired = Http(Fixture(set, "running"), tls.Port);
        var silent = Http(Fixture(set, "running", Uuid2), tls.Port);
        silent.Status = 500;
        var catalog = await ReadCatalogAsync(Stored(Uuid1, unpaired.Port) with { Paired = false }, Stored(Uuid2, silent.Port));

        var first = await AskAsync(catalog, Uuid1);
        var second = await AskAsync(catalog, Uuid2);

        Assert.True(first.Answered);
        Assert.Equal(FallbackOfRunning(set), first.Game);
        Assert.False(second.Answered);
        Assert.Empty(tls.Events);
        Assert.Empty(SourceEntries());
    }

    // INV-8: the build without a reader of the store opens no HTTPS connection and writes no entry.
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task A_build_without_a_reader_opens_no_https_connection(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var catalog = Catalog(MemoryOf(Stored(Uuid1, http.Port)), reader: false);

        var read = await AskAsync(catalog, Uuid1);

        Assert.True(read.Answered);
        Assert.Equal(FallbackOfRunning(set), read.Game);
        Assert.Empty(tls.Events);
        Assert.Empty(_log.Entries);
    }

    // E03-REQ-12 k
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task The_log_tells_the_way_only_at_the_first_read_and_at_each_change(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port));

        await AskAsync(catalog, Uuid1);
        tls.Status = 500;
        for (var round = 0; round < 3; round++)
        {
            await AskAsync(catalog, Uuid1);
        }

        Assert.Equal(["https", "response"], Sources());
        Assert.Equal(["appId", "source", "reason"], SourceEntries()[1].Data!.Keys);
        Assert.Equal("http", SourceEntries()[1].Data!["source"]);

        await ReadStoreAsync(catalog, StoreRead.Ok([Stored(Uuid1, http.Port)]));
        await AskAsync(catalog, Uuid1);
        Assert.Equal(["https", "response", "noKey"], Sources());
    }

    // E03-REQ-12 k and E03-REQ-05 e
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task The_end_of_the_application_during_a_question_deletes_the_container_and_logs_nothing(string set)
    {
        var tls = Tls(Fixture(set, "https-running"), answers: false);
        var http = Http(Fixture(set, "running"), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port));
        catalog.Ask(new AskMoonlightComputers(++_cmdId, [MoonlightComputer.HostIdOf(Uuid1)]));
        await UntilAsync(() => tls.Events.Contains(LoopbackTlsServer.RequestEvent), "no HTTPS request");
        Assert.True(CngKey.Exists(_container));

        catalog.Dispose();

        Assert.False(CngKey.Exists(_container));
        Assert.IsType<MoonlightComputerRead>(await NextAsync());
        await EndedAsync(tls);
        Assert.Empty(SourceEntries());
        Assert.False(CngKey.Exists(_container));
    }

    // E03-REQ-12 l
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task A_question_during_the_first_read_of_the_store_waits_for_it_and_a_failed_read_keeps_the_keys(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "idle"), tls.Port);
        using var release = new ManualResetEventSlim();
        _reader.Result = () =>
        {
            release.Wait(TestWait.HangGuard);
            return StoreRead.Ok([Stored(Uuid1, http.Port)], Client());
        };
        var catalog = Catalog(MemoryOf(Stored(Uuid1, http.Port)));

        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        catalog.Ask(new AskMoonlightComputers(++_cmdId, [MoonlightComputer.HostIdOf(Uuid1)]));
        await UntilAsync(() => !http.RequestLines.IsEmpty, "no HTTP request");
        await Task.Delay(200, Ct);
        Assert.Empty(tls.Events);
        Assert.False(_posted.Reader.TryPeek(out _), "an answer before the read of the store ended");
        release.Set();

        IOrchestratorMessage[] messages = [await NextAsync(), await NextAsync()];
        Assert.Equal(RunningGame.Of(7), Assert.Single(messages.OfType<MoonlightComputerRead>()).Game);
        Assert.Equal(["https"], Sources());

        await ReadStoreAsync(catalog, StoreRead.Unreadable(MoonlightStoreError.ReadFailed));
        Assert.Equal(RunningGame.Of(7), (await AskAsync(catalog, Uuid1)).Game);
        Assert.Equal(2, tls.RequestLines.Count);
        Assert.Equal(["https"], Sources());
    }

    // E03-REQ-05 b, and no export of the key and no certificate in a store of the user while the container is there.
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task Two_reads_at_once_share_one_container_that_goes_after_the_second(string set)
    {
        var first = Tls(Fixture(set, "https-running"));
        var second = Tls(Fixture(set, "https-running", Uuid2));
        first.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        second.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var one = Http(Fixture(set, "idle"), first.Port);
        var two = Http(Fixture(set, "idle", Uuid2), second.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, one.Port), Stored(Uuid2, two.Port));

        catalog.Ask(new AskMoonlightComputers(++_cmdId, [MoonlightComputer.HostIdOf(Uuid1), MoonlightComputer.HostIdOf(Uuid2)]));
        await UntilAsync(() => !first.RequestLines.IsEmpty && !second.RequestLines.IsEmpty, "both HTTPS requests did not come");

        using (var key = CngKey.Open(_container))
        {
            Assert.Equal(CngExportPolicies.None, key.ExportPolicy);
            Assert.False(key.IsMachineKey);
        }

        var thumbprint = X509Certificate2.CreateFromPem(_client.Certificate).Thumbprint;
        foreach (var storeName in new[] { StoreName.My, StoreName.CertificateAuthority, StoreName.Root })
        {
            using var store = new X509Store(storeName, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);
            Assert.Empty(store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false));
        }

        first.Hold.SetResult();
        var early = Assert.IsType<MoonlightComputerRead>(await NextAsync());
        Assert.Equal((MoonlightComputer.HostIdOf(Uuid1), RunningGame.Of(7)), (early.HostId, early.Game));
        Assert.True(CngKey.Exists(_container));

        second.Hold.SetResult();
        var late = Assert.IsType<MoonlightComputerRead>(await NextAsync());
        Assert.Equal((MoonlightComputer.HostIdOf(Uuid2), RunningGame.Of(7)), (late.HostId, late.Game));
        Assert.False(CngKey.Exists(_container));

        // E03-REQ-12 k: each computer has its own first entry, and a round with no change adds none.
        await AskAsync(catalog, Uuid1);
        await AskAsync(catalog, Uuid2);
        Assert.Equal(
            [MoonlightComputer.HostIdOf(Uuid1), MoonlightComputer.HostIdOf(Uuid2)],
            SourceEntries().Select(entry => (string)entry.Data!["appId"]!));
    }

    // E03-REQ-12 l: the wait for the read of the store ends with the limit of the computer.
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task A_read_of_the_store_that_hangs_ends_at_the_limit_with_the_value_of_http(string set)
    {
        var time = new FakeTimeProvider();
        var tls = Tls(Fixture(set, "https-running"));

        // A game number over HTTP, also for Vibepollo, so that the memory file tells that the answer of HTTP arrived.
        var http = Http(Fixture(set, "https-running"), tls.Port);
        using var release = new ManualResetEventSlim();
        _reader.Result = () =>
        {
            release.Wait(TestWait.HangGuard);
            return StoreRead.Ok([Stored(Uuid1, http.Port)], Client());
        };
        var catalog = Catalog(MemoryOf(Stored(Uuid1, http.Port)), time: time);
        http.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // The question starts before the read of the store, so its limit of 5 s ends before the one of the read (ticket 3.10, DW-618).
        catalog.Ask(new AskMoonlightComputers(++_cmdId, [MoonlightComputer.HostIdOf(Uuid1)]));
        await UntilAsync(() => !http.RequestLines.IsEmpty, "no HTTP request");
        var readAfter = TimeSpan.FromMilliseconds(500);
        time.Advance(readAfter);
        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        http.Hold.SetResult();
        await UntilAsync(() => File.Exists(Memory), "the answer of HTTP did not arrive");
        time.Advance(MoonlightCatalog.ReadTimeout - readAfter);
        var read = Assert.IsType<MoonlightComputerRead>(await NextAsync());

        Assert.True(read.Answered);
        Assert.Equal(RunningGame.Of(7), read.Game);
        Assert.Equal(["timeout"], Sources());
        Assert.Empty(tls.Events);
        release.Set();
        Assert.IsType<MoonlightStoreRead>(await NextAsync());
    }

    // E03-REQ-05 e: the end of the catalog itself deletes the container, also while a connection that no cancel ends holds it.
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task The_end_of_the_catalog_ends_the_owner_of_the_container(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        var http = Http(Fixture(set, "running"), tls.Port);
        var owner = new MoonlightClientKey(_container, _log);
        var catalog = await ReadCatalogAsync(new MoonlightHttps(owner), Stored(Uuid1, http.Port));
        using var held = owner.Open(_client.Certificate, _client.Key);
        Assert.True(CngKey.Exists(_container));

        catalog.Dispose();

        Assert.False(CngKey.Exists(_container));
    }

    // The connection of the question takes a name, and goes on to the next address of the name when the first one refuses (::1 here). Without the
    // catalog: its limit of HTTP is shorter than the time Windows takes to report a refused connection.
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task The_question_over_https_takes_a_host_name(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        using var https = new MoonlightHttps(new MoonlightClientKey(_container, _log));
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        limit.CancelAfter(TestWait.HangGuard);

        var answer = await https.AskAsync(new MoonlightHttpsQuestion("localhost", tls.Port, Uuid1, _server.Certificate, Client()), limit.Token);

        Assert.Equal(MoonlightHttpsAnswer.Of(7, set == "vibepollo"), answer);
        Assert.False(CngKey.Exists(_container));
    }

    // E03-REQ-05 d
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task A_container_that_cannot_be_deleted_changes_no_result_and_goes_at_the_next_cleanup(string set)
    {
        var tls = Tls(Fixture(set, "https-running"));
        tls.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var http = Http(Fixture(set, "idle"), tls.Port);
        var catalog = await ReadCatalogAsync(Stored(Uuid1, http.Port));
        catalog.Ask(new AskMoonlightComputers(++_cmdId, [MoonlightComputer.HostIdOf(Uuid1)]));
        await UntilAsync(() => !tls.RequestLines.IsEmpty, "no HTTPS request");

        using (new FileStream(MoonlightHttpsSpikeTests.ContainerFile(_container), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            tls.Hold.SetResult();
            Assert.Equal(RunningGame.Of(7), Assert.IsType<MoonlightComputerRead>(await NextAsync()).Game);
            Assert.True(CngKey.Exists(_container));
        }

        var warning = Assert.Single(_log.Entries, entry => entry.Msg == "moonlightKeySweepFailed");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(["at", "code"], warning.Data!.Keys);
        Assert.Equal(("read", "0x80070020"), (warning.Data["at"], warning.Data["code"]));

        Assert.Equal(RunningGame.Of(7), (await AskAsync(catalog, Uuid1)).Game);
        Assert.False(CngKey.Exists(_container));
    }

    // INV-4: whatever the way over HTTPS throws, the computer gets exactly one answer, with what HTTP said.
    [Theory]
    [InlineData("sunshine", false)]
    [InlineData("vibepollo", false)]
    [InlineData("sunshine", true)]
    [InlineData("vibepollo", true)]
    public async Task Any_error_of_the_way_over_https_keeps_the_answer_of_http(string set, bool later)
    {
        var errors = new Exception[] { new InvalidOperationException($"{Name} at {Address}"), new CryptographicException(Name), new ObjectDisposedException(Address) };
        var http = Http(Fixture(set, "running"), 47984);
        var https = new FakeHttps();
        var catalog = await ReadCatalogAsync(https, Stored(Uuid1, http.Port));

        foreach (var error in errors)
        {
            https.Answer = _ => later ? Task.FromException<MoonlightHttpsAnswer>(error) : throw error;

            var read = await AskAsync(catalog, Uuid1);

            Assert.True(read.Answered);
            Assert.Equal(FallbackOfRunning(set), read.Game);
        }

        Assert.Equal(["connect"], Sources());
        Assert.False(_posted.Reader.TryPeek(out _));
    }

    // The question goes to the address that answered over HTTP, and to the HTTPS port of its reply, or to 47984 without one.
    [Theory]
    [MemberData(nameof(Sets))]
    public async Task The_https_question_goes_to_the_address_that_answered_and_to_its_https_port(string set)
    {
        var http = Http(Fixture(set, "idle"), 1234);
        var questions = new List<MoonlightHttpsQuestion>();
        var https = new FakeHttps
        {
            Answer = question =>
            {
                questions.Add(question);
                return Task.FromResult(MoonlightHttpsAnswer.Of(7));
            },
        };
        var computer = Stored(Uuid1, http.Port) with { Addresses = [new("127.0.0.2", http.Port), new(Address, http.Port)] };
        var catalog = await ReadCatalogAsync(https, computer);

        await AskAsync(catalog, Uuid1);
        http.Body = Bytes(Text(Fixture(set, "idle")).Replace("<HttpsPort>47984</HttpsPort>", "", StringComparison.Ordinal));
        await AskAsync(catalog, Uuid1);

        Assert.Equal([(Address, 1234), (Address, 47984)], questions.Select(question => (question.Host, question.Port)));
        Assert.All(questions, question => Assert.Equal((Uuid1, _server.Certificate), (question.Uuid, question.ServerCertificatePem)));
        Assert.All(questions, question => Assert.DoesNotContain(Address, question.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain("BEGIN", Client().ToString(), StringComparison.Ordinal);
    }

    private static byte[] Fixture(string set, string reply, string uuid = Uuid1) => FakeMoonlightHost.Fixture(set, reply, uuid);

    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    // What HTTP says about a running game: Vibepollo gives 0 over HTTP, and its first zero is "unknown".
    private static RunningGame FallbackOfRunning(string set) => set == "sunshine" ? RunningGame.Of(7) : RunningGame.Unknown;

    // Windows refuses a container with such a name, so the creation of the key fails.
    private static string RefusedName() => MoonlightHttpsSpikeTests.NewContainerName() + new string('x', 600);

    private static int ClosedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static Task UntilAsync(Func<bool> condition, string failure) => TestWait.UntilAsync(condition, () => failure, ct: Ct);

    private static Task EndedAsync(LoopbackTlsServer server) =>
        UntilAsync(() => server.Events.Contains(LoopbackTlsServer.EndEvent), "the server did not see the end of the connection");

    private StoredClient Client() => new(_client.Certificate, _client.Key);

    private StoredComputer Stored(string uuid, int port) => new(uuid, Name, [new(Address, port)], true, [], _server.Certificate);

    // A computer over HTTP whose reply gives the HTTPS port.
    private FakeMoonlightHost Http(byte[] reply, int httpsPort)
    {
        var host = new FakeMoonlightHost
        {
            Body = Bytes(Text(reply).Replace("<HttpsPort>47984</HttpsPort>", $"<HttpsPort>{httpsPort}</HttpsPort>", StringComparison.Ordinal)),
        };
        _owned.Add(host);
        return host;
    }

    private LoopbackTlsServer Tls(byte[] reply, bool answers = true, bool silentHandshake = false, string? expected = null)
    {
        var certificate = X509Certificate2.CreateFromPem(expected ?? _client.Certificate);
        var server = new LoopbackTlsServer(_serverKey.Certificate, certificate, answers: answers, silentHandshake: silentHandshake) { Reply = reply };
        _servers.Add(server);
        return server;
    }

    private static CatalogMemory MemoryOf(params StoredComputer[] computers) => new(
        CatalogMemory.CurrentSchemaVersion,
        true,
        computers.Select(c => new RememberedComputer(c.Uuid, c.Name, c.Paired, false, false, c.Addresses, c.Games)).ToArray());

    private MoonlightCatalog Catalog(
        CatalogMemory memory, IMoonlightHttps? https = null, TimeProvider? time = null, bool reader = true, string? container = null)
    {
        var catalog = new MoonlightCatalog(
            reader ? _reader : null,
            Memory,
            memory,
            message => _posted.Writer.TryWrite(message),
            _log,
            https ?? new MoonlightHttps(new MoonlightClientKey(container ?? _container, _log)),
            time);
        _owned.Add(catalog);
        return catalog;
    }

    // A catalog after one good read of the store with these computers.
    private async Task<MoonlightCatalog> ReadCatalogAsync(params StoredComputer[] computers) => await ReadCatalogAsync(null, null, null, computers);

    private Task<MoonlightCatalog> ReadCatalogAsync(StoredComputer computer, TimeProvider? time = null, string? container = null) =>
        ReadCatalogAsync(null, time, container, [computer]);

    private Task<MoonlightCatalog> ReadCatalogAsync(IMoonlightHttps https, StoredComputer computer) => ReadCatalogAsync(https, null, null, [computer]);

    private async Task<MoonlightCatalog> ReadCatalogAsync(IMoonlightHttps? https, TimeProvider? time, string? container, StoredComputer[] computers)
    {
        var catalog = Catalog(CatalogMemory.Empty, https, time, container: container);
        await ReadStoreAsync(catalog, StoreRead.Ok(computers, Client()));
        return catalog;
    }

    private async Task ReadStoreAsync(MoonlightCatalog catalog, StoreRead? read = null)
    {
        if (read is not null)
        {
            _reader.Result = () => read;
        }

        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        Assert.IsType<MoonlightStoreRead>(await NextAsync());
    }

    private async Task<MoonlightComputerRead> AskAsync(MoonlightCatalog catalog, string uuid)
    {
        var cmdId = ++_cmdId;
        catalog.Ask(new AskMoonlightComputers(cmdId, [MoonlightComputer.HostIdOf(uuid)]));
        var read = Assert.IsType<MoonlightComputerRead>(await NextAsync());
        Assert.Equal((cmdId, MoonlightComputer.HostIdOf(uuid)), (read.CmdId, read.HostId));
        return read;
    }

    private async Task<IOrchestratorMessage> NextAsync()
    {
        var message = await _posted.Reader.ReadAsync(Ct).AsTask().WaitAsync(TestWait.HangGuard, Ct);
        _postedTexts.Add(message.ToString()!);
        return message;
    }

    private LogEntry[] SourceEntries() => _log.Entries.Where(entry => entry.Msg == "moonlightGameSource").ToArray();

    // Each entry of the way as one word: "https", or the reason of "http".
    private string[] Sources() => SourceEntries()
        .Select(entry => (string)(entry.Data!.TryGetValue("reason", out var reason) ? reason! : entry.Data["source"]!))
        .ToArray();

    private void AssertNothingLeaked()
    {
        // One line from the middle of each PEM text is enough to find a copy of it.
        string[] keys = [Line(_client.Key), Line(_client.Certificate), Line(_server.Certificate), "PRIVATE KEY", "BEGIN CERTIFICATE"];
        var texts = _log.Entries.Select(entry => entry.Msg + " " + JsonSerializer.Serialize(entry.Data)).Concat(_postedTexts).ToList();
        foreach (var secret in keys.Append(Name).Append(Address).Append(_container))
        {
            Assert.All(texts, text => Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase));
        }

        // The memory holds the name and the address of a computer (ticket 3.2), and never a key or a certificate.
        foreach (var file in Directory.EnumerateFiles(_data, "*", SearchOption.AllDirectories))
        {
            var content = File.ReadAllText(file);
            Assert.All(keys, secret => Assert.DoesNotContain(secret, content, StringComparison.Ordinal));
        }

        static string Line(string pem) => pem.Split('\n')[3].Trim();
    }

    private sealed class FakeReader : IMoonlightStoreReader
    {
        public Func<StoreRead> Result { get; set; } = () => StoreRead.Ok([]);

        public StoreRead Read() => Result();
    }

    private sealed class FakeHttps : IMoonlightHttps
    {
        public Func<MoonlightHttpsQuestion, Task<MoonlightHttpsAnswer>> Answer { get; set; } =
            _ => Task.FromResult(MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.Connect));

        public Task<MoonlightHttpsAnswer> AskAsync(MoonlightHttpsQuestion question, CancellationToken limit) => Answer(question);

        public void Dispose()
        {
        }
    }

    // Takes a connection and closes it at once, so the TLS handshake of the client breaks.
    private sealed class BrokenServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

        public BrokenServer()
        {
            _listener.Start();
            _ = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        using var client = await _listener.AcceptTcpClientAsync();
                    }
                }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException or InvalidOperationException)
                {
                    // The test ended.
                }
            });
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public void Dispose() => _listener.Stop();
    }
}
