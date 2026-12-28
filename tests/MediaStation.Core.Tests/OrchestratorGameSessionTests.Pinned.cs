using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

// The pinned games (E03-REQ-17, E03-REQ-18, ticket 3.9): the pin and the unpin, the state of the tile, the return to it, the rounds of hidden computers and
// the adoption of a client. All names and ids are made up.
public partial class OrchestratorGameSessionTests
{
    private JsonObject _file = [];

    // ----- The pin and the unpin -----

    [Fact]
    public void A_pin_writes_once_and_the_tile_then_stands_last_on_the_Game_tab()
    {
        Ready();
        var before = _snapshot.Apps.Select(app => app.AppId).ToArray();

        var step = Change(new PinGame(A, 1));

        var write = Assert.IsType<PinnedGamePreference>(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()).Change);
        Assert.Equal((A, 1, "TEST-GAME-1"), (write.Game.HostId, write.Game.GameId, write.Game.Title));
        Assert.Matches("^game-[0-9a-f]{8}$", write.Game.Id);
        Assert.Empty(step.SettingResults);
        Assert.Equal(before, _snapshot.Apps.Select(app => app.AppId).ToArray());

        var stored = Confirm(step);

        var result = Assert.Single(stored.SettingResults);
        Assert.Equal((true, write.Game.Id), (result.Ok, result.Args!["appId"]));
        var tile = _snapshot.Apps.Last(app => app.Category == AppCategory.Game);
        Assert.Equal(
            new AppSnapshot(write.Game.Id, AppCategory.Game, AppLifecycleState.NotRunning, "TEST-GAME-1", null, AppType.Moonlight, null, null, null, null,
                new PinnedGameSnapshot(A, 1, ComputerState.On, Running: false, GameEnded: false)),
            tile);
        Assert.Equal(write.Game.Id, Shown(A).Games.Single(game => game.GameId == 1).PinnedAppId);
        Assert.Null(Shown(A).Games.Single(game => game.GameId == 2).PinnedAppId);
        Assert.Contains(write.Game.Id, _preferences.Order[AppCategory.Game]);

        // A computer that Moonlight adds later stands after the pinned game.
        StoredAgain(
            new MoonlightComputer(A, "TEST-PC-1", true, [Game(1), Game(2)]),
            new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]),
            new MoonlightComputer("host-00000000-0000-4000-8000-000000000003", "TEST-PC-3", true, []));
        var games = _snapshot.Apps.Where(app => app.Category == AppCategory.Game).Select(app => app.AppId).ToList();
        Assert.True(games.IndexOf(write.Game.Id) < games.IndexOf("host-00000000-0000-4000-8000-000000000003"));
    }

    [Fact]
    public void A_second_pin_of_a_game_gives_the_same_tile_with_at_most_one_write()
    {
        Ready();
        var first = Change(new PinGame(A, 1), "s-first");

        var during = Change(new PinGame(A, 1), "s-second");

        Assert.Empty(during.Commands);
        var stored = Confirm(first);
        Assert.Equal("s-second", Assert.Single(stored.SettingResults).ChangeId);
        var id = stored.SettingResults[0].Args!["appId"];

        var after = Change(new PinGame(A, 1));

        Assert.Empty(after.Commands);
        Assert.Equal((true, id), (Assert.Single(after.SettingResults).Ok, after.SettingResults[0].Args!["appId"]));
    }

    [Theory]
    [InlineData("host-00000000-0000-4000-8000-000000000009", 1)]
    [InlineData(A, 9)]
    public void A_pin_of_an_unknown_computer_or_game_writes_nothing(string hostId, int gameId)
    {
        Ready();

        var step = Change(new PinGame(hostId, gameId));

        Assert.Empty(step.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(SettingErrorCode.UnknownTile, Assert.Single(step.SettingResults).ErrorCode);
    }

    [Theory]
    [InlineData(1, " ")]
    [InlineData(0, "TEST-GAME-0")]
    public void A_pin_of_a_game_with_no_name_or_with_an_id_that_the_file_refuses_writes_nothing(int gameId, string title)
    {
        Ready();
        StoredAgain(new MoonlightComputer(A, "TEST-PC-1", true, [new MoonlightGame(gameId, title), Game(2)]));

        var step = Change(new PinGame(A, gameId));

        Assert.Empty(step.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(SettingErrorCode.UnknownTile, Assert.Single(step.SettingResults).ErrorCode);
    }

    [Fact]
    public void A_pin_that_cannot_be_written_gives_no_tile()
    {
        Ready();
        var write = Assert.Single(Change(new PinGame(A, 1)).Commands.OfType<ApplyPreferenceChange>());

        var failed = Step(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        Assert.Equal(SettingErrorCode.PreferencesWriteFailed, Assert.Single(failed.SettingResults).ErrorCode);
        Assert.DoesNotContain(_snapshot.Apps, app => app.PinnedGame is not null);
    }

    [Fact]
    public void An_unpin_in_the_background_takes_the_tile_and_closes_the_client_in_the_same_step_without_a_quit()
    {
        var pin = Pinned(1);
        Running(1);
        Home();
        Assert.Equal(AppLifecycleState.Background, Tile(pin).State);

        var step = Change(new UnpinGame(pin));
        Assert.Contains(_snapshot.Apps, app => app.AppId == pin);
        var stored = Confirm(step);

        Assert.Equal(Session, Assert.Single(stored.Commands.OfType<StopApp>()).AppId);
        Assert.DoesNotContain(_sent, command => command is QuitGame);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == pin);
        Assert.True(Assert.Single(stored.SettingResults).Ok);
        Assert.Null(Shown(A).Games.Single(game => game.GameId == 1).PinnedAppId);
    }

    [Fact]
    public void An_unpin_that_cannot_be_written_leaves_the_tile_and_the_session()
    {
        var pin = Pinned(1);
        Running(1);
        Home();
        var write = Assert.Single(Change(new UnpinGame(pin)).Commands.OfType<ApplyPreferenceChange>());

        var failed = Step(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        Assert.Empty(failed.Commands.OfType<StopApp>());
        Assert.Equal(AppLifecycleState.Background, Tile(pin).State);
    }

    [Fact]
    public void An_unpin_of_a_game_that_runs_only_on_the_computer_stops_nothing()
    {
        var pin = Pinned(1);
        Read(RunningGame.Of(1));
        Assert.True(Tile(pin).PinnedGame!.Running);

        var stored = Confirm(Change(new UnpinGame(pin)));

        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == pin);
        Assert.Empty(stored.Commands.OfType<StopApp>());
        Assert.DoesNotContain(_sent, command => command is QuitGame or StopApp);
        Assert.Equal(SettingErrorCode.UnknownTile, Assert.Single(Change(new UnpinGame(pin)).SettingResults).ErrorCode);
    }

    [Fact]
    public void An_unpin_while_the_game_starts_stops_nothing()
    {
        var pin = Pinned(1);
        var launch = LaunchTile(pin, 1);
        Assert.Equal(AppLifecycleState.Starting, Tile(pin).State);

        var stored = Confirm(Change(new UnpinGame(pin)));

        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == pin);
        Assert.Empty(stored.Commands.OfType<StopApp>());
        Assert.Single(Reply(Ask(launch), RunningGame.None).Commands.OfType<StartApp>());
        Assert.DoesNotContain(_sent, command => command is QuitGame or StopApp);
    }

    [Fact]
    public void An_unpin_of_another_game_keeps_the_client_in_the_background()
    {
        var one = Pinned(1);
        var two = Pinned(2);
        Running(1);
        Home();

        var stored = Confirm(Change(new UnpinGame(two)));

        Assert.Empty(stored.Commands.OfType<StopApp>());
        Assert.Equal(AppLifecycleState.Background, Tile(one).State);
    }

    [Fact]
    public void An_end_on_another_computer_does_not_keep_the_client_of_the_unpinned_game()
    {
        var pin = Pinned(1);
        Running(1);
        Home();
        _time.Advance(MoonlightPolicy.Interval);
        Step(new ViewChanged(ShellView.Home, Tab: AppCategory.Game));
        _time.Advance(MoonlightPolicy.Interval);
        var ask = Ask(Step(new TimerElapsed(MoonlightPolicy.TimerId)));
        foreach (var hostId in ask.HostIds)
        {
            Step(new MoonlightComputerRead(ask.CmdId, hostId, true, RunningGame.Of(hostId == A ? 1 : 3)));
        }

        Step(new EndGame("r-end", B, 3));
        var stored = Confirm(Change(new UnpinGame(pin)));

        Assert.Equal(Session, Assert.Single(stored.Commands.OfType<StopApp>()).AppId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_unpin_during_the_end_of_the_game_waits_for_the_end_and_closes_the_client_once(bool ends)
    {
        var pin = Pinned(1);
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());

        var stored = Confirm(Change(new UnpinGame(pin)));

        Assert.Empty(stored.Commands.OfType<StopApp>());
        var ended = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, ends ? 0 : 1))), ends ? RunningGame.None : RunningGame.Of(1));
        Assert.Equal(ends, Assert.Single(ended.GameResults).Ok);
        Assert.Equal(Session, Assert.Single(ended.Commands.OfType<StopApp>()).AppId);
        Assert.Single(_sent.OfType<QuitGame>());
    }

    [Fact]
    public void A_failed_end_keeps_the_client_of_a_game_that_is_still_pinned()
    {
        Pinned(1);
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());

        var ended = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 1))), RunningGame.Of(1));

        Assert.False(Assert.Single(ended.GameResults).Ok);
        Assert.Empty(ended.Commands.OfType<StopApp>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_game_whose_tile_was_unpinned_during_the_start_returns_to_its_computer(bool home)
    {
        var pin = Pinned(1);
        var launch = LaunchTile(pin, 1);
        Confirm(Change(new UnpinGame(pin)));
        Reply(Ask(launch), RunningGame.None);
        Attach();

        if (home)
        {
            Assert.Equal(A, Assert.Single(Home().Actions).FromAppId);
            return;
        }

        Reply(Ask(Exit()), RunningGame.None);
        Assert.Equal((A, (int?)1), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
    }

    [Fact]
    public void The_tile_is_stopping_while_its_client_disconnects()
    {
        var pin = Pinned(1);
        Running(1);
        Home();

        Step(new DisconnectGame("d-1", A));
        Assert.Equal(AppLifecycleState.Stopping, Tile(pin).State);

        Exit();
        Assert.Equal(AppLifecycleState.NotRunning, Tile(pin).State);
    }

    [Fact]
    public void A_running_pinned_game_that_left_the_list_has_the_name_of_its_pin_in_the_conflict_and_after_a_failure()
    {
        var pin = Pinned(1);
        Pinned(2);
        StoredAgain(new MoonlightComputer(A, "TEST-PC-1", true, [Game(1)]), new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]));

        Assert.Equal("TEST-GAME-2", Assert.Single(Reply(Ask(LaunchTile(pin, 1)), RunningGame.Of(2)).GameResults).Conflict!.Title);

        Reply(Ask(LaunchTile(pin, 1)), RunningGame.None);
        Reply(Ask(Exit()), RunningGame.Of(2));
        Assert.Equal("TEST-GAME-2", Tile(pin).OtherGameTitle);
    }

    [Fact]
    public void A_hide_of_the_pin_after_the_hide_of_its_computer_writes_both()
    {
        var pin = Pinned(1);
        Running(1);
        Home();

        var computer = Change(new SetTileHidden(A, true), "s-computer");
        var game = Change(new SetTileHidden(pin, true), "s-game");

        Assert.Empty(computer.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal("s-game", Assert.Single(Confirm(game).SettingResults).ChangeId);
        Assert.Equal("s-computer", Assert.Single(Confirm(Exit()).SettingResults).ChangeId);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == pin || app.AppId == A);
    }

    [Fact]
    public void A_hide_of_the_tile_cancels_the_start_that_waits()
    {
        var pin = Pinned(1);
        var launch = LaunchTile(pin, 1);

        var hide = Change(new SetTileHidden(pin, true));

        Assert.Equal(GameErrorCode.Cancelled, Assert.Single(hide.GameResults).ErrorCode);
        Assert.Single(hide.Commands.OfType<ApplyPreferenceChange>());
        Assert.Empty(Reply(Ask(launch), RunningGame.None).Commands.OfType<StartApp>());
    }

    [Fact]
    public void A_start_while_the_hide_of_its_tile_waits_is_busy()
    {
        var pin = Pinned(1);
        Running(1);
        Home();
        Change(new SetTileHidden(pin, true));

        var launch = LaunchTile(pin, 1);

        Assert.Equal(GameErrorCode.Busy, Assert.Single(launch.GameResults).ErrorCode);
        Assert.Empty(launch.Commands.OfType<AskMoonlightComputers>());
    }

    [Fact]
    public void An_unpin_drops_the_hide_that_waits()
    {
        var pin = Pinned(1);
        Running(1);
        Home();
        Change(new SetTileHidden(pin, true));

        Confirm(Change(new UnpinGame(pin)));
        var ended = Exit();

        Assert.Empty(ended.Commands.OfType<ApplyPreferenceChange>());
    }

    [Fact]
    public void Home_from_a_game_names_the_tile_that_started_it_or_for_a_hidden_computer_the_pinned_one()
    {
        var pin = Pinned(1);
        Reply(Ask(LaunchTile(pin, 1)), RunningGame.None);
        Attach();

        Assert.Equal(pin, Assert.Single(Home().Actions).FromAppId);

        Exit();
        Confirm(Change(new SetTileHidden(A, true)));
        Running(1);

        Assert.Equal(pin, Assert.Single(Home().Actions).FromAppId);
    }

    [Fact]
    public void A_return_to_the_window_from_the_tile_makes_the_tile_the_place_of_return()
    {
        var pin = Pinned(1);
        Running(1);
        Home();

        LaunchTile(pin, 1);
        Reply(Ask(Exit()), RunningGame.None);

        Assert.Equal((pin, (int?)null), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
    }

    [Fact]
    public void The_tile_is_stopping_while_its_game_ends()
    {
        var pin = Pinned(1);
        Read(RunningGame.Of(1));

        Step(new EndGame("r-end", A, 1));

        Assert.Equal(AppLifecycleState.Stopping, Tile(pin).State);
    }

    [Fact]
    public void A_replace_starts_a_pinned_game_that_left_the_list()
    {
        var pin = Pinned(1);
        StoredAgain(new MoonlightComputer(A, "TEST-PC-1", true, [Game(2)]), new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]));

        // The user confirms the end of the game that the dialog names.
        Assert.Equal(2, Assert.Single(Reply(Ask(LaunchTile(pin, 1)), RunningGame.Of(2)).GameResults).Conflict!.GameId);
        var launch = Step(new LaunchGame("r-replace", A, 1, ReplaceRunning: true, AppId: pin));
        var reply = Reply(Ask(launch), RunningGame.Of(2));

        Assert.Single(reply.Commands.OfType<QuitGame>());
    }

    [Fact]
    public void A_hide_in_the_background_closes_the_client_without_a_quit_and_then_writes()
    {
        var pin = Pinned(1);
        Running(1);
        Home();

        var hide = Change(new SetTileHidden(pin, true));

        Assert.Equal(Session, Assert.Single(hide.Commands.OfType<StopApp>()).AppId);
        Assert.Empty(hide.Commands.OfType<ApplyPreferenceChange>());
        var ended = Exit();
        Confirm(ended);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == pin);
        Assert.DoesNotContain(_sent, command => command is QuitGame);
        // A hidden tile is still the tile of its game, so the screen of the computer offers no second pin.
        Assert.Equal(pin, Shown(A).Games.Single(game => game.GameId == 1).PinnedAppId);
    }

    [Fact]
    public void A_hide_whose_client_does_not_close_leaves_the_tile()
    {
        var pin = Pinned(1);
        Running(1);
        Home();
        var hide = Change(new SetTileHidden(pin, true));
        var deadline = Assert.Single(hide.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Session);

        var late = Step(new TimerElapsed(deadline.TimerId));

        Assert.Equal(SettingErrorCode.AppCloseFailed, Assert.Single(late.SettingResults).ErrorCode);
        Assert.Contains(_snapshot.Apps, app => app.AppId == pin);
    }

    [Fact]
    public void A_new_name_shows_at_once_and_an_empty_one_gives_the_clean_title_of_the_game()
    {
        var pin = Pinned(1);

        Rename(pin, "TEST-NAME");
        Assert.Equal("TEST-NAME", Tile(pin).Title);

        Rename(pin, "");
        Assert.Equal("TEST-GAME-1", Tile(pin).Title);
    }

    [Fact]
    public void The_tile_takes_the_cover_of_the_catalog_also_at_the_next_start()
    {
        var pin = Pinned(1);
        Assert.Null(Tile(pin).Icon);
        MoonlightGame[] games = [Game(1) with { Cover = "TEST-COVER.png" }, Game(2)];

        StoredAgain(new MoonlightComputer(A, "TEST-PC-1", true, games), new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]));

        var cover = new ImageRef(ImageHost.Images, "TEST-COVER.png");
        Assert.Equal(cover, Tile(pin).Icon);
        var config = Config() with { Preferences = _preferences, Computers = [new MoonlightComputer(A, "TEST-PC-1", true, games)] };
        var started = new CoreOrchestrator(config, _time, moonlightCatalog: true).Handle(new OrchestratorStarted());
        Assert.Equal(cover, Assert.Single(started.Snapshot!.Apps, app => app.AppId == pin).Icon);
    }

    // ----- The state of the tile -----

    [Fact]
    public void OK_on_the_tile_starts_the_game_and_the_tile_follows_the_session()
    {
        var pin = Pinned(1);

        var launch = LaunchTile(pin, 1);
        Assert.Equal(AppLifecycleState.Starting, Tile(pin).State);
        Reply(Ask(launch), RunningGame.None);
        Attach();
        Assert.Equal(AppLifecycleState.Foreground, _orchestratorState());
        Home();

        Assert.Equal(AppLifecycleState.Background, Tile(pin).State);
        Assert.False(Tile(pin).PinnedGame!.GameEnded);

        Read(RunningGame.None);
        Assert.Equal((AppLifecycleState.Background, true), (Tile(pin).State, Tile(pin).PinnedGame!.GameEnded));

        AppLifecycleState _orchestratorState() => Tile(pin).State;
    }

    [Fact]
    public void The_game_from_a_tile_returns_to_that_tile_and_the_game_from_the_screen_returns_as_before()
    {
        var pin = Pinned(1);
        Reply(Ask(LaunchTile(pin, 1)), RunningGame.None);
        Attach();

        Reply(Ask(Exit()), RunningGame.None);

        Assert.Equal((pin, (int?)null), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));

        Running(1);
        Reply(Ask(Exit()), RunningGame.None);

        Assert.Equal((A, (int?)1), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
    }

    [Fact]
    public void The_tile_of_another_game_in_the_request_counts_as_none()
    {
        var one = Pinned(1);
        var other = Pinned(2);
        Reply(Ask(LaunchTile(other, 1)), RunningGame.None);
        Attach();

        Reply(Ask(Exit()), RunningGame.None);

        Assert.Equal((A, (int?)1), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
        Assert.NotEqual(one, _snapshot.FocusRequest.Target);
    }

    [Theory]
    [InlineData(2, "TEST-GAME-2")]
    [InlineData(1, null)]
    [InlineData(null, null)]
    public void A_failed_start_names_only_another_game_of_the_computer(int? running, string? title)
    {
        var pin = Pinned(1);
        var second = Pinned(2);
        Reply(Ask(LaunchTile(pin, 1)), RunningGame.None);

        Reply(Ask(Exit()), running is { } id ? RunningGame.Of(id) : RunningGame.None);

        Assert.Equal(AppLifecycleState.Failed, Tile(pin).State);
        Assert.Equal(title, Tile(pin).OtherGameTitle);
        Assert.Equal((AppLifecycleState.NotRunning, (string?)null), (Tile(second).State, Tile(second).OtherGameTitle));
    }

    [Fact]
    public void A_conflict_leaves_the_tile_as_it_was()
    {
        var pin = Pinned(1);

        var reply = Reply(Ask(LaunchTile(pin, 1)), RunningGame.Of(2));

        Assert.Equal(2, Assert.Single(reply.GameResults).Conflict!.GameId);
        Assert.Equal((AppLifecycleState.NotRunning, (string?)null), (Tile(pin).State, Tile(pin).OtherGameTitle));
    }

    [Fact]
    public void A_lost_connection_fails_the_tile_until_the_next_game_starts_and_names_no_game()
    {
        var pin = Pinned(1);
        Running(1);

        Reply(Ask(Step(new StreamWindowLost(Session))), RunningGame.Of(1));

        Assert.Equal((AppLifecycleState.Failed, (string?)null), (Tile(pin).State, Tile(pin).OtherGameTitle));

        // The computer off does not hide the failure.
        Read(RunningGame.None, answered: false);
        Assert.Equal((AppLifecycleState.Failed, ComputerState.Off), (Tile(pin).State, Tile(pin).PinnedGame!.Computer));

        Exit();
        Read(RunningGame.None);
        Reply(Ask(Launch(2)), RunningGame.None);

        Assert.Equal(AppLifecycleState.NotRunning, Tile(pin).State);
    }

    [Fact]
    public void Without_the_computer_or_without_Moonlight_the_tile_says_why()
    {
        var pin = Pinned(1, program: true);

        StoredAgain(new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]));

        Assert.Equal((AppLifecycleState.Unavailable, (UnavailableReason?)UnavailableReason.HostMissing), (Tile(pin).State, Tile(pin).UnavailableReason));

        Step(new CommandFailed(999, ErrorCode.ClientNotFound));
        Step(new MoonlightProgramRead(_programRead, MoonlightProgramState.Missing, null, null));

        Assert.Equal(UnavailableReason.MoonlightMissing, Tile(pin).UnavailableReason);
    }

    [Fact]
    public void A_game_that_left_the_list_starts_with_the_title_of_the_pin()
    {
        var pin = Pinned(1);
        StoredAgain(new MoonlightComputer(A, "TEST-PC-1", true, [Game(2)]), new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]));

        var reply = Reply(Ask(LaunchTile(pin, 1)), RunningGame.None);

        var registry = Assert.Single(reply.Commands.OfType<SetAppRegistry>());
        Assert.Equal("TEST-GAME-1", Assert.IsType<MoonlightApp>(Assert.Single(registry.Entries, entry => entry.Id == Session)).App);
        Assert.Single(reply.Commands.OfType<StartApp>());
    }

    // ----- The rounds and the restart -----

    [Fact]
    public void A_visible_pinned_game_of_a_hidden_computer_keeps_only_its_computer_in_the_rounds()
    {
        var pin = Pinned(1);
        Confirm(Change(new SetTileHidden(A, true)));
        Confirm(Change(new SetTileHidden(B, true)));
        var first = Step(new ViewChanged(ShellView.Home, Tab: AppCategory.Game));
        var asked = first.Commands.OfType<AskMoonlightComputers>().ToList();

        for (var round = 0; round < 2; round++)
        {
            _time.Advance(MoonlightPolicy.Interval);
            var next = Step(new TimerElapsed(MoonlightPolicy.TimerId));
            asked.AddRange(next.Commands.OfType<AskMoonlightComputers>());
        }

        Assert.NotEmpty(asked);
        Assert.All(asked, ask => Assert.Equal([A], ask.HostIds));

        var hide = Change(new SetTileHidden(pin, true));
        var stored = Confirm(hide);

        Assert.Contains(stored.Commands, command => command is CancelTimer timer && timer.TimerId == MoonlightPolicy.TimerId);
        _time.Advance(MoonlightPolicy.Interval);
        Assert.Empty(Step(new TimerElapsed(MoonlightPolicy.TimerId)).Commands.OfType<AskMoonlightComputers>());
    }

    [Fact]
    public void A_computer_shown_again_is_asked_at_once_after_rounds_for_a_pinned_game_only()
    {
        Pinned(1);
        Confirm(Change(new SetTileHidden(A, true)));
        Confirm(Change(new SetTileHidden(B, true)));
        Step(new ViewChanged(ShellView.Home, Tab: AppCategory.Game));
        _time.Advance(MoonlightPolicy.Interval);
        var alone = Ask(Step(new TimerElapsed(MoonlightPolicy.TimerId)));
        foreach (var hostId in alone.HostIds)
        {
            Step(new MoonlightComputerRead(alone.CmdId, hostId, true, RunningGame.None));
        }

        var shown = Confirm(Change(new SetTileHidden(B, false)));

        Assert.Contains(B, Ask(shown).HostIds);
    }

    [Fact]
    public void A_pinned_game_shown_again_has_its_computer_asked_at_once_while_every_computer_is_hidden()
    {
        Pinned(1);
        var other = Assert.Single(Confirm(Change(new PinGame(B, 3))).SettingResults).Args!["appId"];
        Read(RunningGame.None);
        Confirm(Change(new SetTileHidden(A, true)));
        Confirm(Change(new SetTileHidden(B, true)));
        Confirm(Change(new SetTileHidden(other, true)));
        Step(new ViewChanged(ShellView.Home, Tab: AppCategory.Game));
        _time.Advance(MoonlightPolicy.Interval);
        var alone = Ask(Step(new TimerElapsed(MoonlightPolicy.TimerId)));
        Assert.Equal([A], alone.HostIds);
        Reply(alone, RunningGame.None);

        var shown = Confirm(Change(new SetTileHidden(other, false)));

        Assert.Contains(B, Ask(shown).HostIds);
    }

    [Fact]
    public void A_restart_does_not_probe_for_a_hidden_pinned_game_of_a_hidden_computer()
    {
        var pin = Pinned(1);
        Confirm(Change(new SetTileHidden(A, true)));
        Confirm(Change(new SetTileHidden(pin, true)));
        var config = Config() with { Preferences = _preferences, Computers = [new MoonlightComputer(A, "TEST-PC-1", true, [Game(1)])] };

        var started = new CoreOrchestrator(config, _time, moonlightCatalog: true).Handle(new OrchestratorStarted());

        Assert.DoesNotContain(started.Commands.OfType<ProbeExisting>(), probe => probe.Games.Any(game => game.HostId == A));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_restart_shows_the_pinned_game_in_its_place_at_once_and_probes_for_its_client(bool listed)
    {
        var pin = Pinned(1);
        Confirm(Change(new SetTileHidden(A, true)));
        var tiles = _snapshot.Apps.Select(app => app.AppId).ToArray();
        var config = Config() with
        {
            Preferences = _preferences,
            // The list of the next run can have lost the game: the title of the pin finds its client.
            Computers =
            [
                new MoonlightComputer(A, "TEST-PC-1", true, listed ? [Game(1), Game(2)] : [Game(2)]),
                new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]),
            ],
        };
        var orchestrator = new CoreOrchestrator(config, _time, moonlightCatalog: true);

        var started = orchestrator.Handle(new OrchestratorStarted());

        Assert.Equal(tiles, started.Snapshot!.Apps.Select(app => app.AppId).ToArray());
        var probe = Assert.Single(started.Commands.OfType<ProbeExisting>(), probe => probe.AppId == Session);
        Assert.Contains(probe.Games, game => game.HostId == A && game.GameId == 1 && game.Title == "TEST-GAME-1");
        Assert.DoesNotContain(probe.Games, game => game.HostId == A && game.GameId == 2);

        var adopted = orchestrator.Handle(new AppWindowAttached(Session, Window, 5000, Adopted: true, Game: new AttachedGame(A, 1)));

        Assert.Equal(AppLifecycleState.Background, Assert.Single(adopted.Snapshot!.Apps, app => app.AppId == pin).State);
    }

    [Fact]
    public void No_title_of_a_pin_is_in_the_text_of_a_change_or_of_the_preferences()
    {
        var step = Change(new PinGame(A, 1), ready: true);
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        Confirm(step);

        var texts = new object[] { write, write.Change, _preferences, _preferences.PinnedGames[0], Tile(_preferences.PinnedGames[0].Id) };

        Assert.All(texts, value => Assert.DoesNotContain("TEST-", value.ToString()));
    }

    // ----- The harness of the pinned games -----

    private OrchestratorResult Change(SettingChange change, string? changeId = null) => Step(new ChangeSetting(changeId ?? $"s-{++_requests}", change));

    private OrchestratorResult Change(SettingChange change, bool ready)
    {
        if (ready)
        {
            Ready();
        }

        return Change(change);
    }

    // The store's answer to the write of the step: the file after the change, read back as at a restart.
    private OrchestratorResult Confirm(OrchestratorResult step)
    {
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        _file = SettingsReducer.Apply(_file, write.Change, _preferences);
        _preferences = PreferencesReader.Read(_file, hasTechnicalFile: false).Preferences!;
        return Step(new PreferencesChanged(write.CmdId, _preferences));
    }

    // The two computers of Ready with the game of the computer A pinned.
    private string Pinned(int gameId, bool program = false)
    {
        if (_orchestrator is null)
        {
            Ready(program: program);
        }

        var stored = Confirm(Change(new PinGame(A, gameId)));
        return Assert.Single(stored.SettingResults).Args!["appId"];
    }

    // The store answers only a new question. A request for a computer that is not in the list reads it again.
    private OrchestratorResult StoredAgain(params MoonlightComputer[] computers)
    {
        Step(new LaunchGame($"r-{++_requests}", "host-00000000-0000-4000-8000-000000000009", 1));
        return Stored(computers);
    }

    private OrchestratorResult LaunchTile(string appId, int gameId) => Step(new LaunchGame($"r-{++_requests}", A, gameId, AppId: appId));

    private void Rename(string appId, string title)
    {
        var show = Assert.Single(Step(new OpenTextField(OskTextField.TileTitle, appId)).Commands.OfType<ShowOsk>());
        Step(new OskCloseRequested(show.ShowId, OskCloseKey.Done));
        var commit = Step(new CommitText(show.ShowId, $"s-{++_requests}", OskTextField.TileTitle, title, appId));
        Confirm(commit);
    }
}
