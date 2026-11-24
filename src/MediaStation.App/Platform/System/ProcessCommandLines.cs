using System.Collections.Generic;
using System.Management;

namespace MediaStation.App.Platform.System;

/// <summary>Linie poleceń procesów przeglądarek i klienta Moonlight przez WMI (<c>Win32_Process</c>), dla adopcji okna harnessu po restarcie.</summary>
internal static class ProcessCommandLines
{
    /// <summary>Pary <c>(pid, commandLine)</c> procesów <c>msedge.exe</c>, <c>chrome.exe</c> i <c>Moonlight.exe</c>; wolne, wołać poza pętlą Orchestratora.</summary>
    public static IReadOnlyList<KeyValuePair<int, string>> HarnessApps()
    {
        var result = new List<KeyValuePair<int, string>>();
        using var searcher = new ManagementObjectSearcher(
            "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'msedge.exe' OR Name = 'chrome.exe' OR Name = 'Moonlight.exe'");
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
    /// Every process with an image path and a command line through WMI (<c>Win32_Process</c>); rows missing either are skipped. The client of the
    /// Moonlight adoption is found by its path and arguments, not by its name (the dev stand-in has another one). Slow: call off the Orchestrator loop.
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
