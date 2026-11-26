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
/// the window changed its rectangle (a move, a resize, the variants row); when another process changed the system clip the gate forgets its own clip and
/// engages again only by the rule below. A failure of the measurement or of <c>ClipCursor</c> releases the clip and is reported once per transition into
/// failure, not on every mouse event. The Input thread is the only owner of the state.
/// <para>
/// Corner inset (ticket 8.22, DW-288): <see cref="Current"/> and the click gate stay the window rectangle, but <c>ClipCursor</c> gets the rectangle narrowed by
/// the corner inset of the measurement (<see cref="ClipWindowState.ClipRectangle"/>), so the cursor never stands in the corners outside the rounded region,
/// where a move goes to the page underneath. A change of the inset alone applies the clip again.
/// </para>
/// <para>
/// The cursor stays where it was left (ticket 8.23, AD-8, R14): the gate never moves it, on opening or on closing the keyboard. The clip <b>engages</b> only
/// when the cursor is already inside the narrowed rectangle: with the point of the mouse event (<c>MSLLHOOKSTRUCT.pt</c>) in the mouse hook callback, with
/// the <c>readCursor</c> seam (<c>GetCursorPos</c>) outside it. Without the seam, or when the read fails, there is no engagement outside the callback, which
/// is the safe side (the mouse is not confined and the click gate still works). An engaged clip follows the window until the stretch ends; a closing row only
/// releases it. In the callback the gate compares the point with the measurement and nothing else (no <c>WindowFromPoint</c>, no message to the UI thread).
/// </para>
/// <para>
/// The click gate (<see cref="ClickGate"/>) is the measured window rectangle whenever the row is <c>osk</c> with a valid measurement and a managed foreground,
/// engaged or not: a press outside the window is swallowed with its release before the clip engages (R5, R6, ticket 8.18).
/// </para>
/// </summary>
internal sealed class ClipCursorGate
{
    private readonly Func<long, ClipWindowState?> _measure;
    private readonly Func<ScreenRectangle?> _readSystemClip;
    private readonly Func<ScreenRectangle?, bool> _apply;
    private readonly Func<bool> _isManaged;
    private readonly Func<ScreenPoint?>? _readCursor;
    private ScreenRectangle? _expectedSystemClip;

    // The rectangle really handed to ClipCursor (the window rectangle narrowed by the corner inset), so a change of the inset alone applies the clip again.
    private ScreenRectangle? _appliedClip;

    // Two failures, two flags (DW-294). A failed measurement is over with any successful one, valid or not, and a failed ClipCursor is over when a clip applies or
    // the stretch ends (no clipHwnd, a foreign window, an invalid window); a cursor that leaves and enters the window between two failed applies is one failure.
    private bool _measureFailing;
    private bool _applyFailing;
    private bool _releasePending;

    // The measured keyboard window of the last call in an osk row with a valid measurement and a managed foreground, whatever became of the clip.
    private ScreenRectangle? _clickGate;

    internal ClipCursorGate(
        Func<long, ClipWindowState?> measure,
        Func<ScreenRectangle?> readSystemClip,
        Func<ScreenRectangle?, bool> apply,
        Func<bool>? isManaged = null,
        Func<ScreenPoint?>? readCursor = null)
    {
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentNullException.ThrowIfNull(readSystemClip);
        ArgumentNullException.ThrowIfNull(apply);

        _measure = measure;
        _readSystemClip = readSystemClip;
        _apply = apply;
        _isManaged = isManaged ?? (() => true);
        _readCursor = readCursor;
    }

    /// <summary>The current clip rectangle (the window, not narrowed by the corner inset, ticket 8.22), or <c>null</c> when the cursor is not confined.</summary>
    internal ScreenRectangle? Current { get; private set; }

    /// <summary>
    /// The rectangle the click gate (<see cref="InputPolicy.OnPointer"/>) judges a press against (ticket 8.23, AD-8 "Ważny prostokąt"): the measured keyboard
    /// rectangle of the last <see cref="Apply"/> in an <c>osk</c> row with a <c>clipHwnd</c>, a managed foreground and a valid measurement, with or without
    /// the clip engaged and also when <c>ClipCursor</c> failed. It is <c>null</c> otherwise (a row outside <c>osk</c>, a foreign window, a failed or invalid
    /// measurement, a forced release), and then nothing is swallowed (DW-284).
    /// </summary>
    internal ScreenRectangle? ClickGate => _clickGate;

    /// <summary>
    /// What the release that came with the last failure returned (DW-294): <c>true</c> when <c>ClipCursor(NULL)</c> freed the cursor, <c>false</c> when it failed too,
    /// <c>null</c> when no release was part of the failure (a measurement failure with no clip to release). A measurement failure that has to release an applied clip
    /// reports that release like any other, so <c>false</c> says the cursor may still be confined. Read by the caller right after <see cref="Apply"/> returned
    /// <see cref="ClipOutcome.Failed"/>, to put it in the report.
    /// </summary>
    internal bool? LastFailureReleased { get; private set; }

    /// <summary>
    /// Recomputes the clip for a routing row (AD-8). A row without <c>clipHwnd</c> and a foreign window on top release the clip without a measurement;
    /// a <c>GetWindowRect</c> failure releases it and reports; an invalid window (hidden, minimized, empty, off every monitor) releases it without a
    /// report, and when it becomes valid a later call may engage the clip. A change of the window rectangle applies an engaged clip again; a system clip
    /// that is not ours makes the gate forget its own and decide about engagement afresh.
    /// <paramref name="inPointerHook"/> is a call from the <c>WH_MOUSE_LL</c> callback; <paramref name="eventPoint"/> is the point of that mouse event
    /// (<c>MSLLHOOKSTRUCT.pt</c>), the position that decides the engagement there (the position <c>GetCursorPos</c> would read in the callback is the one
    /// before the event). The hub always passes it; a hook call without it does not engage.
    /// </summary>
    internal ClipOutcome Apply(InputRouting routing, bool inPointerHook = false, ScreenPoint? eventPoint = null)
    {
        ArgumentNullException.ThrowIfNull(routing);

        if (PointerClip.WindowOf(routing) is not { } handle)
        {
            EndStretch();
            return Release();
        }

        // A foreign window (Alt+Tab, UAC): a physical mouse over it must not be locked in the keyboard rectangle. This is not a failure.
        if (!_isManaged())
        {
            EndStretch();
            return Release();
        }

        if (_measure(handle) is not { } state)
        {
            _clickGate = null;
            return FailMeasure();
        }

        // Any measurement that succeeds ends a failed one, whether the window is valid or the clip engages (DW-294).
        _measureFailing = false;
        if (!state.IsValid)
        {
            _applyFailing = false;
            _clickGate = null;
            return Release();
        }

        var rectangle = state.Rectangle;
        var clip = state.ClipRectangle;
        _clickGate = rectangle;

        var forgotten = false;
        if (Current is not null)
        {
            if (SystemClipUnchanged())
            {
                if (Current == rectangle && _appliedClip == clip)
                {
                    return ClipOutcome.Unchanged;
                }
            }
            else
            {
                // Another process put its own clip in place: ours is gone, and putting it back would move the cursor by the product. The clip is not
                // released (ClipCursor(null) would lift a clip we do not own); it engages again only when the cursor is inside.
                Forget();
                forgotten = true;
            }
        }

        // The clip engages only with the cursor already inside the narrowed rectangle; an engaged clip follows the window without the check.
        if (Current is null && !CursorInside(clip, inPointerHook, eventPoint))
        {
            // A release that failed earlier is tried again here: the clip it left in the system would hold the cursor in a rectangle this gate no longer tracks.
            var retried = _releasePending ? Release() : ClipOutcome.Unchanged;
            if (retried != ClipOutcome.Unchanged)
            {
                return retried;
            }

            return forgotten ? ClipOutcome.Changed : ClipOutcome.Unchanged;
        }

        if (!_apply(clip))
        {
            return FailApply();
        }

        _applyFailing = false;
        _releasePending = false;
        Current = rectangle;
        _appliedClip = clip;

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

        LastFailureReleased = false;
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
        _clickGate = null;
        _expectedSystemClip = null;
        var released = _apply(null);
        _releasePending = !released;
        if (!released)
        {
            LastFailureReleased = false;
        }

        return released;
    }

    /// <summary>The gate's own clip is gone without a <c>ClipCursor(null)</c>: the system holds somebody else's.</summary>
    private void Forget()
    {
        Current = null;
        _appliedClip = null;
        _expectedSystemClip = null;
        _releasePending = false;
    }

    /// <summary>
    /// Whether the cursor stands in <paramref name="clip"/> (<c>L ≤ x &lt; R</c>, <c>T ≤ y &lt; B</c>): the point of the event inside the mouse hook callback,
    /// the <c>readCursor</c> seam outside it. No point (no event point, no seam, a read that fails or throws) is not inside.
    /// </summary>
    private bool CursorInside(ScreenRectangle clip, bool inPointerHook, ScreenPoint? eventPoint)
    {
        var at = inPointerHook ? eventPoint : ReadCursorSafely();
        return at is { } point && clip.Contains(point.X, point.Y);
    }

    private ScreenPoint? ReadCursorSafely()
    {
        if (_readCursor is not { } read)
        {
            return null;
        }

        try
        {
            return read();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Whether the system holds the clip we applied; an unreadable system clip is not a reason to apply it again.</summary>
    private bool SystemClipUnchanged() => _readSystemClip() is not { } system || system == _expectedSystemClip;

    /// <summary>The stretch of the keyboard window is over (no <c>clipHwnd</c>, or a foreign window on top): neither failure carries over to the next one.</summary>
    private void EndStretch()
    {
        _measureFailing = false;
        _applyFailing = false;
        _clickGate = null;
    }

    private ClipOutcome FailMeasure()
    {
        LastFailureReleased = null;

        // The failure itself is the report; a release that fails here is retried like any other (see Release).
        if (Current is not null || _releasePending)
        {
            Release();
        }

        var already = _measureFailing;
        _measureFailing = true;
        return already ? ClipOutcome.Unchanged : ClipOutcome.Failed;
    }

    private ClipOutcome FailApply()
    {
        Current = null;
        _appliedClip = null;
        _expectedSystemClip = null;

        // The release is part of the failure: a clip that failed to apply must not hold the cursor anyway. Its result is kept: a release that fails too
        // leaves the cursor confined, so the next call that releases tries again (DW-294).
        var released = _apply(null);
        _releasePending = !released;
        LastFailureReleased = released;

        var already = _applyFailing;
        _applyFailing = true;
        return already ? ClipOutcome.Unchanged : ClipOutcome.Failed;
    }
}
