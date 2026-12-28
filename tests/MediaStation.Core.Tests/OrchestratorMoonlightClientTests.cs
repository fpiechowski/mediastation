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
/// One Moonlight client at a time in the Orchestrator (AD-30, E03-REQ-15): the tile of the Moonlight program, the close of the client of before with no
/// <c>quit</c>, the start that waits for it and the client of before a restart of MediaStation. All names, ids and paths are made up.
/// </summary>
public class OrchestratorMoonlightClientTests
{
    private const string A = "host-00000000-0000-4000-8000-000000000001";
    private const string B = "host-00000000-0000-4000-8000-000000000002";
    private const string Uuid = "00000000-0000-4000-8000-000000000001";
    private const string Exe = @"C:\TEST\Moonlight\Moonlight.exe";
    private const string OtherExe = @"C:\TEST\Other\Moonlight.exe";
    private const string WholeApp = "moonlight-app";
    private const string Legacy = "old-stream";
    private const string Program = "program-client";
    private const string OtherFile = "other-file";
    private const string NameOnly = "name-only";
    private const string Store = "store-program";
    private const string Session = "moonlight-session";
    private const string Game = "game";
    private const string Open = "open";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly Dictionary<string, int> _pids = new(StringComparer.Ordinal);
    private CoreOrchestrator _orchestrator = null!;
    private ShellSnapshot _snapshot = null!;
    private ShellMoonlight? _moonlight;
    private long _storeRead;
    private long _programRead;
    private long _actionTime;
    private int _requests;
    private int _nextPid = 100;

    // ----- M: who closes whom -----

    [Fact]
    public void A_game_after_the_program_tile_closes_it_after_the_answer_and_starts_only_after_its_end()
    {
        Ready();
        Running(Program);

        var launch = Launch(1);
        Assert.Empty(launch.Commands.OfType<StopApp>());
        var reply = Reply(Ask(launch), RunningGame.None);

        AssertDisconnect(reply, Program);
        Assert.DoesNotContain(reply.Commands, command => command is StartApp or SetAppRegistry);
        Assert.Equal(AppLifecycleState.Stopping, Tile(Program).State);

        var ended = Exit(Program);

        var commands = ended.Commands.ToList();
        Assert.True(commands.FindIndex(command => command is SetAppRegistry) < commands.FindIndex(command => command is StartApp));
        Assert.Equal(Session, Assert.Single(ended.Commands.OfType<StartApp>()).AppId);
        Assert.True(Assert.Single(ended.GameResults).Ok);
        Assert.Equal(AppLifecycleState.NotRunning, Tile(Program).State);
    }

    [Fact]
    public void End_and_start_new_closes_the_program_tile_after_quit_and_starts_only_after_its_end()
    {
        Ready();
        Running(Program);
        Reply(Ask(Launch(1)), RunningGame.Of(2));

        var replace = Step(new LaunchGame($"r-{++_requests}", A, 1, ReplaceRunning: true));
        var quit = Assert.Single(Reply(Ask(replace), RunningGame.Of(2)).Commands.OfType<QuitGame>());
        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.None);

        AssertDisconnect(reply, Program);
        Assert.DoesNotContain(reply.Commands, command => command is StartApp or QuitGame);

        var ended = Exit(Program);

        Assert.Equal(Session, Assert.Single(ended.Commands.OfType<StartApp>()).AppId);
        Assert.True(Assert.Single(ended.GameResults).Ok);
    }

    // `quit` of "End the game" can end the stream of a new client, so a tile of Moonlight waits for its result.
    [Theory]
    [InlineData("no client")]
    [InlineData("session")]
    [InlineData("tile waits before the end")]
    [InlineData("restart")]
    public void A_moonlight_tile_starts_only_after_the_end_of_the_game(string before)
    {
        Ready();
        if (before == "restart")
        {
            Running(Program);
        }
        else if (before != "no client")
        {
            Running(Game);
        }

        if (before == "tile waits before the end")
        {
            AssertDisconnect(Start(Program), Session);
        }

        var quit = Assert.Single(Step(new EndGame("e-1", A, null)).Commands.OfType<QuitGame>());
        var started = before switch
        {
            "tile waits before the end" => Exit(Session),
            "restart" => Step(new RestartApp(Program)),
            _ => Start(Program),
        };

        Assert.DoesNotContain(started.Commands, command => command is StartApp);
        if (before == "session")
        {
            AssertDisconnect(started, Session);
            Assert.DoesNotContain(Exit(Session).Commands, command => command is StartApp);
        }
        else if (before == "restart")
        {
            Assert.DoesNotContain(Exit(Program).Commands, command => command is StartApp);
        }

        var ended = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.None);

        Assert.Equal(Program, Assert.Single(ended.Commands.OfType<StartApp>()).AppId);
        Assert.True(Assert.Single(ended.GameResults).Ok);
    }

    [Fact]
    public void End_the_game_while_the_client_of_a_tile_starts_is_busy()
    {
        Ready();
        Assert.Single(Start(Program).Commands.OfType<StartApp>());

        var end = Step(new EndGame("e-1", A, null));

        Assert.Empty(end.Commands.OfType<QuitGame>());
        Assert.Equal(GameErrorCode.Busy, Assert.Single(end.GameResults).ErrorCode);
    }

    [Theory]
    [InlineData("conflict")]
    [InlineData("off")]
    [InlineData("unpaired")]
    [InlineData("timeout")]
    public void Without_a_start_of_the_game_the_program_tile_keeps_running(string answer)
    {
        Ready(paired: answer != "unpaired");
        Running(Program);
        var launch = Launch(1);

        var result = answer switch
        {
            "conflict" => Reply(Ask(launch), RunningGame.Of(2)),
            "off" => Reply(Ask(launch), RunningGame.None, answered: false),
            "unpaired" => Reply(Ask(launch), RunningGame.None),
            _ => Step(new TimerElapsed(Assert.Single(launch.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == MoonlightSessionPolicy.TimerOwner).TimerId)),
        };

        Assert.Single(result.GameResults);
        Assert.False(result.GameResults[0].Ok);
        Assert.DoesNotContain(result.Commands, command => command is StopApp or StartApp);
        Assert.Equal(AppLifecycleState.Background, Tile(Program).State);
    }

    [Fact]
    public void The_program_tile_after_a_game_disconnects_the_session_with_no_message_and_no_evaluation()
    {
        Ready();
        Running(Game);

        var launch = Start(Program);

        AssertDisconnect(launch, Session);
        Assert.Empty(launch.Commands.OfType<StartApp>());
        Assert.Equal(AppLifecycleState.NotRunning, Tile(Program).State);

        var ended = Exit(Session);

        Assert.Equal(Program, Assert.Single(ended.Commands.OfType<StartApp>()).AppId);
        Assert.DoesNotContain(ended.Commands, command => command is AskMoonlightComputers);
        Assert.Empty(ended.GameResults);
        Assert.Null(_moonlight!.Session);
        Assert.Null(_moonlight.LastOutcome);
    }

    [Theory]
    [InlineData(Program, WholeApp)]
    [InlineData(Program, Legacy)]
    [InlineData(Program, Open)]
    [InlineData(Program, Game)]
    [InlineData(WholeApp, Program)]
    [InlineData(WholeApp, Legacy)]
    [InlineData(WholeApp, Game)]
    [InlineData(Legacy, Program)]
    [InlineData(Legacy, WholeApp)]
    [InlineData(Legacy, Open)]
    [InlineData(Legacy, Game)]
    [InlineData(Game, Program)]
    [InlineData(Game, WholeApp)]
    [InlineData(Game, Legacy)]
    [InlineData(Game, Open)]
    public void Every_client_closes_before_the_next_one_starts_with_no_quit(string previous, string next)
    {
        Ready();
        Running(previous);
        var closed = previous == Game ? Session : previous;

        var result = next == Game ? Reply(Ask(Launch(1)), RunningGame.None) : Start(next);

        AssertDisconnect(result, closed);
        if (previous != Game)
        {
            var commands = result.Commands.ToList();
            Assert.InRange(commands.FindIndex(command => command is UnmuteProcessTree), 0, commands.FindIndex(command => command is StopApp) - 1);
        }

        Assert.Empty(result.Commands.OfType<StartApp>());
        var started = next switch { Open => WholeApp, Game => Session, _ => next };
        if (next != Game)
        {
            Assert.Equal(AppLifecycleState.NotRunning, Tile(started).State);
        }

        var ended = Exit(closed);

        Assert.Equal(started, Assert.Single(ended.Commands.OfType<StartApp>()).AppId);
        Assert.Empty(ended.Commands.OfType<StopApp>());
    }

    [Fact]
    public void A_close_by_the_user_of_the_old_entry_has_no_disconnect()
    {
        Ready();
        Running(Legacy);

        var close = Step(new CloseApp(Legacy));

        Assert.False(Assert.Single(close.Commands.OfType<StopApp>()).Disconnect);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_restart_of_a_failed_client_waits_for_the_end_of_both_clients(bool openMoonlight)
    {
        Ready();
        var failed = openMoonlight ? WholeApp : Program;
        Running(failed);
        Step(new ProcessExited(failed, ExitCode: 1));
        Assert.Equal(AppLifecycleState.Failed, Tile(failed).State);
        Running(Game);

        var restart = openMoonlight ? Step(new OpenMoonlight()) : Step(new RestartApp(failed));

        Assert.Equal(failed, Assert.Single(restart.Commands.OfType<StopApp>()).AppId);
        var own = Exit(failed);
        AssertDisconnect(own, Session);
        Assert.Empty(own.Commands.OfType<StartApp>());

        Assert.Equal(failed, Assert.Single(Exit(Session).Commands.OfType<StartApp>()).AppId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Open_Moonlight_works_while_the_tile_of_the_whole_app_is_hidden(bool failedFirst)
    {
        Ready(wholeAppShown: false);
        if (failedFirst)
        {
            Running(Open);
            Step(new ProcessExited(WholeApp, ExitCode: 1));
        }

        Running(Program);

        var open = Step(new OpenMoonlight());
        if (failedFirst)
        {
            open = Exit(WholeApp);
        }

        AssertDisconnect(open, Program);
        Assert.Equal(WholeApp, Assert.Single(Exit(Program).Commands.OfType<StartApp>()).AppId);
    }

    [Theory]
    [InlineData(Game)]
    [InlineData(Legacy)]
    public void A_newer_choice_during_a_restart_takes_the_place_of_the_restart(string next)
    {
        Ready();
        Running(Program);
        Step(new ProcessExited(Program, ExitCode: 1));
        Assert.Single(Step(new RestartApp(Program)).Commands.OfType<StopApp>());

        var choice = next == Game ? Reply(Ask(Launch(1)), RunningGame.None) : Start(next);
        var ended = Exit(Program);

        var started = choice.Commands.Concat(ended.Commands).OfType<StartApp>().ToList();
        Assert.Equal(next == Game ? Session : next, Assert.Single(started).AppId);
    }

    [Fact]
    public void A_failed_client_with_a_live_process_ends_before_the_next_start()
    {
        Ready();
        var start = Assert.Single(Start(Legacy).Commands.OfType<StartApp>());
        Step(new AppWindowAttached(Legacy, 0x900, 900, Adopted: false));
        Step(new CommandFailed(start.CmdId, ErrorCode.Unexpected));
        Assert.Equal(AppLifecycleState.Failed, Tile(Legacy).State);

        var launch = Start(WholeApp);

        AssertDisconnect(launch, Legacy);
        Assert.Empty(launch.Commands.OfType<StartApp>());
    }

    [Fact]
    public void A_new_choice_after_a_failed_close_tries_the_close_again()
    {
        Ready();
        Running(Legacy);
        var first = Start(Program);
        Step(new TimerElapsed(Assert.Single(first.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Legacy).TimerId));

        var again = Start(Program);

        AssertDisconnect(again, Legacy);
        Assert.Equal(Program, Assert.Single(Exit(Legacy).Commands.OfType<StartApp>()).AppId);
    }

    [Fact]
    public void A_tile_start_while_the_end_of_the_session_is_asked_about_waits_for_its_exit_and_gives_no_outcome()
    {
        Ready();
        Running(Game);
        var lost = Step(new StreamWindowLost(Session));
        var ask = Ask(lost);

        AssertDisconnect(Start(Program), Session);
        var answer = Reply(ask, RunningGame.None);

        Assert.Empty(answer.Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.LastOutcome);
        Assert.Equal(Program, Assert.Single(Exit(Session).Commands.OfType<StartApp>()).AppId);
    }

    [Fact]
    public void The_program_that_the_search_found_makes_its_tile_a_client()
    {
        Ready(searched: true, found: OtherExe);
        Running(OtherFile);

        AssertDisconnect(Start(WholeApp), OtherFile);
    }

    // ----- K: who is a client -----

    [Fact]
    public void A_native_entry_of_the_same_path_with_another_case_and_arguments_is_a_client()
    {
        Ready(program: new NativeApp(Program, AppCategory.Game, "Client", "client.png", @"c:\test\MOONLIGHT\moonlight.EXE") { Args = ["--test"] });
        Running(Program);

        AssertDisconnect(Start(WholeApp), Program);
    }

    [Theory]
    [InlineData(OtherFile)]
    [InlineData(NameOnly)]
    [InlineData(Store)]
    [InlineData("netflix")]
    public void Another_file_a_name_alone_a_program_of_the_store_and_a_web_app_are_no_client(string other)
    {
        Ready();
        Running(other);

        var launch = Start(WholeApp);

        Assert.Empty(launch.Commands.OfType<StopApp>());
        Assert.Equal(WholeApp, Assert.Single(launch.Commands.OfType<StartApp>()).AppId);
    }

    [Fact]
    public void A_running_program_stays_a_client_after_another_Moonlight_program()
    {
        Ready(searched: true);
        Running(Program);
        Step(new CommandFailed(999, ErrorCode.ClientNotFound));
        Step(new MoonlightProgramRead(_programRead, MoonlightProgramState.Found, "6.2.0", MoonlightProgramSource.Apps) { Exe = OtherExe });

        AssertDisconnect(Start(WholeApp), Program);
    }

    // ----- T: a close that fails, Home, newer decisions -----

    [Theory]
    [InlineData(Program)]
    [InlineData(Game)]
    [InlineData(Open)]
    public void A_stop_past_its_deadline_starts_nothing_also_after_the_late_end(string next)
    {
        Ready();
        Running(Legacy);
        var wait = next == Game ? Reply(Ask(Launch(1)), RunningGame.None) : Start(next);
        var deadline = Assert.Single(wait.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Legacy);

        var timeout = Step(new TimerElapsed(deadline.TimerId));

        Assert.Equal(AppLifecycleState.Failed, Tile(Legacy).State);
        Assert.Empty(timeout.Commands.OfType<StartApp>());
        if (next == Game)
        {
            Assert.Equal(GameErrorCode.AppCloseFailed, Assert.Single(timeout.GameResults).ErrorCode);
        }
        else
        {
            Assert.NotNull(timeout.IgnoredIntent);
        }

        if (next == Open)
        {
            Assert.Equal(OpenFailureReason.Failed, _moonlight!.OpenFailure!.Reason);
        }

        Assert.Empty(Step(new ProcessExited(Legacy)).Commands.OfType<StartApp>());
    }

    [Theory]
    [InlineData(Program)]
    [InlineData(Game)]
    public void Home_while_a_start_waits_cancels_it(string next)
    {
        Ready();
        Running(Legacy);
        if (next == Game)
        {
            Reply(Ask(Launch(1)), RunningGame.None);
        }
        else
        {
            Start(next);
        }

        var home = Home();
        var ended = Exit(Legacy);

        Assert.DoesNotContain(home.Commands.Concat(ended.Commands), command => command is StartApp);
        if (next == Game)
        {
            Assert.Equal(GameErrorCode.Cancelled, Assert.Single(home.GameResults.Concat(ended.GameResults)).ErrorCode);
        }
        else
        {
            Assert.Equal(Program, home.IgnoredIntent!.AppId);
        }
    }

    [Theory]
    [InlineData(Program, WholeApp)]
    [InlineData(Program, Game)]
    [InlineData(Game, Program)]
    public void Only_the_last_choice_of_a_wait_starts(string first, string last)
    {
        Ready();
        Running(Legacy);
        var all = new List<OrchestratorResult>();
        foreach (var choice in new[] { first, last })
        {
            if (choice == Game)
            {
                var launch = Launch(1);
                all.Add(launch);
                all.Add(Reply(Ask(launch), RunningGame.None));
            }
            else
            {
                all.Add(Start(choice));
            }
        }

        Assert.DoesNotContain(all.SelectMany(result => result.Commands), command => command is StartApp);
        var ended = Exit(Legacy);

        Assert.Equal(last == Game ? Session : last, Assert.Single(ended.Commands.OfType<StartApp>()).AppId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_hide_or_a_removal_of_the_waiting_tile_cancels_its_start(bool remove)
    {
        Ready();
        Running(Legacy);
        Start(Program);

        var change = Step(new ChangeSetting("c-1", remove ? new RemoveTile(Program) : new SetTileHidden(Program, true)));
        var ended = Exit(Legacy);

        Assert.Single(change.Commands.OfType<ApplyPreferenceChange>());
        Assert.DoesNotContain(change.Commands.Concat(ended.Commands), command => command is StartApp);
    }

    [Fact]
    public void A_client_that_shows_up_during_the_wait_is_closed_too()
    {
        Ready();
        Running(Legacy);
        Start(Program);

        var attached = Step(new AppWindowAttached(WholeApp, 0x900, 900, Adopted: true));

        AssertDisconnect(attached, WholeApp);
        Assert.Empty(Exit(Legacy).Commands.OfType<StartApp>());
        Assert.Equal(Program, Assert.Single(Exit(WholeApp).Commands.OfType<StartApp>()).AppId);
    }

    // ----- A: the client of before a restart of MediaStation -----

    [Fact]
    public void The_start_probes_the_session_with_the_games_of_the_computers_that_are_not_hidden()
    {
        var started = Restart(hidden: B);

        var probe = Assert.Single(started.Commands.OfType<ProbeExisting>(), probe => probe.AppId == Session);

        Assert.Equal([new ProbeGame(A, 1, Uuid, "TEST-GAME-1"), new ProbeGame(A, 2, Uuid, "TEST-GAME-2")], probe.Games);
        Assert.All(started.Commands.OfType<ProbeExisting>().Where(other => other.AppId != Session), other => Assert.Empty(other.Games));
        Assert.DoesNotContain("TEST-", probe.ToString(), StringComparison.Ordinal);
        Assert.All(probe.Games, game => Assert.DoesNotContain("TEST-", game.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void Without_games_there_is_no_probe_of_the_session()
    {
        var started = Restart(computers: false);

        Assert.DoesNotContain(started.Commands.OfType<ProbeExisting>(), probe => probe.AppId == Session);
    }

    [Fact]
    public void An_adopted_game_is_the_session_in_the_background_and_its_game_comes_back_with_no_start()
    {
        Restart();

        var adopted = Adopt(Session, 7000, new AttachedGame(A, 1));

        var entry = Assert.IsType<MoonlightApp>(Assert.Single(Assert.Single(adopted.Commands.OfType<SetAppRegistry>()).Entries, entry => entry.Id == Session));
        Assert.Equal((Uuid, "TEST-GAME-1"), (entry.Host, entry.App));
        Assert.Contains(adopted.Commands, command => command is MuteProcessTree);
        Assert.Contains(adopted.Commands, command => command is MinimizeWindow);
        Assert.DoesNotContain(adopted.Commands, command => command is ActivateWindow or SetInputRouting or StartApp or StopApp);
        Assert.Equal(AppLifecycleState.Background, adopted.GameSession!.State);
        Assert.Equal(new GameSessionInfo(A, 1, "TEST-GAME-1", Background: true, GameEnded: false), _moonlight!.Session);
        Assert.Equal(new ComputerSession("TEST-GAME-1", GameEnded: false), Tile(A).Computer!.Session);

        var back = Launch(1);

        Assert.Contains(back.Commands, command => command is ActivateWindow);
        Assert.DoesNotContain(back.Commands, command => command is AskMoonlightComputers or StartApp or StopApp);
    }

    [Fact]
    public void A_game_that_the_catalog_does_not_have_is_not_adopted()
    {
        Restart();

        var adopted = Adopt(Session, 7000, new AttachedGame(A, 9));

        Assert.Empty(adopted.Commands);
        Assert.Null(adopted.GameSession);
    }

    [Fact]
    public void The_end_of_an_adopted_game_that_came_to_the_front_without_a_launch_focuses_the_computer_on_the_home_screen()
    {
        Restart();
        var adoption = Adopt(Session, 7000, new AttachedGame(A, 1));
        foreach (var window in adoption.Commands.OfType<WindowCommand>())
        {
            Step(new CommandCompleted(window.CmdId));
        }

        var observed = Step(new ForegroundChanged(0x7000, 7000));
        Step(new TimerElapsed(Assert.Single(observed.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == "foreground").TimerId));
        var ask = Ask(Exit(Session));
        Reply(ask, RunningGame.None);

        Assert.Equal((A, (int?)null), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
    }

    [Fact]
    public void A_second_client_that_is_adopted_after_the_session_is_disconnected()
    {
        Restart();
        Adopt(Session, 7000, new AttachedGame(A, 1));

        AssertDisconnect(Adopt(Legacy, 900), Legacy);
    }

    [Theory]
    [InlineData(901, true)]
    [InlineData(900, false)]
    public void A_second_client_after_a_restart_is_disconnected_and_the_same_process_is_not(int rootPid, bool closed)
    {
        Restart();
        Adopt(Legacy, 900);

        var second = Adopt(Session, rootPid, new AttachedGame(A, 1));

        Assert.Equal(closed, second.Commands.OfType<StopApp>().Any());
        if (closed)
        {
            AssertDisconnect(second, Session);
        }
    }

    [Fact]
    public void A_start_of_another_game_skips_the_window_of_the_client_of_before()
    {
        Restart();
        var reply = Reply(Ask(Launch(2)), RunningGame.None);
        Assert.Equal(Session, Assert.Single(reply.Commands.OfType<StartApp>()).AppId);

        var old = Adopt(Session, 7000, new AttachedGame(A, 1));

        Assert.Empty(old.Commands);
        Assert.Null(old.GameSession);
        Assert.Equal(new StartingGame(A, 2), _moonlight!.StartingGame);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void After_a_game_that_the_user_opened_the_focus_goes_to_that_game_again(int gameId)
    {
        Restart();
        Adopt(Session, 7000, new AttachedGame(A, 1));
        var launch = Launch(gameId);
        if (gameId == 2)
        {
            Reply(Ask(launch), RunningGame.None);
            Exit(Session);
            Step(new AppWindowAttached(Session, 0x8000, 8000, Adopted: false));
        }

        Reply(Ask(Exit(Session)), RunningGame.None);

        Assert.Equal((A, (int?)gameId), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
    }

    [Theory]
    [InlineData(A, true)]
    [InlineData(B, false)]
    public void A_start_takes_the_adopted_window_of_its_own_game_only(string computer, bool taken)
    {
        Restart();
        Reply(Ask(Launch(2)), RunningGame.None);

        Adopt(Session, 7000, new AttachedGame(computer, 2));

        Assert.Equal(taken, _moonlight!.StartingGame is null);
    }

    // ----- The harness -----

    private static MoonlightGame GameRecord(int id) => new(id, $"TEST-GAME-{id}");

    private static LoadedConfig Config(NativeApp? program = null, bool wholeAppShown = true)
    {
        NativeApp client = program ?? new NativeApp(Program, AppCategory.Game, "Client", "client.png", Exe);
        return new LoadedConfig(
            new AppsConfig([
                new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
                new MoonlightApp(WholeApp, AppCategory.Game, "Moonlight", "moonlight.png"),
                new MoonlightApp(Legacy, AppCategory.Game, "Old", "old.png", "TEST-PC-3", "TEST-APP"),
                client,
                new NativeApp(OtherFile, AppCategory.Game, "Other", "other.png", OtherExe),
                new NativeApp(NameOnly, AppCategory.Game, "Name", "name.png", "Moonlight.exe"),
                new StoreApp(Store, AppCategory.Game, "Store", "store.png", "TEST.Package!App"),
            ]),
            new InputConfig([], []),
            new Settings { MoonlightExe = Exe })
        {
            InternalMoonlightAppId = WholeApp,
            Preferences = Preferences.NewInstall with
            {
                Tiles = wholeAppShown
                    ? new Dictionary<string, TilePreference>(StringComparer.Ordinal) { [WholeApp] = new TilePreference(false) }
                    : new Dictionary<string, TilePreference>(StringComparer.Ordinal),
                OwnApps = [client],
            },
        };
    }

    private void Create(LoadedConfig config, bool searched = false)
    {
        _orchestrator = new CoreOrchestrator(config, _time, moonlightCatalog: true, moonlightProgram: searched);
    }

    // Two computers with their games, the screen of the first one open, and the answers to its first questions.
    private void Ready(bool paired = true, NativeApp? program = null, bool searched = false, bool wholeAppShown = true, string found = Exe)
    {
        Create(Config(program, wholeAppShown), searched);
        Step(new OrchestratorStarted());
        if (searched)
        {
            Step(new MoonlightProgramRead(_programRead, MoonlightProgramState.Found, "6.2.0", MoonlightProgramSource.Settings) { Exe = found });
        }

        MoonlightGame[] games = [GameRecord(1), GameRecord(2)];
        Step(new MoonlightStoreRead(
            _storeRead,
            MoonlightStoreStatus.Ok,
            null,
            [new MoonlightComputer(A, "TEST-PC-1", paired, games), new MoonlightComputer(B, "TEST-PC-2", true, [GameRecord(3)])]));
        var open = Step(new ViewChanged(ShellView.Computer, HostId: A));
        var ask = Ask(open);
        foreach (var hostId in ask.HostIds)
        {
            Step(new MoonlightComputerRead(ask.CmdId, hostId, true, RunningGame.None));
        }

        foreach (var read in open.Commands.OfType<ReadMoonlightGames>())
        {
            Step(new MoonlightGamesRead(read.CmdId, read.HostId, MoonlightGamesStatus.Ok, games));
        }
    }

    // A start of MediaStation with the computers of the memory of the catalog.
    private OrchestratorResult Restart(bool computers = true, string? hidden = null)
    {
        var config = Config();
        if (computers)
        {
            config = config with
            {
                Computers =
                [
                    new MoonlightComputer(A, "TEST-PC-1", true, [GameRecord(1), GameRecord(2)]),
                    new MoonlightComputer(B, "TEST-PC-2", true, [GameRecord(3)]),
                ],
            };
        }

        if (hidden is not null)
        {
            var tiles = new Dictionary<string, TilePreference>(config.Preferences.Tiles, StringComparer.Ordinal) { [hidden] = new TilePreference(true) };
            config = config with { Preferences = config.Preferences with { Tiles = tiles } };
        }

        Create(config);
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

        foreach (var read in result.Commands.OfType<FindMoonlightProgram>())
        {
            _programRead = read.CmdId;
        }

        return result;
    }

    private OrchestratorResult Start(string appId) => Step(appId == Open ? new OpenMoonlight() : new LaunchApp(appId));

    private OrchestratorResult Launch(int gameId) => Step(new LaunchGame($"r-{++_requests}", A, gameId));

    private static AskMoonlightComputers Ask(OrchestratorResult result) => Assert.Single(result.Commands.OfType<AskMoonlightComputers>());

    private OrchestratorResult Reply(AskMoonlightComputers ask, RunningGame game, bool answered = true) =>
        Step(new MoonlightComputerRead(ask.CmdId, ask.HostIds[0], answered, game));

    // Starts the client of a tile or of game 1, gives it its window and goes back to the home screen.
    private void Running(string what)
    {
        var appId = what;
        if (what == Game)
        {
            appId = Session;
            Reply(Ask(Launch(1)), RunningGame.None);
        }
        else
        {
            Start(what);
        }

        var pid = _pids[appId] = ++_nextPid;
        Step(new AppWindowAttached(appId, pid * 16, pid, Adopted: false));
        Home();
        if (appId == "netflix")
        {
            Step(new PagePauseDropped(appId, 0, "noSession"));
        }
    }

    private OrchestratorResult Adopt(string appId, int rootPid, AttachedGame? game = null) =>
        Step(new AppWindowAttached(appId, appId == Session ? 0x7000 : rootPid * 16, rootPid, Adopted: true, Game: game));

    private OrchestratorResult Home() => Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, _actionTime += 1000));

    private OrchestratorResult Exit(string appId) => Step(new ProcessExited(appId, appId is Session or WholeApp ? 0 : null));

    private static void AssertDisconnect(OrchestratorResult result, string appId)
    {
        var stop = Assert.Single(result.Commands.OfType<StopApp>());
        Assert.Equal((appId, true), (stop.AppId, stop.Disconnect));
    }

    private AppSnapshot Tile(string appId) => Assert.Single(_snapshot.Apps, app => app.AppId == appId);
}
