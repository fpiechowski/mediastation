using System;
using MediaStation.Core.Input;

namespace MediaStation.App.Platform.Input;

/// <summary>Result of recomputing the cursor clip: no change, a change that was applied, or a failure to report.</summary>
internal enum ClipOutcome
{
    /// <summary>The clip is unchanged: the same rectangle, already released, or a failure that was already reported.</summary>
    Unchanged,

    /// <summary>The clip was applied, moved to a new rectangle or released.</summary>
    Changed,

    /// <summary>A <c>GetWindowRect</c> or <c>ClipCursor</c> failure (once per transition into failure); the clip is released and the caller reports an entry.</summary>
    Failed,
}

/// <summary>
/// Measurement of the on-screen keyboard window (AD-8, "Ważny prostokąt"): <paramref name="Rectangle"/> from <c>GetWindowRect</c> in physical pixels
/// and the facts without which the rectangle is not a clip: visibility (<c>IsWindowVisible</c>), minimization (<c>IsIconic</c>) and whether the
/// rectangle intersects a monitor (<c>MonitorFromRect</c> with <c>MONITOR_DEFAULTTONULL</c>). <paramref name="CornerInset"/> (ticket 8.22, AD-8 "Narożniki")
/// is how far the cursor clip is drawn in from each side of the rectangle so that its corners lie in the rounded region of the window
/// (<see cref="ClipCornerInset"/>); <c>0</c> when the region cannot be measured.
/// </summary>
internal readonly record struct ClipWindowState(ScreenRectangle Rectangle, bool Visible, bool Minimized, bool OnMonitor, int CornerInset = 0)
{
    /// <summary>The window is visible, not minimized, has a non-zero area and is on a monitor; otherwise there is no clip (DW-22).</summary>
    internal bool IsValid =>
        Visible && !Minimized && OnMonitor && Rectangle.Right > Rectangle.Left && Rectangle.Bottom > Rectangle.Top;

    /// <summary>
    /// The rectangle handed to <c>ClipCursor</c>: <see cref="Rectangle"/> drawn in by <see cref="CornerInset"/> on every side, so no pixel of the clip is
    /// outside the rounded window (a cursor there is over the page underneath). <see cref="Rectangle"/> itself when there is no inset or the narrowed
    /// rectangle would be empty.
    /// </summary>
    internal ScreenRectangle ClipRectangle
    {
        get
        {
            var d = CornerInset;
            if (d <= 0
                || Rectangle.Right - Rectangle.Left <= 2 * d
                || Rectangle.Bottom - Rectangle.Top <= 2 * d)
            {
                return Rectangle;
            }

            return new ScreenRectangle(Rectangle.Left + d, Rectangle.Top + d, Rectangle.Right - d, Rectangle.Bottom - d);
        }
    }
}

/// <summary>
/// State of the cursor confinement (<c>ClipCursor</c>, AD-8) without Win32. On every call (a routing row change, a mouse event, a key) it works out
/// which clip should hold and hands it to the seams: <c>measure</c> (window handle → window state, or <c>null</c> when <c>GetWindowRect</c> fails),
/// <c>readSystemClip</c> (<c>GetClipCursor</c>), <c>apply</c> (rectangle or <c>null</c> → success) and <c>isManaged</c> (the foreground window is ours
/// or managed). The clip holds only when the row is <c>osk</c> with a non-zero <c>clipHwnd</c>, the foreground is ours and the window has a valid
/// rectangle (<see cref="ClipWindowState.IsValid"/>); otherwise it is released, without a change of <c>mode</c>. An applied clip is applied again when
/// the window changed its rectangle (a move, a resize, the variants row) or another process changed the system clip. A failure of the measurement or of
/// <c>ClipCursor</c> releases the clip and is reported once per transition into failure, not on every mouse event. The Input thread is the only owner
/// of the state.
/// <para>
/// Corner inset (ticket 8.22, DW-288): <see cref="Current"/> and the click gate stay the window rectangle, but <c>ClipCursor</c> gets the rectangle narrowed by
/// the corner inset of the measurement (<see cref="ClipWindowState.ClipRectangle"/>), so the cursor never stands in the corners outside the rounded region,
/// where a move goes to the page underneath. A change of the inset alone applies the clip again.
/// </para>
/// <para>
/// Parking (ticket 8.15, AD-8, R14): when the row leaves <c>osk</c> for a row with a blocked pointer (<see cref="PointerPark.ParksOnLeave"/>) and the cursor
/// stands in the rectangle the clip held, the gate moves it to the park point after the release (<c>SetCursorPos</c> is trimmed to the clip the system holds,
/// so a move before the release would stay in the window); the cursor would otherwise sit over the page under the closed keyboard and wake the hover of the
/// card there. The gate moves nothing when the clip was never held in the row, when a foreign window is on top, when the release failed or when a seam
/// fails. The first clip of the next <c>osk</c> puts the cursor back where it came from, before <c>ClipCursor</c>, if nobody moved it from the park point
/// (within 1 px) in the meantime and the point lies in the new rectangle. A gate without cursor seams never parks.
/// </para>
/// <para>
/// Neither the park nor the restore moves the cursor inside a <c>WH_MOUSE_LL</c> callback (<c>inPointerHook</c>): the event the callback passes on is
/// applied after it returns and puts the cursor back at the event's point, over the card. The gate keeps the work pending, asks for a sync outside the
/// callback (<c>requestSync</c>, a short one-shot timer of the Input thread) and does it on the next call that is not a mouse event; on reopen the clip waits for
/// that call too, so the restore still comes before <c>ClipCursor</c>. Without <c>requestSync</c>, or when the request fails, the gate acts at once.
/// </para>
/// <para>
/// While the first clip of a stretch waits (ticket 8.20) <see cref="Current"/> stays <c>null</c>, so <see cref="ClickGate"/> is the measured keyboard
/// rectangle: the click gate of the policy needs a rectangle to swallow a press outside the window, and the press at the park point is the first event
/// of a reopened keyboard. The wait happens only when the restore will really move the cursor (the point of the mouse event is within 1 px of the park
/// point and the point it came from lies in the new rectangle) and lasts at most <see cref="RestoreDeferralLimitMs"/>; otherwise the gate forgets the
/// restore without moving the cursor and clips at once, as when the cursor was moved. A window without a valid measured rectangle has no wait and no
/// click gate (AD-8, "Ważny prostokąt").
/// </para>
/// </summary>
internal sealed class ClipCursorGate
{
    private readonly Func<long, ClipWindowState?> _measure;
    private readonly Func<ScreenRectangle?> _readSystemClip;
    private readonly Func<ScreenRectangle?, bool> _apply;
    private readonly Func<bool> _isManaged;
    private readonly Func<ScreenPoint?>? _readCursor;
    private readonly Func<ScreenPoint, bool>? _moveCursor;
    private readonly Func<ScreenRectangle, ScreenPoint?>? _parkPointOf;
    private ScreenRectangle? _expectedSystemClip;

    // The rectangle really handed to ClipCursor (the window rectangle narrowed by the corner inset), so a change of the inset alone applies the clip again.
    private ScreenRectangle? _appliedClip;
    private bool _failing;
    private bool _releasePending;

    // The rectangle the clip held in the current osk stretch, and the epoch of its row: what "the cursor stands in the keyboard" is measured against when
    // the row leaves osk. It outlives a release inside the stretch (the window can hide before the new row arrives) and is dropped on any other row.
    private ScreenRectangle? _oskRectangle;
    private long _oskEpoch;

    // A parked cursor: where it was put and where it came from, until the next clip of osk (or any other first clip) decides about the restore.
    private ScreenPoint? _parkedAt;
    private ScreenPoint? _cameFrom;

    // The keyboard rectangle the clip is waiting with for the restore sync, when a mouse-hook call deferred it (ticket 8.20), and when the wait began.
    private ScreenRectangle? _deferredGate;
    private long? _deferredSince;

    // A park that a mouse-hook call left for the next call outside the hook (the keyboard rectangle), and whether that sync was already requested.
    private ScreenRectangle? _pendingPark;
    private bool _syncRequested;
    private readonly Func<bool>? _requestSync;
    private readonly Func<long> _nowMs;

    /// <summary>How far from the park point a cursor may be and still count as untouched since the park (a rounding of the position, not a move).</summary>
    private const int RestoreTolerancePx = 1;

    /// <summary>
    /// The longest a clip waits inside the mouse hook for the restore sync (ticket 8.20): the timer is set to 10 ms and the system rounds it up to about 16 ms,
    /// so this is a few of its periods and still less than a person takes to react. After it the restore is forgotten without a move and the clip is applied.
    /// </summary>
    internal const long RestoreDeferralLimitMs = 100;

    internal ClipCursorGate(
        Func<long, ClipWindowState?> measure,
        Func<ScreenRectangle?> readSystemClip,
        Func<ScreenRectangle?, bool> apply,
        Func<bool>? isManaged = null,
        Func<ScreenPoint?>? readCursor = null,
        Func<ScreenPoint, bool>? moveCursor = null,
        Func<ScreenRectangle, ScreenPoint?>? parkPointOf = null,
        Func<bool>? requestSync = null,
        Func<long>? nowMs = null)
    {
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentNullException.ThrowIfNull(readSystemClip);
        ArgumentNullException.ThrowIfNull(apply);

        _measure = measure;
        _readSystemClip = readSystemClip;
        _apply = apply;
        _isManaged = isManaged ?? (() => true);
        _readCursor = readCursor;
        _moveCursor = moveCursor;
        _parkPointOf = parkPointOf;
        _requestSync = requestSync;
        _nowMs = nowMs ?? (() => Environment.TickCount64);
    }

    /// <summary>The current clip rectangle (the window, not narrowed by the corner inset, ticket 8.22), or <c>null</c> when the cursor is not confined.</summary>
    internal ScreenRectangle? Current { get; private set; }

    /// <summary>
    /// The rectangle the click gate (<see cref="InputPolicy.OnPointer"/>) judges a press against (ticket 8.20): <see cref="Current"/>, or the measured keyboard
    /// rectangle while the first clip of the stretch waits for the restore sync, when <see cref="Current"/> is still <c>null</c>. Without it the press that
    /// opens the stretch would pass to the page under a window whose rectangle is valid. It is recomputed by every <see cref="Apply"/> and is <c>null</c>
    /// when there is no valid measured rectangle.
    /// </summary>
    internal ScreenRectangle? ClickGate => Current ?? _deferredGate;

    /// <summary>
    /// Recomputes the clip for a routing row (AD-8). A row without <c>clipHwnd</c> and a foreign window on top release the clip without a measurement;
    /// a <c>GetWindowRect</c> failure releases it and reports; an invalid window (hidden, minimized, empty, off every monitor) releases it without a
    /// report, and when it becomes valid the next call applies the clip. A change of the window rectangle or of the system clip applies the clip again.
    /// <paramref name="inPointerHook"/> is a call from the <c>WH_MOUSE_LL</c> callback; <paramref name="eventPoint"/> is the point of that mouse event
    /// (<c>MSLLHOOKSTRUCT.pt</c>, ticket 8.20), which decides whether a restore of the cursor that waits for the sync is still due: the cursor position read
    /// in the callback is the one before the event. The hub always passes it. A hook call without it does not judge and defers as before 8.20 (the wait is
    /// still bounded by <see cref="RestoreDeferralLimitMs"/>).
    /// </summary>
    internal ClipOutcome Apply(InputRouting routing, bool inPointerHook = false, ScreenPoint? eventPoint = null)
    {
        ArgumentNullException.ThrowIfNull(routing);
        _deferredGate = null;

        // A call outside the mouse hook is the sync a deferred park or restore asked for (or does its work anyway): a later deferral asks again.
        // The wait for that sync ends with it, whatever the call then finds (a window that is not valid yet only releases): the next wait measures its own 100 ms.
        if (!inPointerHook)
        {
            _syncRequested = false;
            _deferredSince = null;
        }

        // A new osk row (another epoch) is a new stretch: a rectangle held for the previous one is not this row's keyboard.
        if (routing.Mode == InputMode.Osk && routing.Epoch != _oskEpoch)
        {
            _oskRectangle = null;
        }

        if (PointerClip.WindowOf(routing) is not { } handle)
        {
            _failing = false;
            var leaving = routing.Mode == InputMode.Osk ? null : _oskRectangle ?? _pendingPark;
            _pendingPark = null;
            if (routing.Mode != InputMode.Osk)
            {
                _oskRectangle = null;

                // A wait for the restore sync ends with the stretch; the next stretch measures its own 100 ms (the park itself is kept, DW-277).
                _deferredSince = null;
            }

            var released = Release();
            if (leaving is { } keyboard && PointerPark.ParksOnLeave(routing) && !_releasePending && _isManaged())
            {
                if (inPointerHook && Defer())
                {
                    _pendingPark = keyboard;
                }
                else
                {
                    Park(keyboard);
                }
            }

            return released;
        }

        // The keyboard is back before a deferred park ran: the cursor is in it on purpose.
        _pendingPark = null;

        // A foreign window (Alt+Tab, UAC): a physical mouse over it must not be locked in the keyboard rectangle. This is not a failure.
        if (!_isManaged())
        {
            _failing = false;
            return Release();
        }

        if (_measure(handle) is not { } state)
        {
            return FailMeasure();
        }

        if (!state.IsValid)
        {
            _failing = false;
            return Release();
        }

        var rectangle = state.Rectangle;
        var clip = state.ClipRectangle;
        if (Current == rectangle && _appliedClip == clip && SystemClipUnchanged())
        {
            // The clip still holds for this row (a new epoch with the same window): the stretch keeps its rectangle for the park on leaving.
            _oskRectangle = rectangle;
            _oskEpoch = routing.Epoch;
            return ClipOutcome.Unchanged;
        }

        // The first clip after a park: the cursor goes back before ClipCursor, which would otherwise pull it from the monitor corner into the window corner.
        // Inside a mouse event the clip waits for the requested sync, so the restore is not undone by the event and still comes before ClipCursor.
        if (Current is null)
        {
            if (inPointerHook && _parkedAt is not null && CanDefer)
            {
                // Ticket 8.20: the clip waits only when the restore is going to happen, and not for long. Otherwise the press that opens the stretch would be
                // judged against no rectangle at all and would pass to the page under a valid window.
                if (!RestoreStillDue(rectangle, eventPoint) || DeferralExpired())
                {
                    ForgetPark();
                }
                else if (Defer())
                {
                    _deferredSince ??= _nowMs();
                    _deferredGate = rectangle;
                    return ClipOutcome.Unchanged;
                }
                else
                {
                    RestoreCursor(rectangle);
                }
            }
            else
            {
                RestoreCursor(rectangle);
            }
        }

        if (!_apply(clip))
        {
            return FailApply();
        }

        _failing = false;
        _releasePending = false;
        Current = rectangle;
        _appliedClip = clip;
        _oskRectangle = rectangle;
        _oskEpoch = routing.Epoch;

        // What the system really holds (it may trim the rectangle to the screen), so the next event does not apply the clip forever.
        _expectedSystemClip = _readSystemClip() ?? clip;
        return ClipOutcome.Changed;
    }

    /// <summary>
    /// Releases the clip when it was applied; a row without a clip does not call <c>ClipCursor(null)</c> a second time. When the system no longer holds the
    /// clip we applied (another application put its own clip in place, or the system lifted it), the clip is forgotten without <c>ClipCursor(null)</c>: InputHub
    /// only confines the cursor to the keyboard (AD-8) and must not lift a clip it does not own. A release that fails is tried again on the next call that
    /// releases, so the cursor cannot stay confined to a stale rectangle; it is reported once per transition into failure.
    /// </summary>
    internal ClipOutcome Release()
    {
        if (Current is null && !_releasePending)
        {
            return ClipOutcome.Unchanged;
        }

        Current = null;
        _appliedClip = null;
        if (_expectedSystemClip is { } expected && _readSystemClip() is { } system && system != expected)
        {
            _expectedSystemClip = null;
            _releasePending = false;
            return ClipOutcome.Changed;
        }

        if (_apply(null))
        {
            _expectedSystemClip = null;
            _releasePending = false;
            return ClipOutcome.Changed;
        }

        var already = _releasePending;
        _releasePending = true;
        return already ? ClipOutcome.Unchanged : ClipOutcome.Failed;
    }

    /// <summary>
    /// Release on shutdown: calls <c>ClipCursor(null)</c> unconditionally, because the cache may have drifted from the real clip; <c>false</c> means
    /// the caller reports a failure.
    /// </summary>
    internal bool ForceRelease()
    {
        Current = null;
        _appliedClip = null;
        _deferredGate = null;
        _deferredSince = null;
        _oskRectangle = null;
        _expectedSystemClip = null;
        var released = _apply(null);
        _releasePending = !released;
        return released;
    }

    /// <summary>
    /// Moves the cursor to the park point when it stands in the keyboard rectangle and remembers where it came from; any failure (a seam that returns
    /// nothing, that fails or that throws) leaves the cursor and the state as they were, without a report.
    /// </summary>
    private void Park(ScreenRectangle keyboard)
    {
        ForgetPark();
        if (_readCursor is null || _moveCursor is null || _parkPointOf is null)
        {
            return;
        }

        try
        {
            // A park point inside the keyboard (a window in the monitor corner) would leave the cursor over the same page.
            if (_readCursor() is not { } at
                || !keyboard.Contains(at.X, at.Y)
                || _parkPointOf(keyboard) is not { } park
                || keyboard.Contains(park.X, park.Y))
            {
                return;
            }

            if (_moveCursor(park))
            {
                _parkedAt = park;
                _cameFrom = at;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The cursor stays where it is; a keyboard that closed over a hover is no reason to fail the clip.
        }
    }

    /// <summary>
    /// Puts the cursor back where the park took it from, once, when it still stands at the park point and that point lies in the new keyboard rectangle; a
    /// cursor that was moved in the meantime stays where the user put it, and a point outside the window (it moved or another monitor) is not a way back.
    /// The decision is made at the first clip after the park, whatever it finds.
    /// </summary>
    private void RestoreCursor(ScreenRectangle keyboard)
    {
        if (_parkedAt is not { } parked || _cameFrom is not { } origin)
        {
            return;
        }

        ForgetPark();
        try
        {
            if (WayBackHolds(_readCursor?.Invoke(), parked, origin, keyboard))
            {
                _moveCursor?.Invoke(origin);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The clip goes on without the restore.
        }
    }

    /// <summary>The restore rule in one place: the cursor is still at the park point (within the tolerance) and the point it came from lies in the keyboard rectangle.</summary>
    private static bool WayBackHolds(ScreenPoint? cursor, ScreenPoint parked, ScreenPoint origin, ScreenRectangle keyboard) =>
        cursor is { } at
        && Math.Abs(at.X - parked.X) <= RestoreTolerancePx
        && Math.Abs(at.Y - parked.Y) <= RestoreTolerancePx
        && keyboard.Contains(origin.X, origin.Y);

    /// <summary>
    /// Whether the restore deferred inside the mouse hook will really move the cursor, judged by the point of the event, because the cursor position the
    /// callback reads is the one before the event (ticket 8.20). A call without the event point does not judge: the restore is due, as it was before.
    /// </summary>
    private bool RestoreStillDue(ScreenRectangle keyboard, ScreenPoint? eventPoint) =>
        eventPoint is null || (_parkedAt is { } parked && _cameFrom is { } origin && WayBackHolds(eventPoint, parked, origin, keyboard));

    /// <summary>The wait for the restore sync has lasted <see cref="RestoreDeferralLimitMs"/> or more: the timer did not come (the Input thread is busy) and the clip must not wait for it.</summary>
    private bool DeferralExpired() => _deferredSince is { } since && _nowMs() - since >= RestoreDeferralLimitMs;

    /// <summary>Drops the park and the deferral without a move: the decision about the restore is made.</summary>
    private void ForgetPark()
    {
        _parkedAt = null;
        _cameFrom = null;
        _deferredSince = null;
    }

    /// <summary>
    /// Asks for a sync outside the mouse hook for a deferred park or restore, once until the next call outside the hook; <c>false</c> (no seam, no cursor
    /// seams, a failed or throwing request) means the caller acts at once.
    /// </summary>
    private bool Defer()
    {
        if (_requestSync is not { } requestSync || !CanDefer)
        {
            return false;
        }

        if (_syncRequested)
        {
            return true;
        }

        try
        {
            _syncRequested = requestSync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _syncRequested = false;
        }

        return _syncRequested;
    }

    /// <summary>Whether the gate has the seams to defer a park or a restore to a sync outside the mouse hook.</summary>
    private bool CanDefer => _requestSync is not null && _readCursor is not null && _moveCursor is not null && _parkPointOf is not null;

    /// <summary>Whether the system holds the clip we applied; an unreadable system clip is not a reason to apply it again.</summary>
    private bool SystemClipUnchanged() => _readSystemClip() is not { } system || system == _expectedSystemClip;

    private ClipOutcome FailMeasure()
    {
        // The failure itself is the report; a release that fails here is retried like any other (see Release).
        if (Current is not null || _releasePending)
        {
            Release();
        }

        return ReportOnce();
    }

    private ClipOutcome FailApply()
    {
        Current = null;
        _appliedClip = null;
        _expectedSystemClip = null;

        // The release is part of the failure: a clip that failed to apply must not hold the cursor anyway.
        _apply(null);
        return ReportOnce();
    }

    /// <summary>Reports only on the transition into failure: later mouse events with the same failure do not flood the log.</summary>
    private ClipOutcome ReportOnce()
    {
        var already = _failing;
        _failing = true;
        return already ? ClipOutcome.Unchanged : ClipOutcome.Failed;
    }
}
