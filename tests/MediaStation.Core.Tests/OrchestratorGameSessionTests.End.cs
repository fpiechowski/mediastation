using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>"Disconnect", "End the game", "End it and start the new one" and the window of <c>quit</c> (ticket 3.7, AD-30).</summary>
public partial class OrchestratorGameSessionTests
{
    private const string UuidA = "00000000-0000-4000-8000-000000000001";

    // ----- Disconnect -----

    [Fact]
    public void Disconnect_closes_the_client_without_quit_and_answers_after_its_end()
    {
        Ready();
        Running(1);
        Home();
        Read(RunningGame.Of(1));

        var disconnect = Step(new DisconnectGame("d-1", A));

        Assert.Single(disconnect.Commands.OfType<StopApp>(), stop => stop.AppId == Session);
        Assert.Empty(disconnect.GameResults);

        var ended = Exit();

        var result = Assert.Single(ended.GameResults);
        Assert.Equal(("d-1", GameAction.Disconnect, true, (GameErrorCode?)null), (result.RequestId, result.Action, result.Ok, result.ErrorCode));
        Assert.Null(_moonlight!.LastOutcome);
        Assert.Null(_moonlight.Session);
        Assert.Equal(new RunningGameInfo(1, "TEST-GAME-1"), Shown(A).Running);
        Assert.Empty(_sent.OfType<QuitGame>());
        Assert.Empty(ended.Commands.OfType<AskMoonlightComputers>());
    }

    [Fact]
    public void Disconnect_of_a_picture_without_a_game_leaves_no_bar_and_no_own_game()
    {
        Ready();
        Running(1);
        Home();
        Read(RunningGame.None);
        Assert.True(_moonlight!.Session!.GameEnded);

        Step(new DisconnectGame("d-1", A));
        var ended = Exit();

        Assert.True(Assert.Single(ended.GameResults).Ok);
        Assert.Null(_moonlight.Session);
        Read(RunningGame.Unknown);
        Assert.Null(Shown(A).Running);
    }

    [Theory]
    [InlineData("noSession")]
    [InlineData("foreground")]
    [InlineData("otherComputer")]
    [InlineData("unknownHost")]
    public void Disconnect_without_a_live_session_in_the_background_closes_nothing(string case_)
    {
        Ready();
        if (case_ != "noSession")
        {
            Running(1);
        }

        if (case_ is "otherComputer" or "unknownHost")
        {
            Home();
        }

        var hostId = case_ switch
        {
            "otherComputer" => B,
            "unknownHost" => "host-00000000-0000-4000-8000-000000000009",
            _ => A,
        };
        var disconnect = Step(new DisconnectGame("d-1", hostId));

        var result = Assert.Single(disconnect.GameResults);
        Assert.Equal((GameAction.Disconnect, GameErrorCode.UnknownGame), (result.Action, result.ErrorCode!.Value));
        Assert.DoesNotContain(disconnect.Commands, command => command is StopApp or QuitGame);
    }

    [Fact]
    public void A_client_that_does_not_end_on_disconnect_gives_appCloseFailed()
    {
        Ready();
        Running(1);
        Home();
        var disconnect = Step(new DisconnectGame("d-1", A));
        var deadline = Assert.Single(disconnect.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Session);

        var late = Step(new TimerElapsed(deadline.TimerId));

        var result = Assert.Single(late.GameResults);
        Assert.Equal((GameAction.Disconnect, false, GameErrorCode.AppCloseFailed), (result.Action, result.Ok, result.ErrorCode!.Value));
    }

    // ----- End the game -----

    public static TheoryData<RunningGameKind, int?, int?, bool> Ends => new()
    {
        // kind after quit, running game, exit code, success
        { RunningGameKind.None, null, 0, true },
        { RunningGameKind.None, null, 1, true },
        { RunningGameKind.None, null, null, true },
        { RunningGameKind.Unknown, null, 0, true },
        { RunningGameKind.Unknown, null, 1, false },
        { RunningGameKind.Unknown, null, null, false },
        { RunningGameKind.NoneOwn, null, 0, true },
        { RunningGameKind.NoneOwn, null, 1, false },
        { RunningGameKind.Game, 1, 0, false },
        { RunningGameKind.Game, 2, 0, false },
    };

    [Theory]
    [MemberData(nameof(Ends))]
    public void End_sends_one_quit_then_asks_and_answers_by_the_state_and_the_code(RunningGameKind kind, int? running, int? exitCode, bool success)
    {
        Ready();
        Running(1);
        Home();

        var end = End(1);

        var quit = Assert.Single(end.Commands.OfType<QuitGame>());
        Assert.Equal((Session, UuidA), (quit.AppId, quit.Host));
        Assert.Empty(end.GameResults);
        Assert.Empty(end.Commands.OfType<StopApp>());
        Assert.Equal(new EndingGame(A, 1), _moonlight!.EndingGame);

        var ask = Ask(Step(new GameQuitEnded(quit.CmdId, exitCode)));
        Assert.Equal([A], ask.HostIds);
        var reply = Reply(ask, new RunningGame(kind, running));

        var result = Assert.Single(reply.GameResults);
        Assert.Equal((GameAction.End, success, success ? null : (GameErrorCode?)GameErrorCode.EndFailed), (result.Action, result.Ok, result.ErrorCode));
        Assert.StartsWith("e-", result.RequestId);
        Assert.Null(_moonlight.EndingGame);
        Assert.Null(_moonlight.LastOutcome);
        Assert.Equal((A, (int?)1, exitCode, (RunningGameKind?)kind, success), (reply.GameEnd!.HostId, reply.GameEnd.GameId, reply.GameEnd.ExitCode, reply.GameEnd.State, reply.GameEnd.Ok));
        Assert.Equal(success, reply.Commands.Any(command => command is StopApp { AppId: Session }));
        if (success)
        {
            Exit();
            Assert.Null(_moonlight.Session);
            Assert.Null(_moonlight.LastOutcome);
        }
        else
        {
            Assert.NotNull(_moonlight.Session);
        }
    }

    [Fact]
    public void A_quit_that_no_host_got_and_no_answer_of_the_computer_give_endFailed()
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());

        var ask = Ask(Step(new CommandFailed(quit.CmdId, ErrorCode.AppNotRegistered)));
        var reply = Reply(ask, RunningGame.Unknown, answered: false);

        Assert.Equal(GameErrorCode.EndFailed, Assert.Single(reply.GameResults).ErrorCode);
        Assert.Null(reply.GameEnd!.State);
        Assert.Null(reply.GameEnd.ExitCode);
        Assert.NotNull(_moonlight!.Session);
    }

    // AD-30: a computer that says "none" still gets `quit`, and the game that runs with no session in MediaStation ends the same way.
    [Fact]
    public void End_of_a_game_of_another_device_needs_no_session()
    {
        Ready();
        Read(RunningGame.Of(2));

        var quit = Assert.Single(End(2).Commands.OfType<QuitGame>());
        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 1))), RunningGame.None);

        Assert.True(Assert.Single(reply.GameResults).Ok);
        Assert.Empty(reply.Commands.OfType<StopApp>());
        Assert.Null(Shown(A).Running);
    }

    // The game ended before the confirmation: `none` with code 1 is a success, the client closes and no message shows.
    [Fact]
    public void A_game_that_ended_before_the_quit_is_a_success_with_each_code()
    {
        Ready();
        Running(1);
        Home();

        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());
        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 1))), RunningGame.None);

        Assert.True(Assert.Single(reply.GameResults).Ok);
        Assert.Single(reply.Commands.OfType<StopApp>());
        Exit();
        Assert.Null(_moonlight!.LastOutcome);
        Assert.Null(_moonlight.Session);
    }

    [Theory]
    [InlineData("exit")]
    [InlineData("window")]
    public void A_client_that_ends_during_quit_is_expected(string trigger)
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());

        var gone = trigger == "exit" ? Exit() : Step(new StreamWindowLost(Session));

        Assert.Empty(gone.Commands.OfType<AskMoonlightComputers>());
        Assert.Equal(trigger == "window", gone.Commands.Any(command => command is StopApp));
        Assert.Equal(trigger == "exit", gone.Commands.Any(command => command is ForgetProcessTree { RootPid: 5000 }));
        Assert.Null(_moonlight!.LastOutcome);
        if (trigger == "window")
        {
            Exit();
        }

        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.None);

        Assert.True(Assert.Single(reply.GameResults).Ok);
        Assert.Null(_moonlight.LastOutcome);
        Assert.Equal(AppLifecycleState.NotRunning, Tile(A).State);
    }

    [Fact]
    public void A_failed_end_after_the_client_ended_keeps_the_game_on_a_computer_that_cannot_say()
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());
        Exit();

        Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 1))), RunningGame.Unknown);

        Assert.Equal(new RunningGameInfo(1, null), Shown(A).Running);
    }

    [Fact]
    public void A_successful_end_after_the_client_ended_forgets_the_game_on_a_computer_that_cannot_say()
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());
        Exit();

        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.Unknown);

        Assert.True(Assert.Single(reply.GameResults).Ok);
        Assert.Null(Shown(A).Running);
    }

    [Fact]
    public void A_read_that_started_before_the_end_of_quit_does_not_count()
    {
        Ready();
        Running(1);
        Home();
        _time.Advance(MoonlightPolicy.Interval);
        var round = Ask(Step(new TimerElapsed(MoonlightPolicy.TimerId)));
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());
        var ask = Ask(Step(new GameQuitEnded(quit.CmdId, 1)));

        var stale = Step(new MoonlightComputerRead(round.CmdId, A, true, RunningGame.None));

        Assert.Empty(stale.GameResults);
        Assert.NotNull(_moonlight!.EndingGame);
        Assert.False(Assert.Single(Reply(ask, RunningGame.Of(1)).GameResults).Ok);
    }

    // The game of the request is not the one the computer gives now: no `quit`.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Another_game_than_the_confirmed_one_gives_unknownGame_and_no_quit(bool fromRead)
    {
        Ready();
        if (fromRead)
        {
            Read(RunningGame.Of(2));
        }
        else
        {
            Running(2);
            Home();
        }

        var end = End(1);

        var result = Assert.Single(end.GameResults);
        Assert.Equal((GameAction.End, GameErrorCode.UnknownGame), (result.Action, result.ErrorCode!.Value));
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    [Theory]
    [InlineData("launch")]
    [InlineData("end")]
    [InlineData("disconnect")]
    public void A_second_request_during_an_end_is_busy(string second)
    {
        Ready();
        Running(1);
        Home();
        End(1);

        var result = second switch
        {
            "launch" => Launch(2),
            "end" => End(1),
            _ => Step(new DisconnectGame("d-1", A)),
        };

        Assert.Equal(GameErrorCode.Busy, Assert.Single(result.GameResults).ErrorCode);
        Assert.Empty(result.Commands);
    }

    [Theory]
    [InlineData("foreground")]
    [InlineData("starting")]
    public void End_while_a_game_starts_or_shows_is_busy(string state)
    {
        Ready();
        var reply = Reply(Ask(Launch(1)), RunningGame.None);
        if (state == "foreground")
        {
            Attach();
        }

        var end = End(1);

        Assert.Single(reply.Commands.OfType<StartApp>());
        Assert.Equal(GameErrorCode.Busy, Assert.Single(end.GameResults).ErrorCode);
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    [Fact]
    public void End_on_an_unknown_computer_or_without_Moonlight_sends_no_quit()
    {
        Ready(program: true);

        var unknown = Step(new EndGame("e-1", "host-00000000-0000-4000-8000-000000000009", 1));
        Assert.Equal(GameErrorCode.UnknownGame, Assert.Single(unknown.GameResults).ErrorCode);

        Step(new CommandFailed(999, ErrorCode.ClientNotFound));
        Step(new MoonlightProgramRead(_programRead, MoonlightProgramState.Missing, null, null));
        var missing = End(1);

        Assert.Equal(GameErrorCode.MoonlightMissing, Assert.Single(missing.GameResults).ErrorCode);
        Assert.Equal(OpenFailureReason.MoonlightMissing, _moonlight!.OpenFailure!.Reason);
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    [Fact]
    public void Hiding_the_computer_during_an_end_hides_it_and_lets_quit_run()
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());

        var hide = Step(new ChangeSetting("hide", new SetTileHidden(A, true)));
        Assert.Single(hide.Commands.OfType<StopApp>());
        Assert.Single(Exit().Commands.OfType<ApplyPreferenceChange>());

        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.None);

        Assert.True(Assert.Single(reply.GameResults).Ok);
    }

    // ----- End it and start the new one -----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Replace_ends_the_running_game_and_starts_the_new_one_after_the_client_of_before(bool clientEndsDuringQuit)
    {
        Ready();
        Running(1);
        Home();

        var quit = Assert.Single(Reply(Ask(ConfirmedReplace(2, 1)), RunningGame.Of(1)).Commands.OfType<QuitGame>());

        Assert.Equal(new EndingGame(A, 1), _moonlight!.EndingGame);
        Assert.Equal(new StartingGame(A, 2), _moonlight.StartingGame);
        if (clientEndsDuringQuit)
        {
            Assert.Empty(Exit().Commands.OfType<StartApp>());
        }

        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.None);

        if (!clientEndsDuringQuit)
        {
            Assert.Single(reply.Commands.OfType<StopApp>());
            Assert.Empty(reply.Commands.OfType<StartApp>());
            Assert.Empty(reply.GameResults);
            reply = Exit();
        }

        Assert.Equal(Session, Assert.Single(reply.Commands.OfType<StartApp>()).AppId);
        var result = Assert.Single(reply.GameResults);
        Assert.Equal((GameAction.Launch, true), (result.Action, result.Ok));
        Assert.Null(_moonlight.EndingGame);
        Assert.Null(_moonlight.LastOutcome);
    }

    [Fact]
    public void Replace_on_another_computer_closes_the_client_of_before_too()
    {
        Ready();
        Running(1);
        Home();
        Open(B);

        var replace = ConfirmedReplace(3, 4, B);
        var bQuit = Assert.Single(Reply(Ask(replace), RunningGame.Of(4)).Commands.OfType<QuitGame>());
        Assert.Equal("00000000-0000-4000-8000-000000000002", bQuit.Host);

        var reply = Reply(Ask(Step(new GameQuitEnded(bQuit.CmdId, 0))), RunningGame.None);

        Assert.Single(reply.Commands.OfType<StopApp>());
        Assert.Single(Exit().Commands.OfType<StartApp>());
    }

    [Theory]
    [InlineData(RunningGameKind.Game, 0)]
    [InlineData(RunningGameKind.Unknown, 1)]
    public void A_failed_end_before_a_start_stops_nothing_and_starts_nothing(RunningGameKind kind, int exitCode)
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(Reply(Ask(ConfirmedReplace(2, 1)), RunningGame.Of(1)).Commands.OfType<QuitGame>());

        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, exitCode))), new RunningGame(kind, kind == RunningGameKind.Game ? 1 : null));

        var result = Assert.Single(reply.GameResults);
        Assert.Equal((GameAction.Launch, false, GameErrorCode.EndFailed), (result.Action, result.Ok, result.ErrorCode!.Value));
        Assert.DoesNotContain(reply.Commands, command => command is StartApp or StopApp);
        Assert.Null(_moonlight!.StartingGame);
        Assert.NotNull(_moonlight.Session);
    }

    [Theory]
    [InlineData(RunningGameKind.None)]
    [InlineData(RunningGameKind.NoneOwn)]
    [InlineData(RunningGameKind.Unknown)]
    public void Replace_of_a_game_that_is_gone_starts_with_no_quit(RunningGameKind kind)
    {
        Ready();

        var reply = Reply(Ask(Replace(2)), new RunningGame(kind, null));

        Assert.Single(reply.Commands.OfType<StartApp>());
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    [Theory]
    [InlineData(false, true, GameErrorCode.ComputerOff)]
    [InlineData(true, false, GameErrorCode.ComputerUnpaired)]
    public void Replace_on_a_computer_that_is_off_or_unpaired_ends_nothing(bool answered, bool paired, GameErrorCode code)
    {
        Ready(paired: paired);

        var reply = Reply(Ask(Replace(1)), RunningGame.Of(2), answered);

        Assert.Equal(code, Assert.Single(reply.GameResults).ErrorCode);
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    // The dialog named game 2. The computer runs another game at the confirmation, so the dialog asks again and no `quit` goes out.
    [Fact]
    public void Replace_after_the_running_game_changed_asks_again_and_ends_only_the_named_game()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.Of(2));

        var changed = Reply(Ask(Replace(1)), RunningGame.Of(9));

        var result = Assert.Single(changed.GameResults);
        Assert.Equal((false, (GameErrorCode?)null, new GameConflict(9, null)), (result.Ok, result.ErrorCode, result.Conflict));
        Assert.Empty(_sent.OfType<QuitGame>());
        Assert.Null(_moonlight!.StartingGame);

        Assert.Single(Reply(Ask(Replace(1)), RunningGame.Of(9)).Commands.OfType<QuitGame>());
    }

    // No dialog named the running game of this computer: the answer is the conflict that opens the dialog, and only its confirmation ends the game.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Replace_with_no_conflict_of_this_computer_asks_first(bool conflictOfAnother)
    {
        Ready();
        if (conflictOfAnother)
        {
            Reply(Ask(Launch(1)), RunningGame.Of(4));
        }

        Open(B);
        var unnamed = Reply(Ask(Replace(3, B)), RunningGame.Of(4));

        Assert.Equal(new GameConflict(4, null), Assert.Single(unnamed.GameResults).Conflict);
        Assert.Empty(_sent.OfType<QuitGame>());
        Assert.Single(Reply(Ask(Replace(3, B)), RunningGame.Of(4)).Commands.OfType<QuitGame>());
    }

    [Theory]
    [InlineData("launch")]
    [InlineData("replace")]
    public void A_confirmation_counts_for_the_next_request_only(string next)
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.Of(2));

        // Home cancels this request before its answer.
        _ = next == "launch" ? Launch(1) : Replace(1);
        Home();
        var later = Reply(Ask(Replace(1)), RunningGame.Of(2));

        Assert.Equal(new GameConflict(2, "TEST-GAME-2"), Assert.Single(later.GameResults).Conflict);
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    // `stream` needs the title, so a game without one never starts: the running game must not end for it.
    [Fact]
    public void Replace_with_a_game_that_cannot_start_ends_nothing()
    {
        Ready();
        Assert.Single(Step(new LaunchGame("r-host", "host-00000000-0000-4000-8000-000000000009", 1)).Commands.OfType<ReadMoonlightStore>());
        Stored(new MoonlightComputer(A, "TEST-PC-1", true, [new MoonlightGame(5, " "), Game(2)]), new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]));

        var reply = Reply(Ask(ConfirmedReplace(5, 2)), RunningGame.Of(2));

        Assert.Equal(GameErrorCode.UnknownGame, Assert.Single(reply.GameResults).ErrorCode);
        Assert.Empty(_sent.OfType<QuitGame>());
        Assert.Null(_moonlight!.StartingGame);
    }

    // ----- Busy while a start or the end of a session is open -----

    [Theory]
    [InlineData("startWithNoAnswer")]
    [InlineData("endOfSessionWithNoAnswer")]
    public void End_while_the_computer_is_asked_is_busy(string state)
    {
        Ready();
        if (state == "startWithNoAnswer")
        {
            Launch(1);
        }
        else
        {
            Running(1);
            Home();
            Step(new StreamWindowLost(Session));
        }

        var end = End(1);

        Assert.Equal(GameErrorCode.Busy, Assert.Single(end.GameResults).ErrorCode);
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    [Fact]
    public void Disconnect_while_a_start_is_asked_is_busy()
    {
        Ready();
        Running(1);
        Home();
        Launch(2);

        var disconnect = Step(new DisconnectGame("d-1", A));

        Assert.Equal(GameErrorCode.Busy, Assert.Single(disconnect.GameResults).ErrorCode);
        Assert.Empty(disconnect.Commands);
    }

    // ----- The computer of the end -----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_end_on_a_computer_that_leaves_the_list_gives_endFailed(bool leavesDuringTheQuestion)
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(End(1).Commands.OfType<QuitGame>());
        Assert.Single(Exit().Commands.OfType<ReadMoonlightStore>());
        var only = new MoonlightComputer(B, "TEST-PC-2", true, [Game(3)]);

        OrchestratorResult reply;
        if (leavesDuringTheQuestion)
        {
            var ask = Ask(Step(new GameQuitEnded(quit.CmdId, 0)));
            Stored(only);
            reply = Reply(ask, RunningGame.None);
        }
        else
        {
            Stored(only);
            reply = Step(new GameQuitEnded(quit.CmdId, 0));
            Assert.Empty(reply.Commands.OfType<AskMoonlightComputers>());
        }

        Assert.Equal(GameErrorCode.EndFailed, Assert.Single(reply.GameResults).ErrorCode);
        Assert.Null(_moonlight!.EndingGame);
    }

    [Fact]
    public void An_end_on_another_computer_keeps_the_client_of_the_live_session()
    {
        Ready();
        Running(1);
        Home();
        Open(B);

        var quit = Assert.Single(Step(new EndGame("e-b", B, 3)).Commands.OfType<QuitGame>());
        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.None);

        Assert.True(Assert.Single(reply.GameResults).Ok);
        Assert.Empty(reply.Commands.OfType<StopApp>());
        Assert.NotNull(_moonlight!.Session);
        Assert.False(_moonlight.Session.GameEnded);
    }

    [Fact]
    public void Home_during_replace_cancels_the_start_and_quit_still_ends_the_game()
    {
        Ready();
        Running(1);
        Home();
        var quit = Assert.Single(Reply(Ask(ConfirmedReplace(2, 1)), RunningGame.Of(1)).Commands.OfType<QuitGame>());

        var home = Home();

        Assert.Equal(GameErrorCode.Cancelled, Assert.Single(home.GameResults).ErrorCode);
        Assert.NotNull(_moonlight!.EndingGame);
        var reply = Reply(Ask(Step(new GameQuitEnded(quit.CmdId, 0))), RunningGame.None);

        Assert.Empty(reply.GameResults);
        Assert.Empty(reply.Commands.OfType<StartApp>());
        Assert.Single(reply.Commands.OfType<StopApp>());
        Exit();
        Assert.Null(_moonlight.Session);
        Assert.Null(_moonlight.LastOutcome);
        Assert.Empty(_sent.OfType<StartApp>().Skip(1));
    }

    // ----- The other game after a failed start (UX-47) -----

    [Fact]
    public void A_conflict_of_a_retry_keeps_the_last_result_and_names_the_running_game()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.None);
        Reply(Ask(Exit()), RunningGame.Of(2));
        Assert.Equal(SessionOutcome.StartFailed, _moonlight!.LastOutcome!.Outcome);

        var retry = Reply(Ask(Launch(1)), RunningGame.Of(2));

        Assert.Equal(new GameConflict(2, "TEST-GAME-2"), Assert.Single(retry.GameResults).Conflict);
        Assert.Equal((SessionOutcome.StartFailed, "TEST-GAME-2"), (_moonlight.LastOutcome!.Outcome, _moonlight.LastOutcome.OtherGameTitle));
    }

    // "Back to the running game": the same game with no replaceRunning starts or returns with no `quit`.
    [Fact]
    public void Back_to_the_running_game_after_a_conflict_starts_it_with_no_quit()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.Of(2));

        var reply = Reply(Ask(Launch(2)), RunningGame.Of(2));

        Assert.Single(reply.Commands.OfType<StartApp>());
        Assert.Empty(_sent.OfType<QuitGame>());
    }

    // ----- No quit without a confirmation (the risk of the ticket) -----

    [Fact]
    public void No_path_without_a_confirmed_end_sends_quit()
    {
        Ready();
        Reply(Ask(Launch(1)), RunningGame.Of(2));
        Running(2);
        Home();
        Launch(null);
        Home();
        Step(new DisconnectGame("d-1", A));
        Exit();
        Running(1);
        Home();
        Reply(Ask(Launch(2)), RunningGame.Of(1));
        Step(new ChangeSetting("hide", new SetTileHidden(A, true)));
        Exit();
        Step(new ChangeSetting("show", new SetTileHidden(A, false)));
        Open(A);
        Running(1);
        Reply(Ask(Exit()), RunningGame.Of(1));
        Running(1);
        Reply(Ask(Step(new StreamWindowLost(Session))), RunningGame.Unknown, answered: false);
        Exit();
        Reply(Ask(Launch(1)), RunningGame.None);
        Exit();

        Assert.Empty(_sent.OfType<QuitGame>());
    }

    // ----- The window of quit (DW-307) -----

    [Fact]
    public void A_window_of_quit_is_minimized_and_MediaStation_comes_to_the_top()
    {
        Ready();

        var shown = Step(new QuitWindowShown(0x77));

        Assert.Collection(
            shown.Commands.Where(command => command is WindowCommand),
            command => Assert.Equal(0x77, Assert.IsType<MinimizeWindow>(command).Hwnd),
            command => Assert.IsType<ShowShell>(command));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_window_of_quit_leaves_an_application_in_front(bool attached)
    {
        Ready();
        Step(new LaunchApp("netflix"));
        if (attached)
        {
            Step(new AppWindowAttached("netflix", 0x44, 6000, Adopted: false));
        }

        var shown = Step(new QuitWindowShown(0x77));

        Assert.Equal(0x77, Assert.IsType<MinimizeWindow>(Assert.Single(shown.Commands.OfType<WindowCommand>())).Hwnd);
    }

    private OrchestratorResult End(int gameId) => Step(new EndGame($"e-{++_requests}", A, gameId));

    private OrchestratorResult Replace(int gameId, string hostId = A) => Step(new LaunchGame($"r-{++_requests}", hostId, gameId, ReplaceRunning: true));

    // The dialog names the running game, and the user confirms its end.
    private OrchestratorResult ConfirmedReplace(int gameId, int running, string hostId = A)
    {
        Assert.Equal(running, Assert.Single(Reply(Ask(Launch(gameId, hostId)), RunningGame.Of(running)).GameResults).Conflict!.GameId);
        return Replace(gameId, hostId);
    }
}
