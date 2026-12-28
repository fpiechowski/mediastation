using System;
using System.Collections.Generic;
using System.Text.Json;

namespace MediaStation.Core.Contracts;

/// <summary>
/// Koperta mostu Shell ↔ host: <c>{ v, type, payload }</c> (AD-16). <c>type</c> w camelCase.
/// </summary>
public sealed record Envelope<TPayload>(int V, string Type, TPayload Payload);

/// <summary>Stałe i fabryki koperty mostu.</summary>
public static class Envelope
{
    /// <summary>Major wersja protokołu mostu.</summary>
    public const int Version = 1;

    /// <summary>host → UI: pełny snapshot.</summary>
    public const string SnapshotType = "snapshot";

    /// <summary>UI → host: UI gotowy na snapshot.</summary>
    public const string ReadyType = "ready";

    /// <summary>host → UI: the values of the settings screens (AD-26).</summary>
    public const string SettingsType = "settings";

    /// <summary>host → UI: the one answer to <c>changeSetting</c> (AD-26).</summary>
    public const string SettingResultType = "settingResult";

    /// <summary>host → UI: the list of the installed programs, the answer to <c>requestPrograms</c> (AD-26).</summary>
    public const string ProgramsType = "programs";

    /// <summary>host → UI: the learning of the remote (AD-28).</summary>
    public const string LearningType = "learning";

    /// <summary>host → UI: the computers of Moonlight and their games (AD-26, AD-29).</summary>
    public const string MoonlightType = "moonlight";

    /// <summary>host → UI: the one answer to <c>launchGame</c> (AD-26).</summary>
    public const string GameResultType = "gameResult";

    public static Envelope<GameResult> GameResult(GameResult result) => new(Version, GameResultType, result);

    public static Envelope<ShellSnapshot> Snapshot(ShellSnapshot snapshot) => new(Version, SnapshotType, snapshot);

    public static Envelope<ShellLearning> Learning(ShellLearning learning) => new(Version, LearningType, learning);

    public static Envelope<ShellPrograms> Programs(ShellPrograms programs) => new(Version, ProgramsType, programs);

    public static Envelope<ShellSettings> Settings(ShellSettings settings) => new(Version, SettingsType, settings);

    public static Envelope<ShellMoonlight> Moonlight(ShellMoonlight moonlight) => new(Version, MoonlightType, moonlight);

    public static Envelope<SettingResult> SettingResult(SettingResult result) => new(Version, SettingResultType, result);

    /// <summary>host → UI: the messages of a text field (AD-27), each under the camelCase name of its record.</summary>
    public static IReadOnlyList<Type> TextFieldTypes { get; } =
        [typeof(TextOpen), typeof(TextInsert), typeof(TextDelete), typeof(TextFinish), typeof(TextResult), typeof(TextClose)];

    /// <summary>The envelope <c>type</c> of a message of a text field.</summary>
    public static string TextFieldTypeOf(TextFieldMessage message) => JsonNamingPolicy.CamelCase.ConvertName(message.GetType().Name);

    /// <summary>The envelope of a message of a text field, with the payload of its own record.</summary>
    public static Envelope<JsonElement> TextField(TextFieldMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return new(Version, TextFieldTypeOf(message), JsonSerializer.SerializeToElement(message, message.GetType(), ContractJson.Options));
    }
}
