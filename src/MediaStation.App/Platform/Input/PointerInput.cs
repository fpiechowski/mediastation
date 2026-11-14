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
internal sealed unsafe class PointerInput
{
    private readonly InputClock _clock;
    private readonly InputRoutingState _routing;
    private readonly global::System.Action<string, int?> _report;
    private readonly ClipCursorGate _clipGate;
    private readonly IForegroundProbe? _foreground;
    private int? _clipErrorCode;
    private bool _clipThrew;

    /// <param name="clock">The hub's clock, shared with the keyboard hook and Raw Input.</param>
    /// <param name="routing">The local routing copy the clip follows.</param>
    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    /// <param name="foreground">
    /// The foreground gate (AD-8): over a foreign window the clip is released. Required, so a caller cannot drop it by accident; <c>null</c> means
    /// the caller has no probe and the clip is never released for a foreign window.
    /// </param>
    internal PointerInput(
        InputClock clock,
        InputRoutingState routing,
        global::System.Action<string, int?> report,
        IForegroundProbe? foreground)
    {
        _clock = clock;
        _routing = routing;
        _report = report;
        _foreground = foreground;
        _clipGate = new ClipCursorGate(MeasureClipWindow, ReadSystemClip, ApplyClipCursor, IsForegroundManaged);
    }

    /// <summary>The current clip rectangle, or <c>null</c> when the cursor is not confined.</summary>
    internal ScreenRectangle? Clip => _clipGate.Current;

    /// <summary>
    /// Mapuje komunikat <c>WH_MOUSE_LL</c> i <c>MSLLHOOKSTRUCT</c> na zdarzenie wskaźnika w jednostkach Core;
    /// <c>null</c> dla komunikatu spoza zestawu hooka (przepuszczany bez decyzji). Czas jest w tej samej jednostce
    /// (the same unit as <see cref="KeyStroke"/>, the <c>time</c> field of the hook); the position is in physical pixels, like the clip. A click in the <c>osk</c>
    /// mode with a keyboard window gets a landing point: <c>pt</c> clipped to the clip the system holds now (<c>GetClipCursor</c>, read
    /// before the clip is recomputed for this event), because the raw <c>pt</c> carries the target of an injected move outside
    /// the rectangle (DW-220); the decision and the clipping are the pure <see cref="PointerLanding"/>.
    /// </summary>
    internal PointerStroke? PointerStrokeOf(MSLLHOOKSTRUCT data, uint message)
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
                button = (data.mouseData >> 16) == 1 ? PointerButton.XButton1 : PointerButton.XButton2;
                break;
            case PInvoke.WM_MOUSEWHEEL:
            case PInvoke.WM_MOUSEHWHEEL:
                kind = PointerMessage.Wheel;
                wheelDelta = (short)(data.mouseData >> 16);
                break;
            default:
                return null;
        }

        return PointerLanding.StrokeFor(
            _routing.Current,
            kind,
            button,
            data.pt.X,
            data.pt.Y,
            wheelDelta,
            (data.flags & PInvoke.LLMHF_INJECTED) != 0,
            _clock.Normalize(data.time),
            unchecked((long)data.dwExtraInfo),
            ReadSystemClip);
    }

    /// <summary>
    /// Recomputes the cursor clip from the local routing copy (AD-8). The decision and the state are in <see cref="ClipCursorGate"/>
    /// without Win32; this class only supplies the <c>GetWindowRect</c>, <c>GetClipCursor</c>, <c>ClipCursor</c> and foreground
    /// seams, and the Input thread is the only owner of the state. It is called by a routing row change, every mouse event and
    /// every key (a foreground change seen in the callback). A failure of the measurement or of the clip releases the confinement
    /// and leaves one <c>inputHubError {operation: clipCursor}</c> entry per transition into failure, because a cursor trapped in
    /// a stale rectangle is worse than no confinement. An exception does not return to the hook callback.
    /// </summary>
    internal void SyncClip()
    {
        // The code of this call's failure only: a code left by an earlier event must not label a later report.
        _clipErrorCode = null;
        try
        {
            if (_clipGate.Apply(_routing.Current) == ClipOutcome.Failed)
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
    /// minimization and intersection with a monitor (<c>MONITOR_DEFAULTTONULL</c>); <c>null</c> when <c>GetWindowRect</c> fails.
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

        return new ClipWindowState(
            new ScreenRectangle(rect.left, rect.top, rect.right, rect.bottom),
            PInvoke.IsWindowVisible(window),
            PInvoke.IsIconic(window),
            !PInvoke.MonitorFromRect(in rect, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONULL).IsNull);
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
