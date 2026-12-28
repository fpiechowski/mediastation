using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Orchestrator;

/// <summary>
/// When the Orchestrator asks the computers of Moonlight for their state (AD-29): a round to all of them each 20 seconds while the Shell draws them (the
/// <c>Game</c> tab or the screen of a computer), no application is in <c>Foreground</c> and the screen is on.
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

// The computers that Moonlight knows (AD-29). This file holds their list, the one read condition and the round timer, the read of the store, the read of
// the games of the computer on the screen and the `moonlight` message. The catalog port only reads the store and one computer; no address comes here.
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

    // The computers of the last round when it asked only those of the pinned games, else null.
    private string[]? _roundPins;

    private MoonlightStoreError? _storeErrorToLog;

    // The last `moonlight` message; none before the first computer.
    private ShellMoonlight? _moonlight;

    // With every computer tile and pinned game hidden, the Game tab shows none of them, so nothing asks the network (AD-29). The screen of a computer shows its
    // computer.
    private bool ComputersShow =>
        !_screenOff
        && !MoonlightAbsent
        && _view switch
        {
            { View: ShellView.Home, Tab: AppCategory.Game } => _computers.Exists(computer => !IsHidden(computer.Known.HostId)) || PinnedComputers().Count > 0,
            { View: ShellView.Computer } => ViewedComputer is not null,
            // The section lists every computer, the hidden ones too.
            { View: ShellView.MoonlightSection } => _computers.Count > 0,
            _ => false,
        }
        && !_apps.Exists(app => app.State == AppLifecycleState.Foreground);

    // The computer of the screen that the Shell draws, or null for every other view.
    private Computer? ViewedComputer =>
        _view is { View: ShellView.Computer, HostId: { } hostId } ? _computers.Find(computer => computer.Known.HostId == hostId) : null;

    /// <summary>Whether the user hid the tile, or it is the internal tile without a choice.</summary>
    private bool IsChosenHidden(Preferences preferences, string appId) => preferences.IsHidden(appId, byDefault: appId == _internalMoonlightId);

    /// <summary>Whether the tile is off the home screen: hidden, and not shown because the store cannot be read.</summary>
    private bool IsHidden(string appId) => !_revealed.Contains(appId) && IsChosenHidden(_preferences, appId);

    private bool IsComputer(string appId) => _computers.Exists(computer => computer.Known.HostId == appId);

    // The screen of a computer that was not drawn before reads its games (AD-29, "Gry przy otwarciu ekranu komputera").
    private OrchestratorResult OnViewChanged(ViewChanged view)
    {
        var before = ViewedComputer;
        _view = view;
        _viewChanges++;
        if (ViewedComputer is { } computer && !ReferenceEquals(computer, before))
        {
            computer.GamesDue = true;
        }

        return OrchestratorResult.None;
    }

    // "Check again" and "Try again" of the screen of a computer: only this computer, at once, and the next round keeps its time (AD-29). A failed or denied
    // list is read again. A question that runs gets no second one.
    private OrchestratorResult OnRefreshHosts(RefreshHosts refresh)
    {
        if (refresh.HostId is not { } hostId)
        {
            return OnRefreshList();
        }

        if (!ComputersShow || ViewedComputer is not { } computer || computer.Known.HostId != hostId)
        {
            return Ignored(nameof(RefreshHosts), hostId, "the screen of this computer is not drawn");
        }

        if (computer.ListState is ComputerListState.Failed or ComputerListState.ListDenied)
        {
            computer.GamesDue = true;
        }

        var before = computer.Project();
        computer.Checking = true;
        var commands = new List<Command>();
        if (computer.AskCmdId == 0)
        {
            computer.AskCmdId = NextCmdId();
            commands.Add(new AskMoonlightComputers(computer.AskCmdId, [computer.Known.HostId]));
        }

        return new OrchestratorResult(commands, computer.Project() == before ? null : Snapshot());
    }

    private OrchestratorResult OnMoonlightGamesRead(MoonlightGamesRead read)
    {
        // A late answer of a computer that left, or of an older read, changes nothing.
        var computer = _computers.Find(candidate => candidate.Known.HostId == read.HostId);
        if (computer is null || computer.GamesCmdId == 0 || computer.GamesCmdId != read.CmdId)
        {
            return OrchestratorResult.None;
        }

        var before = computer.Project();
        computer.GamesCmdId = 0;
        var status = read.Status;
        if (status == MoonlightGamesStatus.Ok)
        {
            var (games, denied) = MoonlightGameList.Accept(read.Games);
            if (denied)
            {
                status = MoonlightGamesStatus.Denied;
            }
            else
            {
                computer.Known = computer.Known with { Games = games };
            }
        }

        computer.LastGamesRead = status;
        return computer.Project() == before ? OrchestratorResult.None : new OrchestratorResult([], Snapshot());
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
        if (MoonlightAbsent)
        {
            // Without Moonlight the store says nothing; the computers of before stay.
            _storeReadAgain = false;
            return OrchestratorResult.None;
        }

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

        // A certain answer says what runs, so the memory of an own game is not needed any more (AD-29).
        if (computer.Game.Kind != RunningGameKind.Unknown)
        {
            computer.OwnGame = null;
        }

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
            || (app.State == AppLifecycleState.Failed && (app.RootPid > 0 || app.StopFailed)));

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

        // Before the rounds: a missing Moonlight stops them, and its return reads the store.
        var programChanged = PlanMoonlightProgram(commands, result, message);
        changed |= programChanged;
        if (_moonlightCatalog)
        {
            if (clientsBefore.Exists(HasEnded) && !MoonlightAbsent)
            {
                ReadStore(commands);
            }

            changed |= PlanRound(commands, message);
        }

        changed |= PinnedTilesChanged();

        var states = TakeComputerStateChanges();
        if (_moonlightCatalog && !MoonlightAbsent && !MoonlightOutdated)
        {
            PlanGames(commands, states);
        }

        CloseMoonlightStep();
        var moonlight = TakeMoonlight();
        var program = TakeProgramChange();
        var storeError = _storeErrorToLog;
        _storeErrorToLog = null;
        if (commands.Count == 0 && !changed && states.Count == 0 && storeError is null && moonlight is null && program is null)
        {
            return result;
        }

        return result with
        {
            Commands = commands.Count == 0 ? result.Commands : [.. result.Commands, .. commands],
            Snapshot = changed ? Snapshot() : result.Snapshot,
            Settings = programChanged ? SettingsState() : result.Settings,
            Moonlight = moonlight,
            ComputerStateChanges = states,
            MoonlightStoreUnreadable = storeError,
            MoonlightProgram = program,
        };
    }

    // The read of the games of the computer on the screen (AD-29): it waits for the read condition, a paired computer whose last answer did not miss and
    // the end of a read that runs. So "Check again" does not read a computer that is off before it answers. A computer that answers again after "off" or
    // "unpaired" is read again.
    private void PlanGames(List<Command> commands, IReadOnlyList<ComputerStateChange> states)
    {
        if (ViewedComputer is not { } computer)
        {
            return;
        }

        if (states.Any(change => change.AppId == computer.Known.HostId
            && change.From is ComputerState.Off or ComputerState.Unpaired
            && change.To == ComputerState.On))
        {
            computer.GamesDue = true;
        }

        if (!computer.GamesDue || computer.GamesCmdId != 0 || !ComputersShow || !computer.Known.Paired || computer.Answered == false)
        {
            return;
        }

        computer.GamesDue = false;
        computer.GamesCmdId = NextCmdId();
        commands.Add(new ReadMoonlightGames(computer.GamesCmdId, computer.Known.HostId));
    }

    // The `moonlight` message when its content changed. Without the search for Moonlight, nothing before the first computer.
    private ShellMoonlight? TakeMoonlight()
    {
        if (!_moonlightProgram && _moonlight is null && _computers.Count == 0)
        {
            return null;
        }

        var appId = _apps.Find(app => app.MoonlightAppMode)?.AppId;
        var computers = _computers
            .Select(computer => new ShellComputer(computer.Known.HostId, computer.Known.Name, computer.Project().State, computer.ListState, GamesOf(computer), RunningOf(computer)))
            .ToArray();
        var program = _program is { } found ? new ShellMoonlightProgram(found.State, found.Version) : null;
        var next = new ShellMoonlight(
            (_moonlight?.Rev ?? 0) + 1, appId, _link?.AppId, computers, _refreshing, program, _openFailure,
            StartingGameMessage(), SessionMessage(), LastOutcomeMessage(), EndingGameMessage());
        if (_moonlight is { } last && last.Computers.SequenceEqual(computers) && next with { Rev = last.Rev, Computers = last.Computers } == last)
        {
            return null;
        }

        return _moonlight = next;
    }

    // The running game of the screen of a computer: the game it gives, or the own game while it says nothing certain (AD-29).
    private static RunningGameInfo? RunningOf(Computer computer) =>
        computer.Project().State != ComputerState.On ? null
        : computer.Game.Kind == RunningGameKind.Game ? new RunningGameInfo(computer.Game.GameId!.Value, NameOf(computer, computer.Game.GameId.Value))
        : computer.Game.Kind == RunningGameKind.Unknown && computer.OwnGame is { } own ? new RunningGameInfo(own, null)
        : null;

    // Returns whether a tile changed (it now says that it is checked).
    private bool PlanRound(List<Command> commands, IOrchestratorMessage message)
    {
        var forced = _roundForced;
        _roundForced = false;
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

        // The Game tab with no visible computer asks only the computers of its visible pinned games (AD-29). A computer that joins the set starts a round.
        var pinsOnly = _view is { View: ShellView.Home } && !_computers.Exists(computer => !IsHidden(computer.Known.HostId));
        var targets = pinsOnly ? PinnedComputers() : _computers;
        var widened = _roundPins is { } last && targets.Exists(computer => !last.Contains(computer.Known.HostId));
        _roundPins = pinsOnly ? [.. targets.Select(computer => computer.Known.HostId)] : null;
        var elapsed = _roundStartedAt is { } started ? _time.GetElapsedTime(started) : MoonlightPolicy.Interval;
        var full = forced || widened || (shownNow && elapsed >= MoonlightPolicy.Interval) || (timer && elapsed >= MoonlightPolicy.Interval - MoonlightPolicy.TimerSlack);

        // A round after a break says "Sprawdzam…"; the rounds that follow keep the last state. A computer with no answer yet is asked at once.
        var checking = !full || shownNow || forced;
        var before = _computers.Select(computer => computer.Project()).ToArray();
        var asked = new List<Computer>();
        foreach (var computer in targets)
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

    // One list of tiles for the home screen, the settings and the order: the entries of the registry, the computers and the pinned games (AD-29).
    private IReadOnlyList<Tile> Tiles() =>
    [
        .. TileLayout.Arrange(
            _apps.Where(app => app != _link && app != _session && !IsOmitted(app)).Select(app => new Tile(app.AppId, app.Category, app, null)).ToList(),
            _computers.Select(computer => computer.Known).ToList(),
            known => new Tile(known.HostId, AppCategory.Game, null, _computers.Find(computer => computer.Known.HostId == known.HostId)),
            tile => tile.App is { MoonlightAppMode: true },
            _builtInRegistry),

        // An entry of the registry keeps its id.
        .. _preferences.PinnedGames.Where(pin => !_appsById.ContainsKey(pin.Id)).Select(pin => new Tile(pin.Id, AppCategory.Game, null, null, pin)),
    ];

    private AppSnapshot TileSnapshot(Tile tile)
    {
        if (tile.App is { } app)
        {
            return new AppSnapshot(app.AppId, app.Category, app.State, TitleOf(app), app.Icon, app.Type, app.ContentTitle, app.UnavailableReason, null);
        }

        if (tile.Pin is { } pin)
        {
            return PinnedSnapshot(pin);
        }

        // A session in the background shows on the tile of its computer (AD-30).
        var session = BackgroundSessionOf(tile.AppId);
        var state = session is not null ? AppLifecycleState.Background
            : MoonlightAbsent ? AppLifecycleState.Unavailable
            : AppLifecycleState.NotRunning;
        return new AppSnapshot(
            tile.AppId, tile.Category, state, tile.Computer!.Known.Name, null,
            AppType.Moonlight, null, state == AppLifecycleState.Unavailable ? UnavailableReason.MoonlightMissing : null,
            tile.Computer.Project() with { Session = session });
    }

    private sealed record Tile(string AppId, AppCategory Category, AppState? App, Computer? Computer, PinnedGame? Pin = null);

    private sealed class Computer(MoonlightComputer known)
    {
        public MoonlightComputer Known { get; set; } = known;

        /// <summary>Whether the last question got an answer, or <c>null</c> before the first one.</summary>
        public bool? Answered { get; set; }

        public RunningGame Game { get; set; } = RunningGame.Unknown;

        /// <summary>The game of a client that MediaStation closed, until a certain answer or the next start on this computer (AD-29).</summary>
        public int? OwnGame { get; set; }

        public bool Checking { get; set; }

        /// <summary>The <c>cmdId</c> of the question that runs, or 0.</summary>
        public long AskCmdId { get; set; }

        public ComputerState? Logged { get; set; }

        /// <summary>The screen of the computer waits for a read of its games.</summary>
        public bool GamesDue { get; set; }

        /// <summary>The <c>cmdId</c> of the read of the games that runs, or 0.</summary>
        public long GamesCmdId { get; set; }

        /// <summary>How the last read of the games ended, or <c>null</c> before the first one.</summary>
        public MoonlightGamesStatus? LastGamesRead { get; set; }

        public ComputerListState ListState => GamesCmdId != 0
            ? ComputerListState.Reading
            : LastGamesRead switch
            {
                null => ComputerListState.None,
                MoonlightGamesStatus.Ok => ComputerListState.Ready,
                MoonlightGamesStatus.Denied => ComputerListState.ListDenied,
                // A build without a reader: the known games are the list.
                MoonlightGamesStatus.NoReader when Known.Games.Count > 0 => ComputerListState.Ready,
                _ => ComputerListState.Failed,
            };

        // The games of the screen: without the hidden ones and the false entry, with cleaned titles. Made again only after a new list.
        private IReadOnlyList<MoonlightGame>? _shownOf;
        private IReadOnlyList<ShellGame> _shown = [];

        public IReadOnlyList<ShellGame> ShownGames()
        {
            if (!ReferenceEquals(_shownOf, Known.Games))
            {
                _shownOf = Known.Games;
                _shown = MoonlightGameList.Accept(Known.Games).Games
                    .Where(game => !game.Hidden)
                    .Select(game => new ShellGame(game.Id, MoonlightGameList.CleanTitle(game.Title), game.Cover is { } file ? new ImageRef(ImageHost.Images, file) : null))
                    .ToArray();
            }

            return _shown;
        }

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

            // A hidden game can run too, so its title comes from the whole list; a title with no visible character is no title. An own game of a computer
            // that gives no certain answer shows without a name ("W grze").
            var game = state != ComputerState.On ? null
                : Game.Kind == RunningGameKind.Game ? new ComputerGame(NameOf(this, Game.GameId!.Value))
                : Game.Kind == RunningGameKind.Unknown && OwnGame is not null ? new ComputerGame(null)
                : null;
            return new ComputerSnapshot(state, game);
        }
    }
}
