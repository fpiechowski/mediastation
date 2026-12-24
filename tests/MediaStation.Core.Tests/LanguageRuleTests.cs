using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>E01-REQ-13 (ticket 1.5): the language of the Shell texts.</summary>
public class LanguageRuleTests
{
    [Theory]
    [InlineData(UiLanguage.Pl, "en-US", SettingsLanguage.Pl)]
    [InlineData(UiLanguage.En, "pl-PL", SettingsLanguage.En)]
    [InlineData(UiLanguage.Auto, "pl-PL", SettingsLanguage.Pl)]
    [InlineData(UiLanguage.Auto, "PL", SettingsLanguage.Pl)]
    [InlineData(UiLanguage.Auto, "en-US", SettingsLanguage.En)]
    [InlineData(UiLanguage.Auto, "de-DE", SettingsLanguage.En)]
    [InlineData(UiLanguage.Auto, "plt-MG", SettingsLanguage.En)]
    [InlineData(UiLanguage.Auto, null, SettingsLanguage.En)]
    public void The_choice_wins_and_auto_follows_Windows(UiLanguage choice, string? windows, SettingsLanguage expected)
    {
        Assert.Equal(expected, LanguageRule.Resolve(choice, windows));
    }
}
