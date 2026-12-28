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
/// The game session in the Orchestrator (AD-30): the start of a game, the return to it, the start of another game, the end of a session, the marker
/// <c>gameEnded</c>, the own game and the hide of a computer with a session. All names and ids are made up.
/// </summary>
public partial class OrchestratorGameSessionTests
{
    private const string A = "host-00000000-0000-4000-8000-000000000001";
    private const string B = "host-00000000-0000-4000-8000-000000000002";
    private const string WholeApp = "moonlight-app";
    private const string Session = "moonlight-session";
    private const long Window = 0x33;

    private readonly FakeTimeProvider _time = new(T0);
    private CoreOrchestrator _orchestrator = null!;
    private Preferences _preferences = null!;
    private long _storeRead;
    private long _programRead;
    private long _actionTime;
    private int _requests;
    private ShellSnapshot _snapshot = null!;
    private ShellMoonlight? _moonlight;

    // Every command of every step, so a test can say that `quit` never went out.
    private readonly List<Command> _sent = [];

    // ----- The start -----

    [Theory]
    [InlineData(RunningGameKind.None, null)]
    [InlineData(RunningGameKind.NoneOwn, null)]
    [InlineData(RunningGameKind.Unknown, null)]
    [InlineData(RunningGameKind.Game, 1)]
    public void A_start_asks_for_the_fresh_state_and_then_starts_the_session_of_the_game(RunningGameKind kind, int? running)
    {
        Ready();

        var launch = Launch(1);

        var ask = Ask(launch);
        Assert.True(ask.BeforeStart);
        Assert.Equal([A], ask.HostIds);
        var timer = Assert.Single(launch.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == MoonlightSessionPolicy.TimerOwner);
        Assert.Equal(_time.GetUtcNow() + TimeSpan.FromSeconds(2), timer.Due);
        Assert.Empty(launch.GameResults);
        Assert.Empty(launch.Commands.OfType<StartApp>());
        Assert.Equal(new StartingGame(A, 1), _moonlight!.StartingGame);

        var reply = Reply(ask, new RunningGame(kind, running));

        var registry = Assert.Single(reply.Commands.OfType<SetAppRegistry>());
        var entry = Assert.IsType<MoonlightApp>(Assert.Single(registry.Entries, entry => entry.Id == Session));
        Assert.Equal(("00000000-0000-4000-8000-000000000001", "TEST-GAME-1"), (entry.Host, entry.App));
        Assert.Equal(Session, Assert.Single(reply.Commands.OfType<StartApp>()).AppId);
        Assert.True(reply.Commands.ToList().IndexOf(registry) < reply.Commands.ToList().FindIndex(command => command is StartApp));
        Assert.Contains(reply.Commands, command => command is CancelTimer cancel && cancel.TimerId == timer.TimerId);
        var result = Assert.Single(reply.GameResults);
        Assert.Equal((true, (GameErrorCode?)null, (GameConflict?)null), (result.Ok, result.ErrorCode, result.Conflict));
        Assert.Equal(new StartingGame(A, 1), _moonlight!.StartingGame);
        Assert.Null(_moonlight.Session);

        var shown = Attach();

        Assert.Equal(AppLifecycleState.Foreground, shown.GameSession!.State);
        Assert.Null(_moonlight!.StartingGame);
        Assert.Equal(new GameSessionInfo(A, 1, "TEST-GAME-1", Background: false, GameEnded: false), _moonlight.Session);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == Session);
    }

    [Fact]
    public void Without_an_answer_in_2_s_no_client_starts_and_the_late_answer_changes_nothing()
    {
        Ready();
        var launch = Launch(1);
        var timer = Assert.Single(launch.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == MoonlightSessionPolicy.TimerOwner);
        _time.Advance(TimeSpan.FromSeconds(2));

        var timeout = Step(new TimerElapsed(timer.TimerId));

        Assert.Equal(GameErrorCode.ComputerOff, Assert.Single(timeout.GameResults).ErrorCode);
        Assert.Empty(timeout.Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.StartingGame);
        Assert.Equal(ComputerState.Off, Shown(A).State);

        var late = Reply(Ask(launch), RunningGame.None);

        Assert.Empty(late.GameResults);
        Assert.Empty(late.Commands.OfType<StartApp>());
    }

    [Theory]
    [InlineData(false, true, GameErrorCode.ComputerOff)]
    [InlineData(true, false, GameErrorCode.ComputerUnpaired)]
    public void A_computer_that_is_off_or_unpaired_starts_no_client(bool answered, bool paired, GameErrorCode code)
    {
        Ready(paired: paired);

        var reply = Reply(Ask(Launch(1)), RunningGame.None, answered);

        Assert.Equal(code, Assert.Single(reply.GameResults).ErrorCode);
        Assert.Empty(reply.Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.StartingGame);
    }

    [Theory]
    [InlineData(2, "TEST-GAME-2")]
    [InlineData(9, null)]
    public void Another_running_game_gives_a_conflict_and_stops_nothing(int running, string? title)
    {
        Ready();

        var reply = Reply(Ask(Launch(1)), RunningGame.Of(running));

        var result = Assert.Single(reply.GameResults);
        Assert.Equal((false, (GameErrorCode?)null), (result.Ok, result.ErrorCode));
        Assert.Equal(new GameConflict(running, title), result.Conflict);
        Assert.DoesNotContain(reply.Commands, command => command is StartApp or StopApp);
    }

    [Fact]
    public void Without_Moonlight_no_client_starts_and_the_screen_says_so()
    {
        Ready(program: true);
        Step(new CommandFailed(999, ErrorCode.ClientNotFound));
        Step(new MoonlightProgramRead(_programRead, MoonlightProgramState.Missing, null, null));

        var launch = Launch(1);

        Assert.Equal(GameErrorCode.MoonlightMissing, Assert.Single(launch.GameResults).ErrorCode);
        Assert.DoesNotContain(launch.Commands, command => command is AskMoonlightComputers or StartApp);
        Assert.Equal(OpenFailureReason.MoonlightMissing, _moonlight!.OpenFailure!.Reason);
    }

    [Fact]
    public void A_request_that_makes_no_sense_gives_one_answer_and_a_new_read()
    {
        Ready();

        var host = Step(new LaunchGame("r-host", "host-00000000-0000-4000-8000-000000000009", 1));

        Assert.Equal(("r-host", GameErrorCode.UnknownGame), (Assert.Single(host.GameResults).RequestId, host.GameResults[0].ErrorCode!.Value));
        Assert.Single(host.Commands.OfType<ReadMoonlightStore>());

        var game = Launch(9);

        Assert.Equal(GameErrorCode.UnknownGame, Assert.Single(game.GameResults).ErrorCode);
        Assert.Single(game.Commands.OfType<ReadMoonlightGames>());
        Assert.DoesNotContain(game.Commands, command => command is AskMoonlightComputers or StartApp);
    }

    [Fact]
    public void A_second_request_during_a_start_is_busy()
    {
        Ready();
        var first = Ask(Launch(1));

        Assert.Equal(GameErrorCode.Busy, Assert.Single(Launch(2).GameResults).ErrorCode);
        Reply(first, RunningGame.None);
        Assert.Equal(GameErrorCode.Busy, Assert.Single(Launch(2).GameResults).ErrorCode);
    }

    [Fact]
    public void Home_before_the_answer_cancels_the_start()
    {
        Ready();
        var ask = Ask(Launch(1));

        var home = Home();
        var reply = Reply(ask, RunningGame.None);

        Assert.Equal(GameErrorCode.Cancelled, Assert.Single(home.GameResults.Concat(reply.GameResults)).ErrorCode);
        Assert.DoesNotContain(home.Commands.Concat(reply.Commands), command => command is StartApp);
        Assert.Null(_moonlight!.StartingGame);
    }

    [Fact]
    public void Without_computers_the_tile_of_the_whole_application_works_as_before()
    {
        Start();
        Stored();

        Assert.Equal(GameErrorCode.UnknownGame, Assert.Single(Launch(1).GameResults).ErrorCode);
        Assert.Equal(WholeApp, Assert.Single(Step(new OpenMoonlight()).Commands.OfType<StartApp>()).AppId);
    }

    // INV-5: a game session adds no tile and takes none away.
    [Fact]
    public void A_game_session_leaves_the_tiles_as_they_were()
    {
        Ready();
        var tiles = _snapshot.Apps.Select(app => app.AppId).ToArray();

        Running(1);
        Home();
        Exit();

        Assert.Equal(tiles, _snapshot.Apps.Select(app => app.AppId).ToArray());
    }

    [Fact]
    public void The_entry_of_the_session_takes_no_intent_of_an_app()
    {
        Ready();
        Running(1);
        Home();

        foreach (var intent in new Intent[] { new LaunchApp(Session), new CloseApp(Session), new RestartApp(Session) })
        {
            Assert.Empty(Step(intent).Commands);
        }
    }

    // ----- The return to the live session -----

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public void The_game_of_the_live_session_comes_back_with_no_question(int? gameId)
    {
        Ready();
        Running(1);
        Home();
        Assert.Equal(AppLifecycleState.Background, Tile(A).State);
        Assert.Equal(new ComputerSession("TEST-GAME-1", GameEnded: false), Tile(A).Computer!.Session);

        var back = Launch(gameId);

        Assert.Contains(back.Commands, command => command is ActivateWindow { Hwnd: Window });
        Assert.DoesNotContain(back.Commands, command => command is AskMoonlightComputers or StartApp or StopApp);
        Assert.True(Assert.Single(back.GameResults).Ok);
        Assert.False(_moonlight!.Session!.Background);
        Assert.Null(Tile(A).Computer!.Session);
    }

    [Fact]
    public void Back_to_the_picture_of_a_session_that_is_gone_finds_no_game()
    {
        Ready();
        Running(1);
        Home();
        Reply(Ask(Exit()), RunningGame.None);

        var back = Launch(null);

        Assert.Equal(GameErrorCode.UnknownGame, Assert.Single(back.GameResults).ErrorCode);
        Assert.Empty(back.Commands.OfType<StartApp>());
    }

    [Theory]
    [InlineData(RunningGameKind.None)]
    [InlineData(RunningGameKind.NoneOwn)]
    public void An_ended_game_starts_again_after_its_client_ends(RunningGameKind kind)
    {
        Ready();
        Running(1);
        Home();
        Read(new RunningGame(kind, null));
        Assert.True(_moonlight!.Session!.GameEnded);

        var reply = Reply(Ask(Launch(1)), new RunningGame(kind, null));

        Assert.Equal(Session, Assert.Single(reply.Commands.OfType<StopApp>()).AppId);
        Assert.Empty(reply.Commands.OfType<StartApp>());
        Assert.Empty(reply.GameResults);

        var ended = Exit();

        Assert.Single(ended.Commands.OfType<StartApp>());
        Assert.True(Assert.Single(ended.GameResults).Ok);
        Assert.Null(_moonlight!.LastOutcome);
    }

    [Fact]
    public void An_ended_game_that_the_computer_gives_again_comes_back_to_its_window()
    {
        Ready();
        Running(1);
        Home();
        Read(RunningGame.None);

        var reply = Reply(Ask(Launch(1)), RunningGame.Of(1));

        Assert.Contains(reply.Commands, command => command is ActivateWindow { Hwnd: Window });
        Assert.DoesNotContain(reply.Commands, command => command is StartApp or StopApp);
        Assert.True(Assert.Single(reply.GameResults).Ok);
    }

    [Fact]
    public void Another_game_after_an_ended_one_keeps_the_client()
    {
        Ready();
        Running(1);
        Home();
        Read(RunningGame.None);

        var reply = Reply(Ask(Launch(1)), RunningGame.Of(2));

        Assert.Equal(2, Assert.Single(reply.GameResults).Conflict!.GameId);
        Assert.DoesNotContain(reply.Commands, command => command is StartApp or StopApp);
        Assert.NotNull(_moonlight!.Session);
    }

    // ----- Another game while a client lives -----

    [Fact]
    public void Another_game_waits_for_the_end_of_the_client_of_before()
    {
        Ready();
        Running(1);
        Home();

        var reply = Reply(Ask(Launch(2)), RunningGame.None);

        // The mute of the client does not stay for the next client.
        var commands = reply.Commands.ToList();
        Assert.InRange(commands.FindIndex(command => command is UnmuteProcessTree { RootPid: 5000 }), 0, commands.FindIndex(command => command is StopApp));
        Assert.Single(reply.Commands.OfType<StopApp>());
        Assert.Empty(reply.Commands.OfType<StartApp>());
        Assert.Equal(new StartingGame(A, 2), _moonlight!.StartingGame);

        var ended = Exit();

        var entry = Assert.IsType<MoonlightApp>(
            Assert.Single(Assert.Single(ended.Commands.OfType<SetAppRegistry>()).Entries, entry => entry.Id == Session));
        Assert.Equal("TEST-GAME-2", entry.App);
        Assert.Single(ended.Commands.OfType<StartApp>());
        Assert.True(Assert.Single(ended.GameResults).Ok);
        Assert.Null(_moonlight!.LastOutcome);
    }

    [Fact]
    public void A_client_that_does_not_end_gives_appCloseFailed_and_no_new_client()
    {
        Ready();
        Running(1);
        Home();
        var reply = Reply(Ask(Launch(2)), RunningGame.None);
        var deadline = Assert.Single(reply.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Session);

        var late = Step(new TimerElapsed(deadline.TimerId));

        Assert.Equal(GameErrorCode.AppCloseFailed, Assert.Single(late.GameResults).ErrorCode);
        Assert.Empty(late.Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.StartingGame);

        // The entry of before is Failed with its process, so the next start closes it again first.
        var next = Reply(Ask(Launch(2)), RunningGame.None);
        Assert.Single(next.Commands.OfType<StopApp>());
        Assert.Empty(next.Commands.OfType<StartApp>());
    }

    [Fact]
    public void Home_while_the_client_of_before_ends_cancels_the_start()
    {
        Ready();
        Running(1);
        Home();
        Reply(Ask(Launch(2)), RunningGame.None);

        var home = Home();
        var ended = Exit();

        Assert.Equal(GameErrorCode.Cancelled, Assert.Single(home.GameResults.Concat(ended.GameResults)).ErrorCode);
        Assert.DoesNotContain(home.Commands.Concat(ended.Commands), command => command is StartApp);
    }

    // ----- The end of a session -----

    [Theory]
    [InlineData(true, true, RunningGameKind.Game, 1, SessionOutcome.Lost)]
    [InlineData(true, false, RunningGameKind.Unknown, null, SessionOutcome.Lost)]
    [InlineData(true, true, RunningGameKind.None, null, SessionOutcome.Ended)]
    [InlineData(true, true, RunningGameKind.NoneOwn, null, SessionOutcome.Ended)]
    [InlineData(true, true, RunningGameKind.Game, 2, SessionOutcome.Ended)]
    [InlineData(false, true, RunningGameKind.Game, 1, SessionOutcome.Disconnected)]
    [InlineData(false, true, RunningGameKind.None, null, SessionOutcome.Ended)]
    [InlineData(false, true, RunningGameKind.NoneOwn, null, SessionOutcome.Ended)]
    [InlineData(false, true, RunningGameKind.Unknown, null, SessionOutcome.Ended)]
    [InlineData(false, true, RunningGameKind.Game, 2, SessionOutcome.Ended)]
    [InlineData(false, false, RunningGameKind.Unknown, null, SessionOutcome.Lost)]
    public void The_end_of_a_session_shows_MediaStation_at_once_and_then_says_how_it_ended(
        bool windowLost, bool answered, RunningGameKind kind, int? running, SessionOutcome outcome)
    {
        Ready();
        Running(1);

        var trigger = windowLost ? Step(new StreamWindowLost(Session)) : Exit();

        Assert.Contains(trigger.Commands, command => command is ShowShell);
        Assert.Equal(windowLost, trigger.Commands.Any(command => command is MuteProcessTree));
        Assert.Equal(!windowLost, trigger.Commands.Any(command => command is ForgetProcessTree { RootPid: 5000 }));
        Assert.Null(_moonlight!.LastOutcome);
        var ask = Ask(trigger);
        Assert.False(ask.BeforeStart);

        var reply = Reply(ask, new RunningGame(kind, running), answered);

        Assert.Equal(outcome, _moonlight!.LastOutcome!.Outcome);
        Assert.Equal((A, 1), (_moonlight.LastOutcome.HostId, _moonlight.LastOutcome.GameId));
        Assert.Null(_moonlight.LastOutcome.OtherGameTitle);
        Assert.Equal(windowLost, reply.Commands.Any(command => command is StopApp { AppId: Session }));
        var failed = outcome is SessionOutcome.Lost;
        Assert.Equal(failed ? AppLifecycleState.Failed : AppLifecycleState.NotRunning, reply.GameSession!.State);
        Assert.Equal((A, (int?)1), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
        Assert.Null(_moonlight.Session);
        Assert.Empty(reply.GameResults);
    }

    [Fact]
    public void An_answer_to_a_question_from_before_the_trigger_does_not_count()
    {
        Ready();
        Running(1);
        // A round asks while the game is in the background.
        Home();
        _time.Advance(MoonlightPolicy.Interval);
        var round = Ask(Step(new TimerElapsed(MoonlightPolicy.TimerId)));

        var end = Ask(Exit());
        Step(new MoonlightComputerRead(round.CmdId, A, true, RunningGame.Of(1)));

        Assert.Null(_moonlight!.LastOutcome);

        Reply(end, RunningGame.None);

        Assert.Equal(SessionOutcome.Ended, _moonlight!.LastOutcome!.Outcome);
    }

    [Theory]
    [InlineData("exit")]
    [InlineData("commandFailed")]
    [InlineData("deadline")]
    public void A_start_that_fails_does_not_wait_for_the_computer(string trigger)
    {
        Ready();
        var reply = Reply(Ask(Launch(1)), RunningGame.None);
        var start = Assert.Single(reply.Commands.OfType<StartApp>());
        var deadline = Assert.Single(reply.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Session);

        var failed = trigger switch
        {
            "exit" => Exit(),
            "commandFailed" => Step(new CommandFailed(start.CmdId, ErrorCode.Unexpected)),
            _ => Step(new TimerElapsed(deadline.TimerId)),
        };

        Assert.Equal(SessionOutcome.StartFailed, _moonlight!.LastOutcome!.Outcome);
        Assert.Equal(AppLifecycleState.Failed, failed.GameSession!.State);
        Assert.Equal(trigger == "deadline", failed.Commands.Any(command => command is StopApp { AppId: Session }));
        Assert.Single(failed.Commands.OfType<AskMoonlightComputers>());
        Assert.Equal((A, (int?)1), (_snapshot.FocusRequest!.Target, _snapshot.FocusRequest.GameId));
        Assert.Null(_moonlight.StartingGame);
        Assert.Null(_moonlight.Session);
    }

    [Fact]
    public void After_a_failed_start_another_game_of_the_computer_is_named()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.None);
        var end = Ask(Exit());

        string? Title(RunningGame game, bool answered = true)
        {
            Read(game, answered);
            return _moonlight!.LastOutcome!.OtherGameTitle;
        }

        Reply(end, RunningGame.Of(2));
        Assert.Equal("TEST-GAME-2", _moonlight!.LastOutcome!.OtherGameTitle);
        Assert.Null(Title(RunningGame.None));
        Assert.Null(Title(RunningGame.NoneOwn));
        Assert.Null(Title(RunningGame.Unknown));
        Assert.Null(Title(RunningGame.None, answered: false));
        Assert.Null(Title(RunningGame.Of(1)));
        Assert.Null(Title(RunningGame.Of(9)));
        Assert.Equal("TEST-GAME-2", Title(RunningGame.Of(2)));
    }

    [Fact]
    public void After_a_lost_connection_no_other_game_is_named()
    {
        Ready();
        Running(1);
        Reply(Ask(Exit()), RunningGame.Unknown, answered: false);

        Read(RunningGame.Of(2));

        Assert.Equal(SessionOutcome.Lost, _moonlight!.LastOutcome!.Outcome);
        Assert.Null(_moonlight.LastOutcome.OtherGameTitle);
    }

    [Fact]
    public void The_end_in_the_background_moves_no_focus()
    {
        Ready();
        Running(1);
        Home();
        var before = _snapshot.FocusRequest;

        Reply(Ask(Exit()), RunningGame.Of(1));

        Assert.Equal(SessionOutcome.Disconnected, _moonlight!.LastOutcome!.Outcome);
        Assert.Equal(before, _snapshot.FocusRequest);
        Assert.Equal(AppLifecycleState.NotRunning, Tile(A).State);
        Assert.Null(Tile(A).Computer!.Session);
    }

    // ----- The marker gameEnded -----

    [Fact]
    public void Only_a_certain_answer_of_a_question_after_the_window_changes_the_marker()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.None);
        _time.Advance(MoonlightPolicy.Interval);
        var before = Ask(Step(new TimerElapsed(MoonlightPolicy.TimerId)));
        Attach();
        Home();
        Step(new MoonlightComputerRead(before.CmdId, A, true, RunningGame.None));
        Assert.False(_moonlight!.Session!.GameEnded);

        Read(RunningGame.None);
        Assert.True(_moonlight!.Session!.GameEnded);
        Assert.True(Tile(A).Computer!.Session!.GameEnded);

        Read(RunningGame.Unknown);
        Assert.True(_moonlight!.Session!.GameEnded);

        Read(RunningGame.Of(1), answered: false);
        Assert.True(_moonlight!.Session!.GameEnded);

        Read(RunningGame.Of(1));
        Assert.False(_moonlight!.Session!.GameEnded);
    }

    // ----- The own game -----

    [Fact]
    public void A_game_that_MediaStation_disconnected_shows_while_the_computer_cannot_say()
    {
        Ready();
        Running(1);
        Home();
        Open(B);
        Reply(Ask(Launch(3, B)), RunningGame.None);
        Exit();
        Open(A);

        Read(RunningGame.Unknown);

        Assert.Equal(new RunningGameInfo(1, null), Shown(A).Running);
        Assert.Equal(new ComputerGame(null), Tile(A).Computer!.Game);

        Read(RunningGame.NoneOwn);
        Assert.Null(Shown(A).Running);
        Read(RunningGame.Unknown);
        Assert.Null(Shown(A).Running);
        Assert.Null(Tile(A).Computer!.Game);
    }

    [Fact]
    public void A_disconnect_in_the_window_of_Moonlight_leaves_no_own_game()
    {
        Ready();
        Running(1);
        Reply(Ask(Exit()), RunningGame.Of(1));
        Assert.Equal(SessionOutcome.Disconnected, _moonlight!.LastOutcome!.Outcome);

        Read(RunningGame.Unknown);

        Assert.Null(Shown(A).Running);
    }

    // ----- Hide of a computer -----

    [Fact]
    public void Hiding_a_computer_with_a_session_closes_the_client_first()
    {
        Ready();
        Running(1);
        Home();

        var hide = Step(new ChangeSetting("hide", new SetTileHidden(A, true)));

        Assert.Single(hide.Commands.OfType<StopApp>());
        Assert.Empty(hide.Commands.OfType<ApplyPreferenceChange>());
        Assert.Empty(hide.SettingResults);

        var ended = Exit();

        Assert.Single(ended.Commands.OfType<ApplyPreferenceChange>());
        Assert.Null(_moonlight!.LastOutcome);
    }

    [Fact]
    public void A_computer_whose_client_does_not_end_stays()
    {
        Ready();
        Running(1);
        Home();
        var hide = Step(new ChangeSetting("hide", new SetTileHidden(A, true)));
        var deadline = Assert.Single(hide.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Session);

        var late = Step(new TimerElapsed(deadline.TimerId));

        var answer = Assert.Single(late.SettingResults);
        Assert.Equal(("hide", false, SettingErrorCode.AppCloseFailed), (answer.ChangeId, answer.Ok, answer.ErrorCode!.Value));
        Assert.Empty(late.Commands.OfType<ApplyPreferenceChange>());
        Assert.Contains(_snapshot.Apps, app => app.AppId == A);
    }

    [Fact]
    public void Hiding_a_computer_cancels_its_waiting_start_and_takes_no_new_one()
    {
        Ready();
        var ask = Ask(Launch(1));

        var hide = Step(new ChangeSetting("hide", new SetTileHidden(A, true)));

        Assert.Equal(GameErrorCode.Cancelled, Assert.Single(hide.GameResults).ErrorCode);
        Assert.Single(hide.Commands.OfType<ApplyPreferenceChange>());
        Assert.Empty(Reply(ask, RunningGame.None).Commands.OfType<StartApp>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_hide_that_waits_for_the_client_starts_no_game_on_that_computer(bool launchFirst)
    {
        Ready();
        Running(1);
        Home();
        var hide = new ChangeSetting("hide", new SetTileHidden(A, true));
        GameResult answer;
        if (launchFirst)
        {
            Reply(Ask(Launch(2)), RunningGame.None);
            answer = Assert.Single(Step(hide).GameResults);
        }
        else
        {
            Step(hide);
            answer = Assert.Single(Launch(2).GameResults);
        }

        var ended = Exit();

        Assert.Equal(launchFirst ? GameErrorCode.Cancelled : GameErrorCode.Busy, answer.ErrorCode);
        Assert.Single(ended.Commands.OfType<ApplyPreferenceChange>());
        Assert.Empty(ended.Commands.OfType<StartApp>());
    }

    [Fact]
    public void A_computer_whose_game_starts_is_not_hidden()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.None);

        var hide = Step(new ChangeSetting("hide", new SetTileHidden(A, true)));

        var answer = Assert.Single(hide.SettingResults);
        Assert.Equal((SettingErrorCode.AppCloseFailed, "TEST-GAME-1"), (answer.ErrorCode!.Value, answer.Args!["name"]));
        Assert.DoesNotContain(hide.Commands, command => command is ApplyPreferenceChange or StopApp);
    }

    // ----- A new request beside an end -----

    [Fact]
    public void A_start_removes_the_last_result_and_a_refused_request_keeps_it()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.None);
        Reply(Ask(Exit()), RunningGame.None);
        Assert.Equal(SessionOutcome.StartFailed, _moonlight!.LastOutcome!.Outcome);

        Reply(Ask(Launch(2)), RunningGame.Of(1));
        Assert.NotNull(_moonlight!.LastOutcome);

        var again = Reply(Ask(Launch(1)), RunningGame.None);

        Assert.Single(again.Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.LastOutcome);
    }

    [Fact]
    public void A_start_during_the_evaluation_of_an_end_closes_the_client_and_gives_no_result()
    {
        Ready();
        Running(1);
        Home();
        var end = Ask(Step(new StreamWindowLost(Session)));
        Assert.Null(_moonlight!.Session);
        Assert.Null(Tile(A).Computer!.Session);

        var launch = Launch(2);
        var late = Reply(end, RunningGame.Of(1));
        var start = Reply(Ask(launch), RunningGame.None);

        Assert.Single(launch.Commands.OfType<StopApp>());
        Assert.DoesNotContain(late.Commands.Concat(start.Commands), command => command is StartApp or StopApp);
        Assert.Single(Exit().Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.LastOutcome);
    }

    [Fact]
    public void A_window_lost_while_a_start_waits_gives_one_stop_and_no_second_client()
    {
        Ready();
        Running(1);
        Home();
        var launch = Launch(2);
        var end = Ask(Step(new StreamWindowLost(Session)));

        var start = Reply(Ask(launch), RunningGame.None);
        var late = Reply(end, RunningGame.Of(1));

        Assert.Single(start.Commands.OfType<StopApp>());
        Assert.DoesNotContain(late.Commands, command => command is StartApp or StopApp);
        Assert.Single(Exit().Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.LastOutcome);
    }

    [Fact]
    public void A_retry_before_the_client_of_a_lost_session_ends_waits_for_it()
    {
        Ready();
        Running(1);
        Home();
        var lost = Reply(Ask(Step(new StreamWindowLost(Session))), RunningGame.Of(1), answered: false);
        Assert.Single(lost.Commands.OfType<StopApp>());

        var reply = Reply(Ask(Launch(1)), RunningGame.None);

        Assert.DoesNotContain(reply.Commands, command => command is StartApp or StopApp);
        Assert.Single(Exit().Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.LastOutcome);
    }

    [Fact]
    public void A_client_that_ends_while_the_computer_is_asked_keeps_the_facts_of_the_lost_window()
    {
        Ready();
        Running(1);
        Home();
        var end = Ask(Step(new StreamWindowLost(Session)));
        Exit();

        var result = Reply(end, RunningGame.Of(1));

        Assert.Equal(SessionOutcome.Lost, _moonlight!.LastOutcome!.Outcome);
        Assert.Empty(result.Commands.OfType<StopApp>());
    }

    [Fact]
    public void A_window_of_the_client_that_takes_the_foreground_during_the_evaluation_is_closed()
    {
        Ready();
        Running(1);
        var lost = Step(new StreamWindowLost(Session));
        var end = Ask(lost);
        foreach (var command in lost.Commands.Where(command => command is ShowShell or MuteProcessTree))
        {
            Step(new CommandCompleted(command.CmdId));
        }

        var switched = Step(new ForegroundChanged(0x999, 5000));
        Step(new TimerElapsed(Assert.Single(switched.Commands.OfType<ScheduleTimer>()).TimerId));
        var result = Reply(end, RunningGame.Of(1));

        Assert.Single(result.Commands.OfType<StopApp>());
        Assert.Single(result.Commands.OfType<ShowShell>());
        Assert.Equal(InputMode.Shell, result.Commands.OfType<SetInputRouting>().Last().Mode);
    }

    // The user closes the Qt error window: the client ends before the computer answers, and the remote belongs to MediaStation again.
    [Fact]
    public void A_client_that_ends_in_the_foreground_during_the_evaluation_gives_the_input_back()
    {
        Ready();
        Running(1);
        var lost = Step(new StreamWindowLost(Session));
        var end = Ask(lost);
        foreach (var command in lost.Commands.Where(command => command is ShowShell or MuteProcessTree))
        {
            Step(new CommandCompleted(command.CmdId));
        }

        var switched = Step(new ForegroundChanged(0x999, 5000));
        var settled = Step(new TimerElapsed(Assert.Single(switched.Commands.OfType<ScheduleTimer>()).TimerId));
        Assert.Equal(InputMode.App, Assert.Single(settled.Commands.OfType<SetInputRouting>()).Mode);

        var exit = Exit();

        Assert.Single(exit.Commands.OfType<ShowShell>());
        Assert.Equal(InputMode.Shell, Assert.Single(exit.Commands.OfType<SetInputRouting>()).Mode);
        Reply(end, RunningGame.Of(1));
        Assert.Equal(SessionOutcome.Lost, _moonlight!.LastOutcome!.Outcome);
    }

    [Fact]
    public void A_second_request_after_the_return_to_the_window_keeps_the_picture()
    {
        Ready();
        Running(1);
        Home();
        Assert.True(Assert.Single(Launch(1).GameResults).Ok);

        var second = Launch(1);

        Assert.Equal(GameErrorCode.Busy, Assert.Single(second.GameResults).ErrorCode);
        Assert.DoesNotContain(second.Commands, command => command is AskMoonlightComputers or StopApp);
        Assert.NotNull(_moonlight!.Session);
    }

    // The client never showed a window, so its process is unknown to Core, but it can still run.
    [Fact]
    public void A_client_without_a_window_that_does_not_end_is_closed_again_before_the_next_start()
    {
        Ready();
        var started = Reply(Ask(Launch(1)), RunningGame.None);
        var closing = Step(new TimerElapsed(Assert.Single(started.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Session).TimerId));
        Assert.Single(closing.Commands.OfType<StopApp>());
        Step(new TimerElapsed(Assert.Single(closing.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Session).TimerId));

        var retry = Reply(Ask(Launch(1)), RunningGame.None);

        Assert.Single(retry.Commands.OfType<StopApp>());
        Assert.Empty(retry.Commands.OfType<StartApp>());
        Assert.Single(Exit().Commands.OfType<StartApp>());
    }

    [Fact]
    public void A_client_that_ends_while_a_start_waits_leaves_no_late_result()
    {
        Ready();
        Running(1);
        Home();
        var launch = Launch(2);
        var end = Ask(Exit());

        var start = Reply(Ask(launch), RunningGame.None);
        Assert.Single(start.Commands.OfType<StartApp>());
        Assert.Empty(start.Commands.OfType<StopApp>());
        Attach();
        var late = Reply(end, RunningGame.Of(1));

        Assert.Empty(late.Commands.OfType<StopApp>());
        Assert.Equal(2, _moonlight!.Session!.GameId);
        Assert.Null(_moonlight.LastOutcome);
    }

    [Fact]
    public void A_retry_after_a_client_that_ended_starts_at_once()
    {
        Ready();
        Running(1);
        Reply(Ask(Exit()), RunningGame.Unknown, answered: false);

        var retry = Reply(Ask(Launch(1)), RunningGame.None);

        Assert.Single(retry.Commands.OfType<StartApp>());
        Assert.Empty(retry.Commands.OfType<StopApp>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_computer_or_a_game_that_leaves_the_list_during_a_request_gives_one_answer(bool gameOnly)
    {
        Ready();
        Running(1);
        Home();
        // A request for a computer that is not in the list reads the store; the answer comes while the next request waits.
        Assert.Single(Step(new LaunchGame("r-host", "host-00000000-0000-4000-8000-000000000009", 1)).Commands.OfType<ReadMoonlightStore>());
        Reply(Ask(Launch(2)), RunningGame.None);
        var other = new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]);
        if (gameOnly)
        {
            Stored(new MoonlightComputer(A, "TEST-PC-1", true, [Game(1)]), other);
        }
        else
        {
            Stored(other);
        }

        var ended = Exit();

        Assert.Equal(GameErrorCode.UnknownGame, Assert.Single(ended.GameResults).ErrorCode);
        Assert.Empty(ended.Commands.OfType<StartApp>());
        Assert.Null(_moonlight!.StartingGame);
        Assert.Empty(Launch(3, B).GameResults);
    }

    [Fact]
    public void A_start_beside_another_application_that_starts_is_busy()
    {
        Ready();
        Step(new LaunchApp("netflix"));

        var launch = Launch(1);

        Assert.Equal(GameErrorCode.Busy, Assert.Single(launch.GameResults).ErrorCode);
        Assert.DoesNotContain(launch.Commands, command => command is AskMoonlightComputers or StartApp);
    }

    // The page has not answered the pause yet: the mute and the minimize of the application go before the window of the game.
    [Fact]
    public void A_return_to_the_game_ends_the_leave_of_a_web_application_first()
    {
        Ready();
        Running(1);
        Home();
        Step(new LaunchApp("netflix"));
        Step(new AppWindowAttached("netflix", 0x44, 6000, Adopted: false));
        Home();

        var back = Launch(1);

        var commands = back.Commands.ToList();
        var minimize = commands.FindIndex(command => command is MinimizeWindow { Hwnd: 0x44 });
        Assert.InRange(minimize, 0, commands.FindIndex(command => command is ActivateWindow { Hwnd: Window }));
    }

    [Fact]
    public void Moonlight_that_goes_away_while_the_client_of_before_ends_gives_moonlightMissing()
    {
        Ready(program: true);
        Running(1);
        Home();
        Reply(Ask(Launch(2)), RunningGame.None);
        Step(new CommandFailed(999, ErrorCode.ClientNotFound));
        Step(new MoonlightProgramRead(_programRead, MoonlightProgramState.Missing, null, null));

        var ended = Exit();

        Assert.Equal(GameErrorCode.MoonlightMissing, Assert.Single(ended.GameResults).ErrorCode);
        Assert.Empty(ended.Commands.OfType<StartApp>());
        Assert.Equal(OpenFailureReason.MoonlightMissing, _moonlight!.OpenFailure!.Reason);
    }

    [Theory]
    [InlineData("home")]
    [InlineData("view while starting")]
    [InlineData("view after the lost window")]
    public void A_user_who_moved_on_gets_no_focus_request(string move)
    {
        Ready();
        OrchestratorResult trigger;
        var before = _snapshot.FocusRequest;
        if (move == "view after the lost window")
        {
            Running(1);
            trigger = Step(new StreamWindowLost(Session));
            Step(new ViewChanged(ShellView.Home, AppCategory.Game));
        }
        else
        {
            Reply(Ask(Launch(1)), RunningGame.None);
            if (move == "home")
            {
                Home();
            }
            else
            {
                Step(new ViewChanged(ShellView.Home, AppCategory.Game));
            }

            trigger = Exit();
        }

        Reply(Ask(trigger), RunningGame.Of(1));

        Assert.NotNull(_moonlight!.LastOutcome);
        Assert.Equal(before, _snapshot.FocusRequest);
    }

    [Fact]
    public void Home_from_a_game_mutes_it_and_names_the_computer()
    {
        Ready();
        Running(1);

        var home = Home();

        Assert.Equal(A, Assert.Single(home.Actions).FromAppId);
        Assert.Contains(home.Commands, command => command is MuteProcessTree);
    }

    [Fact]
    public void Another_game_on_the_computer_sets_the_marker()
    {
        Ready();
        Running(1);
        Home();

        Read(RunningGame.Of(2));

        Assert.True(_moonlight!.Session!.GameEnded);
        Assert.True(Tile(A).Computer!.Session!.GameEnded);
    }

    [Fact]
    public void A_game_in_the_foreground_is_not_asked_about()
    {
        Ready();
        Running(1);
        _time.Advance(MoonlightPolicy.Interval);

        Assert.Empty(Step(new TimerElapsed(MoonlightPolicy.TimerId)).Commands.OfType<AskMoonlightComputers>());
    }

    [Fact]
    public void The_entry_of_the_session_is_not_probed_at_the_start()
    {
        var config = Config();
        _preferences = config.Preferences;
        _orchestrator = new CoreOrchestrator(config, _time, moonlightCatalog: true);

        var started = Step(new OrchestratorStarted());

        Assert.DoesNotContain(started.Commands.OfType<ProbeExisting>(), probe => probe.AppId == Session);
    }

    // ----- The own game, more -----

    [Fact]
    public void A_game_that_ended_or_was_replaced_is_no_own_game()
    {
        Ready();
        Running(1);
        Home();
        Reply(Ask(Launch(2)), RunningGame.None);
        Exit();
        Attach();
        Home();
        Reply(Ask(Exit()), RunningGame.None);
        Read(RunningGame.Unknown);
        Assert.Null(Shown(A).Running);

        Running(1);
        Home();
        Read(RunningGame.None);
        Open(B);
        Reply(Ask(Launch(3, B)), RunningGame.None);
        Exit();
        Open(A);
        Read(RunningGame.Unknown);
        Assert.Null(Shown(A).Running);
    }

    [Fact]
    public void A_client_closed_during_the_evaluation_for_another_computer_leaves_the_own_game()
    {
        Ready();
        Running(1);
        Home();
        var end = Ask(Step(new StreamWindowLost(Session)));
        Open(B);
        Reply(Ask(Launch(3, B)), RunningGame.None);
        // The question of the lost window comes back late and says nothing certain.
        Reply(end, RunningGame.Unknown);
        Exit();
        Open(A);

        Read(RunningGame.Unknown);

        Assert.Equal(new RunningGameInfo(1, null), Shown(A).Running);
    }

    [Fact]
    public void A_show_cancels_a_waiting_hide_and_a_second_hide_writes_once()
    {
        Ready();
        Running(1);
        Home();
        Step(new ChangeSetting("hide", new SetTileHidden(A, true)));
        Step(new ChangeSetting("show", new SetTileHidden(A, false)));
        Assert.Empty(Exit().Commands.OfType<ApplyPreferenceChange>());

        Running(1);
        Home();
        Step(new ChangeSetting("hide-1", new SetTileHidden(A, true)));
        Step(new ChangeSetting("hide-2", new SetTileHidden(A, true)));

        Assert.Single(Exit().Commands.OfType<ApplyPreferenceChange>());
    }

    // ----- Privacy -----

    [Fact]
    public void No_title_and_no_name_is_in_the_text_of_a_message_of_the_session()
    {
        Ready();
        var launch = Launch(1);
        var reply = Reply(Ask(launch), RunningGame.Of(2));
        Running(1);
        Home();

        var texts = new object?[] { reply.GameResults[0], reply.GameResults[0].Conflict, _moonlight, _moonlight!.Session, Shown(A), Tile(A).Computer };

        Assert.All(texts, value => Assert.DoesNotContain("TEST-", value!.ToString()));
    }

    // ----- The harness -----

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

    private void Start(bool program = false)
    {
        var config = Config();
        _preferences = config.Preferences;
        _orchestrator = new CoreOrchestrator(config, _time, moonlightCatalog: true, moonlightProgram: program);
        Step(new OrchestratorStarted());
        if (program)
        {
            Step(new MoonlightProgramRead(_programRead, MoonlightProgramState.Found, "6.2.0", MoonlightProgramSource.Apps));
        }
    }

    // Two computers with their games, the screen of the first one open, and the answers to its first questions.
    private void Ready(bool paired = true, bool program = false)
    {
        Start(program);
        MoonlightGame[] games = [Game(1), Game(2)];
        Stored(
            new MoonlightComputer(A, "TEST-PC-1", paired, games),
            new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]));
        var open = Open(A);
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

    private OrchestratorResult Step(IOrchestratorMessage message)
    {
        var result = _orchestrator.Handle(message);
        _sent.AddRange(result.Commands);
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

    private OrchestratorResult Stored(params MoonlightComputer[] computers) =>
        Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Ok, null, computers));

    private OrchestratorResult Open(string hostId) => Step(new ViewChanged(ShellView.Computer, HostId: hostId));

    private OrchestratorResult Launch(int? gameId, string hostId = A) => Step(new LaunchGame($"r-{++_requests}", hostId, gameId));

    private static AskMoonlightComputers Ask(OrchestratorResult result) => Assert.Single(result.Commands.OfType<AskMoonlightComputers>());

    private OrchestratorResult Reply(AskMoonlightComputers ask, RunningGame game, bool answered = true) =>
        Step(new MoonlightComputerRead(ask.CmdId, ask.HostIds[0], answered, game));

    // One round of the open screen with the state of the computer A.
    private void Read(RunningGame game, bool answered = true)
    {
        _time.Advance(MoonlightPolicy.Interval);
        var ask = Ask(Step(new TimerElapsed(MoonlightPolicy.TimerId)));
        Assert.Contains(A, ask.HostIds);
        foreach (var hostId in ask.HostIds)
        {
            Step(new MoonlightComputerRead(ask.CmdId, hostId, hostId != A || answered, hostId == A ? game : RunningGame.None));
        }
    }

    private OrchestratorResult Attach() => Step(new AppWindowAttached(Session, Window, 5000, Adopted: false));

    private void Running(int gameId)
    {
        Reply(Ask(Launch(gameId)), RunningGame.None);
        Attach();
    }

    private OrchestratorResult Home() => Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, _actionTime += 1000));

    private OrchestratorResult Exit() => Step(new ProcessExited(Session, ExitCode: 0));

    private ShellComputer Shown(string hostId) => Assert.Single(_moonlight!.Computers, computer => computer.HostId == hostId);

    private AppSnapshot Tile(string appId) => Assert.Single(_snapshot.Apps, app => app.AppId == appId);
}
