using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Learning;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

/// <summary>
/// Wynik jednego kroku Orchestratora: komendy do wykonawców i opcjonalnie nowy snapshot dla shella.
/// <see cref="Snapshot"/> jest <c>null</c>, gdy komunikat nie zmienia widoku. <see cref="Actions"/> to Actions
/// przeznaczone dla Shell (AD-8) — pętla publikuje je po snapshocie; <see cref="IgnoredIntent"/> niesie Intent,
/// który Orchestrator odrzucił, żeby pętla (Core nie ma loga) zostawiła ślad w logu.
/// </summary>
public sealed partial record OrchestratorResult(IReadOnlyList<Command> Commands, ShellSnapshot? Snapshot)
{
    /// <summary>Brak komend i brak snapshotu — komunikat zignorowany w tej story.</summary>
    public static OrchestratorResult None { get; } = new(Array.Empty<Command>(), null);

    /// <summary>Actions dla Shell, w kolejności dostarczenia; domyślnie puste.</summary>
    public IReadOnlyList<ActionMessage> Actions { get; init; } = Array.Empty<ActionMessage>();

    /// <summary>The new values of the settings screens (AD-26) or <c>null</c>; the loop publishes it after the snapshot.</summary>
    public ShellSettings? Settings { get; init; }

    /// <summary>The content of the screen of a computer (AD-29) or <c>null</c>; the loop publishes it after <see cref="Settings"/>.</summary>
    public ShellMoonlight? Moonlight { get; init; }

    /// <summary>The answer to <see cref="RequestPrograms"/> or <c>null</c>; the loop publishes it after <see cref="Settings"/> and before <see cref="SettingResults"/>.</summary>
    public ShellPrograms? Programs { get; init; }

    /// <summary>The answers to <see cref="ChangeSetting"/>; the loop publishes them after <see cref="Settings"/>.</summary>
    public IReadOnlyList<SettingResult> SettingResults { get; init; } = Array.Empty<SettingResult>();

    /// <summary>The messages of a text field (AD-27), in order; the loop publishes them after <see cref="SettingResults"/> and before <see cref="Actions"/>.</summary>
    public IReadOnlyList<TextFieldMessage> TextMessages { get; init; } = Array.Empty<TextFieldMessage>();

    /// <summary>A <c>commitText</c> in this step (<c>textCommitted</c> in the log), or <c>null</c>. Never the value.</summary>
    public TextCommitTrace? TextCommit { get; init; }

    /// <summary>The <c>textResult</c> of this step (<c>textResult</c> in the log), or <c>null</c>.</summary>
    public TextResultTrace? TextResultTrace { get; init; }

    /// <summary>Odrzucony Intent (nazwa, <c>appId</c>, powód) albo <c>null</c>.</summary>
    public IgnoredIntent? IgnoredIntent { get; init; }

    /// <summary>Właściciel okna z <see cref="ForegroundChanged"/> do wpisu w logu (<c>foregroundChanged</c>) albo <c>null</c>.</summary>
    public ForegroundObservation? Foreground { get; init; }

    /// <summary>Przełączenie z zewnątrz po ustaleniu foreground (<c>foregroundSwitch</c> w logu, AD-15) albo <c>null</c>.</summary>
    public ForegroundSwitch? ForegroundSwitch { get; init; }

    /// <summary>Obserwacja niezgodna z zamiarem po porażce komendy okiennej (<c>foregroundTransitionFailed</c> w logu) albo <c>null</c>.</summary>
    public ForegroundObservation? ForegroundTransitionFailed { get; init; }

    /// <summary>Rosnące <c>cmdId</c> komend okiennych uznanych za zgubione po <c>windowResultTimeout</c> (<c>windowResultLost</c> w logu); domyślnie puste.</summary>
    public IReadOnlyList<long> WindowResultsLost { get; init; } = Array.Empty<long>();

    /// <summary>Jak skończyło się czekanie na odpowiedź strony na Back (<c>backResolved</c> albo <c>backTimeout</c> w logu) albo <c>null</c>.</summary>
    public BackResolved? BackResolved { get; init; }

    /// <summary>How Back was applied to a <c>moonlight</c> or <c>native</c> app by its <c>back</c> policy (<c>backPolicyApplied</c> in the log), or <c>null</c>. A trace, not a Core contract.</summary>
    public BackApplied? BackApplied { get; init; }

    /// <summary>The adoption window of an app ran out with the flag still up (<c>adoptionWindowExpired</c> in the log, a warning) or <c>null</c> (DW-190).</summary>
    public AdoptionWindowExpired? AdoptionWindowExpired { get; init; }

    /// <summary>Jak skończyło się czekanie na wynik <c>pause</c> strony (<c>pauseResolved</c> w logu) albo <c>null</c>.</summary>
    public PauseResolved? PauseResolved { get; init; }

    /// <summary>Jak skończyło się czekanie na wynik <c>prepareClose</c> strony (<c>closeResolved</c> w logu) albo <c>null</c>.</summary>
    public CloseResolved? CloseResolved { get; init; }

    /// <summary>Fakt <c>textFocus</c> i to, czy go zignorowano (<c>pageTextFocusHandled</c> w logu), albo <c>null</c>.</summary>
    public TextFocusHandled? TextFocus { get; init; }

    /// <summary>What happened to the on-screen keyboard in this step (<c>oskOpened</c>, <c>oskClosed</c> or <c>oskIgnored</c> in the log), or <c>null</c>. Never carries text (AD-9).</summary>
    public OskTrace? Osk { get; init; }

    /// <summary>A change of the update state, or an <see cref="InstallUpdate"/> that was ignored (<c>updateState</c> or <c>installUpdateIgnored</c> in the log, ticket 11.13), or <c>null</c>.</summary>
    public UpdateTrace? Update { get; init; }

    /// <summary>The computers of Moonlight whose settled state changed in this step (<c>computerStateChanged</c> in the log, AD-29). Never a name or an address.</summary>
    public IReadOnlyList<ComputerStateChange> ComputerStateChanges { get; init; } = Array.Empty<ComputerStateChange>();

    /// <summary>A read of the store of Moonlight failed in this step (<c>moonlightStoreUnreadable</c> in the log), or <c>null</c>.</summary>
    public MoonlightStoreError? MoonlightStoreUnreadable { get; init; }

    /// <summary>The state of the learning of the remote (AD-28) after this step, or <c>null</c> when it did not change. The loop publishes it after <see cref="Settings"/>.</summary>
    public ShellLearning? Learning { get; init; }

    /// <summary>A step of the learning was answered or ended (<c>learningStep</c> in the log), or <c>null</c>.</summary>
    public LearningStepTrace? LearningStep { get; init; }

    /// <summary>A learning ended (<c>learningFinished</c> in the log), or <c>null</c>.</summary>
    public LearningFinishedTrace? LearningFinished { get; init; }
}

/// <summary>
/// What happened to the update state in one step (AD-17, ticket 11.13): <see cref="Msg"/> is the log entry (<c>updateState</c> when the state changed, <c>installUpdateIgnored</c> when an Intent
/// found no state to act on), <see cref="Cause"/> the message that caused it and <see cref="Detail"/> a version or an error code. For an ignored Intent <see cref="From"/> is the phase of <see cref="To"/>.
/// </summary>
public sealed record UpdateTrace(string Msg, UpdatePhase From, UpdateSnapshot To, string Cause, string? Detail);

/// <summary>Przełączenie z zewnątrz (AD-5, AD-15): właściciel okna na wierzchu, <c>appId</c> (tylko dla <c>app</c>) i nowy <c>transitionId</c>.</summary>
public sealed record ForegroundSwitch(ForegroundOwner Owner, string? AppId, long TransitionId);

/// <summary>
/// Rozstrzygnięcie Back (AD-7): aplikacja, <c>cmdId</c> z <see cref="SendPageBack"/> albo z odpowiedzi strony i wynik. <see cref="Reason"/> is
/// <see cref="PageDropReasons.AdoptionPending"/> when the deadline ran out for a Back sent while the adoption waited for the page (the page was expected not
/// to answer, AD-14), otherwise <c>null</c>.
/// </summary>
public sealed record BackResolved(string AppId, long CmdId, BackOutcome Outcome, string? Reason = null);

/// <summary>The adoption window of <see cref="AppId"/> expired with <c>AdoptionPending</c> still raised: the flag is down and the loop logs a warning (AD-14, DW-190).</summary>
public sealed record AdoptionWindowExpired(string AppId);

/// <summary>Back applied by the <c>back</c> policy of a <c>moonlight</c>/<c>native</c> entry (AD-8): the app, the policy, and the <c>cmdId</c> of the <see cref="SendKey"/> for <c>key:&lt;name&gt;</c> (<c>null</c> for <c>home</c>).</summary>
public sealed record BackApplied(string AppId, BackAction Policy, long? CmdId);

/// <summary>Jak skończyło się czekanie na pauzę strony: <c>outcome</c> we wpisie <c>pauseResolved</c> w logu (AD-14).</summary>
public enum PauseOutcome
{
    /// <summary>Strona potwierdziła pauzę.</summary>
    Paused,

    /// <summary>Strona odpowiedziała, że wideo gra mimo <c>pause()</c>.</summary>
    NotPaused,

    /// <summary><c>pause</c> nie dotarło do strony albo strona go nie obsłużyła.</summary>
    Dropped,

    /// <summary><c>pause</c> poszło, ale wynik nie przyszedł w <c>pauseConfirmMs</c>.</summary>
    Timeout,

    /// <summary>Wynik, na który nic już nie czeka.</summary>
    StaleAnswer,

    /// <summary>Termin minął przed <see cref="PageSessionReady"/>, więc <c>pause</c> jeszcze nie poszło; pójdzie po gotowości sesji.</summary>
    SessionPending,
}

/// <summary>Rozstrzygnięcie pauzy (AD-14): aplikacja, <c>cmdId</c> z <see cref="SendPagePause"/> (<c>null</c>, gdy nie poszło), wynik i powód niedostarczenia.</summary>
public sealed record PauseResolved(string AppId, long? CmdId, PauseOutcome Outcome, string? Reason);

/// <summary>Jak skończyło się czekanie na przygotowanie zamknięcia: <c>outcome</c> we wpisie <c>closeResolved</c> w logu (AD-14).</summary>
public enum CloseOutcome
{
    /// <summary>Strona odpowiedziała <c>closeReady</c>.</summary>
    Ready,

    /// <summary><c>prepareClose</c> nie dotarło do strony, strona go nie obsłużyła albo CDP padło w czekaniu.</summary>
    Dropped,

    /// <summary><c>prepareClose</c> poszło, ale odpowiedź nie przyszła w 3 s.</summary>
    Timeout,

    /// <summary>Wynik, na który nic już nie czeka.</summary>
    StaleAnswer,
}

/// <summary>
/// Rozstrzygnięcie przygotowania zamknięcia (AD-14): aplikacja, <c>cmdId</c> z <see cref="SendPagePrepareClose"/>, wynik i powód niedostarczenia.
/// <see cref="AppFailed"/> mirrors the command in the resolutions of a pending close (<c>ready</c>, <c>dropped</c>, <c>timeout</c>): the close
/// started in <c>Failed</c>, where a dropped delivery is expected and logged as <c>info</c>. A <c>staleAnswer</c> has no pending close and carries <c>false</c>.
/// Every resolution sets <see cref="AppFailed"/> explicitly (F2.19): a new path cannot fall back to a default level silently.
/// </summary>
public sealed record CloseResolved(string AppId, long CmdId, CloseOutcome Outcome, string? Reason, bool AppFailed);

/// <summary>Intent odrzucony przez Orchestrator: nazwa Intentu, <c>appId</c> i powód do logu <c>intentIgnored</c>.</summary>
public sealed record IgnoredIntent(string Intent, string AppId, string Reason);

/// <summary>
/// Jedyny właściciel stanu sesji (AD-3): czysty handler komunikatu na komendy i snapshot (AD-14, AD-16).
/// Bez UI, I/O i czasu ambientowego — zegar wchodzi wyłącznie przez wstrzyknięty <see cref="TimeProvider"/>;
/// woła go wyłącznie jedna pętla w App, więc stan nie potrzebuje blokad.
/// </summary>
public sealed partial class Orchestrator
{
    private readonly List<AppState> _apps;
    private readonly Dictionary<string, AppState> _appsById;

    // The app registry (AD-25): the entries of the last SetAppRegistry, one per AppState.
    private IReadOnlyList<AppEntry> _entries;
    private readonly IReadOnlyDictionary<string, DriverManifest> _manifests;
    private readonly Func<string> _newSiteId;
    private readonly Func<string> _newProgramId;
    private readonly Dictionary<long, string> _pendingStarts = [];
    private readonly Dictionary<long, PendingStop> _pendingStops = [];
    private readonly Dictionary<long, string> _startTimers = [];
    private readonly Dictionary<long, string> _stopTimers = [];
    private readonly TimeProvider _time;
    private readonly TimeSpan _startingTimeout;
    private readonly TimeSpan _stoppingTimeout;

    // The adoption window (AD-14, DW-190): one fixed deadline per raised `AdoptionPending`, `cdpConnectTimeout + 3 × cdpReconnectTimeout`.
    private readonly TimeSpan _adoptionWindow;
    private readonly Dictionary<long, string> _adoptionTimers = [];
    private const string AdoptionWindowTimerOwner = "adoptionWindow";
    private long _rev;
    private long _focusSeq;
    private long _cmdId;
    private long _transitionId;
    private long _timerId;
    private long _epoch;
    private FocusRequest? _focus;
    private InputMode _mode = InputMode.Shell;
    private List<ManagedWindow> _publishedWindows = [];
    private long _managedEpoch;
    private readonly IForegroundLookup? _foreground;
    private readonly TimeSpan _foregroundSettle;
    private readonly TimeSpan _windowResultTimeout;
    private const string ForegroundTimerOwner = "foreground";
    private const string WindowResultTimerOwner = "windowResult";
    private const string BackTimerOwner = "back";

    // Back czekający na odpowiedź strony albo termin (AD-7). Niepusty znaczy: ta sama decyzja o pierwszym planie, bo `Handle` zeruje go po każdej innej.
    private PendingBack? _back;

    // Ustalenie foreground (AD-15): ostatnia obserwacja, jej timer, komendy okienne bez wyniku (cmdId → transitionId)
    // i termin ich wyników, żywy tylko wtedy, gdy czeka na nie ocena.
    private ForegroundObservation? _observation;
    private long _settleTimerId;
    private long _settleTransition;
    private long _windowResultTimerId;

    // The cleanup of the mutes left by an earlier instance (AD-5): the start of the first loop and whether the command went.
    private DateTimeOffset? _staleMuteStartedAt;
    private bool _staleMuteCleared;
    // The update (AD-17, ticket 11.13): the offer and phase for the snapshot, the `cmdId` of the running `DownloadUpdate` and of the `ApplyUpdate` after it (ticket 11.14), and whether this process checks at all.
    private readonly bool _updateChecks;
    private UpdateSnapshot _update = UpdateSnapshot.None;
    private long _downloadCmdId;
    private long _applyCmdId;
    private bool _updateCheckPlanned;
    private readonly Dictionary<long, long> _pendingWindow = [];
    private readonly HashSet<long> _reportCmds = [];
    private bool _reportNeeded;
    private bool _windowsChanged;
    private long? _publishedOskHwnd;
    private readonly IReadOnlySet<AppType>? _hostedTypes;

    // Not empty on the config error screen (AD-24): every snapshot carries these errors and no apps, and the start only routes the input.
    private readonly IReadOnlyList<ConfigError> _configErrors;

    /// <param name="foreground">Uchwyt shella i PID okna dla <see cref="ForegroundChanged"/>; bez niego okno jest rozpoznane tylko po <c>hwnd</c> aplikacji, a shell i dopasowanie po PID nie działają.</param>
    /// <param name="hostedTypes">Types that have a host in this build (AD-10, "Skąd Orchestrator wie"); a launch of any other type ends in <see cref="AppLifecycleState.Unavailable"/> with no commands. <c>null</c> means every type has a host.</param>
    /// <param name="configErrors">
    /// The errors of the config, or <c>null</c> when it has none. With errors, <paramref name="config"/> is <see cref="BuiltInConfig.ErrorScreen"/>.
    /// </param>
    /// <param name="windowsLanguage">The culture name of the Windows user interface, for the language <c>auto</c> (AD-26).</param>
    /// <param name="clock">The hour format of Windows at the start (E01-REQ-13); later changes come as <see cref="ClockFormatChanged"/>.</param>
    /// <param name="manifests">The driver manifest of each service of the <c>web</c> apps, to know a website that has a tile already (AD-31).</param>
    /// <param name="newSiteId">The id of a new website tile; <c>site-</c> and 8 hex digits without it. An id that the registry has is asked again.</param>
    /// <param name="availabilityChecks">Whether the Orchestrator asks for the missing programs and for Edge (AD-31); production turns it on.</param>
    /// <param name="newProgramId">The id of a new program tile; <c>program-</c> and 8 hex digits without it. An id that the registry has is asked again.</param>
    /// <param name="moonlightCatalog">Whether the Orchestrator reads the computers of Moonlight and asks them for their state (AD-29); production turns it on.</param>
    /// <param name="configRecovery">The config error screen (AD-24), given with <paramref name="configErrors"/>; without it the screen has no action.</param>
    /// <param name="moonlightProgram">Whether the Orchestrator searches for Moonlight and follows its state (AD-29); production turns it on.</param>
    /// <param name="newGameId">The id of the tile of a new pinned game; <c>game-</c> and 8 hex digits without it. An id that is in use is asked again.</param>
    public Orchestrator(LoadedConfig config, TimeProvider time, IForegroundLookup? foreground = null, IReadOnlySet<AppType>? hostedTypes = null, bool updateChecks = false, IReadOnlyList<ConfigError>? configErrors = null, string? windowsLanguage = null, ClockFormat clock = ClockFormat.H24, IReadOnlyDictionary<string, DriverManifest>? manifests = null, Func<string>? newSiteId = null, bool availabilityChecks = false, Func<string>? newProgramId = null, bool moonlightCatalog = false, ConfigRecoveryContext? configRecovery = null, bool moonlightProgram = false, Func<string>? newGameId = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(time);

        _time = time;
        _foreground = foreground;
        _hostedTypes = hostedTypes;
        _updateChecks = updateChecks;
        _availabilityChecks = availabilityChecks;
        _windowsLanguage = windowsLanguage;
        _clock = clock;
        _configErrors = configErrors ?? [];
        _recovery = configRecovery;
        _foregroundSettle = TimeSpan.FromMilliseconds(config.Settings.ForegroundSettleMs);
        _windowResultTimeout = TimeSpan.FromSeconds(config.Settings.WindowResultTimeout);
        _pauseConfirm = TimeSpan.FromMilliseconds(config.Settings.PauseConfirmMs);
        _startingTimeout = TimeSpan.FromSeconds(config.Settings.StartingTimeout);
        _stoppingTimeout = TimeSpan.FromSeconds(config.Settings.StoppingTimeout);
        _adoptionWindow = TimeSpan.FromSeconds(config.Settings.CdpConnectTimeout + (3 * config.Settings.CdpReconnectTimeout));
        _manifests = manifests ?? new Dictionary<string, DriverManifest>(StringComparer.Ordinal);
        _newSiteId = newSiteId ?? (static () => "site-" + Guid.NewGuid().ToString("N")[..8]);
        _newProgramId = newProgramId ?? (static () => "program-" + Guid.NewGuid().ToString("N")[..8]);
        _newGameId = newGameId ?? (static () => "game-" + Guid.NewGuid().ToString("N")[..8]);
        _entries = config.Apps.Apps;
        _apps = new List<AppState>(config.Apps.Apps.Count);
        _appsById = new Dictionary<string, AppState>(config.Apps.Apps.Count, StringComparer.Ordinal);
        foreach (var app in config.Apps.Apps)
        {
            AddApp(app, config.IconOf(app), config.IsOwn(app));
        }

        _preferences = config.Preferences;
        _initialPreferences = config.InitialPreferences;
        _inputConfig = config.Input;
        _configuredExe = config.Settings.MoonlightExe;
        _inputLearned = config.Preferences.Learned;
        _learning = new RemoteLearning(time);
        _moonlightCatalog = moonlightCatalog;
        _builtInRegistry = config.AppsBuiltIn;
        _internalMoonlightId = config.InternalMoonlightAppId;
        _computers = config.Computers.Where(computer => !_appsById.ContainsKey(computer.HostId)).Select(computer => new Computer(computer)).ToList();
        _moonlightProgram = moonlightProgram;
        _program = moonlightProgram ? config.MoonlightProgram : null;
        _moonlightSeen = config.MoonlightSeen || _program is { State: not MoonlightProgramState.Missing };
        _chosenSent = config.Preferences.MoonlightProgram;
        if (moonlightProgram && config.LinkApp is { } link && _configErrors.Count == 0)
        {
            AddApp(link, null, own: false);
            _link = _appsById[link.Id];
            _entries = [.. _entries, link];
        }

        // The one entry of the game session (AD-30): a game starts only from a computer, so only with the catalog.
        if (moonlightCatalog && _configErrors.Count == 0)
        {
            var session = AppRegistry.SessionEntry(_entries);
            AddApp(session, null, own: false);
            _session = _appsById[session.Id];
            _entries = [.. _entries, session];
        }

        ApplyMoonlightAbsence();
    }

    /// <summary>
    /// Przetwarza jeden komunikat z kolejki. <c>rev</c> rośnie przy każdej zmianie snapshotu, a <c>seq</c>
    /// tylko przy nowym żądaniu fokusu. Komendy fire-and-forget dostają kolejny <c>cmdId</c> Orchestratora,
    /// a routing wejścia nowy <c>epoch</c> (AD-14).
    /// </summary>
    public OrchestratorResult Handle(IOrchestratorMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (IgnoredWhileRestarting(message) is { } ignoredWhileRestarting)
        {
            return ignoredWhileRestarting;
        }

        var transitionBefore = _transitionId;
        var textBefore = _osk is { Text: not null } ? _osk.ShowId : (long?)null;
        var startingBefore = StartingApps();
        var moonlightBefore = MoonlightClients();
        _windowsChanged = false;
        var windowResult = TakeWindowResult(message);
        var leaveCommands = EndLeavesBeforeDecision(message);
        var step = message switch
        {
            OrchestratorStarted => OnOrchestratorStarted(),
            SystemResumed => OnSystemResumed(),
            ApplyVersionRequested requested => OnApplyVersionRequested(requested),
            UpdateAvailable available => OnUpdateAvailable(available),
            UpdateStaged staged => OnUpdateStaged(staged),
            ReadinessReported => OnReadinessReported(),
            PreferencesChanged changed => OnPreferencesChanged(changed),
            AutostartRead read => OnAutostartRead(read),
            AvailabilityRead read => OnAvailabilityRead(read),
            ClockFormatChanged clock => OnClockFormatChanged(clock),
            InstallUpdate => OnInstallUpdate(),
            ConfigRecovery recovery => OnConfigRecovery(recovery),
            ChangeSetting change => OnChangeSetting(change),
            OpenTextField open => OnOpenTextField(open),
            CommitText commit => OnCommitText(commit),
            CancelText cancel => OnCancelText(cancel),
            TextTyped typed => OnTextTyped(typed),
            RequestPrograms => OnRequestPrograms(),
            ProgramsRead read => OnProgramsRead(read),
            ActionMessage action => OnAction(action),
            LaunchApp launch => OnLaunchApp(launch),
            LaunchGame game => OnLaunchGame(game),
            EndGame end => OnEndGame(end),
            DisconnectGame disconnect => OnDisconnectGame(disconnect),
            GameQuitEnded ended => OnGameQuitEnded(ended.CmdId, ended.ExitCode),
            QuitWindowShown shown => OnQuitWindowShown(shown),
            CloseApp close => OnStop(close.AppId, restart: false),
            RestartApp restart => OnStop(restart.AppId, restart: true),
            AppWindowAttached attached => OnAppWindowAttached(attached),
            ProcessExited exited when IsSession(exited.AppId) => OnSessionExited(exited),
            ProcessExited exited => OnProcessExited(exited),
            StreamWindowLost lost => OnStreamWindowLost(lost),
            CdpLost lost => OnLiveFailure(lost.AppId),
            PageVersionRejected rejected => OnLiveFailure(rejected.AppId),
            PageBackAnswered answered => OnBackAnswered(answered),
            PagePauseAnswered answered => OnPauseAnswered(answered),
            PagePauseDropped dropped => OnPauseDropped(dropped),
            PageCloseReady closeReady => OnCloseReady(closeReady),
            PagePrepareCloseDropped closeDropped => OnPrepareCloseDropped(closeDropped),
            PageSessionReady ready => OnPageSessionReady(ready),
            // Bez zmiany stanu, tylko pamięć tytułu (AD-7, R14). Rozszerzy to epic-do-oceny (bufor do `StoreLoaded` i `RatingPolicy`, AD-12).
            PagePlaybackReported reported => OnPagePlayback(reported),
            PageTextFocusReported textFocus => OnPageTextFocus(textFocus),
            TimerElapsed elapsed => OnTimerElapsed(elapsed),
            CommandCompleted completed => OnCommandCompleted(completed),
            // A failed start of the game ends the session; the host has no client left (FailStartedProcess).
            CommandFailed failed when _session is not null && _pendingStarts.GetValueOrDefault(failed.CmdId) == _session.AppId
                => OnSessionStartFailed(processAlive: false),
            // A `quit` that no host got has no exit code; the computer is still asked.
            CommandFailed failed when _ending?.QuitCmdId == failed.CmdId => OnGameQuitEnded(failed.CmdId, exitCode: null),
            CommandFailed failed => OnCommandFailed(failed),
            ForegroundChanged changed => OnForegroundChanged(changed),
            OskCloseRequested closeRequested => OnOskCloseRequested(closeRequested),
            ViewChanged view => OnViewChanged(view),
            DisplayStateChanged display => OnDisplayStateChanged(display),
            MoonlightStoreRead read => OnMoonlightStoreRead(read),
            MoonlightComputerRead read => OnComputerRead(read),
            StartLearning intent => OnStartLearning(intent),
            DecideLearning intent => OnDecideLearning(intent),
            RawButtonObserved button => OnRawButtonObserved(button),
            MoonlightGamesRead read => OnMoonlightGamesRead(read),
            RefreshHosts refresh => OnRefreshHosts(refresh),
            OpenMoonlight => OnOpenMoonlight(),
            OpenLink open => OnOpenLink(open),
            MoonlightProgramRead read => OnMoonlightProgramRead(read),
            MoonlightProgramInspected inspected => OnMoonlightProgramInspected(inspected),
            _ => OrchestratorResult.None,
        };

        // Before the managed windows, so the step that hides the keyboard also withdraws `oskHwnd`.
        var hadShellOsk = _osk is { AppId: null };
        var exitHide = CloseOskAfterExit(out var exitTrace);
        var result = WithManagedWindows(step);
        if (leaveCommands.Count > 0)
        {
            result = result with { Commands = [.. leaveCommands, .. result.Commands] };
        }

        if (exitHide.Count > 0)
        {
            result = result with { Commands = [.. exitHide, .. result.Commands], Osk = exitTrace };
            if (hadShellOsk)
            {
                // The step's own snapshot, if any, was built while the keyboard was still open, so it still says `shellOsk: true`.
                result = result with { Snapshot = Snapshot() };
            }
        }

        // SettleElevated after SettleCloses, so it sees a removal that starts in this step.
        result = CloseText(SettleElevated(SettleCloses(ApplyForegroundPolicy(CloseAbandonedBack(result), transitionBefore, windowResult))), textBefore);

        // The game session follows the states that the step left (AD-30).
        result = SettleGame(result);

        // Also without a session: a tile of Moonlight waits for the client of before (AD-30).
        result = SettleClientStart(result);

        // After the policy, which is where a switch from outside changes states (AD-7, "Kierunek DW-110").
        ForgetTextFocusOfEndedApps();

        // Last, so they see the states and the input mode of the whole step.
        return PlanMoonlight(PlanAvailabilityCheck(SettleLearning(result), message, startingBefore), message, moonlightBefore);
    }

    /// <summary>
    /// Niezmiennik „jedna aplikacja na pierwszym planie”: inna aplikacja w <c>Foreground</c>/<c>Starting</c>
    /// blokuje powrót z tła, zamknięcie i restart. Politykę przełączania (story 6) to nie jest.
    /// </summary>
    private bool AnotherAppIsActive(AppState app) =>
        _apps.Exists(other => !ReferenceEquals(other, app)
            && other.State is AppLifecycleState.Foreground or AppLifecycleState.Starting);

    /// <summary>Whether the app's type has a host in this build; with no set given every type has one.</summary>
    private bool HasHost(AppState app) => _hostedTypes is null || _hostedTypes.Contains(app.Type);

    /// <summary>Snapshot bieżącego stanu; powtarza ostatni <see cref="FocusRequest"/>, bo UI stosuje <c>seq</c> raz.</summary>
    private ShellSnapshot Snapshot()
    {
        _rev++;

        var onErrorScreen = _configErrors.Count > 0;
        AppSnapshot[] apps = onErrorScreen
            ? []
            : [.. Ordered(_preferences).Where(tile => !IsHidden(tile.AppId)).Select(TileSnapshot)];
        _publishedPins = [.. apps.Where(app => app.PinnedGame is not null)];

        return new ShellSnapshot(
            _rev,
            onErrorScreen ? ShellScreen.ConfigError : ShellScreen.Placeholder,
            _configErrors,
            apps,
            _focus,
            _osk is { AppId: null },
            _update,
            _preferences.UserName,
            !onErrorScreen && ComputersUnreadable,
            onErrorScreen ? _recovery?.Snapshot(_restarting) : null);
    }

    private long NextCmdId() => ++_cmdId;

    /// <summary>
    /// <see cref="ForgetProcessTree"/> dla znanego <c>rootPid</c> aplikacji albo <c>null</c>; zeruje <c>RootPid</c>,
    /// bo reguła przestaje istnieć. Wołać dopiero po potwierdzonym końcu procesu (AD-5, AD-15).
    /// </summary>
    private ForgetProcessTree? ForgetRule(AppState app)
    {
        if (app.RootPid <= 0)
        {
            return null;
        }

        var forget = new ForgetProcessTree(NextCmdId(), app.RootPid);
        app.RootPid = 0;
        return forget;
    }

    /// <summary>
    /// Kolejny wewnętrzny <c>transitionId</c> decyzji o pierwszym planie. Id nie trafia do kontraktów: rozstrzyga
    /// tylko, która decyzja jest bieżąca (AD-14), a „nowsza” znaczy „większa”.
    /// </summary>
    private long NextTransitionId() => ++_transitionId;

    private long NextEpoch() => ++_epoch;

    /// <summary>
    /// Jedyne miejsce, w którym powstaje <see cref="SetInputRouting"/>: zapamiętuje tryb wejścia, żeby
    /// <see cref="OnAction"/> wiedział, czy Actions należą do Shell (AD-8).
    /// </summary>
    private SetInputRouting Route(InputMode mode, AppType? appType, PointerPolicy pointer, long? clipHwnd = null, long? learnId = null)
    {
        _mode = mode;
        return new SetInputRouting(NextCmdId(), mode, appType, pointer, NextEpoch(), clipHwnd, learnId);
    }

    private void AddApp(AppEntry app, ImageRef? icon, bool own)
    {
        var (type, pointer, back) = Describe(app);
        var state = new AppState(app.Id, app.Category, app.Title, type, pointer, back)
        {
            MoonlightAppMode = app is MoonlightApp { IsAppMode: true },
            Url = (app as WebsiteApp)?.Url,
            Icon = icon,
            Own = own,
        };
        _apps.Add(state);
        _appsById.Add(state.AppId, state);
    }

    /// <summary>Type, pointer policy and (for <c>moonlight</c>/<c>native</c>) the <c>back</c> policy of an <c>apps.json</c> record, which routing and the router map live on (AD-11).</summary>
    private static (AppType Type, PointerPolicy Pointer, BackAction? Back) Describe(AppEntry app) => app switch
    {
        WebApp web => (AppEntry.AppTypeOf(web), web.Pointer, null),
        MoonlightApp moonlight => (AppEntry.AppTypeOf(moonlight), moonlight.Pointer, BackAction.Parse(moonlight.Back)),
        NativeApp native => (AppEntry.AppTypeOf(native), native.Pointer, BackAction.Parse(native.Back)),
        WebsiteApp website => (AppEntry.AppTypeOf(website), website.Pointer, null),
        _ => throw new InvalidOperationException($"Nieznany typ aplikacji {app.GetType().FullName}."),
    };

    private sealed class AppState(string appId, AppCategory category, string title, AppType type, PointerPolicy pointer, BackAction? back)
    {
        public string AppId { get; } = appId;

        public AppCategory Category { get; set; } = category;

        public string Title { get; set; } = title;

        /// <summary>The address of a <c>website</c> tile; <c>null</c> for every other entry.</summary>
        public string? Url { get; set; }

        /// <summary>The picture of the snapshot (AD-26); a new program of an own tile gives it a new one.</summary>
        public ImageRef? Icon { get; set; }

        /// <summary>The entry comes from <c>ownApps</c> (AD-26): only such a tile changes its tab, its program or is removed.</summary>
        public bool Own { get; init; }

        /// <summary>The last start or adoption of this <c>native</c> entry was of the Moonlight program, so its process is a client (AD-30).</summary>
        public bool RunsMoonlight { get; set; }

        public AppType Type { get; } = type;

        public PointerPolicy Pointer { get; } = pointer;

        /// <summary>Parsed <c>back</c> policy of a <c>moonlight</c>/<c>native</c> entry; <c>null</c> for <c>web</c> and <c>website</c>, whose Back goes to the page (AD-7, AD-31).</summary>
        public BackAction? Back { get; } = back;

        /// <summary>
        /// A <c>moonlight</c> entry without <c>host</c> and <c>app</c> (AD-11): the tile opens the Moonlight application, so the client ending with exit code 0
        /// is a normal end (<see cref="OnProcessExited"/>, AD-10), not a failure. <c>false</c> for every other entry.
        /// </summary>
        public bool MoonlightAppMode { get; init; }

        /// <summary>Jedyne miejsce reguły tytułu treści: wejście w stan inny niż <c>Foreground</c> i <c>Background</c> go kasuje, więc snapshot tego kroku ma już <c>null</c>.</summary>
        public AppLifecycleState State
        {
            get;
            set
            {
                field = value;
                if (value is not (AppLifecycleState.Foreground or AppLifecycleState.Background))
                {
                    ContentTitle = null;
                }

                // A reason belongs to Unavailable only; the code that enters that state sets it after the state.
                UnavailableReason = null;

                // The same for the failed stop: the Stopping deadline sets it after it enters Failed.
                StopFailed = false;
            }
        } = AppLifecycleState.NotRunning;

        /// <summary>
        /// <see cref="AppLifecycleState.Failed"/> by the <c>Stopping</c> deadline of a <c>native</c> or <c>moonlight</c> app (ticket 2.12): the program may still
        /// run, and its host reports the real end. <see cref="OnProcessExited"/> then gives <c>NotRunning</c>, and a missing program file changes nothing.
        /// </summary>
        public bool StopFailed { get; set; }

        /// <summary>Why the app is <see cref="AppLifecycleState.Unavailable"/> (AD-31), or <c>null</c> for a type without a host and in every other state.</summary>
        public UnavailableReason? UnavailableReason { get; set; }

        /// <summary>Tytuł z ostatniego faktu <c>playback</c> albo <c>null</c> (AD-7, R14); fakt w <c>Starting</c> go ustawia, a wejście w <c>Foreground</c> zostawia.</summary>
        public string? ContentTitle { get; set; }

        private long? _hwnd;

        /// <summary>Uchwyt okna z <see cref="AppWindowAttached"/>; <c>null</c> po zamknięciu, restarcie albo wejściu w <c>Failed</c>.</summary>
        public long? Hwnd
        {
            get => _hwnd;
            set
            {
                _hwnd = value;
                if (value is null)
                {
                    OtherHwnds = [];
                }
            }
        }

        /// <summary>The other windows of the app (<see cref="AppWindowAttached.OtherHwnds"/>, AD-31); cleared with <see cref="Hwnd"/>.</summary>
        public IReadOnlyList<long> OtherHwnds { get; set; } = [];

        /// <summary>
        /// PID korzenia z <see cref="AppWindowAttached.RootPid"/>; ważny, dopóki nie wysłano
        /// <see cref="ForgetProcessTree"/> (<see cref="ForgetRule"/> go zeruje), niezależnie od <see cref="Hwnd"/>:
        /// reguła AudioRoutera żyje do końca procesu, także po wejściu w <c>Failed</c>.
        /// </summary>
        public int RootPid { get; set; }

        /// <summary>
        /// <c>transitionId</c> decyzji, która miała wprowadzić aplikację na pierwszy plan (start, powrót z tła,
        /// restart); <c>0</c> tylko dopóki żadna taka decyzja nie zapadła, bo pole nie jest zerowane przy wyjściu
        /// ze stanu. <see cref="OnAppWindowAttached"/> porównuje je z bieżącym licznikiem: każda różnica znaczy,
        /// że w międzyczasie zapadła nowsza decyzja (Home, wybudzenie) i okno dostaje kompensację, a nie aktywację.
        /// </summary>
        public long ForegroundTransition { get; set; }

        /// <summary>
        /// DW-4: aplikacja weszła w <c>Failed</c> przez timeout <c>Starting</c>, więc host może jeszcze zgłosić spóźnione
        /// okno. <see cref="OnAppWindowAttached"/> zużywa flagę na jedną kompensację (wyciszenie, minimalizacja, shell);
        /// znika też przy stopie z <c>Failed</c> i przy <see cref="ProcessExited"/> w <c>Failed</c>.
        /// </summary>
        public bool LateWindowExpected { get; set; }

        /// <summary>The <c>elevated</c> fact of the host that the file does not have yet (AD-26), or <c>null</c>. <see cref="SettleElevated"/> writes it.</summary>
        public bool? PendingElevated { get; set; }

        /// <summary>
        /// This run gives no <c>elevated</c> fact any more: the window is of the program from before <c>setProgram</c>, or the write of this run failed
        /// (AD-26). Every <see cref="StartApp"/> lowers it, and so does a step that ends with no run (<c>NotRunning</c> or <c>Unavailable</c>).
        /// </summary>
        public bool IgnoresElevated { get; set; }

        /// <summary>The number of <see cref="StartApp"/> commands so far: a write of <c>elevated</c> that fails late belongs to the run that made it.</summary>
        public int ElevatedRun { get; set; }

        /// <summary>
        /// Ticket 12.12 (AD-10, AD-14): a <c>web</c> app was adopted and no <see cref="PageSessionReady"/> has come since, so its page may
        /// not answer yet (the wait for <c>hello</c> after the one <c>Page.navigate</c>, the adoption question, the DW-56 reload).
        /// It rides in every <c>SendPage*</c> command (<see cref="SendPageAction"/>, <see cref="SendPageBack"/>, <see cref="SendPagePause"/>,
        /// <see cref="SendPagePrepareClose"/> and <see cref="SendPageOsk"/>; AD-14, "Okno adopcji"), where the host logs a page it cannot reach as
        /// <c>info</c>. Raised by <see cref="RaiseAdoptionWindow"/> (an <see cref="AppWindowAttached"/> with <c>Adopted: true</c> in <c>NotRunning</c> or
        /// <c>Starting</c>), which also schedules the fixed deadline; lowered by <see cref="LowerAdoptionWindow"/> from <see cref="OnPageSessionReady"/> in any state,
        /// <see cref="OnStop"/> and <see cref="EnterFailed"/>, and by the deadline itself (DW-190).
        /// </summary>
        public bool AdoptionPending { get; set; }
    }

    /// <summary>
    /// Korelacja <c>cmdId → aplikacja</c> dla <see cref="StopApp"/>; <c>Restart</c> wybiera stan po stopie,
    /// a <see cref="TransitionId"/> niesie decyzję o pierwszym planie z chwili <see cref="OnStop"/> (<c>0</c> dla zamknięcia).
    /// </summary>
    private sealed record PendingStop(string AppId, bool Restart, long TransitionId);

    /// <summary>
    /// Back wysłany do strony: <see cref="CmdId"/> koreluje odpowiedź, <see cref="TimerId"/> to termin, <see cref="TransitionId"/>
    /// to decyzja o pierwszym planie z chwili wysłania, a <see cref="Press"/> daje Action <c>home</c> dla Shell przy wyjściu.
    /// <see cref="AdoptionPending"/> is the flag of the <see cref="SendPageBack"/> that waits: a deadline then ends with <c>reason: adoptionPending</c> (AD-14).
    /// </summary>
    private sealed record PendingBack(long CmdId, string AppId, long TimerId, long TransitionId, ActionMessage Press, bool AdoptionPending);
}