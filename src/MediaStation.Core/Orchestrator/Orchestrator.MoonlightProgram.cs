using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Orchestrator;

/// <summary>The Moonlight program changed (<c>moonlightProgram</c> in the log). Never a path.</summary>
public sealed record MoonlightProgramChange(MoonlightProgramState State, string? Version, MoonlightProgramSource? Source);

public sealed partial record OrchestratorResult
{
    /// <summary>The state, the version or the source of the Moonlight program changed in this step, or <c>null</c>.</summary>
    public MoonlightProgramChange? MoonlightProgram { get; init; }
}

// The Moonlight program of this device (AD-29): its state, the missing program, the choice of the user, the start of the window that failed, "Refresh the
// list" and the website of Moonlight. The port searches and reads; Core holds the state and the time.
public sealed partial class Orchestrator
{
    private readonly bool _moonlightProgram;

    // The internal entry that opens the website of Moonlight (AD-26). It is in the registry and in no list of tiles.
    private readonly AppState? _link;

    // The last answer of a search; null while the state is unknown.
    private MoonlightProgramRead? _program;

    // Moonlight was found in this run or before (AD-29, "Brak Moonlight").
    private bool _moonlightSeen;

    // The cmdId of the search that runs, or 0; a request during it asks for one more.
    private long _programCmdId;
    private bool _programReadAgain;

    // The choice of the user in the last search, and the program that the port gives to the hosts.
    private string? _chosenSent;
    private string? _inUse;

    private MoonlightProgramChange? _loggedProgram;

    // cmdId of a read of a picked program → the change; cmdId of its write → the program it becomes.
    private readonly Dictionary<long, (string ChangeId, string Exe)> _inspections = [];
    private readonly Dictionary<long, MoonlightProgramRead> _pickWrites = [];

    // What the last step left, to see a change of it.
    private AppLifecycleState? _wholeAppState;
    private bool _wholeAppTileOmitted;
    private bool _computersMissing;

    private ShellOpenFailure? _openFailure;

    // "Refresh the list" runs, and it asks for a round to all computers.
    private bool _refreshing;
    private bool _roundForced;

    private bool MoonlightAbsent => _program?.State == MoonlightProgramState.Missing;

    private bool MoonlightOutdated => _program?.State == MoonlightProgramState.Outdated;

    private bool MoonlightWasHere => _moonlightSeen || _preferences.MoonlightProgram is not null || _computers.Count > 0;

    // Moonlight was never here: the built-in tile of the whole application does not show. An entry of apps.json that a person wrote stays, and so does the
    // tile of a window that runs: without it the user cannot go back to the window or close it.
    private bool IsOmitted(AppState app) =>
        app.MoonlightAppMode && MoonlightAbsent && !MoonlightWasHere && !HasMoonlightClient(app) && (_builtInRegistry || app.AppId == _internalMoonlightId);

    // The entries of Moonlight follow the program: Unavailable while it is missing, and back with it. A running window stays.
    private bool ApplyMoonlightAbsence()
    {
        var changed = false;
        foreach (var app in _apps)
        {
            if (app.Type != AppType.Moonlight)
            {
                continue;
            }

            if (MoonlightAbsent
                && (app.State == AppLifecycleState.NotRunning
                    || (app.State == AppLifecycleState.Failed && app.RootPid <= 0 && !app.LateWindowExpected && !app.StopFailed)))
            {
                app.State = AppLifecycleState.Unavailable;
                app.UnavailableReason = UnavailableReason.MoonlightMissing;
                changed = true;

                // The failed start had its cause: the program is gone. The same failure, so the same number.
                if (app.MoonlightAppMode && _openFailure is { } failure)
                {
                    _openFailure = failure with { Reason = OpenFailureReason.MoonlightMissing };
                }
            }
            else if (!MoonlightAbsent && app is { State: AppLifecycleState.Unavailable, UnavailableReason: UnavailableReason.MoonlightMissing })
            {
                app.State = AppLifecycleState.NotRunning;
                changed = true;
            }
        }

        var omitted = _apps.Exists(IsOmitted);
        var computersMissing = MoonlightAbsent && _computers.Count > 0;
        changed |= omitted != _wholeAppTileOmitted || computersMissing != _computersMissing;
        _wholeAppTileOmitted = omitted;
        _computersMissing = computersMissing;
        return changed;
    }

    private void ReadProgram(List<Command> commands)
    {
        if (_programCmdId != 0)
        {
            _programReadAgain = true;
            return;
        }

        _programCmdId = NextCmdId();
        _chosenSent = _preferences.MoonlightProgram;
        commands.Add(new FindMoonlightProgram(_programCmdId) { Chosen = _chosenSent });
    }

    private void TakeProgram(MoonlightProgramRead read, List<Command> commands)
    {
        var returned = MoonlightAbsent && read.State != MoonlightProgramState.Missing;
        _program = read;
        _moonlightSeen |= read.State != MoonlightProgramState.Missing;
        if (read.Exe != _inUse)
        {
            _inUse = read.Exe;
            commands.Add(new UseMoonlightProgram(NextCmdId()) { Exe = read.Exe });
        }

        // The store was not read while Moonlight was missing.
        if (returned && _moonlightCatalog)
        {
            ReadStore(commands);
        }
    }

    private OrchestratorResult OnMoonlightProgramRead(MoonlightProgramRead read)
    {
        if (_programCmdId == 0 || read.CmdId != _programCmdId)
        {
            return OrchestratorResult.None;
        }

        _programCmdId = 0;
        var commands = new List<Command>();
        if (_programReadAgain)
        {
            _programReadAgain = false;
            ReadProgram(commands);
        }

        TakeProgram(read, commands);
        return new OrchestratorResult(commands, null);
    }

    // The part of the last step of every message that comes before the rounds (see PlanMoonlight). Returns whether tiles changed.
    private bool PlanMoonlightProgram(List<Command> commands, OrchestratorResult result, IOrchestratorMessage message)
    {
        if (!_moonlightProgram)
        {
            return false;
        }

        if (_apps.Find(app => app.MoonlightAppMode) is { } whole && _wholeAppState is { } before)
        {
            // The window did not open (E03-REQ-09).
            if (before is AppLifecycleState.Starting or AppLifecycleState.Stopping && whole.State == AppLifecycleState.Failed)
            {
                _openFailure = new ShellOpenFailure((_openFailure?.Seq ?? 0) + 1, OpenFailureReason.Failed);
            }

            // Back from the window, which stays in the background: the user may have added a computer.
            if (before == AppLifecycleState.Foreground && whole.State == AppLifecycleState.Background && _moonlightCatalog && !MoonlightAbsent)
            {
                ReadStore(commands);
            }
        }

        if (message is CommandFailed failed)
        {
            _pickWrites.Remove(failed.CmdId);
        }

        // The written choice holds from now on, before the search confirms it.
        if (message is PreferencesChanged written
            && _pickWrites.Remove(written.CmdId, out var picked)
            && MoonlightProgramRules.SamePath(picked.Exe, _preferences.MoonlightProgram))
        {
            TakeProgram(picked, commands);
        }

        var newChoice = message is PreferencesChanged && _preferences.MoonlightProgram != _chosenSent;
        if (newChoice)
        {
            // A search with the old choice says nothing any more.
            _programCmdId = 0;
            _programReadAgain = false;
        }

        if (newChoice
            || message is OrchestratorStarted or CommandFailed { ErrorCode: ErrorCode.ClientNotFound }
            || result.Commands.Any(command => command is CheckAvailability))
        {
            ReadProgram(commands);
        }

        return ApplyMoonlightAbsence();
    }

    // The part after the rounds: the end of "Refresh the list" and the state that the next step compares with.
    private void CloseMoonlightStep()
    {
        if (_refreshing && _programCmdId == 0 && _storeReadCmdId == 0 && !_computers.Exists(computer => computer.Checking && computer.AskCmdId != 0))
        {
            _refreshing = false;
        }

        _wholeAppState = _apps.Find(app => app.MoonlightAppMode)?.State;
    }

    private MoonlightProgramChange? TakeProgramChange()
    {
        if (_program is not { } program)
        {
            return null;
        }

        var change = new MoonlightProgramChange(program.State, program.Version, program.Source);
        return change == _loggedProgram ? null : _loggedProgram = change;
    }

    // "Refresh the list" of the Moonlight section: the program, the store and all computers, at once (E03-REQ-23).
    private OrchestratorResult OnRefreshList()
    {
        if (!_moonlightProgram || _screenOff || _view is not { View: ShellView.MoonlightSection } || _apps.Exists(app => app.State == AppLifecycleState.Foreground))
        {
            return Ignored(nameof(RefreshHosts), "-", "the Moonlight section is not drawn");
        }

        if (_refreshing)
        {
            return Ignored(nameof(RefreshHosts), "-", "a refresh runs");
        }

        _refreshing = true;
        _roundForced = true;
        var commands = new List<Command>();
        ReadProgram(commands);
        if (_moonlightCatalog && !MoonlightAbsent)
        {
            ReadStore(commands);
        }

        return new OrchestratorResult(commands, null);
    }

    private OrchestratorResult OnSetMoonlightProgram(string changeId, SetMoonlightProgram change)
    {
        if (ProgramOf(change.ProgramKey) is not { } program)
        {
            return Answer(changeId, SettingErrorCode.UnknownProgram);
        }

        // A program of the Store has no .exe to start.
        var exe = program.Aumid is null && program.Exe is { } path ? MoonlightProgramRules.Normalize(path) : null;
        if (!MoonlightProgramRules.IsProgramPath(exe))
        {
            return Answer(changeId, SettingErrorCode.NotMoonlight);
        }

        var pending = _inspections.Count > 0 || _settingWrites.Values.Any(write => write.Change is MoonlightProgramPreference);
        if (!pending && MoonlightProgramRules.SamePath(exe, _program?.Exe))
        {
            return Answer(changeId, null);
        }

        var cmdId = NextCmdId();
        _inspections.Add(cmdId, (changeId, exe!));
        return new OrchestratorResult([new InspectMoonlightProgram(cmdId) { Exe = exe! }], null);
    }

    private OrchestratorResult OnMoonlightProgramInspected(MoonlightProgramInspected inspected)
    {
        if (!_inspections.Remove(inspected.CmdId, out var picked))
        {
            return OrchestratorResult.None;
        }

        if (!inspected.IsMoonlight)
        {
            return Answer(picked.ChangeId, SettingErrorCode.NotMoonlight);
        }

        var write = Write(picked.ChangeId, new MoonlightProgramPreference(picked.Exe));
        _pickWrites.Add(
            write.CmdId,
            new MoonlightProgramRead(0, MoonlightProgramRules.StateOf(inspected.Version), inspected.Version, MoonlightProgramSource.Choice) { Exe = picked.Exe });
        return new OrchestratorResult([write], null);
    }

    // "Open the Moonlight website" (AD-26): the internal entry with its own profile.
    private OrchestratorResult OnOpenLink(OpenLink open)
    {
        if (_link is not { } app)
        {
            return Ignored(nameof(OpenLink), "-", "no entry of the website");
        }

        return app.State switch
        {
            AppLifecycleState.Failed => OnStop(app.AppId, restart: true),
            AppLifecycleState.Unavailable => Ignored(nameof(OpenLink), app.AppId, "the browser is missing"),
            _ => Launch(app, nameof(OpenLink)),
        };
    }

    // "Open Moonlight" with no start to make: the screen says why, as after a failed start.
    private OrchestratorResult OnOpenUnavailableMoonlight(AppState app)
    {
        var missing = app.UnavailableReason == UnavailableReason.MoonlightMissing;
        _openFailure = new ShellOpenFailure((_openFailure?.Seq ?? 0) + 1, missing ? OpenFailureReason.MoonlightMissing : OpenFailureReason.Failed);
        return Ignored(nameof(OpenMoonlight), app.AppId, missing ? "Moonlight is missing" : "the application is unavailable");
    }

    // The row of the list of programs that is the current Moonlight: an entry without arguments first (AD-29).
    private string? MoonlightProgramKey(IReadOnlyList<ShellProgram> rows)
    {
        if (_program?.Exe is not { } exe)
        {
            return null;
        }

        var matches = rows
            .Select(row => ProgramOf(row.ProgramKey)!)
            .Where(program => program.Aumid is null && MoonlightProgramRules.SamePath(program.Exe, exe))
            .ToList();
        return (matches.FirstOrDefault(program => program.Args.Count == 0) ?? matches.FirstOrDefault())?.ProgramKey;
    }
}
