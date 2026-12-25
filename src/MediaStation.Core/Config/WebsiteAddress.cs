using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Config;

/// <summary>The one rule for the address of an own website tile (AD-24, AD-31) and for the name it gives (AD-27).</summary>
public static partial class WebsiteAddress
{
    public const int MaxLength = 2048;

    private const string SecurePrefix = "https://";

    /// <summary>
    /// Accepts an absolute <c>http</c> or <c>https</c> address with a host and without a login, of at most
    /// <see cref="MaxLength"/> characters, without white space and control characters. <paramref name="url"/> is the
    /// accepted text as it is: the canonical form can be longer than the text, so a second check of it could differ. The
    /// browser takes the canonical form (<see cref="Uri.AbsoluteUri"/>) at the navigation.
    /// </summary>
    public static bool TryParse(string? text, out string url)
    {
        url = "";
        if (text is null || text.Length > MaxLength || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return false;
        }

        var prefix = text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "http://".Length
            : text.StartsWith(SecurePrefix, StringComparison.OrdinalIgnoreCase) ? SecurePrefix.Length
            : 0;
        if (prefix == 0)
        {
            return false;
        }

        // Uri drops an empty login ("https://@host"), so the authority is read from the text.
        var end = text.IndexOfAny(['/', '\\', '?', '#'], prefix);
        var authority = text[prefix..(end < 0 ? text.Length : end)];
        if (authority.Length == 0
            || authority.Contains('@')
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Host.Length == 0)
        {
            return false;
        }

        url = text;
        return true;
    }

    /// <summary>
    /// The address that the user typed (E02-REQ-02): outer spaces go, and <c>https://</c> is added when the text does not
    /// start with <c>http://</c> or <c>https://</c>. A start <c>letters:</c> is another scheme, unless a port stands after
    /// the colon (<c>nas.local:8080</c>). <c>http:</c> and <c>https:</c> without <c>//</c> are never a host, also before a number.
    /// </summary>
    /// <returns>The accepted address, or <c>null</c> when the text is no address.</returns>
    public static string? Accept(string? typed)
    {
        if (typed is null)
        {
            return null;
        }

        var text = typed.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !text.StartsWith(SecurePrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (OtherScheme().IsMatch(text))
            {
                return null;
            }

            text = SecurePrefix + text;
        }

        return TryParse(text, out var url) ? url : null;
    }

    /// <summary>The name of a tile from its address: the host, cut to <see cref="TextFieldRules.MaxTileTitleElements"/> text elements.</summary>
    /// <param name="url">An accepted address.</param>
    public static string TitleOf(string url)
    {
        var host = new Uri(url).Host;
        var info = new StringInfo(host);
        return info.LengthInTextElements <= TextFieldRules.MaxTileTitleElements
            ? host
            : info.SubstringByTextElements(0, TextFieldRules.MaxTileTitleElements);
    }

    // A scheme as in RFC 3986, but not before a port: 1 to 5 digits, then the end or "/", "?", "#". "https:8443" is a cut address, not the host "https".
    [GeneratedRegex(@"^(?:[Hh][Tt][Tt][Pp][Ss]?:|[A-Za-z][A-Za-z0-9+.\-]*:(?![0-9]{1,5}(?:[/?#]|\z)))")]
    private static partial Regex OtherScheme();
}
