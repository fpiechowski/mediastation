using System.Collections.Generic;
using System.Management;

namespace MediaStation.App.Platform.System;

/// <summary>Command lines of processes through WMI (<c>Win32_Process</c>), for adopting a live app after a restart.</summary>
internal static class ProcessCommandLines
{
    /// <summary>Pairs <c>(pid, commandLine)</c> of the <c>msedge.exe</c> and <c>chrome.exe</c> processes (browser adoption, story 6.5); slow: call off the Orchestrator loop.</summary>
    public static IReadOnlyList<KeyValuePair<int, string>> Browsers()
    {
        var result = new List<KeyValuePair<int, string>>();
        using var searcher = new ManagementObjectSearcher(
            "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'msedge.exe' OR Name = 'chrome.exe'");
        using var rows = searcher.Get();
        foreach (var row in rows)
        {
            using (row)
            {
                if (row["CommandLine"] is string line && row["ProcessId"] is uint pid)
                {
                    result.Add(new KeyValuePair<int, string>((int)pid, line));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Every process with an image path and a command line through WMI (<c>Win32_Process</c>); rows missing either are skipped. The adoption of the
    /// Moonlight client and of a native program finds a process by its path and arguments, not by its name (the dev stand-in of Moonlight has another
    /// one). Slow: call off the Orchestrator loop.
    /// </summary>
    public static IReadOnlyList<ProcessCommandLine> All()
    {
        var result = new List<ProcessCommandLine>();
        using var searcher = new ManagementObjectSearcher("SELECT ProcessId, ExecutablePath, CommandLine FROM Win32_Process");
        using var rows = searcher.Get();
        foreach (var row in rows)
        {
            using (row)
            {
                if (row["ExecutablePath"] is string path && !string.IsNullOrWhiteSpace(path)
                    && row["CommandLine"] is string line && !string.IsNullOrWhiteSpace(line)
                    && row["ProcessId"] is uint pid)
                {
                    result.Add(new ProcessCommandLine((int)pid, path, line));
                }
            }
        }

        return result;
    }
}
