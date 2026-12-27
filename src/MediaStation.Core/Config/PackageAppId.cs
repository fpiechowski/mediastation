using System.Text.RegularExpressions;

namespace MediaStation.Core.Config;

/// <summary>
/// The shape of the AUMID of a packaged app (AD-31, E02-REQ-17): <c>&lt;name&gt;_&lt;13 characters of the publisher&gt;!&lt;id&gt;</c>, at most 256
/// characters. One rule for <c>preferences.json</c> and for the program list. An AUMID of another shape (a desktop program) is no program of the Store.
/// </summary>
public static partial class PackageAppId
{
    private const int MaxLength = 256;

    public static bool IsValid(string? aumid) => aumid is { Length: <= MaxLength } && Shape().IsMatch(aumid);

    // The classes name both cases, so no rule of letter case of a culture applies.
    [GeneratedRegex(@"^[A-Za-z0-9.\-]+_[A-Za-z0-9]{13}![A-Za-z][A-Za-z0-9.]*\z")]
    private static partial Regex Shape();
}
