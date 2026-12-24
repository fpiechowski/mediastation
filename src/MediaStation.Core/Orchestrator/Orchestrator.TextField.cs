using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

/// <summary>The <c>outcome</c> of the <c>textCommitted</c> log entry.</summary>
public enum TextCommitOutcome
{
    /// <summary>The value goes to the disk.</summary>
    Writing,

    /// <summary>The value is already there and no write of the field runs: no write.</summary>
    Unchanged,

    /// <summary>Longer than the limit of the field: no write, the keyboard stays.</summary>
    TextTooLong,

    /// <summary>A <c>showId</c> that is not the open one: no write and no result.</summary>
    Stale,

    /// <summary>The open show, but it does not wait for a value of this field: no write and no result.</summary>
    Unexpected,
}

/// <summary>The <c>textCommitted</c> log entry: never the value (E01-REQ-12).</summary>
public sealed record TextCommitTrace(OskTextField Field, int Length, TextCommitOutcome Outcome);

/// <summary>The <c>textResult</c> log entry.</summary>
public sealed record TextResultTrace(OskTextField Field, long ShowId, bool Ok, SettingErrorCode? ErrorCode);

// The text field of the Shell (AD-27). The keyboard of a field is the keyboard of AD-9 with the target `shell`: the characters go from the panel to
// ShellBridge and never through this queue, and the value comes here once, with CommitText. The close of such a keyboard, by any way, sends one
// TextClose at the end of Handle (CloseText).
public sealed partial class Orchestrator
{
    // The Shell answers TextFinish with CommitText in this time, or the keyboard closes as on Back. The write of the value has no deadline of its own.
    private static readonly TimeSpan TextFinishTimeout = TimeSpan.FromSeconds(1);
    private const string TextFinishTimerOwner = "textFinish";

    private long _textTimerId;

    // The show that was accepted in this step, so its close says `accepted`.
    private long _textAccepted;

    private enum TextStage
    {
        /// <summary>The user types; "Gotowe" finishes.</summary>
        Typing,

        /// <summary>TextFinish went; CommitText is due.</summary>
        Awaiting,

        /// <summary>The value is on its way to the disk.</summary>
        Saving,
    }

    private sealed record TextSession(OskTextField Field, string? TileId, TextStage Stage);

    private OrchestratorResult OnOpenTextField(OpenTextField intent)
    {
        var tile = intent.AppId is { } appId && _appsById.TryGetValue(appId, out var found) ? found : null;
        var reason = _configErrors.Count > 0 ? "configError"
            : _mode != InputMode.Shell || _osk is not null ? "notOnShell"
            : intent.Field == OskTextField.TileTitle && tile is null ? "unknownApp"
            : intent.Field == OskTextField.UserName && intent.AppId is not null ? "unexpectedApp"
            : null;
        if (reason is not null)
        {
            return OrchestratorResult.None with { IgnoredIntent = new IgnoredIntent("openTextField", intent.AppId ?? "-", reason) };
        }

        var value = intent.Field == OskTextField.UserName ? _preferences.UserName : TitleOf(tile!);
        var showId = ++_showId;
        var target = OskTarget.Shell(intent.Field, TextFieldRules.Length(value));
        _osk = new OskSession(showId, null, target) { Text = new TextSession(intent.Field, tile?.AppId, TextStage.Typing) };

        // No clip: with one the hook would take every click outside the keyboard, and the click in the field must reach the Shell (E01-REQ-14).
        List<Command> commands = [new ShowOsk(NextCmdId(), target, showId), Route(InputMode.Osk, null, PointerPolicy.Allowed)];
        return new OrchestratorResult(commands, Snapshot())
        {
            TextMessages = [new TextOpen(showId, intent.Field)],
            Osk = new OskTrace(OskTraceKind.Opened, showId, null, OskReasons.TextField) { Field = true, TextField = intent.Field },
        };
    }

    /// <summary>"Gotowe" over a field: the Shell gets <see cref="TextFinish"/> and has <see cref="TextFinishTimeout"/> to answer.</summary>
    private OrchestratorResult OnTextDone(OskSession osk, TextSession text)
    {
        if (text.Stage != TextStage.Typing)
        {
            return IgnoredOsk(OskReasons.TextPending, osk.ShowId, null);
        }

        _osk = osk with { Text = text with { Stage = TextStage.Awaiting } };
        _textTimerId = ++_timerId;
        return new OrchestratorResult([new ScheduleTimer(NextCmdId(), _textTimerId, TextFinishTimerOwner, _time.GetUtcNow() + TextFinishTimeout)], null)
        {
            TextMessages = [new TextFinish(osk.ShowId)],
        };
    }

    private OrchestratorResult OnTextFinishTimeout()
    {
        _textTimerId = 0;
        return _osk is { Text.Stage: TextStage.Awaiting }
            ? CloseOsk(OskReasons.FinishTimeout, restoreRouting: true)
            : OrchestratorResult.None;
    }

    private OrchestratorResult OnCommitText(CommitText commit)
    {
        var value = commit.Value.Trim();
        var length = TextFieldRules.Length(value);
        TextCommitTrace Trace(TextCommitOutcome outcome) => new(commit.Field, length, outcome);

        if (_osk is not { Text: { } text } osk || osk.ShowId != commit.ShowId)
        {
            return OrchestratorResult.None with { TextCommit = Trace(TextCommitOutcome.Stale) };
        }

        if (text.Stage != TextStage.Awaiting || text.Field != commit.Field || text.TileId != commit.AppId || string.IsNullOrEmpty(commit.ChangeId))
        {
            return OrchestratorResult.None with { TextCommit = Trace(TextCommitOutcome.Unexpected) };
        }

        var commands = new List<Command>();
        if (CancelTextTimer() is { } cancel)
        {
            commands.Add(cancel);
        }

        // The text that the field opened with is no change, as it is or without its outer spaces, also when the registry has a longer name.
        if ((IsCurrentValue(commit.Field, text.TileId, commit.Value) || IsCurrentValue(commit.Field, text.TileId, value))
            && !IsWriting(commit.Field, text.TileId))
        {
            return Accept(osk, commit.Field, commands) with { TextCommit = Trace(TextCommitOutcome.Unchanged) };
        }

        if (TextFieldRules.Accept(commit.Field, value) is not { } accepted)
        {
            _osk = osk with { Text = text with { Stage = TextStage.Typing } };
            return new OrchestratorResult(commands, null)
            {
                TextCommit = Trace(TextCommitOutcome.TextTooLong),
                TextMessages = [new TextResult(osk.ShowId, false, SettingErrorCode.TextTooLong)],
                TextResultTrace = new TextResultTrace(commit.Field, osk.ShowId, false, SettingErrorCode.TextTooLong),
            };
        }

        PreferenceChange change = commit.Field == OskTextField.UserName
            ? new UserNamePreference(accepted)
            : new TileTitlePreference(text.TileId!, accepted);
        var write = Write(commit.ChangeId, change, osk.ShowId);
        _osk = osk with { Text = text with { Stage = TextStage.Saving } };
        commands.Add(write);
        return new OrchestratorResult(commands, null) { TextCommit = Trace(TextCommitOutcome.Writing) };
    }

    /// <summary>The value is in place: <c>textResult{ok}</c>, then the keyboard closes and <see cref="CloseText"/> says <c>accepted</c>.</summary>
    private OrchestratorResult Accept(OskSession osk, OskTextField field, List<Command> commands)
    {
        _textAccepted = osk.ShowId;
        var closed = CloseOsk(OskReasons.Done, restoreRouting: true, OskCloseAction.Done);
        return closed with
        {
            Commands = [.. commands, .. closed.Commands],
            TextMessages = [new TextResult(osk.ShowId, true, null)],
            TextResultTrace = new TextResultTrace(field, osk.ShowId, true, null),
        };
    }

    /// <summary>A write of a field failed while its keyboard is open: the keyboard and the typed text stay, and "Gotowe" writes again.</summary>
    private OrchestratorResult FailField(OskSession osk, TextSession text)
    {
        _osk = osk with { Text = text with { Stage = TextStage.Typing } };
        return OrchestratorResult.None with
        {
            TextMessages = [new TextResult(osk.ShowId, false, SettingErrorCode.PreferencesWriteFailed)],
            TextResultTrace = new TextResultTrace(text.Field, osk.ShowId, false, SettingErrorCode.PreferencesWriteFailed),
        };
    }

    // The effective value: a tile without a name of its own shows the one of the registry, so the same text is no change, and an empty one removes a name.
    private bool IsCurrentValue(OskTextField field, string? tileId, string value) => field switch
    {
        OskTextField.UserName => value == _preferences.UserName,
        _ => value.Length == 0
            ? !_preferences.Tiles.TryGetValue(tileId!, out var tile) || tile.Title is null
            : value == TitleOf(_appsById[tileId!]),
    };

    private bool IsWriting(OskTextField field, string? tileId) => _settingWrites.Values.Any(write => field switch
    {
        OskTextField.UserName => write.Change is UserNamePreference,
        _ => write.Change is TileTitlePreference title && title.AppId == tileId,
    });

    private OrchestratorResult OnCancelText(CancelText intent) =>
        _osk is { Text: not null } osk && osk.ShowId == intent.ShowId
            ? CloseOsk(OskReasons.CancelText, restoreRouting: true)
            : OrchestratorResult.None;

    private OrchestratorResult OnTextTyped(TextTyped intent) =>
        _osk is { Text: not null } osk && osk.ShowId == intent.ShowId
            ? new OrchestratorResult([new FocusOskDone(NextCmdId(), osk.ShowId)], null)
            : OrchestratorResult.None;

    private CancelTimer? CancelTextTimer()
    {
        if (_textTimerId == 0)
        {
            return null;
        }

        var cancel = new CancelTimer(NextCmdId(), _textTimerId);
        _textTimerId = 0;
        return cancel;
    }

    /// <summary>
    /// Runs at the end of each step: a keyboard of a field that was open before it and is closed now sends one <see cref="TextClose"/> (E01-REQ-12),
    /// <c>accepted</c> only after a write or a value that is there. Every way of closing goes through here.
    /// </summary>
    private OrchestratorResult CloseText(OrchestratorResult result, long? openBefore)
    {
        var accepted = _textAccepted;
        _textAccepted = 0;
        if (openBefore is not { } showId || _osk?.ShowId == showId)
        {
            return result;
        }

        if (CancelTextTimer() is { } cancel)
        {
            result = result with { Commands = [.. result.Commands, cancel] };
        }

        var reason = accepted == showId ? TextCloseReason.Accepted : TextCloseReason.Cancelled;
        return result with { TextMessages = [.. result.TextMessages, new TextClose(showId, reason)] };
    }

    private string TitleOf(AppState app) => _preferences.TitleOf(app.AppId, app.Title);
}
