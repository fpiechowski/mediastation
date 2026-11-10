using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Smoke;

/// <summary>Wynik przebiegu <c>--smoke</c> (AD-13): App zapisuje go jako jeden wpis <c>smokeReport</c> i kończy proces kodem <see cref="ExitCode"/>.</summary>
/// <param name="Steps">
/// Przebyte kroki w kolejności: <c>window</c>, <c>hello</c>, <c>profile</c>, <c>play</c>, <c>quality</c>, <c>pause</c>, <c>back</c>, <c>stop</c>;
/// <c>profile</c> jest tylko w przebiegu, w którym Netflix pokazał bramkę profilu (<see cref="ProfileGate"/> <c>shown</c>).
/// </param>
/// <param name="Failure">Pierwszy powód porażki przebiegu albo <c>null</c>.</param>
/// <param name="ErrorCode">Kod z <see cref="CommandFailed"/>; pierwszy, gdy zawiodły obie komendy.</param>
/// <param name="StopFailure">Powód porażki zamknięcia przeglądarki albo <c>null</c>.</param>
/// <param name="KeySystem">Ostatni znany system kluczy z faktu <c>media</c> albo <c>null</c>.</param>
/// <param name="MaxHeight">Największa wysokość obrazu z faktów <c>media</c> albo <c>null</c>, gdy żaden nie przyszedł.</param>
/// <param name="LastScreen">Ostatni ekran strony przed końcem przebiegu (nazwa z protokołu) albo <c>null</c>.</param>
/// <param name="ProfileGate">
/// <c>shown</c>, gdy przebieg wysłał OK na bramce profilu; <c>skipped</c>, gdy Netflix ją pominął (OK na innym ekranie nawigacji bez OK na bramce
/// albo <c>watch</c> bez kroku <c>profile</c>); <c>null</c>, gdy przebieg skończył się przed tą chwilą.
/// </param>
public sealed record SmokeReport(
    string AppId,
    ExitCode ExitCode,
    IReadOnlyList<string> Steps,
    string? Failure,
    ErrorCode? ErrorCode,
    string? StopFailure,
    string? KeySystem = null,
    int? MaxHeight = null,
    string? LastScreen = null,
    string? ProfileGate = null)
{
    public bool Passed => ExitCode == ExitCode.Ok;

    public IReadOnlyDictionary<string, object?> ToLogData() => new Dictionary<string, object?>
    {
        ["appId"] = AppId,
        ["passed"] = Passed,
        ["exitCode"] = (int)ExitCode,
        ["steps"] = Steps,
        ["failure"] = Failure,
        ["errorCode"] = ErrorCode is { } code ? JsonNamingPolicy.CamelCase.ConvertName(code.ToString()) : null,
        ["stopFailure"] = StopFailure,
        ["keySystem"] = KeySystem,
        ["maxHeight"] = MaxHeight,
        ["lastScreen"] = LastScreen,
        ["profileGate"] = ProfileGate,
    };
}

/// <summary>
/// Reakcja automatu: komendy do wykonania w tej kolejności, nowy termin budzenia (czas od startu przebiegu) albo <c>null</c>,
/// gdy termin się nie zmienia, i końcowy raport albo <c>null</c>.
/// </summary>
public sealed record SmokeFlowStep(IReadOnlyList<Command> Commands, TimeSpan? WakeAt, SmokeReport? Report);

/// <summary>
/// Czysty automat przebiegu <c>--smoke</c> (AD-3, AD-13, AD-14), bez I/O i bez zegara: App podaje bieżący czas od startu przebiegu,
/// a automat zwraca komendy i termin następnego budzenia (<see cref="Wake"/>). Przebieg działa jak pilot: na rozpoznanych ekranach
/// wysyła tylko <c>action{ok}</c> i <c>back</c>, bez zapisu pozycji i bez <c>pause</c> z kodu.
/// <para>Fazy:</para>
/// <list type="number">
/// <item><c>Starting</c>: do pary <see cref="PageHelloAccepted"/> i potwierdzenia startu, w dowolnej kolejności, w <see cref="HelloTimeout"/>.
/// <see cref="AppWindowAttached"/> daje <see cref="ActivateWindow"/>, bo zasłonięte okno ma <c>visibilityState=hidden</c>, a Netflix wtedy nie startuje (AD-1, AD-15).
/// Stop przed potwierdzeniem startu przerwałby <c>Page.navigate</c>. <see cref="PageSessionReady"/> nie jest dowodem: przychodzi też po reconnekcie bez <c>hello</c>.</item>
/// <item><c>Navigating</c>: OK co <see cref="ActionInterval"/> na <c>profiles</c>, <c>browse</c>, <c>modal</c> i <c>title</c>, najwyżej <see cref="MaxOksPerScreen"/> (6) na wizytę ekranu,
/// aż strona zgłosi <c>watch</c>, w <see cref="NavigateTimeout"/>. Krok <c>profile</c> to wyjście z bramki po OK. Netflix czasem pomija bramkę
/// (profil zapamiętany) i wraca nieprzewidywalnie po stronie Netflixa: ani sam restart, ani sesja przez <c>/watch</c> i <c>prepareClose</c>,
/// ani 35 min przerwy jej nie przywróciły (17 startów na UM760, 2026-11-05), więc przebieg bez bramki idzie tak samo, tylko bez kroku <c>profile</c>. Raport nazywa to polem <see cref="SmokeReport.ProfileGate"/>: <c>shown</c> po OK na <c>profiles</c>, inaczej
/// <c>skipped</c> po tiku OK na <c>browse</c>, <c>modal</c> albo <c>title</c> albo po <c>watch</c> bez kroku <c>profile</c>.</item>
/// <item><c>Watching</c>: <c>playing</c> i ostatni obraz ≥ <see cref="MinHeight"/> ze znanym systemem kluczy w <see cref="PlaybackTimeout"/>, potem OK.</item>
/// <item><c>Pausing</c>: <c>playback{paused}</c> po OK, do <see cref="PauseAttempts"/> prób po <see cref="PauseTimeout"/>.</item>
/// <item><c>Backing</c>: Back do <c>handled:false</c>; każda odpowiedź w <see cref="BackAnswerTimeout"/> musi mieć <c>handled == !root</c> ekranu z chwili wysłania,
/// a po <c>true</c> ekran musi się zmienić i ustać (<see cref="BackSettle"/>) w <see cref="BackLeaveTimeout"/>; najwyżej <see cref="MaxBacks"/>.</item>
/// <item><c>Closing</c>: przy końcu na ekranie <c>watch</c> (także pokazanym tam <c>limit</c> albo <c>error</c>), także po zaliczonym Back: <c>prepareClose</c> i stop po jego wyniku
/// albo po <see cref="PrepareCloseTimeout"/>, bo zamknięcie na <c>/watch</c> trzyma ekran planu (S2).</item>
/// <item><c>Stopping</c> daje raport po wyniku stopu albo po terminie; w <c>Done</c> wszystko jest ignorowane. W <c>Closing</c> i <c>Stopping</c> fakt
/// <c>media</c> uzupełnia tylko brakujący system kluczy.</item>
/// </list>
/// Przebieg ma jedną przeglądarkę: jeden start, a po nim zawsze jeden stop. Pierwszy powód porażki wygrywa, a krok liczy się raz. <see cref="ProcessExited"/>, <see cref="CdpLost"/>
/// i <see cref="PageVersionRejected"/> przed stopem dają stop bez <c>prepareClose</c>. Klasa nie jest bezpieczna wątkowo: używa jej tylko pętla runnera.
/// </summary>
/// <param name="appId">Aplikacja przebiegu.</param>
/// <param name="service"><c>service</c> z wpisu <c>apps.json</c>, z którym każde <c>hello</c> musi się zgadzać.</param>
/// <param name="stopTimeout">Termin wyniku stopu (<see cref="StopTimeout(int)"/>).</param>
public sealed class SmokeFlow(string appId, string service, TimeSpan stopTimeout)
{
    /// <summary>
    /// Termin <c>hello</c>: większy od domyślnych 15 s CDP i 20 s szukania okna, więc tamte porażki przychodzą jako
    /// <see cref="CommandFailed"/>, oraz od 45 s z <c>check-browserhost-tracer.ps1</c>.
    /// </summary>
    public static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Termin ekranu <c>watch</c> od wejścia w nawigację (para <c>hello</c> i potwierdzenie startu).</summary>
    public static readonly TimeSpan NavigateTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Odstęp OK w nawigacji: pierwszy po zmianie ekranu, potem co tyle samo.</summary>
    public static readonly TimeSpan ActionInterval = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The most OKs per visit of a screen; the next tick is <c>navigationStuck</c>. Six, not three: on a slow Netflix the cards of <c>/browse</c>
    /// are drawn late and the modal comes only after the <c>/graphql</c> reply, so three OKs ran out before the screen changed (ticket 12.1, 2026-11-09).
    /// The six OKs of one screen take 18 s of <see cref="NavigateTimeout"/>.
    /// </summary>
    public const int MaxOksPerScreen = 6;

    /// <summary>Termin odtwarzania i jakości od ekranu <c>watch</c>.</summary>
    public static readonly TimeSpan PlaybackTimeout = TimeSpan.FromSeconds(90);

    /// <summary>Najmniejsza wysokość obrazu, która zalicza krok <c>quality</c> (CAP-8: ≥ 1080p).</summary>
    public const int MinHeight = 1080;

    /// <summary>Termin <c>playback{paused}</c> po jednym OK.</summary>
    public static readonly TimeSpan PauseTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Najwięcej OK, którymi przebieg próbuje zatrzymać odtwarzanie.</summary>
    public const int PauseAttempts = 3;

    /// <summary>Termin odpowiedzi strony na jeden Back.</summary>
    public static readonly TimeSpan BackAnswerTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>Ekran po obsłużonym Back stoi tyle bez zmiany, zanim pójdzie następny Back.</summary>
    public static readonly TimeSpan BackSettle = TimeSpan.FromSeconds(1);

    /// <summary>Najdłuższe czekanie na inny ekran po <c>handled:true</c>.</summary>
    public static readonly TimeSpan BackLeaveTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Najwięcej Back bez <c>handled:false</c>; następny byłby <c>backLoop</c>.</summary>
    public const int MaxBacks = 4;

    /// <summary>Termin wyniku <c>prepareClose</c>; po nim stop i tak idzie.</summary>
    public static readonly TimeSpan PrepareCloseTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Dolna granica terminu stopu: host zamyka do 3 s + 5 s, a koniec procesu przed tym czasem przerwałby <c>KillTree</c>.</summary>
    private static readonly TimeSpan MinStopTimeout = TimeSpan.FromSeconds(10);

    private const long StartCmdId = 1;
    private const long StopCmdId = 2;
    private const long ActivateCmdId = 3;
    private const long FirstPageCmdId = 4;

    private const string WindowStep = "window";
    private const string HelloStep = "hello";
    private const string ProfileStep = "profile";
    private const string PlayStep = "play";
    private const string QualityStep = "quality";
    private const string PauseStep = "pause";
    private const string BackStep = "back";
    private const string StopStep = "stop";

    private static readonly SmokeFlowStep Nothing = new([], null, null);

    private readonly List<string> _steps = [];
    private Phase _phase = Phase.Starting;
    private bool _helloAccepted;
    private bool _startCompleted;
    private bool _windowActivated;
    private string? _failure;
    private ErrorCode? _errorCode;
    private long _nextCmdId = FirstPageCmdId;

    private TimeSpan _wakeAt;
    private TimeSpan? _announcedWakeAt;

    private PageScreen? _screen;
    private TimeSpan _screenChangedAt;

    /// <summary>Strona jest na adresie odtwarzania: ostatni ekran to <c>watch</c> albo pokazane po nim <c>limit</c> lub <c>error</c>.</summary>
    private bool _onWatch;

    private PagePlaybackState? _playbackState;
    private PageMedia? _media;
    private int? _maxHeight;
    private string? _keySystem;

    private TimeSpan _phaseDeadline;
    private TimeSpan _nextTick;
    private int _oksOnScreen;
    private bool _okOnProfiles;

    /// <summary>Nawigacja poszła dalej bez OK na bramce: tik OK na innym ekranie albo <c>watch</c> bez kroku <c>profile</c>.</summary>
    private bool _gateSkipped;

    private int _pauseAttempts;

    private int _backs;
    private long _backCmdId;
    private PageScreen? _backScreen;
    private bool _backAnswered;
    private TimeSpan? _settleAt;

    private long _closeCmdId;

    private enum Phase
    {
        Starting,
        Navigating,
        Watching,
        Pausing,
        Backing,
        Closing,
        Stopping,
        Done,
    }

    /// <summary>Termin stopu z <c>stoppingTimeout</c> configu, nie krótszy niż budżet zamknięcia hosta.</summary>
    public static TimeSpan StopTimeout(int stoppingTimeoutSeconds)
    {
        var configured = TimeSpan.FromSeconds(stoppingTimeoutSeconds);
        return configured > MinStopTimeout ? configured : MinStopTimeout;
    }

    /// <summary>Raport odrzucenia przed startem przeglądarki albo <c>null</c>, gdy <paramref name="appId"/> to aplikacja <c>web</c>.</summary>
    public static SmokeReport? Reject(AppsConfig apps, string appId)
    {
        ArgumentNullException.ThrowIfNull(apps);

        return apps.Apps.FirstOrDefault(app => app.Id == appId) switch
        {
            null => Failed(appId, "unknownApp", ExitCode.SmokeFailed),
            WebApp => null,
            _ => Failed(appId, "notWebApp", ExitCode.SmokeFailed),
        };
    }

    /// <summary>Raport przebiegu, który nie doszedł do startu przez zły config.</summary>
    public static SmokeReport ConfigInvalid(string appId) => Failed(appId, "configInvalid", ExitCode.ConfigInvalid);

    /// <summary>Raport przebiegu przerwanego nieoczekiwanym wyjątkiem w App.</summary>
    public static SmokeReport Unexpected(string appId) => Failed(appId, "unexpected", ExitCode.SmokeFailed);

    /// <summary>Start przebiegu w chwili <paramref name="now"/>: <see cref="StartApp"/> i termin <c>hello</c>.</summary>
    public SmokeFlowStep Begin(TimeSpan now)
    {
        _wakeAt = now + HelloTimeout;
        return Emit(new StartApp(StartCmdId, appId));
    }

    /// <summary>Fakt hosta albo WindowManagera w chwili <paramref name="now"/>; obce i spóźnione fakty nic nie zmieniają.</summary>
    public SmokeFlowStep Handle(IOrchestratorMessage message, TimeSpan now)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (_phase is Phase.Done)
        {
            return Nothing;
        }

        if (_phase is Phase.Stopping)
        {
            return HandleStopping(message);
        }

        if (_phase is Phase.Closing)
        {
            return HandleClosing(message, now);
        }

        switch (message)
        {
            case ProcessExited exited when exited.AppId == appId:
                return Fail("processExited", now, prepareClose: false);
            case CdpLost lost when lost.AppId == appId:
                return Fail("cdpLost", now, prepareClose: false);
            case PageVersionRejected rejected when rejected.AppId == appId:
                return Fail("pageVersionRejected", now, prepareClose: false);
            case PageHelloAccepted accepted when accepted.AppId == appId:
                return OnHello(accepted.Hello, now);
            case PageScreenReported reported when reported.AppId == appId:
                return OnScreen(reported.Screen, now);
            case PageMediaReported reported when reported.AppId == appId:
                OnMedia(reported.Media);
                return _phase is Phase.Watching ? CheckWatching(now) : Nothing;
            case PagePlaybackReported reported when reported.AppId == appId:
                return OnPlayback(reported.Playback.State, now);
            case PageBackAnswered answered when answered.AppId == appId:
                return _phase is Phase.Backing ? OnBackAnswered(answered, now) : Nothing;
        }

        return _phase is Phase.Starting ? HandleStarting(message, now) : Nothing;
    }

    /// <summary>
    /// Minął termin zwrócony w <see cref="SmokeFlowStep.WakeAt"/>; wczesne budzenie zwraca ten sam termin. Krok bez raportu zawsze niesie termin,
    /// więc runner wie, kiedy obudzić automat ponownie.
    /// </summary>
    public SmokeFlowStep Wake(TimeSpan now)
    {
        var step = _phase switch
        {
            Phase.Starting when now >= _wakeAt => Fail(_helloAccepted ? "startTimeout" : "helloTimeout", now),
            Phase.Navigating => WakeNavigating(now),
            Phase.Watching when now >= _phaseDeadline => Fail(WatchingFailure(), now),
            Phase.Pausing when now >= _phaseDeadline => RetryPause(now),
            Phase.Backing => WakeBacking(now),
            Phase.Closing when now >= _phaseDeadline => BeginStop(now),
            Phase.Stopping when now >= _wakeAt => Finish("stopTimeout"),
            Phase.Done => Nothing,
            _ => Nothing,
        };

        return step.Report is null && step.WakeAt is null && _phase is not Phase.Done ? step with { WakeAt = _wakeAt } : step;
    }

    // ── Starting ──────────────────────────────────────────────────────────────

    private SmokeFlowStep HandleStarting(IOrchestratorMessage message, TimeSpan now)
    {
        switch (message)
        {
            case AppWindowAttached attached when attached.AppId == appId:
                AddStep(WindowStep);
                if (_windowActivated)
                {
                    return Nothing;
                }

                _windowActivated = true;
                return Emit(new ActivateWindow(ActivateCmdId, attached.Hwnd));
            case CommandCompleted completed when completed.CmdId == StartCmdId:
                _startCompleted = true;
                return NavigateWhenStartedAndGreeted(now);
            case CommandFailed failed when failed.CmdId == StartCmdId:
                _errorCode = failed.ErrorCode;
                return Fail("commandFailed", now);
            default:
                return Nothing;
        }
    }

    /// <summary>Każde <c>hello</c>, także nowego dokumentu po wyborze profilu, ocenia się tak samo; krok <c>hello</c> liczy się raz.</summary>
    private SmokeFlowStep OnHello(PageHello hello, TimeSpan now)
    {
        if (hello.Webdriver)
        {
            return Fail("webdriverDetected", now);
        }

        if (hello.Service != service)
        {
            return Fail("serviceMismatch", now);
        }

        if (_phase is not Phase.Starting)
        {
            return Nothing;
        }

        AddStep(HelloStep);
        _helloAccepted = true;
        return NavigateWhenStartedAndGreeted(now);
    }

    private SmokeFlowStep NavigateWhenStartedAndGreeted(TimeSpan now)
    {
        if (!_helloAccepted || !_startCompleted)
        {
            return Nothing;
        }

        _phase = Phase.Navigating;
        _phaseDeadline = now + NavigateTimeout;
        _nextTick = _screenChangedAt + ActionInterval;
        _oksOnScreen = 0;

        // Ekran zgłoszony między `hello` a potwierdzeniem startu liczy się od chwili zgłoszenia.
        return _screen is { } screen ? OnNavigationScreen(screen, now) : ScheduleNavigation();
    }

    // ── Fakty strony ──────────────────────────────────────────────────────────

    private SmokeFlowStep OnScreen(PageScreen screen, TimeSpan now)
    {
        if (screen == _screen)
        {
            return Nothing;
        }

        _screen = screen;
        _screenChangedAt = now;
        _onWatch = screen.Name switch
        {
            PageScreenName.Watch => true,
            PageScreenName.Limit or PageScreenName.Error => _onWatch,
            _ => false,
        };

        if (screen.Name == PageScreenName.Limit && _helloAccepted)
        {
            return Fail("limit", now);
        }

        return _phase switch
        {
            Phase.Navigating => OnNavigationScreen(screen, now),
            Phase.Backing => OnBackingScreen(),
            _ => Nothing,
        };
    }

    private void OnMedia(PageMedia media)
    {
        _media = media;
        _maxHeight = _maxHeight is { } max ? Math.Max(max, media.Height) : media.Height;
        if (media.KeySystem is { } keySystem)
        {
            _keySystem = keySystem;
        }
    }

    private SmokeFlowStep OnPlayback(PagePlaybackState state, TimeSpan now)
    {
        _playbackState = state;
        switch (_phase)
        {
            case Phase.Watching or Phase.Pausing when state == PagePlaybackState.Error:
                return Fail("playbackError", now);
            case Phase.Watching:
                return CheckWatching(now);
            case Phase.Pausing when state == PagePlaybackState.Paused:
                AddStep(PauseStep);
                _phase = Phase.Backing;
                return SendBack(now);
            default:
                return Nothing;
        }
    }

    // ── Navigating ────────────────────────────────────────────────────────────

    private SmokeFlowStep OnNavigationScreen(PageScreen screen, TimeSpan now)
    {
        _oksOnScreen = 0;
        _nextTick = _screenChangedAt + ActionInterval;

        if (_okOnProfiles && screen.Name is not (PageScreenName.Profiles or PageScreenName.Error or PageScreenName.Limit))
        {
            AddStep(ProfileStep);
        }

        switch (screen.Name)
        {
            case PageScreenName.Limit:
                return Fail("limit", now);
            case PageScreenName.Search:
                return Fail("unexpectedScreen", now);
            case PageScreenName.Watch:
                _gateSkipped |= !_steps.Contains(ProfileStep);
                return BeginWatching(now);
            default:
                return ScheduleNavigation();
        }
    }

    private SmokeFlowStep WakeNavigating(TimeSpan now)
    {
        if (now >= _phaseDeadline)
        {
            return Fail(_screen?.Name == PageScreenName.Error ? "errorScreen" : "navigationTimeout", now);
        }

        if (_screen is not { } screen || !IsOkScreen(screen.Name) || now < _nextTick)
        {
            return ScheduleNavigation();
        }

        if (_oksOnScreen >= MaxOksPerScreen)
        {
            return Fail("navigationStuck", now);
        }

        // The tick comes 3 s after the screen settled, so a passing `browse` before the gate does not get it. A missing gate
        // changes only the report: the OK goes as usual, and the run has no `profile` step. What each OK hit is in the host's
        // `pageActionResult` entry, not here: the flow only counts OKs per screen.
        _oksOnScreen++;
        _okOnProfiles |= screen.Name == PageScreenName.Profiles;
        _gateSkipped |= !_okOnProfiles;
        _nextTick = now + ActionInterval;
        SetNavigationWake();
        return Emit(Ok());
    }

    private SmokeFlowStep ScheduleNavigation()
    {
        SetNavigationWake();
        return Emit();
    }

    /// <summary>Tik tylko na ekranie, który dostaje OK; na <c>error</c> i bez ekranu automat czeka na termin.</summary>
    private void SetNavigationWake() =>
        _wakeAt = _screen is { } screen && IsOkScreen(screen.Name) && _nextTick < _phaseDeadline ? _nextTick : _phaseDeadline;

    private static bool IsOkScreen(PageScreenName name) =>
        name is PageScreenName.Profiles or PageScreenName.Browse or PageScreenName.Modal or PageScreenName.Title;

    // ── Watching i Pausing ────────────────────────────────────────────────────

    private SmokeFlowStep BeginWatching(TimeSpan now)
    {
        _phase = Phase.Watching;
        _phaseDeadline = now + PlaybackTimeout;
        _wakeAt = _phaseDeadline;
        var step = CheckWatching(now);
        return step.WakeAt is null && step.Report is null ? step with { WakeAt = Announce() } : step;
    }

    private SmokeFlowStep CheckWatching(TimeSpan now)
    {
        if (_playbackState != PagePlaybackState.Playing)
        {
            return Nothing;
        }

        AddStep(PlayStep);
        if (_media is not { Height: >= MinHeight } || _keySystem is null)
        {
            return Nothing;
        }

        AddStep(QualityStep);
        _phase = Phase.Pausing;
        _pauseAttempts = 1;
        _phaseDeadline = now + PauseTimeout;
        _wakeAt = _phaseDeadline;
        return Emit(Ok());
    }

    private string WatchingFailure()
    {
        if (!_steps.Contains(PlayStep))
        {
            return "playbackTimeout";
        }

        // Te same dane co bramka `quality`: wysokość z ostatniego `media`, system kluczy ostatni niepusty.
        return (_media?.Height ?? 0) < MinHeight ? "resolutionTooLow" : "keySystemUnknown";
    }

    private SmokeFlowStep RetryPause(TimeSpan now)
    {
        if (_pauseAttempts >= PauseAttempts)
        {
            return Fail("pauseTimeout", now);
        }

        _pauseAttempts++;
        _phaseDeadline = now + PauseTimeout;
        _wakeAt = _phaseDeadline;
        return Emit(Ok());
    }

    // ── Backing ───────────────────────────────────────────────────────────────

    private SmokeFlowStep SendBack(TimeSpan now)
    {
        if (_backs >= MaxBacks)
        {
            return Fail("backLoop", now);
        }

        _backs++;
        _backCmdId = _nextCmdId++;
        _backScreen = _screen;
        _backAnswered = false;
        _settleAt = null;
        _phaseDeadline = now + BackAnswerTimeout;
        _wakeAt = _phaseDeadline;
        return Emit(new SendPageBack(_backCmdId, appId, AdoptionPending: false));
    }

    private SmokeFlowStep OnBackAnswered(PageBackAnswered answered, TimeSpan now)
    {
        if (answered.CmdId != _backCmdId || _backAnswered)
        {
            return Nothing;
        }

        _backAnswered = true;
        if (answered.Handled == (_backScreen?.Root ?? true))
        {
            return Fail("backRuleViolated", now);
        }

        if (!answered.Handled)
        {
            AddStep(BackStep);
            return _onWatch ? BeginClosing(now) : BeginStop(now);
        }

        _phaseDeadline = now + BackLeaveTimeout;
        _settleAt = _screen != _backScreen ? _screenChangedAt + BackSettle : null;
        return ScheduleBacking();
    }

    private SmokeFlowStep OnBackingScreen()
    {
        if (!_backAnswered)
        {
            return Nothing;
        }

        _settleAt = _screen != _backScreen ? _screenChangedAt + BackSettle : null;
        return ScheduleBacking();
    }

    private SmokeFlowStep WakeBacking(TimeSpan now)
    {
        if (!_backAnswered)
        {
            return now >= _phaseDeadline ? Fail("backTimeout", now) : Nothing;
        }

        if (_settleAt is { } settleAt && now >= settleAt)
        {
            return SendBack(now);
        }

        if (now < _phaseDeadline)
        {
            return Nothing;
        }

        return _screen != _backScreen ? SendBack(now) : Fail("backDidNotLeave", now);
    }

    private SmokeFlowStep ScheduleBacking()
    {
        _wakeAt = _settleAt is { } settleAt && settleAt < _phaseDeadline ? settleAt : _phaseDeadline;
        return Emit();
    }

    // ── Koniec: Closing, Stopping ─────────────────────────────────────────────

    /// <summary>Pierwszy powód wygrywa. Na adresie odtwarzania stop poprzedza <c>prepareClose</c>, chyba że przeglądarka padła.</summary>
    private SmokeFlowStep Fail(string failure, TimeSpan now, bool prepareClose = true)
    {
        _failure ??= failure;
        return prepareClose && _onWatch ? BeginClosing(now) : BeginStop(now);
    }

    private SmokeFlowStep BeginClosing(TimeSpan now)
    {
        _phase = Phase.Closing;
        _closeCmdId = _nextCmdId++;
        _phaseDeadline = now + PrepareCloseTimeout;
        _wakeAt = _phaseDeadline;
        return Emit(new SendPagePrepareClose(_closeCmdId, appId, AppFailed: false, AdoptionPending: false));
    }

    /// <summary>Wynik <c>prepareClose</c> daje stop; przeglądarka, która padła w tej fazie, daje stop bez czekania, a już zapisany powód zostaje.</summary>
    private SmokeFlowStep HandleClosing(IOrchestratorMessage message, TimeSpan now)
    {
        switch (message)
        {
            case PageCloseReady ready when ready.AppId == appId && ready.CmdId == _closeCmdId:
                return BeginStop(now);
            case PagePrepareCloseDropped dropped when dropped.AppId == appId && dropped.CmdId == _closeCmdId:
                return BeginStop(now);
            case ProcessExited exited when exited.AppId == appId:
                return Fail("processExited", now, prepareClose: false);
            case CdpLost lost when lost.AppId == appId:
                return Fail("cdpLost", now, prepareClose: false);
            case PageVersionRejected rejected when rejected.AppId == appId:
                return Fail("pageVersionRejected", now, prepareClose: false);
            case PageMediaReported reported when reported.AppId == appId:
                FillKeySystem(reported.Media);
                return Nothing;
            default:
                return Nothing;
        }
    }

    /// <summary>Po porażce <c>media</c> nie zmienia już wysokości ani powodu; uzupełnia tylko system kluczy, którego raport nie zna (np. błąd DRM).</summary>
    private void FillKeySystem(PageMedia media) => _keySystem ??= media.KeySystem;

    private SmokeFlowStep BeginStop(TimeSpan now)
    {
        _phase = Phase.Stopping;
        _wakeAt = now + stopTimeout;
        return Emit(new StopApp(StopCmdId, appId));
    }

    private SmokeFlowStep HandleStopping(IOrchestratorMessage message)
    {
        switch (message)
        {
            case CommandCompleted completed when completed.CmdId == StopCmdId:
                AddStep(StopStep);
                return Finish(stopFailure: null);
            case CommandFailed failed when failed.CmdId == StopCmdId:
                _errorCode ??= failed.ErrorCode;
                return Finish("commandFailed");
            case PageMediaReported reported when reported.AppId == appId:
                FillKeySystem(reported.Media);
                return Nothing;
            default:
                return Nothing;
        }
    }

    private SmokeFlowStep Finish(string? stopFailure)
    {
        _phase = Phase.Done;
        var code = _failure is null && stopFailure is null ? ExitCode.Ok : ExitCode.SmokeFailed;
        var lastScreen = _screen is { } screen ? JsonNamingPolicy.CamelCase.ConvertName(screen.Name.ToString()) : null;
        return new SmokeFlowStep([], null, new SmokeReport(appId, code, _steps.ToArray(), _failure, _errorCode, stopFailure, _keySystem, _maxHeight, lastScreen, ProfileGateValue()));
    }

    /// <summary><c>shown</c> wygrywa z wcześniejszym <c>skipped</c>: bramka pokazana później w tym samym przebiegu też jest bramką.</summary>
    private string? ProfileGateValue() => _okOnProfiles ? "shown" : _gateSkipped ? "skipped" : null;

    // ── Pomocnicze ────────────────────────────────────────────────────────────

    private SendPageAction Ok() => new(_nextCmdId++, appId, PageActionKey.Ok, AdoptionPending: false);

    /// <summary>Krok z komendami i terminem, gdy ten zmienił się od poprzedniego kroku.</summary>
    private SmokeFlowStep Emit(params Command[] commands) => new(commands, Announce(), null);

    private TimeSpan? Announce()
    {
        if (_announcedWakeAt == _wakeAt)
        {
            return null;
        }

        _announcedWakeAt = _wakeAt;
        return _wakeAt;
    }

    private void AddStep(string step)
    {
        if (!_steps.Contains(step))
        {
            _steps.Add(step);
        }
    }

    private static SmokeReport Failed(string appId, string failure, ExitCode code) =>
        new(appId, code, [], failure, null, null);
}
