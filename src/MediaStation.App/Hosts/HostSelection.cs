using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Orchestrator;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.App.Hosts;

/// <summary>The kind of app host chosen by <see cref="HostSelection"/>.</summary>
internal enum HostChoice
{
    /// <summary>The real BrowserHost (AD-1): a browser with CDP; a `web` app also gets the PageRuntime.</summary>
    Browser,

    /// <summary>Host of <c>moonlight</c> apps (<c>MoonlightHost</c>, AD-5, AD-11): starts <c>Moonlight.exe stream</c> and attaches the SDL stream window.</summary>
    Moonlight,

    /// <summary>Host of <c>native</c> apps (<c>NativeAppHost</c>, AD-4, AD-11): starts the entry's <c>exe</c>, attaches its window, closes the tree.</summary>
    Native,

    /// <summary>The "no host" adapter: start and stop answer <c>CommandFailed</c>.</summary>
    Missing,
}

/// <summary>
/// The pure decision of which host gets a given <see cref="AppType"/>. A <c>web</c> app always goes through the BrowserHost, because only it has
/// a PageRuntime; a <c>website</c> tile goes there too, without a PageRuntime (AD-31); a <c>moonlight</c> app always through MoonlightHost (ticket 10.3) and a <c>native</c> one through NativeAppHost (ticket 10.1), so
/// their tiles are not <c>Unavailable</c> for lack of a host (AD-10); a missing program or Edge makes them <c>Unavailable</c> with a reason (AD-31). Nothing in the environment changes that. The set of
/// types the Orchestrator treats as hosted and the host map come from the one <see cref="For"/>, and the Orchestrator comes from the one
/// <see cref="CreateOrchestrator"/> (DW-282).
/// </summary>
internal static class HostSelection
{
    /// <summary>The host for <paramref name="type"/>.</summary>
    public static HostChoice For(AppType type) => type switch
    {
        AppType.Web or AppType.Website => HostChoice.Browser,
        AppType.Moonlight => HostChoice.Moonlight,
        AppType.Native => HostChoice.Native,
        _ => HostChoice.Missing,
    };

    /// <summary>The entries of <paramref name="config"/> that the BrowserHost runs: the <c>web</c> apps and the own website tiles (AD-31).</summary>
    public static IReadOnlyList<AppEntry> BrowserApps(AppsConfig config) =>
        config.Apps.Where(static app => For(AppEntry.AppTypeOf(app)) == HostChoice.Browser).ToList();

    /// <summary>The types that have a real host: those for which <see cref="For"/> is not <see cref="HostChoice.Missing"/>.</summary>
    public static IReadOnlySet<AppType> HostedTypes()
    {
        var hosted = new HashSet<AppType>();
        foreach (var type in Enum.GetValues<AppType>())
        {
            if (For(type) != HostChoice.Missing)
            {
                hosted.Add(type);
            }
        }

        return hosted;
    }

    /// <summary>
    /// The driver manifest of each service of the <c>web</c> apps, from <c>drivers/&lt;service&gt;/manifest.json</c> in <paramref name="pageDir"/>.
    /// The Orchestrator uses them to know a service that already has a tile (AD-31). A missing or bad manifest gives one <c>warn</c> and no entry.
    /// </summary>
    public static IReadOnlyDictionary<string, DriverManifest> ReadServiceManifests(AppsConfig config, string pageDir, Func<string, string?> readFile, ILog log)
    {
        var manifests = new Dictionary<string, DriverManifest>(StringComparer.Ordinal);
        foreach (var service in config.Apps.OfType<WebApp>().Select(static app => app.Service).Distinct(StringComparer.Ordinal))
        {
            var text = readFile(Path.Combine(pageDir, "drivers", service, "manifest.json"));
            var parsed = DriverManifest.Parse(text, service);
            if (parsed.Manifest is { } manifest)
            {
                manifests[service] = manifest;
                continue;
            }

            log.Warn("app", "driverManifestUnreadable", new Dictionary<string, object?>
            {
                ["service"] = service,
                ["reason"] = text is null ? "missing" : parsed.Reason,
            });
        }

        return manifests;
    }

    /// <summary>
    /// The Orchestrator as production builds it: the hosted set comes from <see cref="HostedTypes"/>, the same function that decides the host map
    /// of <see cref="BuildHosts{T}"/>, so a type with a host is never <c>Unavailable</c> without a reason and a type without one always is (DW-282). The
    /// availability checks of the programs and of Edge are always on (AD-31), and so are the catalog of the Moonlight computers and the search for Moonlight (AD-29).
    /// </summary>
    public static CoreOrchestrator CreateOrchestrator(LoadedConfig config, TimeProvider time, IForegroundLookup? foregroundLookup, bool updateChecks = false, IReadOnlyList<ConfigError>? configErrors = null, ClockFormat clock = ClockFormat.H24, IReadOnlyDictionary<string, DriverManifest>? manifests = null, ConfigRecoveryContext? configRecovery = null) =>
        new(config, time, foregroundLookup, HostedTypes(), updateChecks, configErrors, CultureInfo.CurrentUICulture.Name, clock, manifests, availabilityChecks: true, moonlightCatalog: true, configRecovery: configRecovery, moonlightProgram: true);

    /// <summary>
    /// A host for every <see cref="AppType"/> by <see cref="For"/>; a factory that does not apply is not called, and
    /// <paramref name="missing"/> gives a separate adapter per type. <paramref name="browser"/> is called once, so <c>web</c> and
    /// <c>website</c> share one BrowserHost and its port bookkeeping. The type <typeparamref name="T"/> lets a test check the map without ports.
    /// </summary>
    public static IReadOnlyDictionary<AppType, T> BuildHosts<T>(Func<T> browser, Func<T> moonlight, Func<T> native, Func<T> missing)
    {
        ArgumentNullException.ThrowIfNull(browser);
        ArgumentNullException.ThrowIfNull(moonlight);
        ArgumentNullException.ThrowIfNull(native);
        ArgumentNullException.ThrowIfNull(missing);

        var browserHost = new Lazy<T>(browser);
        var hosts = new Dictionary<AppType, T>();
        foreach (var type in Enum.GetValues<AppType>())
        {
            hosts[type] = For(type) switch
            {
                HostChoice.Browser => browserHost.Value,
                HostChoice.Moonlight => moonlight(),
                HostChoice.Native => native(),
                _ => missing(),
            };
        }

        return hosts;
    }
}
