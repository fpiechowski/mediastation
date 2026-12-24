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

    public static Envelope<ShellSnapshot> Snapshot(ShellSnapshot snapshot) => new(Version, SnapshotType, snapshot);

    public static Envelope<ShellSettings> Settings(ShellSettings settings) => new(Version, SettingsType, settings);

    public static Envelope<SettingResult> SettingResult(SettingResult result) => new(Version, SettingResultType, result);
}
