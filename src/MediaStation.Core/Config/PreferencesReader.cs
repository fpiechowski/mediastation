using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>
/// The result of <see cref="PreferencesReader.Read"/>: <see cref="Preferences"/> and <see cref="Error"/> are exclusive.
/// <see cref="Ignored"/> holds the JSON paths of the known fields with a bad value, never the value.
/// </summary>
public sealed record PreferencesRead(Preferences? Preferences, IReadOnlyList<string> Ignored, ConfigError? Error);

/// <summary>
/// The lenient read of <c>preferences.json</c> (AD-24): only a file that does not parse to an object is an error. An unknown field is
/// skipped and a bad value of a known field gives the default of that field. Pure: App reads the file.
/// </summary>
public static partial class PreferencesReader
{
    public const string UnparsableReason = "nieczytelny JSON";
    public const string NotObjectReason = "oczekiwano obiektu";

    private static readonly string[] Steps = [WizardPreference.FirstStep, "1", "2", "3", "4", "end"];

    /// <param name="text">The text of the file.</param>
    /// <param name="hasTechnicalFile">Selects the default of <c>wizard.state</c>, as the startup table does.</param>
    public static PreferencesRead Read(string text, bool hasTechnicalFile)
    {
        ArgumentNullException.ThrowIfNull(text);

        return Parse(text, out var error) is { } file
            ? Read(file, hasTechnicalFile)
            : new PreferencesRead(null, [], error);
    }

    /// <summary>The object of the file, or <c>null</c> with the reason. A duplicate key is a parse error, as in the technical files.</summary>
    public static JsonObject? Parse(string text, out ConfigError? error)
    {
        ArgumentNullException.ThrowIfNull(text);

        error = ConfigPreflight.CheckFile(Preferences.FileName, new ConfigFileState.Present(text));
        if (error is not null)
        {
            return null;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException)
        {
            error = new ConfigError(Preferences.FileName, "$", ConfigValidation.DuplicateKeyReason);
            return null;
        }
        catch (InvalidOperationException)
        {
            // A field name that holds half of a surrogate pair passes the preflight, but it is no text.
            error = new ConfigError(Preferences.FileName, "$", UnparsableReason);
            return null;
        }

        if (node is JsonObject file)
        {
            return file;
        }

        error = new ConfigError(Preferences.FileName, "$", NotObjectReason);
        return null;
    }

    /// <summary>Reads the known fields of a parsed file.</summary>
    public static PreferencesRead Read(JsonObject file, bool hasTechnicalFile)
    {
        ArgumentNullException.ThrowIfNull(file);

        var ignored = new List<string>();
        var language = Language(file, ignored);
        var userName = UserName(file, ignored);
        var wizard = Wizard(file, hasTechnicalFile, ignored);
        var tiles = Tiles(file, ignored);
        var order = Order(file, ignored);
        var ownApps = OwnApps(file, ignored);
        var removedProfiles = RemovedProfiles(file, ignored);
        return new PreferencesRead(
            new Preferences(language, userName, wizard) { Tiles = tiles, Order = order, OwnApps = ownApps, RemovedProfiles = removedProfiles },
            ignored,
            null);
    }

    /// <summary>
    /// Whether <paramref name="value"/> has the shape of the id of a website tile: <c>site-</c> and 8 lower-case hex digits. It is also the name of the folder of
    /// its browser profile, so one rule decides what the reader accepts and what the store may delete (AD-25).
    /// </summary>
    public static bool IsSiteId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return OwnAppId().IsMatch(value);
    }

    [GeneratedRegex(@"^site-[0-9a-f]{8}\z")]
    private static partial Regex OwnAppId();

    // A bad element is skipped with its place only, never its value (AD-25). A repeated name counts once.
    private static List<string> RemovedProfiles(JsonObject file, List<string> ignored)
    {
        var result = new List<string>();
        if (!file.TryGetPropertyValue("removedProfiles", out var node))
        {
            return result;
        }

        if (node is not JsonArray list)
        {
            ignored.Add("$.removedProfiles");
            return result;
        }

        for (var index = 0; index < list.Count; index++)
        {
            if (Text(list[index]) is not { } name || !IsSiteId(name))
            {
                ignored.Add($"$.removedProfiles[{index}]");
            }
            else if (!result.Contains(name, StringComparer.Ordinal))
            {
                result.Add(name);
            }
        }

        return result;
    }

    // An entry with a bad field is skipped with the path of its first bad field. The `icon` field is not read before
    // ticket 2.6, so no value of it is bad.
    private static List<WebsiteApp> OwnApps(JsonObject file, List<string> ignored)
    {
        var result = new List<WebsiteApp>();
        if (!file.TryGetPropertyValue("ownApps", out var node))
        {
            return result;
        }

        if (node is not JsonArray list)
        {
            ignored.Add("$.ownApps");
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < list.Count; index++)
        {
            if (list[index] is not JsonObject entry)
            {
                ignored.Add($"$.ownApps[{index}]");
                continue;
            }

            string? bad = null;
            var id = Text(entry["id"]);
            AppCategory? category = Text(entry["category"]) switch
            {
                "video" => AppCategory.Video,
                "audio" => AppCategory.Audio,
                "game" => AppCategory.Game,
                _ => null,
            };
            var title = Text(entry["title"]) is { } typed ? TextFieldRules.Accept(OskTextField.TileTitle, typed) : null;
            var url = string.Empty;
            if (id is null || !OwnAppId().IsMatch(id))
            {
                bad = "id";
            }
            else if (Text(entry["type"]) != "website")
            {
                bad = "type";
            }
            else if (category is null)
            {
                bad = "category";
            }
            else if (string.IsNullOrEmpty(title))
            {
                bad = "title";
            }
            else if (!WebsiteAddress.TryParse(Text(entry["url"]), out url))
            {
                bad = "url";
            }
            else if (!seen.Add(id))
            {
                // A second entry with the id of an accepted one; the first one stays.
                bad = "id";
            }

            if (bad is not null)
            {
                ignored.Add($"$.ownApps[{index}].{bad}");
                continue;
            }

            result.Add(new WebsiteApp(id!, category!.Value, title!, url));
        }

        return result;
    }

    // A tab that this version does not know is skipped without an entry: a newer version may have it.
    private static Dictionary<AppCategory, IReadOnlyList<string>> Order(JsonObject file, List<string> ignored)
    {
        var result = new Dictionary<AppCategory, IReadOnlyList<string>>();
        if (!file.TryGetPropertyValue("order", out var node))
        {
            return result;
        }

        if (node is not JsonObject order)
        {
            ignored.Add("$.order");
            return result;
        }

        foreach (var (name, value) in order)
        {
            AppCategory? category = name switch
            {
                "video" => AppCategory.Video,
                "audio" => AppCategory.Audio,
                "game" => AppCategory.Game,
                _ => null,
            };
            if (category is not { } tab)
            {
                continue;
            }

            if (value is not JsonArray list)
            {
                ignored.Add($"$.order.{name}");
                continue;
            }

            var appIds = new List<string>(list.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < list.Count; index++)
            {
                if (Text(list[index]) is { } appId && seen.Add(appId))
                {
                    appIds.Add(appId);
                }
                else
                {
                    ignored.Add($"$.order.{name}[{index}]");
                }
            }

            result[tab] = appIds;
        }

        return result;
    }

    private static Dictionary<string, TilePreference> Tiles(JsonObject file, List<string> ignored)
    {
        var result = new Dictionary<string, TilePreference>(StringComparer.Ordinal);
        if (!file.TryGetPropertyValue("tiles", out var node))
        {
            return result;
        }

        if (node is not JsonObject tiles)
        {
            ignored.Add("$.tiles");
            return result;
        }

        foreach (var (appId, value) in tiles)
        {
            if (value is not JsonObject entry)
            {
                ignored.Add($"$.tiles.{appId}");
                continue;
            }

            bool? isHidden = null;
            if (entry.TryGetPropertyValue("hidden", out var hidden))
            {
                if (hidden is JsonValue flag && flag.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
                {
                    isHidden = flag.GetValueKind() == JsonValueKind.True;
                }
                else
                {
                    ignored.Add($"$.tiles.{appId}.hidden");
                }
            }

            string? title = null;
            if (entry.TryGetPropertyValue("title", out var titleNode))
            {
                if (Text(titleNode) is { } text && TextFieldRules.Accept(OskTextField.TileTitle, text) is { } accepted)
                {
                    title = accepted.Length == 0 ? null : accepted;
                }
                else
                {
                    ignored.Add($"$.tiles.{appId}.title");
                }
            }

            if (isHidden is not null || title is not null)
            {
                result[appId] = new TilePreference(isHidden ?? false, title);
            }
        }

        return result;
    }

    private static UiLanguage Language(JsonObject file, List<string> ignored)
    {
        if (!file.TryGetPropertyValue("language", out var node))
        {
            return UiLanguage.Auto;
        }

        switch (Text(node))
        {
            case "auto":
                return UiLanguage.Auto;
            case "pl":
                return UiLanguage.Pl;
            case "en":
                return UiLanguage.En;
            default:
                ignored.Add("$.language");
                return UiLanguage.Auto;
        }
    }

    private static string UserName(JsonObject file, List<string> ignored)
    {
        if (!file.TryGetPropertyValue("userName", out var node))
        {
            return string.Empty;
        }

        if (Text(node) is { } name && TextFieldRules.Accept(OskTextField.UserName, name) is { } accepted)
        {
            return accepted;
        }

        ignored.Add("$.userName");
        return string.Empty;
    }

    private static WizardPreference Wizard(JsonObject file, bool hasTechnicalFile, List<string> ignored)
    {
        var fallback = hasTechnicalFile ? WizardState.Done : WizardState.Pending;
        JsonObject? wizard = null;
        if (file.TryGetPropertyValue("wizard", out var node))
        {
            wizard = node as JsonObject;
            if (wizard is null)
            {
                ignored.Add("$.wizard");
            }
        }

        var state = fallback;
        if (wizard is not null && wizard.TryGetPropertyValue("state", out var stateNode))
        {
            switch (Text(stateNode))
            {
                case "pending":
                    state = WizardState.Pending;
                    break;
                case "done":
                    state = WizardState.Done;
                    break;
                default:
                    ignored.Add("$.wizard.state");
                    break;
            }
        }

        if (state == WizardState.Done)
        {
            return WizardPreference.Done;
        }

        if (wizard is null || !wizard.TryGetPropertyValue("step", out var stepNode))
        {
            return WizardPreference.Start;
        }

        if (Text(stepNode) is { } step && Array.IndexOf(Steps, step) >= 0)
        {
            return new WizardPreference(WizardState.Pending, step);
        }

        ignored.Add("$.wizard.step");
        return WizardPreference.Start;
    }

    // A string that holds half of a surrogate pair parses, but GetString throws; it counts as a bad value.
    private static string? Text(JsonNode? node)
    {
        if (node is not JsonValue value || value.GetValueKind() != JsonValueKind.String)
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
}
