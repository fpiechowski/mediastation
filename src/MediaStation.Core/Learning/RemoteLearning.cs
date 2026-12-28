using System;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.Core.Learning;

/// <summary>Where a learning is. <c>Saving</c> is still the trial for the Shell: the user decided "keep" and the write runs.</summary>
public enum LearningState
{
    None,
    Step,
    Trial,
    Saving,
}

/// <summary>How a step of the learning was answered or ended: <c>outcome</c> of the <c>learningStep</c> log entry (AD-28).</summary>
public enum LearningOutcome
{
    Learned,
    AlreadyWorks,
    OtherFunction,
    UsedByWindows,
    Silent,
    Stopped,
    ForegroundLost,
}

/// <summary>The <c>learningStep</c> log entry: never a code (E04-REQ-09).</summary>
public sealed record LearningStepTrace(ActionKind Function, LearningOutcome Outcome);

/// <summary>The <c>learningFinished</c> log entry: how many buttons the trial had and whether the write of them succeeded.</summary>
public sealed record LearningFinishedTrace(int Added, bool Kept);

/// <summary>What one input of <see cref="RemoteLearning"/> changed. <see cref="Changed"/> says that the Shell needs a new <c>learning</c> message.</summary>
public sealed record LearningTransition(bool Changed, LearningStepTrace? Step = null, LearningFinishedTrace? Finished = null)
{
    public static LearningTransition None { get; } = new(false);
}

/// <summary>
/// The learning of one function of the remote (AD-28): a step that waits <see cref="StepTimeout"/> for a button, then a trial that waits
/// <see cref="TrialTimeout"/> for "keep". A pure machine: it reads the time of the given clock and knows no timer, command or message. It is not
/// thread-safe; the Orchestrator owns it.
/// </summary>
public sealed class RemoteLearning(TimeProvider time)
{
    public static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan TrialTimeout = TimeSpan.FromSeconds(20);

    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private DateTimeOffset _deadline;
    private int _secondsLeft;

    public LearningState State { get; private set; }

    /// <summary>The number of the current learning, or of the last one. A button or a decision with another number is late and does nothing.</summary>
    public long LearnId { get; private set; }

    /// <summary>The function that the current learning teaches.</summary>
    public ActionKind Function { get; private set; }

    /// <summary>The button of the trial: <c>null</c> outside <see cref="LearningState.Trial"/> and <see cref="LearningState.Saving"/>.</summary>
    public LearnedButton? Candidate { get; private set; }

    /// <summary>The last answer of the step or the last press of the trial that the screen shows, or <c>null</c>.</summary>
    public LearningNote? Note { get; private set; }

    /// <summary>How the last learning ended; <c>null</c> while one runs.</summary>
    public LearningResult? Result { get; private set; }

    public bool IsActive => State != LearningState.None;

    /// <summary>The whole seconds up to the deadline, as the last <see cref="Start"/>, <see cref="Answer"/> or <see cref="Tick"/> left them.</summary>
    public int? SecondsLeft => State == LearningState.None ? null : _secondsLeft;

    /// <summary>The next time that <see cref="Tick"/> has work: the next whole second before the deadline. <c>null</c> when no time runs.</summary>
    public DateTimeOffset? NextDeadline =>
        State is LearningState.Step or LearningState.Trial ? _deadline - TimeSpan.FromSeconds(Math.Max(_secondsLeft - 1, 0)) : null;

    /// <summary>Starts the step of <paramref name="function"/>. The caller checks that no learning runs.</summary>
    public LearningTransition Start(ActionKind function)
    {
        if (IsActive)
        {
            throw new InvalidOperationException("A learning runs already.");
        }

        LearnId++;
        Function = function;
        State = LearningState.Step;
        Candidate = null;
        Note = null;
        Result = null;
        Restart(StepTimeout);
        return new LearningTransition(true);
    }

    /// <summary>
    /// A button of the step. <paramref name="map"/> is the effective map without a candidate. The held Back ends the learning; a button that has the
    /// function ends it too; a button of another function or of Windows starts the step again; every other button begins the trial.
    /// </summary>
    public LearningTransition Answer(RawButtonObserved button, InputMap map)
    {
        ArgumentNullException.ThrowIfNull(button);
        ArgumentNullException.ThrowIfNull(map);

        if (State != LearningState.Step || button.LearnId != LearnId)
        {
            return LearningTransition.None;
        }

        if (button.Press == ButtonPress.Long)
        {
            return EndStep(LearningResult.Unchanged, LearningOutcome.Stopped);
        }

        if (button.System)
        {
            return Again(new LearningNote(LearningNoteKind.UsedByWindows, null), LearningOutcome.UsedByWindows);
        }

        // The policy names the function of the code in the map it read. The map also knows a key that has a function, and a usage that `input.json`
        // gives another device. Such a usage with the same function does not work for this device, so it can be learned.
        var held = button.KnownFunction;
        if (held is null && button is { Source: { } heldSource, Code: { } heldCode })
        {
            held = heldSource == ButtonSource.Hid ? map.HolderOf(heldSource, heldCode, Function)
                : map.TryGetKey(heldCode, out var mapped) ? mapped : null;
        }

        if (held == Function)
        {
            return EndStep(LearningResult.AlreadyWorks, LearningOutcome.AlreadyWorks);
        }

        if (held is { } other)
        {
            return Again(new LearningNote(LearningNoteKind.OtherFunction, other), LearningOutcome.OtherFunction);
        }

        // A button with no code cannot be learned: the pad gives only the held Back.
        if (button is not { Source: { } source, Code: { } code })
        {
            return LearningTransition.None;
        }

        Candidate = new LearnedButton(Function, source, code);
        State = LearningState.Trial;
        Note = null;
        Restart(TrialTimeout);
        return new LearningTransition(true, new LearningStepTrace(Function, LearningOutcome.Learned));
    }

    /// <summary>"Keep" (<paramref name="keep"/>) or "undo" of the trial. A decision of another learning, or during the write, does nothing.</summary>
    public LearningTransition Decide(long learnId, bool keep)
    {
        if (State != LearningState.Trial || learnId != LearnId)
        {
            return LearningTransition.None;
        }

        if (!keep)
        {
            return EndTrial(LearningResult.Reverted, kept: false);
        }

        // The trial stays on the screen while the write runs, and its time does not run: the user decided.
        State = LearningState.Saving;
        return LearningTransition.None;
    }

    /// <summary>The result of the write of "keep".</summary>
    public LearningTransition Saved(bool ok) =>
        State == LearningState.Saving ? EndTrial(ok ? LearningResult.Saved : LearningResult.SaveFailed, ok) : LearningTransition.None;

    /// <summary>A press of <paramref name="function"/> in the trial that the screen only confirms.</summary>
    public LearningTransition Works(ActionKind function)
    {
        if (State is not (LearningState.Trial or LearningState.Saving))
        {
            return LearningTransition.None;
        }

        Note = new LearningNote(LearningNoteKind.Works, function);
        return new LearningTransition(true);
    }

    /// <summary>The time passed: a new number of seconds, or the end of the step (silence) or of the trial (the previous buttons come back).</summary>
    public LearningTransition Tick()
    {
        if (State is not (LearningState.Step or LearningState.Trial))
        {
            return LearningTransition.None;
        }

        var left = _deadline - _time.GetUtcNow();
        if (left <= TimeSpan.Zero)
        {
            return State == LearningState.Step
                ? EndStep(LearningResult.Unchanged, LearningOutcome.Silent)
                : EndTrial(LearningResult.Reverted, kept: false);
        }

        var seconds = (int)Math.Ceiling(left.TotalSeconds);
        var changed = seconds != _secondsLeft;
        _secondsLeft = seconds;
        return new LearningTransition(changed);
    }

    /// <summary>
    /// The screen of the learning is gone: another window or an application is in front. A step ends with no change and a trial gives the previous
    /// buttons back. During the write the result of the write decides.
    /// </summary>
    public LearningTransition LoseForeground() => State switch
    {
        LearningState.Step => EndStep(LearningResult.Unchanged, LearningOutcome.ForegroundLost),
        LearningState.Trial => EndTrial(LearningResult.Reverted, kept: false),
        _ => LearningTransition.None,
    };

    private void Restart(TimeSpan timeout)
    {
        _deadline = _time.GetUtcNow() + timeout;
        _secondsLeft = (int)timeout.TotalSeconds;
    }

    private LearningTransition Again(LearningNote note, LearningOutcome outcome)
    {
        Note = note;
        Restart(StepTimeout);
        return new LearningTransition(true, new LearningStepTrace(Function, outcome));
    }

    private LearningTransition EndStep(LearningResult result, LearningOutcome outcome)
    {
        End(result);
        return new LearningTransition(true, new LearningStepTrace(Function, outcome), new LearningFinishedTrace(0, false));
    }

    private LearningTransition EndTrial(LearningResult result, bool kept)
    {
        End(result);
        return new LearningTransition(true, Finished: new LearningFinishedTrace(1, kept));
    }

    private void End(LearningResult result)
    {
        State = LearningState.None;
        Candidate = null;
        Note = null;
        Result = result;
    }
}
