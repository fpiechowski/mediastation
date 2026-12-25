using System;
using System.Globalization;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.App.Hosts;

/// <summary>The kind of app host chosen by <see cref="HostSelection"/>.</summary>
internal enum HostChoice
{
    /// <summary>The real BrowserHost (AD-1): a browser with CDP and the PageRuntime.</summary>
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
/// a PageRuntime; a <c>moonlight</c> app always through MoonlightHost (ticket 10.3) and a <c>native</c> one through NativeAppHost (ticket 10.1), so
/// their tiles are not <c>Unavailable</c> (AD-10). Nothing in the environment changes that. The set of
/// types the Orchestrator treats as hosted and the host map come from the one <see cref="For"/>, and the Orchestrator comes from the one
/// <see cref="CreateOrchestrator"/> (DW-282).
/// </summary>
internal static class HostSelection
{
    /// <summary>The host for <paramref name="type"/>.</summary>
    public static HostChoice For(AppType type) => type switch
    {
        AppType.Web => HostChoice.Browser,
        AppType.Moonlight => HostChoice.Moonlight,
        AppType.Native => HostChoice.Native,
        _ => HostChoice.Missing,
    };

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
    /// The Orchestrator as production builds it: the hosted set comes from <see cref="HostedTypes"/>, the same function that decides the host map
    /// of <see cref="BuildHosts{T}"/>, so a type with a host is never <c>Unavailable</c> and a type without one always is (DW-282).
    /// </summary>
    public static CoreOrchestrator CreateOrchestrator(LoadedConfig config, TimeProvider time, IForegroundLookup? foregroundLookup, bool updateChecks = false, IReadOnlyList<ConfigError>? configErrors = null, ClockFormat clock = ClockFormat.H24) =>
        new(config, time, foregroundLookup, HostedTypes(), updateChecks, configErrors, CultureInfo.CurrentUICulture.Name, clock);

    /// <summary>
    /// A host for every <see cref="AppType"/> by <see cref="For"/>; a factory that does not apply is not called, and
    /// <paramref name="missing"/> gives a separate adapter per type. The type <typeparamref name="T"/> lets a test check the map without ports.
    /// </summary>
    public static IReadOnlyDictionary<AppType, T> BuildHosts<T>(Func<T> browser, Func<T> moonlight, Func<T> native, Func<T> missing)
    {
        ArgumentNullException.ThrowIfNull(browser);
        ArgumentNullException.ThrowIfNull(moonlight);
        ArgumentNullException.ThrowIfNull(native);
        ArgumentNullException.ThrowIfNull(missing);

        var hosts = new Dictionary<AppType, T>();
        foreach (var type in Enum.GetValues<AppType>())
        {
            hosts[type] = For(type) switch
            {
                HostChoice.Browser => browser(),
                HostChoice.Moonlight => moonlight(),
                HostChoice.Native => native(),
                _ => missing(),
            };
        }

        return hosts;
    }
}
