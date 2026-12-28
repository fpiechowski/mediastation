using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Config;

/// <summary>The app registry (AD-24, AD-26): the entries of <c>apps.json</c>, then the own tiles of the user.</summary>
public static class AppRegistry
{
    /// <summary>
    /// The registry has exactly one tile of the whole Moonlight application (AD-25). When the <c>apps.json</c> of the user has no <c>moonlight</c> entry in app
    /// mode, this appends the internal one and gives its id; the tile is hidden by default, and it shows when the store of Moonlight cannot be read (AD-29).
    /// With such an entry, <paramref name="apps"/> comes back with a <c>null</c> id.
    /// </summary>
    public static (AppsConfig Registry, string? AddedId) WithMoonlightApp(AppsConfig apps, IReadOnlyList<AppEntry> ownApps)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(ownApps);

        if (apps.Apps.Any(static app => app is MoonlightApp { IsAppMode: true }))
        {
            return (apps, null);
        }

        var taken = new HashSet<string>(apps.Apps.Concat(ownApps).Select(static app => app.Id), StringComparer.Ordinal);
        var id = BuiltInConfig.MoonlightAppId;
        for (var i = 2; taken.Contains(id); i++)
        {
            id = $"{BuiltInConfig.MoonlightAppId}-{i}";
        }

        return (new AppsConfig([.. apps.Apps, BuiltInConfig.MoonlightTile(id)]), id);
    }

    /// <summary>
    /// The internal entry <c>link</c> (AD-26): a website with a profile and a cursor of its own that opens the website of Moonlight. It is no tile: the home
    /// screen, the settings and the order do not have it. Its id is free in <paramref name="registry"/>, as in <see cref="WithMoonlightApp"/>.
    /// </summary>
    public static WebsiteApp LinkEntry(AppsConfig registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var taken = new HashSet<string>(registry.Apps.Select(static app => app.Id), StringComparer.Ordinal);
        var id = BuiltInConfig.LinkAppId;
        for (var i = 2; taken.Contains(id); i++)
        {
            id = $"{BuiltInConfig.LinkAppId}-{i}";
        }

        return new WebsiteApp(id, AppCategory.Game, "Moonlight", MoonlightProgramRules.DownloadUrl);
    }

    /// <summary>The internal entry of the game session (AD-30). Its id is free in <paramref name="registry"/>, as in <see cref="WithMoonlightApp"/>.</summary>
    public static MoonlightApp SessionEntry(IReadOnlyList<AppEntry> registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var taken = new HashSet<string>(registry.Select(static app => app.Id), StringComparer.Ordinal);
        var id = BuiltInConfig.MoonlightSessionId;
        for (var i = 2; taken.Contains(id); i++)
        {
            id = $"{BuiltInConfig.MoonlightSessionId}-{i}";
        }

        return BuiltInConfig.SessionTile(id);
    }

    /// <summary>
    /// Appends <paramref name="ownApps"/> after the entries of <paramref name="apps"/>. An own tile whose id
    /// <c>apps.json</c> already takes is left out, and its id is in <c>Skipped</c>. When no tile is added, the registry
    /// is <paramref name="apps"/> itself.
    /// </summary>
    public static (AppsConfig Registry, IReadOnlyList<string> Skipped) Compose(AppsConfig apps, IReadOnlyList<AppEntry> ownApps)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(ownApps);

        var taken = new HashSet<string>(apps.Apps.Select(static app => app.Id), StringComparer.Ordinal);
        var added = new List<AppEntry>(ownApps.Count);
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
