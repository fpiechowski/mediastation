using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

// The settings screens (AD-26) and the change of a tile without a restart (AD-25). A hidden or removed tile leaves the snapshot, and a new order
// reaches it, only after the write is on disk; a running application is closed before it is hidden or removed, on the same path as CloseApp.
public sealed partial class Orchestrator
{
    private readonly string? _windowsLanguage;
    private long _settingsRev;

    // appId → a hide or a removal that waits for the end of the stop.
    private readonly Dictionary<string, CloseWait> _closeWaits = [];

    // cmdId → the write of a setting that runs.
    private readonly Dictionary<long, SettingWrite> _settingWrites = [];

    // The entries that were hidden at the start: they got no probe, and get one when they are shown (AD-25).
    private readonly HashSet<string> _notProbed = [];

    private OrchestratorResult OnChangeSetting(ChangeSetting request)
    {
        if (_configErrors.Count > 0)
        {
            return Answer(request.ChangeId, SettingErrorCode.PreferencesWriteFailed);
        }

        return request.Change switch
        {
            SetTileHidden tile => OnSetTileHidden(request.ChangeId, tile),
            SetTileOrder order => OnSetTileOrder(request.ChangeId, order),
            SetLanguageChoice language => OnSetLanguageChoice(request.ChangeId, language),
            SetStartWithWindows start => OnSetStartWithWindows(request.ChangeId, start),
            AddWebsite website => OnAddWebsite(request.ChangeId, website),
            SetWebsiteUrl website => OnSetWebsiteUrl(request.ChangeId, website),
            SetTileCategory tile => OnSetTileCategory(request.ChangeId, tile),
            RemoveTile tile => OnRemoveTile(request.ChangeId, tile),
            AddProgram program => OnAddProgram(request.ChangeId, program),
            SetProgram program => OnSetProgram(request.ChangeId, program),
            SetMoonlightProgram program => OnSetMoonlightProgram(request.ChangeId, program),
            ResetRemote => OnResetRemote(request.ChangeId),
            PinGame game => OnPinGame(request.ChangeId, game),
            UnpinGame game => OnUnpinGame(request.ChangeId, game),
            _ => OrchestratorResult.None,
        };
    }

    private OrchestratorResult OnSetTileHidden(string changeId, SetTileHidden change)
    {
        // A computer and a pinned game have no process, so their value goes to the disk at once.
        _appsById.TryGetValue(change.AppId, out var app);
        var appId = change.AppId;
        if ((app is null && !IsComputer(appId) && PinOf(appId) is null) || (app is not null && (app == _link || app == _session)) || IsRemoving(appId))
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        if (!change.Hidden)
        {
            // A show cancels the hide that waits; the close itself goes on.
            _closeWaits.Remove(appId);
            if (_hideAfterSession?.TileId == appId)
            {
                _hideAfterSession = null;
            }
        }
        else if (_hideAfterSession?.TileId == appId)
        {
            _hideAfterSession = (changeId, appId);
            return OrchestratorResult.None;
        }
        else if (_closeWaits.ContainsKey(appId))
        {
            _closeWaits[appId] = new CloseWait(changeId, CloseGoal.Hide);
            return OrchestratorResult.None;
        }

        // The same value is on its way to the disk: the new request takes its place, with no second write.
        var last = LastTileWrite(appId);
        if (last is { } running && running.Hidden == change.Hidden)
        {
            _settingWrites[running.CmdId] = _settingWrites[running.CmdId] with { ChangeId = changeId };
            return OrchestratorResult.None;
        }

        if (change.Hidden == (last?.Hidden ?? IsChosenHidden(_preferences, appId)))
        {
            return Answer(changeId, null);
        }

        // The game of a computer or of a pinned game is only disconnected: its client ends, then the write goes (AD-30).
        if (change.Hidden && app is null && HideAfterSession(changeId, appId) is { } afterSession)
        {
            return afterSession;
        }

        return change.Hidden && app is not null
            ? AfterClose(changeId, app, CloseGoal.Hide)
            : new OrchestratorResult([WriteTile(changeId, appId, change.Hidden)], null);
    }

    // A removal is an own tile only. The removal replaces a hide that waits, and a second request takes the place of the first: one stop and one write.
    private OrchestratorResult OnRemoveTile(string changeId, RemoveTile change)
    {
        if (!_appsById.TryGetValue(change.AppId, out var app) || !IsOwn(app))
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        if (_closeWaits.ContainsKey(app.AppId))
        {
            _closeWaits[app.AppId] = new CloseWait(changeId, CloseGoal.Remove);
            return OrchestratorResult.None;
        }

        foreach (var (cmdId, write) in _settingWrites)
        {
            if (write.Change is TileRemovedPreference removed && removed.AppId == app.AppId)
            {
                _settingWrites[cmdId] = write with { ChangeId = changeId };
                return OrchestratorResult.None;
            }
        }

        return AfterClose(changeId, app, CloseGoal.Remove);
    }

    // While a write of the tab of this tile runs, the value on disk is not yet known, so the request writes (as the order of a tab).
    private OrchestratorResult OnSetTileCategory(string changeId, SetTileCategory change)
    {
        if (!_appsById.TryGetValue(change.AppId, out var app) || !IsOwn(app) || IsRemoving(app.AppId))
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        var writing = _settingWrites.Values.Any(write => write.Change is TileCategoryPreference tile && tile.AppId == app.AppId);
        if (!writing && change.Category == app.Category)
        {
            return Answer(changeId, null);
        }

        var order = TabIds(_preferences, change.Category).Where(appId => appId != app.AppId).ToArray();
        return new OrchestratorResult([Write(changeId, new TileCategoryPreference(app.AppId, change.Category, order))], null);
    }

    // One switch for a hide and a removal: the write goes at once with no process, or after the confirmed end of the stop.
    private OrchestratorResult AfterClose(string changeId, AppState app, CloseGoal goal)
    {
        switch (app.State)
        {
            case AppLifecycleState.NotRunning or AppLifecycleState.Unavailable:
                return new OrchestratorResult([WriteClosed(changeId, app, goal)], null);
            case AppLifecycleState.Background or AppLifecycleState.Failed when !AnotherAppIsActive(app):
                _closeWaits.Add(app.AppId, new CloseWait(changeId, goal));
                return OnStop(app.AppId, restart: false);
            case AppLifecycleState.Stopping when FindPendingStop(app.AppId) is { } cmdId && !_pendingStops[cmdId].Restart:
                _closeWaits.Add(app.AppId, new CloseWait(changeId, goal));
                return OrchestratorResult.None;
            default:
                return Answer(changeId, SettingErrorCode.AppCloseFailed, TitleOf(app));
        }
    }

    // Own tiles come only from ownApps (AD-26). A native entry of apps.json is no own tile.
    private static bool IsOwn(AppState app) => app.Own;

    // A removal of the tile waits for its stop or is on its way to the disk: no other change and no start of it is taken then.
    private bool IsRemoving(string appId) =>
        (_closeWaits.TryGetValue(appId, out var wait) && wait.Goal == CloseGoal.Remove)
        || _settingWrites.Values.Any(write => write.Change is TileRemovedPreference removed && removed.AppId == appId);

    // The list must be the whole tab, hidden tiles too, each once: a list from before a change of the registry does not lose a tile.
    private OrchestratorResult OnSetTileOrder(string changeId, SetTileOrder change)
    {
        var current = TabIds(_preferences, change.Category).ToArray();
        var missing = current.ToHashSet(StringComparer.Ordinal);
        if (change.AppIds.Count != current.Length || !change.AppIds.All(missing.Remove))
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        // While a write of this tab runs, the value on disk is not yet known, so the request writes; the store has one queue and the last wins.
        var writing = _settingWrites.Values.Any(write => write.Change is TileOrderPreference order && order.Category == change.Category);
        return !writing && change.AppIds.SequenceEqual(current, StringComparer.Ordinal)
            ? Answer(changeId, null)
            : new OrchestratorResult([Write(changeId, new TileOrderPreference(change.Category, [.. change.AppIds]))], null);
    }

    // While a write of the language runs, the value on disk is not yet known, so the request writes (as the order of a tab).
    private OrchestratorResult OnSetLanguageChoice(string changeId, SetLanguageChoice change)
    {
        var writing = _settingWrites.Values.Any(write => write.Change is LanguagePreference);
        return !writing && change.Language == _preferences.Language
            ? Answer(changeId, null)
            : new OrchestratorResult([Write(changeId, new LanguagePreference(change.Language))], null);
    }

    // One write gives the tile; it appears only with PreferencesChanged. A service with a tile of its own is no refusal (AD-31).
    private OrchestratorResult OnAddWebsite(string changeId, AddWebsite change)
    {
        if (WebsiteAddress.Accept(change.Url) is not { } url)
        {
            return Answer(changeId, SettingErrorCode.InvalidAddress);
        }

        if (TextFieldRules.Accept(OskTextField.TileTitle, change.Title?.Trim() ?? string.Empty) is not { } title)
        {
            return Answer(changeId, SettingErrorCode.TextTooLong);
        }

        string id;
        do
        {
            id = _newSiteId();
        }
        // An id of a removed tile is the name of a profile that may still be on disk, so it never comes back (AD-24).
        while (_appsById.ContainsKey(id)
            || _preferences.RemovedProfiles.Contains(id, StringComparer.Ordinal)
            || _settingWrites.Values.Any(write => write.Change is OwnWebsitePreference own && own.AppId == id));

        // The order keeps the new tile at the end of its tab, also after a computer or a pinned game (DW-619).
        var preference = new OwnWebsitePreference(id, change.Category, title.Length > 0 ? title : WebsiteAddress.TitleOf(url), url)
        {
            Order = [.. TabIds(_preferences, change.Category)],
        };
        return new OrchestratorResult([Write(changeId, preference)], null);
    }

    // While a write of this address runs, the value on disk is not yet known, so the request writes (as the order of a tab).
    private OrchestratorResult OnSetWebsiteUrl(string changeId, SetWebsiteUrl change)
    {
        if (!_appsById.TryGetValue(change.AppId, out var app) || app.Type != AppType.Website || app == _link || IsRemoving(app.AppId))
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        if (WebsiteAddress.Accept(change.Url) is not { } url)
        {
            return Answer(changeId, SettingErrorCode.InvalidAddress);
        }

        var writing = _settingWrites.Values.Any(write => write.Change is WebsiteUrlPreference own && own.AppId == app.AppId);
        return !writing && url == app.Url
            ? Answer(changeId, null)
            : new OrchestratorResult([Write(changeId, new WebsiteUrlPreference(app.AppId, url))], null);
    }

    // One write gives the tile at the end of Video (E02-REQ-16); it appears only with PreferencesChanged.
    private OrchestratorResult OnAddProgram(string changeId, AddProgram change)
    {
        if (ProgramOf(change.ProgramKey) is not { } program)
        {
            return Answer(changeId, SettingErrorCode.UnknownProgram);
        }

        string id;
        do
        {
            id = _newProgramId();
        }
        while (_appsById.ContainsKey(id) || _settingWrites.Values.Any(write => write.Change is OwnProgramPreference own && own.AppId == id));

        var preference = new OwnProgramPreference(id, AppCategory.Video, program.Name, program.Exe, program.Args, program.Icon) { Aumid = program.Aumid };
        return new OrchestratorResult([Write(changeId, preference)], null);
    }

    // The program, the name and the icon go in one write. A window of the old program stays; the next start runs the new one (AD-25). While a write of
    // the program of this tile runs, the value on disk is not yet known, so the request writes.
    private OrchestratorResult OnSetProgram(string changeId, SetProgram change)
    {
        if (!_appsById.TryGetValue(change.AppId, out var app) || !IsOwn(app) || app.Type != AppType.Native || IsRemoving(app.AppId))
        {
            return Answer(changeId, SettingErrorCode.UnknownTile);
        }

        if (ProgramOf(change.ProgramKey) is not { } program)
        {
            return Answer(changeId, SettingErrorCode.UnknownProgram);
        }

        var writing = _settingWrites.Values.Any(write => write.Change is ProgramPreference own && own.AppId == app.AppId);
        var current = _entries.OfType<NativeApp>().First(entry => entry.Id == app.AppId);
        return !writing && IsProgramOf(current, program)
            ? Answer(changeId, null)
            : new OrchestratorResult([Write(changeId, new ProgramPreference(app.AppId, program.Name, program.Exe, program.Args, program.Icon) { Aumid = program.Aumid })], null);
    }

    private IEnumerable<Tile> Ordered(Preferences preferences) =>
        TileOrder.Apply(Tiles(), tile => tile.AppId, tile => tile.Category, preferences.Order);

    private IEnumerable<string> TabIds(Preferences preferences, AppCategory tab) =>
        Ordered(preferences).Where(tile => tile.Category == tab).Select(tile => tile.AppId);

    /// <summary>
    /// Runs after each step: a hide or a removal that waits for a stop goes on when the stop is confirmed, and fails when the application ends in any other
    /// state (a stop timeout gives <c>Failed</c>). The state decides, so every path that ends a stop is covered.
    /// </summary>
    private OrchestratorResult SettleCloses(OrchestratorResult result)
    {
        if (_closeWaits.Count == 0)
        {
            return result;
        }

        var commands = new List<Command>(result.Commands);
        var answers = new List<SettingResult>(result.SettingResults);
        foreach (var (appId, wait) in _closeWaits.ToArray())
        {
            if (!_appsById.TryGetValue(appId, out var app))
            {
                _closeWaits.Remove(appId);
                continue;
            }

            if (app.State == AppLifecycleState.Stopping)
            {
                continue;
            }

            _closeWaits.Remove(appId);
            if (app.State == AppLifecycleState.NotRunning)
            {
                commands.Add(WriteClosed(wait.ChangeId, app, wait.Goal));
            }
            else
            {
                answers.Add(Failure(wait.ChangeId, SettingErrorCode.AppCloseFailed, TitleOf(app)));
            }
        }

        return result with { Commands = commands, SettingResults = answers };
    }

    // The write after the close: the hidden value, or the removal of the entry with the profile of a website (AD-25).
    private ApplyPreferenceChange WriteClosed(string changeId, AppState app, CloseGoal goal) =>
        goal == CloseGoal.Hide
            ? WriteTile(changeId, app.AppId, hidden: true)
            : Write(changeId, new TileRemovedPreference(app.AppId, WithProfile: app.Type == AppType.Website));

    private ApplyPreferenceChange WriteTile(string changeId, string appId, bool hidden) =>
        Write(changeId, new TileHiddenPreference(appId, hidden));

    private ApplyPreferenceChange Write(string changeId, PreferenceChange change, long? showId = null)
    {
        // DW-590: while no write succeeded, each change takes the start values with it.
        var write = new ApplyPreferenceChange(NextCmdId(), change, _initialPreferences?.Preferences);
        _settingWrites.Add(write.CmdId, new SettingWrite(changeId, change, showId));
        return write;
    }

    // The newest write of the hidden value of the tile that runs, or null.
    private (long CmdId, bool Hidden)? LastTileWrite(string appId)
    {
        (long CmdId, bool Hidden)? last = null;
        foreach (var (cmdId, write) in _settingWrites)
        {
            if (write.Change is TileHiddenPreference tile && tile.AppId == appId && (last is null || cmdId > last.Value.CmdId))
            {
                last = (cmdId, tile.Hidden);
            }
        }

        return last;
    }

    // A tile is hidden, or its hide is on the way to the disk: a start now would leave an application without a tile.
    private bool IsHiddenOrHiding(string appId) => IsChosenHidden(_preferences, appId) || LastTileWrite(appId) is { Hidden: true };

    private OrchestratorResult? OnSettingWriteFailed(CommandFailed failed)
    {
        if (OnLearningWriteFailed(failed.CmdId))
        {
            return OrchestratorResult.None;
        }

        if (!_settingWrites.Remove(failed.CmdId, out var write))
        {
            return null;
        }

        // The keyboard of the value is still open: the result is its TextResult, and no SettingResult follows (E01-REQ-18).
        return _osk is { Text: { } text } osk && osk.ShowId == write.ShowId
            ? FailField(osk, text)
            : Answer(write.ChangeId, SettingErrorCode.PreferencesWriteFailed);
    }

    private ShellSettings SettingsState() =>
        new(
            ++_settingsRev,
            LanguageRule.Resolve(_preferences.Language, _windowsLanguage),
            _preferences.Language,
            LanguageRule.Resolve(UiLanguage.Auto, _windowsLanguage),
            _clock,
            _autostart,
            [.. Ordered(_preferences).Select(SettingsTileOf)],
            _preferences.UserName,
            RemoteButtons());

    // A computer has its own name and no choice but hidden and its place (AD-29).
    private SettingsTile SettingsTileOf(Tile tile) =>
        tile.App is { } app
            ? new SettingsTile(app.AppId, app.Category, KindOf(app), TitleOf(app), IsChosenHidden(_preferences, app.AppId), app.Url, IsOwn(app), ProgramNameOf(app), IsElevatedProgram(app))
            : tile.Pin is { } pin
                ? new SettingsTile(pin.Id, tile.Category, SettingsTileKind.PinnedGame, TitleOf(pin), IsChosenHidden(_preferences, pin.Id), null, false, null, false)
                : new SettingsTile(tile.AppId, tile.Category, SettingsTileKind.Computer, tile.Computer!.Known.Name, IsChosenHidden(_preferences, tile.AppId), null, false, null, false);

    // The title of an own program entry is the name of its program (AD-26); a name of the user lies in `tiles` and does not touch it.
    private static string? ProgramNameOf(AppState app) => app.Own && app.Type == AppType.Native ? app.Title : null;

    private static SettingsTileKind KindOf(AppState app) => app.Type switch
    {
        AppType.Web => SettingsTileKind.Service,
        AppType.Native => SettingsTileKind.Program,
        AppType.Website => SettingsTileKind.Website,
        AppType.Moonlight => app.MoonlightAppMode ? SettingsTileKind.MoonlightApp : SettingsTileKind.MoonlightGame,
        _ => throw new InvalidOperationException($"No settings tile kind for the app type {app.Type} (AD-27)."),
    };

    private static OrchestratorResult Answer(string changeId, SettingErrorCode? error, string? title = null) =>
        OrchestratorResult.None with
        {
            SettingResults = [error is { } code ? Failure(changeId, code, title) : new SettingResult(changeId, true, null, null)],
        };

    private static SettingResult Failure(string changeId, SettingErrorCode error, string? title) =>
        new(changeId, false, error, title is null ? null : new Dictionary<string, string> { ["name"] = title });

    // ShowId: the keyboard whose commitText made the write, or null for a changeSetting.
    private sealed record SettingWrite(string ChangeId, PreferenceChange Change, long? ShowId = null);

    private enum CloseGoal
    {
        Hide,
        Remove,
    }

    private sealed record CloseWait(string ChangeId, CloseGoal Goal);
}
