using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaStation.Core.Config;

/// <summary>The app registry (AD-24, AD-26): the entries of <c>apps.json</c>, then the own tiles of the user.</summary>
public static class AppRegistry
{
    /// <summary>
    /// Appends <paramref name="ownApps"/> after the entries of <paramref name="apps"/>. An own tile whose id
    /// <c>apps.json</c> already takes is left out, and its id is in <c>Skipped</c>. When no tile is added, the registry
    /// is <paramref name="apps"/> itself.
    /// </summary>
    public static (AppsConfig Registry, IReadOnlyList<string> Skipped) Compose(AppsConfig apps, IReadOnlyList<WebsiteApp> ownApps)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(ownApps);

        var taken = new HashSet<string>(apps.Apps.Select(static app => app.Id), StringComparer.Ordinal);
        var added = new List<WebsiteApp>(ownApps.Count);
        var skipped = new List<string>();
        foreach (var app in ownApps)
        {
            if (taken.Add(app.Id))
            {
                added.Add(app);
            }
            else
            {
                skipped.Add(app.Id);
            }
        }

        return (added.Count == 0 ? apps : new AppsConfig([.. apps.Apps, .. added]), skipped);
    }
}
