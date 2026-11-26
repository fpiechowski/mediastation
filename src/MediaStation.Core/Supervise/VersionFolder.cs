using System.Text.RegularExpressions;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The one rule for the name of a version folder (AD-17, ticket 11.11). The CLI (<c>--rollback-to</c>), the target of a
/// version switch and the handoff all use it, and it is the same rule as the package name in <c>tools/install.ps1</c>.
/// </summary>
public static class VersionFolder
{
    public const string ExeName = "MediaStation.exe";

    // \z, not $: "$" also matches before a trailing newline.
    private static readonly Regex Name = new(@"^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?\z", RegexOptions.CultureInvariant);

    public static bool IsValidName(string? name) => name is not null && Name.IsMatch(name);
}
