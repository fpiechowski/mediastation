using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text;
using System.Text.Json;
using MediaStation.App.Hosts.Catalog;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using ActionMessage = MediaStation.Core.Contracts.Action;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// The real reader of <c>list --csv</c> behind the Moonlight catalog (AD-29), ticket 3.11: a fake run of the program, real cover files in a temporary folder
/// and the outputs of <c>tests/fixtures/moonlight/</c> for Sunshine and Vibepollo (E03-REQ-21). All names, titles and ids are made up.
/// </summary>
public sealed class MoonlightListReaderTests : IDisposable
{
    private const string Uuid = "00000000-0000-4000-8000-000000000001";
    private const string Exe = @"C:\TEST-MOONLIGHT\Moonlight.exe";
    private const string Header = "Name, ID, HDR Support, App Collection Game, Hidden, Direct Launch, Boxart URL";

    private static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(1250)!;

    private readonly string _data = Directory.CreateTempSubdirectory("ms-reader-").FullName;
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];
    private readonly ConcurrentQueue<MoonlightCli.MoonlightLaunch> _launches = [];
    private readonly RecordingLog _log = new();
    private readonly FakeStoreReader _store = new();
    private readonly FakeTimeProvider _time = new(OrchestratorTestSupport.T0);
    private readonly List<IDisposable> _owned = [];
    private Func<CancellationToken, Task<MoonlightListProcess.Output>>? _run;
    private byte[] _output = [];
    private int _exitCode;
    private bool _exists = true;
    private long _cmdId;

    private static string Host => MoonlightComputer.HostIdOf(Uuid);

    private string Memory => Path.Combine(_data, "moonlight-catalog.json");

    private string Images => Path.Combine(_data, "images");

    private string Boxart => Path.Combine(_data, "Moonlight Game Streaming Project", "Moonlight", "cache", "boxart", Uuid);

    public void Dispose()
    {
        _owned.ForEach(owned => owned.Dispose());
        Directory.Delete(_data, recursive: true);
    }

    // L1, C1, C5, E03-REQ-21
    [Theory]
    [InlineData("sunshine", new[] { 1001, 1002, 1003, 1004, 1005, 1006 })]
    [InlineData("vibepollo", new[] { 1002, 1001, 1003, 1004, 1005, 1006 })]
    public void The_list_of_each_host_gives_its_games_with_their_covers_and_a_second_read_adds_no_file(string set, int[] ids)
    {
        foreach (var id in Enumerable.Range(1001, 6))
        {
            Cover($"{id}.png", TestPng.Of((byte)(id - 1000)));
        }

        _output = Fixture(set, "list.csv");
        var catalog = Catalog();

        var first = Read(catalog);
        var files = Files();
        var second = Read(catalog);

        Assert.Equal(MoonlightGamesStatus.Ok, first.Status);
        Assert.Equal(ids, first.Games.Select(game => game.Id));
        Assert.All(first.Games, game => Assert.Equal($"TEST-GAME-{game.Id - 1000}", game.Title.TrimStart('?')));
        Assert.All(first.Games, game => Assert.NotNull(game.Cover));
        Assert.Equal(6, files.Length);
        Assert.Equal(first.Games, second.Games);
        Assert.Equal(files, Files());
        var saved = Assert.Single(_log.Entries, entry => entry.Msg == "moonlightCoversSaved");
        Assert.Equal((Host, 6, 21L), ((string)saved.Data!["appId"]!, (int)saved.Data["count"]!, (long)saved.Data["averageBytes"]!));
        Assert.DoesNotContain(_log.Entries, entry => entry.Msg is "moonlightCoversMissing" or "moonlightListRowsSkipped" or "moonlightGamesReadFailed");

        Assert.Equal(2, _launches.Count);
        Assert.All(_launches, launch =>
        {
            Assert.Equal((Exe, @"C:\TEST-MOONLIGHT"), (launch.Exe, launch.WorkingDirectory));
            Assert.Equal(["list", Uuid, "--csv"], launch.Args);
        });
    }

    // M3: the store knows the character that the code page loses.
    [Fact]
    public void A_title_that_the_client_cannot_write_stays_the_known_one()
    {
        _output = Fixture("vibepollo", "list.csv");
        var catalog = Catalog();
        ReadStore(catalog, new MoonlightGame(1002, "\u200BTEST-GAME-2"));

        var read = Read(catalog);

        Assert.Equal("\u200BTEST-GAME-2", Assert.Single(read.Games, game => game.Id == 1002).Title);
        Assert.Equal("\u200BTEST-GAME-2", Assert.Single(Remembered(), game => game.Id == 1002).Title);

        // The known title sets the place: U+200B comes after the letters, and the `?` of the client before them.
        Assert.Equal([1001, 1003, 1004, 1005, 1006, 1002], read.Games.Select(game => game.Id));
        Assert.Equal([1001, 1003, 1004, 1005, 1006, 1002], Remembered().Select(game => game.Id));
    }

    // L4 and C1: the path has Polish letters and spaces, as they are or as %20.
    [Fact]
    public void Polish_letters_and_spaces_of_the_path_and_the_title_stay()
    {
        var folder = Path.Combine(_data, "zażółć gęś");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "1.png"), TestPng.Of(1));
        File.WriteAllBytes(Path.Combine(folder, "2.png"), TestPng.Of(2));
        _output = Csv(
            Row(1, "TEST zażółć", Url(Path.Combine(folder, "1.png"))),
            Row(2, "TEST źdźbło", Url(Path.Combine(folder, "2.png")).Replace(" ", "%20", StringComparison.Ordinal)));

        var read = Read(Catalog());

        Assert.Equal(["TEST zażółć", "TEST źdźbło"], read.Games.Select(game => game.Title));
        Assert.All(read.Games, game => Assert.NotNull(game.Cover));
    }

    // L5
    [Fact]
    public void Bad_lines_between_good_ones_give_one_warning_with_their_number()
    {
        _output = Csv(
            Row(1, "TEST-GAME-1", ""),
            "\"TEST-SECRET\",,true,false,false,false,\"\"",
            "\"TEST-SECRET\",two,true,false,false,false,\"\"",
            "\"TEST-SECRET,9,true,false,false,false,\"\"",
            Row(2, "TEST-GAME-2", ""));

        var read = Read(Catalog());

        Assert.Equal([1, 2], read.Games.Select(game => game.Id));
        var warning = Assert.Single(_log.Entries, entry => entry.Msg == "moonlightListRowsSkipped");
        Assert.Equal((LogLevel.Warn, Host, 3), (warning.Level, (string)warning.Data!["appId"]!, (int)warning.Data["count"]!));
        AssertNoSecret();
    }

    // L6
    [Theory]
    [InlineData(1, "\"TEST-SECRET\",1", "exitCode")]
    [InlineData(0, "", "empty")]
    [InlineData(0, "TEST-SECRET could not be reached", "noHeader")]
    [InlineData(0, "Name, ID\r\n\"TEST-SECRET\",", "noRow")]
    public void A_bad_answer_fails_with_its_code_and_keeps_the_games(int exitCode, string output, string reason)
    {
        _output = Csv(Row(1, "TEST-GAME-1", ""));
        var catalog = Catalog();
        Read(catalog);
        (_exitCode, _output) = (exitCode, Ansi.GetBytes(output));

        var failed = Read(catalog);

        Assert.Equal(MoonlightGamesStatus.Failed, failed.Status);
        Assert.Equal([1], Remembered().Select(game => game.Id));
        var entry = Failure();
        Assert.Equal((LogLevel.Warn, Host, reason), (entry.Level, (string)entry.Data!["appId"]!, (string)entry.Data["reason"]!));
        Assert.Equal(reason == "exitCode" ? 1 : null, entry.Data.GetValueOrDefault("exitCode"));
        AssertNoSecret();
    }

    // L7
    [Fact]
    public void The_header_alone_leaves_no_game()
    {
        _output = Csv(Row(1, "TEST-GAME-1", ""));
        var catalog = Catalog();
        Read(catalog);
        _output = Csv();

        var read = Read(catalog);

        Assert.Equal((MoonlightGamesStatus.Ok, 0), (read.Status, read.Games.Count));
        Assert.Empty(Remembered());
    }

    // L8
    [Fact]
    public void A_list_that_does_not_end_in_30_seconds_is_cancelled()
    {
        using var started = new ManualResetEventSlim();
        var running = CancellationToken.None;
        _run = token =>
        {
            running = token;
            started.Set();
            return new TaskCompletionSource<MoonlightListProcess.Output>().Task;
        };
        var catalog = Catalog();
        var cmdId = ++_cmdId;
        catalog.ReadGames(new ReadMoonlightGames(cmdId, Host));
        Assert.True(started.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        _time.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(MoonlightGamesStatus.Failed, Next<MoonlightGamesRead>().Status);
        Assert.Equal("timeout", Failure().Data!["reason"]);
        Assert.True(running.IsCancellationRequested, "the token of the process is not cancelled");
    }

    // The process of the list also gets the end of MediaStation, which is no failed read.
    [Fact]
    public void The_end_of_MediaStation_cancels_a_running_list()
    {
        using var started = new ManualResetEventSlim();
        var running = CancellationToken.None;
        _run = token =>
        {
            running = token;
            started.Set();
            return new TaskCompletionSource<MoonlightListProcess.Output>().Task;
        };
        var catalog = Catalog();
        catalog.ReadGames(new ReadMoonlightGames(++_cmdId, Host));
        Assert.True(started.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        catalog.Dispose();

        Assert.Equal(MoonlightGamesStatus.Failed, Next<MoonlightGamesRead>().Status);
        Assert.True(running.IsCancellationRequested, "the token of the process is not cancelled");
        Assert.DoesNotContain(_log.Entries, entry => entry.Msg == "moonlightGamesReadFailed");
    }

    // As production makes the reader: the real check of the file and the real process, in the folder of the program and without the variables of MediaStation.
    [Fact]
    public async Task Without_a_given_run_the_reader_starts_the_program_with_its_arguments_folder_and_environment()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_data, "TEST MOONLIGHT")).FullName;
        var program = Path.Combine(folder, "Moonlight.cmd");
        var variable = "MEDIASTATION_TEST_" + Guid.NewGuid().ToString("N");
        File.WriteAllText(Path.Combine(folder, "here.txt"), "");
        File.WriteAllText(
            program,
            $"@echo off\r\nif not exist here.txt exit /b 8\r\nif defined {variable} exit /b 9\r\necho Name, ID\r\necho \"%*\",7\r\n");
        Environment.SetEnvironmentVariable(variable, "1");
        try
        {
            var games = await new MoonlightListReader(() => program, _log).ReadAsync(Uuid, TestContext.Current.CancellationToken);

            var game = Assert.Single(games);
            Assert.Equal((7, $"list {Uuid} --csv"), (game.Id, game.Title));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    // L9
    [Theory]
    [InlineData(false, "clientNotFound")]
    [InlineData(true, "Win32Exception")]
    public void A_program_that_is_not_there_or_does_not_start_fails(bool exists, string reason)
    {
        _exists = exists;
        _run = _ => throw new Win32Exception("TEST-SECRET");

        var read = Read(Catalog());

        Assert.Equal(MoonlightGamesStatus.Failed, read.Status);
        Assert.Equal(reason, Failure().Data!["reason"]);
        Assert.Equal(exists ? 1 : 0, _launches.Count);
        AssertNoSecret();
    }

    // C2 (DW-637)
    [Fact]
    public void A_cover_that_is_no_local_file_keeps_the_known_one_and_does_not_stop_the_next_covers()
    {
        var good = Enumerable.Range(1, 6).Select(n => Url(Cover($"{n}.png", TestPng.Of((byte)n)))).ToList();
        string[] bad =
        [
            "qrc:/res/no_app_image.png",
            Url(Path.Combine(Boxart, "missing.png")),
            "http://192.0.2.1/1.png",
            "file://test-server/share/1.png",
        ];
        _output = Csv([.. Enumerable.Range(1, 6).Select(n => Row(n, $"TEST-GAME-{n}", n <= 4 ? bad[n - 1] : good[n - 1]))]);
        var catalog = Catalog();

        var first = Read(catalog);

        Assert.Equal([false, false, false, false, true, true], first.Games.Select(game => game.Cover is not null));
        var missing = Assert.Single(_log.Entries, entry => entry.Msg == "moonlightCoversMissing");
        Assert.Equal((LogLevel.Info, Host, 4), (missing.Level, (string)missing.Data!["appId"]!, (int)missing.Data["count"]!));

        _output = Csv([.. Enumerable.Range(1, 6).Select(n => Row(n, $"TEST-GAME-{n}", good[n - 1]))]);
        var all = Read(catalog);
        _output = Csv([.. Enumerable.Range(1, 6).Select(n => Row(n, $"TEST-GAME-{n}", n <= 4 ? bad[n - 1] : good[n - 1]))]);

        Assert.Equal(all.Games, Read(catalog).Games);
        Assert.All(all.Games, game => Assert.NotNull(game.Cover));
        AssertNoSecret();
    }

    // C2: a share, another host, the network and a resource of the client give no function to read, so nothing is opened there.
    [Fact]
    public async Task An_address_that_is_no_local_file_gives_no_cover_to_read()
    {
        string[] addresses =
        [
            "qrc:/res/no_app_image.png",
            "http://192.0.2.1/1.png",
            "file://test-server/share/1.png",
            "file:////test-server/share/1.png",
        ];
        _output = Csv([.. addresses.Select((address, index) => Row(index + 1, $"TEST-GAME-{index + 1}", address))]);

        var games = await Reader(Ansi).ReadAsync(Uuid, TestContext.Current.CancellationToken);

        Assert.Equal(addresses.Length, games.Count);
        Assert.All(games, game => Assert.Null(game.Cover));
    }

    // Production gives no code page: the reader takes the ANSI page of the system. The two letters have the same bytes in 1250 and 1252.
    [Fact]
    public async Task Without_a_given_code_page_the_output_is_read_with_the_ansi_page_of_the_system()
    {
        _output = MoonlightListCsv.AnsiEncoding().GetBytes(Ansi.GetString(Csv([Row(1, "TEST-é-ó", "qrc:/res/no_app_image.png")])));

        var games = await Reader(encoding: null).ReadAsync(Uuid, TestContext.Current.CancellationToken);

        Assert.Equal("TEST-é-ó", Assert.Single(games).Title);
    }

    // C3 (DW-638): the reader itself leaves a file over the limit, and the client can have the file open for its write.
    [Fact]
    public async Task A_file_over_the_limit_is_not_read_and_a_file_that_the_client_has_open_is()
    {
        var large = Cover("1.png", []);
        using (var file = File.OpenWrite(large))
        {
            file.SetLength(MoonlightCovers.MaxBytes + 1L);
        }

        var open = Cover("2.png", TestPng.Of(2));
        _output = Csv(Row(1, "TEST-GAME-1", Url(large)), Row(2, "TEST-GAME-2", Url(open)));
        var games = await Reader(Ansi).ReadAsync(Uuid, TestContext.Current.CancellationToken);
        using var client = new FileStream(open, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);

        Assert.Null(await games[0].Cover!(TestContext.Current.CancellationToken));
        Assert.Equal(TestPng.Of(2), await games[1].Cover!(TestContext.Current.CancellationToken));
    }

    // C3 (DW-638); "cut" is what a kill of the client during its write can leave.
    [Theory]
    [InlineData("page")]
    [InlineData("tooLarge")]
    [InlineData("cut")]
    [InlineData("empty")]
    public void A_file_that_is_no_cover_is_not_written_and_the_known_cover_stays(string content)
    {
        var file = Cover("1.png", TestPng.Of(1));
        _output = Csv(Row(1, "TEST-GAME-1", Url(file)));
        var catalog = Catalog();
        var known = Assert.Single(Read(catalog).Games).Cover;
        Assert.NotNull(known);
        var files = Files();
        File.WriteAllBytes(file, content switch
        {
            "page" => Encoding.ASCII.GetBytes("<html><body>error</body></html>"),
            "tooLarge" => TestPng.OfLength(MoonlightCovers.MaxBytes + 1),
            "cut" => TestPng.Of(1, 2, 3)[..^1],
            _ => [],
        });

        Assert.Equal(known, Assert.Single(Read(catalog).Games).Cover);
        Assert.Equal(files, Files());
        Assert.Equal(1, Assert.Single(_log.Entries, entry => entry.Msg == "moonlightCoversMissing").Data!["count"]);
    }

    // C4 (DW-638)
    [Fact]
    public void A_png_of_exactly_10_MB_and_a_jpeg_are_written()
    {
        var png = Cover("1.png", TestPng.OfLength(MoonlightCovers.MaxBytes));
        var jpeg = Cover("2.png", [0xFF, 0xD8, 0xFF, 0xE0, 1, 2]);
        _output = Csv(Row(1, "TEST-GAME-1", Url(png)), Row(2, "TEST-GAME-2", Url(jpeg)));

        var read = Read(Catalog());

        Assert.All(read.Games, game => Assert.NotNull(game.Cover));
        Assert.Equal(2, Files().Length);
    }

    // F1 and F2: a failed list leaves the games of the store, or of the last read when the store gives none.
    [Theory]
    [InlineData(true, new[] { 3 })]
    [InlineData(false, new[] { 1, 2 })]
    public void A_failed_list_leaves_the_games_of_the_store_before_those_of_the_last_read(bool storeHasGames, int[] ids)
    {
        _output = Csv(Row(1, "TEST-GAME-1", ""), Row(2, "TEST-GAME-2", ""));
        var catalog = Catalog();
        Read(catalog);
        var store = ReadStore(catalog, storeHasGames ? [new MoonlightGame(3, "TEST-GAME-3")] : []);
        _exitCode = 1;

        var failed = Read(catalog);

        Assert.Equal(MoonlightGamesStatus.Failed, failed.Status);
        Assert.Equal(ids, Assert.Single(store.Computers).Games.Select(game => game.Id));
        Assert.Equal(ids, Remembered().Select(game => game.Id));
    }

    // D1
    [Fact]
    public void The_denied_list_of_Vibepollo_keeps_the_games()
    {
        _output = Csv(Row(1, "TEST-GAME-1", ""));
        var catalog = Catalog();
        Read(catalog);
        _output = Fixture("vibepollo", "list-denied.csv");

        var read = Read(catalog);

        Assert.Equal((MoonlightGamesStatus.Denied, 0), (read.Status, read.Games.Count));
        Assert.Equal([1], Remembered().Select(game => game.Id));
    }

    // E03-REQ-05: the text of the error stream of a real process reaches no log entry.
    [Fact]
    public void The_error_stream_of_the_program_reaches_no_log_entry()
    {
        var script = Path.Combine(_data, "list.cmd");
        File.WriteAllText(script, "@echo off\r\necho TEST-SECRET 192.0.2.7 1>&2\r\nexit /b 3\r\n");
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        _run = token => MoonlightListProcess.RunAsync(new MoonlightCli.MoonlightLaunch(cmd, ["/d", "/c", script], null, []), token);

        var read = Read(Catalog());

        Assert.Equal(MoonlightGamesStatus.Failed, read.Status);
        Assert.Equal(("exitCode", 3), ((string)Failure().Data!["reason"]!, (int)Failure().Data!["exitCode"]!));
        AssertNoSecret();
    }

    // E03-REQ-20: the list, the stream, the quit and the adoption name the computer with the same text, also for a uuid in capitals in the store.
    [Fact]
    public void The_list_the_stream_the_quit_and_the_adoption_get_the_same_argument()
    {
        const string Capitals = "0000000A-0000-4000-8000-00000000000B";
        var expected = Capitals.ToLowerInvariant();
        var hostId = MoonlightComputer.HostIdOf(Capitals);
        _output = Csv(Row(1001, "TEST-GAME-1", ""));
        _store.Result = () => StoreRead.Ok([new StoredComputer(Capitals, "TEST-PC-1", [], true, [])]);
        var catalog = Catalog(CatalogMemory.Empty);
        var sent = new List<Command>();
        var orchestrator = Orchestrator([]);

        OrchestratorResult Step(IOrchestratorMessage message)
        {
            var result = orchestrator.Handle(message);
            sent.AddRange(result.Commands);
            foreach (var command in result.Commands)
            {
                switch (command)
                {
                    case ReadMoonlightStore store:
                        catalog.ReadStore(store);
                        Step(Next<MoonlightStoreRead>());
                        break;
                    case ReadMoonlightGames games:
                        catalog.ReadGames(games);
                        Step(Next<MoonlightGamesRead>());
                        break;
                    case AskMoonlightComputers ask:
                        Step(new MoonlightComputerRead(ask.CmdId, hostId, true, RunningGame.None));
                        break;
                }
            }

            return result;
        }

        Step(new OrchestratorStarted());
        Step(new ViewChanged(ShellView.Computer, HostId: hostId));
        Step(new LaunchGame("r-1", hostId, 1001));
        var session = sent.OfType<StartApp>().Last().AppId;
        var entry = Assert.IsType<MoonlightApp>(Assert.Single(sent.OfType<SetAppRegistry>().Last().Entries, app => app.Id == session));
        Step(new AppWindowAttached(session, 0x33, 5000, Adopted: false));
        Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1000));
        Step(new EndGame("e-1", hostId, 1001));
        var quit = Assert.Single(sent.OfType<QuitGame>());

        // As after a restart of MediaStation: the computers of the memory are in the config.
        var restarted = Orchestrator([.. MoonlightCatalogFile.Load(Memory, _log).Computers.Select(computer => computer.ToComputer(Images))]);
        var probe = Assert.Single(restarted.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>(), probe => probe.Games.Count > 0);
        var game = Assert.Single(probe.Games);

        Assert.Equal(expected, Assert.Single(_launches).Args[1]);
        Assert.Equal(expected, entry.Host);
        Assert.Equal(expected, quit.Host);
        Assert.Equal(expected, game.Uuid);
        var stream = MoonlightCli.BuildLaunch(Exe, entry, []).Args;
        var line = $"\"{Exe}\" " + string.Join(' ', stream.Select(argument => $"\"{argument}\""));
        Assert.True(MoonlightCli.IsStreamOf(line, game.Uuid, game.Title), "the adoption does not know the line of the stream");
    }

    private static CoreOrchestrator Orchestrator(IReadOnlyList<MoonlightComputer> computers) => new(
        new LoadedConfig(
            new AppsConfig([new MoonlightApp("moonlight-app", AppCategory.Game, "Moonlight", "moonlight.png")]),
            new InputConfig([], []),
            new Settings())
        {
            InternalMoonlightAppId = "moonlight-app",
            Computers = computers,
        },
        new FakeTimeProvider(OrchestratorTestSupport.T0),
        moonlightCatalog: true);

    private void AssertNoSecret()
    {
        var texts = _log.Entries.Select(entry => entry.Msg + " " + JsonSerializer.Serialize(entry.Data)).ToList();
        foreach (var secret in new[] { "SECRET", "TEST-GAME", _data.Replace('\\', '/'), Path.GetFileName(_data), "192.0.2." })
        {
            Assert.All(texts, text => Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static string Url(string path) => "file:///" + path.Replace('\\', '/');

    private static string Row(int id, string title, string url) => $"\"{title}\",{id},true,false,false,false,\"{url}\"";

    private static byte[] Csv(params string[] rows) => Ansi.GetBytes(string.Join("\r\n", [Header, .. rows]) + "\r\n");

    private string Cover(string name, byte[] content)
    {
        Directory.CreateDirectory(Boxart);
        var path = Path.Combine(Boxart, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    // The client writes the ANSI bytes of the code page, so a character outside it comes as `?`.
    private byte[] Fixture(string set, string name)
    {
        var path = Path.Combine(RepoRoot(), "tests", "fixtures", "moonlight", set, name);
        var text = File.ReadAllText(path).ReplaceLineEndings("\r\n").Replace("{{boxart}}", Boxart.Replace('\\', '/'), StringComparison.Ordinal);
        return Ansi.GetBytes(text);
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }

    private MoonlightListReader Reader(Encoding? encoding) => new(
        () => Exe,
        _log,
        (launch, token) =>
        {
            _launches.Enqueue(launch);
            return _run?.Invoke(token) ?? Task.FromResult(new MoonlightListProcess.Output(_exitCode, _output));
        },
        path => _exists && path == Exe,
        encoding);

    private MoonlightCatalog Catalog(CatalogMemory? memory = null)
    {
        var reader = Reader(Ansi);
        memory ??= new CatalogMemory(CatalogMemory.CurrentSchemaVersion, true, [new RememberedComputer(Uuid, "TEST-PC-1", true, false, false, [], [])]);
        var catalog = new MoonlightCatalog(_store, Memory, memory, _posted.Add, _log, new FakeMoonlightHttps(), _time, reader, Images);
        _owned.Add(catalog);
        return catalog;
    }

    private MoonlightGamesRead Read(MoonlightCatalog catalog)
    {
        var cmdId = ++_cmdId;
        catalog.ReadGames(new ReadMoonlightGames(cmdId, Host));
        var read = Next<MoonlightGamesRead>();
        Assert.Equal((cmdId, Host), (read.CmdId, read.HostId));
        return read;
    }

    private MoonlightStoreRead ReadStore(MoonlightCatalog catalog, params MoonlightGame[] games)
    {
        _store.Result = () => StoreRead.Ok([new StoredComputer(Uuid, "TEST-PC-1", [], true, games)]);
        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        return Next<MoonlightStoreRead>();
    }

    private LogEntry Failure() => Assert.Single(_log.Entries, entry => entry.Msg == "moonlightGamesReadFailed");

    private IReadOnlyList<MoonlightGame> Remembered() => Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).Games;

    private string[] Files() => Directory.Exists(Images) ? [.. Directory.GetFiles(Images).Select(Path.GetFileName).Order()!] : [];

    private T Next<T>()
        where T : IOrchestratorMessage =>
        _posted.TryTake(out var message, (int)TestWait.HangGuard.TotalMilliseconds, TestContext.Current.CancellationToken)
            ? Assert.IsType<T>(message)
            : throw new TimeoutException("The catalog posted nothing.");

    private sealed class FakeStoreReader : IMoonlightStoreReader
    {
        public Func<StoreRead> Result { get; set; } = () => StoreRead.Ok([]);

        public StoreRead Read() => Result();
    }
}
