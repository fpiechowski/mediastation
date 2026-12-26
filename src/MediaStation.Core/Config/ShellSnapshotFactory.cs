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
    /// <param name="configRecovery">The part of the config error screen (AD-24), so the first snapshot has its language and folder.</param>
    public static ShellSnapshot FromConfig(ConfigResult result, long rev, ConfigRecoverySnapshot? configRecovery = null)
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
            result.Config?.Preferences.UserName ?? string.Empty,
            false,
            hasErrors ? configRecovery : null);
    }

    private static AppSnapshot[] Apps(LoadedConfig? config)
    {
        if (config is null)
        {
            return [];
        }

        var apps = config.Apps.Apps
            .Select(app => new AppSnapshot(
                app.Id, app.Category, AppLifecycleState.NotRunning, config.Preferences.TitleOf(app.Id, app.Title), config.IconOf(app), AppEntry.AppTypeOf(app), null, null, null))
            .ToList();
        var wholeApps = config.Apps.Apps.Where(static app => app is MoonlightApp { IsAppMode: true }).Select(static app => app.Id).ToHashSet(StringComparer.Ordinal);

        // A remembered computer is in the first snapshot: the start asks no computer and reads no store before it (AD-29).
        var tiles = TileLayout.Arrange(
            apps,
            // An entry of the registry keeps its id, as in the Orchestrator.
            [.. config.Computers.Where(computer => config.Apps.Apps.All(app => app.Id != computer.HostId))],
            computer => new AppSnapshot(
                computer.HostId, AppCategory.Game, AppLifecycleState.NotRunning, computer.Name, null, AppType.Moonlight, null, null, new ComputerSnapshot(ComputerState.Checking, null)),
            app => wholeApps.Contains(app.AppId),
            config.AppsBuiltIn);

        // A hidden tile is not in the first snapshot either, so it never shows for a moment at the start; the order of the user is there too.
        return
        [
            .. TileOrder.Apply(tiles, app => app.AppId, app => app.Category, config.Preferences.Order)
                .Where(app => !config.IsHidden(config.Preferences, app.AppId)),
        ];
    }
}
