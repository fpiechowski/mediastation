using System.Collections.Generic;
using System.Text.Json.Serialization;
using MediaStation.Core.Config;

namespace MediaStation.Core.Contracts;

/// <summary>The language of the texts of the Shell (AD-26), already resolved from the choice and the Windows language.</summary>
public enum SettingsLanguage
{
    Pl,
    En,
}

/// <summary>The hour format of Windows (E01-REQ-13): 24 hours, or 12 hours with AM and PM. It does not depend on the language.</summary>
public enum ClockFormat
{
    H24,
    H12,
}

/// <summary>Why the start with Windows cannot be read or changed (E01-REQ-11). The Shell has the sentence for each.</summary>
public enum AutostartProblem
{
    /// <summary>There is no task, it has no "at logon" trigger, or the whole task is off.</summary>
    TaskUnavailable,

    /// <summary>The task could not be read.</summary>
    Unreadable,

    /// <summary>The task was read, but Windows did not take the change.</summary>
    ChangeRefused,
}

/// <summary>
/// The start with Windows as the scheduled task says it (E01-REQ-11): <see cref="Enabled"/> of the "at logon" trigger. <c>null</c> with no
/// <see cref="Problem"/> means "not read yet"; <c>null</c> with a problem means "unknown".
/// </summary>
public sealed record AutostartSettings(bool? Enabled, AutostartProblem? Problem);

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

    /// <summary>An own website tile (AD-26, AD-31).</summary>
    Website,

    /// <summary>A computer that Moonlight knows (AD-29): it can be hidden and ordered, and it has no name to change.</summary>
    Computer,

    /// <summary>A game pinned to the <c>Game</c> tab (AD-29): it can be hidden, renamed, ordered and unpinned.</summary>
    PinnedGame,
}

/// <summary>
/// One tile of the settings, hidden or not. <see cref="Url"/> is the address of a website tile, and <c>null</c> for every other kind. <see cref="Own"/> says
/// that the user added the tile (an entry of <c>ownApps</c>): only such a tile changes its tab or is removed (AD-26). <see cref="ProgramName"/> is the
/// name of the program of an own <c>native</c> tile, never its path, and <c>null</c> for every other tile. <see cref="Elevated"/> says that the last run of
/// the program of a <c>native</c> tile was as administrator (AD-26, UX-22); it is <c>false</c> for every other kind.
/// </summary>
public sealed record SettingsTile(string AppId, AppCategory Category, SettingsTileKind Kind, string Title, bool Hidden, string? Url, bool Own, string? ProgramName, bool Elevated)
{
    // A name the user typed, an address and a name of a program are in no ToString() (E01-REQ-12, E02-REQ-10).
    public override string ToString() =>
        $"SettingsTile {{ AppId = {AppId}, Category = {Category}, Kind = {Kind}, TitleLength = {Title.Length}, Hidden = {Hidden}, UrlLength = {Url?.Length ?? 0}, Own = {Own}, ProgramNameLength = {ProgramName?.Length ?? 0}, Elevated = {Elevated} }}";
}

/// <summary>
/// The values of the settings screens (AD-26), envelope type <c>settings</c>: the whole state with its own <see cref="Rev"/>, the latest wins. The home
/// screen keeps the snapshot as its only source; this message gives the settings their lists and values. <see cref="Tiles"/> are in the effective
/// order (AD-24): within a tab, the order of the home screen. <see cref="Language"/> is the language of the texts, <see cref="LanguageChoice"/> the
/// choice of the user, and <see cref="WindowsLanguage"/> the language that <c>auto</c> gives, which the choice "as Windows" names.
/// </summary>
public sealed record ShellSettings(
    long Rev,
    SettingsLanguage Language,
    UiLanguage LanguageChoice,
    SettingsLanguage WindowsLanguage,
    ClockFormat Clock,
    AutostartSettings Autostart,
    IReadOnlyList<SettingsTile> Tiles,
    string UserName,
    IReadOnlyList<RemoteButtonState> Remote)
{
    // The typed texts are in no ToString() (E01-REQ-12).
    public override string ToString() =>
        $"ShellSettings {{ Rev = {Rev}, Language = {Language}, LanguageChoice = {LanguageChoice}, Clock = {Clock}, Autostart = {Autostart}, Tiles = {Tiles.Count}, UserNameLength = {UserName.Length} }}";
}

/// <summary>One change that the Shell asks for (AD-26). The union is closed; each settings ticket adds the records it uses.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SetTileHidden), "setTileHidden")]
[JsonDerivedType(typeof(SetTileOrder), "setTileOrder")]
[JsonDerivedType(typeof(SetLanguageChoice), "setLanguage")]
[JsonDerivedType(typeof(SetStartWithWindows), "setAutostart")]
[JsonDerivedType(typeof(AddWebsite), "addWebsite")]
[JsonDerivedType(typeof(SetWebsiteUrl), "setWebsiteUrl")]
[JsonDerivedType(typeof(SetTileCategory), "setTileCategory")]
[JsonDerivedType(typeof(RemoveTile), "removeTile")]
[JsonDerivedType(typeof(AddProgram), "addProgram")]
[JsonDerivedType(typeof(SetProgram), "setProgram")]
[JsonDerivedType(typeof(SetMoonlightProgram), "setMoonlightProgram")]
[JsonDerivedType(typeof(ResetRemote), "resetRemote")]
[JsonDerivedType(typeof(PinGame), "pinGame")]
[JsonDerivedType(typeof(UnpinGame), "unpinGame")]
public abstract record SettingChange;

/// <summary>Pin a game of a computer to the <c>Game</c> tab (E03-REQ-17). The answer carries the <c>appId</c> of its tile, also of a tile that is there.</summary>
public sealed record PinGame(string HostId, int GameId) : SettingChange;

/// <summary>Remove the tile of a pinned game (E03-REQ-17). The game is not ended; a session in the background is disconnected.</summary>
public sealed record UnpinGame(string AppId) : SettingChange;

/// <summary>Make a program of the last <c>programs</c> list the Moonlight program (E03-REQ-10); it takes effect at the next start of the window.</summary>
public sealed record SetMoonlightProgram(string ProgramKey) : SettingChange;

/// <summary>Remove all learned buttons (E04-REQ-07); the Shell asks after its dialog.</summary>
public sealed record ResetRemote : SettingChange;

/// <summary>Hide or show a tile. A running application is closed before it is hidden (AD-25).</summary>
public sealed record SetTileHidden(string AppId, bool Hidden) : SettingChange;

/// <summary>The order of one tab: <see cref="AppIds"/> holds each tile of the tab once, hidden tiles too.</summary>
public sealed record SetTileOrder(AppCategory Category, IReadOnlyList<string> AppIds) : SettingChange;

/// <summary>The language of the user: <c>auto</c> (as Windows), <c>pl</c> or <c>en</c> (E01-REQ-11).</summary>
public sealed record SetLanguageChoice(UiLanguage Language) : SettingChange;

/// <summary>Turn the "at logon" trigger of the scheduled task on or off (E01-REQ-11, AD-32).</summary>
public sealed record SetStartWithWindows(bool Enabled) : SettingChange;

/// <summary>Add a website tile at the end of its tab (E02-REQ-01). An empty <see cref="Title"/> means the name from the address.</summary>
public sealed record AddWebsite(string Url, string Title, AppCategory Category) : SettingChange
{
    public override string ToString() => $"AddWebsite {{ UrlLength = {Url.Length}, TitleLength = {Title.Length}, Category = {Category} }}";
}

/// <summary>Change the address of a website tile (E02-REQ-12); it takes effect at the next start of the tile.</summary>
public sealed record SetWebsiteUrl(string AppId, string Url) : SettingChange
{
    public override string ToString() => $"SetWebsiteUrl {{ AppId = {AppId}, UrlLength = {Url.Length} }}";
}

/// <summary>Move an own tile to the end of another tab (E02-REQ-12).</summary>
public sealed record SetTileCategory(string AppId, AppCategory Category) : SettingChange;

/// <summary>Remove an own tile (E02-REQ-13). A running application is closed first (AD-25).</summary>
public sealed record RemoveTile(string AppId) : SettingChange;

/// <summary>
/// Add a tile for a program of the last <c>programs</c> list at the end of Video (E02-REQ-16). <see cref="ProgramKey"/> is its key, so the Shell never
/// sends a path.
/// </summary>
public sealed record AddProgram(string ProgramKey) : SettingChange;

/// <summary>Give an own program tile another program of the last list (E02-REQ-12); it takes effect at the next start of the tile.</summary>
public sealed record SetProgram(string AppId, string ProgramKey) : SettingChange;

/// <summary>Why a change did not happen. The Shell makes the sentence from the code and <see cref="SettingResult.Args"/>.</summary>
public enum SettingErrorCode
{
    PreferencesWriteFailed,
    AppCloseFailed,
    UnknownTile,

    /// <summary>The typed value is longer than the limit of its field (AD-27, step 5).</summary>
    TextTooLong,

    /// <summary>The scheduled task does not say what the user asked for (E01-REQ-11); <see cref="AutostartSettings.Problem"/> says why.</summary>
    AutostartFailed,

    /// <summary>The text is no address of a website (E02-REQ-02).</summary>
    InvalidAddress,

    /// <summary>The key is not on the last list of programs (E02-REQ-16).</summary>
    UnknownProgram,

    /// <summary>The program is not Moonlight (E03-REQ-10).</summary>
    NotMoonlight,
}

/// <summary>The one answer to <see cref="ChangeSetting"/>: Core → Shell, sent once.</summary>
public sealed record SettingResult(string ChangeId, bool Ok, SettingErrorCode? ErrorCode, IReadOnlyDictionary<string, string>? Args);
