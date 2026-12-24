using System;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>The language of the Shell texts (AD-26): the choice of the user, and for <c>auto</c> the language of Windows.</summary>
public static class LanguageRule
{
    /// <param name="windowsLanguage">The language of the Windows user interface, as a culture name (<c>pl-PL</c>, <c>en-US</c>); App reads it.</param>
    public static SettingsLanguage Resolve(UiLanguage choice, string? windowsLanguage) => choice switch
    {
        UiLanguage.Pl => SettingsLanguage.Pl,
        UiLanguage.En => SettingsLanguage.En,
        _ => IsPolish(windowsLanguage) ? SettingsLanguage.Pl : SettingsLanguage.En,
    };

    private static bool IsPolish(string? culture) =>
        culture is not null
        && (culture.Equals("pl", StringComparison.OrdinalIgnoreCase) || culture.StartsWith("pl-", StringComparison.OrdinalIgnoreCase));
}
