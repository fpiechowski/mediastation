using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

// The choices of the user (AD-24). The state changes only after PreferencesChanged, so a failed write keeps the old value.
public sealed partial class Orchestrator
{
    private Preferences _preferences;
    private InitializePreferences? _initialPreferences;

    /// <summary>The first readiness writes the start values of the startup table, once.</summary>
    private OrchestratorResult OnReadinessReported()
    {
        if (_initialPreferences is not { } initial)
        {
            return OrchestratorResult.None;
        }

        _initialPreferences = null;
        return new OrchestratorResult([new ApplyPreferenceChange(NextCmdId(), initial)], null);
    }

    private OrchestratorResult OnPreferencesChanged(PreferencesChanged changed)
    {
        var nameChanged = changed.Preferences.UserName != _preferences.UserName;
        _preferences = changed.Preferences;
        return nameChanged ? new OrchestratorResult([], Snapshot()) : OrchestratorResult.None;
    }
}
