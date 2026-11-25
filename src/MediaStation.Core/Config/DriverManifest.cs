using System;
using System.Collections.Generic;
using System.Text.Json;

namespace MediaStation.Core.Config;

/// <summary>
/// <c>web/page/drivers/&lt;service&gt;/manifest.json</c> (AD-6): jedyne miejsce start URL serwisu. Host czyta plik z dysku
/// przy każdym starcie (hotfix, AD-13), a Core tylko go parsuje.
/// </summary>
/// <param name="Service">Nazwa serwisu; musi być równa <c>service</c> wpisu <c>apps.json</c>.</param>
/// <param name="Matches">
/// Patterns of every origin the service legitimately stands on (<see cref="MatchPattern"/>, AD-6); the host reads them
/// only at adoption, to tell a document outside the app (AD-10).
/// </param>
/// <param name="StartUrl">Bezwzględny adres <c>https</c>, na który host nawiguje po instalacji bindingu i skryptu. It matches one of <paramref name="Matches"/>.</param>
/// <param name="DriverVersion">Wersja drivera, którą strona odsyła w <c>hello</c>.</param>
public sealed record DriverManifest(string Service, IReadOnlyList<string> Matches, string StartUrl, string DriverVersion)
{
    private static readonly HashSet<string> KnownFields = new(StringComparer.Ordinal)
    {
        "service", "matches", "startUrl", "driverVersion",
    };

    /// <summary>
    /// Czysty parser: zwraca manifest albo powód odrzucenia (zły JSON, brak pola, nieznane pole, inny <c>service</c>,
    /// <c>startUrl</c> nie jest bezwzględnym <c>https</c>, wzorzec <c>matches</c> spoza składni <see cref="MatchPattern"/>,
    /// <c>startUrl</c> spoza wzorców). Nigdy nie rzuca.
    /// </summary>
    public static DriverManifestResult Parse(string? json, string expectedService)
    {
        ArgumentNullException.ThrowIfNull(expectedService);

        if (string.IsNullOrWhiteSpace(json))
        {
            return DriverManifestResult.Rejected("pusty plik");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return DriverManifestResult.Rejected("oczekiwano obiektu JSON");
            }

            foreach (var property in root.EnumerateObject())
            {
                if (!KnownFields.Contains(property.Name))
                {
                    return DriverManifestResult.Rejected($"nieznane pole „{property.Name}”");
                }
            }

            if (!TryString(root, "service", out var service))
            {
                return DriverManifestResult.Rejected("brak tekstowego pola „service”");
            }

            if (!string.Equals(service, expectedService, StringComparison.Ordinal))
            {
                return DriverManifestResult.Rejected($"service „{service}” różni się od „{expectedService}” z apps.json");
            }

            if (!root.TryGetProperty("matches", out var matchesElement) || matchesElement.ValueKind != JsonValueKind.Array)
            {
                return DriverManifestResult.Rejected("brak tablicy „matches”");
            }

            var matches = new List<string>();
            foreach (var match in matchesElement.EnumerateArray())
            {
                if (match.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(match.GetString()))
                {
                    return DriverManifestResult.Rejected("„matches” musi zawierać niepuste teksty");
                }

                var pattern = match.GetString()!;
                if (MatchPattern.Validate(pattern) is { } invalid)
                {
                    return DriverManifestResult.Rejected($"wzorzec „{pattern}” w „matches”: {invalid}");
                }

                matches.Add(pattern);
            }

            if (matches.Count == 0)
            {
                return DriverManifestResult.Rejected("„matches” nie może być puste");
            }

            if (!TryString(root, "startUrl", out var startUrl))
            {
                return DriverManifestResult.Rejected("brak tekstowego pola „startUrl”");
            }

            if (!Uri.TryCreate(startUrl, UriKind.Absolute, out var uri)
                || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
            {
                return DriverManifestResult.Rejected($"startUrl „{startUrl}” nie jest bezwzględnym adresem https");
            }

            if (!matches.Exists(pattern => MatchPattern.Matches(pattern, uri)))
            {
                return DriverManifestResult.Rejected($"startUrl „{startUrl}” nie pasuje do żadnego wzorca „matches”");
            }

            if (!TryString(root, "driverVersion", out var driverVersion))
            {
                return DriverManifestResult.Rejected("brak tekstowego pola „driverVersion”");
            }

            return new DriverManifestResult(new DriverManifest(service, matches, startUrl, driverVersion), null);
        }
        catch (JsonException)
        {
            return DriverManifestResult.Rejected("niepoprawny JSON");
        }
    }

    /// <summary>
    /// The main frame <paramref name="url"/> is a document of the app: its scheme and host match one of
    /// <see cref="Matches"/> (AD-10, "Dokument spoza aplikacji"); <c>false</c> for a known URL outside them
    /// (<c>edge://newtab/</c>, <c>about:blank</c>, another origin) and <c>null</c> when the URL is unknown or unparsable.
    /// </summary>
    public bool? IsAppDocument(string? url)
    {
        if (!MatchPattern.TryParseUrl(url, out var uri))
        {
            return null;
        }

        foreach (var pattern in Matches)
        {
            if (MatchPattern.Matches(pattern, uri))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Classifies the main frame document from the frame tree's <c>url</c> and <c>unreachableUrl</c> (AD-10, "Dokument spoza
    /// aplikacji"). A document of the app is <see cref="FrameKind.App"/> and an unknown or unparsable <c>url</c> is
    /// <see cref="FrameKind.Unknown"/> (both go the document path). Any other known URL is <see cref="FrameKind.Foreign"/>
    /// with the one navigation that leads back: <see cref="StartUrl"/>, or, for a network error page (<c>chrome-error</c>
    /// scheme) whose <c>unreachableUrl</c> is itself a document of the app, that address in full (DW-204). An
    /// <c>unreachableUrl</c> next to any other scheme is ignored. The origins in the result are for the log and never
    /// carry a path or a query.
    /// </summary>
    public FrameClassification ClassifyFrame(string? url, string? unreachableUrl)
    {
        switch (IsAppDocument(url))
        {
            case true:
                return new FrameClassification(FrameKind.App, null, null, MatchPattern.LogOrigin(url), null);
            case null:
                return new FrameClassification(FrameKind.Unknown, null, null, null, null);
        }

        var origin = MatchPattern.LogOrigin(url);
        string? unreachableOrigin = null;
        var navigateUrl = StartUrl;
        var target = FrameTarget.StartUrl;
        if (MatchPattern.TryParseUrl(url, out var uri)
            && string.Equals(uri.Scheme, ErrorPageScheme, StringComparison.OrdinalIgnoreCase)
            && MatchPattern.TryParseUrl(unreachableUrl, out _))
        {
            unreachableOrigin = MatchPattern.LogOrigin(unreachableUrl);
            if (IsAppDocument(unreachableUrl) == true)
            {
                navigateUrl = unreachableUrl!;
                target = FrameTarget.UnreachableUrl;
            }
        }

        return new FrameClassification(FrameKind.Foreign, navigateUrl, target, origin, unreachableOrigin);
    }

    /// <summary>The scheme of Chromium's network error page (<c>chrome-error://chromewebdata/</c>).</summary>
    private const string ErrorPageScheme = "chrome-error";

    private static bool TryString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(element.GetString()))
        {
            return false;
        }

        value = element.GetString()!;
        return true;
    }
}

/// <summary>Wynik <see cref="DriverManifest.Parse"/>: dokładnie jedno z <see cref="Manifest"/> i <see cref="Reason"/> nie jest <c>null</c>.</summary>
public sealed record DriverManifestResult(DriverManifest? Manifest, string? Reason)
{
    public static DriverManifestResult Rejected(string reason) => new(null, reason);
}
