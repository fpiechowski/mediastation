using System;
using System.Linq;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>
/// Snapshot startowy shella z wyniku walidacji configu (AD-11): błędy dają ekran błędu z tą samą listą,
/// a ich brak — placeholder z aplikacjami w stanie <c>notRunning</c> i bez żądania fokusu.
/// </summary>
public static class ShellSnapshotFactory
{
    public static ShellSnapshot FromConfig(ConfigResult result, long rev)
    {
        ArgumentNullException.ThrowIfNull(result);

        var hasErrors = result.Errors.Count > 0;
        var apps = hasErrors ? Array.Empty<AppSnapshot>() : Apps(result.Config);

        return new ShellSnapshot(
            rev,
            hasErrors ? ShellScreen.ConfigError : ShellScreen.Placeholder,
            result.Errors,
            apps,
            null,
            false,
            UpdateSnapshot.None,
            result.Config?.Preferences.UserName ?? string.Empty);
    }

    private static AppSnapshot[] Apps(LoadedConfig? config)
    {
        if (config is null)
        {
            return [];
        }

        // A hidden tile is not in the first snapshot either, so it never shows for a moment at the start; the order of the user is there too.
        return
        [
            .. TileOrder.Apply(config.Apps.Apps, app => app.Id, app => app.Category, config.Preferences.Order)
                .Where(app => !config.Preferences.IsHidden(app.Id))
                .Select(app => new AppSnapshot(
                    app.Id, app.Category, AppLifecycleState.NotRunning, config.Preferences.TitleOf(app.Id, app.Title), config.IconOf(app), AppEntry.AppTypeOf(app), null, null)),
        ];
    }
}
