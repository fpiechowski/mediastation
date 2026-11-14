using System;
using MediaStation.Core.Input;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// Wspólny helper wstrzyknięcia klawisza (AD-3, AD-8): jedno <c>SendInput</c> z dwóch zdarzeń — key-down i key-up
/// — z <see cref="InjectionMarker.MediaStation"/> w <c>dwExtraInfo</c>, więc polityka rozpozna własny klawisz, gdy
/// wróci z hooka. To jedyne miejsce z P/Invoke wstrzyknięć: epic-osk (Unicode) i epic-windows-audio (Alt) rozszerzą
/// ten helper, zachowując ten sam znacznik. Brak walidacji zakresu <c>vk</c>: robi to pompa, a helper zakłada
/// poprawny kod (spoza zakresu <c>SendInput</c> nic nie wstawia i zwraca <c>0</c>).
/// </summary>
internal static class KeyInjector
{
    /// <summary>
    /// Wysyła key-down i key-up <paramref name="virtualKey"/> w jednym <c>SendInput</c>; <c>true</c> tylko wtedy,
    /// gdy system wstawił oba zdarzenia.
    /// </summary>
    /// <param name="virtualKey">Kod wirtualnego klawisza z komendy <c>SendKey</c>.</param>
    public static unsafe bool TrySendKey(int virtualKey)
    {
        var marker = (nuint)InjectionMarker.MediaStation;

        var down = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
        down.Anonymous.ki = new KEYBDINPUT
        {
            wVk = (VIRTUAL_KEY)virtualKey,
            dwExtraInfo = marker,
        };

        var up = down;
        up.Anonymous.ki.dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;

        ReadOnlySpan<INPUT> inputs = [down, up];
        var sent = PInvoke.SendInput(inputs, sizeof(INPUT));
        return sent == (uint)inputs.Length;
    }

    /// <summary>
    /// Types <paramref name="text"/> into the window in the foreground (AD-9, <c>foreground</c> target): a down and an up event with
    /// <c>KEYEVENTF_UNICODE</c> per UTF-16 code unit (<c>wScan</c> is the unit, <c>wVk</c> is 0), all in one <c>SendInput</c> so nothing can be inserted
    /// between two units of a surrogate pair. Each event carries <see cref="InjectionMarker.MediaStation"/> in <c>dwExtraInfo</c>, so the hook does not turn
    /// them into Actions (AD-8). Returns <c>true</c> only when the system took every event; an empty text sends nothing and returns <c>false</c>.
    /// </summary>
    /// <param name="text">The text to type; it is never logged (AD-13).</param>
    public static unsafe bool TrySendUnicode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return false;
        }

        var marker = (nuint)InjectionMarker.MediaStation;
        var inputs = new INPUT[text.Length * 2];
        for (var i = 0; i < text.Length; i++)
        {
            var down = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
            down.Anonymous.ki = new KEYBDINPUT
            {
                wScan = text[i],
                dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE,
                dwExtraInfo = marker,
            };

            var up = down;
            up.Anonymous.ki.dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE | KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;

            inputs[i * 2] = down;
            inputs[(i * 2) + 1] = up;
        }

        var sent = PInvoke.SendInput(inputs, sizeof(INPUT));
        return sent == (uint)inputs.Length;
    }
}
