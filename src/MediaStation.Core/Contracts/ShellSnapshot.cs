using System.Collections.Generic;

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
}

/// <summary>
/// Kafelek aplikacji w snapshocie; <see cref="AppId"/> jest stabilnym kluczem fokusu UI (AD-16),
/// a <see cref="Title"/> to podpis kafelka z <c>apps.json</c>. <see cref="Icon"/> is the picture with its host (AD-26), or <c>null</c> when there is none
/// or App did not find the file (kafelek pokazuje wtedy sam tytuł); <see cref="Type"/> wybiera wariant
/// chipa i linii stanu (np. „Wstrzymane” tylko dla <c>web</c>). <see cref="ContentTitle"/> to tytuł z ostatniego faktu <c>playback</c> (AD-7, R14)
/// albo <c>null</c>, gdy go nie ma; wchodzi tylko do linii <c>web</c> w <c>background</c>, a strona go podaje, więc nie trafia do logu pętli.
/// <see cref="UnavailableReason"/> is the reason of <see cref="AppLifecycleState.Unavailable"/> and <c>null</c> in every other state and for a type without a host.
/// </summary>
public sealed record AppSnapshot(
    string AppId,
    AppCategory Category,
    AppLifecycleState State,
    string Title,
    ImageRef? Icon,
    AppType Type,
    string? ContentTitle,
    UnavailableReason? UnavailableReason)
{
    // A name the user typed is in no ToString() (E01-REQ-12).
    public override string ToString() => $"AppSnapshot {{ AppId = {AppId}, Category = {Category}, State = {State}, TitleLength = {Title.Length}, Type = {Type} }}";
}

/// <summary>
/// Żądanie fokusu dla UI (AD-16). <see cref="Target"/> to <see cref="DefaultTarget"/> albo <c>appId</c>;
/// UI stosuje każde nowe <see cref="Seq"/> dokładnie raz.
/// </summary>
public sealed record FocusRequest(string Target, long Seq)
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

/// <summary>
/// Pełny snapshot widoku wysyłany z Core do Shell (AD-16). UI odrzuca snapshot ze starszym <see cref="Rev"/>.
/// Kolejność pól jest kontraktem JSON i schematu. <see cref="ShellOsk"/> is <c>true</c> while the on-screen keyboard is open over the home screen
/// (AD-8 "Klawiatura bez pola", ticket 8.25): the Shell then draws no focus, so only the keyboard has one. <see cref="Update"/> is the offer and the phase of the update (ticket 11.13). <see cref="UserName"/> is the name of the greeting (AD-24); empty means no name.
/// </summary>
public sealed record ShellSnapshot(
    long Rev,
    ShellScreen Screen,
    IReadOnlyList<ConfigError> ConfigErrors,
    IReadOnlyList<AppSnapshot> Apps,
    FocusRequest? FocusRequest,
    bool ShellOsk,
    UpdateSnapshot Update,
    string UserName)
{
    // The typed texts are in no ToString() (E01-REQ-12).
    public override string ToString() =>
        $"ShellSnapshot {{ Rev = {Rev}, Screen = {Screen}, Apps = {Apps.Count}, ShellOsk = {ShellOsk}, UserNameLength = {UserName.Length} }}";
}
