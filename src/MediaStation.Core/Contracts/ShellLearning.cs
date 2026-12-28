namespace MediaStation.Core.Contracts;

/// <summary>Where the learning of the remote stands, as the Shell shows it (AD-28).</summary>
public enum LearningStage
{
    None,
    Step,
    Trial,
}

/// <summary>A line that stays on the screen while the learning goes on.</summary>
public enum LearningNoteKind
{
    /// <summary>The button has another function; <see cref="LearningNote.Function"/> names it.</summary>
    OtherFunction,

    /// <summary>Windows or a text field needs the button.</summary>
    UsedByWindows,

    /// <summary>In the trial, a button that would close something only confirms its function.</summary>
    Works,
}

public sealed record LearningNote(LearningNoteKind Kind, ActionKind? Function);

/// <summary>How the learning ended; the Shell has the sentence for each.</summary>
public enum LearningResult
{
    AlreadyWorks,
    Unchanged,
    Reverted,
    Saved,
    SaveFailed,
}

/// <summary>
/// The state of the learning of the remote (AD-28), envelope type <c>learning</c>: the whole state with its own <see cref="Rev"/>, the latest wins, and it
/// comes again after <c>ready</c>. <see cref="LearnId"/> names one learning; the Shell shows a <see cref="Result"/> only of a learning that it saw.
/// <see cref="Function"/> and <see cref="SecondsLeft"/> are of the step or the trial. It has no key code (E04-REQ-09).
/// </summary>
public sealed record ShellLearning(
    long Rev,
    long LearnId,
    LearningStage Stage,
    ActionKind? Function,
    int? SecondsLeft,
    LearningNote? Note,
    LearningResult? Result);

/// <summary>One function of the Remote section (E04-REQ-07): <see cref="Learned"/> says that a learned button gives it.</summary>
public sealed record RemoteButtonState(ActionKind Function, bool Learned);
