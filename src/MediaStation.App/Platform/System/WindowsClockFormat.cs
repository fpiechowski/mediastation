using System.Globalization;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The hour format of Windows (E01-REQ-13) from the short time pattern of the current culture: <c>H</c> outside quotes means 24 hours, and <c>h</c>
/// alone means 12 hours. A quoted or escaped letter is text of the pattern. A pattern with no hour letter gives 24 hours.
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

    /// <summary>The format of the current culture, with what the user changed in the regional settings.</summary>
    public static ClockFormat Current() => Of(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern);

    /// <summary>The same after a change in Windows: the cultures that .NET keeps are dropped first.</summary>
    public static ClockFormat Reread()
    {
        CultureInfo.CurrentCulture.ClearCachedData();
        return Current();
    }
}
