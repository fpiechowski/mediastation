using System;
using MediaStation.Core.Contracts;
using Windows.Win32;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The hour format of Windows (E01-REQ-13) from its short time pattern: <c>H</c> outside quotes means 24 hours, and <c>h</c> alone means 12 hours. A
/// quoted or escaped letter is text of the pattern. A pattern with no hour letter gives 24 hours. The pattern comes from Windows, not from the culture
/// of the thread: WPF sets a culture of its own in each Dispatcher operation, and .NET keeps the pattern of that object after a change.
/// </summary>
internal static class WindowsClockFormat
{
    public static ClockFormat Of(string shortTimePattern)
    {
        var twelve = false;
        var quote = '\0';
        for (var i = 0; i < shortTimePattern.Length; i++)
        {
            var current = shortTimePattern[i];
            if (current == '\\')
            {
                i++;
            }
            else if (quote != '\0')
            {
                quote = current == quote ? '\0' : quote;
            }
            else if (current is '\'' or '"')
            {
                quote = current;
            }
            else if (current == 'H')
            {
                return ClockFormat.H24;
            }
            else
            {
                twelve |= current == 'h';
            }
        }

        return twelve ? ClockFormat.H12 : ClockFormat.H24;
    }

    /// <summary>The format that Windows has now, with what the user changed in the regional settings. Gives 24 hours when Windows gives no pattern.</summary>
    public static ClockFormat Current() => Read(null);

    /// <summary>The read for a locale name of Windows. A null name is the locale of the user. A test gives a name that Windows does not know.</summary>
    internal static ClockFormat Read(string? localeName)
    {
        // The longest pattern has 80 characters with the final zero, and the returned length counts that zero.
        Span<char> pattern = stackalloc char[80];
        var length = PInvoke.GetLocaleInfoEx(localeName, PInvoke.LOCALE_SSHORTTIME, pattern);
        return Of(length > 0 ? new string(pattern[..(length - 1)]) : "");
    }

    /// <summary>The same read, for the signal of a change in Windows.</summary>
    public static ClockFormat Reread() => Current();
}
