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
/// rectangle intersects a monitor (<c>MonitorFromRect</c> with <c>MONITOR_DEFAULTTONULL</c>).
/// </summary>
internal readonly record struct ClipWindowState(ScreenRectangle Rectangle, bool Visible, bool Minimized, bool OnMonitor)
{
    /// <summary>The window is visible, not minimized, has a non-zero area and is on a monitor; otherwise there is no clip (DW-22).</summary>
    internal bool IsValid =>
        Visible && !Minimized && OnMonitor && Rectangle.Right > Rectangle.Left && Rectangle.Bottom > Rectangle.Top;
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
/// </summary>
internal sealed class ClipCursorGate
{
    private readonly Func<long, ClipWindowState?> _measure;
    private readonly Func<ScreenRectangle?> _readSystemClip;
    private readonly Func<ScreenRectangle?, bool> _apply;
    private readonly Func<bool> _isManaged;
    private ScreenRectangle? _expectedSystemClip;
    private bool _failing;
    private bool _releasePending;

    internal ClipCursorGate(
        Func<long, ClipWindowState?> measure,
        Func<ScreenRectangle?> readSystemClip,
        Func<ScreenRectangle?, bool> apply,
        Func<bool>? isManaged = null)
    {
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentNullException.ThrowIfNull(readSystemClip);
        ArgumentNullException.ThrowIfNull(apply);

        _measure = measure;
        _readSystemClip = readSystemClip;
        _apply = apply;
        _isManaged = isManaged ?? (() => true);
    }

    /// <summary>The current clip rectangle (the window), or <c>null</c> when the cursor is not confined.</summary>
    internal ScreenRectangle? Current { get; private set; }

    /// <summary>
    /// Recomputes the clip for a routing row (AD-8). A row without <c>clipHwnd</c> and a foreign window on top release the clip without a measurement;
    /// a <c>GetWindowRect</c> failure releases it and reports; an invalid window (hidden, minimized, empty, off every monitor) releases it without a
    /// report, and when it becomes valid the next call applies the clip. A change of the window rectangle or of the system clip applies the clip again.
    /// </summary>
    internal ClipOutcome Apply(InputRouting routing)
    {
        ArgumentNullException.ThrowIfNull(routing);

        if (PointerClip.WindowOf(routing) is not { } handle)
        {
            _failing = false;
            return Release();
        }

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
        if (Current == rectangle && SystemClipUnchanged())
        {
            return ClipOutcome.Unchanged;
        }

        if (!_apply(rectangle))
        {
            return FailApply();
        }

        _failing = false;
        _releasePending = false;
        Current = rectangle;

        // What the system really holds (it may trim the rectangle to the screen), so the next event does not apply the clip forever.
        _expectedSystemClip = _readSystemClip() ?? rectangle;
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
        _expectedSystemClip = null;
        var released = _apply(null);
        _releasePending = !released;
        return released;
    }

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
