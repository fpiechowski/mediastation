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
        if (_tileWrites.Remove(changed.CmdId, out var write))
        {
            answers.Add(new SettingResult(write.ChangeId, true, null, null));
            if (write.Hidden && _appsById.TryGetValue(write.AppId, out var hidden) && hidden.State == AppLifecycleState.Unavailable)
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
        var languageChanged = LanguageRule.Resolve(previous.Language, _windowsLanguage) != LanguageRule.Resolve(_preferences.Language, _windowsLanguage);
        return new OrchestratorResult(commands, previous.UserName != _preferences.UserName || tilesChanged ? Snapshot() : null)
        {
            Settings = _configErrors.Count == 0 && (tilesChanged || languageChanged) ? SettingsState() : null,
            SettingResults = answers,
        };
    }
}
