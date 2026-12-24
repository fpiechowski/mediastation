using System;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>
/// Applies one <see cref="PreferenceChange"/> to the object of <c>preferences.json</c> (AD-24). It works on the JSON object, so unknown
/// fields, the way a number is written and a higher <c>schemaVersion</c> stay.
/// </summary>
public static class SettingsReducer
{
    // Indented, with the Polish letters as letters.
    private static readonly JsonSerializerOptions FileOptions = new(ContractJson.Options)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <returns>A new object; <paramref name="file"/> does not change.</returns>
    public static JsonObject Apply(JsonObject file, PreferenceChange change)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(change);

        var result = (JsonObject)file.DeepClone();
        AddIfAbsent(result, "schemaVersion", () => Preferences.SchemaVersion);

        switch (change)
        {
            case InitializePreferences initialize:
                var start = initialize.Preferences;

                // A file that a person made between the start and the readiness wins.
                AddIfAbsent(result, "language", () => JsonSerializer.SerializeToNode(start.Language, FileOptions));
                AddIfAbsent(result, "userName", () => start.UserName);
                AddIfAbsent(result, "wizard", () => Wizard(start.Wizard));
                break;
            default:
                throw new ArgumentException($"Unknown preference change: {change.GetType().Name}", nameof(change));
        }

        return result;
    }

    /// <summary>The text of the file.</summary>
    public static string Serialize(JsonObject file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return file.ToJsonString(FileOptions);
    }

    private static void AddIfAbsent(JsonObject target, string name, Func<JsonNode?> value)
    {
        if (!target.ContainsKey(name))
        {
            target[name] = value();
        }
    }

    private static JsonObject Wizard(WizardPreference wizard)
    {
        var node = new JsonObject { ["state"] = JsonSerializer.SerializeToNode(wizard.State, FileOptions) };
        if (wizard.Step is { } step)
        {
            node["step"] = step;
        }

        return node;
    }
}
