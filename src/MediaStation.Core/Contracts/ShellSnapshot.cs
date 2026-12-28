using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MediaStation.Core.Contracts;

/// <summary>Ekran, który shell ma pokazać.</summary>
public enum ShellScreen
{
    Placeholder,
    ConfigError,
}

/// <summary>Stan cyklu życia aplikacji widziany przez Shell (AD-10).</summary>
public enum AppLifecycleState
{
    NotRunning,
    Starting,
    Foreground,
    Background,
    Stopping,
    Failed,

    /// <summary>
    /// The tile cannot start, and it is not a failure. Without a <see cref="UnavailableReason"/> the app type has no host in this build (AD-10, "Typ bez
    /// hosta"); with one, the program or the browser of the tile is missing (AD-31).
    /// </summary>
    Unavailable,
}

/// <summary>Why a tile is <see cref="AppLifecycleState.Unavailable"/> (AD-31, E02-REQ-19).</summary>
public enum UnavailableReason
{
    /// <summary>The program file of a <c>native</c> entry does not exist.</summary>
    ProgramMissing,

    /// <summary>Microsoft Edge is not installed, for a <c>web</c> or <c>website</c> tile.</summary>
    EdgeMissing,

    /// <summary>Moonlight was there and is gone, for a tile of Moonlight, of a computer or of a pinned game (AD-29, "Brak Moonlight").</summary>
    MoonlightMissing,

    /// <summary>Moonlight does not know the computer of a pinned game any more (AD-29).</summary>
    HostMissing,
}

/// <summary>The state of a computer of Moonlight as its tile shows it (AD-29).</summary>
public enum ComputerState
{
    /// <summary>No answer yet, or a question runs after a break.</summary>
    Checking,

    /// <summary>The computer answered, and Moonlight is paired with it.</summary>
    On,

    /// <summary>The computer does not answer on the home network.</summary>
    Off,

    /// <summary>The computer answered, but Moonlight is not paired with it.</summary>
    Unpaired,
}

/// <summary>A game runs on the computer; <see cref="Title"/> is <c>null</c> when the list of its games does not have it.</summary>
public sealed record ComputerGame(string? Title)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ComputerGame {{ TitleLength = {Title?.Length ?? 0} }}";
}

/// <summary>A game session of this device with the computer that is in the background; <see cref="Title"/> is <c>null</c> when no list has the game.</summary>
public sealed record ComputerSession(string? Title, bool GameEnded)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ComputerSession {{ TitleLength = {Title?.Length ?? 0}, GameEnded = {GameEnded} }}";
}

/// <summary>
/// The part of a tile that only a computer has; <see cref="Game"/> is <c>null</c> when no running game is known, and <see cref="Session"/> is set only while a
/// session of this device with the computer is in the background (AD-30).
/// </summary>
public sealed record ComputerSnapshot(ComputerState State, ComputerGame? Game, ComputerSession? Session = null);

/// <summary>
/// The part of a tile that only a pinned game has (AD-29, AD-30): its computer and game, the state of the computer, whether the game runs on it and, for a
/// session in the background, whether the computer no longer gives the game (<c>gameEnded</c>). Core decides; the Shell compares no games.
/// </summary>
public sealed record PinnedGameSnapshot(string HostId, int GameId, ComputerState Computer, bool Running, bool GameEnded);

/// <summary>
/// Kafelek aplikacji w snapshocie; <see cref="AppId"/> jest stabilnym kluczem fokusu UI (AD-16),
/// a <see cref="Title"/> to podpis kafelka z <c>apps.json</c>. <see cref="Icon"/> is the picture with its host (AD-26), or <c>null</c> when there is none
/// or App did not find the file (kafelek pokazuje wtedy sam tytuł); <see cref="Type"/> wybiera wariant
/// chipa i linii stanu (np. „Wstrzymane” tylko dla <c>web</c>). <see cref="ContentTitle"/> to tytuł z ostatniego faktu <c>playback</c> (AD-7, R14)
/// albo <c>null</c>, gdy go nie ma; wchodzi tylko do linii <c>web</c> w <c>background</c>, a strona go podaje, więc nie trafia do logu pętli.
/// <see cref="UnavailableReason"/> is the reason of <see cref="AppLifecycleState.Unavailable"/> and <c>null</c> in every other state and for a type without a host.
/// <see cref="Computer"/> is set only for the tile of a computer that Moonlight knows (AD-29): its <see cref="AppId"/> is the host id, its
/// <see cref="Title"/> the name of the computer and its <see cref="State"/> always <see cref="AppLifecycleState.NotRunning"/>.
/// <see cref="PinnedGame"/> is set only for the tile <c>game-…</c> of a pinned game, whose <see cref="Computer"/> is <c>null</c>; <see cref="OtherGameTitle"/> is
/// then the value of <c>lastOutcome.otherGameTitle</c> on the tile of the game of that outcome, and <c>null</c> on every other tile (AD-30, UX-47).
/// </summary>
public sealed record AppSnapshot(
    string AppId,
    AppCategory Category,
    AppLifecycleState State,
    string Title,
    ImageRef? Icon,
    AppType Type,
    string? ContentTitle,
    UnavailableReason? UnavailableReason,
    ComputerSnapshot? Computer,
    [property: JsonRequired] string? OtherGameTitle = null,
    [property: JsonRequired] PinnedGameSnapshot? PinnedGame = null)
{
    // A name the user typed is in no ToString() (E01-REQ-12).
    public override string ToString() => $"AppSnapshot {{ AppId = {AppId}, Category = {Category}, State = {State}, TitleLength = {Title.Length}, Type = {Type} }}";
}

/// <summary>
/// Żądanie fokusu dla UI (AD-16). <see cref="Target"/> to <see cref="DefaultTarget"/> albo <c>appId</c>;
/// UI stosuje każde nowe <see cref="Seq"/> dokładnie raz. <see cref="GameId"/> is set only for a return to the game of the computer <see cref="Target"/> (AD-30).
/// </summary>
public sealed record FocusRequest(string Target, long Seq, int? GameId = null)
{
    /// <summary>Zakładka Video, pierwszy kafelek, a bez kafelków Video pierwszy kafelek pierwszej niepustej zakładki (zimny start, restart, wybudzenie).</summary>
    public const string DefaultTarget = "default";
}

/// <summary>Where the update stands (AD-17, ticket 11.13): <c>idle</c>, <c>downloading</c> the package, <c>applying</c> (unpacked, the switch is going on) or <c>failed</c>.</summary>
public enum UpdatePhase
{
    Idle,
    Downloading,
    Applying,
    Failed,
}

/// <summary>
/// The update as the Shell sees it (AD-16, AD-17, ticket 11.13): <see cref="Available"/> when the Updater offers <see cref="Version"/> (a version folder name, <c>null</c> without an offer),
/// and the <see cref="Phase"/> of the install. The last field of <see cref="ShellSnapshot"/>.
/// </summary>
public sealed record UpdateSnapshot(bool Available, string? Version, UpdatePhase Phase)
{
    /// <summary>No offer, nothing going on.</summary>
    public static UpdateSnapshot None { get; } = new(false, null, UpdatePhase.Idle);
}

/// <summary>The actions of the config error screen (AD-24). The first button is <see cref="Restore"/> or <see cref="StartOver"/>, the second <see cref="Retry"/>.</summary>
public enum ConfigRecoveryAction
{
    /// <summary>Each broken file gets the name <c>.broken-…</c> and its good copy from <c>last-good\</c> comes back.</summary>
    Restore,

    /// <summary>All four files get the name <c>.broken-…</c>; profiles and <c>data\</c> stay.</summary>
    StartOver,

    /// <summary>No file changes.</summary>
    Retry,
}

/// <summary>
/// The config error screen (AD-24, E04-REQ-13, E04-REQ-20): the language of its texts, the folder <c>config\</c> that the start reads, the first
/// button and whether the restart waits, so the sentence stands in place of the buttons.
/// </summary>
public sealed record ConfigRecoverySnapshot(SettingsLanguage Language, string Folder, ConfigRecoveryAction FirstAction, bool Restarting)
{
    // The folder has the name of the Windows account, so it is in no ToString().
    public override string ToString() => $"ConfigRecoverySnapshot {{ Language = {Language}, FirstAction = {FirstAction}, Restarting = {Restarting} }}";
}

/// <summary>
/// Pełny snapshot widoku wysyłany z Core do Shell (AD-16). UI odrzuca snapshot ze starszym <see cref="Rev"/>.
/// Kolejność pól jest kontraktem JSON i schematu. <see cref="ShellOsk"/> is <c>true</c> while the on-screen keyboard is open over the home screen
/// (AD-8 "Klawiatura bez pola", ticket 8.25): the Shell then draws no focus, so only the keyboard has one. <see cref="Update"/> is the offer and the phase of the update (ticket 11.13). <see cref="UserName"/> is the name of the greeting (AD-24); empty means no name.
/// <see cref="ComputersUnreadable"/> is <c>true</c> when the store of Moonlight cannot be read and no computer is known (AD-29).
/// <see cref="ConfigRecovery"/> is set only on the config error screen (AD-24), from the first snapshot on.
/// </summary>
public sealed record ShellSnapshot(
    long Rev,
    ShellScreen Screen,
    IReadOnlyList<ConfigError> ConfigErrors,
    IReadOnlyList<AppSnapshot> Apps,
    FocusRequest? FocusRequest,
    bool ShellOsk,
    UpdateSnapshot Update,
    string UserName,
    bool ComputersUnreadable,
    ConfigRecoverySnapshot? ConfigRecovery)
{
    // The typed texts are in no ToString() (E01-REQ-12).
    public override string ToString() =>
        $"ShellSnapshot {{ Rev = {Rev}, Screen = {Screen}, Apps = {Apps.Count}, ShellOsk = {ShellOsk}, UserNameLength = {UserName.Length} }}";
}
