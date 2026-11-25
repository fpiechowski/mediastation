using System;
using System.Diagnostics.CodeAnalysis;

namespace MediaStation.Core.Config;

/// <summary>
/// URL patterns of a driver manifest (<c>matches</c>, AD-6) in the Chromium match pattern syntax, narrowed to what a
/// streaming service needs: <c>&lt;scheme&gt;://&lt;host&gt;/&lt;path&gt;</c> with the scheme <c>*</c> (<c>http</c> or
/// <c>https</c>), <c>http</c> or <c>https</c>, the host <c>*</c>, <c>*.</c> plus a host (that host and its subdomains) or a
/// host, no port and no <c>&lt;all_urls&gt;</c>. Matching compares only the scheme and the host: the path of the pattern and
/// the port of the URL do not count, so <c>history.pushState</c> within the service never changes the result (AD-10,
/// "Dokument spoza aplikacji"). Pure functions; nothing here throws on bad input.
/// </summary>
public static class MatchPattern
{
    private const string SchemeSeparator = "://";

    /// <summary>
    /// <c>null</c> when <paramref name="pattern"/> is a valid pattern, otherwise the reason in Polish, like the other
    /// reasons of <see cref="DriverManifest.Parse"/>.
    /// </summary>
    public static string? Validate(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return "pusty wzorzec";
        }

        if (pattern == "<all_urls>")
        {
            return "<all_urls> nie jest dozwolony";
        }

        foreach (var c in pattern)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                return "wzorzec zawiera biały znak";
            }
        }

        var separator = pattern.IndexOf(SchemeSeparator, StringComparison.Ordinal);
        if (separator < 0)
        {
            return "brak „://” po schemacie";
        }

        var scheme = pattern[..separator];
        if (scheme is not ("*" or "http" or "https"))
        {
            return $"schemat „{scheme}” nie jest jednym z *, http, https";
        }

        var rest = pattern[(separator + SchemeSeparator.Length)..];
        var slash = rest.IndexOf('/', StringComparison.Ordinal);
        if (slash < 0)
        {
            return "brak ścieżki po hoście (np. „/*”)";
        }

        var host = rest[..slash];
        if (host.Length == 0)
        {
            return "pusty host";
        }

        if (host.Contains(':', StringComparison.Ordinal))
        {
            return "port w hoście nie jest dozwolony";
        }

        if (host == "*")
        {
            return null;
        }

        var name = host.StartsWith("*.", StringComparison.Ordinal) ? host[2..] : host;
        if (name.Contains('*', StringComparison.Ordinal))
        {
            return "„*” w hoście tylko jako cały host albo na początku („*.”)";
        }

        return Uri.CheckHostName(name) is UriHostNameType.Dns or UriHostNameType.IPv4
            ? null
            : $"host „{host}” nie jest nazwą hosta";
    }

    /// <summary>
    /// The scheme and the host of <paramref name="url"/> match <paramref name="pattern"/>; the path and the port do not
    /// count. The host is compared exactly, as in a Chromium match pattern (no implicit <c>www</c>), except that one
    /// trailing dot of the URL's host is ignored; a host with two trailing dots or only a dot matches nothing (DW-206).
    /// An invalid pattern matches nothing.
    /// </summary>
    public static bool Matches(string pattern, Uri url)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(url);
        if (!url.IsAbsoluteUri || Validate(pattern) is not null)
        {
            return false;
        }

        var separator = pattern.IndexOf(SchemeSeparator, StringComparison.Ordinal);
        var scheme = pattern[..separator];
        var rest = pattern[(separator + SchemeSeparator.Length)..];
        var host = rest[..rest.IndexOf('/', StringComparison.Ordinal)].ToLowerInvariant();

        var urlScheme = url.Scheme.ToLowerInvariant();
        var schemeMatches = scheme == "*"
            ? urlScheme is "http" or "https"
            : urlScheme == scheme;
        if (!schemeMatches)
        {
            return false;
        }

        // One trailing dot is the same host (`www.netflix.com.` = `www.netflix.com`, DW-206); two dots or a bare dot are not a host.
        var urlHost = url.IdnHost.ToLowerInvariant();
        if (urlHost.EndsWith('.'))
        {
            urlHost = urlHost[..^1];
            if (urlHost.Length == 0 || urlHost.EndsWith('.'))
            {
                return false;
            }
        }

        if (host == "*")
        {
            return urlHost.Length > 0;
        }

        if (host.StartsWith("*.", StringComparison.Ordinal))
        {
            var name = host[2..];
            return urlHost == name || urlHost.EndsWith("." + name, StringComparison.Ordinal);
        }

        return urlHost == host;
    }

    /// <summary>An absolute URL from the frame tree; <c>false</c> for <c>null</c>, an empty string and anything unparsable.</summary>
    public static bool TryParseUrl(string? url, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        return !string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out uri);
    }

    /// <summary>
    /// The origin of <paramref name="url"/> for the log, never with a path or a query (AD-10): <c>scheme://host[:port]</c>
    /// for <c>http</c> and <c>https</c> (without user info and without the default port), the scheme with its colon
    /// (<c>edge:</c>, <c>about:</c>) for any other scheme, and <c>null</c> when the URL is unknown.
    /// </summary>
    public static string? LogOrigin(string? url)
    {
        if (!TryParseUrl(url, out var uri))
        {
            return null;
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme is not ("http" or "https"))
        {
            return scheme + ":";
        }

        return uri.IsDefaultPort
            ? $"{scheme}://{uri.Host}"
            : $"{scheme}://{uri.Host}:{uri.Port}";
    }
}
