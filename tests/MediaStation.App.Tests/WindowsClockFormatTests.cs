using System.Globalization;
using MediaStation.App.Platform.System;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Tests;

/// <summary>E01-REQ-13 (ticket 1.8): the hour format of Windows from the short time pattern.</summary>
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

    // .NET keeps the culture of the user with the pattern that it read once. After a signal of a change, Reread must drop it and read Windows again.
    [Fact]
    public void Reread_drops_the_culture_that_the_process_keeps()
    {
        var kept = CultureInfo.CurrentCulture;

        var format = WindowsClockFormat.Reread();

        Assert.NotSame(kept, CultureInfo.CurrentCulture);
        Assert.Equal(WindowsClockFormat.Current(), format);
    }
}
