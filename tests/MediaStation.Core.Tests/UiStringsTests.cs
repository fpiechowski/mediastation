using System.Reflection;
using System.Text.Json;
using MediaStation.Core.Contracts;
using MediaStation.Core.Strings;

namespace MediaStation.Core.Tests;

/// <summary>E01-REQ-13 (ticket 1.8): the texts of C# come from the same dictionaries as the texts of the Shell (AD-26).</summary>
public class UiStringsTests
{
    public static TheoryData<string> Keys() =>
    [
        .. typeof(UiStrings).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!),
    ];

    [Theory]
    [MemberData(nameof(Keys))]
    public void Each_key_that_CSharp_uses_has_the_text_of_the_file_in_both_languages(string key)
    {
        Assert.Equal(FileText("pl", key), UiStrings.Get(SettingsLanguage.Pl, key));
        Assert.Equal(FileText("en", key), UiStrings.Get(SettingsLanguage.En, key));
    }

    [Fact]
    public void The_keyboard_has_its_four_texts_in_both_languages()
    {
        Assert.Equal(4, Keys().Count);
        Assert.Equal("Usuń", UiStrings.Get(SettingsLanguage.Pl, UiStrings.OskDelete));
        Assert.Equal("Delete", UiStrings.Get(SettingsLanguage.En, UiStrings.OskDelete));
        Assert.Equal("Done", UiStrings.Get(SettingsLanguage.En, UiStrings.OskDone));
    }

    [Fact]
    public void A_key_that_is_not_in_the_dictionary_is_an_error_and_not_an_empty_text() =>
        Assert.Throws<KeyNotFoundException>(() => UiStrings.Get(SettingsLanguage.En, "osk.missing"));

    private static string FileText(string language, string key)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
        {
            folder = folder.Parent;
        }

        var path = Path.Combine(folder!.FullName, "src", "MediaStation.Core", "Strings", $"strings.{language}.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty(key).GetString()!;
    }
}
