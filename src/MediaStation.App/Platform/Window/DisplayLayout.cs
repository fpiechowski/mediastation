using System.Collections.Generic;

namespace MediaStation.App.Platform.Window;

/// <summary>A rectangle in physical pixels (DW-40, AD-8 "Przestrzeń współrzędnych"): the left and top edge and the size.</summary>
internal readonly record struct DisplayRect(int Left, int Top, int Width, int Height)
{
    /// <summary>The rectangle as the fields of a log entry.</summary>
    public IReadOnlyDictionary<string, object?> Data() => new Dictionary<string, object?>
    {
        ["left"] = Left,
        ["top"] = Top,
        ["width"] = Width,
        ["height"] = Height,
    };
}

/// <summary>The window in front: its root handle and process, and where it stands. <paramref name="Rect"/> is <c>null</c> when it could not be read.</summary>
internal readonly record struct DisplayForeground(long Hwnd, int Pid, DisplayRect? Rect);

/// <summary>
/// What the screen looks like after a change (DW-40): the monitor of the shell window, the DPI of the shell, the shell window and the window in front, all in
/// physical pixels. A field that could not be read is <c>null</c>. Pure data, so tests build it without Win32.
/// </summary>
internal sealed record DisplayLayout(DisplayRect? Monitor, int? ShellDpi, DisplayRect? Shell, DisplayForeground? Foreground)
{
    /// <summary>
    /// Whether <paramref name="rect"/> contains <paramref name="monitor"/>. "Contains", not "equals": a maximized WPF window sticks out of the monitor by its frame
    /// (for example -8 px on each side). Without both rectangles the answer is <c>false</c>.
    /// </summary>
    public static bool Covers(DisplayRect? rect, DisplayRect? monitor)
    {
        if (rect is not { } r || monitor is not { } m)
        {
            return false;
        }

        return r.Left <= m.Left
            && r.Top <= m.Top
            && r.Left + r.Width >= m.Left + m.Width
            && r.Top + r.Height >= m.Top + m.Height;
    }

    /// <summary>
    /// The fields of the <c>displayChanged</c> entry: <c>seq</c>, <c>monitor</c>, <c>shellDpi</c>, <c>shell</c>, <c>foreground</c> (<c>hwnd</c>, <c>pid</c> and the
    /// rectangle, no title and no path, AD-13) and the two <c>…Covers</c> flags. A missing part is <c>null</c>.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Data(long seq)
    {
        var data = new Dictionary<string, object?>
        {
            ["seq"] = seq,
            ["monitor"] = Monitor?.Data(),
            ["shellDpi"] = ShellDpi,
            ["shell"] = Shell?.Data(),
            ["foreground"] = Foreground is { } f ? ForegroundData(f) : null,
            ["shellCovers"] = Covers(Shell, Monitor),
            ["foregroundCovers"] = Covers(Foreground?.Rect, Monitor),
        };
        return data;
    }

    private static IReadOnlyDictionary<string, object?> ForegroundData(DisplayForeground foreground)
    {
        var data = new Dictionary<string, object?>
        {
            ["hwnd"] = foreground.Hwnd,
            ["pid"] = foreground.Pid,
        };
        if (foreground.Rect is { } rect)
        {
            data["left"] = rect.Left;
            data["top"] = rect.Top;
            data["width"] = rect.Width;
            data["height"] = rect.Height;
        }

        return data;
    }
}
