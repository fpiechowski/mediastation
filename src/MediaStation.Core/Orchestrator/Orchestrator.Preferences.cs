using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

// The choices of the user (AD-24). The state changes only after PreferencesChanged, so a failed write keeps the old value.
public sealed partial class Orchestrator
{
    private Preferences _preferences;
    private InitializePreferences? _initialPreferences;

    /// <summary>
    /// The readiness writes the start values of the startup table. They stay until a write succeeds (DW-590). From now on a fact of a host can write too
    /// (<see cref="SettleElevated"/>).
    /// </summary>
    private OrchestratorResult OnReadinessReported()
    {
        _ready = true;
        return _initialPreferences is { } initial
            ? new OrchestratorResult([new ApplyPreferenceChange(NextCmdId(), initial)], null)
            : OrchestratorResult.None;
    }

    private OrchestratorResult OnPreferencesChanged(PreferencesChanged changed)
    {
        var previous = _preferences;
        _preferences = changed.Preferences;
        OnLearningSaved(changed.CmdId);

        // The file now holds the start values: each successful write carries them.
        _initialPreferences = null;
        _elevatedWrites.Remove(changed.CmdId);

        // Before every difference below: a removed entry is in no comparison, and no command after SetAppRegistry names it (AD-25).
        var removed = _settingWrites.TryGetValue(changed.CmdId, out var running) && running.Change is TileRemovedPreference gone && RemoveEntry(gone.AppId)
            ? gone.AppId
            : null;

        // The pinned game that this write removed, or null.
        var unpinned = _settingWrites.TryGetValue(changed.CmdId, out var unpin) && unpin.Change is TileRemovedPreference left
            && previous.PinnedGames.FirstOrDefault(pin => pin.Id == left.AppId) is { } gonePin && PinOf(left.AppId) is null
                ? gonePin
                : null;

        // First, so the SetAppRegistry is the first command of the step and a new tile is known before every command for it (AD-25).
        var commands = new List<Command>();
        var registryChanged = RefreshRegistry() || removed is not null;
        if (registryChanged)
        {
            commands.Add(new SetAppRegistry(NextCmdId()) { Entries = _entries });
        }

        var answers = new List<SettingResult>();
        OskSession? accepted = null;
        if (_settingWrites.Remove(changed.CmdId, out var write))
        {
            // The keyboard of the value is still open: the result is its TextResult, and no SettingResult follows (E01-REQ-18).
            if (_osk is { Text: not null } osk && osk.ShowId == write.ShowId)
            {
                accepted = osk;
            }
            else
            {
                var error = LostOwnChange(write.Change);
                // A new own tile: the Shell opens its page by the id (AD-26).
                var newId = write.Change switch
                {
                    OwnWebsitePreference site => site.AppId,
                    OwnProgramPreference program => program.AppId,
                    PinnedGamePreference pinned => pinned.Game.Id,
                    _ => null,
                };
                var args = error is null && newId is not null ? new Dictionary<string, string> { ["appId"] = newId } : null;
                answers.Add(new SettingResult(write.ChangeId, error is null, error, args));
            }

            if (write.Change is ProgramPreference replaced && LostOwnChange(replaced) is null)
            {
                ForgetElevatedOfOldProgram(replaced.AppId);
            }

            if (write.Change is TileHiddenPreference { Hidden: true } tile
                && _appsById.TryGetValue(tile.AppId, out var hidden)
                && hidden is { State: AppLifecycleState.Unavailable, UnavailableReason: null })
            {
                hidden.State = AppLifecycleState.NotRunning;
            }
        }

        foreach (var app in _apps)
        {
            if (!IsHidden(app.AppId) && _notProbed.Remove(app.AppId))
            {
                commands.Add(new ProbeExisting(NextCmdId(), app.AppId));
            }
        }

        // Before the snapshot of the step, so it has no session of the unpinned game.
        var session = new SessionStep();
        if (unpinned is not null)
        {
            DisconnectUnpinned(session, unpinned);
        }

        var pinsChanged = !previous.PinnedGames.SequenceEqual(_preferences.PinnedGames);
        var tilesChanged = Tiles().Any(tile => IsChosenHidden(previous, tile.AppId) != IsChosenHidden(_preferences, tile.AppId));
        // The effective order, not the field: an edit of the file by hand counts too.
        var orderChanged = Enum.GetValues<AppCategory>().Any(tab => !TabIds(previous, tab).SequenceEqual(TabIds(_preferences, tab), StringComparer.Ordinal));
        // The Shell needs the new choice also when the texts stay; the keyboard only when the language of the texts changes (AD-25).
        var choiceChanged = previous.Language != _preferences.Language;
        var language = LanguageRule.Resolve(_preferences.Language, _windowsLanguage);
        if (_configErrors.Count == 0 && LanguageRule.Resolve(previous.Language, _windowsLanguage) != language)
        {
            commands.Add(new SetLanguage(NextCmdId(), language));
        }

        var nameChanged = previous.UserName != _preferences.UserName;
        var titlesChanged = _apps.Any(app => previous.TitleOf(app.AppId, app.Title) != TitleOf(app))
            || _preferences.PinnedGames.Any(pin => previous.TitleOf(pin.Id, PinnedGameTile.NameOf(pin)) != TitleOf(pin));
        var changedSnapshot = registryChanged || nameChanged || titlesChanged || tilesChanged || orderChanged || pinsChanged || session.Changed;
        // Only the page of the tile shows `elevated` (UX-22), so the home screen needs no snapshot for it.
        var elevatedChanged = _apps.Any(app => previous.IsElevated(app.AppId) != _preferences.IsElevated(app.AppId));
        var remoteChanged = !previous.Learned.SequenceEqual(_preferences.Learned);
        var settings = _configErrors.Count == 0 && (changedSnapshot || choiceChanged || elevatedChanged || remoteChanged) ? SettingsState() : null;

        // The keyboard closes before the snapshot of the step, so it says `shellOsk: false`. A field of the removed tile closes as on Back.
        var closed = accepted is not null ? Accept(accepted, accepted.Text!.Field, [])
            : _osk?.Text?.TileId is { } typing && (typing == removed || typing == unpinned?.Id) ? CloseOsk(OskReasons.CancelText, restoreRouting: true)
            : OrchestratorResult.None;
        return new OrchestratorResult([.. commands, .. session.Commands, .. closed.Commands], accepted is not null || changedSnapshot ? Snapshot() : null)
        {
            Settings = settings,
            SettingResults = answers,
            TextMessages = closed.TextMessages,
            TextResultTrace = closed.TextResultTrace,
            Osk = closed.Osk,
        };
    }

    // The write succeeded, but the file as read back has no entry for the change: a person removed the entry while the app runs. Nothing was saved then.
    private SettingErrorCode? LostOwnChange(PreferenceChange change)
    {
        bool Has(string appId) => _preferences.OwnApps.Any(app => app.Id == appId);
        return change switch
        {
            OwnWebsitePreference added when !Has(added.AppId) => SettingErrorCode.PreferencesWriteFailed,
            OwnProgramPreference added when !Has(added.AppId) => SettingErrorCode.PreferencesWriteFailed,
            PinnedGamePreference added when PinOf(added.Game.Id) is null => SettingErrorCode.PreferencesWriteFailed,
            WebsiteUrlPreference moved when !Has(moved.AppId) => SettingErrorCode.UnknownTile,
            ProgramPreference changed when !Has(changed.AppId) => SettingErrorCode.UnknownTile,
            TileCategoryPreference moved when !Has(moved.AppId) => SettingErrorCode.UnknownTile,
            _ => null,
        };
    }

    // The entry of a removed tile leaves the registry and every set that names it (AD-25). Its stop is confirmed by then, so no timer and no stop runs for it.
    private bool RemoveEntry(string appId)
    {
        if (!_appsById.Remove(appId, out var app))
        {
            return false;
        }

        _apps.Remove(app);
        _entries = [.. _entries.Where(entry => entry.Id != appId)];
        _notProbed.Remove(appId);
        _textFocusApps.Remove(appId);
        _closeWaits.Remove(appId);
        return true;
    }

    // The registry after a change of preferences.json (AD-25): an own tile takes its new values and a new one goes to the end. A tile removed from the file by
    // hand stays until the next start. An entry of apps.json keeps its id (AD-24).
    private bool RefreshRegistry()
    {
        if (_configErrors.Count > 0)
        {
            return false;
        }

        var own = _preferences.OwnApps.ToDictionary(app => app.Id, StringComparer.Ordinal);
        var previous = _entries.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
        List<AppEntry> entries =
        [
            // An equal entry keeps its record; a changed own one takes its new values.
            .. _entries.Select(entry => _appsById[entry.Id].Own && own.TryGetValue(entry.Id, out var changed) && !changed.Equals(entry) ? changed : entry),
            .. _preferences.OwnApps.Where(app => !_appsById.ContainsKey(app.Id)),
        ];
        if (entries.SequenceEqual(_entries))
        {
            return false;
        }

        _entries = entries;
        foreach (var entry in entries)
        {
            var icon = entry is NativeApp { Icon.Length: > 0 } ? new ImageRef(ImageHost.Images, entry.Icon) : null;
            if (!_appsById.TryGetValue(entry.Id, out var state))
            {
                AddApp(entry, icon, own: true);
            }
            else if (state.Own && !ReferenceEquals(entry, previous[entry.Id]))
            {
                (state.Category, state.Title, state.Url) = (entry.Category, entry.Title, (entry as WebsiteApp)?.Url);

                // The icon changes only with its file or the program, so a missing icon does not come back with a write of something else.
                if (entry is NativeApp program && previous[entry.Id] is NativeApp old && !SamePicture(old, program))
                {
                    state.Icon = icon;
                }
            }
        }

        return true;
    }

    private static bool SamePicture(NativeApp old, NativeApp changed) =>
        old.Icon == changed.Icon && old.Exe == changed.Exe && old.Args.SequenceEqual(changed.Args, StringComparer.Ordinal)
        && (old as StoreApp)?.Aumid == (changed as StoreApp)?.Aumid;
}
