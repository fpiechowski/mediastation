using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Hosts;

/// <summary>Rodzaj hosta aplikacji wybrany przez <see cref="HostSelection"/>.</summary>
internal enum HostChoice
{
    /// <summary>Prawdziwy BrowserHost (AD-1): przeglądarka z CDP i PageRuntime.</summary>
    Browser,

    /// <summary>Dev harness: <c>Moonlight.exe stream</c> bez natywnego hosta (do epic-moonlight-native).</summary>
    DevHarness,

    /// <summary>Adapter „brak hosta”: start i stop odpowiadają <c>CommandFailed</c>.</summary>
    Missing,
}

/// <summary>
/// Czysta decyzja, który host dostaje dany <see cref="AppType"/>. Aplikacja <c>web</c> zawsze idzie przez BrowserHost, bo
/// tylko on ma PageRuntime; <c>MEDIASTATION_DEV_HARNESS=1</c> włącza harness wyłącznie dla <c>moonlight</c>.
/// </summary>
internal static class HostSelection
{
    /// <summary>Nazwa zmiennej środowiskowej czytanej raz przy starcie, wyłącznie w trybie głównym.</summary>
    public const string DevHarnessEnvVar = "MEDIASTATION_DEV_HARNESS";

    /// <summary>Harness działa tylko dla wartości dokładnie <c>1</c>; literówka nigdy go nie włącza.</summary>
    public static bool IsEnabled(string? value) => string.Equals(value?.Trim(), "1", StringComparison.Ordinal);

    /// <summary>Host dla <paramref name="type"/> przy wartości <paramref name="harnessValue"/> zmiennej <see cref="DevHarnessEnvVar"/>.</summary>
    public static HostChoice For(AppType type, string? harnessValue) => type switch
    {
        AppType.Web => HostChoice.Browser,
        AppType.Moonlight when IsEnabled(harnessValue) => HostChoice.DevHarness,
        _ => HostChoice.Missing,
    };

    /// <summary>Types that have a real or harness host for <paramref name="harnessValue"/>: those for which <see cref="For"/> is not <see cref="HostChoice.Missing"/>.</summary>
    public static IReadOnlySet<AppType> HostedTypes(string? harnessValue)
    {
        var hosted = new HashSet<AppType>();
        foreach (var type in Enum.GetValues<AppType>())
        {
            if (For(type, harnessValue) != HostChoice.Missing)
            {
                hosted.Add(type);
            }
        }

        return hosted;
    }

    /// <summary>
    /// Host dla każdego <see cref="AppType"/> według <see cref="For"/>; fabryki bez zastosowania nie są wołane, a
    /// <paramref name="missing"/> daje osobny adapter na typ. Typ <typeparamref name="T"/> pozwala testować mapę bez portów.
    /// </summary>
    public static IReadOnlyDictionary<AppType, T> BuildHosts<T>(string? harnessValue, Func<T> browser, Func<T> devHarness, Func<T> missing)
    {
        ArgumentNullException.ThrowIfNull(browser);
        ArgumentNullException.ThrowIfNull(devHarness);
        ArgumentNullException.ThrowIfNull(missing);

        var hosts = new Dictionary<AppType, T>();
        foreach (var type in Enum.GetValues<AppType>())
        {
            hosts[type] = For(type, harnessValue) switch
            {
                HostChoice.Browser => browser(),
                HostChoice.DevHarness => devHarness(),
                _ => missing(),
            };
        }

        return hosts;
    }
}
