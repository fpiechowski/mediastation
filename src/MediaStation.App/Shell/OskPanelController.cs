using System;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.App.Shell;

/// <summary>Why an Action of the on-screen keyboard was not applied (<c>reason</c> of the <c>oskActionDropped</c> log entry).</summary>
public static class OskDropReasons
{
    /// <summary>The panel is closed (before the first show or after <see cref="HideOsk"/>).</summary>
    public const string Closed = "closed";

    /// <summary>The Action belongs to another show than the current one.</summary>
    public const string StaleShowId = "staleShowId";

    /// <summary>The Action is older than <see cref="ActionAge.MaxMs"/>.</summary>
    public const string Stale = "stale";
}

/// <summary>
/// Result of <see cref="OskPanelController.Deliver"/>, <see cref="OskPanelController.Pointer"/> and <see cref="OskPanelController.Tick"/>: either the
/// <see cref="Step"/> the panel took, or the <see cref="DropReason"/>. <see cref="FromHold"/> says the step is the long click of the cursor (the button held
/// past the threshold, AD-9, ticket 8.16) and not what the message itself would mean; the log names it <see cref="OskPointerKind.Hold"/>.
/// </summary>
public readonly record struct OskDelivery(OskStep Step, string? DropReason, bool FromHold = false)
{
    public bool Applied => DropReason is null;
}

/// <summary>The kind of a mouse message the window of the keyboard hands to the panel.</summary>
public enum OskPointerKind
{
    /// <summary>The cursor moved (or WPF said so: see <see cref="OskPanelController.Pointer"/>).</summary>
    Move,

    /// <summary>The left button went down.</summary>
    Down,

    /// <summary>The left button went up.</summary>
    Up,

    /// <summary>The cursor left the window (<c>MouseLeave</c>): the hold of the button ends and a click in progress is cancelled.</summary>
    Leave,

    /// <summary>
    /// Never raised by the window; the <c>event</c> of the log entry of a step the hold of the button took (the long click, a deletion of the series), whether
    /// it came from the timer or from the release that found the threshold already passed (AD-9, ticket 8.16).
    /// </summary>
    Hold,
}

/// <summary>
/// One mouse message of the keyboard window (AD-9, "Wskaźnik"): <paramref name="X"/>, <paramref name="Y"/> is the cursor position on the screen in pixels (only
/// compared with the previous one, so any consistent unit does) and <paramref name="Key"/> the key under the cursor from the window's hit test, or <c>null</c>
/// over the gap between keys and the panel's padding. <paramref name="LeftButtonDown"/> is the state of the left button when the message was raised (WPF
/// <c>e.LeftButton == Pressed</c>): a <see cref="OskPointerKind.Move"/> with the button up means the release happened where the window did not see it (DW-246).
/// </summary>
public readonly record struct OskPointerEvent(OskPointerKind Kind, int X, int Y, OskKey? Key, bool LeftButtonDown);

/// <summary>
/// State of the on-screen keyboard that does not need a window (AD-9, AD-16): whether a show is open, which <c>showId</c> it has and the panel model.
/// It decides which Actions reach the panel: one of another <c>showId</c>, one older than the shell bridge threshold (<see cref="ActionAge"/>) and any
/// after <see cref="HideOsk"/> are rejected, so a late or repeated key can never type a character. Not thread-safe: the window thread calls it, in
/// the FIFO order of the commands. It also measures the hold of the left button (AD-8, "Przytrzymanie w `osk`", ticket 8.16): the thresholds are
/// <c>timing.longPressMs</c> and <c>timing.repeatIntervalMs</c> of the loaded <c>input.json</c>, the time comes in with every call (<c>nowMs</c>, the scale of
/// <see cref="Action.TsMono"/>), and the window arms a one-shot timer for <see cref="HoldDeadlineMs"/>, so these rules need no clock and no window.
/// </summary>
public sealed class OskPanelController
{
    private readonly OskPanelModel _model = new();
    private readonly int _longPressMs;
    private readonly int _repeatIntervalMs;
    private (int X, int Y)? _lastPosition;
    private OskKey? _pressed;
    private long _pressedAtMs;
    private bool _clickSpent;
    private Hold? _hold;

    /// <param name="longPressMs"><c>timing.longPressMs</c>: how long the button is held before the long click.</param>
    /// <param name="repeatIntervalMs"><c>timing.repeatIntervalMs</c>: the step of the series of "Usuń" after the long click.</param>
    public OskPanelController(int longPressMs, int repeatIntervalMs)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(longPressMs);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(repeatIntervalMs);

        _longPressMs = longPressMs;
        _repeatIntervalMs = repeatIntervalMs;
    }

    /// <summary>
    /// The hold of the left button on one key: <see cref="Key"/> is where it was pressed, <see cref="DownMs"/> when, <see cref="NextMs"/> the next term (the
    /// threshold, then the next deletion of the series) and <see cref="Fired"/> whether the long click already happened.
    /// </summary>
    private sealed record Hold(OskKey Key, long DownMs, long NextMs, bool Fired);

    /// <summary>The <c>showId</c> of the open show, or <c>null</c> when the panel is closed.</summary>
    public long? ShowId { get; private set; }

    /// <summary>The key with the focus (the <c>focus-pill</c>).</summary>
    public OskKey Focus => _model.Focus;

    /// <summary>
    /// Whether the open show has no target, so the window draws the hint line (AD-9, "Wskazówka bez pola"). The panel state, not the layout: the hint is no key,
    /// so <see cref="OskPanelModel.CanPoint"/> never takes it and the focus never reaches it.
    /// </summary>
    public bool Hint { get; private set; }

    /// <summary>
    /// Whether the strip of the hint stays reserved: <c>true</c> for the whole show that opened without a target, also after <see cref="ClearHint"/> (DW-300). The window
    /// keeps its height then, so the cursor clip, a rectangle inside the window (AD-8, "Ważny prostokąt"), does not shrink with it and the cursor stays where it was.
    /// </summary>
    public bool HintSlot { get; private set; }

    /// <summary>What the window draws now: the layer, the focus, the variants row when one is open, the hint of a keyboard without a field and the strip reserved for it.</summary>
    public OskView View => _model.View with { Hint = Hint, HintSlot = HintSlot };

    /// <summary>
    /// Opens a show: the letters layer with the focus on the first letter and no variants row, and the new <paramref name="showId"/> replaces any previous one.
    /// <paramref name="hint"/> is <c>true</c> for a show without a target (<see cref="OskTargetKind.None"/>). <paramref name="extraRow"/>,
    /// <paramref name="length"/>, <paramref name="limit"/> and <paramref name="language"/> are those of a field of the Shell (<see cref="OskPanelModel.Reset"/>).
    /// </summary>
    public void Show(long showId, bool hint = false, OskExtraRow extraRow = OskExtraRow.None, int length = 0, int limit = int.MaxValue, SettingsLanguage language = SettingsLanguage.Pl)
    {
        ShowId = showId;
        Hint = hint;
        HintSlot = hint;
        _model.Reset(extraRow, length, limit, language);
        ResetPointer();
    }

    /// <summary>A physical keyboard typed into the field of the show (AD-27): the focus goes to "Gotowe". <c>false</c> for another or no open show.</summary>
    public bool FocusDone(long showId)
    {
        if (ShowId != showId)
        {
            return false;
        }

        _model.FocusDone();
        return true;
    }

    /// <summary>
    /// The show of <paramref name="showId"/> got a target (<see cref="SetOskTarget"/>): the hint goes, and nothing else changes, so the focus stays on the same
    /// key and no click or hold in progress is lost; the strip of the hint stays (<see cref="HintSlot"/>) until the show ends. <c>false</c> for another or no open show, and when there was no hint.
    /// </summary>
    public bool ClearHint(long showId)
    {
        if (ShowId != showId || !Hint)
        {
            return false;
        }

        Hint = false;
        return true;
    }

    /// <summary>Closes the show of <paramref name="showId"/>; any other <c>showId</c> is ignored (<c>false</c>), so a late hide cannot close a newer show.</summary>
    public bool Hide(long showId)
    {
        if (ShowId != showId)
        {
            return false;
        }

        ShowId = null;
        Hint = false;
        HintSlot = false;
        ResetPointer();
        return true;
    }

    /// <summary>
    /// Offers one mouse message of the window to the panel (AD-9, "Wskaźnik"); <paramref name="nowMs"/> is on the clock of <see cref="Tick"/>. Closed panel:
    /// ignored. The first message after a show only sets the position base and moves no focus, whatever caused it (also the clip that put the cursor at the edge of
    /// the window). After it the focus follows the cursor only when the position differs from the previous one, so a <c>MouseEnter</c> or a move that WPF raises when
    /// the layout changes under a still cursor moves nothing. A press is remembered with its key; the release on the same key is the click and acts like OK
    /// <c>press</c> (focus, then the key), a release on another key or outside any key cancels it. A click does not depend on the position base.
    /// <para>
    /// The hold (AD-8, "Przytrzymanie w `osk`", ticket 8.16): a press on a key the panel takes (<see cref="OskPanelModel.CanPoint"/>) arms the threshold. A move to
    /// another key or a gap disarms it, and the release on the pressed key before the threshold still clicks; back on the pressed key with the button down the
    /// threshold counts again from the press. Past the threshold the held button is the long click: <see cref="Tick"/> takes it at the threshold, or the release
    /// on the pressed key does when it comes first (the timer is late, or the cursor came back); from then on the release is no click, so "Gotowe" held past the
    /// threshold never closes the keyboard. A key the cursor can no longer act on (the remote opened the variants row or switched the layer) ends the hold.
    /// <see cref="OskPointerKind.Leave"/> ends the hold and cancels the click in progress, and so does a <see cref="OskPointerKind.Move"/> with the button up
    /// (<see cref="OskPointerEvent.LeftButtonDown"/>, DW-246).
    /// </para>
    /// </summary>
    public OskDelivery Pointer(OskPointerEvent pointer, long nowMs)
    {
        if (ShowId is null)
        {
            return new OskDelivery(default, OskDropReasons.Closed);
        }

        if (pointer.Kind == OskPointerKind.Leave)
        {
            _hold = null;
            _pressed = null;
            return new OskDelivery(OskStep.Nothing, null);
        }

        var position = (pointer.X, pointer.Y);
        var previous = _lastPosition;
        _lastPosition = position;
        switch (pointer.Kind)
        {
            case OskPointerKind.Move:
                // A move with the button up says the press is over although no release came to the window (the button went up outside it, over a window that took the
                // mouse, or the cursor left without MouseLeave, DW-246): the release over a key afterwards is not a click on it. The hold and a long click that
                // already happened end with it; the next press starts clean.
                if (!pointer.LeftButtonDown)
                {
                    _pressed = null;
                    _hold = null;
                    _clickSpent = false;
                }

                // The hold belongs to the key it started on: the cursor over another key or a gap ends it (the shaking inside the key does not, DW-245).
                if (_hold is { } held && pointer.Key != held.Key)
                {
                    _hold = null;
                }
                else if (_hold is null && !_clickSpent && _pressed is { } pressed && pointer.Key == pressed && _model.CanPoint(pressed))
                {
                    // Back on the pressed key with the button still down and no long click yet (a gyro that drifted over the edge, review of 8.16): the
                    // threshold counts again from the press, so a hold past it is the long click and "Gotowe" never closes from a hold.
                    _hold = new Hold(pressed, _pressedAtMs, _pressedAtMs + _longPressMs, Fired: false);
                }

                return new OskDelivery(
                    previous is { } last && last != position && pointer.Key is { } over ? _model.PointAt(over) : OskStep.Nothing,
                    null);
            case OskPointerKind.Down:
                // The key is remembered even when the panel cannot act on it: with the variants row open a click on a key outside the row closes the row.
                _pressed = pointer.Key;
                _pressedAtMs = nowMs;
                _clickSpent = false;
                _hold = pointer.Key is { } key && _model.CanPoint(key)
                    ? new Hold(key, nowMs, nowMs + _longPressMs, Fired: false)
                    : null;
                return new OskDelivery(OskStep.Nothing, null);
            case OskPointerKind.Up:
                return Release(pointer, nowMs);
            default:
                return new OskDelivery(OskStep.Nothing, null);
        }
    }

    /// <summary>
    /// The release of the left button: no click after the long click; on the pressed key past the threshold the long click itself (the timer did not run yet, or
    /// the cursor left the key and came back while the button was down), so the release is never a click from a hold; a click otherwise.
    /// </summary>
    private OskDelivery Release(OskPointerEvent pointer, long nowMs)
    {
        var pressed = _pressed;
        var spent = _clickSpent;
        _pressed = null;
        _hold = null;
        _clickSpent = false;
        if (spent)
        {
            return new OskDelivery(OskStep.Nothing, null);
        }

        if (pressed is { } held && pointer.Key == held && nowMs - _pressedAtMs >= _longPressMs && _model.CanPoint(held))
        {
            if (nowMs - _pressedAtMs >= InputPolicy.MaxRepeatHoldMs)
            {
                // The hold outlived its limit without a step; its release is no click either.
                return new OskDelivery(OskStep.Nothing, null);
            }

            var step = FireLongClick(new Hold(held, _pressedAtMs, _pressedAtMs + _longPressMs, Fired: false), nowMs);
            _hold = null;
            return new OskDelivery(step, null, FromHold: true);
        }

        return new OskDelivery(
            pressed is { } start && pointer.Key == start ? _model.Click(start) : OskStep.Nothing,
            null);
    }

    private void ResetPointer()
    {
        _lastPosition = null;
        _pressed = null;
        _clickSpent = false;
        _hold = null;
    }

    /// <summary>
    /// When the window has to call <see cref="Tick"/> next, on the clock of <c>nowMs</c>: the threshold of a held button, or the next deletion of the series on
    /// "Usuń" (never later than <see cref="InputPolicy.MaxRepeatHoldMs"/> from the press, where the series ends); <c>null</c> when nothing waits.
    /// </summary>
    public long? HoldDeadlineMs => ShowId is not null && _hold is { } hold ? Math.Min(hold.NextMs, hold.DownMs + InputPolicy.MaxRepeatHoldMs) : null;

    /// <summary>
    /// The window's timer elapsed (AD-8, "Przytrzymanie w `osk`"): at the threshold the held button takes the long click of its key (the focus goes there, a
    /// letter with variants opens its row, "Usuń" deletes one character and starts the series), and on "Usuń" each term after it deletes one more. A late tick
    /// takes one step and skips the terms it missed, so a busy window thread never makes a burst. Before the deadline, with nothing held and after
    /// <see cref="InputPolicy.MaxRepeatHoldMs"/> from the press it takes no step.
    /// </summary>
    public OskDelivery Tick(long nowMs)
    {
        if (ShowId is null)
        {
            return new OskDelivery(default, OskDropReasons.Closed);
        }

        if (_hold is not { } hold)
        {
            return new OskDelivery(OskStep.Nothing, null);
        }

        if (nowMs - hold.DownMs >= InputPolicy.MaxRepeatHoldMs)
        {
            // The release may have been lost (the secure desktop, a UAC prompt): the series ends without a step, like the grid of InputHub.
            _hold = null;
            return new OskDelivery(OskStep.Nothing, null);
        }

        if (!_model.CanPoint(hold.Key))
        {
            // The remote or the pad opened the variants row or switched the layer under the held key: the cursor can no longer act on it, so the hold ends
            // without a step (review of 8.16).
            _hold = null;
            return new OskDelivery(OskStep.Nothing, null);
        }

        if (nowMs < hold.NextMs)
        {
            return new OskDelivery(OskStep.Nothing, null);
        }

        if (!hold.Fired)
        {
            return new OskDelivery(FireLongClick(hold, nowMs), null, FromHold: true);
        }

        // The series of "Usuń": one deletion for the term that passed, and the terms that were missed are skipped.
        var missed = (nowMs - hold.NextMs) / _repeatIntervalMs;
        _hold = hold with { NextMs = hold.NextMs + ((missed + 1) * _repeatIntervalMs) };
        return new OskDelivery(new OskStep(false, null, null, Delete: true), null, FromHold: true);
    }

    /// <summary>
    /// The long click of <paramref name="hold"/>: it is spent, so the release that follows is no click wherever it falls, and on "Usuń" the series goes on from the
    /// next term after <paramref name="nowMs"/>; on any other key the hold is over.
    /// </summary>
    private OskStep FireLongClick(Hold hold, long nowMs)
    {
        _clickSpent = true;
        var step = _model.LongClick(hold.Key);
        if (hold.Key.Kind == OskKeyKind.Delete)
        {
            var missed = (nowMs - hold.NextMs) / _repeatIntervalMs;
            _hold = hold with { Fired = true, NextMs = hold.NextMs + ((missed + 1) * _repeatIntervalMs) };
        }
        else
        {
            _hold = null;
        }

        return step;
    }

    /// <summary>
    /// Offers one Action of the show <paramref name="showId"/> to the panel. <paramref name="nowMs"/> is on the scale of <see cref="Action.TsMono"/>
    /// (ms since the start of the system), like the bridge's clock.
    /// </summary>
    public OskDelivery Deliver(long showId, Action action, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (ShowId is not { } current)
        {
            return new OskDelivery(default, OskDropReasons.Closed);
        }

        if (current != showId)
        {
            return new OskDelivery(default, OskDropReasons.StaleShowId);
        }

        if (ActionAge.IsStale(nowMs, action.TsMono))
        {
            return new OskDelivery(default, OskDropReasons.Stale);
        }

        return new OskDelivery(_model.Apply(action), null);
    }
}
