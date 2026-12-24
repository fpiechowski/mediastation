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

    /// <summary>The readiness writes the start values of the startup table. They stay until a write succeeds (DW-590).</summary>
    private OrchestratorResult OnReadinessReported() =>
        _initialPreferences is { } initial
            ? new OrchestratorResult([new ApplyPreferenceChange(NextCmdId(), initial)], null)
            : OrchestratorResult.None;

    private OrchestratorResult OnPreferencesChanged(PreferencesChanged changed)
    {
        var previous = _preferences;
        _preferences = changed.Preferences;

        // The file now holds the start values: each successful write carries them.
        _initialPreferences = null;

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
                answers.Add(new SettingResult(write.ChangeId, true, null, null));
            }

            if (write.Change is TileHiddenPreference { Hidden: true } tile
                && _appsById.TryGetValue(tile.AppId, out var hidden)
                && hidden.State == AppLifecycleState.Unavailable)
            {
                hidden.State = AppLifecycleState.NotRunning;
            }
        }

        var commands = new List<Command>();
        foreach (var app in _apps)
        {
            if (!_preferences.IsHidden(app.AppId) && _notProbed.Remove(app.AppId))
            {
                commands.Add(new ProbeExisting(NextCmdId(), app.AppId));
            }
        }

        var tilesChanged = _apps.Any(app => previous.IsHidden(app.AppId) != _preferences.IsHidden(app.AppId));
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
        var titlesChanged = _apps.Any(app => previous.TitleOf(app.AppId, app.Title) != TitleOf(app));
        var changedSnapshot = nameChanged || titlesChanged || tilesChanged || orderChanged;
        var settings = _configErrors.Count == 0 && (changedSnapshot || choiceChanged) ? SettingsState() : null;

        // The keyboard closes before the snapshot of the step, so it says `shellOsk: false`.
        var closed = accepted is null ? OrchestratorResult.None : Accept(accepted, accepted.Text!.Field, []);
        return new OrchestratorResult([.. commands, .. closed.Commands], accepted is not null || changedSnapshot ? Snapshot() : null)
        {
            Settings = settings,
            SettingResults = answers,
            TextMessages = closed.TextMessages,
            TextResultTrace = closed.TextResultTrace,
            Osk = closed.Osk,
        };
    }
}
