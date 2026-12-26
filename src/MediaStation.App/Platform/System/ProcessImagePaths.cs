using System.Collections.Generic;
using System.Management;

namespace MediaStation.App.Platform.System;

/// <summary>Image paths of all running processes through WMI (<c>Win32_Process</c>), for the use check of a version folder (<c>VersionFolderStore</c>).</summary>
internal static class ProcessImagePaths
{
    /// <summary>Pairs <c>(pid, ExecutablePath)</c>; rows without a path (system processes, no access) are skipped. Slow: call off the Orchestrator loop.</summary>
    public static IReadOnlyList<KeyValuePair<int, string>> All()
    {
        var result = new List<KeyValuePair<int, string>>();
        using var searcher = new ManagementObjectSearcher("SELECT ProcessId, ExecutablePath FROM Win32_Process");
        using var rows = searcher.Get();
        foreach (var row in rows)
        {
            using (row)
            {
                if (row["ExecutablePath"] is string path && !string.IsNullOrWhiteSpace(path) && row["ProcessId"] is uint pid)
                {
                    result.Add(new KeyValuePair<int, string>((int)pid, path));
                }
            }
        }

        return result;
    }
}
