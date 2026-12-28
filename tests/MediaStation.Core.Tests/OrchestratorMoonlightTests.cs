using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>
/// The computers of Moonlight in the Orchestrator (AD-29): their tiles, the one read condition, the rounds on the fake clock, the read of the store and the
/// tile of the whole application when the store cannot be read. All names and ids are made up.
/// </summary>
public class OrchestratorMoonlightTests
{
    private const string A = "host-00000000-0000-4000-8000-000000000001";
    private const string B = "host-00000000-0000-4000-8000-000000000002";
    private const string C = "host-00000000-0000-4000-8000-000000000003";
    private const string WholeApp = "moonlight-app";
    private const string Stream = "moonlight-pc";

    private static readonly ViewChanged GameTab = new(ShellView.Home, AppCategory.Game);
    private static readonly ViewChanged ScreenOfA = new(ShellView.Computer, HostId: A);

    // The two views that read the computers (AD-29): the Game tab and the screen of a computer.
    public static TheoryData<bool> Views => [false, true];

    private static ViewChanged Shows(bool screen) => screen ? ScreenOfA : GameTab;

    private readonly FakeTimeProvider _time = new(T0);
    private CoreOrchestrator _orchestrator = null!;
    private Preferences _preferences = null!;
    private long _storeRead;
    private ShellSnapshot _snapshot = null!;

    [Fact]
    public void A_computer_that_leaves_the_store_loses_its_tile_and_keeps_its_choice()
    {
        Start();
        Stored(Computer(A), Computer(B));
        Assert.Equal([A, B], ComputerTiles());
        SetHidden(B, hidden: true);
        Assert.Equal([A], ComputerTiles());

        ClientEnds();
        Stored(Computer(A));
        Assert.Equal([A], ComputerTiles());
        Assert.True(_preferences.Tiles[B].Hidden);

        ClientEnds();
        Stored(Computer(A), Computer(B));
        Assert.Equal([A], ComputerTiles());
    }

    [Fact]
    public void A_late_answer_of_a_computer_that_left_changes_nothing()
    {
        Start();
        Stored(Computer(A), Computer(B));
        var ask = Ask(View(GameTab));

        ClientEnds();
        Stored(Computer(A));
        var late = Step(new MoonlightComputerRead(ask.CmdId, B, true, RunningGame.Unknown));

        Assert.Null(late.Snapshot);
        Assert.Empty(late.Commands);
        Assert.Equal([A], ComputerTiles());
    }

    [Fact]
    public void A_computer_is_hidden_and_moved_with_one_write_like_an_app()
    {
        Start();
        Stored(Computer(A), Computer(B));

        var hide = Step(new ChangeSetting("s1", new SetTileHidden(A, true)));
        var write = Assert.IsType<ApplyPreferenceChange>(Assert.Single(hide.Commands));
        Assert.Equal(new TileHiddenPreference(A, true), write.Change);
        Changed(write, _preferences with { Tiles = new Dictionary<string, TilePreference> { [A] = new(true) } });
        Assert.Equal([B], ComputerTiles());

        var order = GameTiles(hidden: true).Reverse().ToArray();
        var move = Step(new ChangeSetting("s2", new SetTileOrder(AppCategory.Game, order)));
        var moved = Assert.IsType<ApplyPreferenceChange>(Assert.Single(move.Commands));
        Changed(moved, _preferences with { Order = new Dictionary<AppCategory, IReadOnlyList<string>> { [AppCategory.Game] = order } });
        Assert.Equal(order.Where(id => id != A && id != WholeApp), _snapshot.Apps.Where(app => app.Category == AppCategory.Game).Select(app => app.AppId));

        var unknown = Step(new ChangeSetting("s3", new SetTileHidden(C, true)));
        Assert.Equal(SettingErrorCode.UnknownTile, Assert.Single(unknown.SettingResults).ErrorCode);
        Assert.Empty(unknown.Commands);
    }

    [Fact]
    public void A_computer_is_in_the_settings_with_its_own_kind_and_takes_no_name()
    {
        var started = Start();
        var read = Stored(Computer(A));

        var tile = Assert.Single(read.Settings!.Tiles, tile => tile.AppId == A);
        Assert.Equal(new SettingsTile(A, AppCategory.Game, SettingsTileKind.Computer, "TEST-PC-1", false, null, false, null, false), tile);
        Assert.Contains(started.Settings!.Tiles, tile => tile.AppId == WholeApp && tile.Hidden);

        var field = Step(new OpenTextField(OskTextField.TileTitle, A));
        Assert.Equal("unknownApp", field.IgnoredIntent!.Reason);
        Assert.Empty(field.Commands);
    }

    [Theory]
    [InlineData("launch")]
    [InlineData("close")]
    [InlineData("restart")]
    public void An_app_intent_for_a_computer_does_nothing(string intent)
    {
        Start();
        Stored(Computer(A));

        var result = Step(intent switch { "launch" => new LaunchApp(A), "close" => new CloseApp(A), _ => new RestartApp(A) });

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void The_store_is_read_at_the_start_and_at_each_end_of_a_client_with_no_question_to_the_network()
    {
        var started = Start();
        Assert.Single(started.Commands.OfType<ReadMoonlightStore>());
        Assert.DoesNotContain(started.Commands, command => command is AskMoonlightComputers);
        Stored(Computer(A));

        foreach (var _ in new[] { 1, 2 })
        {
            var end = ClientEnds();
            Assert.Single(end.Commands.OfType<ReadMoonlightStore>());
            Assert.DoesNotContain(end.Commands, command => command is AskMoonlightComputers);
            Stored(Computer(A));
        }
    }

    [Fact]
    public void An_end_of_a_client_during_a_read_gives_one_more_read_after_the_answer()
    {
        Start();

        var end = ClientEnds();
        var again = ClientEnds();
        Assert.DoesNotContain(end.Commands.Concat(again.Commands), command => command is ReadMoonlightStore);

        var answer = Stored(Computer(A));
        Assert.Single(answer.Commands.OfType<ReadMoonlightStore>());
        Assert.DoesNotContain(Stored(Computer(A)).Commands, command => command is ReadMoonlightStore);
    }

    [Fact]
    public void A_restart_of_a_client_reads_the_store_once_at_the_end_of_the_old_one()
    {
        Start();
        Stored(Computer(A));
        ForegroundStream();

        // A restart is taken only from the background or after a failure.
        Step(new Contracts.Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));

        var restart = Step(new RestartApp(Stream));
        var ended = Step(new ProcessExited(Stream));
        var attached = Step(new AppWindowAttached(Stream, 0x12, 4322, Adopted: false));

        Assert.DoesNotContain(restart.Commands, command => command is ReadMoonlightStore);
        Assert.Single(ended.Commands.OfType<StartApp>());
        Assert.Single(ended.Commands.OfType<ReadMoonlightStore>());
        Assert.DoesNotContain(attached.Commands, command => command is ReadMoonlightStore);
    }

    [Fact]
    public void A_failed_client_with_a_live_process_ends_only_with_its_process()
    {
        Start();
        Stored(Computer(A));
        var start = Assert.Single(Step(new LaunchApp(Stream)).Commands.OfType<StartApp>());
        Step(new AppWindowAttached(Stream, 0x11, 4321, Adopted: false));

        var failed = Step(new CommandFailed(start.CmdId, ErrorCode.Unexpected));
        Assert.Equal(AppLifecycleState.Failed, Tile(Stream).State);
        Assert.DoesNotContain(failed.Commands, command => command is ReadMoonlightStore);

        Assert.Single(Step(new ProcessExited(Stream)).Commands.OfType<ReadMoonlightStore>());
    }

    [Fact]
    public void A_new_name_and_pairing_of_a_known_computer_show_at_once_with_its_last_answer()
    {
        Start();
        Stored(Computer(A) with { Paired = false });
        Answer(Ask(View(GameTab)), A);
        Assert.Equal(ComputerState.Unpaired, State(A));
        ClientEnds();

        var read = Stored(new MoonlightComputer(A, "TEST-PC-9", true, []));

        Assert.NotNull(read.Snapshot);
        Assert.Equal(ComputerState.On, State(A));
        Assert.Equal("TEST-PC-9", Tile(A).Title);
        Assert.Equal("TEST-PC-9", Assert.Single(read.Settings!.Tiles, tile => tile.AppId == A).Title);
    }

    [Theory]
    [MemberData(nameof(Views))]
    public void Rounds_go_at_0_20_and_40_seconds_and_only_the_first_says_that_it_checks(bool screen)
    {
        Start();
        Stored(Computer(A), Computer(B));

        var first = View(Shows(screen));
        var ask = Ask(first);
        Assert.Equal([A, B], ask.HostIds);
        Assert.Equal(T0.AddSeconds(20), Timer(first).Due);
        Assert.All(new[] { A, B }, id => Assert.Equal(ComputerState.Checking, State(id)));
        Answer(ask, A);
        Answer(ask, B);

        var second = Elapse(20);
        Assert.Equal([A, B], Ask(second).HostIds);
        Assert.Equal(T0.AddSeconds(40), Timer(second).Due);
        Assert.Equal(ComputerState.On, State(A));
        Answer(Ask(second), A);

        // B has not answered yet, so it gets no second question.
        var third = Elapse(20);
        Assert.Equal([A], Ask(third).HostIds);
        Assert.Equal(T0.AddSeconds(60), Timer(third).Due);
        Assert.Equal(ComputerState.On, State(B));
    }

    [Theory]
    [InlineData("foreground", false)]
    [InlineData("screenOff", false)]
    [InlineData("otherTab", false)]
    [InlineData("settings", false)]
    [InlineData("foreground", true)]
    [InlineData("screenOff", true)]
    [InlineData("otherTab", true)]
    [InlineData("settings", true)]
    public void The_end_of_the_condition_cancels_the_round_timer_and_keeps_the_answers(string end, bool screen)
    {
        Start();
        Stored(Computer(A));
        var ask = Ask(View(Shows(screen)));

        var result = end switch
        {
            "foreground" => ForegroundStream(),
            "screenOff" => Step(new DisplayStateChanged(false)),
            "otherTab" => View(new ViewChanged(ShellView.Home, AppCategory.Video)),
            _ => View(new ViewChanged(ShellView.Settings)),
        };

        Assert.Contains(result.Commands, command => command is CancelTimer { TimerId: MoonlightPolicy.TimerId });
        Assert.DoesNotContain(result.Commands, command => command is AskMoonlightComputers);

        Answer(ask, A);
        Assert.Equal(ComputerState.On, State(A));

        _time.Advance(TimeSpan.FromSeconds(60));
        var late = Step(new TimerElapsed(MoonlightPolicy.TimerId));
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
    }

    [Theory]
    [MemberData(nameof(Views))]
    public void A_return_before_20_seconds_waits_for_the_next_round_with_the_last_state(bool screen)
    {
        Start();
        Stored(Computer(A));
        Answer(Ask(View(Shows(screen))), A);
        View(new ViewChanged(ShellView.Settings));

        _time.Advance(TimeSpan.FromSeconds(10));
        var back = View(Shows(screen));

        Assert.DoesNotContain(back.Commands, command => command is AskMoonlightComputers);
        Assert.Equal(T0.AddSeconds(20), Timer(back).Due);
        Assert.Equal(ComputerState.On, State(A));
        Assert.Equal([A], Ask(Elapse(10)).HostIds);
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(45, false)]
    [InlineData(20, true)]
    [InlineData(45, true)]
    public void A_return_after_20_seconds_starts_a_round_at_once_and_says_that_it_checks(int seconds, bool screen)
    {
        Start();
        Stored(Computer(A));
        Answer(Ask(View(Shows(screen))), A);
        View(new ViewChanged(ShellView.Home, AppCategory.Video));

        _time.Advance(TimeSpan.FromSeconds(seconds));
        var back = View(Shows(screen));

        Assert.Equal([A], Ask(back).HostIds);
        Assert.Equal(ComputerState.Checking, State(A));
        Assert.Equal(_time.GetUtcNow().AddSeconds(20), Timer(back).Due);
    }

    [Theory]
    [MemberData(nameof(Views))]
    public void A_new_computer_is_asked_alone_and_the_rounds_keep_their_time(bool screen)
    {
        Start();
        Stored(Computer(A));
        Answer(Ask(View(Shows(screen))), A);
        _time.Advance(TimeSpan.FromSeconds(5));
        ForegroundStream();
        var end = Step(new ProcessExited(Stream));
        Assert.DoesNotContain(end.Commands, command => command is AskMoonlightComputers);

        var added = Stored(Computer(A), Computer(C));

        Assert.Equal([C], Ask(added).HostIds);
        Assert.Equal(ComputerState.Checking, State(C));
        Assert.Equal(ComputerState.On, State(A));
        Assert.Equal([A], Ask(Elapse(15)).HostIds.Where(id => id == A));
    }

    [Fact]
    public void The_first_computer_of_all_starts_the_first_round()
    {
        Start();
        Stored();
        Assert.Empty(View(GameTab).Commands);
        ClientEnds();
        _time.Advance(TimeSpan.FromSeconds(3));

        var added = Stored(Computer(C));

        Assert.Equal([C], Ask(added).HostIds);
        Assert.Equal(_time.GetUtcNow().AddSeconds(20), Timer(added).Due);
    }

    [Theory]
    [InlineData(true, true, ComputerState.On)]
    [InlineData(true, false, ComputerState.Off)]
    [InlineData(false, true, ComputerState.Unpaired)]
    [InlineData(false, false, ComputerState.Off)]
    public void The_state_comes_from_the_answer_and_the_pairing_of_the_store(bool paired, bool answered, ComputerState state)
    {
        Start();
        Stored(Computer(A) with { Paired = paired });

        Answer(Ask(View(GameTab)), A, answered);

        Assert.Equal(state, State(A));
    }

    [Theory]
    [MemberData(nameof(Views))]
    public void The_screen_that_comes_back_on_starts_the_rounds_again(bool screen)
    {
        Start();
        Stored(Computer(A));
        Step(new DisplayStateChanged(false));
        Assert.Empty(View(Shows(screen)).Commands);

        Assert.Equal([A], Ask(Step(new DisplayStateChanged(true))).HostIds);
    }

    [Theory]
    [InlineData(7, "TEST-GAME-1")]
    [InlineData(8, null)]
    public void A_running_game_shows_with_the_title_of_the_store(int gameId, string? title)
    {
        Start();
        Stored(Computer(A));
        var ask = Ask(View(GameTab));

        Step(new MoonlightComputerRead(ask.CmdId, A, true, RunningGame.Of(gameId)));

        Assert.Equal(new ComputerGame(title), Tile(A).Computer!.Game);
    }

    [Fact]
    public void The_log_gets_a_change_of_the_settled_state_and_no_round()
    {
        Start();
        Stored(Computer(A));
        var first = View(GameTab);
        Assert.Empty(first.ComputerStateChanges);

        var on = Answer(Ask(first), A);
        Assert.Equal(new ComputerStateChange(A, null, ComputerState.On), Assert.Single(on.ComputerStateChanges));
        var again = Answer(Ask(Elapse(20)), A);
        Assert.Empty(again.ComputerStateChanges);
        var off = Answer(Ask(Elapse(20)), A, answered: false);
        Assert.Equal(new ComputerStateChange(A, ComputerState.On, ComputerState.Off), Assert.Single(off.ComputerStateChanges));
    }

    [Fact]
    public void An_unreadable_store_keeps_the_computers_and_shows_the_hidden_app_until_it_ends()
    {
        Start(Computer(A));
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);

        var unreadable = Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Unreadable, MoonlightStoreError.UnknownFormat, []));

        Assert.Equal(MoonlightStoreError.UnknownFormat, unreadable.MoonlightStoreUnreadable);
        Assert.Equal([A], ComputerTiles());
        Assert.False(_snapshot.ComputersUnreadable);
        Assert.Contains(_snapshot.Apps, app => app.AppId == WholeApp);
        Assert.Contains(unreadable.Commands, command => command is ProbeExisting { AppId: WholeApp });

        // It starts, and its end reads the store again; while it runs, a readable store does not take the tile away.
        Assert.Single(Step(new LaunchApp(WholeApp)).Commands.OfType<StartApp>());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));
        ClientEnds();
        Stored(Computer(A));
        Assert.Contains(_snapshot.Apps, app => app.AppId == WholeApp);

        Step(new ProcessExited(WholeApp, ExitCode: 0));
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);
    }

    // INV-4 for a choice of the user, not only for the tile that is hidden by default.
    [Fact]
    public void An_unreadable_store_shows_the_tile_of_Moonlight_that_the_user_hid()
    {
        var hidden = Preferences.NewInstall with { Tiles = new Dictionary<string, TilePreference> { [WholeApp] = new(true) } };
        Start(Config(Computer(A)) with { InternalMoonlightAppId = null, Preferences = hidden });
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);

        Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Unreadable, MoonlightStoreError.UnknownFormat, []));

        Assert.Contains(_snapshot.Apps, app => app.AppId == WholeApp);
        Assert.Single(Step(new LaunchApp(WholeApp)).Commands.OfType<StartApp>());
    }

    [Fact]
    public void An_unreadable_store_with_no_memory_says_so_under_the_game_tiles()
    {
        Start();

        Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Unreadable, MoonlightStoreError.AccessDenied, []));

        Assert.True(_snapshot.ComputersUnreadable);
        Assert.Contains(_snapshot.Apps, app => app.AppId == WholeApp);
    }

    [Fact]
    public void Remembered_computers_are_in_the_first_snapshot_and_say_that_they_are_checked()
    {
        var config = Config(Computer(A), Computer(B));

        var first = ShellSnapshotFactory.FromConfig(new ConfigResult(config, []), rev: 0);
        Start(Computer(A), Computer(B));

        foreach (var snapshot in new[] { first, _snapshot })
        {
            Assert.Equal([A, B], snapshot.Apps.Where(app => app.Computer is not null).Select(app => app.AppId));
            Assert.All(snapshot.Apps.Where(app => app.Computer is not null), app => Assert.Equal(ComputerState.Checking, app.Computer!.State));
            Assert.DoesNotContain(snapshot.Apps, app => app.AppId == WholeApp);
        }
    }

    [Fact]
    public void Without_an_order_of_the_user_the_computers_stand_at_the_end_of_the_game_tab()
    {
        var first = ShellSnapshotFactory.FromConfig(new ConfigResult(Config(Computer(A), Computer(B)), []), rev: 0);
        Start();
        Stored(Computer(A), Computer(B));

        Assert.Equal([Stream, A, B], GameTiles(hidden: false));
        Assert.Equal([Stream, A, B], first.Apps.Where(app => app.Category == AppCategory.Game).Select(app => app.AppId));
    }

    [Fact]
    public void With_the_built_in_registry_the_first_computers_stand_before_the_tile_of_Moonlight()
    {
        var config = Config(Computer(A) with { Leading = true }, Computer(B)) with { AppsBuiltIn = true, InternalMoonlightAppId = null };

        var first = ShellSnapshotFactory.FromConfig(new ConfigResult(config, []), rev: 0);
        Start(config);

        Assert.Equal([Stream, A, WholeApp, B], GameTiles(hidden: false));
        Assert.Equal([Stream, A, WholeApp, B], first.Apps.Where(app => app.Category == AppCategory.Game).Select(app => app.AppId));
    }

    [Fact]
    public void With_every_computer_tile_hidden_nothing_asks_the_network()
    {
        Start();
        Stored(Computer(A), Computer(B));
        var first = Ask(View(GameTab));
        // A computer with a question that runs gets no second one, so both answer before the tiles go.
        Answer(first, A);
        Answer(first, B);

        SetHidden(A, hidden: true);
        var write = Assert.Single(Step(new ChangeSetting("h", new SetTileHidden(B, true))).Commands.OfType<ApplyPreferenceChange>());
        _preferences = _preferences with { Tiles = new Dictionary<string, TilePreference>(_preferences.Tiles) { [B] = new(true) } };
        var hidden = Step(new PreferencesChanged(write.CmdId, _preferences));

        Assert.Contains(hidden.Commands, command => command is CancelTimer { TimerId: MoonlightPolicy.TimerId });
        Assert.DoesNotContain(Elapse(40).Commands, command => command is AskMoonlightComputers or ScheduleTimer);

        // One computer shown again brings the rounds back, to every computer.
        var show = Assert.Single(Step(new ChangeSetting("s", new SetTileHidden(A, false))).Commands.OfType<ApplyPreferenceChange>());
        _preferences = _preferences with { Tiles = new Dictionary<string, TilePreference>(_preferences.Tiles) { [A] = new(false) } };
        Assert.Equal([A, B], Ask(Step(new PreferencesChanged(show.CmdId, _preferences))).HostIds);
    }

    [Fact]
    public void The_hidden_tile_of_Moonlight_can_be_shown_by_the_user()
    {
        Start();
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);

        var write = Assert.Single(Step(new ChangeSetting("s", new SetTileHidden(WholeApp, false))).Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(new TileHiddenPreference(WholeApp, false), write.Change);
        Changed(write, _preferences with { Tiles = new Dictionary<string, TilePreference> { [WholeApp] = new(false) } });

        Assert.Contains(_snapshot.Apps, app => app.AppId == WholeApp);
    }

    [Fact]
    public void With_a_visible_tile_of_Moonlight_an_unreadable_store_still_says_so_until_it_is_readable()
    {
        Start(Config() with { InternalMoonlightAppId = null });

        Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Unreadable, MoonlightStoreError.ReadFailed, []));
        Assert.True(_snapshot.ComputersUnreadable);

        ClientEnds();
        var readable = Stored();

        Assert.False(Assert.IsType<ShellSnapshot>(readable.Snapshot).ComputersUnreadable);
    }

    [Fact]
    public void The_list_of_programs_comes_also_when_there_are_computers()
    {
        Start(Computer(A));

        var read = Assert.Single(Step(new RequestPrograms()).Commands.OfType<ReadPrograms>());
        var answer = Step(new ProgramsRead(read.CmdId) { Programs = [new ProgramEntry("k1", "Kodi", @"C:\Apps\Kodi\kodi.exe", [], null)] });

        Assert.Single(Assert.IsType<ShellPrograms>(answer.Programs).Programs);
    }

    private static MoonlightComputer Computer(string hostId) => new(hostId, "TEST-PC-1", true, [new MoonlightGame(7, "TEST-GAME-1")]);

    private static LoadedConfig Config(params MoonlightComputer[] remembered) => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp(Stream, AppCategory.Game, "PC", "pc.png", "127.0.0.1", "Desktop"),
            new MoonlightApp(WholeApp, AppCategory.Game, "Moonlight", "moonlight.png"),
        ]),
        new InputConfig([], []),
        new Settings())
    {
        InternalMoonlightAppId = WholeApp,
        Computers = remembered,
    };

    private OrchestratorResult Start(params MoonlightComputer[] remembered) => Start(Config(remembered));

    private OrchestratorResult Start(LoadedConfig config)
    {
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

        foreach (var read in result.Commands.OfType<ReadMoonlightStore>())
        {
            _storeRead = read.CmdId;
        }

        return result;
    }

    private OrchestratorResult Stored(params MoonlightComputer[] computers) =>
        Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Ok, null, computers));

    private OrchestratorResult View(ViewChanged view) => Step(view);

    private OrchestratorResult Elapse(int seconds)
    {
        _time.Advance(TimeSpan.FromSeconds(seconds));
        return Step(new TimerElapsed(MoonlightPolicy.TimerId));
    }

    private static AskMoonlightComputers Ask(OrchestratorResult result) => Assert.Single(result.Commands.OfType<AskMoonlightComputers>());

    private static ScheduleTimer Timer(OrchestratorResult result) =>
        Assert.Single(result.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId == MoonlightPolicy.TimerId);

    private OrchestratorResult Answer(AskMoonlightComputers ask, string hostId, bool answered = true) =>
        Step(new MoonlightComputerRead(ask.CmdId, hostId, answered, RunningGame.Unknown));

    private OrchestratorResult ForegroundStream()
    {
        Step(new LaunchApp(Stream));
        return Step(new AppWindowAttached(Stream, 0x11, 4321, Adopted: false));
    }

    // A start and a confirmed close of the client of the stream tile, so the tile can start again.
    private OrchestratorResult ClientEnds()
    {
        ForegroundStream();
        Step(new CloseApp(Stream));
        return Step(new ProcessExited(Stream));
    }

    private void SetHidden(string appId, bool hidden)
    {
        var write = Assert.Single(Step(new ChangeSetting("h", new SetTileHidden(appId, hidden))).Commands.OfType<ApplyPreferenceChange>());
        var tiles = new Dictionary<string, TilePreference>(_preferences.Tiles) { [appId] = new(hidden) };
        Changed(write, _preferences with { Tiles = tiles });
    }

    private void Changed(ApplyPreferenceChange write, Preferences preferences)
    {
        _preferences = preferences;
        Step(new PreferencesChanged(write.CmdId, preferences));
    }

    private AppSnapshot Tile(string appId) => Assert.Single(_snapshot.Apps, app => app.AppId == appId);

    private ComputerState State(string hostId) => Tile(hostId).Computer!.State;

    private string[] ComputerTiles() => _snapshot.Apps.Where(app => app.Computer is not null).Select(app => app.AppId).ToArray();

    // Every tile of the Game tab, in the order of the settings.
    private string[] GameTiles(bool hidden)
    {
        var shown = _snapshot.Apps.Where(app => app.Category == AppCategory.Game).Select(app => app.AppId).ToList();
        if (hidden)
        {
            shown.AddRange(new[] { A, WholeApp }.Where(id => !shown.Contains(id)));
        }

        return [.. shown];
    }
}
