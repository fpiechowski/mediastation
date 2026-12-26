using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Orchestrator;

/// <summary>
/// When the Orchestrator asks the computers of Moonlight for their state (AD-29): a round to all of them each 20 seconds while the Shell draws them, no
/// application is in <c>Foreground</c> and the screen is on.
/// </summary>
public static class MoonlightPolicy
{
    /// <summary>The time between the starts of two rounds.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(20);

    /// <summary>The fixed timer id, negative like <see cref="AvailabilityPolicy.TimerId"/>: the rounds do not shift the numbering of the other timers.</summary>
    public const long TimerId = -4;

    /// <summary>The owner of the deadline in <see cref="ScheduleTimer"/>.</summary>
    public const string TimerOwner = "moonlightRound";

    // A timer can fire a little before its time: such a round starts, and an earlier one waits again.
    internal static readonly TimeSpan TimerSlack = TimeSpan.FromSeconds(1);
}

/// <summary>The settled state of a computer changed (<c>computerStateChanged</c> in the log); <see cref="From"/> is <c>null</c> for its first answer.</summary>
public sealed record ComputerStateChange(string AppId, ComputerState? From, ComputerState To);

// The computers that Moonlight knows (AD-29). This file holds their list, the one read condition and the round timer, and the read of the store. The
// catalog port only reads the store and asks one computer; no address comes here.
public sealed partial class Orchestrator
{
    private readonly bool _moonlightCatalog;
    private readonly bool _builtInRegistry;

    // The tile of the whole application that apps.json does not have: hidden until the user shows it or the store cannot be read (AD-25).
    private readonly string? _internalMoonlightId;

    private List<Computer> _computers = [];

    // The tiles of the whole application that show although the user hid them, because the store cannot be read (INV-4).
    private readonly HashSet<string> _revealed = new(StringComparer.Ordinal);
    private bool _storeUnreadable;

    // The `cmdId` of the store read that runs, or 0. A client that ends during it asks for one more read.
    private long _storeReadCmdId;
    private bool _storeReadAgain;

    // What the Shell draws, from the last ViewChanged, and whether the screen is off. Without a message the screen is on.
    private ViewChanged? _view;
    private bool _screenOff;

    // The read condition after the last step, the round timer that is set, and the timestamp of the start of the last round.
    private bool _computersShown;
    private bool _roundTimerSet;
    private long? _roundStartedAt;

    private MoonlightStoreError? _storeErrorToLog;

    // With every computer tile hidden, no view shows a computer, so nothing asks the network (AD-29).
    private bool ComputersShow =>
        _computers.Exists(computer => !IsHidden(computer.Known.HostId))
        && !_screenOff
        && _view is { View: ShellView.Home, Tab: AppCategory.Game }
        && !_apps.Exists(app => app.State == AppLifecycleState.Foreground);

    /// <summary>Whether the user hid the tile, or it is the internal tile without a choice.</summary>
    private bool IsChosenHidden(Preferences preferences, string appId) => preferences.IsHidden(appId, byDefault: appId == _internalMoonlightId);

    /// <summary>Whether the tile is off the home screen: hidden, and not shown because the store cannot be read.</summary>
    private bool IsHidden(string appId) => !_revealed.Contains(appId) && IsChosenHidden(_preferences, appId);

    private bool IsComputer(string appId) => _computers.Exists(computer => computer.Known.HostId == appId);

    private OrchestratorResult OnViewChanged(ViewChanged view)
    {
        _view = view;
        return OrchestratorResult.None;
    }

    private OrchestratorResult OnDisplayStateChanged(DisplayStateChanged display)
    {
        _screenOff = !display.On;
        return OrchestratorResult.None;
    }

    private OrchestratorResult OnMoonlightStoreRead(MoonlightStoreRead read)
    {
        if (!_moonlightCatalog || read.CmdId != _storeReadCmdId)
        {
            return OrchestratorResult.None;
        }

        _storeReadCmdId = 0;
        var commands = new List<Command>();
        if (_storeReadAgain)
        {
            _storeReadAgain = false;
            ReadStore(commands);
        }

        var unreadableBefore = ComputersUnreadable;
        var listChanged = false;
        var snapshotChanged = false;
        switch (read.Status)
        {
            case MoonlightStoreStatus.Unreadable:
                _storeUnreadable = true;
                _storeErrorToLog = read.Error ?? MoonlightStoreError.ReadFailed;
                foreach (var app in _apps.Where(app => app.MoonlightAppMode))
                {
                    if (_revealed.Add(app.AppId))
                    {
                        snapshotChanged |= IsChosenHidden(_preferences, app.AppId);
                    }
                }

                break;
            case MoonlightStoreStatus.Ok:
                _storeUnreadable = false;
                listChanged = Reconcile(read.Computers);
                break;
            default:
                // A build without a reader of the store knows no computers; it is no error.
                _storeUnreadable = false;
                break;
        }

        snapshotChanged |= listChanged || unreadableBefore != ComputersUnreadable;
        return new OrchestratorResult(commands, snapshotChanged ? Snapshot() : null) { Settings = listChanged ? SettingsState() : null };
    }

    // The computers of the store: a known one keeps its place and its state, a new one goes to the end, and a missing one leaves. Its `tiles` entry stays.
    private bool Reconcile(IReadOnlyList<MoonlightComputer> read)
    {
        var byId = new Dictionary<string, MoonlightComputer>(StringComparer.Ordinal);
        var order = new List<string>(read.Count);
        foreach (var computer in read)
        {
            // An entry of the registry keeps its id.
            if (!_appsById.ContainsKey(computer.HostId) && byId.TryAdd(computer.HostId, computer))
            {
                order.Add(computer.HostId);
            }
        }

        var next = new List<Computer>(order.Count);
        var changed = false;
        foreach (var computer in _computers)
        {
            if (byId.Remove(computer.Known.HostId, out var known))
            {
                changed |= !known.Equals(computer.Known);
                computer.Known = known;
                next.Add(computer);
            }
            else
            {
                changed = true;
            }
        }

        foreach (var hostId in order)
        {
            if (byId.TryGetValue(hostId, out var added))
            {
                changed = true;
                next.Add(new Computer(added));
            }
        }

        _computers = next;
        return changed;
    }

    private OrchestratorResult OnMoonlightComputerRead(MoonlightComputerRead read)
    {
        // A late answer of a computer that left, or of an older question, changes nothing.
        var computer = _computers.Find(candidate => candidate.Known.HostId == read.HostId);
        if (computer is null || computer.AskCmdId != read.CmdId)
        {
            return OrchestratorResult.None;
        }

        var before = computer.Project();
        computer.AskCmdId = 0;
        computer.Checking = false;
        computer.Answered = read.Answered;
        computer.Game = read.Answered ? read.Game : RunningGame.Unknown;
        return computer.Project() == before ? OrchestratorResult.None : new OrchestratorResult([], Snapshot());
    }

    private bool ComputersUnreadable => _storeUnreadable && _computers.Count == 0;

    private void ReadStore(List<Command> commands)
    {
        if (_storeReadCmdId != 0)
        {
            _storeReadAgain = true;
            return;
        }

        _storeReadCmdId = NextCmdId();
        commands.Add(new ReadMoonlightStore(_storeReadCmdId));
    }

    // A client of Moonlight that may have changed the store: its start, its window, its stop, or a process that stays after a failure.
    private static bool HasMoonlightClient(AppState app) =>
        app.Type == AppType.Moonlight
        && (app.State is AppLifecycleState.Starting or AppLifecycleState.Foreground or AppLifecycleState.Background or AppLifecycleState.Stopping
            || (app.State == AppLifecycleState.Failed && app.RootPid > 0));

    private List<(string AppId, bool Stopping)> MoonlightClients() =>
        _moonlightCatalog ? _apps.Where(HasMoonlightClient).Select(app => (app.AppId, app.State == AppLifecycleState.Stopping)).ToList() : [];

    // A restart goes from Stopping to Starting in one step: the old client ended, although the app has a client again.
    private bool HasEnded((string AppId, bool Stopping) client) =>
        !_appsById.TryGetValue(client.AppId, out var app)
        || !HasMoonlightClient(app)
        || (client.Stopping && app.State == AppLifecycleState.Starting);

    /// <summary>
    /// The last part of every step: the end of a revealed tile, the read of the store after the end of a client, the rounds and the log entries of the
    /// computer states. It runs after the step, so it sees the states of the apps of the whole step.
    /// </summary>
    private OrchestratorResult PlanMoonlight(OrchestratorResult result, IOrchestratorMessage message, List<(string AppId, bool Stopping)> clientsBefore)
    {
        if (_configErrors.Count > 0)
        {
            return result;
        }

        var commands = new List<Command>();
        var changed = false;

        // Readable again: a revealed tile goes away only after the end of its application.
        if (!_storeUnreadable && _revealed.Count > 0)
        {
            foreach (var appId in _revealed.ToArray())
            {
                if (!_appsById.TryGetValue(appId, out var app) || app.State is AppLifecycleState.NotRunning or AppLifecycleState.Unavailable)
                {
                    _revealed.Remove(appId);
                    changed |= IsChosenHidden(_preferences, appId);
                }
            }
        }

        // A tile that was hidden at the start got no probe (AD-25).
        foreach (var appId in _revealed)
        {
            if (_notProbed.Remove(appId))
            {
                commands.Add(new ProbeExisting(NextCmdId(), appId));
            }
        }

        if (_moonlightCatalog)
        {
            if (clientsBefore.Exists(HasEnded))
            {
                ReadStore(commands);
            }

            changed |= PlanRound(commands, message);
        }

        var states = TakeComputerStateChanges();
        var storeError = _storeErrorToLog;
        _storeErrorToLog = null;
        if (commands.Count == 0 && !changed && states.Count == 0 && storeError is null)
        {
            return result;
        }

        return result with
        {
            Commands = commands.Count == 0 ? result.Commands : [.. result.Commands, .. commands],
            Snapshot = changed ? Snapshot() : result.Snapshot,
            ComputerStateChanges = states,
            MoonlightStoreUnreadable = storeError,
        };
    }

    // Returns whether a tile changed (it now says that it is checked).
    private bool PlanRound(List<Command> commands, IOrchestratorMessage message)
    {
        var timer = message is TimerElapsed { TimerId: MoonlightPolicy.TimerId };
        if (timer)
        {
            _roundTimerSet = false;
        }

        if (!ComputersShow)
        {
            _computersShown = false;
            if (_roundTimerSet)
            {
                _roundTimerSet = false;
                commands.Add(new CancelTimer(0, MoonlightPolicy.TimerId));
            }

            return false;
        }

        var shownNow = !_computersShown;
        _computersShown = true;
        var elapsed = _roundStartedAt is { } started ? _time.GetElapsedTime(started) : MoonlightPolicy.Interval;
        var full = (shownNow && elapsed >= MoonlightPolicy.Interval) || (timer && elapsed >= MoonlightPolicy.Interval - MoonlightPolicy.TimerSlack);

        // A round after a break says "Sprawdzam…"; the rounds that follow keep the last state. A computer with no answer yet is asked at once.
        var checking = !full || shownNow;
        var before = _computers.Select(computer => computer.Project()).ToArray();
        var asked = new List<Computer>();
        foreach (var computer in _computers)
        {
            if (!full && computer.Answered is not null)
            {
                continue;
            }

            computer.Checking |= checking;
            if (computer.AskCmdId == 0)
            {
                asked.Add(computer);
            }
        }

        if (asked.Count > 0)
        {
            var cmdId = NextCmdId();
            asked.ForEach(computer => computer.AskCmdId = cmdId);
            commands.Add(new AskMoonlightComputers(cmdId, asked.Select(computer => computer.Known.HostId).ToArray()));
        }

        if (full)
        {
            _roundStartedAt = _time.GetTimestamp();
            elapsed = TimeSpan.Zero;
        }

        if (full || !_roundTimerSet)
        {
            // The same id replaces the deadline of the round before.
            _roundTimerSet = true;
            commands.Add(new ScheduleTimer(0, MoonlightPolicy.TimerId, MoonlightPolicy.TimerOwner, _time.GetUtcNow() + (MoonlightPolicy.Interval - elapsed)));
        }

        return !before.SequenceEqual(_computers.Select(computer => computer.Project()));
    }

    private IReadOnlyList<ComputerStateChange> TakeComputerStateChanges()
    {
        List<ComputerStateChange>? changes = null;
        foreach (var computer in _computers)
        {
            if (computer.Settled is { } state && state != computer.Logged)
            {
                (changes ??= []).Add(new ComputerStateChange(computer.Known.HostId, computer.Logged, state));
                computer.Logged = state;
            }
        }

        return changes is null ? [] : changes;
    }

    // One list of tiles for the home screen, the settings and the order: the entries of the registry and the computers (AD-29).
    private IReadOnlyList<Tile> Tiles() =>
        TileLayout.Arrange(
            _apps.Select(app => new Tile(app.AppId, app.Category, app, null)).ToList(),
            _computers.Select(computer => computer.Known).ToList(),
            known => new Tile(known.HostId, AppCategory.Game, null, _computers.Find(computer => computer.Known.HostId == known.HostId)),
            tile => tile.App is { MoonlightAppMode: true },
            _builtInRegistry);

    private AppSnapshot TileSnapshot(Tile tile) =>
        tile.App is { } app
            ? new AppSnapshot(app.AppId, app.Category, app.State, TitleOf(app), app.Icon, app.Type, app.ContentTitle, app.UnavailableReason, null)
            : new AppSnapshot(
                tile.AppId, tile.Category, AppLifecycleState.NotRunning, tile.Computer!.Known.Name, null, AppType.Moonlight, null, null, tile.Computer.Project());

    private sealed record Tile(string AppId, AppCategory Category, AppState? App, Computer? Computer);

    private sealed class Computer(MoonlightComputer known)
    {
        public MoonlightComputer Known { get; set; } = known;

        /// <summary>Whether the last question got an answer, or <c>null</c> before the first one.</summary>
        public bool? Answered { get; set; }

        public RunningGame Game { get; set; } = RunningGame.Unknown;

        public bool Checking { get; set; }

        /// <summary>The <c>cmdId</c> of the question that runs, or 0.</summary>
        public long AskCmdId { get; set; }

        public ComputerState? Logged { get; set; }

        // A computer that does not answer is off, paired or not.
        public ComputerState? Settled => Answered switch
        {
            null => null,
            false => ComputerState.Off,
            _ => Known.Paired ? ComputerState.On : ComputerState.Unpaired,
        };

        public ComputerSnapshot Project()
        {
            if (Checking || Settled is not { } state)
            {
                return new ComputerSnapshot(ComputerState.Checking, null);
            }

            var game = state == ComputerState.On && Game.Kind == RunningGameKind.Game
                ? new ComputerGame(Known.Games.FirstOrDefault(candidate => candidate.Id == Game.GameId)?.Title)
                : null;
            return new ComputerSnapshot(state, game);
        }
    }
}
