using System;
using System.Linq;

namespace MediaStation.Core.Config;

/// <summary>The one rule for the address of an own website tile (AD-24, AD-31).</summary>
public static class WebsiteAddress
{
    public const int MaxLength = 2048;

    /// <summary>
    /// Accepts an absolute <c>http</c> or <c>https</c> address with a host and without a login, of at most
    /// <see cref="MaxLength"/> characters, without white space and control characters. <paramref name="url"/> is the
    /// canonical form (<see cref="Uri.AbsoluteUri"/>).
    /// </summary>
    public static bool TryParse(string? text, out string url)
    {
        url = "";
        if (text is null || text.Length > MaxLength || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return false;
        }

        var prefix = text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "http://".Length
            : text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "https://".Length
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

        url = uri.AbsoluteUri;
        return true;
    }
}
