using System;

namespace MediaStation.Core.Input;

/// <summary>Rodzaj zdarzenia wskaźnika z hooka <c>WH_MOUSE_LL</c>.</summary>
public enum PointerMessage
{
    Move,
    ButtonDown,
    ButtonUp,
    Wheel,
}

/// <summary>Przycisk wskaźnika, którego dotyczy zdarzenie; <see cref="None"/> dla ruchu i kółka.</summary>
public enum PointerButton
{
    Left,
    Right,
    Middle,
    XButton1,
    XButton2,
    None,
}

/// <summary>
/// Jedno zdarzenie wskaźnika z hooka LL przeniesione do Core bez Win32 (AD-3, AD-8). <paramref name="X"/> i
/// <paramref name="Y"/> to pozycja ekranowa w pikselach fizycznych (tak jak <c>MSLLHOOKSTRUCT.pt</c>),
/// <paramref name="WheelDelta"/> — surowa delta kółka (pionowego albo poziomego), <paramref name="Injected"/>
/// odpowiada <c>LLMHF_INJECTED</c>, <paramref name="TimeMs"/> — polu <c>time</c> zdarzenia hooka,
/// a <paramref name="ExtraInfo"/> — polu <c>dwExtraInfo</c> (znacznik własnego wstrzyknięcia, patrz
/// <see cref="InjectionMarker"/>). <paramref name="LandX"/> and <paramref name="LandY"/> are where a click lands: <paramref name="X"/>
/// and <paramref name="Y"/> clipped to the cursor clip the system holds (<see cref="PointerLanding"/>), or <c>null</c> when App did not compute them.
/// The click gate of <see cref="InputPolicy"/> decides from them, never from the raw point, which carries the target of an injected move outside
/// the clip (AD-8, DW-220); <paramref name="X"/> and <paramref name="Y"/> stay raw. <paramref name="LandsOnWindow"/> says whether that decision point lies in
/// the shape of the keyboard window (its region, not only its rectangle): the clip is the rectangle, the window has rounded corners, and a click in a corner of
/// the rectangle lands on the page underneath (AD-8, "Narożniki"); <c>null</c> when it was not checked or could not be.
/// </summary>
public sealed record PointerStroke(
    PointerMessage Message,
    PointerButton Button,
    int X,
    int Y,
    int WheelDelta,
    bool Injected,
    long TimeMs,
    long ExtraInfo = 0,
    int? LandX = null,
    int? LandY = null,
    bool? LandsOnWindow = null);

/// <summary>
/// Where a click lands while the system holds a cursor clip (AD-8, "Clip i klik poza oknem"), without Win32: App reads <c>GetClipCursor</c> and hands the
/// rectangle here, so the seam hook data → <see cref="PointerStroke"/> → <see cref="InputPolicy.OnPointer"/> is testable.
/// </summary>
public static class PointerLanding
{
    /// <summary>
    /// <paramref name="x"/>, <paramref name="y"/> clipped to <paramref name="clip"/> (the right and bottom edges are exclusive, like in
    /// <see cref="ScreenRectangle.Contains"/>). A degenerate rectangle clips nothing.
    /// </summary>
    public static (int X, int Y) Clamp(int x, int y, ScreenRectangle clip)
    {
        ArgumentNullException.ThrowIfNull(clip);

        if (clip.Right <= clip.Left || clip.Bottom <= clip.Top)
        {
            return (x, y);
        }

        return (Math.Clamp(x, clip.Left, clip.Right - 1), Math.Clamp(y, clip.Top, clip.Bottom - 1));
    }

    /// <summary>
    /// The stroke of one hook event with the decision of whether it gets a landing point: only a click (press or release) in a routing row that
    /// confines the cursor (<see cref="PointerClip.WindowOf"/>: <c>osk</c> with a non-zero <c>clipHwnd</c>) does, and only then is
    /// <paramref name="readSystemClip"/> (<c>GetClipCursor</c>) called. A move, a wheel and every other row get the raw point and no reader call.
    /// A press in such a row also asks <paramref name="hitWindow"/> (window handle, decision point) whether the point lies in the shape of the window,
    /// and <see cref="PointerStroke.LandsOnWindow"/> carries the answer; a release, a move and a wheel never ask, because the release follows the
    /// decision of its press (AD-8, "Narożniki").
    /// </summary>
    public static PointerStroke StrokeFor(
        InputRouting routing,
        PointerMessage message,
        PointerButton button,
        int x,
        int y,
        int wheelDelta,
        bool injected,
        long timeMs,
        long extraInfo,
        Func<ScreenRectangle?> readSystemClip,
        Func<long, int, int, bool?>? hitWindow = null)
    {
        ArgumentNullException.ThrowIfNull(routing);
        ArgumentNullException.ThrowIfNull(readSystemClip);

        var isClick = message is PointerMessage.ButtonDown or PointerMessage.ButtonUp;
        var clipWindow = isClick ? PointerClip.WindowOf(routing) : null;
        var systemClip = clipWindow is not null ? readSystemClip() : null;
        var stroke = Stroke(message, button, x, y, wheelDelta, injected, timeMs, extraInfo, systemClip);
        if (message != PointerMessage.ButtonDown || clipWindow is not { } handle || hitWindow is null)
        {
            return stroke;
        }

        return stroke with { LandsOnWindow = hitWindow(handle, stroke.LandX ?? stroke.X, stroke.LandY ?? stroke.Y) };
    }

    /// <summary>
    /// The stroke of one hook event. With <paramref name="systemClip"/> (the rectangle <c>GetClipCursor</c> reported) the landing is the point clipped to it;
    /// without it the stroke has no landing and the gate falls back to the raw point.
    /// </summary>
    public static PointerStroke Stroke(
        PointerMessage message,
        PointerButton button,
        int x,
        int y,
        int wheelDelta,
        bool injected,
        long timeMs,
        long extraInfo,
        ScreenRectangle? systemClip)
    {
        if (systemClip is null)
        {
            return new PointerStroke(message, button, x, y, wheelDelta, injected, timeMs, extraInfo);
        }

        var (landX, landY) = Clamp(x, y, systemClip);
        return new PointerStroke(message, button, x, y, wheelDelta, injected, timeMs, extraInfo, landX, landY);
    }
}

/// <summary>
/// Prostokąt ekranu w pikselach fizycznych, w którym <c>ClipCursor</c> więzi kursor w trybie <c>osk</c>.
/// Prawa i dolna krawędź są wyłączone, zgodnie z <c>RECT</c> z <c>GetWindowRect</c>: punkt
/// <c>(Right, Top)</c> jest już poza prostokątem, więc klikanie w krawędź nie jest „wewnątrz” klawiatury.
/// </summary>
public sealed record ScreenRectangle(int Left, int Top, int Right, int Bottom)
{
    /// <summary>Czy punkt ekranowy leży wewnątrz prostokąta (krawędzie prawa i dolna wyłączna)?</summary>
    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
}

/// <summary>A point of the screen in physical pixels (the cursor position, ticket 8.15).</summary>
public readonly record struct ScreenPoint(int X, int Y);
