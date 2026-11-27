using System.Text.RegularExpressions;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The one rule for the name of a version folder (AD-17, ticket 11.11), and the one normalization of an install root. The CLI
/// (<c>--rollback-to</c>), the target of a version switch, the handoff, the supervisor and the version folder store all use them.
/// The package name in <c>tools/install.ps1</c>, <c>tools/package.ps1</c> and <c>.github/workflows/release.yml</c> follows this rule
/// with known differences that stay on purpose: the scripts use <c>\d</c> and <c>$</c>, and <c>-notmatch</c> in them ignores case.
/// </summary>
public static class VersionFolder
{
    public const string ExeName = "MediaStation.exe";

    /// <summary>The name of the MediaStation process, without the extension.</summary>
    public const string ProcessName = "MediaStation";

    /// <summary>An install root with <c>\</c> separators and no trailing <c>\</c>. Core does not use <c>System.IO.Path</c> (AD-3).</summary>
    public static string NormalizeRoot(string path) => path.Replace('/', '\\').TrimEnd('\\');

    // \z, not $: "$" also matches before a trailing newline.
    private static readonly Regex Name = new(@"^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?\z", RegexOptions.CultureInvariant);

    public static bool IsValidName(string? name) => name is not null && Name.IsMatch(name);
}
