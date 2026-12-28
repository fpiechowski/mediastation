using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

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
                if (website.Order is { } before)
                {
                    AppendToOrder(result, website.Category, before, website.AppId);
                }

                break;
            case PinnedGamePreference pinned:
                Array(result, "pinnedGames").Add((JsonNode)new JsonObject
                {
                    ["id"] = pinned.Game.Id,
                    ["hostId"] = pinned.Game.HostId,
                    ["gameId"] = pinned.Game.GameId,
                    ["title"] = pinned.Game.Title,
                });
                AppendToOrder(result, AppCategory.Game, pinned.Order, pinned.Game.Id);
                break;
            case WebsiteUrlPreference website:
                // Every entry of this id gets the address, so the one that the read accepts has it.
                foreach (var own in Array(result, "ownApps").OfType<JsonObject>().Where(item => IdOf(item) == website.AppId))
                {
                    own["url"] = website.Url;
                }

                break;
            case OwnProgramPreference program:
                var added = new JsonObject
                {
                    ["id"] = program.AppId,
                    ["type"] = "native",
                    ["category"] = JsonSerializer.SerializeToNode(program.Category, FileOptions),
                    ["title"] = program.Title,
                };
                if (program.Icon is not null)
                {
                    added["icon"] = program.Icon;
                }

                added["program"] = Program(program.Exe, program.Args, program.Aumid);
                Array(result, "ownApps").Add((JsonNode)added);
                break;
            case ProgramPreference program:
                foreach (var own in Array(result, "ownApps").OfType<JsonObject>().Where(item => IdOf(item) == program.AppId))
                {
                    own["title"] = program.Title;
                    own["program"] = Program(program.Exe, program.Args, program.Aumid);
                    if (program.Icon is null)
                    {
                        own.Remove("icon");
                    }
                    else
                    {
                        own["icon"] = program.Icon;
                    }
                }

                // The fact of the old program goes in the same write (AD-26).
                DropTileField(result, program.AppId, "elevated");
                break;
            case TileRemovedPreference removed:
                Remove(result, removed);
                break;
            case TileCategoryPreference moved:
                Move(result, moved);
                break;
            case UserNamePreference name:
                result["userName"] = name.Value;
                break;
            case TileTitlePreference { Value.Length: 0 } cleared:
                DropTileField(result, cleared.AppId, "title");
                break;
            case TileTitlePreference titled:
                Object(Object(result, "tiles"), titled.AppId)["title"] = titled.Value;
                break;
            case TileElevatedPreference { Elevated: true } elevated:
                Object(Object(result, "tiles"), elevated.AppId)["elevated"] = true;
                break;
            case TileElevatedPreference cleared:
                // The file holds no `elevated: false`.
                DropTileField(result, cleared.AppId, "elevated");
                break;
            case MoonlightProgramPreference moonlight:
                Object(result, "moonlight")["program"] = moonlight.Exe;
                break;
            case LearnButtonPreference learned:
                Learn(Array(Object(result, "remote"), "learned"), learned.Buttons);
                break;
            case RemoteResetPreference:
                (result["remote"] as JsonObject)?.Remove("learned");
                break;
            default:
                throw new ArgumentException($"Unknown preference change: {change.GetType().Name}", nameof(change));
        }

        return result;
    }

    /// <summary>A new object without <paramref name="appId"/> in <c>removedProfiles</c>: the profile is gone (AD-25). <paramref name="file"/> does not change.</summary>
    public static JsonObject ForgetProfile(JsonObject file, string appId)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(appId);

        var result = (JsonObject)file.DeepClone();
        if (result["removedProfiles"] is JsonArray list)
        {
            RemoveText(list, appId);
        }

        return result;
    }

    /// <summary>Whether an entry of <c>ownApps</c> has this id, also an entry that the reader skips: its profile must stay.</summary>
    public static bool HasOwnEntry(JsonObject file, string appId)
    {
        ArgumentNullException.ThrowIfNull(file);

        return file["ownApps"] is JsonArray own && own.OfType<JsonObject>().Any(entry => IdOf(entry) == appId);
    }

    private static void Remove(JsonObject file, TileRemovedPreference change)
    {
        foreach (var name in (string[])["ownApps", "pinnedGames"])
        {
            if (file[name] is not JsonArray list)
            {
                continue;
            }

            for (var index = list.Count - 1; index >= 0; index--)
            {
                if (list[index] is JsonObject entry && IdOf(entry) == change.AppId)
                {
                    list.RemoveAt(index);
                }
            }
        }

        if (file["tiles"] is JsonObject tiles)
        {
            tiles.Remove(change.AppId);
        }

        RemoveFromOrder(file, change.AppId);
        if (change.WithProfile)
        {
            var profiles = Array(file, "removedProfiles");
            RemoveText(profiles, change.AppId);
            profiles.Add((JsonNode)JsonValue.Create(change.AppId));
        }
    }

    // An entry that has the same source and code goes: it is the older choice for this button.
    private static void Learn(JsonArray list, IReadOnlyList<LearnedButton> buttons)
    {
        foreach (var button in buttons)
        {
            var source = JsonSerializer.SerializeToNode(button.Source, FileOptions)!.GetValue<string>();
            for (var index = list.Count - 1; index >= 0; index--)
            {
                if (list[index] is JsonObject entry
                    && StringOf(entry["source"]) == source
                    && entry["code"] is JsonValue code
                    && code.GetValueKind() == JsonValueKind.Number
                    && code.TryGetValue<int>(out var number)
                    && number == button.Code)
                {
                    list.RemoveAt(index);
                }
            }

            list.Add((JsonNode)new JsonObject
            {
                ["function"] = JsonSerializer.SerializeToNode(button.Function, FileOptions),
                ["source"] = source,
                ["code"] = button.Code,
            });
        }
    }

    // Only this field of the tile goes; an entry that is not there stays away.
    private static void DropTileField(JsonObject file, string appId, string field)
    {
        if (file["tiles"] is JsonObject tiles && tiles[appId] is JsonObject entry)
        {
            entry.Remove(field);
        }
    }

    // A program of the Store has only its AUMID: the reader takes `exe` first, so the entry holds no empty `exe` (AD-31).
    private static JsonObject Program(string exe, IReadOnlyList<string> args, string? aumid) =>
        aumid is not null
            ? new() { ["aumid"] = aumid }
            : new()
            {
                ["exe"] = exe,
                ["args"] = new JsonArray([.. args.Select(arg => (JsonNode)JsonValue.Create(arg))]),
            };

    // The entry that is not there any more stays away, and then the order stays as it is too.
    private static void Move(JsonObject file, TileCategoryPreference change)
    {
        var entries = file["ownApps"] is JsonArray own
            ? own.OfType<JsonObject>().Where(item => IdOf(item) == change.AppId).ToList()
            : [];
        if (entries.Count == 0)
        {
            return;
        }

        foreach (var entry in entries)
        {
            entry["category"] = JsonSerializer.SerializeToNode(change.Category, FileOptions);
        }

        AppendToOrder(file, change.Category, change.Order, change.AppId);
    }

    // The place of the tile in its tab: the list of the file, then the ids of `before` that it does not have, then the tile. It leaves every other list.
    private static void AppendToOrder(JsonObject file, AppCategory category, IReadOnlyList<string> before, string appId)
    {
        RemoveFromOrder(file, appId);
        var tab = JsonSerializer.SerializeToNode(category, FileOptions)!.GetValue<string>();
        var list = Array(Object(file, "order"), tab);
        var listed = list.Select(StringOf).ToHashSet(StringComparer.Ordinal);
        foreach (var other in before.Where(other => other != appId && listed.Add(other)))
        {
            list.Add((JsonNode)JsonValue.Create(other));
        }

        list.Add((JsonNode)JsonValue.Create(appId));
    }

    private static void RemoveFromOrder(JsonObject file, string appId)
    {
        if (file["order"] is not JsonObject order)
        {
            return;
        }

        foreach (var (_, value) in order)
        {
            if (value is JsonArray list)
            {
                RemoveText(list, appId);
            }
        }
    }

    private static void RemoveText(JsonArray list, string text)
    {
        for (var index = list.Count - 1; index >= 0; index--)
        {
            if (StringOf(list[index]) == text)
            {
                list.RemoveAt(index);
            }
        }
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

    private static string? IdOf(JsonObject entry) => StringOf(entry["id"]);

    // A string that holds half of a surrogate pair parses, but GetString throws; it matches no id.
    private static string? StringOf(JsonNode? node)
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
