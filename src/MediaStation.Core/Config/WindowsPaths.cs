using System.Text.RegularExpressions;

namespace MediaStation.Core.Config;

/// <summary>
/// The one rule for "is this a fully qualified Windows path". Core does not use <c>System.IO.Path</c> (AD-3), so the shape is
/// judged by a pattern; <c>moonlightExe</c> (config) and <c>dataRoot</c> (<c>install.json</c>, AD-17) share it.
/// </summary>
internal static class WindowsPaths
{
    // A drive path (`C:\x`, `C:/x`) or a UNC path (`\\server\share`).
    private static readonly Regex FullyQualified = new(@"^(?:[A-Za-z]:[\\/]|\\\\[^\\/]+[\\/])", RegexOptions.CultureInvariant);

    public static bool IsFullyQualified(string path) => FullyQualified.IsMatch(path);
}
