using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 1.1 (AD-24): the startup table, the lenient read and the reducer of <c>preferences.json</c>.</summary>
public class PreferencesStartupTests
{
    private static readonly ConfigFileState Missing = new ConfigFileState.Missing();

    private static ConfigFileState Text(string text) => new ConfigFileState.Present(text);

    [Fact]
    public void A_home_from_before_the_change_is_polish_named_and_done()
    {
        var result = StartupPreferences.Resolve(Missing, hasTechnicalFile: true);

        Assert.Equal(new Preferences(UiLanguage.Pl, "Eliza", WizardPreference.Done), result.Preferences);
        Assert.Equal(new InitializePreferences(result.Preferences!), result.Initial);
        Assert.Empty(result.Ignored);
        Assert.Null(result.Error);
    }

    [Fact]
    public void A_new_install_follows_windows_has_no_name_and_waits_at_the_welcome_step()
    {
        var result = StartupPreferences.Resolve(Missing, hasTechnicalFile: false);

        Assert.Equal(new Preferences(UiLanguage.Auto, string.Empty, new WizardPreference(WizardState.Pending, "welcome")), result.Preferences);
        Assert.Equal(result.Preferences, result.Initial!.Preferences);
    }

    [Fact]
    public void A_technical_file_is_present_also_when_it_is_not_valid()
    {
        Assert.False(StartupPreferences.HasTechnicalFile(new Dictionary<string, ConfigFileState> { ["apps.json"] = Missing }));
        Assert.True(StartupPreferences.HasTechnicalFile(new Dictionary<string, ConfigFileState> { ["apps.json"] = Text("{") }));
        Assert.True(StartupPreferences.HasTechnicalFile(new Dictionary<string, ConfigFileState> { ["input.json"] = new ConfigFileState.Unreadable(null) }));
    }

    [Fact]
    public void An_existing_file_wins_and_nothing_is_written_at_readiness()
    {
        var result = StartupPreferences.Resolve(
            Text("""{ "schemaVersion": 1, "language": "en", "userName": "Ola", "wizard": { "state": "done" } }"""),
            hasTechnicalFile: true);

        Assert.Equal(new Preferences(UiLanguage.En, "Ola", WizardPreference.Done), result.Preferences);
        Assert.Null(result.Initial);
    }

    [Fact]
    public void A_pending_wizard_of_a_new_install_stays_pending_after_a_person_adds_apps_json()
    {
        var result = StartupPreferences.Resolve(
            Text("""{ "schemaVersion": 1, "language": "auto", "userName": "", "wizard": { "state": "pending", "step": "welcome" } }"""),
            hasTechnicalFile: true);

        Assert.Equal(WizardPreference.Start, result.Preferences!.Wizard);
        Assert.Equal(string.Empty, result.Preferences.UserName);
        Assert.Null(result.Initial);
    }

    [Theory]
    [InlineData("""{ "language": "de" }""", "$.language")]
    [InlineData("""{ "language": null }""", "$.language")]
    [InlineData("""{ "userName": 7 }""", "$.userName")]
    [InlineData("""{ "userName": "abcdefghijklmnopqrstu" }""", "$.userName")]
    [InlineData("""{ "userName": "\ud800" }""", "$.userName")]
    [InlineData("""{ "wizard": 3 }""", "$.wizard")]
    [InlineData("""{ "wizard": { "state": "later" } }""", "$.wizard.state")]
    public void A_bad_value_gives_the_default_of_the_field_and_its_path(string json, string path)
    {
        var read = PreferencesReader.Read(json, hasTechnicalFile: true);

        Assert.Null(read.Error);
        Assert.Equal([path], read.Ignored);
        Assert.Equal(new Preferences(UiLanguage.Auto, string.Empty, WizardPreference.Done), read.Preferences);
    }

    [Fact]
    public void A_bad_value_leaves_the_other_fields()
    {
        var read = PreferencesReader.Read("""{ "language": "de", "userName": "Ola" }""", hasTechnicalFile: true);

        Assert.Equal("Ola", read.Preferences!.UserName);
        Assert.Equal(["$.language"], read.Ignored);
    }

    [Theory]
    [InlineData("abcdefghijklmnopqrst")]
    [InlineData("👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧👨‍👩‍👧")]
    public void A_name_of_twenty_text_elements_is_taken(string name)
    {
        var read = PreferencesReader.Read($$"""{ "userName": "{{name}}" }""", hasTechnicalFile: true);

        Assert.Equal(name, read.Preferences!.UserName);
        Assert.Empty(read.Ignored);
    }

    [Fact]
    public void A_name_of_spaces_means_no_name()
    {
        Assert.Equal(string.Empty, PreferencesReader.Read("""{ "userName": "   " }""", hasTechnicalFile: true).Preferences!.UserName);
    }

    [Theory]
    [InlineData("""{ }""", true, WizardState.Done, null)]
    [InlineData("""{ }""", false, WizardState.Pending, "welcome")]
    [InlineData("""{ "wizard": { } }""", false, WizardState.Pending, "welcome")]
    [InlineData("""{ "wizard": { "state": "pending", "step": "3" } }""", true, WizardState.Pending, "3")]
    [InlineData("""{ "wizard": { "state": "pending", "step": "end" } }""", true, WizardState.Pending, "end")]
    [InlineData("""{ "wizard": { "state": "done", "step": "2" } }""", false, WizardState.Done, null)]
    public void The_wizard_without_a_field_follows_the_startup_table_without_a_log_path(string json, bool technical, WizardState state, string? step)
    {
        var read = PreferencesReader.Read(json, technical);

        Assert.Equal(new WizardPreference(state, step), read.Preferences!.Wizard);
        Assert.Empty(read.Ignored);
    }

    [Fact]
    public void A_bad_step_of_a_pending_wizard_is_the_welcome_step()
    {
        var read = PreferencesReader.Read("""{ "wizard": { "state": "pending", "step": "9" } }""", hasTechnicalFile: true);

        Assert.Equal(WizardPreference.Start, read.Preferences!.Wizard);
        Assert.Equal(["$.wizard.step"], read.Ignored);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("""{ "userName": "a", "userName": "b" }""")]
    [InlineData("""{ "future": { "a": 1, "a": 2 } }""")]
    public void A_file_that_does_not_parse_to_an_object_is_an_error(string text)
    {
        var result = StartupPreferences.Resolve(Text(text), hasTechnicalFile: true);

        Assert.Null(result.Preferences);
        Assert.Null(result.Initial);
        Assert.Equal(Preferences.FileName, result.Error!.File);
    }

    [Fact]
    public void A_file_without_access_is_an_error()
    {
        var result = StartupPreferences.Resolve(new ConfigFileState.Unreadable("denied"), hasTechnicalFile: true);

        Assert.Null(result.Preferences);
        Assert.Equal(Preferences.FileName, result.Error!.File);
    }

    [Fact]
    public void The_reducer_keeps_unknown_fields_numbers_and_a_higher_schema_version()
    {
        var file = PreferencesReader.Parse("""{ "schemaVersion": 2, "future": { "a": 1.50 }, "tiles": {} }""", out _)!;

        var result = SettingsReducer.Apply(file, new InitializePreferences(Preferences.NewInstall));
        var text = SettingsReducer.Serialize(result);

        Assert.Equal(2, result["schemaVersion"]!.GetValue<int>());
        Assert.Contains("1.50", text, StringComparison.Ordinal);
        Assert.Equal(["schemaVersion", "future", "tiles", "language", "userName", "wizard"], result.Select(field => field.Key));
        Assert.Equal(3, file.Count);
    }

    [Fact]
    public void The_reducer_writes_the_shape_of_a_migrated_home_with_polish_letters_as_letters()
    {
        var start = new Preferences(UiLanguage.Pl, "Łucja", WizardPreference.Done);

        var text = SettingsReducer.Serialize(SettingsReducer.Apply([], new InitializePreferences(start)));

        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "schemaVersion": 1, "language": "pl", "userName": "Łucja", "wizard": { "state": "done" } }"""),
            JsonNode.Parse(text)));
        Assert.Contains("Łucja", text, StringComparison.Ordinal);
        Assert.Contains("\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Initialize_adds_only_the_missing_fields()
    {
        var file = PreferencesReader.Parse("""{ "userName": "Ola" }""", out _)!;

        var result = SettingsReducer.Apply(file, new InitializePreferences(new Preferences(UiLanguage.Pl, "other", WizardPreference.Done)));

        Assert.Equal("Ola", result["userName"]!.GetValue<string>());
        Assert.Equal("pl", result["language"]!.GetValue<string>());
    }
}
