using System;
using System.Text.RegularExpressions;
using MediaStation.Core.Supervise;

namespace MediaStation.Core.Update;

/// <summary>
/// The <c>.sha256</c> file of a package (ticket 11.10, <c>sha256sum</c> format): one line <c>&lt;64 hex&gt;  &lt;zip name&gt;</c>, LF or CRLF after it. The Updater reads the sum
/// from it and compares it with the sum of the zip it downloaded. Pure.
/// </summary>
public static class Sha256File
{
    public const string ChecksumFileInvalid = "checksumFileInvalid";

    // \z, not $: "$" also matches before a trailing newline. The name may not hold a line break, so a second line never matches.
    private static readonly Regex Line = new(@"^([0-9A-Fa-f]{64})  ([^\r\n]+)(?:\r?\n)?\z", RegexOptions.CultureInvariant);

    /// <summary>The sum in lower case, or <c>checksumFileInvalid</c> when the text is not exactly one such line for <paramref name="zipName"/>.</summary>
    public static RequestParse<string> Parse(string text, string zipName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(zipName);

        var match = Line.Match(text);
        if (!match.Success || !string.Equals(match.Groups[2].Value, zipName, StringComparison.Ordinal))
        {
            return new RequestParse<string>.Invalid(ChecksumFileInvalid);
        }

        return new RequestParse<string>.Parsed(match.Groups[1].Value.ToLowerInvariant());
    }
}
