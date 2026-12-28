using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Learning;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

/// <summary>The timer of the learning of the remote.</summary>
public static class LearningPolicy
{
    /// <summary>The fixed <c>timerId</c>; it lies outside the range of the other timers, which start at 1.</summary>
    public const long TimerId = -6;
}

// The learning of the remote (AD-28). The machine is RemoteLearning; here its changes become commands and the `learning` message. A handler only
// moves the machine. SettleLearning, at the end of each step, gives the map, the mode, the timer and the message of the new state, so every way out
// of a learning gives the saved map back.
public sealed partial class Orchestrator
{
    private const string LearningTimerOwner = "learning";

    private readonly RemoteLearning _learning;
    private readonly InputConfig _inputConfig;

    // The learned buttons of the map that InputHub has: the ones of the start (CompositionRoot), then the ones of the last SetInputMap.
    private IReadOnlyList<LearnedButton> _inputLearned;
    private long _learningRev;
    private long _learningWrite;
    private System.DateTimeOffset? _learningDue;

    // What this step did to the learning; SettleLearning takes it.
    private bool _learningChanged;
    private LearningStepTrace? _learningStepTrace;
    private LearningFinishedTrace? _learningFinishedTrace;

    private OrchestratorResult OnStartLearning(StartLearning intent)
    {
        var reason = _configErrors.Count > 0 ? "configError"
            : _learning.IsActive ? "learning"
            : _mode != InputMode.Shell || _osk is not null ? "notOnShell"
            : !RemoteFunctions.All.Contains(intent.Function) ? "unknownFunction"
            : null;
        if (reason is not null)
        {
            return OrchestratorResult.None with { IgnoredIntent = new IgnoredIntent("startLearning", "-", reason) };
        }

        Apply(_learning.Start(intent.Function));
        return new OrchestratorResult([Route(InputMode.Learning, null, PointerPolicy.Blocked, learnId: _learning.LearnId)], null);
    }

    private OrchestratorResult OnDecideLearning(DecideLearning intent)
    {
        var before = _learning.State;
        Apply(_learning.Decide(intent.LearnId, intent.Keep));
        if (before != LearningState.Trial || _learning.State != LearningState.Saving)
        {
            return OrchestratorResult.None;
        }

        var write = new ApplyPreferenceChange(NextCmdId(), new LearnButtonPreference { Buttons = [_learning.Candidate!] }, _initialPreferences?.Preferences);
        _learningWrite = write.CmdId;
        return new OrchestratorResult([write], null);
    }

    private OrchestratorResult OnRawButtonObserved(RawButtonObserved button)
    {
        Apply(_learning.Answer(button, InputMap.Compose(_inputConfig, _preferences.Learned)));
        return OrchestratorResult.None;
    }

    private OrchestratorResult OnLearningTimer()
    {
        _learningDue = null;
        Apply(_learning.Tick());
        return OrchestratorResult.None;
    }

    /// <summary>
    /// What an Action does while a learning runs, or <c>null</c> when it goes the usual way. A step takes no Action: the policy gives none, except the
    /// Home of the remote over a foreign window, which ends the step and goes on. In the trial Back, Home (short and long) and Keyboard are only
    /// confirmed on the screen; the arrows and OK go to the Shell. An application that came in front during the write has its buttons back.
    /// </summary>
    private OrchestratorResult? OnLearningAction(ActionMessage action)
    {
        if (_learning.State == LearningState.None)
        {
            return null;
        }

        if (_learning.State == LearningState.Step)
        {
            if (action is not { Kind: ActionKind.Home, Phase: ActionPhase.Press })
            {
                return OrchestratorResult.None;
            }

            Apply(_learning.LoseForeground());
            return null;
        }

        if (action.Kind is not (ActionKind.Back or ActionKind.Home or ActionKind.Keyboard)
            || (_learning.State == LearningState.Saving && _mode != InputMode.Shell))
        {
            return null;
        }

        Apply(_learning.Works(action.Kind));
        return OrchestratorResult.None;
    }

    // The write of "keep" succeeded: the file as read back says whether the button is there.
    private void OnLearningSaved(long cmdId)
    {
        if (cmdId != _learningWrite || _learning.Candidate is not { } candidate)
        {
            return;
        }

        _learningWrite = 0;
        Apply(_learning.Saved(_preferences.Learned.Contains(candidate)));
    }

    private bool OnLearningWriteFailed(long cmdId)
    {
        if (cmdId != _learningWrite)
        {
            return false;
        }

        _learningWrite = 0;
        Apply(_learning.Saved(false));
        return true;
    }

    // While a write of the learned buttons runs, the value on disk is not yet known, so the request writes (as the order of a tab).
    private OrchestratorResult OnResetRemote(string changeId)
    {
        var writing = _learningWrite != 0 || _settingWrites.Values.Any(write => write.Change is RemoteResetPreference);
        return !writing && _preferences.Learned.Count == 0
            ? Answer(changeId, null)
            : new OrchestratorResult([Write(changeId, new RemoteResetPreference())], null);
    }

    private IReadOnlyList<RemoteButtonState> RemoteButtons() =>
        [.. RemoteFunctions.All.Select(function => new RemoteButtonState(function, _preferences.Learned.Any(button => button.Function == function)))];

    private void Apply(LearningTransition transition)
    {
        _learningChanged |= transition.Changed;
        _learningStepTrace ??= transition.Step;
        _learningFinishedTrace ??= transition.Finished;
    }

    /// <summary>
    /// Runs at the end of each step. A screen of the learning that is gone ends it: the step when the mode left <c>learning</c>, the trial when an
    /// application is in front. Then the map follows the state (the saved buttons, plus the candidate during the trial), the mode leaves
    /// <c>learning</c> after the step, the timer goes to the next second, and a change gives the Shell its message.
    /// </summary>
    private OrchestratorResult SettleLearning(OrchestratorResult result)
    {
        if ((_learning.State == LearningState.Step && _mode != InputMode.Learning)
            || (_learning.State == LearningState.Trial
                && (_mode is InputMode.App or InputMode.Osk || _apps.Exists(app => app.State == AppLifecycleState.Foreground))))
        {
            Apply(_learning.LoseForeground());
        }

        var first = new List<Command>();
        IReadOnlyList<LearnedButton> learned = _learning.Candidate is { } candidate ? [.. _preferences.Learned, candidate] : _preferences.Learned;
        if (!learned.SequenceEqual(_inputLearned))
        {
            _inputLearned = learned;
            first.Add(new SetInputMap(NextCmdId()) { Learned = learned });
        }

        // After the map, so the first key of the new mode meets the new map.
        if (_mode == InputMode.Learning && _learning.State != LearningState.Step)
        {
            first.Add(_apps.Find(app => app.State == AppLifecycleState.Foreground) is { } app
                ? Route(InputMode.App, app.Type, app.Pointer)
                : Route(InputMode.Shell, null, PointerPolicy.Blocked));
        }

        var last = new List<Command>();
        var due = _learning.NextDeadline;
        if (due != _learningDue)
        {
            _learningDue = due;
            last.Add(due is { } at
                ? new ScheduleTimer(NextCmdId(), LearningPolicy.TimerId, LearningTimerOwner, at)
                : new CancelTimer(NextCmdId(), LearningPolicy.TimerId));
        }

        if (first.Count > 0 || last.Count > 0)
        {
            result = result with { Commands = [.. first, .. result.Commands, .. last] };
        }

        if (_learningChanged)
        {
            result = result with { Learning = LearningMessage() };
        }

        if (_learningStepTrace is not null || _learningFinishedTrace is not null)
        {
            result = result with { LearningStep = _learningStepTrace, LearningFinished = _learningFinishedTrace };
        }

        (_learningChanged, _learningStepTrace, _learningFinishedTrace) = (false, null, null);
        return result;
    }

    private ShellLearning LearningMessage() =>
        new(
            ++_learningRev,
            _learning.LearnId,
            _learning.State switch
            {
                LearningState.Step => LearningStage.Step,
                LearningState.Trial or LearningState.Saving => LearningStage.Trial,
                _ => LearningStage.None,
            },
            _learning.Function,
            _learning.SecondsLeft,
            _learning.Note,
            _learning.Result);
}
