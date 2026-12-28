using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Orchestrator;

// The pinned games (AD-24, AD-29, AD-30): the pin and the unpin, the state of the tile, its row of the settings and the disconnect after an unpin. A tile of a
// pinned game is no process: its state comes from the session and the catalog. Titles go to the Shell only, never to a log.
public sealed partial class Orchestrator
{
    private readonly Func<string> _newGameId;

    // The tiles of the pinned games in the last snapshot: the last part of a step publishes again when they differ.
    private AppSnapshot[] _publishedPins = [];

    // The pinned game that was unpinned while an end ran on its computer: a failed end disconnects its client then.
    private PinnedGame? _unpinnedInEnd;

    private PinnedGame? PinOf(string appId) => _preferences.PinnedGames.FirstOrDefault(pin => pin.Id == appId);

    private PinnedGame? PinOf(string hostId, int gameId) => _preferences.PinnedGames.FirstOrDefault(pin => Is(pin, hostId, gameId));

    private static bool Is(PinnedGame pin, string hostId, int gameId) => pin.HostId == hostId && pin.GameId == gameId;

    // The computers of the visible pinned games: a round asks them also with every computer tile hidden (AD-29).
    private List<Computer> PinnedComputers() =>
        [.. _computers.Where(computer => _preferences.PinnedGames.Any(pin => pin.HostId == computer.Known.HostId && !IsHidden(pin.Id)))];

    // The title that `stream` takes: the one of the list, or the one of the pin when the list does not have the game (E03-REQ-18).
    private string? StartTitle(Computer computer, int gameId) =>
        StartableGame(computer, gameId)?.Title ?? PinOf(computer.Known.HostId, gameId)?.Title;

    // The name of a game in the messages: the one of the list, or the one of the pin.
    private string? GameName(Computer computer, int gameId) =>
        NameOf(computer, gameId) ?? (PinOf(computer.Known.HostId, gameId) is { } pin ? PinnedGameTile.NameOf(pin) : null);

    private string TitleOf(PinnedGame pin) => _preferences.TitleOf(pin.Id, PinnedGameTile.NameOf(pin));

    // The tile that started the session, or null: an unpinned or hidden tile is no place to return to.
    private string? StartTileOf(SessionTarget target) =>
        _startTile is { } appId && PinOf(appId) is { } pin && Is(pin, target.HostId, target.GameId) && !IsHidden(appId) ? appId : null;

    // The tile of the home screen for the session: the one that started it, else its computer. A hidden computer gives the visible tile of the game (AD-26).
    private string ReturnTileOf(SessionTarget target) =>
        StartTileOf(target)
        ?? (IsHidden(target.HostId) && PinOf(target.HostId, target.GameId) is { } pin && !IsHidden(pin.Id) ? pin.Id : target.HostId);

    // ----- The pin and the unpin -----

    // One write gives the tile at the end of the Game tab; it appears only with PreferencesChanged. A game that is pinned gives its tile (E03-REQ-17).
    private OrchestratorResult OnPinGame(string changeId, PinGame change)
    {
        if (PinOf(change.HostId, change.GameId) is { } pinned)
        {
            return OrchestratorResult.None with
            {
                SettingResults = [new SettingResult(changeId, true, null, new Dictionary<string, string> { ["appId"] = pinned.Id })],
            };
        }

        // The write of this game is on its way: the new request takes its place, with no second write.
        foreach (var (cmdId, write) in _settingWrites)
        {
            if (write.Change is PinnedGamePreference running && Is(running.Game, change.HostId, change.GameId))
            {
                _settingWrites[cmdId] = write with { ChangeId = changeId };
                return OrchestratorResult.None;
            }
        }

        // The file takes only a positive id.
        if (change.GameId <= 0 || ComputerOf(change.HostId) is not { } computer || StartableGame(computer, change.GameId) is not { } game)
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        string id;
        do
        {
            id = _newGameId();
        }
        while (_appsById.ContainsKey(id)
            || PinOf(id) is not null
            || _settingWrites.Values.Any(write => write.Change is PinnedGamePreference other && other.Game.Id == id));

        var pin = new PinnedGame(id, change.HostId, change.GameId, game.Title);
        return new OrchestratorResult([Write(changeId, new PinnedGamePreference(pin, [.. TabIds(_preferences, AppCategory.Game)]))], null);
    }

    // The unpin never ends the game. A second request takes the place of the first, and it replaces a hide that waits for the client.
    private OrchestratorResult OnUnpinGame(string changeId, UnpinGame change)
    {
        if (PinOf(change.AppId) is null)
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        foreach (var (cmdId, write) in _settingWrites)
        {
            if (write.Change is TileRemovedPreference removed && removed.AppId == change.AppId)
            {
                _settingWrites[cmdId] = write with { ChangeId = changeId };
                return OrchestratorResult.None;
            }
        }

        if (_hideAfterSession?.TileId == change.AppId)
        {
            _hideAfterSession = null;
        }

        return new OrchestratorResult([Write(changeId, new TileRemovedPreference(change.AppId, WithProfile: false))], null);
    }

    // The tile of an unpinned game left: its client in the background closes with no `quit` (AD-30). An end on its computer that runs closes it by
    // itself, and `SettleUnpinnedInEnd` closes it when that end fails.
    private void DisconnectUnpinned(SessionStep step, PinnedGame pin)
    {
        if (_session is not { State: AppLifecycleState.Background }
            || !_windowShown
            || _end is not null
            || _target is not { } target
            || !Is(pin, target.HostId, target.GameId))
        {
            return;
        }

        if (_ending?.HostId == pin.HostId)
        {
            _unpinnedInEnd = pin;
            return;
        }

        RememberOwnGame(string.Empty, 0);
        CloseSession(step);
    }

    // The end of a game is over. A client that it did not close goes now, unless the user pinned the game again.
    private void SettleUnpinnedInEnd(SessionStep step, bool ended)
    {
        var pin = _unpinnedInEnd;
        _unpinnedInEnd = null;
        if (!ended && pin is not null && PinOf(pin.HostId, pin.GameId) is null)
        {
            DisconnectUnpinned(step, pin);
        }
    }

    // ----- The tile -----

    private AppSnapshot PinnedSnapshot(PinnedGame pin)
    {
        var computer = ComputerOf(pin.HostId);
        var (state, reason) = PinnedState(pin, computer);
        var running = computer is not null && RunningOf(computer)?.GameId == pin.GameId;
        var game = new PinnedGameSnapshot(
            pin.HostId, pin.GameId, computer?.Project().State ?? ComputerState.Checking, running, state == AppLifecycleState.Background && _gameEnded);
        var otherGame = _lastOutcome is { } last && Is(pin, last.HostId, last.GameId) ? OtherGameName(last) : null;
        return PinnedGameTile.Snapshot(pin, _preferences, computer?.Known, state, reason, game, otherGame);
    }

    // The first row that fits wins (the plan of ticket 3.9, from EXPERIENCE "Zakładka Game").
    private (AppLifecycleState State, UnavailableReason? Reason) PinnedState(PinnedGame pin, Computer? computer)
    {
        if (computer is null && !MoonlightAbsent)
        {
            return (AppLifecycleState.Unavailable, UnavailableReason.HostMissing);
        }

        var session = _target is { } target && Is(pin, target.HostId, target.GameId) ? _session : null;
        if ((_request is { } request && Is(pin, request.HostId, request.GameId)) || session?.State == AppLifecycleState.Starting)
        {
            return (AppLifecycleState.Starting, null);
        }

        if (session?.State == AppLifecycleState.Foreground)
        {
            return (AppLifecycleState.Foreground, null);
        }

        if (session?.State == AppLifecycleState.Background && _windowShown && _end is null)
        {
            return (AppLifecycleState.Background, null);
        }

        if (MoonlightAbsent)
        {
            return (AppLifecycleState.Unavailable, UnavailableReason.MoonlightMissing);
        }

        var outcome = _lastOutcome is { } last && Is(pin, last.HostId, last.GameId) ? last.Outcome : (SessionOutcome?)null;

        // A client that closes after a result of its own is not the choice of the user: the tile shows the result at once.
        if ((_ending is { } ending && ending.HostId == pin.HostId && ending.GameId == pin.GameId)
            || (session?.State == AppLifecycleState.Stopping && outcome is null))
        {
            return (AppLifecycleState.Stopping, null);
        }

        return (outcome is SessionOutcome.StartFailed or SessionOutcome.Lost ? AppLifecycleState.Failed : AppLifecycleState.NotRunning, null);
    }

    // The visible tiles of the pinned games, in the order of the snapshot.
    private AppSnapshot[] PinnedSnapshots() =>
        _preferences.PinnedGames.Count == 0
            ? []
            : [.. Ordered(_preferences).Where(tile => tile.Pin is not null && !IsHidden(tile.AppId)).Select(TileSnapshot)];

    // A tile of a pinned game can change without a change of a computer tile (its cover, its running game, its session).
    private bool PinnedTilesChanged() =>
        (_preferences.PinnedGames.Count > 0 || _publishedPins.Length > 0) && !PinnedSnapshots().SequenceEqual(_publishedPins);

    // The games of the screen of a computer with the tile of each pinned one.
    private IReadOnlyList<ShellGame> GamesOf(Computer computer)
    {
        var shown = computer.ShownGames();
        var pins = _preferences.PinnedGames.Where(pin => pin.HostId == computer.Known.HostId).ToList();
        return pins.Count == 0
            ? shown
            : [.. shown.Select(game => pins.Find(pin => pin.GameId == game.GameId) is { } pin ? game with { PinnedAppId = pin.Id } : game)];
    }
}
