using System;
using System.Collections.Generic;

namespace MediaStation.Core.Config;

/// <summary>Services with their own driver (AD-31, E02-REQ-03): an address of one has a built-in tile that works with the arrow keys.</summary>
public static class KnownServices
{
    /// <remarks>The patterns of a manifest name only <c>https</c>; an <c>http</c> address of the same host belongs to the same service.</remarks>
    /// <returns>
    /// The <c>appId</c> of the first <c>web</c> entry of <paramref name="registry"/> whose manifest matches <paramref name="url"/>, or <c>null</c>.
    /// </returns>
    public static string? Find(string url, IEnumerable<AppEntry> registry, IReadOnlyDictionary<string, DriverManifest> manifests)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(manifests);

        const string Plain = "http://";
        var secure = url.StartsWith(Plain, StringComparison.OrdinalIgnoreCase) ? "https://" + url[Plain.Length..] : url;
        foreach (var app in registry)
        {
            if (app is WebApp web && manifests.TryGetValue(web.Service, out var manifest) && manifest.IsAppDocument(secure) == true)
            {
                return web.Id;
            }
        }

        return null;
    }
}
