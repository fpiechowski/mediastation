using System.Collections.Generic;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

// The start with Windows (E01-REQ-11, AD-32) and the hour format of Windows (E01-REQ-13). The scheduled task holds the only value of the start with
// Windows, so the state is what the port last read, and the port alone says whether a change is in the task.
public sealed partial class Orchestrator
{
    private AutostartSettings _autostart = new(null, null);
    private ClockFormat _clock;

    // cmdId → changeId of a change of the start with Windows that runs.
    private readonly Dictionary<long, string> _autostartChanges = [];

    private OrchestratorResult OnSetStartWithWindows(string changeId, SetStartWithWindows change)
    {
        var cmdId = NextCmdId();
        _autostartChanges.Add(cmdId, changeId);
        return new OrchestratorResult([new SetAutostart(cmdId, change.Enabled)], null);
    }

    // The settings go also when the value is the same: they come before the result of a change, with what the task says.
    private OrchestratorResult OnAutostartRead(AutostartRead read)
    {
        _autostart = new(read.Enabled, read.Problem);
        return _configErrors.Count > 0 ? OrchestratorResult.None : OrchestratorResult.None with { Settings = SettingsState() };
    }

    // The one answer of a change of the start with Windows, or null for another command.
    private OrchestratorResult? OnAutostartResult(long cmdId, SettingErrorCode? error) =>
        _autostartChanges.Remove(cmdId, out var changeId) ? Answer(changeId, error) : null;

    private OrchestratorResult OnClockFormatChanged(ClockFormatChanged changed)
    {
        if (changed.Clock == _clock)
        {
            return OrchestratorResult.None;
        }

        _clock = changed.Clock;
        return _configErrors.Count > 0 ? OrchestratorResult.None : OrchestratorResult.None with { Settings = SettingsState() };
    }
}
