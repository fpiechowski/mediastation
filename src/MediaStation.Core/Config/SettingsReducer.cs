using System;
using System.Linq;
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

    /// <param name="initial">The start values that are not on disk yet (DW-590); they go in before the change, in the same write.</param>
    /// <returns>A new object; <paramref name="file"/> does not change.</returns>
    public static JsonObject Apply(JsonObject file, PreferenceChange change, Preferences? initial = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(change);

        var result = (JsonObject)file.DeepClone();
        AddIfAbsent(result, "schemaVersion", () => Preferences.SchemaVersion);
        if (initial is not null)
        {
            Initialize(result, initial);
        }

        switch (change)
        {
            case InitializePreferences initialize:
                Initialize(result, initialize.Preferences);
                break;
            case TileHiddenPreference tile:
                Object(Object(result, "tiles"), tile.AppId)["hidden"] = tile.Hidden;
                break;
            case TileOrderPreference order:
                var tab = JsonSerializer.SerializeToNode(order.Category, FileOptions)!.GetValue<string>();
                Object(result, "order")[tab] = new JsonArray([.. order.AppIds.Select(appId => (JsonNode)JsonValue.Create(appId))]);
                break;
            case LanguagePreference language:
                result["language"] = JsonSerializer.SerializeToNode(language.Language, FileOptions);
                break;
            case OwnWebsitePreference website:
                Array(result, "ownApps").Add((JsonNode)new JsonObject
                {
                    ["id"] = website.AppId,
                    ["type"] = "website",
                    ["category"] = JsonSerializer.SerializeToNode(website.Category, FileOptions),
                    ["title"] = website.Title,
                    ["url"] = website.Url,
                });
                break;
            case WebsiteUrlPreference website:
                // Every entry of this id gets the address, so the one that the read accepts has it.
                foreach (var own in Array(result, "ownApps").OfType<JsonObject>().Where(item => IdOf(item) == website.AppId))
                {
                    own["url"] = website.Url;
                }

                break;
            case UserNamePreference name:
                result["userName"] = name.Value;
                break;
            case TileTitlePreference { Value.Length: 0 } cleared:
                // Only the title goes; an entry that is not there stays away.
                if (result["tiles"] is JsonObject tiles && tiles[cleared.AppId] is JsonObject entry)
                {
                    entry.Remove("title");
                }

                break;
            case TileTitlePreference titled:
                Object(Object(result, "tiles"), titled.AppId)["title"] = titled.Value;
                break;
            default:
                throw new ArgumentException($"Unknown preference change: {change.GetType().Name}", nameof(change));
        }

        return result;
    }

    // A file that a person made between the start and the readiness wins.
    private static void Initialize(JsonObject target, Preferences start)
    {
        AddIfAbsent(target, "language", () => JsonSerializer.SerializeToNode(start.Language, FileOptions));
        AddIfAbsent(target, "userName", () => start.UserName);
        AddIfAbsent(target, "wizard", () => Wizard(start.Wizard));
    }

    // The object under the name. A missing or bad value gets a new object; only that value is replaced.
    private static JsonObject Object(JsonObject parent, string name)
    {
        if (parent[name] is JsonObject existing)
        {
            return existing;
        }

        var created = new JsonObject();
        parent[name] = created;
        return created;
    }

    // The array under the name. A missing or bad value gets a new array; only that value is replaced.
    private static JsonArray Array(JsonObject parent, string name)
    {
        if (parent[name] is JsonArray existing)
        {
            return existing;
        }

        var created = new JsonArray();
        parent[name] = created;
        return created;
    }

    // A string that holds half of a surrogate pair parses, but GetString throws; it matches no id.
    private static string? IdOf(JsonObject entry)
    {
        if (entry["id"] is not JsonValue value || value.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetValue<string>();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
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
