using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// The adapter of the Moonlight catalog (AD-29) with a fake store reader and fake computers on the loopback. Every test that reads a reply runs on the
/// fixtures of Sunshine and of Vibepollo (E03-REQ-21). No test data is of a real computer.
/// </summary>
public sealed class MoonlightCatalogTests : IDisposable
{
    private const string Uuid1 = "00000000-0000-4000-8000-000000000001";
    private const string Uuid2 = "00000000-0000-4000-8000-000000000002";
    private static readonly TimeSpan Patience = TestWait.HangGuard;

    private readonly string _data = Directory.CreateTempSubdirectory("ms-catalog-").FullName;
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];
    private readonly RecordingLog _log = new();
    private readonly FakeReader _reader = new();
    private readonly List<IDisposable> _owned = [];
    private long _cmdId;

    public static TheoryData<string> Sets => ["sunshine", "vibepollo"];

    private string Memory => Path.Combine(_data, "data", "moonlight-catalog.json");

    public void Dispose()
    {
        _owned.ForEach(owned => owned.Dispose());
        Directory.Delete(_data, recursive: true);
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void A_computer_that_answers_gives_its_running_game_as_the_protocol_allows(string set)
    {
        var computer = Fake(set, "running");
        var catalog = Catalog(Stored(Uuid1, computer.Port));

        var running = Ask(catalog, Uuid1);
        computer.Body = FakeMoonlightHost.Fixture(set, "idle");
        var idle = Ask(catalog, Uuid1);

        Assert.True(running.Answered);
        Assert.True(idle.Answered);
        // Vibepollo gives 0 over HTTP also while a game runs, so its zero never means "no game".
        Assert.Equal(set == "sunshine" ? RunningGame.Of(7) : RunningGame.Unknown, running.Game);
        Assert.Equal(set == "sunshine" ? RunningGame.None : RunningGame.Unknown, idle.Game);
        Assert.All(computer.RequestLines, line => Assert.Equal("GET /serverinfo HTTP/1.1", line));
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void A_zero_means_no_game_only_after_the_computer_once_gave_a_game_also_after_a_restart(string set)
    {
        var computer = Fake(set, "idle");
        var catalog = Catalog(Stored(Uuid1, computer.Port));
        Assert.Equal(RunningGame.Unknown, Ask(catalog, Uuid1).Game);

        computer.Body = FakeMoonlightHost.Fixture("sunshine", "running");
        Assert.Equal(RunningGame.Of(7), Ask(catalog, Uuid1).Game);

        computer.Body = FakeMoonlightHost.Fixture(set, "idle");
        var restarted = Catalog(memory: MoonlightCatalogFile.Load(Memory, _log));
        Assert.Equal(RunningGame.None, Ask(restarted, Uuid1).Game);
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void A_reply_without_a_readable_current_game_says_unknown(string set)
    {
        var computer = Fake(set, "idle");
        var catalog = Catalog(Stored(Uuid1, computer.Port));
        var text = Encoding.UTF8.GetString(FakeMoonlightHost.Fixture(set, "idle"));

        foreach (var body in new[] { text.Replace("<currentgame>0</currentgame>", "", StringComparison.Ordinal), text.Replace(">0</currentgame>", ">busy</currentgame>", StringComparison.Ordinal) })
        {
            computer.Body = Encoding.UTF8.GetBytes(body);
            var read = Ask(catalog, Uuid1);
            Assert.True(read.Answered);
            Assert.Equal(RunningGame.Unknown, read.Game);
        }
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void A_bad_reply_is_no_answer(string set)
    {
        var computer = Fake(set, "idle");
        var other = Fake(set, "idle");
        var catalog = Catalog(Stored(Uuid1, computer.Port));
        var good = FakeMoonlightHost.Fixture(set, "idle");

        (int Status, string? Location, byte[] Body)[] replies =
        [
            (500, null, good),
            (302, $"http://127.0.0.1:{other.Port}/serverinfo", []),
            (200, null, Encoding.UTF8.GetBytes("<root status_code=\"200\"><uniqueid>")),
            (200, null, [.. good, .. new byte[64 * 1024]]),
            (200, null, FakeMoonlightHost.Fixture(set, "idle", Uuid2)),
            (200, null, Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(good).Replace("status_code=\"200\"", "status_code=\"401\"", StringComparison.Ordinal))),
        ];

        foreach (var (status, location, body) in replies)
        {
            (computer.Status, computer.Location, computer.Body) = (status, location, body);
            var read = Ask(catalog, Uuid1);
            Assert.False(read.Answered, $"status {status}, {body.Length} bytes");
            Assert.Equal(RunningGame.Unknown, read.Game);
        }

        Assert.Equal(0, other.Connections);
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void A_silent_computer_is_no_answer_after_two_seconds_and_three_of_them_take_one_round(string set)
    {
        var silent = new[] { Fake(set, "idle"), Fake(set, "idle"), Fake(set, "idle") };
        Array.ForEach(silent, computer => computer.Silent = true);
        var uuids = new[] { Uuid1, Uuid2, "00000000-0000-4000-8000-000000000003" };
        var catalog = Catalog(uuids.Select((uuid, i) => Stored(uuid, silent[i].Port)).ToArray());

        var clock = Stopwatch.StartNew();
        var command = new AskMoonlightComputers(++_cmdId, uuids.Select(MoonlightComputer.HostIdOf).ToArray());
        catalog.Ask(command);
        var reads = uuids.Select(_ => Next<MoonlightComputerRead>()).ToArray();

        Assert.All(reads, read => Assert.False(read.Answered));
        Assert.Equal(command.HostIds.Order(), reads.Select(read => read.HostId).Order());
        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(5));
    }

    [Theory]
    [MemberData(nameof(Sets))]
    public void The_first_good_address_of_a_computer_wins(string set)
    {
        var silent = Fake(set, "idle");
        silent.Silent = true;
        var good = Fake(set, "running");
        var computer = new StoredComputer(Uuid1, "TEST-PC-1", [new("127.0.0.1", silent.Port), new("127.0.0.1", good.Port)], true, []);
        var catalog = Catalog(computer);

        var clock = Stopwatch.StartNew();
        var read = Ask(catalog, Uuid1);

        Assert.True(read.Answered);
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1.5));
    }

    // The store gives an IPv6 address with no brackets.
    [Fact]
    public void A_computer_answers_at_its_ipv6_address()
    {
        var computer = new FakeMoonlightHost(System.Net.IPAddress.IPv6Loopback) { Body = FakeMoonlightHost.Fixture("sunshine", "running") };
        _owned.Add(computer);
        var catalog = Catalog(new StoredComputer(Uuid1, "TEST-PC-1", [new("::1", computer.Port)], true, []));

        Assert.True(Ask(catalog, Uuid1).Answered);
    }

    [Fact]
    public void Any_error_of_a_question_is_no_answer_and_each_computer_gets_one_answer()
    {
        // A port out of range throws an error that is neither a network nor an XML error.
        var catalog = Catalog(new StoredComputer(Uuid1, "TEST-PC-1", [new("127.0.0.1", 70000)], true, []));
        Assert.False(Ask(catalog, Uuid1).Answered);

        // A computer that the memory does not know, and one with no address.
        Assert.False(Ask(catalog, Uuid2).Answered);
        var empty = Catalog(new StoredComputer(Uuid1, "TEST-PC-1", [], true, []));
        Assert.False(Ask(empty, Uuid1).Answered);
        Assert.Empty(_posted);
    }

    [Fact]
    public void A_read_of_the_store_keeps_the_order_and_marks_the_first_computers_as_leading()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);

        var first = Read(catalog, Stored(Uuid1, 1), Stored(Uuid2, 2));
        var second = Read(catalog, Stored("00000000-0000-4000-8000-000000000003", 3), Stored(Uuid2, 2));

        Assert.Equal(MoonlightStoreStatus.Ok, first.Status);
        Assert.Equal([$"host-{Uuid1}", $"host-{Uuid2}"], first.Computers.Select(computer => computer.HostId));
        Assert.All(first.Computers, computer => Assert.True(computer.Leading));
        Assert.Equal([$"host-{Uuid2}", "host-00000000-0000-4000-8000-000000000003"], second.Computers.Select(computer => computer.HostId));
        Assert.Equal([true, false], second.Computers.Select(computer => computer.Leading));
        Assert.Equal(second.Computers, MoonlightCatalogFile.Load(Memory, _log).Computers.Select(computer => computer.ToComputer()));
    }

    // Only a question of the Orchestrator goes to the network; a read of the store never does.
    [Fact]
    public void A_read_of_the_store_opens_no_connection()
    {
        var computer = Fake("sunshine", "idle");
        var catalog = Catalog(memory: CatalogMemory.Empty);

        Read(catalog, Stored(Uuid1, computer.Port));
        Read(catalog, Stored(Uuid1, computer.Port));

        Assert.Equal(0, computer.Connections);
    }

    [Fact]
    public void The_memory_is_written_only_on_a_change()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, 1));
        File.Delete(Memory);

        Read(catalog, Stored(Uuid1, 1));
        Assert.False(File.Exists(Memory));

        Read(catalog, Stored(Uuid1, 2));
        Assert.True(File.Exists(Memory));
    }

    [Fact]
    public void A_build_without_a_reader_says_no_reader_and_writes_nothing()
    {
        var catalog = new MoonlightCatalog(null, Memory, CatalogMemory.Empty, _posted.Add, _log, new FakeMoonlightHttps());
        _owned.Add(catalog);

        catalog.ReadStore(new ReadMoonlightStore(3));

        Assert.Equal(new MoonlightStoreRead(3, MoonlightStoreStatus.NoReader, null, []).Status, Next<MoonlightStoreRead>().Status);
        Assert.False(File.Exists(Memory));
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void An_unreadable_store_gives_its_code_and_a_thrown_error_read_failed_with_no_text()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);

        _reader.Result = () => StoreRead.Unreadable(MoonlightStoreError.UnknownFormat);
        catalog.ReadStore(new ReadMoonlightStore(1));
        var unreadable = Next<MoonlightStoreRead>();

        _reader.Result = () => throw new InvalidOperationException("TEST-PC-1 at 127.0.0.1");
        catalog.ReadStore(new ReadMoonlightStore(2));
        var failed = Next<MoonlightStoreRead>();

        Assert.Equal((MoonlightStoreStatus.Unreadable, MoonlightStoreError.UnknownFormat), (unreadable.Status, unreadable.Error!.Value));
        Assert.Equal((2L, MoonlightStoreStatus.Unreadable, MoonlightStoreError.ReadFailed), (failed.CmdId, failed.Status, failed.Error!.Value));
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("moonlightStoreReadFailed", entry.Msg);
        Assert.Equal(["reason"], entry.Data!.Keys);
        Assert.Equal("InvalidOperationException", entry.Data["reason"]);
    }

    [Theory]
    [InlineData("{", "badJson")]
    [InlineData("null", "badJson")]
    [InlineData("{\"schemaVersion\":1,\"everListed\":true,\"computers\":[{\"uuid\":\"\"}]}", "badJson")]
    [InlineData("{\"schemaVersion\":2,\"everListed\":true,\"computers\":[]}", "schemaVersion")]
    [InlineData("{\"schemaVersion\":1,\"everListed\":true,\"computers\":[{\"uuid\":\"a\",\"name\":\"n\",\"addresses\":[],\"games\":[]},{\"uuid\":\"A\",\"name\":\"n\",\"addresses\":[],\"games\":[]}]}", "badJson")]
    public void A_memory_file_that_cannot_be_used_is_no_memory(string content, string reason)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Memory)!);
        File.WriteAllText(Memory, content);

        var memory = MoonlightCatalogFile.Load(Memory, _log);

        Assert.Empty(memory.Computers);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("moonlightCatalogIgnored", entry.Msg);
        Assert.Equal(reason, entry.Data!["reason"]);
    }

    [Fact]
    public void A_missing_memory_file_is_no_memory_and_no_entry()
    {
        Assert.Empty(MoonlightCatalogFile.Load(Memory, _log).Computers);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void A_failed_write_keeps_the_old_file_and_logs_a_warning()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, 1));
        var before = File.ReadAllBytes(Memory);

        using (new FileStream(Memory, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var read = Read(catalog, Stored(Uuid1, 1), Stored(Uuid2, 2));
            Assert.Equal(2, read.Computers.Count);
        }

        Assert.Equal(before, File.ReadAllBytes(Memory));
        Assert.Contains("moonlightCatalogWriteFailed", _log.Messages());
    }

    [Fact]
    public void A_failed_write_is_tried_again_at_the_next_read_of_the_store()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, 1));

        using (new FileStream(Memory, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Read(catalog, Stored(Uuid1, 1), Stored(Uuid2, 2));
        }

        Read(catalog, Stored(Uuid1, 1), Stored(Uuid2, 2));

        Assert.Equal(2, MoonlightCatalogFile.Load(Memory, _log).Computers.Count);
    }

    // The memory never holds what it cannot read back: one bad entry would drop the whole file at the next start.
    [Fact]
    public void An_address_or_a_computer_that_cannot_be_used_does_not_reach_the_memory()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);

        Read(catalog, new StoredComputer(Uuid1, "TEST-PC-1", [new("", 47989), new("127.0.0.1", 0), new("127.0.0.1", 70000), new("127.0.0.1", 1)], true, []), Stored("", 2));

        var computer = Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers);
        Assert.Equal([new StoredAddress("127.0.0.1", 1)], computer.Addresses);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void A_store_whose_computers_all_have_no_uuid_is_unreadable_and_the_memory_stays()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, 1));
        var before = File.ReadAllBytes(Memory);

        var read = Read(catalog, Stored("", 1), Stored("", 2));

        Assert.Equal((MoonlightStoreStatus.Unreadable, MoonlightStoreError.UnknownFormat), (read.Status, read.Error!.Value));
        Assert.Equal(before, File.ReadAllBytes(Memory));
    }

    // A pair of one uuid in two letter cases would make Load drop the whole file.
    [Fact]
    public void One_uuid_in_two_letter_cases_is_one_computer()
    {
        const string lower = "0000000a-0000-4000-8000-000000000001";
        var catalog = Catalog(memory: CatalogMemory.Empty);

        var read = Read(catalog, Stored(lower, 1), Stored(lower.ToUpperInvariant(), 2));

        Assert.Single(read.Computers);
        Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void A_change_of_the_pairing_or_of_the_games_alone_reaches_the_memory()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, 1));

        Read(catalog, Stored(Uuid1, 1) with { Paired = false });
        Assert.False(Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).Paired);

        Read(catalog, Stored(Uuid1, 1) with { Paired = false, Games = [new MoonlightGame(7, "TEST-GAME-1")] });
        Assert.Equal([new MoonlightGame(7, "TEST-GAME-1")], Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).Games);
    }

    [Fact]
    public void A_failed_write_of_the_first_running_game_is_tried_again_at_the_next_read_of_the_store()
    {
        var computer = Fake("sunshine", "running");
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, computer.Port));

        using (new FileStream(Memory, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(RunningGame.Of(7), Ask(catalog, Uuid1).Game);
        }

        Assert.False(Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).SawRunningGame);
        Read(catalog, Stored(Uuid1, computer.Port));

        Assert.True(Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).SawRunningGame);
    }

    [Fact]
    public void A_read_of_the_store_keeps_what_the_computer_once_reported()
    {
        var computer = Fake("sunshine", "running");
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, computer.Port));
        Ask(catalog, Uuid1);

        Read(catalog, Stored(Uuid1, computer.Port));
        computer.Body = FakeMoonlightHost.Fixture("sunshine", "idle");

        Assert.Equal(RunningGame.None, Ask(catalog, Uuid1).Game);
    }

    [Fact]
    public void A_computer_that_comes_after_an_emptied_list_is_not_leading()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);
        Read(catalog, Stored(Uuid1, 1));
        Read(catalog);

        var restarted = Catalog(memory: MoonlightCatalogFile.Load(Memory, _log));

        Assert.False(Assert.Single(Read(restarted, Stored(Uuid2, 2)).Computers).Leading);
    }

    [Fact]
    public void The_limit_of_one_question_is_two_seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(2), MoonlightCatalog.AskTimeout);
    }

    // AD-30: Core waits 2 s for the state before the start of a game, so the port gives its answer before that.
    [Fact]
    public void The_question_before_a_start_ends_after_1800_milliseconds()
    {
        var silent = new FakeMoonlightHost { Silent = true };
        _owned.Add(silent);
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(OrchestratorTestSupport.T0);
        var memory = new CatalogMemory(CatalogMemory.CurrentSchemaVersion, true, [new RememberedComputer(Uuid1, "TEST-PC-1", true, false, false, [new("127.0.0.1", silent.Port)], [])]);
        var catalog = new MoonlightCatalog(_reader, Memory, memory, _posted.Add, _log, new FakeMoonlightHttps(), time);
        _owned.Add(catalog);

        catalog.Ask(new AskMoonlightComputers(1, [MoonlightComputer.HostIdOf(Uuid1)], BeforeStart: true));
        Assert.True(SpinWait.SpinUntil(() => silent.Connections > 0, Patience));
        time.Advance(MoonlightCatalog.BeforeStartTimeout);

        Assert.False(Next<MoonlightComputerRead>().Answered);
        Assert.Equal(TimeSpan.FromMilliseconds(1800), MoonlightCatalog.BeforeStartTimeout);
    }

    // M1 (DW-617): a file that another program locks for a moment is not lost.
    [Fact]
    public void A_memory_file_that_is_locked_for_a_moment_is_read_again()
    {
        Read(Catalog(memory: CatalogMemory.Empty), Stored(Uuid1, 1));
        var locked = new FileStream(Memory, FileMode.Open, FileAccess.Read, FileShare.None);
        var time = new PauseTime(_ => locked.Dispose());

        var memory = MoonlightCatalogFile.Load(Memory, _log, time);

        Assert.Equal(Uuid1, Assert.Single(memory.Computers).Uuid);
        Assert.Equal([TimeSpan.FromMilliseconds(100)], time.Pauses);
        Assert.Empty(_log.Entries);
    }

    // M1 (DW-617)
    [Fact]
    public void A_memory_file_that_stays_locked_is_no_memory_after_three_attempts()
    {
        Read(Catalog(memory: CatalogMemory.Empty), Stored(Uuid1, 1));
        using var locked = new FileStream(Memory, FileMode.Open, FileAccess.Read, FileShare.None);
        var time = new PauseTime();

        var memory = MoonlightCatalogFile.Load(Memory, _log, time);

        Assert.Empty(memory.Computers);
        Assert.Equal([TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100)], time.Pauses);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("moonlightCatalogIgnored", entry.Msg);
        Assert.Equal("unreadable", entry.Data!["reason"]);
    }

    // M2 (DW-617): the file of another version stays on disk under its own name.
    [Fact]
    public void A_memory_file_of_another_schema_version_is_set_aside_before_the_write()
    {
        const string newer = "{\"schemaVersion\":2,\"everListed\":true,\"computers\":[]}";
        Directory.CreateDirectory(Path.GetDirectoryName(Memory)!);
        File.WriteAllText(Memory, newer);
        // An earlier change of version left a file under the same name.
        File.WriteAllText(SetAside, "older");
        var catalog = Catalog(memory: MoonlightCatalogFile.Load(Memory, _log));

        Read(catalog, Stored(Uuid1, 1));

        Assert.Equal(newer, File.ReadAllText(SetAside));
        Assert.Equal(Uuid1, Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers).Uuid);
    }

    [Fact]
    public void A_memory_file_of_this_schema_version_stays_under_its_name()
    {
        var catalog = Catalog(memory: CatalogMemory.Empty);

        Read(catalog, Stored(Uuid1, 1));
        Read(catalog, Stored(Uuid1, 1), Stored(Uuid2, 2));

        Assert.Equal([Memory], Directory.GetFiles(Path.GetDirectoryName(Memory)!));
    }

    // M2 (DW-617): with no place for the old file there is no write; the next read of the store tries again.
    [Fact]
    public void A_memory_file_that_cannot_be_set_aside_is_not_written_over_until_it_can()
    {
        const string newer = "{\"schemaVersion\":2,\"everListed\":true,\"computers\":[]}";
        Directory.CreateDirectory(SetAside);
        File.WriteAllText(Memory, newer);
        var catalog = Catalog(memory: CatalogMemory.Empty);

        Read(catalog, Stored(Uuid1, 1));

        Assert.Equal(newer, File.ReadAllText(Memory));
        Assert.Equal(["moonlightCatalogWriteFailed"], _log.Messages());

        Directory.Delete(SetAside);
        Read(catalog, Stored(Uuid1, 1));

        Assert.Equal(newer, File.ReadAllText(SetAside));
        Assert.Single(MoonlightCatalogFile.Load(Memory, _log).Computers);
    }

    // T1 (DW-618): a reader that hangs does not stop the next read.
    [Fact]
    public void A_reader_that_hangs_is_read_failed_after_five_seconds_and_the_next_read_works()
    {
        var time = new CountingTime();
        using var release = new ManualResetEventSlim();
        _reader.Result = () =>
        {
            release.Wait(Patience);
            return StoreRead.Ok([]);
        };
        var catalog = Catalog(CatalogMemory.Empty, time);

        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        Assert.True(time.Timer.Wait(Patience), "no time limit");
        time.Advance(TimeSpan.FromSeconds(4.9));
        Assert.False(_posted.TryTake(out _, 200, TestContext.Current.CancellationToken), "an answer before the limit of 5 s");
        time.Advance(TimeSpan.FromSeconds(0.1));
        var hung = Next<MoonlightStoreRead>();
        var next = Read(catalog, Stored(Uuid1, 1));
        release.Set();

        Assert.Equal((MoonlightStoreStatus.Unreadable, MoonlightStoreError.ReadFailed), (hung.Status, hung.Error!.Value));
        Assert.Equal(MoonlightStoreStatus.Ok, next.Status);
        Assert.Equal(TimeSpan.FromSeconds(5), MoonlightCatalog.StoreTimeout);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal("moonlightStoreReadFailed", entry.Msg);
        Assert.Equal("TimeoutException", entry.Data!["reason"]);
    }

    // T2 (DW-618): the result that comes after the limit changes neither the memory nor the keys, and there is no second answer.
    [Fact]
    public void A_result_after_the_limit_is_dropped()
    {
        var computer = Fake("sunshine", "running");
        var time = new CountingTime();
        var https = new KeyWatch();
        var catalog = Catalog(CatalogMemory.Empty, time, https);
        var good = new StoredClient("CERTIFICATE-1", "KEY-1");
        _reader.Result = () => StoreRead.Ok([Stored(Uuid1, computer.Port)], good);
        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        Next<MoonlightStoreRead>();
        var before = File.ReadAllBytes(Memory);
        using var release = new ManualResetEventSlim();
        using var returned = new ManualResetEventSlim();
        _reader.Result = () =>
        {
            release.Wait(Patience);
            returned.Set();
            return StoreRead.Ok([Stored(Uuid2, 2)], new StoredClient("CERTIFICATE-2", "KEY-2"));
        };

        time.Timer.Reset();
        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        Assert.True(time.Timer.Wait(Patience), "no time limit");
        time.Advance(MoonlightCatalog.StoreTimeout);
        Next<MoonlightStoreRead>();
        release.Set();
        Assert.True(returned.Wait(Patience));

        Assert.False(_posted.TryTake(out _, 200, TestContext.Current.CancellationToken), "a second answer");
        Assert.Equal(before, File.ReadAllBytes(Memory));
        // The fake clock also holds the limits of the question, and they do not move here.
        Ask(catalog, Uuid1);
        Assert.Equal(good, https.Client);
    }

    [Fact]
    public void The_port_has_only_read_operations()
    {
        Assert.Equal(["Ask", "ReadGames", "ReadStore"], typeof(IMoonlightCatalog).GetMethods().Select(method => method.Name).Order());
    }

    private FakeMoonlightHost Fake(string set, string reply)
    {
        var fake = new FakeMoonlightHost { Body = FakeMoonlightHost.Fixture(set, reply) };
        _owned.Add(fake);
        return fake;
    }

    private static StoredComputer Stored(string uuid, int port) => new(uuid, "TEST-PC-1", [new("127.0.0.1", port)], true, []);

    // A catalog that already knows the computers, as after a read.
    private MoonlightCatalog Catalog(params StoredComputer[] computers) => Catalog(memory: new CatalogMemory(
        CatalogMemory.CurrentSchemaVersion,
        true,
        computers.Select(c => new RememberedComputer(c.Uuid, c.Name, c.Paired, false, false, c.Addresses, c.Games)).ToArray()));

    private MoonlightCatalog Catalog(CatalogMemory memory, TimeProvider? time = null, IMoonlightHttps? https = null)
    {
        var catalog = new MoonlightCatalog(_reader, Memory, memory, _posted.Add, _log, https ?? new FakeMoonlightHttps(), time);
        _owned.Add(catalog);
        return catalog;
    }

    private MoonlightComputerRead Ask(MoonlightCatalog catalog, string uuid)
    {
        var cmdId = ++_cmdId;
        catalog.Ask(new AskMoonlightComputers(cmdId, [MoonlightComputer.HostIdOf(uuid)]));
        var read = Next<MoonlightComputerRead>();
        Assert.Equal((cmdId, MoonlightComputer.HostIdOf(uuid)), (read.CmdId, read.HostId));
        return read;
    }

    private MoonlightStoreRead Read(MoonlightCatalog catalog, params StoredComputer[] stored)
    {
        _reader.Result = () => StoreRead.Ok(stored);
        catalog.ReadStore(new ReadMoonlightStore(++_cmdId));
        return Next<MoonlightStoreRead>();
    }

    private T Next<T>()
        where T : IOrchestratorMessage =>
        _posted.TryTake(out var message, (int)Patience.TotalMilliseconds, TestContext.Current.CancellationToken)
            ? Assert.IsType<T>(message)
            : throw new TimeoutException("The catalog posted nothing.");

    private string SetAside => Path.Combine(_data, "data", "moonlight-catalog.schema-2.json");

    // The pauses before a locked file is read again, with no wait; a test can free the file in one.
    private sealed class PauseTime(System.Action<int>? onPause = null) : TimeProvider
    {
        public List<TimeSpan> Pauses { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Pauses.Add(dueTime);
            onPause?.Invoke(Pauses.Count);
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    // A fake clock that says when a timer is there, so that a test does not move the time before the limit runs.
    private sealed class CountingTime : Microsoft.Extensions.Time.Testing.FakeTimeProvider
    {
        public ManualResetEventSlim Timer { get; } = new();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            Timer.Set();
            return timer;
        }
    }

    // Keeps the client key of the last question over HTTPS.
    private sealed class KeyWatch : IMoonlightHttps
    {
        public StoredClient? Client { get; private set; }

        public Task<MoonlightHttpsAnswer> AskAsync(MoonlightHttpsQuestion question, CancellationToken limit)
        {
            Client = question.Client;
            return Task.FromResult(MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.Connect));
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeReader : IMoonlightStoreReader
    {
        public Func<StoreRead> Result { get; set; } = () => StoreRead.Ok([]);

        public StoreRead Read() => Result();
    }
}

/// <summary>The question over HTTPS of the tests without key containers: no connection, so the value of HTTP stays.</summary>
internal sealed class FakeMoonlightHttps : IMoonlightHttps
{
    public Task<MoonlightHttpsAnswer> AskAsync(MoonlightHttpsQuestion question, CancellationToken limit) =>
        Task.FromResult(MoonlightHttpsAnswer.Failed(MoonlightHttpsFailure.Connect));

    public void Dispose()
    {
    }
}
