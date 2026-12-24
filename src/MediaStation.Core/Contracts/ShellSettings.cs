using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MediaStation.Core.Contracts;

/// <summary>The language of the texts of the Shell (AD-26), already resolved from the choice and the Windows language.</summary>
public enum SettingsLanguage
{
    Pl,
    En,
}

/// <summary>What a tile is, for the second line of its row; the Shell has the word for each.</summary>
public enum SettingsTileKind
{
    /// <summary>A <c>web</c> entry.</summary>
    Service,

    /// <summary>A <c>native</c> entry.</summary>
    Program,

    /// <summary>The <c>moonlight</c> entry of the whole application, without <c>host</c> and <c>app</c>.</summary>
    MoonlightApp,

    /// <summary>A <c>moonlight</c> entry with <c>host</c> and <c>app</c>.</summary>
    MoonlightGame,
}

/// <summary>One tile of the settings, hidden or not.</summary>
public sealed record SettingsTile(string AppId, AppCategory Category, SettingsTileKind Kind, string Title, bool Hidden)
{
    // A name the user typed is in no ToString() (E01-REQ-12).
    public override string ToString() => $"SettingsTile {{ AppId = {AppId}, Category = {Category}, Kind = {Kind}, TitleLength = {Title.Length}, Hidden = {Hidden} }}";
}

/// <summary>
/// The values of the settings screens (AD-26), envelope type <c>settings</c>: the whole state with its own <see cref="Rev"/>, the latest wins. The home
/// screen keeps the snapshot as its only source; this message gives the settings their lists and values. <see cref="Tiles"/> are in the effective
/// order (AD-24): within a tab, the order of the home screen.
/// </summary>
public sealed record ShellSettings(long Rev, SettingsLanguage Language, IReadOnlyList<SettingsTile> Tiles, string UserName)
{
    // The typed texts are in no ToString() (E01-REQ-12).
    public override string ToString() => $"ShellSettings {{ Rev = {Rev}, Language = {Language}, Tiles = {Tiles.Count}, UserNameLength = {UserName.Length} }}";
}

/// <summary>One change that the Shell asks for (AD-26). The union is closed; each settings ticket adds the records it uses.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SetTileHidden), "setTileHidden")]
[JsonDerivedType(typeof(SetTileOrder), "setTileOrder")]
public abstract record SettingChange;

/// <summary>Hide or show a tile. A running application is closed before it is hidden (AD-25).</summary>
public sealed record SetTileHidden(string AppId, bool Hidden) : SettingChange;

/// <summary>The order of one tab: <see cref="AppIds"/> holds each tile of the tab once, hidden tiles too.</summary>
public sealed record SetTileOrder(AppCategory Category, IReadOnlyList<string> AppIds) : SettingChange;

/// <summary>Why a change did not happen. The Shell makes the sentence from the code and <see cref="SettingResult.Args"/>.</summary>
public enum SettingErrorCode
{
    PreferencesWriteFailed,
    AppCloseFailed,
    UnknownTile,

    /// <summary>The typed value is longer than the limit of its field (AD-27, step 5).</summary>
    TextTooLong,
}

/// <summary>The one answer to <see cref="ChangeSetting"/>: Core → Shell, sent once.</summary>
public sealed record SettingResult(string ChangeId, bool Ok, SettingErrorCode? ErrorCode, IReadOnlyDictionary<string, string>? Args);
