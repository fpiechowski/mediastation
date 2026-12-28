using System.Collections.Concurrent;
using System.Text;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The games of the Moonlight catalog adapter (AD-29) with a fake reader of the list, a temporary data folder and no network. All names, titles and ids are
/// made up.
/// </summary>
public sealed class MoonlightCatalogGamesTests : IDisposable
{
    private const string Uuid = "00000000-0000-4000-8000-000000000001";

    private readonly string _data = Directory.CreateTempSubdirectory("ms-games-").FullName;
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];
    private readonly RecordingLog _log = new();
    private readonly FakeGamesReader _reader = new();
    private readonly FakeStoreReader _store = new();
    private readonly FakeTimeProvider _time = new(OrchestratorTestSupport.T0);
    private readonly List<IDisposable> _owned = [];
    private long _cmdId;

    private string Memory => Path.Combine(_data, "moonlight-catalog.json");

    private string Images => Path.Combine(_data, "images");

    private static string Host => MoonlightComputer.HostIdOf(Uuid);

    public void Dispose()
    {
        _owned.ForEach(owned => owned.Dispose());
        Directory.Delete(_data, recursive: true);
    }

    [Fact]
    public void A_second_read_of_the_same_list_adds_and_removes_no_file()
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A"), Listed(2, "B")];

        var first = Read(catalog);
        var files = Files();
        var second = Read(catalog);
        _reader.Games = [Listed(1, "A")];
        var fewer = Read(catalog);

        Assert.Equal(MoonlightGamesStatus.Ok, first.Status);
        Assert.Equal(2, files.Length);
        Assert.Equal(first.Games, second.Games);
        Assert.All(first.Games, game => Assert.NotNull(game.Cover));
        Assert.Equal([1], fewer.Games.Select(game => game.Id));
        Assert.Equal(files, Files());
    }

    [Fact]
    public void The_new_covers_give_one_log_entry_with_their_number_and_average_size()
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A"), Listed(2, "BBB"), Listed(3, "A")];

        Read(catalog);
        Read(catalog);

        var entry = Assert.Single(_log.Entries, entry => entry.Msg == "moonlightCoversSaved");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal((Host, 2, 10L), ((string)entry.Data!["appId"]!, (int)entry.Data["count"]!, (long)entry.Data["averageBytes"]!));
    }

    [Fact]
    public void A_cover_that_fails_or_cannot_be_written_is_no_cover()
    {
        var catalog = Catalog();
        _reader.Games =
        [
            new(1, "TEST-GAME-1", false, _ => throw new IOException("secret")),
            new(2, "TEST-GAME-2", false, _ => Task.FromResult<byte[]?>(null)),
            new(3, "TEST-GAME-3", false, null),
        ];

        var read = Read(catalog);

        Assert.Equal(MoonlightGamesStatus.Ok, read.Status);
        Assert.All(read.Games, game => Assert.Null(game.Cover));

        File.WriteAllText(Images, "not a folder");
        _reader.Games = [Listed(4, "D")];
        Assert.Null(Assert.Single(Read(catalog).Games).Cover);
    }

    [Fact]
    public void A_cover_that_does_not_come_keeps_the_known_one()
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A")];
        var known = Assert.Single(Read(catalog).Games).Cover;
        Assert.NotNull(known);
        _reader.Games = [new(1, "TEST-GAME-1", false, _ => throw new IOException("secret"))];

        Assert.Equal(known, Assert.Single(Read(catalog).Games).Cover);
        Assert.Equal(known, Assert.Single(Remembered()).Cover);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_known_cover_stays_when_the_limit_of_the_read_ends_its_download(bool readerEndsWithNothing)
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A")];
        var known = Assert.Single(Read(catalog).Games).Cover;
        Assert.NotNull(known);
        using var asked = new ManualResetEventSlim();
        _reader.Games = [Hanging(1, asked, readerEndsWithNothing)];
        catalog.ReadGames(new ReadMoonlightGames(++_cmdId, Host));
        Assert.True(asked.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        _time.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(known, Assert.Single(Next<MoonlightGamesRead>().Games).Cover);
        Assert.Equal(known, Assert.Single(Remembered()).Cover);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_end_of_MediaStation_during_a_download_leaves_the_memory_as_it_was(bool readerEndsWithNothing)
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A"), Listed(2, "B")];
        Read(catalog);
        var before = File.ReadAllBytes(Memory);
        using var asked = new ManualResetEventSlim();
        _reader.Games = [Hanging(1, asked, readerEndsWithNothing), new(3, "TEST-GAME-3", false, null)];
        catalog.ReadGames(new ReadMoonlightGames(++_cmdId, Host));
        Assert.True(asked.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        catalog.Dispose();

        Assert.Equal(MoonlightGamesStatus.Failed, Next<MoonlightGamesRead>().Status);
        Assert.Equal(before, File.ReadAllBytes(Memory));
        Assert.DoesNotContain(_log.Entries, entry => entry.Msg == "moonlightGamesReadFailed");
    }

    [Fact]
    public void A_game_that_Moonlight_hides_keeps_its_mark_in_the_answer_and_in_the_memory()
    {
        var catalog = Catalog();
        _reader.Games = [new(1, "TEST-GAME-1", true, null), new(2, "TEST-GAME-2", false, null)];

        Assert.Equal([true, false], Read(catalog).Games.Select(game => game.Hidden));
        Assert.Equal([true, false], Remembered().Select(game => game.Hidden));
    }

    [Fact]
    public void A_cover_that_never_comes_ends_at_the_limit_of_the_read()
    {
        var catalog = Catalog();
        using var asked = new ManualResetEventSlim();
        _reader.Games =
        [
            new(1, "TEST-GAME-1", false, _ =>
            {
                asked.Set();
                return new TaskCompletionSource<byte[]?>().Task;
            }),
        ];
        var cmdId = ++_cmdId;
        catalog.ReadGames(new ReadMoonlightGames(cmdId, Host));
        Assert.True(asked.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        _time.Advance(TimeSpan.FromSeconds(30));

        var read = Next<MoonlightGamesRead>();
        Assert.Equal((cmdId, MoonlightGamesStatus.Ok), (read.CmdId, read.Status));
        Assert.Null(Assert.Single(read.Games).Cover);
    }

    [Fact]
    public void The_entry_114514_denies_the_list_and_keeps_the_remembered_games()
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A")];
        Read(catalog);
        _reader.Games = [Listed(114514, "X")];

        var denied = Read(catalog);

        Assert.Equal((MoonlightGamesStatus.Denied, 0), (denied.Status, denied.Games.Count));
        Assert.Equal([1], Remembered().Select(game => game.Id));
    }

    [Fact]
    public void A_failed_read_keeps_the_memory_and_logs_only_the_type()
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A")];
        Read(catalog);
        _reader.Error = new InvalidOperationException("TEST-GAME-SECRET 192.0.2.1");

        var failed = Read(catalog);

        Assert.Equal(MoonlightGamesStatus.Failed, failed.Status);
        Assert.Equal([1], Remembered().Select(game => game.Id));
        var entry = Assert.Single(_log.Entries, entry => entry.Msg == "moonlightGamesReadFailed");
        Assert.Equal((LogLevel.Warn, Host, "InvalidOperationException"), (entry.Level, (string)entry.Data!["appId"]!, (string)entry.Data["reason"]!));
    }

    [Fact]
    public void A_read_ends_after_30_seconds_with_a_timeout()
    {
        var catalog = Catalog();
        _reader.Hang = true;
        var cmdId = ++_cmdId;
        catalog.ReadGames(new ReadMoonlightGames(cmdId, Host));
        Assert.True(_reader.Started.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        _time.Advance(TimeSpan.FromSeconds(29));
        Assert.False(_posted.TryTake(out _, 100, TestContext.Current.CancellationToken));
        _time.Advance(TimeSpan.FromSeconds(1));

        var read = Next<MoonlightGamesRead>();
        Assert.Equal((cmdId, MoonlightGamesStatus.Failed), (read.CmdId, read.Status));
        Assert.Equal("timeout", Assert.Single(_log.Entries, entry => entry.Msg == "moonlightGamesReadFailed").Data!["reason"]);
    }

    [Fact]
    public void Without_a_reader_of_games_the_answer_says_so_and_an_unknown_computer_fails()
    {
        var none = Catalog(reader: false);
        Assert.Equal(MoonlightGamesStatus.NoReader, Read(none).Status);

        var cmdId = ++_cmdId;
        Catalog().ReadGames(new ReadMoonlightGames(cmdId, "host-unknown"));
        Assert.Equal(MoonlightGamesStatus.Failed, Next<MoonlightGamesRead>().Status);
    }

    [Fact]
    public void A_cover_goes_to_core_only_while_its_file_is_there_and_comes_back_with_it()
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A")];
        var cover = Assert.Single(Read(catalog).Games).Cover!;
        var path = Path.Combine(Images, cover);
        var bytes = File.ReadAllBytes(path);
        File.Delete(path);

        var restarted = MoonlightCatalogFile.Load(Memory, _log);
        Assert.Null(Assert.Single(Assert.Single(restarted.Computers).ToComputer(Images).Games).Cover);
        Assert.Null(Assert.Single(Assert.Single(ReadStore(catalog).Computers).Games).Cover);

        File.WriteAllBytes(path, bytes);
        Assert.Equal(cover, Assert.Single(Assert.Single(ReadStore(catalog).Computers).Games).Cover);
    }

    [Theory]
    [InlineData("..\\x.png")]
    [InlineData("sub/x.png")]
    [InlineData("C:\\x.png")]
    [InlineData("")]
    public void A_cover_name_with_a_path_goes_nowhere(string name)
    {
        Directory.CreateDirectory(Path.Combine(Images, "sub"));
        File.WriteAllText(Path.Combine(_data, "x.png"), "x");
        File.WriteAllText(Path.Combine(Images, "sub", "x.png"), "x");

        Assert.Null(MoonlightCovers.Present(Images, name));
    }

    [Fact]
    public void A_list_of_the_store_takes_the_known_covers_and_an_empty_one_keeps_the_games()
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A"), Listed(2, "B")];
        var covers = Read(catalog).Games.ToDictionary(game => game.Id, game => game.Cover);

        var renamed = Assert.Single(ReadStore(catalog, new MoonlightGame(2, "TEST-GAME-2b"), new MoonlightGame(114514, "TEST-DENIED"), new MoonlightGame(3, "TEST-GAME-3")).Computers);
        var empty = Assert.Single(ReadStore(catalog).Computers);

        Assert.Equal([new MoonlightGame(2, "TEST-GAME-2b", Cover: covers[2]), new MoonlightGame(3, "TEST-GAME-3")], renamed.Games);
        Assert.Equal(renamed.Games, empty.Games);
        Assert.Equal(2, Files().Length);
    }

    [Fact]
    public void The_memory_of_version_1_without_the_new_fields_still_reads()
    {
        File.WriteAllText(Memory, $$"""{"schemaVersion":1,"everListed":true,"computers":[{"uuid":"{{Uuid}}","name":"TEST-PC-1","paired":true,"leading":false,"sawRunningGame":false,"addresses":[],"games":[{"id":1,"title":"TEST-GAME-1"}]}]}""");

        var game = Assert.Single(Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).Games);

        Assert.Equal(new MoonlightGame(1, "TEST-GAME-1"), game);
    }

    // M1 and M2: the list knows no hidden game, so the store sets and removes the mark.
    [Fact]
    public void A_game_that_the_store_hides_stays_hidden_until_the_store_shows_it()
    {
        var catalog = Catalog();
        ReadStore(catalog, new MoonlightGame(1, "TEST-GAME-1", Hidden: true));
        _reader.Games = [new(1, "TEST-GAME-1", false, null)];

        Assert.True(Assert.Single(Read(catalog).Games).Hidden);
        Assert.True(Assert.Single(Remembered()).Hidden);

        ReadStore(catalog, new MoonlightGame(1, "TEST-GAME-1"));

        Assert.False(Assert.Single(Read(catalog).Games).Hidden);
        Assert.False(Assert.Single(Remembered()).Hidden);
    }

    // M3 and M4: the code page of the client loses a character that `stream` needs.
    [Theory]
    [InlineData("TEST-GAME-1\u200B", "TEST-GAME-1?", "TEST-GAME-1\u200B")]
    [InlineData("TEST-GAME-1", "TEST-GAME-2", "TEST-GAME-2")]
    public void The_known_title_stays_only_when_the_code_page_explains_the_listed_one(string known, string listed, string expected)
    {
        var catalog = Catalog();
        ReadStore(catalog, new MoonlightGame(1, known));
        _reader.Games = [new(1, listed, false, null)];

        Assert.Equal(expected, Assert.Single(Read(catalog).Games).Title);
        Assert.Equal(expected, Assert.Single(Remembered()).Title);
    }

    // M5: as Moonlight sorts its window: by the title in small letters, ordinal and stable.
    [Fact]
    public void The_games_come_in_the_order_of_Moonlight()
    {
        var catalog = Catalog();
        _reader.Games =
        [
            new(1, "test-game-c", false, null),
            new(2, "TEST-GAME-B", false, null),
            new(5, "TEST-game-a", false, null),
            new(3, "test-GAME-a", false, null),
            new(4, "TEST-GAME-_", false, null),
        ];

        var read = Read(catalog);

        Assert.Equal([4, 5, 3, 2, 1], read.Games.Select(game => game.Id));
        Assert.Equal([4, 5, 3, 2, 1], Remembered().Select(game => game.Id));
    }

    // C3 (DW-638): a page of an error or a content over 10 MB is not written, and the known cover stays.
    [Theory]
    [InlineData("page")]
    [InlineData("tooLarge")]
    [InlineData("empty")]
    public void A_content_that_is_no_cover_is_not_written_and_the_known_cover_stays(string content)
    {
        var catalog = Catalog();
        _reader.Games = [Listed(1, "A")];
        var known = Assert.Single(Read(catalog).Games).Cover;
        Assert.NotNull(known);
        var files = Files();
        var bytes = content switch
        {
            "page" => Encoding.ASCII.GetBytes("<html>error</html>"),
            "tooLarge" => Png(MoonlightCovers.MaxBytes + 1),
            _ => [],
        };
        _reader.Games = [new(1, "TEST-GAME-1", false, _ => Task.FromResult<byte[]?>(bytes))];

        Assert.Equal(known, Assert.Single(Read(catalog).Games).Cover);
        Assert.Equal(files, Files());
        Assert.Equal(1, Assert.Single(_log.Entries, entry => entry.Msg == "moonlightCoversMissing").Data!["count"]);
    }

    // C4: exactly 10 MB and the signature of JPEG.
    [Fact]
    public void A_cover_of_10_MB_and_a_jpeg_are_written()
    {
        var catalog = Catalog();
        _reader.Games =
        [
            new(1, "TEST-GAME-1", false, _ => Task.FromResult<byte[]?>(Png(MoonlightCovers.MaxBytes))),
            new(2, "TEST-GAME-2", false, _ => Task.FromResult<byte[]?>([0xFF, 0xD8, 0xFF, 0xDB, 1])),
        ];

        var read = Read(catalog);

        Assert.All(read.Games, game => Assert.NotNull(game.Cover));
        Assert.Equal(2, Files().Length);
        Assert.DoesNotContain(_log.Entries, entry => entry.Msg == "moonlightCoversMissing");
    }

    private static byte[] Png(int length)
    {
        var bytes = new byte[length];
        byte[] signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        signature.CopyTo(bytes, 0);
        return bytes;
    }

    // A PNG by its signature, with the text of `picture` as its content.
    private static ListedGame Listed(int id, string picture) =>
        new(id, $"TEST-GAME-{id}", false, _ => Task.FromResult<byte[]?>([.. Png(8), .. Encoding.ASCII.GetBytes(picture)]));

    // A cover whose download never ends: it ignores the limit, or it ends at the limit with no picture and no exception.
    private static ListedGame Hanging(int id, ManualResetEventSlim asked, bool endsWithNothing) =>
        new(id, $"TEST-GAME-{id}", false, async cancel =>
        {
            var end = new TaskCompletionSource<byte[]?>();
            if (endsWithNothing)
            {
                cancel.Register(() => end.TrySetResult(null));
            }

            asked.Set();
            return await end.Task;
        });

    private string[] Files() => Directory.Exists(Images) ? [.. Directory.GetFiles(Images).Select(Path.GetFileName).Order()!] : [];

    private IReadOnlyList<MoonlightGame> Remembered() => Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).Games;

    private MoonlightCatalog Catalog(bool reader = true)
    {
        var memory = new CatalogMemory(CatalogMemory.CurrentSchemaVersion, true, [new RememberedComputer(Uuid, "TEST-PC-1", true, false, false, [], [])]);
        var catalog = new MoonlightCatalog(_store, Memory, memory, _posted.Add, _log, new FakeMoonlightHttps(), _time, reader ? _reader : null, Images);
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

    private T Next<T>()
        where T : IOrchestratorMessage =>
        _posted.TryTake(out var message, (int)TestWait.HangGuard.TotalMilliseconds, TestContext.Current.CancellationToken)
            ? Assert.IsType<T>(message)
            : throw new TimeoutException("The catalog posted nothing.");

    private sealed class FakeGamesReader : IMoonlightGamesReader
    {
        public IReadOnlyList<ListedGame> Games { get; set; } = [];

        public Exception? Error { get; set; }

        public bool Hang { get; set; }

        public ManualResetEventSlim Started { get; } = new();

        public async Task<IReadOnlyList<ListedGame>> ReadAsync(string uuid, CancellationToken cancel)
        {
            Started.Set();
            if (Hang)
            {
                await Task.Delay(Timeout.Infinite, CancellationToken.None);
            }

            return Error is null ? Games : throw Error;
        }
    }

    private sealed class FakeStoreReader : IMoonlightStoreReader
    {
        public Func<StoreRead> Result { get; set; } = () => StoreRead.Ok([]);

        public StoreRead Read() => Result();
    }
}
