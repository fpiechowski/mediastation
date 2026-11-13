using System.Runtime.InteropServices;
using MediaStation.Core.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The pointer side of <see cref="InputHub"/> on the Input thread: maps <c>WH_MOUSE_LL</c> messages to Core pointer
/// events and owns the cursor clip (<see cref="ClipCursorGate"/> with the <c>GetWindowRect</c> and <c>ClipCursor</c>
/// seams). The hub keeps the hook and its callback; failures go through the hub's report delegate.
/// </summary>
internal sealed unsafe class PointerInput
{
    private readonly InputClock _clock;
    private readonly InputRoutingState _routing;
    private readonly global::System.Action<string, int?> _report;
    private readonly ClipCursorGate _clipGate;
    private int? _clipErrorCode;

    /// <param name="clock">The hub's clock, shared with the keyboard hook and Raw Input.</param>
    /// <param name="routing">The local routing copy the clip follows.</param>
    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    internal PointerInput(InputClock clock, InputRoutingState routing, global::System.Action<string, int?> report)
    {
        _clock = clock;
        _routing = routing;
        _report = report;
        _clipGate = new ClipCursorGate(MeasureClipWindow, ApplyClipCursor);
    }

    /// <summary>The current clip rectangle, or <c>null</c> when the cursor is not confined.</summary>
    internal ScreenRectangle? Clip => _clipGate.Current;

    /// <summary>
    /// Mapuje komunikat <c>WH_MOUSE_LL</c> i <c>MSLLHOOKSTRUCT</c> na zdarzenie wskaźnika w jednostkach Core;
    /// <c>null</c> dla komunikatu spoza zestawu hooka (przepuszczany bez decyzji). Czas jest w tej samej jednostce
    /// co <see cref="KeyStroke"/> (pole <c>time</c> hooka), a pozycja — w pikselach fizycznych, tak jak clip.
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

        return new PointerStroke(
            kind,
            button,
            data.pt.X,
            data.pt.Y,
            wheelDelta,
            (data.flags & PInvoke.LLMHF_INJECTED) != 0,
            _clock.Normalize(data.time),
            unchecked((long)data.dwExtraInfo));
    }

    /// <summary>
    /// Przelicza clip kursora z lokalnej kopii routingu (AD-8). Decyzję i stan trzyma <see cref="ClipCursorGate"/>
    /// bez Win32, a ta klasa dostarcza tylko szwy <c>GetWindowRect</c> i <c>ClipCursor</c>; wątek Input jest jedynym
    /// właścicielem stanu. Porażka pomiaru albo clipu zwalnia ograniczenie i zostawia jeden wpis
    /// <c>inputHubError {operation: clipCursor}</c>, bo uwięzienie kursora w nieaktualnym prostokącie jest gorsze niż
    /// brak ograniczenia.
    /// </summary>
    internal void SyncClip()
    {
        if (_clipGate.Apply(_routing.Current) == ClipOutcome.Failed)
        {
            _report(InputHubOperations.ClipCursor, _clipErrorCode);
        }
    }

    /// <summary>
    /// Releases the clip on shutdown (see <see cref="ClipCursorGate.ForceRelease"/>) and reports a failure.
    /// </summary>
    internal void ReleaseClip()
    {
        // Bezwarunkowo, bo kursor nie może zostać uwięziony w prostokącie po wyjściu aplikacji, nawet gdy cache
        // zdążył się rozjechać z rzeczywistym clipem.
        if (!_clipGate.ForceRelease())
        {
            _report(InputHubOperations.ClipCursor, _clipErrorCode);
        }
    }

    /// <summary>Szew <c>GetWindowRect</c>: prostokąt okna w pikselach fizycznych albo <c>null</c> w porażce.</summary>
    private ScreenRectangle? MeasureClipWindow(long handle)
    {
        if (!PInvoke.GetWindowRect((HWND)(nint)handle, out var rect))
        {
            _clipErrorCode = Marshal.GetLastWin32Error();
            return null;
        }

        return new ScreenRectangle(rect.left, rect.top, rect.right, rect.bottom);
    }

    /// <summary>Szew <c>ClipCursor</c>: prostokąt albo <c>null</c> do zwolnienia; <c>false</c> znaczy porażkę.</summary>
    private bool ApplyClipCursor(ScreenRectangle? rectangle)
    {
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
