using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Orchestrator;

/// <summary>
/// The end of a game has its result (<c>moonlightGameEnd</c> in the log). <see cref="State"/> is <c>null</c> when the computer did not answer. Ids only:
/// no title, no name and no address.
/// </summary>
public sealed record GameEndTrace(string HostId, int? GameId, int? ExitCode, RunningGameKind? State, bool Ok);

public sealed partial record OrchestratorResult
{
    /// <summary>An end of a game got its result in this step, or <c>null</c>.</summary>
    public GameEndTrace? GameEnd { get; init; }
}

// "Disconnect", "End the game" and the window of `quit` (AD-30). Only a confirmed "End the game" (`endGame`) and "End it and start the new one"
// (`launchGame` with `replaceRunning`) reach `StartEnding`, the one place that sends `quit`.
public sealed partial class Orchestrator
{
    // The end of a game that runs: from `quit` to the read of the computer that follows it.
    private GameEnding? _ending;

    // A "Disconnect" that waits for the end of its client.
    private (string RequestId, string HostId)? _disconnect;

    // The game that the last conflict answer named: its dialog asks the user to confirm the end of this game. The next request takes it.
    private (string HostId, int GameId)? _namedConflict;

    // The game whose end the user confirmed with this launch, or null. A confirmation counts for one request only.
    private int? TakeConfirmedEnd(LaunchGame launch)
    {
        var named = _namedConflict;
        _namedConflict = null;
        return launch.ReplaceRunning && named is { } conflict && conflict.HostId == launch.HostId ? conflict.GameId : null;
    }

    // The end of a game runs on the computer of the session target, so the end of its client is expected.
    private bool EndingHere => _ending is { } ending && _target?.HostId == ending.HostId;

    private OrchestratorResult OnEndGame(EndGame end)
    {
        if (_session is not { } session)
        {
            return Refused(end.RequestId, GameErrorCode.UnknownGame, GameAction.End);
        }

        // No `quit` while a client starts, also the one of a tile: it can end the stream of that client.
        if (_request is not null || _ending is not null || _end is not null || session.State is AppLifecycleState.Starting or AppLifecycleState.Foreground
            || _apps.Exists(app => app.State == AppLifecycleState.Starting && HasLiveClient(app)))
        {
            return Refused(end.RequestId, GameErrorCode.Busy, GameAction.End);
        }

        if (ComputerOf(end.HostId) is not { } computer)
        {
            return Refused(end.RequestId, GameErrorCode.UnknownGame, GameAction.End);
        }

        if (MoonlightAbsent || session.State == AppLifecycleState.Unavailable || !HasHost(session))
        {
            ShowMoonlightMissing();
            return Refused(end.RequestId, GameErrorCode.MoonlightMissing, GameAction.End);
        }

        // Another game than the one the user confirmed: no `quit`. With no certain answer the end goes on (AD-30: `none` does not skip `quit`).
        var known = KnownGameOf(computer);
        if (end.GameId is { } asked && known is { } running && asked != running)
        {
            return Refused(end.RequestId, GameErrorCode.UnknownGame, GameAction.End);
        }

        var step = new SessionStep();
        StartEnding(step, end.RequestId, end.HostId, end.GameId ?? known);
        return step.ToResult(this);
    }

    // The game that the screen of the computer shows as running: the last answer, else the live session, else the own game.
    private int? KnownGameOf(Computer computer) =>
        computer.Game.Kind == RunningGameKind.Game ? computer.Game.GameId
        : HasLiveSession && !_gameEnded && _target!.HostId == computer.Known.HostId ? _target.GameId
        : computer.OwnGame;

    private void StartEnding(SessionStep step, string? requestId, string hostId, int? gameId)
    {
        var quit = new QuitGame(NextCmdId(), _session!.AppId, hostId[MoonlightComputer.IdPrefix.Length..]);
        _ending = new GameEnding(requestId, hostId, gameId, quit.CmdId);
        step.Commands.Add(quit);
        step.Changed = true;
    }

    // `quit` is over, with a code or without one: the computer is asked, and only the answer of this question counts.
    private OrchestratorResult OnGameQuitEnded(long cmdId, int? exitCode)
    {
        if (_ending is not { AskCmdId: 0 } ending || ending.QuitCmdId != cmdId)
        {
            return OrchestratorResult.None;
        }

        ending.ExitCode = exitCode;
        var step = new SessionStep();
        if (ComputerOf(ending.HostId) is { } computer)
        {
            ending.AskCmdId = NextCmdId();
            computer.AskCmdId = ending.AskCmdId;
            step.Commands.Add(new AskMoonlightComputers(ending.AskCmdId, [ending.HostId]));
        }
        else
        {
            FinishEnding(step, answered: false, RunningGame.Unknown);
        }

        return step.ToResult(this);
    }

    private void FinishEnding(SessionStep step, bool answered, RunningGame game)
    {
        var ending = _ending!;
        _ending = null;
        var ok = MoonlightSessionRules.EndSucceeded(answered, game, ending.ExitCode);
        step.EndTrace = new GameEndTrace(ending.HostId, ending.GameId, ending.ExitCode, answered ? game.Kind : null, ok);
        step.Changed = true;
        if (ok)
        {
            ClearEndedGame(step, ending.HostId);
        }

        SettleUnpinnedInEnd(step, ok);

        // The answer of "End the game" does not wait for the end of the client.
        if (ending.RequestId is { } requestId)
        {
            step.Results.Add(new GameResult(requestId, GameAction.End, ok, ok ? null : GameErrorCode.EndFailed, null));
        }

        if (_request is { Replacing: true } request)
        {
            request.Replacing = false;
            if (ok)
            {
                CloseThenStart(step);
            }
            else
            {
                FailRequest(step, GameErrorCode.EndFailed);
            }
        }
    }

    // The game of the computer is gone: no memory of it, and the client of a session with that computer closes.
    private void ClearEndedGame(SessionStep step, string hostId)
    {
        if (ComputerOf(hostId) is { } computer)
        {
            computer.OwnGame = null;
        }

        if (_target?.HostId != hostId || !SessionClientAlive)
        {
            return;
        }

        _gameEnded = true;
        if (_session!.State == AppLifecycleState.Foreground)
        {
            NextTransitionId();
            ShowShellForSession(step);
        }

        CloseSession(step);
    }

    // The client of the session ended, or lost its stream window, while the game of its computer ends: expected, with no question and no result.
    private void EndExpected(SessionStep step, bool processAlive)
    {
        var session = _session!;
        if (session.State == AppLifecycleState.Foreground)
        {
            NextTransitionId();
            ShowShellForSession(step);
        }

        // An end that fails leaves the game on the computer, and a computer with no certain answer still shows it (AD-29).
        RememberOwnGame(string.Empty, 0);
        if (processAlive)
        {
            CloseSession(step);
            return;
        }

        session.Hwnd = null;
        session.LateWindowExpected = false;
        if (ForgetRule(session) is { } forget)
        {
            step.Commands.Add(forget);
        }

        session.State = AppLifecycleState.NotRunning;
        _windowShown = false;
        step.Changed = true;
    }

    private OrchestratorResult OnDisconnectGame(DisconnectGame disconnect)
    {
        if (_session is not { } session)
        {
            return Refused(disconnect.RequestId, GameErrorCode.UnknownGame, GameAction.Disconnect);
        }

        if (_request is not null || _ending is not null || _disconnect is not null)
        {
            return Refused(disconnect.RequestId, GameErrorCode.Busy, GameAction.Disconnect);
        }

        if (!HasLiveSession || session.State != AppLifecycleState.Background || _target!.HostId != disconnect.HostId)
        {
            return Refused(disconnect.RequestId, GameErrorCode.UnknownGame, GameAction.Disconnect);
        }

        var step = new SessionStep();
        RememberOwnGame(string.Empty, 0);
        _disconnect = (disconnect.RequestId, disconnect.HostId);
        CloseSession(step);
        return step.ToResult(this);
    }

    // The client of "Disconnect" ended, or did not end before the Stopping deadline.
    private void SettleDisconnect(SessionStep step, AppState session)
    {
        if (_disconnect is not { } disconnect || session.State == AppLifecycleState.Stopping)
        {
            return;
        }

        _disconnect = null;
        var failed = session is { State: AppLifecycleState.Failed, StopFailed: true };
        step.Results.Add(new GameResult(disconnect.RequestId, GameAction.Disconnect, !failed, failed ? GameErrorCode.AppCloseFailed : null, null));
        step.Changed = true;
    }

    // DW-307: the window of `quit` leaves the screen. Only the WindowManager moves windows (AD-15), and an application of the user keeps the foreground.
    private OrchestratorResult OnQuitWindowShown(QuitWindowShown shown)
    {
        var commands = new List<Command> { new MinimizeWindow(NextCmdId(), shown.Hwnd) };
        if (!_apps.Exists(app => app.State is AppLifecycleState.Foreground or AppLifecycleState.Starting))
        {
            commands.Add(new ShowShell(NextCmdId()));
        }

        return new OrchestratorResult(commands, null);
    }

    private EndingGame? EndingGameMessage() => _ending is { } ending ? new EndingGame(ending.HostId, ending.GameId) : null;

    private sealed class GameEnding(string? requestId, string hostId, int? gameId, long quitCmdId)
    {
        /// <summary>The request of "End the game", or <c>null</c> for an end before a new start, which answers through that request.</summary>
        public string? RequestId { get; } = requestId;

        public string HostId { get; } = hostId;

        public int? GameId { get; } = gameId;

        public long QuitCmdId { get; } = quitCmdId;

        /// <summary>The <c>cmdId</c> of the question after <c>quit</c>, or 0 while <c>quit</c> runs.</summary>
        public long AskCmdId { get; set; }

        public int? ExitCode { get; set; }
    }
}
