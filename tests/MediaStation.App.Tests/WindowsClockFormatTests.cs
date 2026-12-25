using System.Globalization;
using System.Windows.Threading;
using MediaStation.App.Platform.System;
using MediaStation.Core.Contracts;
using Windows.Win32;

namespace MediaStation.App.Tests;

/// <summary>E01-REQ-13 (tickets 1.8 and 1.9): the hour format of Windows from the short time pattern.</summary>
public class WindowsClockFormatTests
{
    [Theory]
    [InlineData("HH:mm", ClockFormat.H24)]
    [InlineData("H:mm", ClockFormat.H24)]
    [InlineData("HH 'h' mm", ClockFormat.H24)]
    [InlineData("HH \\h mm", ClockFormat.H24)]
    [InlineData("h:mm tt", ClockFormat.H12)]
    [InlineData("tt h:mm", ClockFormat.H12)]
    [InlineData("hh:mm", ClockFormat.H12)]
    [InlineData("'H' h:mm", ClockFormat.H12)]
    [InlineData("\"H\" h:mm", ClockFormat.H12)]
    [InlineData("", ClockFormat.H24)]
    public void The_pattern_gives_the_format(string pattern, ClockFormat expected) => Assert.Equal(expected, WindowsClockFormat.Of(pattern));

    // WPF sets a culture of its own on the thread in each Dispatcher operation, and .NET keeps the pattern of that object. The format must come from
    // Windows, not from the culture of the thread.
    [Fact]
    public void Reread_gives_the_format_of_Windows_when_the_thread_has_a_culture_of_its_own()
    {
        var windows = FormatOfWindows();
        var opposite = CultureOfTheOtherFormat(windows);

        StaThread.Run(() =>
        {
            SetCulture(opposite, windows);

            Assert.Equal(windows, WindowsClockFormat.Reread());
        });
    }

    // The signal of a change comes to the UI thread as a Dispatcher operation.
    [Fact]
    public void Reread_gives_the_format_of_Windows_in_a_dispatcher_operation()
    {
        var windows = FormatOfWindows();
        var opposite = CultureOfTheOtherFormat(windows);
        ClockFormat? read = null;

        StaThread.Run(() =>
        {
            SetCulture(opposite, windows);
            var dispatcher = Dispatcher.CurrentDispatcher;
            dispatcher.BeginInvoke(() =>
            {
                Assert.Equal(opposite.DateTimeFormat.ShortTimePattern, CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern);
                read = WindowsClockFormat.Reread();
            });
            dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
            Dispatcher.Run();
        });

        Assert.Equal(windows, read);
    }

    // The start and the signal of a change give the same format (BUG-04).
    [Fact]
    public void Current_and_Reread_give_the_same_format_when_the_thread_has_a_culture_of_its_own()
    {
        var windows = FormatOfWindows();
        var opposite = CultureOfTheOtherFormat(windows);

        StaThread.Run(() =>
        {
            SetCulture(opposite, windows);

            Assert.Equal((windows, windows), (WindowsClockFormat.Current(), WindowsClockFormat.Reread()));
        });
    }

    // On a computer with 24 hours the other reads also pass when the read always gives 24 hours. A locale that is not the locale of the user has no
    // change of the user, so its format is known.
    [Fact]
    public void The_read_gives_12_hours_for_a_locale_with_12_hours()
    {
        var locale = CultureInfo.CurrentCulture.Name == "en-US" ? "en-CA" : "en-US";

        Assert.Equal(ClockFormat.H12, WindowsClockFormat.Read(locale));
    }

    // Windows gives no pattern for a locale name that it does not know. The start must not get an exception then.
    [Fact]
    public void The_read_gives_24_hours_when_Windows_gives_no_pattern()
    {
        const string unknown = "!";

        Assert.Equal(0, PInvoke.GetLocaleInfoEx(unknown, PInvoke.LOCALE_SSHORTTIME, new char[80]));
        Assert.Equal(ClockFormat.H24, WindowsClockFormat.Read(unknown));
    }

    // The expected format does not use the read of the production code: a new thread that does not take the culture of this one reads the culture of
    // the user, after .NET drops what it keeps.
    private static ClockFormat FormatOfWindows()
    {
        var pattern = "";
        var thread = new Thread(() =>
        {
            CultureInfo.CurrentCulture.ClearCachedData();
            pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern;
        });
        thread.UnsafeStart();
        thread.Join();
        return WindowsClockFormat.Of(pattern);
    }

    private static CultureInfo CultureOfTheOtherFormat(ClockFormat windows)
    {
        var culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = windows == ClockFormat.H24 ? "h:mm tt" : "HH:mm";
        return culture;
    }

    // Call only on a thread of the test: the culture ends with the thread. Without the difference a test passes with a read of the thread culture.
    private static void SetCulture(CultureInfo culture, ClockFormat windows)
    {
        CultureInfo.CurrentCulture = culture;
        Assert.NotEqual(windows, WindowsClockFormat.Of(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern));
    }
}
