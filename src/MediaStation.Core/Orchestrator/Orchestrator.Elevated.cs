using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

// A program that runs as administrator (AD-26, UX-22). Home does not work over it, so the page of its tile warns. The fact of the host waits in the state
// until it can go to preferences.json: after the first readiness, only when it differs from the file, and with no answer to the Shell.
public sealed partial class Orchestrator
{
    // cmdId → tile and run of a write of `elevated` that is not answered yet. It has no changeId: the Shell asked for nothing.
    private readonly Dictionary<long, (string AppId, int Run)> _elevatedWrites = [];

    // Whether ReadinessReported came: before it nothing is written (AD-24).
    private bool _ready;

    // Called with every StartApp: the window that comes is of the program that the tile has now.
    private static void StartElevatedRun(AppState app)
    {
        app.ElevatedRun++;
        app.IgnoresElevated = false;
    }

    // Called only where the Orchestrator takes the window of the fact.
    private static void TakeElevated(AppState app, AppWindowAttached attached)
    {
        if (app.Type == AppType.Native && !app.IgnoresElevated && attached.Elevated is { } elevated)
        {
            app.PendingElevated = elevated;
        }
    }

    // The write of the new program removed the fact of the old one. A window of the old program can live on and must not set it again (AD-26).
    private void ForgetElevatedOfOldProgram(string appId)
    {
        if (_appsById.TryGetValue(appId, out var app))
        {
            app.PendingElevated = null;
            app.IgnoresElevated = app.State is not (AppLifecycleState.NotRunning or AppLifecycleState.Unavailable);
        }
    }

    // The old value stays until the next run: no sentence on the screen and no second try (AD-26). The answer can come when the next run is there
    // already, because a locked file fails only after some tries; the fact of that run stays.
    private OrchestratorResult? OnElevatedWriteFailed(CommandFailed failed)
    {
        if (!_elevatedWrites.Remove(failed.CmdId, out var write))
        {
            return null;
        }

        if (_appsById.TryGetValue(write.AppId, out var app) && app.ElevatedRun == write.Run)
        {
            app.PendingElevated = null;
            app.IgnoresElevated = true;
        }

        return OrchestratorResult.None;
    }

    private bool IsElevatedProgram(AppState app) => app.Type == AppType.Native && _preferences.IsElevated(app.AppId);

    /// <summary>
    /// Runs after each step: the waiting <c>elevated</c> facts go to the file. A fact waits while a write of the fact or of the program of its tile runs,
    /// because the value on disk is not yet known, and while the tile is being removed.
    /// </summary>
    private OrchestratorResult SettleElevated(OrchestratorResult result)
    {
        List<Command>? writes = null;
        foreach (var app in _apps)
        {
            // Many paths set these states, so the end of a run is read here.
            if (app.State is AppLifecycleState.NotRunning or AppLifecycleState.Unavailable)
            {
                app.IgnoresElevated = false;
            }

            if (app.PendingElevated is not { } elevated
                || !_ready
                || _configErrors.Count > 0
                || IsRemoving(app.AppId)
                || _elevatedWrites.Values.Any(write => write.AppId == app.AppId)
                || _settingWrites.Values.Any(write => write.Change is ProgramPreference program && program.AppId == app.AppId))
            {
                continue;
            }

            app.PendingElevated = null;
            if (elevated == _preferences.IsElevated(app.AppId))
            {
                continue;
            }

            // DW-590: while no write succeeded, each change takes the start values with it.
            var write = new ApplyPreferenceChange(NextCmdId(), new TileElevatedPreference(app.AppId, elevated), _initialPreferences?.Preferences);
            _elevatedWrites.Add(write.CmdId, (app.AppId, app.ElevatedRun));
            (writes ??= []).Add(write);
        }

        return writes is null ? result : result with { Commands = [.. result.Commands, .. writes] };
    }
}
