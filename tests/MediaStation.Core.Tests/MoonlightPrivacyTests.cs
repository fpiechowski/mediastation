using System.Collections.Concurrent;
using System.Text.Json;
using MediaStation.App.Hosts.Catalog;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// E03-REQ-05: a whole run of the catalog and the Orchestrator with a name, an address, a game title, a failed connection and a failed write leaves none of
/// them in a log entry, in a trace of a step or in the text of a message or a command. All values are made up and unique, so a leak is found.
/// </summary>
public sealed class MoonlightPrivacyTests : IDisposable
{
    private const string Uuid = "00000000-0000-4000-8000-000000000001";
    private const string Name = "TEST-PC-1";
    private const string Title = "TEST-GAME-SECRET";
    private const string Address = "127.0.0.1";
    private static readonly string[] Secrets = [Name, Title, Address];

    private readonly string _data = Directory.CreateTempSubdirectory("ms-privacy-").FullName;
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];
    private readonly RecordingLog _log = new();
    private readonly List<string> _texts = [];

    public void Dispose() => Directory.Delete(_data, recursive: true);

    [Fact]
    public void No_name_address_or_title_reaches_the_log_or_a_text()
    {
        using var computer = new FakeMoonlightHost { Body = FakeMoonlightHost.Fixture("sunshine", "running") };
        var stored = new StoredComputer(Uuid, Name, [new(Address, computer.Port)], true, [new MoonlightGame(7, Title)]);
        var memory = Path.Combine(_data, "catalog.json");
        var reader = new Reader(() => StoreRead.Ok([stored]));
        var games = new GamesReader();
        using var catalog = new MoonlightCatalog(reader, memory, CatalogMemory.Empty, _posted.Add, _log, new FakeMoonlightHttps(), games: games, images: Path.Combine(_data, "images"));
        var orchestrator = new CoreOrchestrator(
            new LoadedConfig(new AppsConfig([]), new InputConfig([], []), new Settings()), new FakeTimeProvider(OrchestratorTestSupport.T0), moonlightCatalog: true);

        void Run(IOrchestratorMessage message)
        {
            var result = orchestrator.Handle(message);
            _texts.Add(message.ToString()!);
            _texts.AddRange(result.Commands.Select(command => command.ToString()!));
            _texts.AddRange(result.ComputerStateChanges.Select(change => change.ToString()));
            _texts.Add(result.IgnoredIntent?.ToString() ?? "");
            _texts.Add($"{result.Snapshot} {result.Settings} {result.Moonlight}");
            _texts.AddRange((result.Moonlight?.Computers ?? []).Select(computer => computer.ToString()));
            _texts.AddRange((result.Moonlight?.Computers ?? []).SelectMany(computer => computer.Games).Select(game => game.ToString()));
            _texts.AddRange((result.Snapshot?.Apps ?? []).Select(app => $"{app} {app.Computer}"));
            _texts.AddRange((result.Settings?.Tiles ?? []).Select(tile => tile.ToString()));
            foreach (var command in result.Commands)
            {
                switch (command)
                {
                    case ReadMoonlightStore read:
                        catalog.ReadStore(read);
                        Run(Next());
                        break;
                    case AskMoonlightComputers ask:
                        catalog.Ask(ask);
                        Run(Next());
                        break;
                    case ReadMoonlightGames gameRead:
                        catalog.ReadGames(gameRead);
                        Run(Next());
                        break;
                }
            }
        }

        Run(new OrchestratorStarted());
        Run(new ViewChanged(ShellView.Home, AppCategory.Game));
        // The screen of the computer: a list with a cover, then a read that fails with the secrets in its text.
        Run(new ViewChanged(ShellView.Computer, HostId: MoonlightComputer.HostIdOf(Uuid)));
        games.Error = new IOException($"{Name} {Address} {Title}");
        catalog.ReadGames(new ReadMoonlightGames(999, MoonlightComputer.HostIdOf(Uuid)));
        Run(Next());

        // A refused connection, then an error of the store with the secrets in its text, then a write that fails.
        computer.Dispose();
        Run(new DisplayStateChanged(false));
        reader.Result = () => throw new IOException($"{Name} {Address} {Title}");
        catalog.ReadStore(new ReadMoonlightStore(1000));
        Run(Next());
        catalog.Ask(new AskMoonlightComputers(1001, [MoonlightComputer.HostIdOf(Uuid)]));
        Run(Next());
        File.Delete(memory);
        Directory.CreateDirectory(memory);
        reader.Result = () => StoreRead.Ok([stored with { Paired = false }]);
        catalog.ReadStore(new ReadMoonlightStore(1002));
        Run(Next());
        MoonlightCatalogFile.Load(memory, _log);
        _texts.Add($"{stored} {stored.Addresses[0]}");
        _texts.Add(new RememberedComputer(Uuid, Name, true, false, false, stored.Addresses, stored.Games).ToString());

        Assert.Contains("moonlightCoversSaved", _log.Messages());
        Assert.Contains("moonlightGamesReadFailed", _log.Messages());
        Assert.Contains("moonlightStoreReadFailed", _log.Messages());
        Assert.Contains("moonlightCatalogWriteFailed", _log.Messages());
        _texts.AddRange(_log.Entries.Select(entry => entry.Msg + " " + JsonSerializer.Serialize(entry.Data)));
        foreach (var secret in Secrets)
        {
            Assert.All(_texts, text => Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase));
        }
    }

    // Ticket 3.12 (DW-660): the folder of the program can hold the name of the Windows account, so the log of the host has no path.
    [Fact]
    public async Task No_folder_of_the_program_reaches_the_log_of_the_host()
    {
        const string Folder = "TEST-ACCOUNT-SECRET";
        const string Exe = @"C:\TEST-ACCOUNT-SECRET\Moonlight.exe";
        var rig = new MoonlightHostTests.Rig { ConfiguredExe = Exe, ExistingFiles = [Exe] };
        rig.Client(900, exe: Exe, commandLine: $"\"{Exe}\"");

        await rig.StartAttached(1);
        rig.Port.Stop(new StopApp(2, "moonlight-pc"));
        await rig.WaitCompleted(2);
        rig.StartThrows = true;
        rig.Port.Start(new StartApp(3, "moonlight-pc"));
        await TestWait.UntilAsync(() => rig.Posted.OfType<CommandFailed>().Any(), () => "The start did not fail.", ct: TestContext.Current.CancellationToken);
        rig.ExistingFiles = [];
        rig.Port.Start(new StartApp(4, "moonlight-pc"));
        await TestWait.UntilAsync(() => rig.Posted.OfType<CommandFailed>().Count() == 2, () => "The start did not fail.", ct: TestContext.Current.CancellationToken);

        var entries = rig.Log.Entries.ToList();
        Assert.Contains(entries, entry => entry.Msg == "moonlightForeignClientClosed");
        Assert.Contains(entries, entry => entry.Msg == "appLaunch");
        Assert.Contains(entries, entry => entry.Msg == "moonlightQuit");
        Assert.Equal(2, entries.Count(entry => entry.Msg == "moonlightStartFailed"));
        Assert.All(entries, entry => Assert.DoesNotContain(Folder, entry.Msg + " " + JsonSerializer.Serialize(entry.Data), StringComparison.OrdinalIgnoreCase));
    }

    private IOrchestratorMessage Next() =>
        _posted.TryTake(out var message, (int)TestWait.HangGuard.TotalMilliseconds, TestContext.Current.CancellationToken) ? message : throw new TimeoutException("The catalog posted nothing.");

    private sealed class GamesReader : IMoonlightGamesReader
    {
        public Exception? Error { get; set; }

        public Task<IReadOnlyList<ListedGame>> ReadAsync(string uuid, CancellationToken cancel) =>
            Error is null
                ? Task.FromResult<IReadOnlyList<ListedGame>>([new(7, Title, false, _ => Task.FromResult<byte[]?>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1]))])
                : Task.FromException<IReadOnlyList<ListedGame>>(Error);
    }

    private sealed class Reader(Func<StoreRead> result) : IMoonlightStoreReader
    {
        public Func<StoreRead> Result { get; set; } = result;

        public StoreRead Read() => Result();
    }
}
