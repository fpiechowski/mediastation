using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using MediaStation.Core.Config;
using MediaStation.Core.Input;

namespace MediaStation.Core.Contracts;

/// <summary>
/// The registry of the applications (AD-25). The Orchestrator owns it; CommandRouter and the hosts know an application only from this command.
/// It goes once at the start, before the first probe, and again after a change of the own tiles, before the first command to a new
/// <c>appId</c>. Fire-and-forget. <see cref="Entries"/> stay in the process: they hold addresses, and no contract carries them.
/// </summary>
public sealed record SetAppRegistry(long CmdId) : Command(CmdId)
{
    [JsonIgnore]
    public IReadOnlyList<AppEntry> Entries { get; init; } = [];

    public bool Equals(SetAppRegistry? other) => other is not null && CmdId == other.CmdId && Entries.SequenceEqual(other.Entries);

    public override int GetHashCode() => HashCode.Combine(CmdId, Entries.Count);

    // The entries hold addresses and names (E02-REQ-10).
    public override string ToString() => $"SetAppRegistry {{ CmdId = {CmdId}, Entries = {Entries.Count} }}";
}

/// <summary>
/// A new learned layer of the input map (AD-25, AD-28): the InputHub replaces its map between two events. The start map goes in the constructor of the
/// map, so no command comes at the start. <see cref="Learned"/> stays in the process: no message, log or <c>ToString()</c> has a code (E04-REQ-09).
/// Fire-and-forget.
/// </summary>
public sealed record SetInputMap(long CmdId) : Command(CmdId)
{
    [JsonIgnore]
    public IReadOnlyList<LearnedButton> Learned { get; init; } = [];

    public bool Equals(SetInputMap? other) => other is not null && CmdId == other.CmdId && Learned.SequenceEqual(other.Learned);

    public override int GetHashCode() => HashCode.Combine(CmdId, Learned.Count);

    public override string ToString() => $"SetInputMap {{ CmdId = {CmdId}, Learned = {Learned.Count} }}";
}

/// <summary>
/// Komenda startu aplikacji do hosta jej <see cref="AppType"/> (AD-4, AD-11). Niesie wyłącznie <see cref="AppId"/>,
/// bo to jedyny identyfikator aplikacji w systemie, a host zna swoje aplikacje.
/// </summary>
public sealed record StartApp(long CmdId, string AppId) : Command(CmdId);

/// <summary>
/// Komenda zamknięcia aplikacji do hosta jej <see cref="AppType"/> (AD-4, AD-11). Niesie wyłącznie
/// <see cref="AppId"/>, bo host zna swoje aplikacje i wie, jak zakończyć proces.
/// <see cref="Disconnect"/> is true when another Moonlight client takes the place of this one (AD-30): the Moonlight host then only closes the client and
/// sends no <c>quit</c>, also for an entry with <c>host</c> and <c>app</c>. The other hosts do not read it. JSON writes it only when it is true.
/// </summary>
public sealed record StopApp(
    long CmdId,
    string AppId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Disconnect = false) : Command(CmdId);

/// <summary>
/// End the game that runs on a computer (AD-30): the host of the session entry <see cref="AppId"/> runs <c>quit</c> with <see cref="Host"/>, the argument of
/// <c>stream</c>. It answers exactly one <see cref="GameQuitEnded"/>, never <see cref="CommandCompleted"/>. No stop of a session sends it.
/// </summary>
public sealed record QuitGame(long CmdId, string AppId, string Host) : Command(CmdId);

/// <summary>
/// The <c>quit</c> of <see cref="QuitGame"/> ended. <see cref="ExitCode"/> is <c>null</c> when it did not start, failed or ran out of its deadline.
/// </summary>
public sealed record GameQuitEnded(long CmdId, int? ExitCode) : Event;

/// <summary>A window of a <c>quit</c> process is visible (DW-307). The host reports it once for each window; only the Orchestrator moves windows.</summary>
public sealed record QuitWindowShown(long Hwnd) : Event;

/// <summary>
/// Komenda sondowania hosta po restarcie (AD-4, AD-10): host podpina żywe okno aplikacji i raportuje
/// <see cref="AppWindowAttached"/>, albo milczy. Cisza jest poprawną odpowiedzią — brak żywej aplikacji
/// nie jest porażką komendy, więc sonda nie ma korelacji <see cref="CommandCompleted"/>/<see cref="CommandFailed"/>.
/// Niesie wyłącznie <see cref="AppId"/>, bo host zna swoje aplikacje.
/// The one exception is the probe of the game session (AD-30): the host knows no catalog, so <see cref="Games"/> holds the games that it can adopt.
/// They stay in the process: they hold titles, and no contract carries them.
/// </summary>
public sealed record ProbeExisting(long CmdId, string AppId) : Command(CmdId)
{
    [JsonIgnore]
    public IReadOnlyList<ProbeGame> Games { get; init; } = [];

    public bool Equals(ProbeExisting? other) => other is not null && CmdId == other.CmdId && AppId == other.AppId && Games.SequenceEqual(other.Games);

    public override int GetHashCode() => HashCode.Combine(CmdId, AppId, Games.Count);

    public override string ToString() => $"ProbeExisting {{ CmdId = {CmdId}, AppId = {AppId}, Games = {Games.Count} }}";
}

/// <summary>One game of the catalog for the adoption of a client of before a restart (AD-30): the uuid of the computer and the title of the game.</summary>
public sealed record ProbeGame(string HostId, int GameId, string Uuid, string Title)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ProbeGame {{ HostId = {HostId}, GameId = {GameId} }}";
}

/// <summary>
/// Komenda odświeżenia sesji CDP przeglądarki aplikacji (AD-4, AD-10): host web odtwarza połączenie
/// i <c>addBinding</c>, a wynik nie jest korelowany. Cisza jest poprawną odpowiedzią — świeża sesja nie
/// wysyła <see cref="CommandCompleted"/>, a awarię raportuje <see cref="CdpLost"/>. Niesie wyłącznie
/// <see cref="AppId"/>, bo host zna swoje aplikacje.
/// </summary>
public sealed record RenewSession(long CmdId, string AppId) : Command(CmdId);

/// <summary>
/// Komenda dostarczenia strzałki albo OK do strony aplikacji <c>web</c> na pierwszym planie (AD-7, AD-8), fire-and-forget:
/// bez <see cref="CommandCompleted"/> i <see cref="CommandFailed"/>, bez bufora i bez ponawiania. Wynik zostaje w logu hosta.
/// <see cref="AdoptionPending"/> is true when the app was adopted and no <see cref="PageSessionReady"/> has come since: the page may
/// not answer yet, so a delivery that finds no page is expected there and the host logs it as <c>info</c> with
/// <c>reason: adoptionPending</c> (<see cref="PageDropReasons.AdoptionPending"/>, AD-14); the host never reads the tile state itself (AD-10).
/// Every sender sets the field explicitly, and the contract (AD-16) requires it.
/// <see cref="Repeat"/> is true only for an arrow key in the <see cref="ActionPhase.Repeat"/> phase (AD-7, "phase <c>repeat</c>"); a first press
/// and OK carry false. The page driver reads it only where a screen rule tells the phases apart (W11). The field has no default value.
/// </summary>
public sealed record SendPageAction(long CmdId, string AppId, PageActionKey Key, [property: JsonRequired] bool Repeat, [property: JsonRequired] bool AdoptionPending) : Command(CmdId);

/// <summary>
/// Komenda dostarczenia Back do strony aplikacji <c>web</c> na pierwszym planie (AD-7, AD-8), fire-and-forget jak
/// <see cref="SendPageAction"/>: wynik dostarczenia zostaje w logu hosta, a o wyjściu decyduje <see cref="PageBackAnswered"/>
/// z tym samym <see cref="Command.CmdId"/> albo termin w Orchestratorze.
/// <see cref="AdoptionPending"/> means the same as in <see cref="SendPageAction"/>: a delivery that finds no page is logged as <c>info</c>
/// with <c>reason: adoptionPending</c> (DW-189); the Orchestrator's deadline is unchanged. Every sender sets the field explicitly, and the
/// contract (AD-16) requires it.
/// </summary>
public sealed record SendPageBack(long CmdId, string AppId, [property: JsonRequired] bool AdoptionPending) : Command(CmdId);

/// <summary>
/// Back on an own website tile in the foreground (AD-31): the host moves one entry back in the history of the browser,
/// without a script on the page. Fire-and-forget like <see cref="SendPageBack"/>: the host answers with
/// <see cref="PageBackAnswered"/> with the same <see cref="Command.CmdId"/>, and <c>handled: false</c> means the first page.
/// With no answer the deadline of the Orchestrator decides.
/// </summary>
public sealed record NavigateBack(long CmdId, string AppId) : Command(CmdId);

/// <summary>
/// Komenda zatrzymania odtwarzania na stronie aplikacji <c>web</c>, którą użytkownik opuszcza (AD-5, AD-7), fire-and-forget jak
/// <see cref="SendPageBack"/>: wynik wraca jako <see cref="PagePauseAnswered"/> albo <see cref="PagePauseDropped"/> z tym samym
/// <see cref="Command.CmdId"/>, a ich brak rozstrzyga termin w Orchestratorze.
/// <see cref="AdoptionPending"/> means the same as in <see cref="SendPageAction"/>: a delivery that finds no page is logged as <c>info</c>
/// with <c>reason: adoptionPending</c>, also in <see cref="PagePauseDropped"/> (DW-189). Every sender sets the field explicitly, and the
/// contract (AD-16) requires it.
/// </summary>
public sealed record SendPagePause(long CmdId, string AppId, [property: JsonRequired] bool AdoptionPending) : Command(CmdId);

/// <summary>
/// Komenda przejścia strony aplikacji <c>web</c> na bezpieczną stronę przed zamknięciem (AD-7, AD-14), fire-and-forget jak
/// <see cref="SendPagePause"/>: wynik wraca jako <see cref="PageCloseReady"/> albo <see cref="PagePrepareCloseDropped"/> z tym samym
/// <see cref="Command.CmdId"/>, a ich brak rozstrzyga termin w Orchestratorze.
/// <see cref="AppFailed"/> is true when the close started in <c>Failed</c>: the page session may already be gone, so a failed
/// delivery is expected there and the host logs it as <c>info</c> (AD-14); the host never reads the tile state itself (AD-10).
/// <see cref="AdoptionPending"/> is true when the close started while the adoption still waited for the page (no
/// <see cref="PageSessionReady"/> since the adoption, and not <c>Failed</c>): a delivery that finds no page is logged as <c>info</c>
/// with <c>reason: adoptionPending</c> (<see cref="PageDropReasons.AdoptionPending"/>), also in <see cref="PagePrepareCloseDropped"/>.
/// <see cref="AppFailed"/> wins, so both are never true. Every sender sets both fields explicitly, and the contract (AD-16) requires them.
/// </summary>
public sealed record SendPagePrepareClose(
    long CmdId,
    string AppId,
    [property: JsonRequired] bool AppFailed,
    [property: JsonRequired] bool AdoptionPending) : Command(CmdId);

/// <summary>
/// Command to deliver <c>osk{active}</c> to the page of a <c>web</c> app (AD-7, AD-9): the Orchestrator sends it with every <see cref="ShowOsk"/>
/// (<see cref="Active"/> true) and every <see cref="HideOsk"/> (false) whose target is that app, so the page marks the field <c>input-active</c> and
/// drops its ring, or restores both (ticket 8.4, DW-112). Fire-and-forget like <see cref="SendPageAction"/>: no <see cref="CommandCompleted"/> and
/// no <see cref="CommandFailed"/>, no buffer and no retry; the result stays in the host log. It carries no text (AD-9).
/// <see cref="AdoptionPending"/> means the same as in <see cref="SendPageAction"/>: a delivery that finds no page is logged as <c>info</c> with
/// <c>reason: adoptionPending</c> (AD-14), otherwise as <c>warn</c>. Every sender sets the field explicitly, and the contract (AD-16) requires it.
/// </summary>
public sealed record SendPageOsk(long CmdId, string AppId, [property: JsonRequired] bool Active, [property: JsonRequired] bool AdoptionPending) : Command(CmdId);

/// <summary>Reasons of an undelivered page command that the host and the Orchestrator loop share (AD-14).</summary>
public static class PageDropReasons
{
    /// <summary>
    /// The page was not reached while the adoption waited for it (<see cref="SendPageAction.AdoptionPending"/>,
    /// <see cref="SendPagePrepareClose.AdoptionPending"/>, <see cref="SendPagePause.AdoptionPending"/>,
    /// <see cref="SendPageBack.AdoptionPending"/>, <see cref="SendPageOsk.AdoptionPending"/>): it stands for <c>noSession</c>, <c>noChannel</c>, <c>noRuntime</c>
    /// and <c>sendFailed</c>, and its entries are <c>info</c>.
    /// </summary>
    public const string AdoptionPending = "adoptionPending";
}

/// <summary>
/// Baza komend WindowManagera, jedynego kodu zmieniającego widoczność, Z-order i foreground okien (AD-15).
/// </summary>
public abstract record WindowCommand(long CmdId) : Command(CmdId);

/// <summary>WindowManager przenosi okno aplikacji na pierwszy plan.</summary>
public sealed record ActivateWindow(long CmdId, long Hwnd) : WindowCommand(CmdId);

/// <summary>WindowManager minimalizuje okno aplikacji; dla przeglądarki nigdy <c>SW_HIDE</c> (AD-5).</summary>
public sealed record MinimizeWindow(long CmdId, long Hwnd) : WindowCommand(CmdId);

/// <summary>WindowManager pokazuje ekran główny nad aplikacjami.</summary>
public sealed record ShowShell(long CmdId) : WindowCommand(CmdId);

/// <summary>WindowManager raportuje bieżące okno na wierzchu: jedno <see cref="ForegroundChanged"/>, potem <see cref="CommandCompleted"/>.</summary>
public sealed record ReportForeground(long CmdId) : WindowCommand(CmdId);

/// <summary>
/// Baza komend AudioRoutera, jedynego kodu wyciszającego sesje audio aplikacji (AD-15). Działa wyłącznie na
/// <c>rootPid</c> z komendy: drzewo procesów aplikacji ustala AudioRouter po łańcuchu PID.
/// </summary>
public abstract record AudioCommand(long CmdId) : Command(CmdId);

/// <summary>AudioRouter wycisza wszystkie sesje audio drzewa procesów od <see cref="RootPid"/>, także nowe.</summary>
public sealed record MuteProcessTree(long CmdId, int RootPid) : AudioCommand(CmdId);

/// <summary>AudioRouter odcisza sesje audio drzewa procesów od <see cref="RootPid"/>, także nowe.</summary>
public sealed record UnmuteProcessTree(long CmdId, int RootPid) : AudioCommand(CmdId);

/// <summary>
/// AudioRouter zapomina regułę drzewa <see cref="RootPid"/> i odcisza to, co wyciszył. Orchestrator wysyła ją dopiero
/// po potwierdzonym końcu procesu, żeby nowy proces z tym samym PID nie odziedziczył wyciszenia (AD-5, AD-15).
/// </summary>
public sealed record ForgetProcessTree(long CmdId, int RootPid) : AudioCommand(CmdId);

/// <summary>
/// The AudioRouter, once per process, clears what an earlier instance muted and left in the journal <c>audio-muted.json</c> after a crash (AD-5): a live process outside
/// the trees with a rule gets its sessions unmuted, a process under a rule stays, a dead one gives one log entry and no repair. The Orchestrator sends it after the end
/// of the adoption window at start (AD-14), because only then is it known which trees have a rule.
/// </summary>
public sealed record ClearStaleAudioMutes(long CmdId) : AudioCommand(CmdId);

/// <summary>
/// Baza komend schedulera timerów: Orchestrator planuje i anuluje terminy, a scheduler w Core
/// publikuje <see cref="TimerElapsed"/> z powrotem do kolejki. <c>cmdId</c> nie ma korelacji —
/// timer nie jest zadanym efektem, tylko terminem, więc scheduler nie odpowiada <see cref="CommandCompleted"/>.
/// </summary>
public abstract record TimerCommand(long CmdId) : Command(CmdId);

/// <summary>
/// Jednorazowy timer na <see cref="Due"/>. <see cref="Owner"/> to aplikacja, do której należy termin
/// (korelacja timeoutów <c>Starting</c> i <c>Stopping</c> żyje w Orchestratorze); duplikat <see cref="TimerId"/> zastępuje poprzedni timer.
/// </summary>
public sealed record ScheduleTimer(long CmdId, long TimerId, string Owner, DateTimeOffset Due) : TimerCommand(CmdId);

/// <summary>Anuluje timer <see cref="TimerId"/>; nieznany identyfikator jest no-opem.</summary>
public sealed record CancelTimer(long CmdId, long TimerId) : TimerCommand(CmdId);

/// <summary>
/// Update commands (AD-17, ticket 11.11): the executor in App (the supervised child) leaves the request for the supervisor and
/// ends the process with <c>ExitCode.ApplyVersion</c>. The Orchestrator sends it, so every change of what runs goes through it (AD-3).
/// </summary>
public abstract record UpdateCommand(long CmdId) : Command(CmdId);

/// <summary>
/// Switch the installation to the version folder at <see cref="Path"/>: the executor checks it against the install root,
/// writes the request and exits the child with <c>ExitCode.ApplyVersion</c>; the supervisor then does the handoff. A target the
/// executor rejects answers <see cref="CommandFailed"/> with <see cref="ErrorCode.UpdateApplyRejected"/> and the child keeps running.
/// </summary>
public sealed record ApplyUpdate(long CmdId, string Path) : UpdateCommand(CmdId);

/// <summary>
/// The Updater asks the public <c>releases/latest</c> of the repo from <c>settings.json</c> (no token) and compares the version with its own (AD-17, ticket 11.13).
/// Fire-and-forget: the answer is <see cref="UpdateAvailable"/> or nothing, and a network error goes to the log only. The Orchestrator sends it at start and once a day.
/// </summary>
public sealed record CheckForUpdate(long CmdId) : UpdateCommand(CmdId);

/// <summary>
/// The Updater downloads the zip and its <c>.sha256</c> of <see cref="Version"/> to the staging folder, checks the sum and unpacks the package to the version folder
/// next to the running one (AD-17, ticket 11.13). The answer is <see cref="UpdateStaged"/>, or <see cref="CommandFailed"/> with <see cref="ErrorCode.UpdateDownloadFailed"/>
/// or <see cref="ErrorCode.UpdateChecksumMismatch"/>. A wrong sum leaves no version folder.
/// </summary>
public sealed record DownloadUpdate(long CmdId, string Version) : UpdateCommand(CmdId);

/// <summary>
/// <c>PreferencesStore</c> writes one change to <c>config\preferences.json</c> (AD-24). It answers <see cref="PreferencesChanged"/> or <see cref="CommandFailed"/> with
/// <see cref="ErrorCode.PreferencesWriteFailed"/>. <see cref="Initial"/> holds the start values that are not on disk yet (DW-590): the same write adds them before the change.
/// </summary>
public sealed record ApplyPreferenceChange(long CmdId, PreferenceChange Change, Preferences? Initial = null) : Command(CmdId);

/// <summary>
/// The repair of <c>config\</c> after <c>restore</c> or <c>startOver</c> on the config error screen (AD-24), with the steps of the plan that gave
/// the button. It answers <see cref="CommandCompleted"/> or <see cref="CommandFailed"/> with <see cref="ErrorCode.ConfigRepairFailed"/>.
/// </summary>
public sealed record RepairConfig(long CmdId, ConfigRecoveryAction Action) : Command(CmdId);

/// <summary>End the process with <c>ExitCode.RestartRequested</c>, so the supervisor starts it again at once (AD-24). Fire-and-forget.</summary>
public sealed record RequestRestart(long CmdId) : Command(CmdId);
