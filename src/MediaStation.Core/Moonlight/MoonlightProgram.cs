using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Moonlight;

/// <summary>One file that may be Moonlight and the place it comes from, in the order of the search (AD-29).</summary>
public sealed record MoonlightCandidate(string Path, MoonlightProgramSource Source)
{
    // A path can hold the name of the Windows account, so it is in no ToString().
    public override string ToString() => $"MoonlightCandidate {{ Source = {Source} }}";
}

/// <summary>
/// The rules to find Moonlight (AD-29): the constants and the pure decisions that App, Core and the installer share (AD-32). App reads the registry and the
/// files.
/// </summary>
public static class MoonlightProgramRules
{
    /// <summary>The product name of the version resource of Moonlight.</summary>
    public const string ProductName = "Moonlight";

    /// <summary>The file name of the client.</summary>
    public const string FileName = "Moonlight.exe";

    /// <summary>The folder of the default installation under <c>Program Files</c>.</summary>
    public const string DefaultInstallFolder = "Moonlight Game Streaming";

    /// <summary>The key of "Apps" under <c>HKLM</c> and <c>HKCU</c>.</summary>
    public const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>The website of Moonlight; a message of the Shell carries only <see cref="ShellLink.MoonlightDownload"/>.</summary>
    public const string DownloadUrl = "https://moonlight-stream.org/";

    /// <summary>The oldest version that lists the games of a computer (D13).</summary>
    public static Version MinimumVersion { get; } = new(6, 2, 0);

    /// <summary>How long the start waits for the first search before the first snapshot; after it the state is unknown (INV-4).</summary>
    public static TimeSpan FirstReadLimit { get; } = TimeSpan.FromSeconds(1);

    public static bool IsMoonlight(string? productName) => string.Equals(productName?.Trim(), ProductName, StringComparison.Ordinal);

    /// <summary>A version below <see cref="MinimumVersion"/> is outdated; an unknown version is not.</summary>
    public static MoonlightProgramState StateOf(Version? version) =>
        version is not null && version < MinimumVersion ? MoonlightProgramState.Outdated : MoonlightProgramState.Found;

    /// <summary>The version the screen shows: three parts, or <c>null</c>.</summary>
    public static string? Text(Version? version) => version?.ToString(Math.Min(3, version.Build < 0 ? 2 : 3));

    /// <summary>The state of a shown version text; an unreadable text counts as unknown.</summary>
    public static MoonlightProgramState StateOf(string? version) => StateOf(Version.TryParse(version, out var parsed) ? parsed : null);

    /// <summary>
    /// The candidates in the order of the search: the choice of the user, <c>moonlightExe</c> of <c>settings.json</c>, "Apps" (<paramref name="apps"/>,
    /// <c>HKLM</c> before <c>HKCU</c>) and the default folder. A path that stands twice counts at its first place.
    /// </summary>
    public static IReadOnlyList<MoonlightCandidate> Candidates(string? chosen, string? configured, IEnumerable<string> apps, string? defaultExe)
    {
        ArgumentNullException.ThrowIfNull(apps);

        IEnumerable<MoonlightCandidate?> all =
        [
            Candidate(chosen, MoonlightProgramSource.Choice),
            Candidate(configured, MoonlightProgramSource.Settings),
            .. apps.Select(path => Candidate(path, MoonlightProgramSource.Apps)),
            Candidate(defaultExe, MoonlightProgramSource.Default),
        ];

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return [.. all.OfType<MoonlightCandidate>().Where(candidate => seen.Add(Normalize(candidate.Path)))];
    }

    /// <summary>Whether the two paths name one file: without case, with either slash and without spaces and quotes around them.</summary>
    public static bool SamePath(string? left, string? right) =>
        left is not null && right is not null && string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    /// <summary>A path without the spaces and the quotes around it and with backslashes. A hand-written file can have them.</summary>
    public static string Normalize(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        path = path.Trim();
        if (path.Length > 1 && path[0] == '"' && path[^1] == '"')
        {
            path = path[1..^1];
        }

        return path.Replace('/', '\\');
    }

    /// <summary>Whether <paramref name="path"/> is a full path to an <c>.exe</c> file, the only value of <c>moonlight.program</c>.</summary>
    public static bool IsProgramPath(string? path) =>
        path is not null && WindowsPaths.IsFullyQualified(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    private static MoonlightCandidate? Candidate(string? path, MoonlightProgramSource source) =>
        string.IsNullOrWhiteSpace(path) ? null : new MoonlightCandidate(Normalize(path), source);
}
