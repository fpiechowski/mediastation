using System.Collections.Generic;
using System.Text.Json.Serialization;
using MediaStation.Core.Config;

namespace MediaStation.Core.Contracts;

/// <summary>
/// Wszystko, co trafia do jednej kolejki Orchestratora (AD-2, AD-3): Intent z UI, Event od wykonawców i Action z InputHub.
/// </summary>
public interface IOrchestratorMessage;

/// <summary>
/// Baza intencji z Shell UI do Orchestratora. Konkretne Intents dopisują epiki 2–4.
/// </summary>
public abstract record Intent : IOrchestratorMessage;

/// <summary>
/// Baza komend z Orchestratora do wykonawców (AD-4). Każda komenda ma <see cref="CmdId"/>,
/// a wykonawca odpowiada <see cref="CommandCompleted"/> albo <see cref="CommandFailed"/>.
/// Wyjątkami są <see cref="ProbeExisting"/>, <see cref="RenewSession"/>, <see cref="SendPageAction"/>, <see cref="SendPageBack"/>, <see cref="SendPagePause"/>, <see cref="SendPagePrepareClose"/>, <see cref="SendPageOsk"/>,
/// <see cref="CheckForUpdate"/> (fire-and-forget: the answer is <see cref="UpdateAvailable"/> or nothing, AD-17), <see cref="RequestRestart"/> (it ends the process, AD-24)
/// and the keyboard commands <see cref="ShowOsk"/>, <see cref="HideOsk"/> and <see cref="SendOskAction"/> (AD-9, fire-and-forget, no Event from the executor):
/// wszystkie są fire-and-forget, a cisza hosta jest poprawną odpowiedzią (sonda bez żywej aplikacji, odświeżenie sesji bez wyniku,
/// akcja strony z wynikiem tylko w logu, Back, pauza i przygotowanie zamknięcia z odpowiedzią strony jako osobnym <see cref="PageBackAnswered"/>, <see cref="PagePauseAnswered"/> i <see cref="PageCloseReady"/>).
/// </summary>
/// <param name="CmdId">Identyfikator komendy nadawany przez Orchestrator; zawsze pierwsze pole payloadu.</param>
public abstract record Command([property: JsonPropertyOrder(-1)] long CmdId);

/// <summary>
/// Baza zdarzeń: fakty raportowane przez wykonawców do Orchestratora (AD-4), nazwy w czasie przeszłym.
/// </summary>
public abstract record Event : IOrchestratorMessage;

/// <summary>
/// Pętla Orchestratora wystartowała; pierwszy komunikat kolejki i jedyne źródło pierwszego snapshotu.
/// </summary>
public sealed record OrchestratorStarted : Event;

/// <summary>
/// Wybór kafelka w Shellu (AD-16): Orchestrator uruchamia aplikację <see cref="AppId"/> ze stanu
/// <c>NotRunning</c> albo przywraca ją z <c>Background</c> (<c>ActivateWindow</c> i routing wejścia);
/// pozostałe stany są ignorowane.
/// </summary>
public sealed record LaunchApp(string AppId) : Intent;

/// <summary>
/// The user asked to install the update that <c>update.available</c> offers (AD-17, ticket 11.13; the button on the home screen is ticket 11.14).
/// In <c>idle</c> and <c>failed</c> with an offer, the Orchestrator sends <see cref="DownloadUpdate"/> and the snapshot goes to <c>downloading</c>; in any other state the Intent is ignored.
/// </summary>
public sealed record InstallUpdate : Intent;

/// <summary>
/// The choice on the config error screen (AD-24, E04-REQ-13). The Orchestrator accepts the action that the screen shows, once, and not while the
/// version is on probation; in any other state the Intent is ignored.
/// </summary>
public sealed record ConfigRecovery(ConfigRecoveryAction Action) : Intent;

/// <summary>
/// Teach one function of the remote (AD-28, E04-REQ-01): the Orchestrator accepts it in the <c>shell</c> mode, outside the config error screen and while
/// no learning runs. The step is shown with the <c>learning</c> message.
/// </summary>
public sealed record StartLearning(ActionKind Function) : Intent;

/// <summary>"Zostaw" or "Cofnij" on the trial screen (E04-REQ-04); only for the trial of <see cref="LearnId"/>, once.</summary>
public sealed record DecideLearning(long LearnId, bool Keep) : Intent;

/// <summary>The source of a button that the learning sees.</summary>
public enum ButtonSource
{
    Key,
    Hid,
}

/// <summary>A button released, or a Back held long (600 ms).</summary>
public enum ButtonPress
{
    Short,
    Long,
}

/// <summary>
/// One button in a step of the learning (AD-28): the InputHub sends it instead of an Action. <see cref="KnownFunction"/> is the function that the map gives
/// it on this device, and <see cref="System"/> says that Windows or a text field needs it; the event then has no code. A hold of B on a pad has no source.
/// <see cref="Code"/> stays in the process (E04-REQ-09).
/// </summary>
public sealed record RawButtonObserved(long LearnId, ButtonSource? Source, ActionKind? KnownFunction, ButtonPress Press, bool System) : Event
{
    [JsonIgnore]
    public int? Code { get; init; }

    public override string ToString() =>
        $"RawButtonObserved {{ LearnId = {LearnId}, Source = {Source}, KnownFunction = {KnownFunction}, Press = {Press}, System = {System} }}";
}

/// <summary>
/// The user changed one value on a settings screen (AD-26). The Orchestrator answers with one <see cref="SettingResult"/> of the same
/// <see cref="ChangeId"/>, at once or after the close and the write. A request that a later one for the same tile replaces or cancels before the answer
/// gets none. The values that the Shell shows come only from <see cref="ShellSettings"/>.
/// </summary>
public sealed record ChangeSetting(string ChangeId, SettingChange Change) : Intent;

/// <summary>
/// Zamknięcie aplikacji z kafelka (AD-16): działa w <c>Background</c> i <c>Failed</c>, gdzie Orchestrator
/// przechodzi w <c>Stopping</c> i wysyła <c>StopApp</c>, a dla <c>web</c> dopiero po wyniku <see cref="SendPagePrepareClose"/> (AD-14).
/// </summary>
public sealed record CloseApp(string AppId) : Intent;

/// <summary>
/// Restart aplikacji z kafelka (AD-16): działa w <c>Background</c> i <c>Failed</c>; po potwierdzonym stopie
/// Orchestrator startuje aplikację ponownie (<c>StartApp</c>).
/// </summary>
public sealed record RestartApp(string AppId) : Intent;

/// <summary>
/// Komputer wrócił z uśpienia; adapter power raportuje fakt, a Orchestrator przechodzi na ekran główny
/// z nowym <c>seq</c> fokusu. Aplikacja z <c>Foreground</c> schodzi w <c>Background</c> batchem
/// <c>MinimizeWindow</c> → <c>ShowShell</c> → routing <c>shell</c>, a każda aplikacja webowa w
/// <c>Foreground</c> albo <c>Background</c> dostaje <see cref="RenewSession"/>. <see cref="Source"/>
/// niesie nazwę sygnału Windows 1:1 do logu i JSON-a.
/// </summary>
public sealed record SystemResumed(string Source) : Event;

/// <summary>
/// Someone asked the running app to switch to another installed version (<c>MediaStation.exe --apply-version &lt;path&gt;</c>, ticket 11.11;
/// the Updater sends the same kind of request later). The Orchestrator answers with one <see cref="ApplyUpdate"/>
/// in every state; it changes neither the state nor the snapshot.
/// </summary>
public sealed record ApplyVersionRequested(string Path) : Event;

/// <summary>
/// The Updater found a release newer than the running version that is not on the list of rejected versions (AD-17, ticket 11.13). The only answer to
/// <see cref="CheckForUpdate"/>: a check that finds nothing, or fails, sends no Event (the reason goes to the log only). <see cref="Version"/> is a version folder name.
/// </summary>
public sealed record UpdateAvailable(string Version) : Event;

/// <summary>
/// The Updater downloaded the package of <see cref="Version"/>, checked its sha256 and unpacked it to the version folder at <see cref="Path"/> (AD-17, ticket 11.13).
/// The result of <see cref="DownloadUpdate"/>; a failure answers <see cref="CommandFailed"/> with <see cref="ErrorCode.UpdateDownloadFailed"/> or <see cref="ErrorCode.UpdateChecksumMismatch"/>.
/// </summary>
public sealed record UpdateStaged(string Version, string Path) : Event;

/// <summary>
/// Host podpiął okno aplikacji. Przy starcie (<c>Starting</c>) Orchestrator przechodzi w <c>Foreground</c>
/// i wysyła <c>ActivateWindow</c> oraz routing wejścia dla typu aplikacji. Bez wcześniejszego <c>StartApp</c>
/// (<c>NotRunning</c>) okno jest adoptowane: Orchestrator zapamiętuje <see cref="Hwnd"/>, przechodzi w
/// <c>Background</c> i wysyła <c>MinimizeWindow</c>, a <c>ShowShell</c> — tylko gdy żadna inna aplikacja nie jest
/// aktywna — trzyma shell na wierzchu (AD-10, AD-15).
/// </summary>
/// <param name="Hwnd">Uchwyt okna; <c>long</c>, bo <c>IntPtr</c> nie jest kontraktem JSON, a HWND nie mieści się w <c>int</c>.</param>
/// <param name="RootPid">PID korzenia drzewa procesów aplikacji; WindowManager i AudioRouter dostają go w dalszych komendach.</param>
/// <param name="Adopted">
/// <c>true</c> when the process was not started by this instance (a probe found it alive, a repeated fact of an adopted session, a client taken over);
/// <c>false</c> after a start by this instance. The same value as <c>adopted</c> in the host's <c>appWindowAttached</c> entry. For a <c>web</c> app the
/// Orchestrator raises the adoption window (<c>AdoptionPending</c>, AD-14) on the first applied fact with <c>true</c>. Required by the contract (AD-16).
/// </param>
/// <param name="Elevated">
/// Whether the process that owns the window runs as administrator (AD-26, UX-22): <c>true</c> also when Windows refuses the read, <c>null</c> when the
/// read failed in another way or the host does not read it. Only NativeAppHost reads it; within one run its value goes only from <c>false</c> to <c>true</c>.
/// </param>
/// <param name="OtherHwnds">
/// The other windows of the app besides <see cref="Hwnd"/> (AD-31, the windows that a website tile opens), or <c>null</c> when there are none. Only BrowserHost
/// sends it, for a website tile; Home minimizes all of them. <c>null</c> rather than an empty list, because the record compares the list by reference.
/// </param>
public sealed record AppWindowAttached(string AppId, long Hwnd, int RootPid, [property: JsonRequired] bool Adopted, bool? Elevated = null, IReadOnlyList<long>? OtherHwnds = null, AttachedGame? Game = null) : Event;

/// <summary>The game of a client that the Moonlight host adopted for the game session (AD-30), from the games of <see cref="ProbeExisting"/>.</summary>
public sealed record AttachedGame(string HostId, int GameId);

/// <summary>
/// Proces aplikacji zakończył się (AD-4): host raportuje fakt, który zamyka <c>Stopping</c> (AD-10) bez czekania
/// na <see cref="CommandCompleted"/>. W <c>Starting</c>, <c>Foreground</c> i <c>Background</c> Orchestrator przechodzi
/// wtedy w <c>Failed</c>; w <c>NotRunning</c>, <c>Failed</c> i <c>Stopping</c> bez korelacji stopu fakt jest ignorowany.
/// Wyjątek (AD-10, EXPERIENCE): aplikacja <c>moonlight</c> w trybie aplikacji (wpis bez <c>host</c> i <c>app</c>) z kodem wyjścia 0 w
/// <c>Foreground</c> albo <c>Background</c> kończy się czysto: kafelek wraca do <c>NotRunning</c>, a nie <c>Failed</c>.
/// </summary>
/// <param name="AppId"><c>appId</c> aplikacji, której proces się zakończył.</param>
/// <param name="ExitCode">
/// Kod wyjścia procesu korzenia, jaki host odczytał; <c>null</c>, gdy host go nie podaje (tryb strumieniowy, aplikacje <c>native</c> i <c>web</c>, stop z Orchestratora)
/// albo nie mógł go odczytać. Dziś podaje go tylko host Moonlight w trybie aplikacji. Pole opcjonalne w kontrakcie (AD-16).
/// </param>
public sealed record ProcessExited(string AppId, int? ExitCode = null) : Event;

/// <summary>
/// Host stracił działający most CDP ze stroną aplikacji albo go nie dostał (AD-10). BrowserHost raportuje fakt
/// w trzech przypadkach: reconnect nie wrócił w <c>cdpReconnectTimeout</c>; po reloadzie albo nawigacji na
/// <c>startUrl</c> (po udanym reconnecie albo po adopcji) strona nie wysłała <c>hello</c> w <c>cdpReconnectTimeout</c>
/// liczonym od wysłania tej komendy; adopcja nie dostała CDP, choć korzeń przeglądarki żyje (DW-71). W <c>Starting</c>, <c>Foreground</c> i <c>Background</c> Orchestrator przechodzi
/// wtedy w <c>Failed</c>; poza żywym cyklem fakt jest ignorowany.
/// </summary>
public sealed record CdpLost(string AppId) : Event;

/// <summary>
/// Strona aplikacji wysłała kopertę z innym major <c>v</c> niż <see cref="PageProtocol.Version"/> (AD-7, DW-54):
/// BrowserHost raportuje fakt najwyżej raz na sesję. Orchestrator obsługuje go jak <see cref="CdpLost"/>:
/// <c>Starting</c>, <c>Foreground</c> i <c>Background</c> przechodzą w <c>Failed</c> przy żywym procesie, a poza żywym
/// cyklem fakt jest ignorowany. Osobny fakt, żeby log mówił, dlaczego kafelek padł.
/// </summary>
/// <param name="Version">Odrzucony <c>v</c> z koperty strony.</param>
public sealed record PageVersionRejected(string AppId, int Version) : Event;

/// <summary>
/// Strona odpowiedziała <c>backResult</c> na <see cref="SendPageBack"/> o tym <see cref="CmdId"/> (AD-4, AD-7). Decyzję podejmuje
/// Orchestrator: odpowiedź na inne niż czekające Back, także spóźniona, niczego nie zmienia.
/// </summary>
/// <param name="CmdId">Korelacja z <see cref="SendPageBack"/>.</param>
/// <param name="Handled"><c>false</c> tylko na ekranie <c>root</c>: wyjście na ekran główny.</param>
public sealed record PageBackAnswered(string AppId, long CmdId, bool Handled) : Event;

/// <summary>
/// Strona odpowiedziała <c>pauseResult</c> na <see cref="SendPagePause"/> o tym <see cref="CmdId"/> (AD-4, AD-7). Tylko odpowiedź na czekające
/// opuszczenie daje jego resztę; każda inna, także spóźniona, niczego nie zmienia.
/// </summary>
/// <param name="CmdId">Korelacja z <see cref="SendPagePause"/>.</param>
/// <param name="Paused"><c>false</c>: odtwarzacz nie zatrzymał się mimo <c>pause()</c>.</param>
/// <param name="Position">Sekundy, skończone i ≥ 0, albo <c>null</c>, gdy nie ma <c>&lt;video&gt;</c>.</param>
public sealed record PagePauseAnswered(string AppId, long CmdId, bool Paused, double? Position) : Event;

/// <summary>
/// <see cref="SendPagePause"/> nie dotarł do strony albo strona go nie obsłużyła (AD-4, AD-14): host raportuje każdy wynik inny niż
/// <c>handled</c>, bo odpowiedź już nie przyjdzie, więc reszta opuszczenia nie musi czekać na termin.
/// </summary>
/// <param name="CmdId">Korelacja z <see cref="SendPagePause"/>.</param>
/// <param name="Reason">Wynik dostarczenia, np. <c>noChannel</c> albo <c>sendFailed</c>; nigdy treść strony ani błąd CDP.</param>
public sealed record PagePauseDropped(string AppId, long CmdId, string Reason) : Event;

/// <summary>
/// Strona odpowiedziała <c>closeReady</c> na <see cref="SendPagePrepareClose"/> o tym <see cref="CmdId"/> (AD-4, AD-7), zwykle już z nowego dokumentu. Tylko odpowiedź na
/// czekające zamknięcie wypuszcza <see cref="StopApp"/>; każda inna, także spóźniona, niczego nie zmienia.
/// </summary>
/// <param name="CmdId">Korelacja z <see cref="SendPagePrepareClose"/>.</param>
public sealed record PageCloseReady(string AppId, long CmdId) : Event;

/// <summary>
/// <see cref="SendPagePrepareClose"/> nie dotarł do strony albo strona go nie obsłużyła (AD-4, AD-14): host raportuje każdy wynik inny niż <c>handled</c>,
/// bo odpowiedź już nie przyjdzie, więc <see cref="StopApp"/> nie musi czekać na termin.
/// </summary>
/// <param name="CmdId">Korelacja z <see cref="SendPagePrepareClose"/>.</param>
/// <param name="Reason">Wynik dostarczenia, np. <c>noSession</c> albo <c>sendFailed</c>; nigdy treść strony ani błąd CDP.</param>
public sealed record PagePrepareCloseDropped(string AppId, long CmdId, string Reason) : Event;

/// <summary>
/// Sesja strony jest gotowa na komunikaty (AD-10, AD-14): host raportuje ją po reconnekcie do tego samego dokumentu, po każdym przyjętym <c>hello</c>,
/// także ze zwykłej nawigacji, i po udanej adopcji CDP. Koperta z innym major <c>v</c> jej nie daje. Aplikacja w <c>Background</c> dostaje wtedy <see cref="SendPagePause"/>, a inne stany nic.
/// </summary>
public sealed record PageSessionReady(string AppId) : Event;

/// <summary>
/// Host przyjął <c>hello</c> strony (AD-7), tuż przed <see cref="PageSessionReady"/>. W odróżnieniu od niego nie przychodzi po reconnekcie do tego samego
/// dokumentu ani po adopcji, więc dowodzi samego <c>hello</c> i niesie jego dane. Czyta go tryb <c>--smoke</c> (AD-13); Orchestrator go ignoruje.
/// </summary>
public sealed record PageHelloAccepted(string AppId, PageHello Hello) : Event;

/// <summary>
/// Strona zgłosiła fakt <c>playback</c> (AD-7), także ze starego dokumentu i z <see cref="PagePlayback.Duration"/> równym 0. Orchestrator
/// bierze z niego tytuł na kafelek (R14), a stan aplikacji się nie zmienia. <c>RatingPolicy</c> dopisuje epic-do-oceny (AD-12).
/// </summary>
public sealed record PagePlaybackReported(string AppId, PagePlayback Playback) : Event;

/// <summary>
/// Strona zgłosiła fakt <c>textFocus</c> (AD-7, AD-9), bez treści pola. Orchestrator pamięta go tylko dla aplikacji w <c>Foreground</c>, a reszta jest ignorowana;
/// stan aplikacji, snapshot i komendy się nie zmieniają. Pamięć czyta epic-osk.
/// </summary>
public sealed record PageTextFocusReported(string AppId, bool Active) : Event;

/// <summary>
/// Strona zgłosiła fakt <c>screen</c> (AD-7) [story 7.23], także ze starego dokumentu. Czyta go tryb <c>--smoke</c> (AD-13), który nawiguje po ekranach;
/// Orchestrator go ignoruje, więc stan aplikacji, snapshot i komendy się nie zmieniają.
/// </summary>
public sealed record PageScreenReported(string AppId, PageScreen Screen) : Event;

/// <summary>
/// Strona zgłosiła fakt <c>media</c> (AD-7) [story 7.23]: wysokość obrazu i system kluczy, także ze starego dokumentu. Czyta go tryb <c>--smoke</c> (AD-13);
/// Orchestrator go ignoruje, więc stan aplikacji, snapshot i komendy się nie zmieniają.
/// </summary>
public sealed record PageMediaReported(string AppId, PageMedia Media) : Event;

/// <summary>
/// The host compared the browser version read before the start with the one read when CDP attached (<c>Browser.getVersion</c>, AD-13) [ticket 11.8]. It comes once per
/// start, before the <see cref="CommandCompleted"/> of the start command. The <c>--smoke</c> mode reads it and fails the run on a <see cref="Mismatch"/>; the Orchestrator
/// ignores it, so the app state, the snapshot and the commands do not change.
/// </summary>
/// <param name="AppId">The browser app.</param>
/// <param name="Expected">The version read before the start, or <c>null</c> when it is not known.</param>
/// <param name="Actual">The version from <c>Browser.getVersion</c>, or <c>null</c> when the reply has none.</param>
/// <param name="Mismatch"><c>true</c> when both versions are known and differ (the host compares: <c>BrowserVersion.Changed</c>); an unknown version is no difference.</param>
public sealed record BrowserVersionConfirmed(string AppId, string? Expected, string? Actual, bool Mismatch) : Event;

/// <summary>
/// The page answered a delivered <see cref="SendPageAction"/> (<c>actionResult</c>, AD-7) [ticket 11.8]. <see cref="CmdId"/> is the id of the delivered command,
/// <see cref="Target"/> is what the action hit. The <c>--smoke</c> mode reads it (the budget of OKs without effect, the wait after a card click); the Orchestrator
/// ignores it, so the app state, the snapshot and the commands do not change.
/// </summary>
public sealed record PageActionAnswered(string AppId, long CmdId, PageActionTarget Target) : Event;

/// <summary>
/// Termin timera zaplanowanego przez Orchestrator (<see cref="ScheduleTimer"/>) minął. Timer jest jednorazowy,
/// a <see cref="TimerId"/> nieznany albo już anulowany jest ignorowany: nie daje komend ani snapshotu.
/// </summary>
public sealed record TimerElapsed(long TimerId) : Event;

/// <summary>
/// Foreground systemu zmienił się na okno <see cref="Hwnd"/> (WindowManager, także bez udziału MediaStation).
/// WindowManager wysyła je też raz po starcie haka (bieżące okno), w odpowiedzi na <see cref="ReportForeground"/> i z sondy,
/// gdy okno na wierzchu różni się od ostatniego raportu haka lub sondy, co łapie zmianę bez zdarzenia haka.
/// Orchestrator od razu rozpoznaje i loguje właściciela okna, a decyzja, która może przełączyć aplikacje, zapada po ustaleniu (AD-8, AD-15).
/// </summary>
/// <param name="Hwnd">Uchwyt okna najwyższego poziomu (<c>GA_ROOT</c>); <c>long</c> z tego samego powodu co w <see cref="AppWindowAttached"/>; <c>0</c>, gdy nie ma okna.</param>
/// <param name="Pid">PID procesu okna odczytany przez WindowManagera (AD-14); <c>0</c>, gdy nie ma okna.</param>
public sealed record ForegroundChanged(long Hwnd, int Pid) : Event;

/// <summary>Wykonawca zakończył komendę <see cref="CmdId"/> sukcesem (AD-4).</summary>
public sealed record CommandCompleted(long CmdId) : Event;

/// <summary>The supervisor got the readiness signal, or there is no supervisor: App may write in <c>config\\</c> now (AD-17, AD-24).</summary>
public sealed record ReadinessReported : Event;

/// <summary><see cref="ApplyPreferenceChange"/> is on disk; <see cref="Preferences"/> is what the file now says.</summary>
public sealed record PreferencesChanged(long CmdId, Preferences Preferences) : Event;

/// <summary>Wykonawca nie wykonał komendy <see cref="CmdId"/>; powód w <see cref="ErrorCode"/> (AD-4).</summary>
public sealed record CommandFailed(long CmdId, ErrorCode ErrorCode) : Event;

/// <summary>
/// Kody błędów wykonawców w <see cref="CommandFailed"/> (AD-4, AD-13, AD-17). O stanie <c>Failed</c> decyduje Orchestrator.
/// </summary>
public enum ErrorCode
{
    /// <summary>Nieoczekiwany wyjątek złapany na granicy portu (AD-4).</summary>
    Unexpected,

    /// <summary><c>cdpPort</c> aplikacji jest zajęty przed startem przeglądarki (AD-13).</summary>
    PortInUse,

    /// <summary>Profil <c>profiles\&lt;appId&gt;</c> jest używany przez inny proces (AD-13).</summary>
    ProfileInUse,

    /// <summary>Proces przeglądarki żyje, ale port CDP nie przyjął połączenia w <c>cdpConnectTimeout</c> (AD-13).</summary>
    CdpUnavailable,

    /// <summary>Nie udało się pobrać paczki aktualizacji (AD-17).</summary>
    UpdateDownloadFailed,

    /// <summary>Suma kontrolna pobranej paczki nie zgadza się z plikiem <c>.sha256</c> (AD-17).</summary>
    UpdateChecksumMismatch,

    /// <summary>Uchwyt okna komendy okienkowej jest nieznany albo okno już nie istnieje (AD-4, AD-15).</summary>
    WindowNotFound,

    /// <summary>System odmówił przeniesienia okna na pierwszy plan mimo odblokowania foregroundu (AD-4, AD-15).</summary>
    ForegroundDenied,

    /// <summary>Usługa audio systemu jest niedostępna (enumeracja urządzeń rzuca); stan reguły AudioRoutera zostaje (AD-4, AD-15).</summary>
    AudioUnavailable,

    /// <summary>
    /// The program the host would start does not exist: a configuration problem the host reports, distinct from <see cref="Unexpected"/> (AD-4). From
    /// MoonlightHost (<c>Moonlight.exe</c>) the tile enters <c>Failed</c> with the loop's warn (AD-10, DW-36); from NativeAppHost (the entry's <c>exe</c>)
    /// the tile goes to <c>Unavailable</c> with <see cref="UnavailableReason.ProgramMissing"/> (AD-31).
    /// </summary>
    ClientNotFound,

    /// <summary>The target of an <see cref="ApplyUpdate"/> was rejected (not an installed version folder, no <c>install.json</c>, not supervised or the request could not be written); the process keeps running (AD-17).</summary>
    UpdateApplyRejected,

    /// <summary><c>config\preferences.json</c> was not written; the file and the state keep the old value (AD-24).</summary>
    PreferencesWriteFailed,

    /// <summary>The "at logon" trigger of the scheduled task does not have the asked value (E01-REQ-11).</summary>
    AutostartFailed,

    /// <summary>A command names an <c>appId</c> that the registry does not have (AD-25).</summary>
    AppNotRegistered,

    /// <summary>A file step of <see cref="RepairConfig"/> failed; the repair stopped at it (AD-24).</summary>
    ConfigRepairFailed,
}
