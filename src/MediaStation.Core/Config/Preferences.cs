using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>Language the user chose (AD-24); <see cref="Auto"/> follows Windows.</summary>
public enum UiLanguage
{
    Auto,
    Pl,
    En,
}

/// <summary>Where the first-run wizard stands (AD-24).</summary>
public enum WizardState
{
    Pending,
    Done,
}

/// <summary>
/// The <c>wizard</c> field of <c>preferences.json</c>. <see cref="Step"/> is <c>welcome</c>, <c>1</c> to <c>4</c> or <c>end</c> while
/// <see cref="State"/> is <see cref="WizardState.Pending"/>, and <c>null</c> when it is done.
/// </summary>
public sealed record WizardPreference(WizardState State, string? Step)
{
    public const string FirstStep = "welcome";

    public static WizardPreference Done { get; } = new(WizardState.Done, null);

    public static WizardPreference Start { get; } = new(WizardState.Pending, FirstStep);
}

/// <summary>The choice of one tile in <c>tiles.&lt;appId&gt;</c>. A tile without a choice is visible.</summary>
public sealed record TilePreference(bool Hidden);

/// <summary>The choices of the user from <c>config\preferences.json</c> (AD-24). An empty <see cref="UserName"/> means no name.</summary>
public sealed record Preferences(UiLanguage Language, string UserName, WizardPreference Wizard)
{
    public const string FileName = "preferences.json";

    public const int SchemaVersion = 1;

    /// <summary>The limit of the name in text elements.</summary>
    public const int MaxUserNameElements = 20;

    // Before NewInstall: static members start in the order of the text, and NewInstall reads this one.
    private static readonly IReadOnlyDictionary<string, TilePreference> NoTiles = new Dictionary<string, TilePreference>(StringComparer.Ordinal);

    // Before NewInstall for the same reason.
    private static readonly IReadOnlyDictionary<AppCategory, IReadOnlyList<string>> NoOrder = new Dictionary<AppCategory, IReadOnlyList<string>>();

    /// <summary>The choices of an empty <c>config\</c>.</summary>
    public static Preferences NewInstall { get; } = new(UiLanguage.Auto, string.Empty, WizardPreference.Start);

    /// <summary>The choices of the tiles, by <c>appId</c>.</summary>
    public IReadOnlyDictionary<string, TilePreference> Tiles { get; init; } = NoTiles;

    /// <summary>The <c>order</c> field: the <c>appId</c> list of each tab that the user ordered. <see cref="TileOrder"/> applies it.</summary>
    public IReadOnlyDictionary<AppCategory, IReadOnlyList<string>> Order { get; init; } = NoOrder;

    public bool IsHidden(string appId) => Tiles.TryGetValue(appId, out var tile) && tile.Hidden;

    // The dictionaries compare by value, so two reads of the same file are equal.
    public bool Equals(Preferences? other) =>
        other is not null
        && Language == other.Language
        && UserName == other.UserName
        && Wizard == other.Wizard
        && Tiles.Count == other.Tiles.Count
        && Tiles.All(pair => other.Tiles.TryGetValue(pair.Key, out var tile) && tile == pair.Value)
        && Order.Count == other.Order.Count
        && Order.All(pair => other.Order.TryGetValue(pair.Key, out var list) && list.SequenceEqual(pair.Value, StringComparer.Ordinal));

    public override int GetHashCode() => HashCode.Combine(Language, UserName, Wizard, Tiles.Count, Order.Count);
}

/// <summary>One change of <c>preferences.json</c> (AD-24). Each later settings ticket adds its own record.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(InitializePreferences), "initialize")]
[JsonDerivedType(typeof(TileHiddenPreference), "setTileHidden")]
[JsonDerivedType(typeof(TileOrderPreference), "setTileOrder")]
public abstract record PreferenceChange;

/// <summary>Writes the start values of the startup table into the fields that the file does not have yet.</summary>
public sealed record InitializePreferences(Preferences Preferences) : PreferenceChange;

/// <summary>Writes <c>tiles.&lt;appId&gt;.hidden</c>; the other fields of the entry stay for a newer version.</summary>
public sealed record TileHiddenPreference(string AppId, bool Hidden) : PreferenceChange;

/// <summary>Writes the whole list of one tab to <c>order.&lt;category&gt;</c>; the other tabs and unknown fields stay.</summary>
public sealed record TileOrderPreference(AppCategory Category, IReadOnlyList<string> AppIds) : PreferenceChange;
