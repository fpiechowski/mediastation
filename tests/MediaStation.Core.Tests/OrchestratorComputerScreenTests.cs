using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Tests;

/// <summary>
/// The screen of a computer in the Orchestrator (AD-26, AD-29): the read of its games, "Check again", the <c>moonlight</c> message, "Open Moonlight" and the
/// app that Home leaves. All names and ids are made up.
/// </summary>
public class OrchestratorComputerScreenTests
{
    private const string A = "host-00000000-0000-4000-8000-000000000001";
    private const string B = "host-00000000-0000-4000-8000-000000000002";
    private const string WholeApp = "moonlight-app";

    private static readonly ViewChanged GameTab = new(ShellView.Home, AppCategory.Game);

    private readonly FakeTimeProvider _time = new(T0);
    private CoreOrchestrator _orchestrator = null!;
    private Preferences _preferences = null!;
    private long _storeRead;
    private ShellSnapshot _snapshot = null!;
    private ShellMoonlight? _moonlight;

    [Fact]
    public void Without_a_computer_there_is_no_message()
    {
        Start();
        var read = Stored();

        Assert.Null(read.Moonlight);
        Assert.Null(View(GameTab).Moonlight);
        Assert.Null(_moonlight);
    }

    [Fact]
    public void The_message_comes_with_the_first_computer_and_then_only_with_a_change()
    {
        Start();
        var read = Stored(Computer(A));

        var first = Assert.IsType<ShellMoonlight>(read.Moonlight);
        Assert.Equal(1, first.Rev);
        Assert.Equal(WholeApp, first.MoonlightAppId);
        var computer = Assert.Single(first.Computers);
        Assert.Equal((A, "TEST-PC-1", ComputerState.Checking, ComputerListState.None), (computer.HostId, computer.Name, computer.State, computer.ListState));
        Assert.Null(View(GameTab with { }).Moonlight);
        Assert.Null(Step(new DisplayStateChanged(true)).Moonlight);
    }

    [Fact]
    public void The_screen_reads_the_games_of_its_computer_once()
    {
        Start();
        Stored(Computer(A), Computer(B));

        var open = Open(A);

        var games = Assert.Single(open.Commands.OfType<ReadMoonlightGames>());
        Assert.Equal(A, games.HostId);
        Assert.Equal(ComputerListState.Reading, Shown(A).ListState);
        Assert.DoesNotContain(Open(A).Commands, command => command is ReadMoonlightGames);
        GamesRead(games, MoonlightGamesStatus.Ok, Game(1));
        Assert.DoesNotContain(Elapse(20).Commands, command => command is ReadMoonlightGames);
        View(GameTab);
        Assert.Single(Open(A).Commands.OfType<ReadMoonlightGames>());
    }

    [Fact]
    public void The_last_computer_that_leaves_gives_an_empty_message()
    {
        Start();
        var first = Assert.IsType<ShellMoonlight>(Stored(Computer(A)).Moonlight);
        // The end of the window of Moonlight reads the store again.
        ClientEnds();

        var gone = Assert.IsType<ShellMoonlight>(Stored().Moonlight);

        Assert.Empty(gone.Computers);
        Assert.True(gone.Rev > first.Rev);
    }

    [Fact]
    public void The_screen_asks_all_computers_in_the_rhythm_of_the_Game_tab_and_keeps_its_timer()
    {
        Start();
        Stored(Computer(A), Computer(B));
        var first = View(GameTab);
        Answer(Ask(first), A);
        Answer(Ask(first), B);
        _time.Advance(TimeSpan.FromSeconds(5));

        var open = Open(A);

        Assert.DoesNotContain(open.Commands, command => command is AskMoonlightComputers or ScheduleTimer or CancelTimer);
        Assert.Equal([A, B], Ask(Elapse(15)).HostIds);
    }

    [Fact]
    public void The_grid_has_the_games_in_their_order_without_the_hidden_ones_with_clean_titles_and_covers()
    {
        Start();
        Stored(Computer(A));
        var read = Assert.Single(Open(A).Commands.OfType<ReadMoonlightGames>());

        var answer = GamesRead(
            read,
            MoonlightGamesStatus.Ok,
            new MoonlightGame(3, "\u200bTEST-GAME-3", Cover: "c3.png"),
            new MoonlightGame(1, "TEST-GAME-1", Hidden: true),
            new MoonlightGame(2, "\u200b"));

        Assert.Equal(ComputerListState.Ready, Shown(A).ListState);
        Assert.Equal(
            [new ShellGame(3, "TEST-GAME-3", new ImageRef(ImageHost.Images, "c3.png")), new ShellGame(2, "", null)],
            Assert.IsType<ShellMoonlight>(answer.Moonlight).Computers[0].Games);
    }

    [Theory]
    [InlineData("\u200bTEST-GAME-5", "TEST-GAME-5")]
    [InlineData("\u200b", null)]
    public void The_tile_of_a_running_game_shows_the_clean_title_also_of_a_hidden_game(string raw, string? shown)
    {
        Start();
        Stored(Computer(A));
        var open = Open(A);
        var read = Assert.Single(open.Commands.OfType<ReadMoonlightGames>());
        Step(new MoonlightComputerRead(Ask(open).CmdId, A, true, RunningGame.Of(5)));

        GamesRead(read, MoonlightGamesStatus.Ok, new MoonlightGame(5, raw, Hidden: true));

        Assert.Equal(new ComputerGame(shown), Tile(A).Computer!.Game);
    }

    [Theory]
    [InlineData(MoonlightGamesStatus.Failed, ComputerListState.Failed)]
    [InlineData(MoonlightGamesStatus.Denied, ComputerListState.ListDenied)]
    [InlineData(MoonlightGamesStatus.NoReader, ComputerListState.Ready)]
    public void A_read_without_a_list_keeps_the_known_games(MoonlightGamesStatus status, ComputerListState state)
    {
        Start();
        Stored(Computer(A) with { Games = [Game(1)] });

        GamesRead(Assert.Single(Open(A).Commands.OfType<ReadMoonlightGames>()), status);

        Assert.Equal(state, Shown(A).ListState);
        Assert.Equal(1, Assert.Single(Shown(A).Games).GameId);
    }

    [Fact]
    public void Without_a_reader_and_without_known_games_the_list_failed()
    {
        Start();
        Stored(Computer(A));

        GamesRead(Assert.Single(Open(A).Commands.OfType<ReadMoonlightGames>()), MoonlightGamesStatus.NoReader);

        Assert.Equal(ComputerListState.Failed, Shown(A).ListState);
    }

    [Fact]
    public void The_entry_114514_denies_the_list_and_is_nowhere()
    {
        Start();
        Stored(Computer(A) with { Games = [Game(1)] });

        GamesRead(Assert.Single(Open(A).Commands.OfType<ReadMoonlightGames>()), MoonlightGamesStatus.Ok, new MoonlightGame(114514, "TEST-DENIED"));

        Assert.Equal(ComputerListState.ListDenied, Shown(A).ListState);
        Assert.Equal([1], Shown(A).Games.Select(game => game.GameId));
    }

    [Fact]
    public void An_empty_list_is_a_list()
    {
        Start();
        Stored(Computer(A) with { Games = [Game(1)] });

        GamesRead(Assert.Single(Open(A).Commands.OfType<ReadMoonlightGames>()), MoonlightGamesStatus.Ok);

        Assert.Equal(ComputerListState.Ready, Shown(A).ListState);
        Assert.Empty(Shown(A).Games);
    }

    [Fact]
    public void A_late_or_foreign_answer_changes_nothing()
    {
        Start();
        Stored(Computer(A));
        var read = Assert.Single(Open(A).Commands.OfType<ReadMoonlightGames>());

        var foreign = Step(new MoonlightGamesRead(read.CmdId + 100, A, MoonlightGamesStatus.Ok, [Game(1)]));
        var unknown = Step(new MoonlightGamesRead(read.CmdId, B, MoonlightGamesStatus.Ok, [Game(1)]));

        Assert.Null(foreign.Moonlight);
        Assert.Null(unknown.Moonlight);
        Assert.Equal(ComputerListState.Reading, Shown(A).ListState);
    }

    [Fact]
    public void A_computer_that_is_off_is_not_read_until_it_answers_again()
    {
        Start();
        Stored(Computer(A));
        Answer(Ask(View(GameTab)), A, answered: false);

        var open = Open(A);
        Assert.DoesNotContain(open.Commands, command => command is ReadMoonlightGames);
        Assert.Equal(ComputerState.Off, Shown(A).State);

        var refresh = Step(new RefreshHosts(A));
        Assert.DoesNotContain(refresh.Commands, command => command is ReadMoonlightGames);
        var on = Answer(Ask(refresh), A);

        var read = Assert.Single(on.Commands.OfType<ReadMoonlightGames>());
        Assert.Equal(A, read.HostId);
        Assert.DoesNotContain(GamesRead(read, MoonlightGamesStatus.Ok, Game(1)).Commands, command => command is ReadMoonlightGames);
    }

    [Fact]
    public void An_unpaired_computer_is_read_after_the_pairing()
    {
        Start();
        Stored(Computer(A) with { Paired = false });
        Answer(Ask(View(GameTab)), A);

        Assert.DoesNotContain(Open(A).Commands, command => command is ReadMoonlightGames);

        ClientEnds();
        var paired = Stored(Computer(A));

        Assert.Single(paired.Commands.OfType<ReadMoonlightGames>());
    }

    [Fact]
    public void A_computer_that_answers_again_during_a_read_is_read_after_it()
    {
        Start();
        Stored(Computer(A));
        var open = Open(A);
        var read = Assert.Single(open.Commands.OfType<ReadMoonlightGames>());
        Answer(Ask(open), A, answered: false);
        var again = Answer(Ask(Step(new RefreshHosts(A))), A);
        Assert.DoesNotContain(again.Commands, command => command is ReadMoonlightGames);

        var done = GamesRead(read, MoonlightGamesStatus.Failed);

        Assert.Single(done.Commands.OfType<ReadMoonlightGames>());
    }

    [Fact]
    public void Check_again_asks_only_this_computer_and_keeps_the_round()
    {
        Start();
        Stored(Computer(A), Computer(B));
        var open = Open(A);
        Answer(Ask(open), A, answered: false);
        Answer(Ask(open), B);
        _time.Advance(TimeSpan.FromSeconds(5));

        var refresh = Step(new RefreshHosts(A));
        var twice = Step(new RefreshHosts(A));

        Assert.Equal([A], Ask(refresh).HostIds);
        Assert.DoesNotContain(twice.Commands, command => command is AskMoonlightComputers);
        Assert.DoesNotContain(refresh.Commands, command => command is ScheduleTimer or CancelTimer);
        Assert.Equal(ComputerState.Checking, Shown(A).State);
        Assert.Equal(ComputerState.On, Shown(B).State);
        Assert.Equal([B], Ask(Elapse(15)).HostIds);
    }

    [Theory]
    [InlineData(MoonlightGamesStatus.Failed)]
    [InlineData(MoonlightGamesStatus.Denied)]
    public void Try_again_after_a_failed_list_reads_it_again(MoonlightGamesStatus status)
    {
        Start();
        Stored(Computer(A));
        var open = Open(A);
        Answer(Ask(open), A);
        GamesRead(Assert.Single(open.Commands.OfType<ReadMoonlightGames>()), status);

        var refresh = Step(new RefreshHosts(A));

        Assert.Single(refresh.Commands.OfType<ReadMoonlightGames>());
    }

    [Fact]
    public void Check_again_with_a_ready_list_reads_no_games()
    {
        Start();
        Stored(Computer(A));
        var open = Open(A);
        Answer(Ask(open), A);
        GamesRead(Assert.Single(open.Commands.OfType<ReadMoonlightGames>()), MoonlightGamesStatus.Ok, Game(1));

        var refresh = Step(new RefreshHosts(A));
        var on = Answer(Ask(refresh), A);

        Assert.DoesNotContain(refresh.Commands.Concat(on.Commands), command => command is ReadMoonlightGames);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("otherComputer")]
    [InlineData("gameTab")]
    [InlineData("screenOff")]
    public void Check_again_without_the_screen_of_the_computer_is_ignored(string when)
    {
        Start();
        Stored(Computer(A), Computer(B));
        Open(A);
        if (when == "gameTab")
        {
            View(GameTab);
        }
        else if (when == "screenOff")
        {
            Step(new DisplayStateChanged(false));
        }

        var result = Step(new RefreshHosts(when switch { "unknown" => "host-x", "otherComputer" => B, _ => A }));

        Assert.Equal(nameof(RefreshHosts), result.IgnoredIntent!.Intent);
        Assert.Empty(result.Commands);
    }

    [Theory]
    [InlineData("view")]
    [InlineData("foreground")]
    [InlineData("screenOff")]
    public void Outside_the_screen_there_is_no_round(string end)
    {
        Start();
        Stored(Computer(A));
        Open(A);

        var result = end switch
        {
            "view" => View(new ViewChanged(ShellView.Settings)),
            "foreground" => ForegroundWholeApp(),
            _ => Step(new DisplayStateChanged(false)),
        };

        Assert.Contains(result.Commands, command => command is CancelTimer { TimerId: MoonlightPolicy.TimerId });
        Assert.DoesNotContain(Elapse(40).Commands, command => command is AskMoonlightComputers);
    }

    [Fact]
    public void Open_Moonlight_starts_the_hidden_entry_and_keeps_its_tile_hidden()
    {
        Start();
        Stored(Computer(A));
        Open(A);

        var open = Step(new OpenMoonlight());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));

        Assert.Equal(WholeApp, Assert.Single(open.Commands.OfType<StartApp>()).AppId);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);
        Assert.Empty(_preferences.Tiles);
    }

    [Fact]
    public void Home_from_the_window_of_Moonlight_says_which_app_it_left()
    {
        Start();
        Stored(Computer(A));
        Open(A);
        Step(new OpenMoonlight());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));

        var home = Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        var again = Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 2));

        Assert.Equal(WholeApp, Assert.Single(home.Actions).FromAppId);
        Assert.Null(Assert.Single(again.Actions).FromAppId);
    }

    [Fact]
    public void Home_during_a_start_leaves_no_app()
    {
        Start();
        Step(new OpenMoonlight());

        var home = Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));

        Assert.Null(Assert.Single(home.Actions).FromAppId);
    }

    [Fact]
    public void The_end_of_the_window_of_Moonlight_asks_for_the_focus_of_its_entry()
    {
        Start();
        Step(new OpenMoonlight());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));

        Step(new ProcessExited(WholeApp, ExitCode: 0));

        Assert.Equal(WholeApp, _snapshot.FocusRequest!.Target);
    }

    [Fact]
    public void Open_Moonlight_restarts_a_failed_client_and_waits_during_a_stop()
    {
        Start();
        var start = Assert.Single(Step(new OpenMoonlight()).Commands.OfType<StartApp>());
        Step(new CommandFailed(start.CmdId, ErrorCode.Unexpected));
        Assert.Equal(AppLifecycleState.Failed, _snapshotState);

        var restart = Step(new OpenMoonlight());
        Assert.Contains(restart.Commands, command => command is StopApp { AppId: WholeApp });

        var during = Step(new OpenMoonlight());
        Assert.Equal(nameof(OpenMoonlight), during.IgnoredIntent!.Intent);
        Assert.Empty(during.Commands);
    }

    [Fact]
    public void Open_Moonlight_restarts_a_failed_client_whose_tile_stays_hidden()
    {
        Start();
        var start = Assert.Single(Step(new OpenMoonlight()).Commands.OfType<StartApp>());
        Step(new CommandFailed(start.CmdId, ErrorCode.Unexpected));

        var stop = Assert.Single(Step(new OpenMoonlight()).Commands.OfType<StopApp>());
        var restarted = Step(new CommandCompleted(stop.CmdId));

        Assert.Equal(WholeApp, Assert.Single(restarted.Commands.OfType<StartApp>()).AppId);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);
    }

    // The entry of the whole application is hidden, so its state comes from the settings message.
    private AppLifecycleState _snapshotState
    {
        get
        {
            var write = Step(new ChangeSetting("show", new SetTileHidden(WholeApp, false)));
            var apply = Assert.Single(write.Commands.OfType<ApplyPreferenceChange>());
            _preferences = _preferences with { Tiles = new Dictionary<string, TilePreference> { [WholeApp] = new(false) } };
            Step(new PreferencesChanged(apply.CmdId, _preferences));
            return Tile(WholeApp).State;
        }
    }

    private static MoonlightComputer Computer(string hostId) => new(hostId, "TEST-PC-1", true, []);

    private static MoonlightGame Game(int id) => new(id, $"TEST-GAME-{id}");

    private static LoadedConfig Config() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp(WholeApp, AppCategory.Game, "Moonlight", "moonlight.png"),
        ]),
        new InputConfig([], []),
        new Settings())
    {
        InternalMoonlightAppId = WholeApp,
    };

    private OrchestratorResult Start()
    {
        var config = Config();
        _preferences = config.Preferences;
        _orchestrator = new CoreOrchestrator(config, _time, moonlightCatalog: true);
        return Step(new OrchestratorStarted());
    }

    private OrchestratorResult Step(IOrchestratorMessage message)
    {
        var result = _orchestrator.Handle(message);
        if (result.Snapshot is { } snapshot)
        {
            _snapshot = snapshot;
        }

        if (result.Moonlight is { } moonlight)
        {
            _moonlight = moonlight;
        }

        foreach (var read in result.Commands.OfType<ReadMoonlightStore>())
        {
            _storeRead = read.CmdId;
        }

        return result;
    }

    private OrchestratorResult Stored(params MoonlightComputer[] computers) =>
        Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Ok, null, computers));

    private OrchestratorResult View(ViewChanged view) => Step(view);

    private OrchestratorResult Open(string hostId) => View(new ViewChanged(ShellView.Computer, HostId: hostId));

    private OrchestratorResult Elapse(int seconds)
    {
        _time.Advance(TimeSpan.FromSeconds(seconds));
        return Step(new TimerElapsed(MoonlightPolicy.TimerId));
    }

    private static AskMoonlightComputers Ask(OrchestratorResult result) => Assert.Single(result.Commands.OfType<AskMoonlightComputers>());

    private OrchestratorResult Answer(AskMoonlightComputers ask, string hostId, bool answered = true) =>
        Step(new MoonlightComputerRead(ask.CmdId, hostId, answered, RunningGame.Unknown));

    private OrchestratorResult GamesRead(ReadMoonlightGames read, MoonlightGamesStatus status, params MoonlightGame[] games) =>
        Step(new MoonlightGamesRead(read.CmdId, read.HostId, status, games));

    private OrchestratorResult ForegroundWholeApp()
    {
        Step(new OpenMoonlight());
        return Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));
    }

    private OrchestratorResult ClientEnds()
    {
        ForegroundWholeApp();
        return Step(new ProcessExited(WholeApp, ExitCode: 0));
    }

    private ShellComputer Shown(string hostId) => Assert.Single(_moonlight!.Computers, computer => computer.HostId == hostId);

    private AppSnapshot Tile(string appId) => Assert.Single(_snapshot.Apps, app => app.AppId == appId);
}
