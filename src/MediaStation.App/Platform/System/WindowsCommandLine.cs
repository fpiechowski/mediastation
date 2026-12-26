using System;
using System.Collections.Generic;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace MediaStation.App.Platform.System;

/// <summary>The split of a Windows command line by <c>CommandLineToArgvW</c>, shared by the program list and the adoption of a native program.</summary>
internal static class WindowsCommandLine
{
    /// <summary>
    /// The arguments of <paramref name="commandLine"/> without the program (its first element); <c>null</c> for a blank line and when Windows cannot split
    /// the line.
    /// </summary>
    public static unsafe IReadOnlyList<string>? Arguments(string? commandLine)
    {
        // For an empty line CommandLineToArgvW gives the path of the calling process, so a blank line stops here.
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        var parts = PInvoke.CommandLineToArgv(commandLine, out var count);
        if (parts is null)
        {
            return null;
        }

        try
        {
            var arguments = new string[Math.Max(count - 1, 0)];
            for (var i = 1; i < count; i++)
            {
                arguments[i - 1] = parts[i].ToString();
            }

            return arguments;
        }
        finally
        {
            PInvoke.LocalFree((HLOCAL)(IntPtr)parts);
        }
    }
}
