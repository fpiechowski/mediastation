using System.Runtime.InteropServices;
using MediaStation.Core.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The pointer side of <see cref="InputHub"/> on the Input thread: maps <c>WH_MOUSE_LL</c> messages to Core pointer
/// events and owns the cursor clip (<see cref="ClipCursorGate"/> with the <c>GetWindowRect</c>, <c>GetClipCursor</c> and
/// <c>ClipCursor</c> seams, each called in the per-monitor DPI context, AD-8). The hub keeps the hook and its callback; failures go
/// through the hub's report delegate.
/// </summary>
internal sealed class PointerInput
{
    private readonly InputClock _clock;
    private readonly InputRoutingState _routing;
    private readonly global::System.Action<string, int?> _report;
    private readonly ClipCursorGate _clipGate;
    private readonly IForegroundProbe? _foreground;
    private readonly global::System.Func<ScreenRectangle?> _readSystemClip;
    private readonly global::System.Func<long, int, int, bool?> _hitWindow;
    private int? _clipErrorCode;
    private bool _clipThrew;

    /// <summary>How far the box of the window region may be from the size of the window rectangle (rounding of the region edges) and still be a measurement.</summary>
    private const int RegionSpanTolerancePx = 2;

    /// <summary>How far inside the monitor corner the cursor is parked, in physical pixels (the live check parks at the corner of the browser window plus 2 px: the same point when the window fills the monitor).</summary>
    private const int ParkInsetPx = 2;

    /// <param name="clock">The hub's clock, shared with the keyboard hook and Raw Input.</param>
    /// <param name="routing">The local routing copy the clip follows.</param>
    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    /// <param name="foreground">
    /// The foreground gate (AD-8): over a foreign window the clip is released. Required, so a caller cannot drop it by accident; <c>null</c> means
    /// the caller has no probe and the clip is never released for a foreign window.
    /// </param>
    /// <param name="measure">Seam: <c>GetWindowRect</c> and friends (default: the Win32 measurement of this class).</param>
    /// <param name="readSystemClip">Seam: <c>GetClipCursor</c> (default: the Win32 read of this class).</param>
    /// <param name="apply">Seam: <c>ClipCursor</c> (default: the Win32 call of this class).</param>
    /// <param name="hitWindow">
    /// Seam: whether a screen point lies in the shape of the keyboard window (<c>GetWindowRgn</c> and <c>PtInRegion</c>; default: <see cref="HitClipWindow"/>),
    /// asked only for the press of a click in the <c>osk</c> mode; <c>null</c> as the answer means unknown.
    /// </param>
    /// <param name="isManaged">Seam: the foreground window is ours or managed (default: the <paramref name="foreground"/> probe).</param>
    /// <param name="readCursor">Seam: <c>GetCursorPos</c> in physical pixels (default: the Win32 read of this class); <c>null</c> as the answer means it failed.</param>
    /// <param name="moveCursor">Seam: <c>SetCursorPos</c> (default: the Win32 call of this class); <c>false</c> means it failed.</param>
    /// <param name="parkPointOf">
    /// Seam: the point the cursor is moved to when the keyboard window closes over a blocked pointer, from the window rectangle (default: the top-left corner of
    /// the monitor of the rectangle, plus 2 px; <c>null</c> when the monitor cannot be read), ticket 8.15.
    /// </param>
    /// <param name="requestSync">
    /// Seam: asks for a <see cref="SyncClip()"/> outside the mouse hook (InputHub arms a short one-shot timer on the Input thread); <c>false</c> when it cannot. A park or
    /// restore that falls on a mouse event waits for it, because the event passed on after the callback would undo <c>SetCursorPos</c>. Without the seam the
    /// gate acts inside the callback.
    /// </param>
    internal PointerInput(
        InputClock clock,
        InputRoutingState routing,
        global::System.Action<string, int?> report,
        IForegroundProbe? foreground,
        global::System.Func<long, ClipWindowState?>? measure = null,
        global::System.Func<ScreenRectangle?>? readSystemClip = null,
        global::System.Func<ScreenRectangle?, bool>? apply = null,
        global::System.Func<bool>? isManaged = null,
        global::System.Func<long, int, int, bool?>? hitWindow = null,
        global::System.Func<ScreenPoint?>? readCursor = null,
        global::System.Func<ScreenPoint, bool>? moveCursor = null,
        global::System.Func<ScreenRectangle, ScreenPoint?>? parkPointOf = null,
        global::System.Func<bool>? requestSync = null,
        global::System.Func<long>? nowMs = null)
    {
        _clock = clock;
        _routing = routing;
        _report = report;
        _foreground = foreground;
        _readSystemClip = readSystemClip ?? ReadSystemClip;
        _hitWindow = hitWindow ?? HitClipWindow;
        _clipGate = new ClipCursorGate(
            measure ?? MeasureClipWindow,
            _readSystemClip,
            apply ?? ApplyClipCursor,
            isManaged ?? IsForegroundManaged,
            readCursor ?? ReadCursor,
            moveCursor ?? MoveCursor,
            parkPointOf ?? ParkPointOf,
            requestSync,
            nowMs);
    }

    /// <summary>The current clip rectangle, or <c>null</c> when the cursor is not confined.</summary>
    internal ScreenRectangle? Clip => _clipGate.Current;

    /// <summary>
    /// The rectangle the click gate of the policy is given (<see cref="ClipCursorGate.ClickGate"/>, ticket 8.20): <see cref="Clip"/>, or the measured keyboard
    /// rectangle while the first clip of the stretch waits for the restore sync. The cursor is still clipped to nothing then, but the window is valid, so a
    /// press outside it is swallowed (AD-8).
    /// </summary>
    internal ScreenRectangle? ClickClip => _clipGate.ClickGate;

    /// <summary>
    /// One <c>WH_MOUSE_LL</c> event of the hook callback (the fields of <c>MSLLHOOKSTRUCT</c> as scalars, so the sequence runs without a hook):
    /// reads the routing row once, builds the stroke from it and, for a message of the hook's set, recomputes the clip from the same row. The order
    /// matters: the stroke reads <c>GetClipCursor</c> before the clip is recomputed (the landing point of a click in <c>osk</c> is the point clipped to the
    /// clip the system holds now, DW-220), and the clip follows the row the stroke was built for, not a later one (DW-244). Returns <c>null</c> for a
    /// message outside the set (passed without a decision, the clip untouched); the caller hands the stroke and <see cref="Clip"/> to the policy.
    /// </summary>
    internal PointerStroke? Process(uint message, int x, int y, uint mouseData, uint flags, uint time, long extraInfo)
    {
        return ProcessCore(message, x, y, mouseData, flags, time, extraInfo);
    }

    /// <summary>
    /// The hook callback's entry: the same sequence as the scalar overload, with the <c>MSLLHOOKSTRUCT</c> fields mapped here, so the mapping links into the
    /// tests with the rest of this class (the hub itself is not under test).
    /// </summary>
    internal PointerStroke? Process(uint message, in MSLLHOOKSTRUCT data) =>
        ProcessCore(message, data.pt.X, data.pt.Y, data.mouseData, (uint)data.flags, data.time, unchecked((long)data.dwExtraInfo));

    private PointerStroke? ProcessCore(uint message, int x, int y, uint mouseData, uint flags, uint time, long extraInfo)
    {
        var routing = _routing.Current;
        if (PointerStrokeOf(routing, message, x, y, mouseData, flags, time, extraInfo) is not { } stroke)
        {
            return null;
        }

        SyncClip(routing, inPointerHook: true, new ScreenPoint(x, y));
        return stroke;
    }

    /// <summary>
    /// Maps a <c>WH_MOUSE_LL</c> message and the <c>MSLLHOOKSTRUCT</c> fields to a pointer event in Core units;
    /// <c>null</c> for a message outside the hook's set. The time is in the same unit as <see cref="KeyStroke"/> (the <c>time</c> field of the hook); the
    /// position is in physical pixels, like the clip. A click in the <c>osk</c> mode with a keyboard window gets a landing point: <c>pt</c> clipped to the clip
    /// the system holds now (<c>GetClipCursor</c>, read before the clip is recomputed for this event), because the raw <c>pt</c> carries the target of an
    /// injected move outside the rectangle (DW-220); the decision and the clipping are the pure <see cref="PointerLanding"/>. The press also gets whether that
    /// point lies in the region of the window (<see cref="HitClipWindow"/>), because the clip is the rectangle and the rounded corners of the window are
    /// outside it: a click there lands on the page underneath (AD-8, "Narożniki").
    /// </summary>
    private PointerStroke? PointerStrokeOf(InputRouting routing, uint message, int x, int y, uint mouseData, uint flags, uint time, long extraInfo)
    {
        PointerMessage kind;
        var button = PointerButton.None;
        var wheelDelta = 0;

        switch (message)
        {
            case PInvoke.WM_MOUSEMOVE:
                kind = PointerMessage.Move;
                break;
            case PInvoke.WM_LBUTTONDOWN:
            case PInvoke.WM_LBUTTONUP:
                kind = message == PInvoke.WM_LBUTTONDOWN ? PointerMessage.ButtonDown : PointerMessage.ButtonUp;
                button = PointerButton.Left;
                break;
            case PInvoke.WM_RBUTTONDOWN:
            case PInvoke.WM_RBUTTONUP:
                kind = message == PInvoke.WM_RBUTTONDOWN ? PointerMessage.ButtonDown : PointerMessage.ButtonUp;
                button = PointerButton.Right;
                break;
            case PInvoke.WM_MBUTTONDOWN:
            case PInvoke.WM_MBUTTONUP:
                kind = message == PInvoke.WM_MBUTTONDOWN ? PointerMessage.ButtonDown : PointerMessage.ButtonUp;
                button = PointerButton.Middle;
                break;
            case PInvoke.WM_XBUTTONDOWN:
            case PInvoke.WM_XBUTTONUP:
                kind = message == PInvoke.WM_XBUTTONDOWN ? PointerMessage.ButtonDown : PointerMessage.ButtonUp;
                button = (mouseData >> 16) == 1 ? PointerButton.XButton1 : PointerButton.XButton2;
                break;
            case PInvoke.WM_MOUSEWHEEL:
            case PInvoke.WM_MOUSEHWHEEL:
                kind = PointerMessage.Wheel;
                wheelDelta = (short)(mouseData >> 16);
                break;
            default:
                return null;
        }

        return PointerLanding.StrokeFor(
            routing,
            kind,
            button,
            x,
            y,
            wheelDelta,
            (flags & PInvoke.LLMHF_INJECTED) != 0,
            _clock.Normalize(time),
            extraInfo,
            _readSystemClip,
            _hitWindow);
    }

    /// <summary>
    /// Recomputes the cursor clip from the local routing copy (AD-8). The decision and the state are in <see cref="ClipCursorGate"/>
    /// without Win32; this class only supplies the <c>GetWindowRect</c>, <c>GetClipCursor</c>, <c>ClipCursor</c> and foreground
    /// seams, and the Input thread is the only owner of the state. It is called by a routing row change, every mouse event and
    /// every key (a foreground change seen in the callback). A failure of the measurement or of the clip releases the confinement
    /// and leaves one <c>inputHubError {operation: clipCursor}</c> entry per transition into failure, because a cursor trapped in
    /// a stale rectangle is worse than no confinement. An exception does not return to the hook callback.
    /// </summary>
    internal void SyncClip() => SyncClip(_routing.Current);

    /// <summary>The same recomputation for a routing row the caller already read (one read per hook event, <c>Process</c>).</summary>
    internal void SyncClip(InputRouting routing) => SyncClip(routing, inPointerHook: false);

    /// <summary>
    /// The recomputation from inside the <c>WH_MOUSE_LL</c> callback (<paramref name="inPointerHook"/>): the gate does not move the cursor there and leaves the
    /// park or the restore to the sync it requests. <paramref name="eventPoint"/> is the point of the mouse event (<c>MSLLHOOKSTRUCT.pt</c>): the cursor position
    /// read in the callback is the one before the event.
    /// </summary>
    internal void SyncClip(InputRouting routing, bool inPointerHook, ScreenPoint? eventPoint = null)
    {
        // The code of this call's failure only: a code left by an earlier event must not label a later report.
        _clipErrorCode = null;
        try
        {
            if (_clipGate.Apply(routing, inPointerHook, eventPoint) == ClipOutcome.Failed)
            {
                _report(InputHubOperations.ClipCursor, _clipErrorCode);
            }

            _clipThrew = false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A seam that throws leaves the clip in an unknown state: release it, because a cursor confined to a rectangle nobody keeps track of
            // is worse than no confinement (AD-8), and report once per transition, not on every mouse event.
            ReleaseAfterThrow();
            if (!_clipThrew)
            {
                _clipThrew = true;
                _report(InputHubOperations.ClipCursor, null);
            }
        }
    }

    private void ReleaseAfterThrow()
    {
        try
        {
            _clipGate.ForceRelease();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The report of the outer failure covers this one; the hook callback must not see an exception.
        }
    }

    /// <summary>
    /// Releases the clip on shutdown (see <see cref="ClipCursorGate.ForceRelease"/>) and reports a failure.
    /// </summary>
    internal void ReleaseClip()
    {
        // Bezwarunkowo, bo kursor nie może zostać uwięziony w prostokącie po wyjściu aplikacji, nawet gdy cache
        // zdążył się rozjechać z rzeczywistym clipem.
        _clipErrorCode = null;
        if (!_clipGate.ForceRelease())
        {
            _report(InputHubOperations.ClipCursor, _clipErrorCode);
        }
    }

    /// <summary>
    /// Releases the cursor clip when the process is about to die of an unhandled exception: the Input thread never reaches <see cref="ReleaseClip"/> then,
    /// and a clip is a resource of the whole system, so a physical mouse would stay confined to the rectangle of a window that no longer exists (AD-8).
    /// Any thread may call it; it never throws.
    /// </summary>
    internal static void ReleaseOnCrash()
    {
        try
        {
            PInvoke.ClipCursor(null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The process is ending anyway; the crash itself is what gets logged.
        }
    }

    /// <summary>The foreground gate for the clip: no probe means the window is always ours (as in <see cref="InputPolicy"/>).</summary>
    private bool IsForegroundManaged() => _foreground is null || _foreground.IsManaged();

    /// <summary>
    /// The seam that measures the keyboard window: <c>GetWindowRect</c> in physical pixels (per-monitor v2 context), visibility,
    /// minimization and intersection with a monitor (<c>MONITOR_DEFAULTTONULL</c>), and the corner inset of the clip (<see cref="CornerInsetOf"/>, ticket 8.22),
    /// measured on every call because the region changes with the variants row; <c>null</c> when <c>GetWindowRect</c> fails.
    /// </summary>
    private ClipWindowState? MeasureClipWindow(long handle)
    {
        using var dpi = PerMonitorDpiScope.Enter();
        var window = (HWND)(nint)handle;
        if (!PInvoke.GetWindowRect(window, out var rect))
        {
            _clipErrorCode = Marshal.GetLastWin32Error();
            return null;
        }

        var visible = PInvoke.IsWindowVisible(window);
        var minimized = PInvoke.IsIconic(window);
        return new ClipWindowState(
            new ScreenRectangle(rect.left, rect.top, rect.right, rect.bottom),
            visible,
            minimized,
            !PInvoke.MonitorFromRect(in rect, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONULL).IsNull,
            visible && !minimized ? CornerInsetOf(window, in rect) : 0);
    }

    /// <summary>
    /// The corner inset of the cursor clip (ticket 8.22, AD-8 "Narożniki"): the smallest <c>d</c> for which the four corner pixels of the window rectangle drawn
    /// in by <c>d</c> lie in the real region of the window (<c>GetWindowRgn</c>, <c>PtInRegion</c>, <see cref="ClipCornerInset"/>); it is the same region the click
    /// rule of ticket 8.18 tests (<see cref="HitClipWindow"/>). It runs in the mouse hook callback, so it is GDI on a copy of the region only, no message to the
    /// UI thread. <c>0</c> (the clip stays the rectangle and the click rule holds the corners) when the window has no region, when either side of the region box
    /// differs from the rectangle by more than <see cref="RegionSpanTolerancePx"/> (another DPI, DW-11, or a region that lags the window), when no inset up to a
    /// quarter of the shorter side puts the corners in the region, or when GDI fails. It never throws and never leaves a region behind. <paramref name="rect"/>
    /// is the window rectangle in physical pixels (<c>GetWindowRect</c> in the per-monitor context, as <see cref="MeasureClipWindow"/> reads it); the region is
    /// in the coordinates of the window itself, so only its size is compared with the rectangle.
    /// </summary>
    internal static int CornerInsetOf(HWND window, in RECT rect)
    {
        var width = rect.right - rect.left;
        var height = rect.bottom - rect.top;
        try
        {
            // The region is owned by the window: GetWindowRgn copies it into a region of ours, which is ours to delete.
            var region = PInvoke.CreateRectRgn(0, 0, 0, 0);
            if (region.IsNull)
            {
                return 0;
            }

            try
            {
                var kind = PInvoke.GetWindowRgn(window, region);
                if (kind is GDI_REGION_TYPE.RGN_ERROR or GDI_REGION_TYPE.NULLREGION
                    || !RegionBox(region, out var box)
                    || global::System.Math.Abs(box.right - box.left - width) > RegionSpanTolerancePx
                    || global::System.Math.Abs(box.bottom - box.top - height) > RegionSpanTolerancePx)
                {
                    return 0;
                }

                return ClipCornerInset.Of(width, height, (x, y) => PInvoke.PtInRegion(region, x, y));
            }
            finally
            {
                PInvoke.DeleteObject(region);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return 0;
        }
    }

    /// <summary>
    /// The hit-window seam: whether the screen point lies in the shape of the keyboard window, from its real region (<c>GetWindowRgn</c>, <c>PtInRegion</c>),
    /// so the rounding at any scale and the region of the moment are what is tested. The window handle answers in the per-monitor DPI context, like the clip
    /// (AD-8), and no message is sent to the UI thread (this runs in the hook callback, so <c>WindowFromPoint</c> would risk <c>LowLevelHooksTimeout</c>).
    /// A point outside the window rectangle is no hit; a window without a region is its rectangle; <c>null</c> when the rectangle or the region cannot be
    /// read, or when both sides of the region box differ from the rectangle (the region is at another DPI): the caller keeps the rectangle rule. It never
    /// throws.
    /// </summary>
    private static bool? HitClipWindow(long handle, int x, int y)
    {
        try
        {
            using var dpi = PerMonitorDpiScope.Enter();
            var window = (HWND)(nint)handle;
            if (!PInvoke.GetWindowRect(window, out var rect))
            {
                return null;
            }

            if (x < rect.left || x >= rect.right || y < rect.top || y >= rect.bottom)
            {
                return false;
            }

            // The region is owned by the window: GetWindowRgn copies it into a region of ours, which is ours to delete.
            var region = PInvoke.CreateRectRgn(0, 0, 0, 0);
            if (region.IsNull)
            {
                return null;
            }

            try
            {
                var kind = PInvoke.GetWindowRgn(window, region);
                if (kind == GDI_REGION_TYPE.RGN_ERROR)
                {
                    return true;
                }

                // The region is in the coordinates of the window's own DPI (App is SYSTEM_AWARE), the rectangle in physical pixels. After a change of the
                // monitor scale in the session (DW-11) both sides of the region differ from the rectangle, and testing physical offsets against it could
                // swallow the clicks on the keys of the right and bottom of the window: no measurement, unknown. A region that differs in one side only is
                // the moment the window grew (the variants row) before its region did, and the system routes the click by that region: it is tested as is.
                if (kind != GDI_REGION_TYPE.NULLREGION
                    && (!RegionBox(region, out var box)
                        || (global::System.Math.Abs(box.right - box.left - (rect.right - rect.left)) > RegionSpanTolerancePx
                            && global::System.Math.Abs(box.bottom - box.top - (rect.bottom - rect.top)) > RegionSpanTolerancePx)))
                {
                    return null;
                }

                return PInvoke.PtInRegion(region, x - rect.left, y - rect.top);
            }
            finally
            {
                PInvoke.DeleteObject(region);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary><c>GetRgnBox</c> of a region of ours; <c>false</c> when it fails.</summary>
    private static unsafe bool RegionBox(HRGN region, out RECT box)
    {
        RECT read;
        var ok = PInvoke.GetRgnBox(region, &read) != GDI_REGION_TYPE.RGN_ERROR;
        box = read;
        return ok;
    }

    /// <summary>The <c>GetCursorPos</c> seam in physical pixels (per-monitor v2 context); <c>null</c> when it fails. It never throws.</summary>
    private static ScreenPoint? ReadCursor()
    {
        try
        {
            using var dpi = PerMonitorDpiScope.Enter();
            return PInvoke.GetCursorPos(out var point) ? new ScreenPoint(point.X, point.Y) : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>The <c>SetCursorPos</c> seam in physical pixels (per-monitor v2 context); <c>false</c> when it fails. It never throws.</summary>
    private static bool MoveCursor(ScreenPoint point)
    {
        try
        {
            using var dpi = PerMonitorDpiScope.Enter();
            return PInvoke.SetCursorPos(point.X, point.Y);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>
    /// The park point seam: the top-left corner of the monitor of the keyboard rectangle plus 2 px, the strip of the page header without cards or menu (the
    /// point the live check parks at when the browser window fills the monitor); <c>null</c> when the monitor cannot be read. It never throws.
    /// </summary>
    internal static unsafe ScreenPoint? ParkPointOf(ScreenRectangle rectangle)
    {
        try
        {
            using var dpi = PerMonitorDpiScope.Enter();
            var rect = new RECT
            {
                left = rectangle.Left,
                top = rectangle.Top,
                right = rectangle.Right,
                bottom = rectangle.Bottom,
            };
            var monitor = PInvoke.MonitorFromRect(in rect, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
            if (monitor.IsNull)
            {
                return null;
            }

            var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
            return PInvoke.GetMonitorInfo(monitor, &info)
                ? new ScreenPoint(info.rcMonitor.left + ParkInsetPx, info.rcMonitor.top + ParkInsetPx)
                : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>The <c>GetClipCursor</c> seam: the clip the system holds now (the whole virtual screen when there is none), or <c>null</c>.</summary>
    private ScreenRectangle? ReadSystemClip()
    {
        using var dpi = PerMonitorDpiScope.Enter();
        return PInvoke.GetClipCursor(out var rect)
            ? new ScreenRectangle(rect.left, rect.top, rect.right, rect.bottom)
            : null;
    }

    /// <summary>Szew <c>ClipCursor</c>: prostokąt albo <c>null</c> do zwolnienia; <c>false</c> znaczy porażkę.</summary>
    private bool ApplyClipCursor(ScreenRectangle? rectangle)
    {
        using var dpi = PerMonitorDpiScope.Enter();
        var applied = rectangle is { } clip
            ? PInvoke.ClipCursor(new RECT
            {
                left = clip.Left,
                top = clip.Top,
                right = clip.Right,
                bottom = clip.Bottom,
            })
            : PInvoke.ClipCursor(null);

        if (applied)
        {
            return true;
        }

        _clipErrorCode = Marshal.GetLastWin32Error();
        return false;
    }
}
