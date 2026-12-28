using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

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

/// <summary>
/// The choice of one tile in <c>tiles.&lt;appId&gt;</c>. <see cref="Hidden"/> is <c>null</c> when the user did not choose: the tile is then visible, unless its
/// entry is hidden by default (AD-25). <see cref="Title"/> is the name the user typed, or <c>null</c>
/// for the name of the registry. <see cref="Elevated"/> is no choice but a fact of the last run of a program: it ran as administrator (AD-26, UX-22).
/// </summary>
public sealed record TilePreference(bool? Hidden, string? Title = null, bool Elevated = false)
{
    // The typed text is in no ToString() (E01-REQ-12).
    public override string ToString() => $"TilePreference {{ Hidden = {Hidden}, TitleLength = {Title?.Length ?? 0}, Elevated = {Elevated} }}";
}

/// <summary>
/// A game pinned to the <c>Game</c> tab (AD-24, AD-29): <see cref="Id"/> is <c>game-&lt;8 hex&gt;</c>, random, and <see cref="Title"/> the raw title of the list at
/// the time of the pin, which <c>stream</c> takes when the list does not have the game any more.
/// </summary>
public sealed record PinnedGame(string Id, string HostId, int GameId, string Title)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"PinnedGame {{ Id = {Id}, HostId = {HostId}, GameId = {GameId} }}";
}

/// <summary>The choices of the user from <c>config\preferences.json</c> (AD-24). An empty <see cref="UserName"/> means no name.</summary>
public sealed record Preferences(UiLanguage Language, string UserName, WizardPreference Wizard)
{
    public const string FileName = "preferences.json";

    public const int SchemaVersion = 1;

    // Before NewInstall: static members start in the order of the text, and NewInstall reads this one.
    private static readonly IReadOnlyDictionary<string, TilePreference> NoTiles = new Dictionary<string, TilePreference>(StringComparer.Ordinal);

    // Before NewInstall for the same reason.
    private static readonly IReadOnlyDictionary<AppCategory, IReadOnlyList<string>> NoOrder = new Dictionary<AppCategory, IReadOnlyList<string>>();

    // Before NewInstall for the same reason.
    private static readonly IReadOnlyList<AppEntry> NoOwnApps = [];

    // Before NewInstall for the same reason.
    private static readonly IReadOnlyList<string> NoRemovedProfiles = [];

    // Before NewInstall for the same reason.
    private static readonly IReadOnlyList<LearnedButton> NoLearned = [];

    // Before NewInstall for the same reason.
    private static readonly IReadOnlyList<PinnedGame> NoPinnedGames = [];

    /// <summary>The choices of an empty <c>config\</c>.</summary>
    public static Preferences NewInstall { get; } = new(UiLanguage.Auto, string.Empty, WizardPreference.Start);

    /// <summary>The choices of the tiles, by <c>appId</c>.</summary>
    public IReadOnlyDictionary<string, TilePreference> Tiles { get; init; } = NoTiles;

    /// <summary>The <c>order</c> field: the <c>appId</c> list of each tab that the user ordered. <see cref="TileOrder"/> applies it.</summary>
    public IReadOnlyDictionary<AppCategory, IReadOnlyList<string>> Order { get; init; } = NoOrder;

    /// <summary>
    /// The <c>ownApps</c> field: the own tiles of the user, in the order of the file (AD-24): a <see cref="WebsiteApp"/> or a <see cref="NativeApp"/> whose
    /// <see cref="AppEntry.Icon"/> is a file in <c>data\images\</c> or empty (AD-31). No message carries them (AD-9); the registry of the host does.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<AppEntry> OwnApps { get; init; } = NoOwnApps;

    /// <summary>The <c>pinnedGames</c> field: the pinned games, in the order of the file (AD-24, AD-29).</summary>
    [JsonIgnore]
    public IReadOnlyList<PinnedGame> PinnedGames { get; init; } = NoPinnedGames;

    /// <summary>
    /// The <c>removedProfiles</c> field: the <c>appId</c> of each removed website tile whose browser profile the store still has to delete (AD-24, AD-25).
    /// Only names of the shape of <see cref="PreferencesReader.IsSiteId"/> are read.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> RemovedProfiles { get; init; } = NoRemovedProfiles;

    /// <summary>The <c>moonlight.program</c> field: the full path of the <c>.exe</c> of Moonlight that the user picked, or <c>null</c> (AD-29).</summary>
    // No message carries the path: it can hold the name of the Windows account.
    [JsonIgnore]
    public string? MoonlightProgram { get; init; }

    /// <summary>
    /// The <c>remote.learned</c> field: the buttons the user taught (AD-28), in the order of the file. No message carries them, because a code of a button
    /// is only in the file and in memory (E04-REQ-09).
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<LearnedButton> Learned { get; init; } = NoLearned;

    /// <summary>The choice of the user for the tile, or <paramref name="byDefault"/> without one.</summary>
    public bool IsHidden(string appId, bool byDefault = false) => Tiles.TryGetValue(appId, out var tile) && tile.Hidden is { } hidden ? hidden : byDefault;

    /// <summary>Whether the last run of the program of the tile was as administrator (AD-26).</summary>
    public bool IsElevated(string appId) => Tiles.TryGetValue(appId, out var tile) && tile.Elevated;

    /// <summary>The name of the tile: the one the user typed, or else <paramref name="registryTitle"/> (AD-24).</summary>
    public string TitleOf(string appId, string registryTitle) =>
        Tiles.TryGetValue(appId, out var tile) && tile.Title is { } title ? title : registryTitle;

    // The dictionaries compare by value, so two reads of the same file are equal.
    public bool Equals(Preferences? other) =>
        other is not null
        && Language == other.Language
        && UserName == other.UserName
        && Wizard == other.Wizard
        && Tiles.Count == other.Tiles.Count
        && Tiles.All(pair => other.Tiles.TryGetValue(pair.Key, out var tile) && tile == pair.Value)
        && Order.Count == other.Order.Count
        && Order.All(pair => other.Order.TryGetValue(pair.Key, out var list) && list.SequenceEqual(pair.Value, StringComparer.Ordinal))
        && OwnApps.SequenceEqual(other.OwnApps)
        && RemovedProfiles.SequenceEqual(other.RemovedProfiles, StringComparer.Ordinal)
        && MoonlightProgram == other.MoonlightProgram
        && Learned.SequenceEqual(other.Learned)
        && PinnedGames.SequenceEqual(other.PinnedGames);

    public override int GetHashCode() => HashCode.Combine(Language, UserName, Wizard, Tiles.Count, Order.Count, OwnApps.Count, (RemovedProfiles.Count, Learned.Count, PinnedGames.Count), MoonlightProgram);

    // The typed texts are in no ToString() (E01-REQ-12), no path (AD-29), no title of a game and no code of a button (E04-REQ-09).
    public override string ToString() =>
        $"Preferences {{ Language = {Language}, UserNameLength = {UserName.Length}, Wizard = {Wizard}, Tiles = {Tiles.Count}, Order = {Order.Count}, OwnApps = {OwnApps.Count}, RemovedProfiles = {RemovedProfiles.Count}, MoonlightProgram = {MoonlightProgram is not null}, Learned = {Learned.Count}, PinnedGames = {PinnedGames.Count} }}";
}

/// <summary>One change of <c>preferences.json</c> (AD-24). Each later settings ticket adds its own record.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(InitializePreferences), "initialize")]
[JsonDerivedType(typeof(TileHiddenPreference), "setTileHidden")]
[JsonDerivedType(typeof(TileOrderPreference), "setTileOrder")]
[JsonDerivedType(typeof(UserNamePreference), "setUserName")]
[JsonDerivedType(typeof(TileTitlePreference), "setTileTitle")]
[JsonDerivedType(typeof(LanguagePreference), "setLanguage")]
[JsonDerivedType(typeof(OwnWebsitePreference), "addWebsite")]
[JsonDerivedType(typeof(WebsiteUrlPreference), "setWebsiteUrl")]
[JsonDerivedType(typeof(TileRemovedPreference), "removeTile")]
[JsonDerivedType(typeof(TileCategoryPreference), "setTileCategory")]
[JsonDerivedType(typeof(OwnProgramPreference), "addProgram")]
[JsonDerivedType(typeof(ProgramPreference), "setProgram")]
[JsonDerivedType(typeof(TileElevatedPreference), "setTileElevated")]
[JsonDerivedType(typeof(MoonlightProgramPreference), "setMoonlightProgram")]
[JsonDerivedType(typeof(LearnButtonPreference), "learnButton")]
[JsonDerivedType(typeof(RemoteResetPreference), "resetRemote")]
[JsonDerivedType(typeof(PinnedGamePreference), "pinGame")]
public abstract record PreferenceChange;

/// <summary>
/// Adds one entry to <c>pinnedGames</c> and writes <c>order.game</c> as the list of the file, then the ids of <see cref="Order"/> that it does not have, then the
/// id of the game, so the new tile is at the end of the tab (AD-24).
/// </summary>
public sealed record PinnedGamePreference(PinnedGame Game, IReadOnlyList<string> Order) : PreferenceChange
{
    public override string ToString() => $"PinnedGamePreference {{ AppId = {Game.Id}, HostId = {Game.HostId}, GameId = {Game.GameId} }}";
}

/// <summary>Writes <c>moonlight.program</c>; the other fields of <c>moonlight</c> and of the file stay.</summary>
public sealed record MoonlightProgramPreference(string Exe) : PreferenceChange
{
    public override string ToString() => $"MoonlightProgramPreference {{ Length = {Exe.Length} }}";
}

/// <summary>
/// Adds the buttons of one confirmed learning to <c>remote.learned</c> (AD-28). An entry with the same source and code goes first, and the other fields of
/// <c>remote</c> stay.
/// </summary>
public sealed record LearnButtonPreference : PreferenceChange
{
    [JsonIgnore]
    public IReadOnlyList<LearnedButton> Buttons { get; init; } = [];

    public bool Equals(LearnButtonPreference? other) => other is not null && Buttons.SequenceEqual(other.Buttons);

    public override int GetHashCode() => Buttons.Count;

    public override string ToString() => $"LearnButtonPreference {{ Buttons = {Buttons.Count} }}";
}

/// <summary>Removes <c>remote.learned</c> (E04-REQ-07); the other fields of <c>remote</c> stay.</summary>
public sealed record RemoteResetPreference : PreferenceChange;

/// <summary>Writes the start values of the startup table into the fields that the file does not have yet.</summary>
public sealed record InitializePreferences(Preferences Preferences) : PreferenceChange;

/// <summary>Writes <c>tiles.&lt;appId&gt;.hidden</c>; the other fields of the entry stay for a newer version.</summary>
public sealed record TileHiddenPreference(string AppId, bool Hidden) : PreferenceChange;

/// <summary>Writes the whole list of one tab to <c>order.&lt;category&gt;</c>; the other tabs and unknown fields stay.</summary>
public sealed record TileOrderPreference(AppCategory Category, IReadOnlyList<string> AppIds) : PreferenceChange;

/// <summary>Writes <c>language</c>; the other fields stay.</summary>
public sealed record LanguagePreference(UiLanguage Language) : PreferenceChange;

/// <summary>
/// Adds a website entry at the end of <c>ownApps</c> (AD-24); the other entries and unknown fields stay. With <see cref="Order"/> it also writes
/// <c>order.&lt;category&gt;</c> with the new tile at the end, as <see cref="TileCategoryPreference"/> does (DW-619).
/// </summary>
public sealed record OwnWebsitePreference(string AppId, AppCategory Category, string Title, string Url) : PreferenceChange
{
    /// <summary>The ids of the tab before the new tile, or <c>null</c> to leave <c>order</c>.</summary>
    public IReadOnlyList<string>? Order { get; init; }

    public override string ToString() => $"OwnWebsitePreference {{ AppId = {AppId}, Category = {Category}, TitleLength = {Title.Length}, UrlLength = {Url.Length} }}";
}

/// <summary>Writes the <c>url</c> of the entry <see cref="AppId"/> of <c>ownApps</c>; its other fields stay.</summary>
public sealed record WebsiteUrlPreference(string AppId, string Url) : PreferenceChange
{
    public override string ToString() => $"WebsiteUrlPreference {{ AppId = {AppId}, UrlLength = {Url.Length} }}";
}

/// <summary>
/// Adds a program entry at the end of <c>ownApps</c> (AD-24, AD-31): <c>type: native</c> with <c>program: { exe, args }</c>, or with
/// <c>program: { aumid }</c> for a program of the Store, and, with a picture, the file of <c>data\images\</c> in <c>icon</c>. The other entries and
/// unknown fields stay.
/// </summary>
public sealed record OwnProgramPreference(string AppId, AppCategory Category, string Title, string Exe, IReadOnlyList<string> Args, string? Icon) : PreferenceChange
{
    /// <summary>The package AUMID of a program of the Store, or <c>null</c>.</summary>
    public string? Aumid { get; init; }

    public bool Equals(OwnProgramPreference? other) =>
        other is not null && AppId == other.AppId && Category == other.Category && Title == other.Title && Exe == other.Exe && Args.SequenceEqual(other.Args, StringComparer.Ordinal) && Icon == other.Icon && Aumid == other.Aumid;

    public override int GetHashCode() => HashCode.Combine(AppId, Category, Title, Exe, Args.Count, Icon, Aumid);

    // A name, a path, arguments and an AUMID are in no log.
    public override string ToString() => $"OwnProgramPreference {{ AppId = {AppId}, Category = {Category}, Args = {Args.Count} }}";
}

/// <summary>
/// Writes <c>tiles.&lt;appId&gt;.elevated</c>; <c>false</c> removes the field, and the other fields of the entry stay. Only the Orchestrator makes it, from
/// the fact of the host: no change of the Shell gives it (AD-26, UX-22).
/// </summary>
public sealed record TileElevatedPreference(string AppId, bool Elevated) : PreferenceChange;

/// <summary>
/// Writes <c>program</c>, <c>title</c> and <c>icon</c> of the entry <see cref="AppId"/> of <c>ownApps</c> in one write; without <see cref="Icon"/> the field
/// goes. It removes <c>tiles.&lt;appId&gt;.elevated</c>, the fact of the old program. Its other fields stay.
/// </summary>
public sealed record ProgramPreference(string AppId, string Title, string Exe, IReadOnlyList<string> Args, string? Icon) : PreferenceChange
{
    /// <summary>The package AUMID of a program of the Store, or <c>null</c>.</summary>
    public string? Aumid { get; init; }

    public bool Equals(ProgramPreference? other) =>
        other is not null && AppId == other.AppId && Title == other.Title && Exe == other.Exe && Args.SequenceEqual(other.Args, StringComparer.Ordinal) && Icon == other.Icon && Aumid == other.Aumid;

    public override int GetHashCode() => HashCode.Combine(AppId, Title, Exe, Args.Count, Icon, Aumid);

    public override string ToString() => $"ProgramPreference {{ AppId = {AppId}, Args = {Args.Count} }}";
}

/// <summary>
/// Removes an own tile or a pinned game in one write (AD-25): its entries of <c>ownApps</c> and <c>pinnedGames</c>, <c>tiles.&lt;appId&gt;</c> and its place in each
/// list of <c>order</c>.
/// With <see cref="WithProfile"/> the id also goes once to <c>removedProfiles</c>, and the store deletes the profile.
/// </summary>
public sealed record TileRemovedPreference(string AppId, bool WithProfile) : PreferenceChange;

/// <summary>
/// Moves an own tile to the end of another tab (AD-24): it writes the <c>category</c> of the entry, removes the id from each list of <c>order</c> and writes
/// <c>order.&lt;category&gt;</c> as the list of the file, then the ids of <see cref="Order"/> that it does not have, then the id. A file with no entry of the id
/// stays as it is.
/// </summary>
public sealed record TileCategoryPreference(string AppId, AppCategory Category, IReadOnlyList<string> Order) : PreferenceChange;

/// <summary>Writes <c>userName</c>; an empty value means no name. Only <c>commitText</c> makes it (AD-27).</summary>
public sealed record UserNamePreference(string Value) : PreferenceChange
{
    public override string ToString() => $"UserNamePreference {{ Length = {Value.Length} }}";
}

/// <summary>
/// Writes <c>tiles.&lt;appId&gt;.title</c>; an empty value removes the field, so the tile takes the name of the registry again. The other fields of the
/// entry stay. Only <c>commitText</c> makes it (AD-27).
/// </summary>
public sealed record TileTitlePreference(string AppId, string Value) : PreferenceChange
{
    public override string ToString() => $"TileTitlePreference {{ AppId = {AppId}, Length = {Value.Length} }}";
}
