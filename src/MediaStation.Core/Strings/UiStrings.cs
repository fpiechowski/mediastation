using System;
using System.Collections.Generic;
using System.Text.Json;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Strings;

/// <summary>
/// The texts of the dictionaries <c>strings.pl.json</c> and <c>strings.en.json</c> for C# (AD-26): the same files that the build makes the TypeScript
/// module of the Shell from, embedded in this assembly. Only the keys that C# uses have a constant. The texts have no parameters and no plural forms.
/// </summary>
public static class UiStrings
{
    /// <summary>The label of the key that deletes one character.</summary>
    public const string OskDelete = "osk.delete";

    /// <summary>The label of the space key.</summary>
    public const string OskSpace = "osk.space";

    /// <summary>The label of the key that finishes the typing.</summary>
    public const string OskDone = "osk.done";

    /// <summary>The hint of a keyboard that opened without a field.</summary>
    public const string OskNoField = "osk.noField";

    private static readonly IReadOnlyDictionary<string, string> Polish = Read("pl");
    private static readonly IReadOnlyDictionary<string, string> English = Read("en");

    /// <summary>The text of <paramref name="key"/> in <paramref name="language"/>.</summary>
    /// <exception cref="KeyNotFoundException">The dictionary has no such key: a fault of the code, never an empty text on the screen.</exception>
    public static string Get(SettingsLanguage language, string key) => (language == SettingsLanguage.En ? English : Polish)[key];

    private static Dictionary<string, string> Read(string language)
    {
        var name = "MediaStation.Core.Strings." + language;
        using var stream = typeof(UiStrings).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The assembly has no dictionary {name}.");
        using var document = JsonDocument.Parse(stream);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var text in document.RootElement.EnumerateObject())
        {
            texts.Add(text.Name, text.Value.GetString()!);
        }

        return texts;
    }
}
