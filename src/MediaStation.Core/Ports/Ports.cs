using System;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Ports;

/// <summary>
/// Port hosta aplikacji jednego <see cref="AppType"/> (AD-4). Orchestrator kieruje tu wyłącznie komendy,
/// a wynik wraca do jego kolejki jako <see cref="CommandCompleted"/> albo <see cref="CommandFailed"/>.
/// Wyjątkami są sonda <see cref="ProbeExisting"/>, odświeżenie sesji <see cref="RenewSession"/> oraz akcja strony
/// <see cref="SendPageAction"/>, Back <see cref="SendPageBack"/>, pauza <see cref="SendPagePause"/> i przygotowanie zamknięcia <see cref="SendPagePrepareClose"/>: żadna nie dostaje tych dwóch Eventów. Sonda albo raportuje
/// <see cref="AppWindowAttached"/>, albo milczy; odświeżenie sesji i akcja strony milczą zawsze, bo cisza jest poprawną
/// odpowiedzią; Back, pauza i przygotowanie zamknięcia korelują po <c>cmdId</c> odpowiedź strony (<see cref="PageBackAnswered"/>, <see cref="PagePauseAnswered"/>, <see cref="PageCloseReady"/>), a jej brak rozstrzyga termin.
/// Wykonawca nie przepuszcza wyjątku przez granicę portu: każdy błąd raportuje jako Event.
/// </summary>
public interface IAppHostPort
{
    /// <summary>
    /// The registry of the applications (AD-25): the host takes its own entries from it and knows no other application. It
    /// comes before the first command to a new <c>appId</c>, on the same thread as the other commands, and it answers nothing.
    /// </summary>
    void SetRegistry(SetAppRegistry command);

    /// <summary>
    /// Uruchamia aplikację; host odpowiada <see cref="CommandCompleted"/> albo <see cref="CommandFailed"/>. An <c>appId</c> outside the
    /// registry answers <see cref="ErrorCode.AppNotRegistered"/>.
    /// </summary>
    void Start(StartApp command);

    /// <summary>Zamyka aplikację; host odpowiada <see cref="CommandCompleted"/> albo <see cref="CommandFailed"/>.</summary>
    void Stop(StopApp command);

    /// <summary>
    /// Sondowanie po restarcie (AD-10): host podpina żywe okno aplikacji i raportuje <see cref="AppWindowAttached"/>,
    /// albo milczy. Cisza jest poprawną odpowiedzią — brak żywej aplikacji nie jest porażką komendy,
    /// więc sonda nie odpowiada <see cref="CommandCompleted"/> ani <see cref="CommandFailed"/>.
    /// </summary>
    void Probe(ProbeExisting command);

    /// <summary>
    /// Odświeżenie sesji CDP po wybudzeniu (AD-10): host odtwarza połączenie i <c>addBinding</c>, a wyniku
    /// nie raportuje. Cisza jest poprawną odpowiedzią — świeża sesja nie jest żadnym zdarzeniem cyklu życia,
    /// a zerwane <c>CDP</c> raportuje osobne <see cref="CdpLost"/>.
    /// </summary>
    void Renew(RenewSession command);

    /// <summary>
    /// Dostarcza strzałkę albo OK do strony (AD-7), fire-and-forget: nie czeka na stronę, nie blokuje pętli Orchestratora,
    /// a kolejność wysłania to kolejność komend. Wynik zostaje w logu hosta; bez <see cref="CommandCompleted"/>.
    /// </summary>
    void SendAction(SendPageAction command);

    /// <summary>
    /// Dostarcza Back do strony (AD-7), fire-and-forget jak <see cref="SendAction"/>. Nieudane dostarczenie zostaje w logu hosta
    /// bez Eventu, bo o wyjściu decyduje termin w Orchestratorze; odpowiedź strony host raportuje jako <see cref="PageBackAnswered"/>.
    /// </summary>
    void SendBack(SendPageBack command);

    /// <summary>
    /// Goes one entry back in the history of an own website tile (AD-31), fire-and-forget like <see cref="SendAction"/>. The host
    /// reports the result as <see cref="PageBackAnswered"/>; with no answer the deadline of the Orchestrator decides.
    /// </summary>
    void NavigateBack(NavigateBack command);

    /// <summary>
    /// Dostarcza <c>pause</c> do strony (AD-5, AD-7), fire-and-forget jak <see cref="SendAction"/>. Nieudane dostarczenie host raportuje jako
    /// <see cref="PagePauseDropped"/>, a odpowiedź strony jako <see cref="PagePauseAnswered"/>; bez nich resztę opuszczenia daje termin w Orchestratorze.
    /// </summary>
    void SendPause(SendPagePause command);

    /// <summary>
    /// Dostarcza <c>prepareClose</c> do strony (AD-7, AD-14), fire-and-forget jak <see cref="SendAction"/>. Nieudane dostarczenie host raportuje jako
    /// <see cref="PagePrepareCloseDropped"/>, a odpowiedź strony jako <see cref="PageCloseReady"/>; bez nich <see cref="StopApp"/> daje termin w Orchestratorze, a host nie czeka.
    /// </summary>
    void SendPrepareClose(SendPagePrepareClose command);

    /// <summary>
    /// Delivers <c>osk{active}</c> to the page (AD-7, AD-9), fire-and-forget like <see cref="SendAction"/>: no <see cref="CommandCompleted"/>, no buffer. An undelivered
    /// message stays in the host log, as <c>info</c> with <c>reason: adoptionPending</c> when <see cref="SendPageOsk.AdoptionPending"/> says the adoption still waits for the page, otherwise as <c>warn</c> (AD-14).
    /// </summary>
    void SendOsk(SendPageOsk command);

    /// <summary>
    /// Ends the game that runs on a computer (AD-30): the host of the game session runs <c>quit</c> and answers exactly one <see cref="GameQuitEnded"/>,
    /// without blocking the Orchestrator loop. Only the Moonlight host gets it; a host without games keeps the empty body.
    /// </summary>
    void QuitGame(QuitGame command)
    {
    }
}

/// <summary>
/// Text sink of a <c>web</c> app for the on-screen keyboard (AD-9): one typed character goes to the page of <c>appId</c> through CDP <c>Input.insertText</c>,
/// bypassing the Orchestrator queue. Fire-and-forget: it never throws, never blocks the caller and never logs <c>text</c> (AD-9, AD-13).
/// </summary>
public interface IWebTextSink
{
    /// <summary>Inserts <paramref name="text"/> at the caret of the focused field of the app's page; a missing session or channel is a <c>warn</c> without the text.</summary>
    void InsertText(string appId, string text);

    /// <summary>
    /// Deletes the character before the caret of the focused field of the app's page ("Usuń", AD-1, AD-9): a <c>Backspace</c> key pair through CDP
    /// <c>Input.dispatchKeyEvent</c>, started synchronously like <see cref="InsertText"/> so the order of characters and deletions is the order of calls. Only the
    /// code of the keyboard window calls it. A missing session or channel and a failed send are a <c>warn</c> without any text.
    /// </summary>
    void DeleteBackward(string appId);
}

/// <summary>
/// Text sink of a <c>foreground</c> target of the on-screen keyboard (AD-9): characters and "Usuń" go to the window in the foreground through <c>SendInput</c>
/// (Unicode for a character, <c>VK_BACK</c> for the deletion), bypassing the Orchestrator queue. Its methods are named differently from
/// <see cref="IWebTextSink.DeleteBackward"/> on purpose, so the AD-1 source rule on <c>.DeleteBackward(</c> does not cover this route; a rule of their own keeps
/// their callers in the code of the keyboard window (<c>OskWindowSourceTests</c>, review of ticket 8.7). Fire-and-forget: it never
/// throws, never blocks the caller and never logs the text (AD-9, AD-13). It sends nothing when the foreground window is not <c>hwnd</c> (DW-221).
/// </summary>
public interface IForegroundTextSink
{
    /// <summary>Types <paramref name="text"/> into the window <paramref name="hwnd"/> when it is the foreground one, in the order of calls.</summary>
    void TypeText(long hwnd, string text);

    /// <summary>Sends one <c>VK_BACK</c> (down and up) to the window <paramref name="hwnd"/> when it is the foreground one, in the order of calls.</summary>
    void EraseBackward(long hwnd);
}

/// <summary>
/// Text sink of a <c>shell</c> target of the on-screen keyboard (AD-27): a typed character and "Usuń" go to the field of the Shell as <c>textInsert</c> and
/// <c>textDelete</c>, bypassing the Orchestrator queue. Fire-and-forget: it never throws, never blocks the caller and never logs the text (AD-9, AD-13).
/// </summary>
public interface IShellTextSink
{
    /// <summary>Inserts <paramref name="text"/> at the caret of the field of the show <paramref name="showId"/>, in the order of calls.</summary>
    void InsertShellText(long showId, string text);

    /// <summary>Deletes the character before the caret of the field of the show <paramref name="showId"/>, in the order of calls.</summary>
    void EraseShellText(long showId);
}

/// <summary>
/// Port WindowManagera (AD-15): jedyny kod zmieniający widoczność, Z-order i foreground okien.
/// Wykonawca nie przepuszcza wyjątku przez granicę portu (AD-4).
/// </summary>
public interface IWindowManagerPort
{
    /// <summary>Wykonuje komendę okienkową (aktywacja, minimalizacja, pokazanie shella).</summary>
    void Execute(WindowCommand command);
}

/// <summary>
/// Port AudioRoutera (AD-15): jedyny kod wyciszający sesje audio drzewa procesów aplikacji. Wykonawca odpowiada
/// <see cref="CommandCompleted"/> albo <see cref="CommandFailed"/> i nie przepuszcza wyjątku przez granicę portu (AD-4).
/// </summary>
public interface IAudioRouterPort
{
    /// <summary>Wycisza albo odcisza drzewo procesów od <c>rootPid</c> komendy; nie blokuje się na COM i nie rzuca.</summary>
    void Execute(AudioCommand command);
}

/// <summary>
/// Port routingu wejścia (AD-8): InputHub dostaje nową lokalną kopię trybu i decyduje według niej,
/// bez czekania na Orchestrator. Wykonawca nie przepuszcza wyjątku przez granicę portu (AD-4).
/// </summary>
public interface IInputRoutingPort
{
    /// <summary>Przekazuje InputHubowi nowy tryb routingu wraz z <c>epoch</c>.</summary>
    void Execute(SetInputRouting command);

    /// <summary>Przekazuje InputHubowi zbiór okien MediaStation dla bramki foreground (AD-8) wraz z <c>epoch</c>.</summary>
    void Execute(SetManagedWindows command);

    /// <summary>Gives the InputHub a new learned layer of the input map (AD-25, AD-28).</summary>
    void Execute(SetInputMap command);
}

/// <summary>
/// Port wstrzyknięć klawiatury (AD-3, AD-8): wykonawca wysyła key-down i key-up ze znacznikiem
/// <see cref="InjectionMarker.MediaStation"/>, więc polityka odróżni własny klawisz od naciśnięcia pilota.
/// Fire-and-forget jak port routingu z 2.3: <c>SendKey</c> nie dostaje <see cref="CommandCompleted"/>,
/// a porażkę widać w logu. Wykonawca nie przepuszcza wyjątku przez granicę portu (AD-4).
/// </summary>
public interface IKeyInjectionPort
{
    /// <summary>Zleca wstrzyknięcie jednego naciśnięcia klawisza; wywołanie nie blokuje się na Win32 i nie rzuca.</summary>
    void Execute(SendKey command);
}

/// <summary>
/// On-screen keyboard port (AD-9): the Orchestrator sends <see cref="ShowOsk"/>, <see cref="HideOsk"/>, <see cref="SetOskTarget"/> and <see cref="SendOskAction"/> here.
/// Fire-and-forget like <see cref="IKeyInjectionPort"/>: none of the commands gets <see cref="CommandCompleted"/> or <see cref="CommandFailed"/>,
/// and the executor sends no Events for the commands themselves (the panel reports only <see cref="OskCloseRequested"/>). The commands carry no text (AD-9).
/// The executor lets no exception cross the port boundary (AD-4) and does not block the Orchestrator loop.
/// </summary>
public interface IOskPort
{
    /// <summary>Shows the panel over the target of the command; a new <c>showId</c> replaces the previous show.</summary>
    void Show(ShowOsk command);

    /// <summary>Hides the panel; a <c>showId</c> other than the current one is ignored.</summary>
    void Hide(HideOsk command);

    /// <summary>
    /// Gives the open show a <c>web</c> target after it opened without one (AD-8 "Klawiatura bez pola"); runs in the order of the other commands,
    /// keeps the panel's focus, and a stale or closed <c>showId</c> is dropped.
    /// </summary>
    void SetTarget(SetOskTarget command);

    /// <summary>Delivers one Action of the <c>osk</c> mode to the panel, in command order; an Action of another <c>showId</c> is dropped.</summary>
    void Deliver(SendOskAction command);

    /// <summary>Moves the focus of the panel to "Gotowe", in command order; a stale or closed <c>showId</c> is dropped (AD-27, the physical keyboard).</summary>
    void FocusDone(FocusOskDone command);

    /// <summary>The labels and the hint of the panel in the language of the command, in command order, open or not (AD-25).</summary>
    void SetLanguage(SetLanguage command);
}

/// <summary>
/// The "at logon" trigger of the scheduled task of MediaStation (E01-REQ-11, AD-32). Each command is run in order, off the caller's thread; the port
/// sends <see cref="AutostartRead"/> first and, for <see cref="SetAutostart"/>, then one <see cref="CommandCompleted"/> or <see cref="CommandFailed"/>.
/// No exception leaves the port (AD-4).
/// </summary>
public interface IAutostartPort
{
    /// <summary>Reads the task.</summary>
    void Read(ReadAutostart command);

    /// <summary>Changes the trigger and reads the task again.</summary>
    void Set(SetAutostart command);
}

/// <summary>
/// The check of the program files of the <c>native</c> entries and of Microsoft Edge (AD-31, E02-REQ-19). It runs off the caller's thread; the only answer
/// to <see cref="Check"/> is <see cref="AvailabilityRead"/>, or nothing after an error. No exception leaves the port (AD-4).
/// </summary>
public interface IAvailabilityPort
{
    /// <summary>Takes the <c>native</c> entries of the registry (AD-25).</summary>
    void SetRegistry(SetAppRegistry command);

    /// <summary>Asks for one check.</summary>
    void Check(CheckAvailability command);
}

/// <summary>
/// The computers that Moonlight knows (AD-29). The port only reads: it has no operation that writes to Moonlight or pairs a computer. Both calls return at
/// once, and no exception leaves the port (AD-4).
/// </summary>
public interface IMoonlightCatalog
{
    /// <summary>Reads the store of Moonlight, with no network. The only answer is one <see cref="MoonlightStoreRead"/>, also after an error.</summary>
    void ReadStore(ReadMoonlightStore command);

    /// <summary>Asks the computers for their state. Each computer of the command gets exactly one <see cref="MoonlightComputerRead"/>, also after an error.</summary>
    void Ask(AskMoonlightComputers command);

    /// <summary>Reads the games of one computer and their covers. The only answer is one <see cref="MoonlightGamesRead"/>, also after an error.</summary>
    void ReadGames(ReadMoonlightGames command);
}

/// <summary>
/// The Moonlight program of this device (AD-29). <see cref="Find"/> and <see cref="Inspect"/> read off the caller's thread, and each gets exactly one answer,
/// also after an error. <see cref="Use"/> gives the program to the hosts at once, on the caller's thread, so it holds for the next command. No exception
/// leaves the port (AD-4).
/// </summary>
public interface IMoonlightProgramPort
{
    /// <summary>Searches for Moonlight; the answer is <see cref="MoonlightProgramRead"/>.</summary>
    void Find(FindMoonlightProgram command);

    /// <summary>Reads one program; the answer is <see cref="MoonlightProgramInspected"/>.</summary>
    void Inspect(InspectMoonlightProgram command);

    /// <summary>The program that the hosts start from now on.</summary>
    void Use(UseMoonlightProgram command);
}

/// <summary>
/// The list of the installed programs (AD-31). It reads off the caller's thread, in the order of the calls; each <see cref="Read"/> gets exactly one
/// <see cref="ProgramsRead"/>, also after an error. No exception leaves the port (AD-4).
/// </summary>
public interface IProgramListPort
{
    /// <summary>Asks for one read of the list.</summary>
    void Read(ReadPrograms command);
}

/// <summary>
/// Port schedulera timerów (AD-14): wykonawca liczy termin na wstrzykniętym <see cref="TimeProvider"/>
/// i publikuje <see cref="TimerElapsed"/> do kolejki Orchestratora. Wykonawca nie przepuszcza wyjątku
/// przez granicę portu (AD-4).
/// </summary>
public interface ITimerPort
{
    /// <summary>Planuje albo anuluje timer; duplikat <c>timerId</c> zastępuje poprzedni termin.</summary>
    void Execute(TimerCommand command);
}

/// <summary>
/// Port konsumenta Actions z wątku Input (AD-8): <see cref="Deliver"/> jest wołany z wątku opróżniającego
/// kolejkę, więc wykonawca nie blokuje się długo, nie czeka na Orchestrator ani UI i nie rzuca wyjątku
/// przez granicę portu (AD-4). Kolejność wywołań odpowiada kolejności kolejki.
/// </summary>
public interface IActionSink
{
    /// <summary>Dostarcza jedną Action; wywołanie nie blokuje się długo i nie rzuca.</summary>
    void Deliver(ActionMessage action);

    /// <summary>A button of a learning step (AD-28), on the same queue and in the same order as the Actions; no log has it (E04-REQ-09).</summary>
    void Observe(RawButtonObserved button);
}

/// <summary>
/// Port raportu porażek InputHubu (AD-13): błędy rejestracji hooka, Raw Input i okna message-only trafiają
/// do logu jako <c>inputHubError</c> bez kodów klawiszy. Osobny od <see cref="IActionSink"/>, bo story 5
/// podmienia tylko sink Actions, a błędy huba zawsze idą do logu. Wołany z wątku Input: nie blokuje i nie rzuca.
/// </summary>
public interface IInputHubErrorSink
{
    /// <summary>Raportuje jedną porażkę operacji huba; wywołanie nie blokuje i nie rzuca.</summary>
    void Report(InputHubError error);
}

/// <summary>
/// Port of the <c>input.json</c> file for the save from the calibration (<c>--calibrate-input --pick-keyboard</c>): App gives the file adapter,
/// Core decides the content (<c>KeyboardButtonMapping.Apply</c>). Both operations may throw <see cref="System.IO.IOException"/>
/// or <see cref="UnauthorizedAccessException"/>.
/// </summary>
public interface IInputConfigFile
{
    /// <summary>Reads the whole text of the file.</summary>
    string ReadText();

    /// <summary>
    /// Replaces the file with <paramref name="text"/> atomically and leaves the previous version beside it as a copy. When it throws,
    /// the target file stays as it was.
    /// </summary>
    void ReplaceText(string text);
}

/// <summary>
/// Port surowych zdarzeń kalibracji wejścia (AD-13): jedno <see cref="Deliver"/> na jedno naciśnięcie przycisku
/// urządzenia <c>source: remote</c>. Wołany z wątku Input poza callbackiem hooka: nie blokuje się długo i nie rzuca.
/// Surowych kodów nie dostaje żaden inny tryb ani żaden inny port.
/// </summary>
public interface IRawInputSink
{
    /// <summary>Dostarcza jeden scalony wpis kalibracji; wywołanie nie blokuje się długo i nie rzuca.</summary>
    void Deliver(RawInputEntry entry);

    /// <summary>
    /// Zgłasza urządzenie HID spoza configu (jedno wywołanie na VID/PID w trybie), żeby nowy pilot był widoczny
    /// w logu; <paramref name="signature"/> to <c>VID_xxxx&amp;PID_xxxx</c> bez instancji. Nie blokuje i nie rzuca.
    /// </summary>
    void DeliverUnknownDevice(string signature);
}

/// <summary>
/// Port of the repair on the config error screen (AD-24). <see cref="Repair"/> answers <see cref="CommandCompleted"/> or <see cref="CommandFailed"/>,
/// <see cref="Restart"/> ends the process with <c>ExitCode.RestartRequested</c>. Called from the loop thread: neither blocks nor throws across the port (AD-4).
/// </summary>
public interface IConfigRecoveryPort
{
    void Repair(RepairConfig command);

    void Restart(RequestRestart command);
}

/// <summary>
/// Port of the update executor (AD-17, ticket 11.11): <see cref="Apply"/> checks the target of <see cref="ApplyUpdate"/>, leaves the request
/// for the supervisor and ends the process; a rejected target answers <see cref="CommandFailed"/> and the process keeps running.
/// Called from the loop thread: it does not block and does not throw across the port (AD-4).
/// </summary>
public interface IUpdatePort
{
    void Apply(ApplyUpdate command);
}

/// <summary>
/// Port of the Updater (AD-4, AD-17, ticket 11.13): <see cref="Check"/> asks the release API and answers <see cref="UpdateAvailable"/> or nothing; <see cref="Download"/> fetches, verifies and
/// unpacks the package and answers <see cref="UpdateStaged"/> or <see cref="CommandFailed"/>. Both are called from the loop thread: they start the work elsewhere, do not block and do not throw across the port.
/// </summary>
public interface IUpdaterPort
{
    void Check(CheckForUpdate command);

    void Download(DownloadUpdate command);
}

/// <summary>
/// Port of <c>PreferencesStore</c> (AD-4, AD-24): the write answers <see cref="PreferencesChanged"/> or <see cref="CommandFailed"/>. Called from
/// the loop thread: it queues the work, does not block and does not throw across the port.
/// </summary>
public interface IPreferencesPort
{
    void Apply(ApplyPreferenceChange command);
}
