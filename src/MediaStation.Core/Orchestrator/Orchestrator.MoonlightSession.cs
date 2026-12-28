using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Orchestrator;

/// <summary>The times of the game session (AD-30).</summary>
public static class MoonlightSessionPolicy
{
    /// <summary>How long a start waits for the fresh state of the computer.</summary>
    public static readonly TimeSpan StartAnswerTimeout = TimeSpan.FromSeconds(2);

    /// <summary>The owner of the deadline in <see cref="ScheduleTimer"/>.</summary>
    public const string TimerOwner = "gameStart";
}

/// <summary>
/// The state of the game session changed (<c>moonlightSession</c> in the log). The snapshot has no tile of the session, so the loop writes no app state
/// of it. Ids only: no title, no name and no address.
/// </summary>
public sealed record GameSessionTrace(AppLifecycleState State, string HostId, int GameId, SessionOutcome? Outcome, int? ExitCode);

public sealed partial record OrchestratorResult
{
    /// <summary>The answers to <see cref="LaunchGame"/>; the loop publishes them after <see cref="Moonlight"/>.</summary>
    public IReadOnlyList<GameResult> GameResults { get; init; } = Array.Empty<GameResult>();

    /// <summary>The game session changed in this step, or <c>null</c>.</summary>
    public GameSessionTrace? GameSession { get; init; }
}

// The one game session (AD-30): the request to start a game, the triggers of its end, the result, the marker `gameEnded`, the own game and the hide of a
// computer with a session. The session is one app of the registry with a changing target; it is on no list of tiles. No stop here sends `quit`: the host
// closes the client of the session without it. `quit` goes only through `StartEnding` (Orchestrator.MoonlightEnd.cs).
public sealed partial class Orchestrator
{
    // The entry of the session in the registry; null when the catalog of Moonlight is off.
    private readonly AppState? _session;

    // The target of the last StartApp of the session, or null before the first one.
    private SessionTarget? _target;

    // The request that waits for the fresh state of the computer or for the end of the client of before.
    private GameRequest? _request;

    // The end that waits for the state of the computer.
    private SessionEnd? _end;

    // Whether the stream window of the running session showed, the last cmdId at that moment and the marker of AD-30.
    private bool _windowShown;
    private long _windowShownCmdId;
    private bool _gameEnded;

    // The end of the last session, until the next StartApp of a game.
    private LastOutcomeMemory? _lastOutcome;

    // The session was adopted after a restart of MediaStation and no game started from a screen since, so it has no origin (AD-30).
    private bool _noOrigin;

    // The client is being closed after a result that leaves the app in Failed.
    private bool _failAfterClose;

    // A hide of the tile of a computer or of a pinned game that waits for the end of its client.
    private (string ChangeId, string TileId)? _hideAfterSession;

    // The tile of the pinned game that started the session or returned to it, or null for the screen of a computer.
    private string? _startTile;

    // The number of ViewChanged messages: after it changed, the user is on another screen. A start keeps the number of its request.
    private long _viewChanges;
    private long _startViewChanges;

    private bool IsSession(string appId) => _session?.AppId == appId;

    // The live session: a client with a stream window that no result has taken.
    private bool HasLiveSession =>
        _session is { State: AppLifecycleState.Foreground or AppLifecycleState.Background } && _windowShown && _end is null && _target is not null;

    // Whether a client of the session can still run, so it has to end before the next one starts. A client that never showed a window has no RootPid, so a
    // failed stop counts too.
    private bool SessionClientAlive =>
        _session is { State: AppLifecycleState.Foreground or AppLifecycleState.Background or AppLifecycleState.Stopping }
        || _session is { State: AppLifecycleState.Failed, RootPid: > 0 } or { State: AppLifecycleState.Failed, StopFailed: true };

    private Computer? ComputerOf(string hostId) => _computers.Find(computer => computer.Known.HostId == hostId);

    private static MoonlightGame? GameOf(Computer? computer, int gameId) => computer?.Known.Games.FirstOrDefault(game => game.Id == gameId);

    // A game that `stream` can start: it is in the list and has a title.
    private static MoonlightGame? StartableGame(Computer computer, int gameId) =>
        GameOf(computer, gameId) is { } game && !string.IsNullOrWhiteSpace(game.Title) ? game : null;

    // The name of a game, or null when the list does not have it or has a name with no visible character.
    private static string? NameOf(Computer? computer, int gameId) =>
        GameOf(computer, gameId) is { } game && MoonlightGameList.CleanTitle(game.Title) is { Length: > 0 } title ? title : null;

    // The session has no tile: the home screen gets the pinned game that started it, else the computer of the game, else (that one hidden) its pinned game.
    private string ReturnIdOf(AppState app) => ReferenceEquals(app, _session) && _target is { } target ? ReturnTileOf(target) : app.AppId;

    // ----- The request of the user -----

    private OrchestratorResult OnLaunchGame(LaunchGame launch)
    {
        var step = new SessionStep();
        if (_session is not { } session)
        {
            return Refused(launch.RequestId, GameErrorCode.UnknownGame);
        }

        // In Foreground a second OK came after the return to the window: a question now would close the picture that the user sees. A computer or a pinned
        // game whose hide waits for the client gets no new game.
        var hiding = _hideAfterSession is { } hide
            && (hide.TileId == launch.HostId || (PinOf(hide.TileId) is { } hidden && launch.GameId is { } asked && Is(hidden, launch.HostId, asked)));
        if (_request is not null || _ending is not null || session.State is AppLifecycleState.Starting or AppLifecycleState.Foreground || hiding)
        {
            return Refused(launch.RequestId, GameErrorCode.Busy);
        }

        if (ComputerOf(launch.HostId) is not { } computer)
        {
            var commands = new List<Command>();
            if (!MoonlightAbsent)
            {
                ReadStore(commands);
            }

            return Refused(launch.RequestId, GameErrorCode.UnknownGame) with { Commands = commands };
        }

        if (MoonlightAbsent || session.State == AppLifecycleState.Unavailable || !HasHost(session))
        {
            ShowMoonlightMissing();
            return Refused(launch.RequestId, GameErrorCode.MoonlightMissing);
        }

        var live = HasLiveSession && session.State == AppLifecycleState.Background && _target!.HostId == launch.HostId;
        if (launch.GameId is not { } gameId)
        {
            return live ? Resume(step, launch.RequestId, null).ToResult(this) : Refused(launch.RequestId, GameErrorCode.UnknownGame);
        }

        // Another value than the pin of this game counts as none.
        var startTile = PinOf(launch.HostId, gameId) is { } pin && pin.Id == launch.AppId ? pin.Id : null;

        // The game of the live session that the computer still gives: a return, with no question.
        if (live && _target!.GameId == gameId && !_gameEnded)
        {
            return Resume(step, launch.RequestId, startTile).ToResult(this);
        }

        // A pinned game that the list does not have any more starts with the title of the pin (E03-REQ-18).
        if (GameOf(computer, gameId) is null && PinOf(launch.HostId, gameId) is null)
        {
            computer.GamesDue = true;
            return Refused(launch.RequestId, GameErrorCode.UnknownGame);
        }

        if (AnotherAppIsActive(session))
        {
            return Refused(launch.RequestId, GameErrorCode.Busy);
        }

        // A new request ends the evaluation with no result: the first row of the table of AD-30.
        if (_end is not null)
        {
            _end = null;
            if (session.State == AppLifecycleState.Background)
            {
                RememberOwnGame(launch.HostId, gameId);
                CloseSession(step);
            }

            _windowShown = false;
        }

        var cmdId = NextCmdId();
        var timerId = ++_timerId;
        computer.AskCmdId = cmdId;
        _request = new GameRequest(launch.RequestId, launch.HostId, gameId, NextTransitionId(), cmdId, timerId, _viewChanges, launch.ReplaceRunning, TakeConfirmedEnd(launch))
        {
            StartTile = startTile,
        };
        step.Commands.Add(new AskMoonlightComputers(cmdId, [launch.HostId], BeforeStart: true));
        step.Commands.Add(new ScheduleTimer(NextCmdId(), timerId, MoonlightSessionPolicy.TimerOwner, _time.GetUtcNow() + MoonlightSessionPolicy.StartAnswerTimeout));
        step.Changed = true;
        return step.ToResult(this);
    }

    private static OrchestratorResult Refused(string requestId, GameErrorCode code, GameAction action = GameAction.Launch) =>
        OrchestratorResult.None with { GameResults = [new GameResult(requestId, action, false, code, null)] };

    // The window of the live session comes back.
    private SessionStep Resume(SessionStep step, string requestId, string? startTile)
    {
        var session = _session!;
        if (AnotherAppIsActive(session) || session.Hwnd is not { } hwnd)
        {
            step.Results.Add(new GameResult(requestId, GameAction.Launch, false, AnotherAppIsActive(session) ? GameErrorCode.Busy : GameErrorCode.UnknownGame, null));
            return step;
        }

        _noOrigin = false;
        _startTile = startTile;
        var resumed = OnResume(session, hwnd);
        step.Commands.AddRange(resumed.Commands);
        step.Results.Add(new GameResult(requestId, GameAction.Launch, true, null, null));
        step.Changed = true;
        return step;
    }

    // The fresh state of the computer of the request, or no answer (the table "Przed startem").
    private void OnStartAnswer(SessionStep step, bool answered, RunningGame game)
    {
        var request = _request!;
        CancelRequestTimer(step, request);
        if (ComputerOf(request.HostId) is not { } computer)
        {
            FailRequest(step, GameErrorCode.UnknownGame);
            return;
        }

        // Before the client of before is closed; StartGame asks again after that wait.
        if (MoonlightAbsent)
        {
            FailRequest(step, GameErrorCode.MoonlightMissing);
            return;
        }

        switch (MoonlightSessionRules.DecideStart(answered, computer.Known.Paired, game, request.GameId, request.ReplaceRunning))
        {
            case BeforeStart.ComputerOff:
                FailRequest(step, GameErrorCode.ComputerOff);
                return;
            case BeforeStart.ComputerUnpaired:
                FailRequest(step, GameErrorCode.ComputerUnpaired);
                return;
            case BeforeStart.Replace when StartTitle(computer, request.GameId) is null:
                // The new game cannot start, so the running one does not end for it.
                FailRequest(step, GameErrorCode.UnknownGame);
                return;
            case BeforeStart.Conflict:
            case BeforeStart.Replace when request.ConfirmedEnd != game.GameId:
                // The user can confirm only the end of the game that the dialog names (E03-REQ-16). With no such confirmation the dialog asks.
                _namedConflict = (request.HostId, game.GameId!.Value);
                _request = null;
                step.Results.Add(new GameResult(request.RequestId, GameAction.Launch, false, null, new GameConflict(game.GameId!.Value, GameName(computer, game.GameId!.Value))));
                step.Changed = true;
                return;
            case BeforeStart.Replace:
                // The start waits for the end of the running game; Home can still cancel it, and `quit` then runs to its end.
                request.Replacing = true;
                StartEnding(step, requestId: null, request.HostId, game.GameId);
                return;
            default:
                break;
        }

        // The computer gives the game of the live session again: its window, with no second client.
        var session = _session!;
        if (HasLiveSession
            && session.State == AppLifecycleState.Background
            && _target!.HostId == request.HostId
            && _target.GameId == request.GameId
            && game.Kind == RunningGameKind.Game
            && game.GameId == request.GameId)
        {
            _request = null;
            Resume(step, request.RequestId, request.StartTile);
            return;
        }

        CloseThenStart(step);
    }

    // Every client of before ends first (AD-30, one client at a time). An end that waits for the computer gets no result.
    private void CloseThenStart(SessionStep step)
    {
        var request = _request!;
        if (!_apps.Exists(HasLiveClient))
        {
            StartGame(step);
            return;
        }

        request.Closing = true;
        _end = null;
        CloseForGame(step, request);
    }

    private void CloseForGame(SessionStep step, GameRequest request)
    {
        switch (CloseClients(step, request.Tried, request.HostId, request.GameId))
        {
            case Clearing.Failed:
                FailRequest(step, GameErrorCode.AppCloseFailed);
                break;
            case Clearing.Free:
                StartGame(step);
                break;
            default:
                break;
        }
    }

    // The client of before is gone: the target of the session changes, the hosts learn it and the client starts.
    private void StartGame(SessionStep step)
    {
        var request = _request!;
        if (MoonlightAbsent)
        {
            FailRequest(step, GameErrorCode.MoonlightMissing);
            return;
        }

        var computer = ComputerOf(request.HostId);
        if (computer is null || StartTitle(computer, request.GameId) is not { } title)
        {
            FailRequest(step, GameErrorCode.UnknownGame);
            return;
        }

        var session = _session!;
        _target = new SessionTarget(request.HostId, request.GameId, GameName(computer, request.GameId));
        SetSessionTarget(request.HostId, title);
        _noOrigin = false;
        _startTile = request.StartTile;

        computer.OwnGame = null;
        _gameEnded = false;
        _windowShown = false;
        _end = null;
        _lastOutcome = null;
        _failAfterClose = false;
        _startViewChanges = request.ViewChanges;

        var registry = new SetAppRegistry(NextCmdId()) { Entries = _entries };
        var start = new StartApp(NextCmdId(), session.AppId);
        session.ForegroundTransition = request.Transition;
        session.State = AppLifecycleState.Starting;
        StartElevatedRun(session);
        _pendingStarts.Add(start.CmdId, session.AppId);
        step.Commands.Add(registry);
        step.Commands.Add(start);
        step.Commands.Add(ScheduleStartTimeout(session.AppId));
        step.Results.Add(new GameResult(request.RequestId, GameAction.Launch, true, null, null));
        step.Changed = true;
        _request = null;
    }

    // The registry entry of the session names the computer and the game of its client.
    private void SetSessionTarget(string hostId, string title)
    {
        var uuid = hostId[MoonlightComputer.IdPrefix.Length..];
        _entries = [.. _entries.Select(entry => entry.Id == _session!.AppId && entry is MoonlightApp app ? app with { Host = uuid, App = title } : entry)];
    }

    // The client of before a restart of MediaStation is the session again (AD-30), with the window hidden as at every adoption. It has no origin.
    private OrchestratorResult OnAdoptSession(AppWindowAttached attached)
    {
        if (attached.Game is not { } game || ComputerOf(game.HostId) is not { } computer
            || (StartTitle(computer, game.GameId) ?? GameOf(computer, game.GameId)?.Title) is not { } title)
        {
            return OrchestratorResult.None;
        }

        var session = _session!;
        _target = new SessionTarget(game.HostId, game.GameId, GameName(computer, game.GameId));
        SetSessionTarget(game.HostId, title);
        _noOrigin = true;
        _startTile = null;
        _windowShown = false;
        _gameEnded = false;
        _end = null;
        var registry = new SetAppRegistry(NextCmdId()) { Entries = _entries };
        var adopted = OnAdopt(session, attached.Hwnd, attached.OtherHwnds, attached.RootPid, attached.Adopted);
        return CloseSecondClient(session, adopted with { Commands = [registry, .. adopted.Commands] });
    }

    // The games that the host can adopt: the ones of the computers that are not hidden, and the visible pinned games.
    private List<ProbeGame> GamesToAdopt()
    {
        static ProbeGame Probe(string hostId, int gameId, string title) => new(hostId, gameId, hostId[MoonlightComputer.IdPrefix.Length..], title);

        List<ProbeGame> games =
        [
            .. _computers
                .Where(computer => !IsHidden(computer.Known.HostId))
                .SelectMany(computer => computer.Known.Games
                    .Where(game => !string.IsNullOrWhiteSpace(game.Title))
                    .Select(game => Probe(computer.Known.HostId, game.Id, game.Title))),
        ];
        foreach (var pin in _preferences.PinnedGames.Where(pin => !IsHidden(pin.Id)))
        {
            if (ComputerOf(pin.HostId) is { } computer && !games.Exists(game => game.HostId == pin.HostId && game.GameId == pin.GameId)
                && StartTitle(computer, pin.GameId) is { } title)
            {
                games.Add(Probe(pin.HostId, pin.GameId, title));
            }
        }

        return games;
    }

    private void FailRequest(SessionStep step, GameErrorCode code)
    {
        var request = _request!;
        CancelRequestTimer(step, request);
        _request = null;
        if (code == GameErrorCode.MoonlightMissing)
        {
            ShowMoonlightMissing();
        }

        step.Results.Add(new GameResult(request.RequestId, GameAction.Launch, false, code, null));
        step.Changed = true;
    }

    // The line of the computer screen (E03-REQ-09).
    private void ShowMoonlightMissing() =>
        _openFailure = new ShellOpenFailure((_openFailure?.Seq ?? 0) + 1, OpenFailureReason.MoonlightMissing);

    private void CancelRequestTimer(SessionStep step, GameRequest request)
    {
        if (request.TimerId == 0)
        {
            return;
        }

        step.Commands.Add(new CancelTimer(NextCmdId(), request.TimerId));
        request.TimerId = 0;
    }

    // No answer within 2 s is "off" (EXPERIENCE: "does not answer"), and the late answer of this question no longer counts.
    private OrchestratorResult OnStartAnswerTimeout()
    {
        var request = _request!;
        request.TimerId = 0;
        if (ComputerOf(request.HostId) is { } computer && computer.AskCmdId == request.AskCmdId)
        {
            computer.AskCmdId = 0;
            computer.Checking = false;
            computer.Answered = false;
            computer.Game = RunningGame.Unknown;
        }

        var step = new SessionStep();
        OnStartAnswer(step, answered: false, RunningGame.Unknown);
        return step.ToResult(this);
    }

    // ----- The answers of the computer -----

    private OrchestratorResult OnComputerRead(MoonlightComputerRead read)
    {
        var accepted = ComputerOf(read.HostId) is { } computer && computer.AskCmdId == read.CmdId;
        var game = read.Answered ? read.Game : RunningGame.Unknown;
        var endedBefore = _gameEnded;
        if (accepted)
        {
            MarkGameEnded(read, game);
        }

        var result = OnMoonlightComputerRead(read);
        var step = new SessionStep { Changed = _gameEnded != endedBefore };
        if (_request is { Closing: false } request && request.AskCmdId == read.CmdId && request.HostId == read.HostId)
        {
            OnStartAnswer(step, read.Answered, game);
        }
        else if (_end is { } end && end.AskCmdId == read.CmdId && end.Target.HostId == read.HostId)
        {
            // A computer that left the list counts as no answer.
            Finish(step, end, read.Answered && accepted, game);
        }
        else if (_ending is { } ending && ending.AskCmdId == read.CmdId && ending.HostId == read.HostId)
        {
            FinishEnding(step, read.Answered && accepted, game);
        }

        return step.Merge(this, result);
    }

    // Only a certain answer of a question that started after the stream window showed changes the marker (AD-30).
    private void MarkGameEnded(MoonlightComputerRead read, RunningGame game)
    {
        if (!_windowShown
            || _target is not { } target
            || target.HostId != read.HostId
            || read.CmdId <= _windowShownCmdId
            || _session is not { State: AppLifecycleState.Foreground or AppLifecycleState.Background })
        {
            return;
        }

        _gameEnded = game.Kind switch
        {
            RunningGameKind.None or RunningGameKind.NoneOwn => true,
            RunningGameKind.Game => game.GameId != target.GameId,
            _ => _gameEnded,
        };
    }

    // MediaStation closed the client and the game runs on: an "unknown" computer still shows it (AD-29).
    private void RememberOwnGame(string nextHostId, int nextGameId)
    {
        if (_windowShown && !_gameEnded && _target is { } target && (target.HostId, target.GameId) != (nextHostId, nextGameId)
            && ComputerOf(target.HostId) is { } computer)
        {
            computer.OwnGame = target.GameId;
        }
    }

    // ----- The end of a session -----

    private OrchestratorResult OnStreamWindowLost(StreamWindowLost lost)
    {
        if (!IsSession(lost.AppId) || !HasLiveSession)
        {
            return OrchestratorResult.None;
        }

        var step = new SessionStep();
        if (EndingHere)
        {
            EndExpected(step, processAlive: true);
            return step.ToResult(this);
        }

        EndSession(step, windowShown: true, processAlive: true, exitCode: null);
        return step.ToResult(this);
    }

    private OrchestratorResult OnSessionExited(ProcessExited exited)
    {
        var session = _session!;
        var step = new SessionStep();
        switch (session.State)
        {
            case AppLifecycleState.Starting:
                EndSession(step, windowShown: false, processAlive: false, exited.ExitCode);
                break;
            case AppLifecycleState.Foreground or AppLifecycleState.Background when _end is null && EndingHere:
                EndExpected(step, processAlive: false);
                break;
            case AppLifecycleState.Foreground or AppLifecycleState.Background when _end is null:
                EndSession(step, _windowShown, processAlive: false, exited.ExitCode);
                break;
            case AppLifecycleState.Foreground or AppLifecycleState.Background:
                // The client ended while the computer is asked; the facts of the trigger stay. Its Qt window can have the foreground and the input.
                if (session.State == AppLifecycleState.Foreground)
                {
                    NextTransitionId();
                    ShowShellForSession(step);
                }

                session.Hwnd = null;
                if (ForgetRule(session) is { } forget)
                {
                    step.Commands.Add(forget);
                }

                session.State = AppLifecycleState.NotRunning;
                step.Changed = true;
                break;
            default:
                // A stop (also the one after a result) and a failed stop go the common way.
                return OnProcessExited(exited);
        }

        return step.ToResult(this);
    }

    // The start of the session failed, or ran out of the Starting deadline with a client that may still live.
    private OrchestratorResult OnSessionStartFailed(bool processAlive)
    {
        var step = new SessionStep();
        if (_session!.State == AppLifecycleState.Starting)
        {
            EndSession(step, windowShown: false, processAlive, exitCode: null);
        }

        return step.ToResult(this);
    }

    // The trigger of an end: the screen is MediaStation at once, then the computer is asked. A failed start does not wait for the answer.
    private void EndSession(SessionStep step, bool windowShown, bool processAlive, int? exitCode)
    {
        var session = _session!;
        var target = _target!;
        var foreground = session.State == AppLifecycleState.Foreground;
        var starting = session.State == AppLifecycleState.Starting;
        var waiting = starting && session.ForegroundTransition == _transitionId;
        if (starting)
        {
            DropPendingStarts(session.AppId);
            if (CancelStartTimeout(session.AppId) is { } cancel)
            {
                step.Commands.Add(cancel);
            }
        }

        if (foreground)
        {
            NextTransitionId();
            if (processAlive)
            {
                step.Commands.Add(new MuteProcessTree(NextCmdId(), session.RootPid));
            }

            ShowShellForSession(step);
        }

        session.Hwnd = null;
        session.LateWindowExpected = false;
        if (!processAlive && ForgetRule(session) is { } forget)
        {
            step.Commands.Add(forget);
        }

        session.State = processAlive ? AppLifecycleState.Background : AppLifecycleState.NotRunning;
        var end = new SessionEnd(target, windowShown, processAlive, exitCode, foreground || waiting, _transitionId, starting ? _startViewChanges : _viewChanges, NextCmdId());
        if (ComputerOf(target.HostId) is { } computer)
        {
            computer.AskCmdId = end.AskCmdId;
        }

        step.Commands.Add(new AskMoonlightComputers(end.AskCmdId, [target.HostId]));
        step.Changed = true;
        if (windowShown)
        {
            _end = end;
            step.Trace = new GameSessionTrace(session.State, target.HostId, target.GameId, null, exitCode);
        }
        else
        {
            Finish(step, end, answered: false, RunningGame.Unknown);
        }
    }

    private void Finish(SessionStep step, SessionEnd end, bool answered, RunningGame game)
    {
        var session = _session!;
        var target = end.Target;
        var facts = new SessionEndFacts(ByChoice: false, end.WindowShown, end.ProcessAlive, answered, game, target.GameId);
        var outcome = MoonlightSessionRules.Decide(facts)!.Value;
        _end = null;
        _lastOutcome = new LastOutcomeMemory(target.HostId, target.GameId, outcome);

        // The user who moved on stays where they are. A game of a pinned tile returns to that tile.
        if (end.ReturnToOrigin && _transitionId == end.Transition && _viewChanges == end.ViewChanges)
        {
            _focus = StartTileOf(target) is { } tile
                ? new FocusRequest(tile, ++_focusSeq)
                : new FocusRequest(target.HostId, ++_focusSeq, _noOrigin ? null : target.GameId);
        }

        var failed = outcome is SessionOutcome.Lost or SessionOutcome.StartFailed;
        _windowShown = false;
        var final = failed ? AppLifecycleState.Failed : AppLifecycleState.NotRunning;

        // A client that lives is closed after the result, also one whose window came to the foreground while the computer was asked. A failed start
        // closes also a client that may not have started.
        if (session.State is AppLifecycleState.Background or AppLifecycleState.Foreground || (!end.WindowShown && end.ProcessAlive))
        {
            if (session.State == AppLifecycleState.Foreground)
            {
                ShowShellForSession(step);
            }

            _failAfterClose = failed;
            CloseSession(step);
        }
        else
        {
            session.State = final;
        }

        step.Trace = new GameSessionTrace(final, target.HostId, target.GameId, outcome, end.ExitCode);
        step.Changed = true;
    }

    private void ShowShellForSession(SessionStep step)
    {
        step.Commands.Add(new ShowShell(NextCmdId()));
        step.Commands.Add(Route(InputMode.Shell, null, PointerPolicy.Blocked));
    }

    // StopApp of the session: the host closes the client with no `quit`. The same stop deadline and correlation as a close of an app.
    private void CloseSession(SessionStep step, bool disconnect = false)
    {
        var session = _session!;
        if (session.State == AppLifecycleState.Stopping)
        {
            return;
        }

        if (session.RootPid > 0)
        {
            step.Commands.Add(new UnmuteProcessTree(NextCmdId(), session.RootPid));
        }

        var stop = new StopApp(NextCmdId(), session.AppId, disconnect);
        session.LateWindowExpected = false;
        session.State = AppLifecycleState.Stopping;
        _pendingStops.Add(stop.CmdId, new PendingStop(session.AppId, Restart: false, TransitionId: 0));
        step.Commands.Add(stop);
        step.Commands.Add(ScheduleTimeout(_stopTimers, session.AppId, _stoppingTimeout));
        _windowShown = false;
        step.Changed = true;
    }

    // ----- Hide of a computer or a pinned game -----

    // A hide of a tile whose session client can run: the client is closed first, the write follows (AD-30: only a disconnect). The tile of a computer stands
    // for each game of it, the tile of a pinned game for its game. A start of them that still waits is cancelled, so no game starts without its tile.
    private OrchestratorResult? HideAfterSession(string changeId, string tileId)
    {
        if (_session is not { } session)
        {
            return null;
        }

        var pin = PinOf(tileId);
        bool Stands(string hostId, int gameId) => pin is null ? hostId == tileId : Is(pin, hostId, gameId);
        var requested = _request is { } request && Stands(request.HostId, request.GameId);

        var step = new SessionStep();
        if (_target is not { } target || !Stands(target.HostId, target.GameId) || (!SessionClientAlive && session.State != AppLifecycleState.Starting))
        {
            if (!requested)
            {
                return null;
            }

            FailRequest(step, GameErrorCode.Cancelled);
            step.Commands.Add(WriteTile(changeId, tileId, hidden: true));
            return step.ToResult(this);
        }

        if (session.State == AppLifecycleState.Starting || AnotherAppIsActive(session))
        {
            return Answer(changeId, SettingErrorCode.AppCloseFailed, SessionName());
        }

        if (requested)
        {
            FailRequest(step, GameErrorCode.Cancelled);
        }

        // The hide of the other tile of this client (its computer or its game) waits already: it keeps its place, and this one is written at once.
        if (_hideAfterSession is { } earlier && earlier.TileId != tileId)
        {
            step.Commands.Add(WriteTile(changeId, tileId, hidden: true));
            return step.ToResult(this);
        }

        RememberOwnGame(string.Empty, 0);
        _end = null;
        CloseSession(step);
        _hideAfterSession = (changeId, tileId);
        return step.ToResult(this);
    }

    private string SessionName() => _target is { } target ? NameOf(ComputerOf(target.HostId), target.GameId) ?? target.Name ?? _session!.Title : _session!.Title;

    // ----- After each step -----

    // What the step left: the shown window, a request that a newer decision cancels or that waited for the client, the hide of a computer and the state
    // after a close.
    private OrchestratorResult SettleGame(OrchestratorResult result)
    {
        if (_session is not { } session)
        {
            return result;
        }

        var step = new SessionStep();
        if (!_windowShown && _end is null && session is { State: AppLifecycleState.Foreground or AppLifecycleState.Background, Hwnd: not null } && _target is { } shown)
        {
            _windowShown = true;
            _windowShownCmdId = _cmdId;
            step.Trace = new GameSessionTrace(session.State, shown.HostId, shown.GameId, null, null);
            step.Changed = true;
        }

        if (_failAfterClose && session.State is AppLifecycleState.NotRunning or AppLifecycleState.Failed)
        {
            _failAfterClose = false;
            if (session.State == AppLifecycleState.NotRunning)
            {
                session.State = AppLifecycleState.Failed;
                step.Changed = true;
            }
        }

        // Before the request: the answer of "Disconnect" says how its own client ended, not how the next one starts.
        SettleDisconnect(step, session);

        if (_hideAfterSession is { } hide && session.State != AppLifecycleState.Stopping)
        {
            _hideAfterSession = null;
            if (session is { State: AppLifecycleState.Failed, StopFailed: true })
            {
                step.SettingResults.Add(Failure(hide.ChangeId, SettingErrorCode.AppCloseFailed, SessionName()));
            }
            else
            {
                step.Commands.Add(WriteTile(hide.ChangeId, hide.TileId, hidden: true));
            }
        }

        if (_request is { } request)
        {
            if (request.Transition != _transitionId)
            {
                FailRequest(step, GameErrorCode.Cancelled);
            }
            else if (request.Closing)
            {
                CloseForGame(step, request);
            }
        }

        return step.IsEmpty ? result : step.Merge(this, result);
    }

    // ----- What the Shell and the log see -----

    private StartingGame? StartingGameMessage() =>
        _request is { } request
            ? new StartingGame(request.HostId, request.GameId)
            : _session?.State == AppLifecycleState.Starting && _target is { } target
                ? new StartingGame(target.HostId, target.GameId)
                : null;

    // The session is in the message while the client lives after its window showed. While its end is evaluated, there is nothing to return to.
    private GameSessionInfo? SessionMessage() =>
        _session is { State: AppLifecycleState.Foreground or AppLifecycleState.Background } session && _windowShown && _end is null && _target is { } target
            ? new GameSessionInfo(
                target.HostId,
                target.GameId,
                NameOf(ComputerOf(target.HostId), target.GameId) ?? target.Name,
                session.State == AppLifecycleState.Background,
                _gameEnded)
            : null;

    private LastGameOutcome? LastOutcomeMessage() =>
        _lastOutcome is { } last
            ? new LastGameOutcome(last.HostId, last.GameId, last.Outcome, OtherGameName(last))
            : null;

    // Another game after a failed start (UX-47): only the last answer of the computer says it, and only with a known name.
    private string? OtherGameName(LastOutcomeMemory last) =>
        last.Outcome == SessionOutcome.StartFailed
        && ComputerOf(last.HostId) is { Checking: false, Answered: true, Game: { Kind: RunningGameKind.Game, GameId: { } running } } computer
        && running != last.GameId
            ? GameName(computer, running)
            : null;

    // The tile of a computer whose session is in the background.
    private ComputerSession? BackgroundSessionOf(string hostId) =>
        _session is { State: AppLifecycleState.Background } && _windowShown && _end is null && _target is { } target && target.HostId == hostId
            ? new ComputerSession(NameOf(ComputerOf(hostId), target.GameId) ?? target.Name, _gameEnded)
            : null;

    private sealed record SessionTarget(string HostId, int GameId, string? Name)
    {
        // A title is in no log and in no ToString() (AD-29).
        public override string ToString() => $"SessionTarget {{ HostId = {HostId}, GameId = {GameId} }}";
    }

    private sealed record LastOutcomeMemory(string HostId, int GameId, SessionOutcome Outcome);

    private sealed class GameRequest(string requestId, string hostId, int gameId, long transition, long askCmdId, long timerId, long viewChanges, bool replaceRunning, int? confirmedEnd)
    {
        /// <summary>The user chose to end another running game before the start.</summary>
        public bool ReplaceRunning { get; } = replaceRunning;

        /// <summary>The running game that the dialog named and the user confirmed to end, or <c>null</c>.</summary>
        public int? ConfirmedEnd { get; } = confirmedEnd;

        /// <summary>The tile of the pinned game that asked, or <c>null</c>.</summary>
        public string? StartTile { get; init; }

        /// <summary>The request waits for the end of the running game.</summary>
        public bool Replacing { get; set; }

        public long ViewChanges { get; } = viewChanges;

        public string RequestId { get; } = requestId;

        public string HostId { get; } = hostId;

        public int GameId { get; } = gameId;

        public long Transition { get; } = transition;

        public long AskCmdId { get; } = askCmdId;

        /// <summary>The deadline of the answer, or 0 after it was cancelled or ran out.</summary>
        public long TimerId { get; set; } = timerId;

        /// <summary>The answer let the game start, and the client of before has to end first.</summary>
        public bool Closing { get; set; }

        /// <summary>The entries whose client the start waited for.</summary>
        public HashSet<string> Tried { get; } = new(StringComparer.Ordinal);
    }

    // The facts of the trigger of an end; the state of the computer comes with the answer to AskCmdId.
    private sealed record SessionEnd(
        SessionTarget Target,
        bool WindowShown,
        bool ProcessAlive,
        int? ExitCode,
        bool ReturnToOrigin,
        long Transition,
        long ViewChanges,
        long AskCmdId);

    // The parts of the result of a step of the session.
    private sealed class SessionStep
    {
        public List<Command> Commands { get; } = [];

        public List<GameResult> Results { get; } = [];

        public List<SettingResult> SettingResults { get; } = [];

        public GameSessionTrace? Trace { get; set; }

        public GameEndTrace? EndTrace { get; set; }

        /// <summary>The snapshot or the message can differ: the step gives a new snapshot.</summary>
        public bool Changed { get; set; }

        public bool IsEmpty => Commands.Count == 0 && Results.Count == 0 && SettingResults.Count == 0 && Trace is null && EndTrace is null && !Changed;

        public OrchestratorResult ToResult(Orchestrator orchestrator) => Merge(orchestrator, OrchestratorResult.None);

        public OrchestratorResult Merge(Orchestrator orchestrator, OrchestratorResult result) =>
            result with
            {
                Commands = [.. result.Commands, .. Commands],
                Snapshot = Changed ? orchestrator.Snapshot() : result.Snapshot,
                GameResults = [.. result.GameResults, .. Results],
                SettingResults = [.. result.SettingResults, .. SettingResults],
                GameSession = Trace ?? result.GameSession,
                GameEnd = EndTrace ?? result.GameEnd,
            };
    }
}
