using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MediaStation.Core.Moonlight;
using Microsoft.Win32;

namespace MediaStation.App.Hosts.Moonlight;

/// <summary>The "Apps" entries of the registry, in both views, and the version resources of files (AD-29).</summary>
internal sealed class WindowsMoonlightFiles : IMoonlightFiles
{
    public IReadOnlyList<string> AppsCandidates()
    {
        var found = new List<string>();
        foreach (var hive in (RegistryHive[])[RegistryHive.LocalMachine, RegistryHive.CurrentUser])
        {
            foreach (var view in (RegistryView[])[RegistryView.Registry64, RegistryView.Registry32])
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var apps = root.OpenSubKey(MoonlightProgramRules.UninstallKey);
                foreach (var name in apps?.GetSubKeyNames() ?? [])
                {
                    using var app = apps!.OpenSubKey(name);
                    found.AddRange(Candidates(app?.GetValue("InstallLocation") as string, app?.GetValue("DisplayIcon") as string));
                }
            }
        }

        return found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public MoonlightFile? Read(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var info = FileVersionInfo.GetVersionInfo(path);
        var version = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);

        // A file with no version resource gives zeros: an unknown version, not an old one.
        return new MoonlightFile(info.ProductName, string.IsNullOrWhiteSpace(info.FileVersion) || version == new Version(0, 0, 0) ? null : version);
    }

    // The folder of the installation, and the icon when it is the program itself (`"C:\…\Moonlight.exe",0`).
    internal static IEnumerable<string> Candidates(string? installLocation, string? displayIcon)
    {
        if (!string.IsNullOrWhiteSpace(installLocation))
        {
            yield return Path.Combine(MoonlightProgramRules.Normalize(installLocation), MoonlightProgramRules.FileName);
        }

        if (string.IsNullOrWhiteSpace(displayIcon))
        {
            yield break;
        }

        var icon = displayIcon.Trim();
        var comma = icon.LastIndexOf(',');
        if (comma > 0 && int.TryParse(icon.AsSpan(comma + 1), out _))
        {
            icon = icon[..comma];
        }

        icon = MoonlightProgramRules.Normalize(icon);
        if (string.Equals(Path.GetFileName(icon), MoonlightProgramRules.FileName, StringComparison.OrdinalIgnoreCase))
        {
            yield return icon;
        }
    }
}
