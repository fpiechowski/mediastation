using System;
using System.Collections.Generic;
using System.Globalization;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Input;

/// <summary>Zdarzenie klawiatury z hooka LL przeniesione do Core bez Win32 (AD-3, AD-8).</summary>
public enum KeyTransition
{
    Down,
    Up,
}

/// <summary>
/// Jedno zdarzenie klawiatury z hooka LL. <paramref name="VirtualKey"/> to kod VK, <paramref name="Injected"/>
/// odpowiada <c>LLKHF_INJECTED</c>, <paramref name="TimeMs"/> — polu <c>time</c> zdarzenia hooka,
/// <paramref name="Scan"/> — kod scan (surowy, czytany tylko przez kalibrację), a <paramref name="ExtraInfo"/> —
/// polu <c>dwExtraInfo</c> (znacznik własnego wstrzyknięcia, patrz <see cref="InjectionMarker"/>).
/// </summary>
public sealed record KeyStroke(
    int VirtualKey,
    KeyTransition Transition,
    bool Injected,
    long TimeMs,
    int Scan = 0,
    long ExtraInfo = 0);

/// <summary>
/// Migawka stanu pada XInput (indeks 0) z jednego odczytu: czas monotoniczny i przyciski wciśnięte w tej chwili.
/// <paramref name="Available"/> odróżnia „pad bez wciśniętych przycisków” (<c>true</c>, pusta lista) od braku
/// odczytu — brak pada albo błąd XInput (<c>false</c>); niedostępna migawka nie jest zwolnieniem przycisków (AD-8).
/// </summary>
public sealed record GamepadSnapshot(long TimeMs, IReadOnlyList<GamepadButton> Buttons, bool Available = true);

/// <summary>
/// Raport HID Consumer (np. pilot na donglu) z Raw Input; <paramref name="DevicePath"/> to ścieżka urządzenia,
/// a <paramref name="UsagePage"/>/<paramref name="Usage"/> — surowe pola raportu używane do korelacji i kalibracji.
/// </summary>
public sealed record HidConsumerReport(string DevicePath, long TimeMs, int UsagePage, int Usage);

/// <summary>
/// Zdarzenie klawiatury z Raw Input (<c>WM_INPUT</c>); polityka używa tylko <paramref name="DevicePath"/> i czasu,
/// a surowe <paramref name="VirtualKey"/>/<paramref name="Scan"/>/<paramref name="Down"/> czyta wyłącznie kalibracja.
/// </summary>
public sealed record RawKeyboardInput(string DevicePath, long TimeMs, int VirtualKey, int Scan, bool Down);

/// <summary>Decyzja polityki dla jednego zdarzenia: czy połknąć klawisz i jakie Actions dostarczyć.</summary>
public sealed record InputDecision(bool Swallow, IReadOnlyList<ActionMessage> Actions);

/// <summary>
/// Czysta polityka wejścia (AD-8): zamienia zdarzenia platformy na decyzję o połknięciu i Actions.
/// Połknięcie i <c>kind</c> zapadają po samym VK ze scalonego mapowania wszystkich urządzeń z <c>input.json</c>,
/// bo hook LL działa przed <c>WM_INPUT</c>, a połknięty klawisz może nie dojść do Raw Input. <c>source</c> pochodzi
/// z korelacji w oknie <see cref="CorrelationWindowMs"/>. Jedno naciśnięcie daje jedną Action, a strzałka trzymana
/// dostaje <c>repeat</c> co <c>timing.repeatIntervalMs</c> po <c>timing.repeatDelayMs</c> (tylko Up|Down|Left|Right)
/// aż do key-up albo do <see cref="MaxRepeatHoldMs"/>. OK w trybie <see cref="InputMode.Shell"/> i
/// <see cref="InputMode.Osk"/> dostaje <c>press</c> na key-up przed progiem albo samo <c>long</c> po progu
/// (in <c>osk</c> the held OK also gets a <c>repeat</c> every <c>timing.repeatIntervalMs</c> after its <c>long</c>, until the key-up: AD-8, "Przytrzymanie w `osk`",
/// ticket 8.16; the policy knows the mode, <see cref="InputHolds"/> arms the grid when the <c>long</c> is emitted),
/// a wiersz <c>app</c> + <c>moonlight</c>/<c>native</c> przepuszcza D-pad i OK bez Actions. Decyzja zapada na
/// key-down i rządzi key-upem oraz autorepeatem, także po zmianie trybu w trakcie trzymania.
/// Home from the hook (keyboard and <c>remote</c>) follows the same hold rule in every mode but gets no <c>repeat</c> (AD-8, "Długi Home = klawisz Windows"):
/// <c>press</c> on the key-up before the threshold, <c>long</c> after it. The Orchestrator turns that <c>long</c> into the Windows key.
/// <c>gamepadHome</c> stays one <c>home</c> per full combination, with no <c>long</c>.
/// Pad (XInput) używa tej samej siatki <c>repeat</c>/<c>long</c>, ale nie ma połknięcia: wiersz AD-8 decyduje
/// wyłącznie o tym, czy przycisk daje Actions, a kombinacja <see cref="InputConfig.GamepadHome"/> daje jedno
/// <c>home</c> na pełne złożenie. Czas płynie wyłącznie przez wstrzyknięty <see cref="TimeProvider"/> (AD-14).
/// Zdarzenie ze <see cref="InjectionMarker.MediaStation"/> w <c>dwExtraInfo</c> nie daje Actions i nie jest połknięte,
/// bo to własne wstrzyknięcie MediaStation wracające z hooka, a nie naciśnięcie użytkownika.
/// Bramka foreground (AD-8): gdy wstrzyknięta <see cref="IForegroundProbe"/> mówi, że na pierwszym planie jest obce okno,
/// klawisz przechodzi bez Actions i pad nie daje Actions (także <c>gamepadHome</c>); wyjątkiem jest Home z urządzenia
/// <c>remote</c>. Decyzja zapada na key-down i rządzi key-upem. Bez sondy polityka zakłada okno MediaStation.
/// Wskaźnik nie jest połykany w żadnym trybie (AD-8), by fizyczna mysz zawsze działała; wyjątkiem jest klik poza
/// prostokątem <c>ClipCursor</c> w <c>osk</c>. Mysz nigdy nie daje Actions.
/// Typ nie jest wątkowo bezpieczny: App woła go z jednego wątku Input (callback hooka i timer na tym samym
/// wątku).
/// </summary>
public sealed class InputPolicy : IInputTarget
{
    /// <summary>Okno korelacji raportu urządzenia z klawiszem; okno jest jednostronne (raport przed klawiszem).</summary>
    public const int CorrelationWindowMs = 50;

    /// <summary>
    /// Okno scalania Home z klawiatury (hook LL): drugi key-down Home w tym czasie od key-downu, który zaczął poprzednie
    /// naciśnięcie (powtórzony sygnał, drugi VK tego samego naciśnięcia, echo), nie daje Action ani terminu <c>long</c>,
    /// a jego key-up też nic nie daje (AD-8). Okno liczy od key-downu do key-downu, bo <c>press</c> przychodzi dopiero na key-up.
    /// Człowiek nie wciska Home dwa razy szybciej; klawisz zostaje połknięty jak zwykle.
    /// </summary>
    public const int HomeCoalesceMs = 250;

    private const int HidConsumerUsagePage = 0x0C;
    private const int RemoteHomeUsage = 0x0223;
    private const int RemoteBackUsage = 0x0224;
    private const int BrowserBackVirtualKey = 0xA6;
    private const int BrowserHomeVirtualKey = 0xAC;

    /// <summary>
    /// Upper bound of holding a key: after it the repeat grid ends without emission, because the key-up may be lost
    /// (secure desktop, UAC, unplugged keyboard, removed hook), and a key-down older than this bound starts a new
    /// press (also for an arrow and for OK with a waiting long).
    /// </summary>
    public const int MaxRepeatHoldMs = 60_000;

    /// <summary>
    /// How long a held keyboard entry may see no hook event before the hook watchdog counts it as lost (DW-6). A really held key
    /// gives system autorepeat every 400 ms at the slowest (the longest repeat delay is 1000 ms), so 3 s without an event means
    /// a lost key-up or a lost hook. Held keys of the checks (about 1.3 s, injected, no autorepeat) stay below it.
    /// </summary>
    public const int HookSilenceMs = 3000;

    private static readonly IReadOnlyList<ActionMessage> NoActions = Array.Empty<ActionMessage>();
    internal static readonly InputDecision PassDecision = new(false, NoActions);

    private readonly InputRoutingState _routing;
    private readonly IForegroundProbe? _foreground;
    private readonly InputHolds _holds;
    private readonly GamepadPolicy _gamepad;
    private readonly Dictionary<int, ActionKind> _kinds = [];
    private readonly List<(string Signature, ActionSource Source)> _devices = [];
    private long? _lastKeyHomeMs;
    private RemoteEvidence? _pendingRemoteEvidence;
    private readonly Dictionary<string, HashSet<int>> _hidKeyboardUsages = [];
    private readonly Dictionary<string, HidHeld> _hidHeld = [];
    private readonly HashSet<PointerButton> _swallowedButtons = [];

    /// <param name="config">Config wejścia; mapowanie jest scalane ze wszystkich urządzeń, pierwsze wygrywa.</param>
    /// <param name="time">Zegar terminów long-press i repeat (AD-14).</param>
    /// <param name="routing">Współdzielona kopia routingu (Orchestrator pisze, wątek Input czyta).</param>
    /// <param name="foreground">
    /// Bramka foreground (AD-8): klawiatura i pad działają tylko nad oknem MediaStation. Bez sondy polityka
    /// zachowuje się, jakby okno MediaStation było zawsze na wierzchu.
    /// </param>
    public InputPolicy(
        InputConfig config,
        TimeProvider time,
        InputRoutingState routing,
        IForegroundProbe? foreground = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(routing);

        _routing = routing;
        _foreground = foreground;
        _holds = new InputHolds(
            time,
            config.Timing.LongPressMs,
            config.Timing.RepeatDelayMs,
            config.Timing.RepeatIntervalMs);

        foreach (var device in config.Devices)
        {
            if (device is null)
            {
                continue;
            }

            foreach (var (key, kind) in device.Keys)
            {
                if (TryParseVirtualKey(key, out var virtualKey))
                {
                    _kinds.TryAdd(virtualKey, kind);
                }
            }

            if (!string.IsNullOrWhiteSpace(device.Signature))
            {
                _devices.Add((device.Signature, device.Source));

                if (device.Source == ActionSource.Remote
                    && device.Signature != InputDevice.WildcardSignature
                    && device.Hid is { } hid)
                {
                    foreach (var (hidKey, hidKind) in hid)
                    {
                        if (hidKind == ActionKind.Keyboard
                            && TryParseHidKey(hidKey, out var page, out var usage)
                            && page == HidConsumerUsagePage)
                        {
                            if (!_hidKeyboardUsages.TryGetValue(device.Signature, out var set))
                            {
                                _hidKeyboardUsages[device.Signature] = set = [];
                            }

                            set.Add(usage);
                        }
                    }
                }
            }
        }

        _gamepad = new GamepadPolicy(config, routing, _holds, IsForeign);
    }

    /// <summary>Najbliższy termin: próg long-press albo najbliższy <c>repeat</c>; <c>null</c>, gdy nic nie czeka.</summary>
    public DateTimeOffset? NextDeadline => _holds.NextDeadline;

    /// <summary>
    /// Jedyna decyzja o połknięciu i Actions dla zdarzenia hooka. Autorepeat systemu (drugi key-down bez key-up)
    /// idzie za decyzją key-down: połknięty jest połykany bez Actions i bez przesunięcia terminu repeat,
    /// a przepuszczony zostaje przepuszczony. Key-up nieznanego VK nie jest połykany. This also holds for an arrow whose
    /// repeat grid has already ended; a key-down older than <see cref="MaxRepeatHoldMs"/> from the previous key-down
    /// of the same VK starts a new press.
    /// </summary>
    public InputDecision OnKey(KeyStroke key)
    {
        ArgumentNullException.ThrowIfNull(key);

        // Własne wstrzyknięcie nie jest naciśnięciem: nie może uzbroić terminu `long`, wpisu trzymania ani zamknąć
        // cudzego trzymania, a klawisz zostaje przepuszczony. `LLKHF_INJECTED` bez znacznika nadal mapuje się normalnie.
        if (InjectionMarker.IsOurs(key.ExtraInfo))
        {
            return PassDecision;
        }

        if (!_kinds.TryGetValue(key.VirtualKey, out var kind))
        {
            return PassDecision;
        }

        // One read of the copy per event: the whole decision comes from the same row (AD-8). The grid is brought in line
        // with the mode first, so a hold started in the previous mode has lost its repeat grid and long press by now.
        var routing = _routing.Current;
        _holds.SyncMode(routing.Mode);

        var id = HeldId.ForKeyboard(key.VirtualKey);
        if (key.Transition == KeyTransition.Down)
        {
            if (_holds.TryGet(id, out var autorepeat))
            {
                // A lost key-up must not trap the VK forever: an entry older than MaxRepeatHoldMs is stale, whatever it
                // holds (a swallowed arrow, a waiting long, a passed key), so this key-down starts a new press and
                // frees the long that waited for the old one. A really held key gives one Action per MaxRepeatHoldMs.
                if (!InputHolds.IsStale(autorepeat, key.TimeMs))
                {
                    // The autorepeat is a hook event: it shows the hook still delivers for this held key (DW-6).
                    _holds.Touch(id);
                    return new InputDecision(autorepeat.Swallow, NoActions);
                }

                _holds.Release(id, out _, out _);
            }

            var source = ResolveSource(key);

            // Bramka foreground (AD-8): nad obcym oknem klawisz przechodzi bez Actions, a wpis w `_held` pamięta
            // decyzję do key-upu i autorepeatu. Jedyny wyjątek to Home z urządzenia `remote`.
            var swallow = (!IsForeign() || (kind == ActionKind.Home && source == ActionSource.Remote))
                && ShouldSwallow(kind, routing);
            _holds.Begin(id, kind, source, key.TimeMs, swallow);

            if (!swallow)
            {
                return PassDecision;
            }

            if (kind == ActionKind.Home)
            {
                // Home from the hook is held like OK in shell (AD-8, "Długi Home = klawisz Windows"): press on the key-up before the
                // threshold, long after it, in every mode. The window counts from key-down to key-down; a key-down inside it is swallowed
                // with no Action and no deadline, so its key-up gives nothing either.
                if (_lastKeyHomeMs is { } lastHome && key.TimeMs - lastHome is >= 0 and < HomeCoalesceMs)
                {
                    return new InputDecision(true, NoActions);
                }

                _lastKeyHomeMs = key.TimeMs;

                // One long deadline: while another key's long waits, Home gets press at once and no long.
                return _holds.TryArmLong(id, kind, source, key.TimeMs)
                    ? new InputDecision(true, NoActions)
                    : new InputDecision(true, [new ActionMessage(kind, ActionPhase.Press, source, key.TimeMs)]);
            }

            if (RequiresLongPress(kind, routing))
            {
                // One long deadline (AD-8): a second OK held in parallel gets press at once.
                return _holds.TryArmLong(id, kind, source, key.TimeMs)
                    ? new InputDecision(true, NoActions)
                    : new InputDecision(true, [new ActionMessage(kind, ActionPhase.Press, source, key.TimeMs)]);
            }

            return new InputDecision(true, [new ActionMessage(kind, ActionPhase.Press, source, key.TimeMs)]);
        }

        if (_holds.Release(id, out var held, out var longPress))
        {
            return longPress is { } pending
                ? new InputDecision(held.Swallow, [new ActionMessage(kind, ActionPhase.Press, pending.Source, key.TimeMs)])
                : new InputDecision(held.Swallow, NoActions);
        }

        // Key-up bez key-down (np. hook startował w trakcie trzymania) rozstrzyga bieżący wiersz kopii i bramka foreground.
        return new InputDecision(!IsForeign() && ShouldSwallow(kind, routing), NoActions);
    }

    /// <summary>
    /// Whether a keyboard entry has seen no hook event for longer than <see cref="HookSilenceMs"/>: the hook watchdog's
    /// signal of a lost key-up or a lost hook (DW-6). Gamepad entries do not count.
    /// </summary>
    public bool IsKeyboardHoldSilent(DateTimeOffset now) => _holds.HasSilentKeyboard(now, HookSilenceMs);

    /// <summary>
    /// Forgets what the hook told the policy: the keyboard entries, the <c>long</c> that waits for one of them and the
    /// swallowed pointer buttons end without any Action (DW-6). The caller registers the hooks again, and the key-ups of
    /// the old registration may be lost, so a held VK must not stay trapped. Gamepad entries and the HID state stay: they do not
    /// come from the hook.
    /// </summary>
    public void ResetHookState()
    {
        _holds.DropKeyboard();
        _swallowedButtons.Clear();
    }

    /// <summary>
    /// Migawka pada: krawędź naciśnięcia każdego zmapowanego przycisku daje jedną Action, a trzymanie prowadzi
    /// siatkę <c>repeat</c> (D-pad) albo termin <c>long</c> (OK) tak jak klawiatura. Kombinacja
    /// <see cref="InputConfig.GamepadHome"/> daje dokładnie jedno <c>home</c> na pełne złożenie; przerwanie
    /// kombinacji uzbraja kolejne. Decyzja zawsze <c>Swallow=false</c>: XInput jest tylko odpytywany, więc
    /// aplikacja i tak widzi przyciski, a wiersz AD-8 decyduje wyłącznie o zestawie Actions.
    /// </summary>
    public InputDecision OnGamepad(GamepadSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return _gamepad.Decide(snapshot);
    }

    /// <summary>
    /// Buforuje wyłącznie pilotowy Consumer usage Home lub Back. Atrybucję <c>remote</c> może dostać tylko
    /// wstrzyknięty Browser Home/Back VK o zgodnej parze usage, w ciągu 50 ms. Każdy nowy raport zastępuje
    /// poprzednie świadectwo, a pierwsze Home/Back naciśnięcie próbuje je zużyć.
    /// </summary>
    public InputDecision OnHidConsumer(HidConsumerReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        _pendingRemoteEvidence = null;
        var device = MatchDevice(report.DevicePath, includeWildcard: false);

        if (device is not { } matched || matched.Source != ActionSource.Remote)
        {
            return PassDecision;
        }

        if (report.UsagePage == HidConsumerUsagePage
            && report.Usage is RemoteHomeUsage or RemoteBackUsage)
        {
            _pendingRemoteEvidence = new RemoteEvidence(report.TimeMs, report.Usage);
        }

        if (report.UsagePage != HidConsumerUsagePage)
        {
            return PassDecision;
        }

        // Usage 0 to zwolnienie przycisku (konwencja HID Consumer): kolejne naciśnięcie znów daje Action.
        if (report.Usage == 0)
        {
            _hidHeld.Remove(matched.Signature);
            return PassDecision;
        }

        // Ten sam usage bez zwolnienia to trzymanie (brak repeat/long); nieświeży wpis (zgubione zwolnienie)
        // starszy niż MaxRepeatHoldMs zaczyna nowe naciśnięcie. Inny usage kończy poprzednie trzymanie.
        if (_hidHeld.TryGetValue(matched.Signature, out var held)
            && held.Usage == report.Usage
            && report.TimeMs - held.TimeMs <= MaxRepeatHoldMs)
        {
            // ĹšwieĹĽoĹ›Ä‡ liczona od ostatniego raportu: trzymany przycisk z ciÄ…gĹ‚ymi raportami nie startuje nowego naciĹ›niÄ™cia.
            _hidHeld[matched.Signature] = held with { TimeMs = report.TimeMs };
            return PassDecision;
        }

        _hidHeld[matched.Signature] = new HidHeld(report.Usage, report.TimeMs);

        if (!_hidKeyboardUsages.TryGetValue(matched.Signature, out var usages)
            || !usages.Contains(report.Usage)
            || IsForeign())
        {
            return PassDecision;
        }

        return new InputDecision(
            false,
            [new ActionMessage(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Remote, report.TimeMs)]);
    }

    /// <summary>
    /// Zdarzenie wskaźnika z hooka myszy: jedno odczytanie kopii routingu na zdarzenie. Wskaźnik nie jest połykany
    /// w żadnym trybie (AD-8): hook LL nie rozróżnia urządzeń, a fizyczna mysz musi zawsze działać (wyjście
    /// awaryjne), więc <see cref="PointerPolicy"/> jest tylko podpowiedzią widoczności kursora dla Shella.
    /// The only exception is a click outside the keyboard window in the <c>osk</c> mode: outside the clip rectangle, because a cursor confined by
    /// <c>ClipCursor</c> would not let it reach the area under the keyboard anyway, or in a corner of the rectangle that lies outside the rounded region of
    /// the window (<see cref="PointerStroke.LandsOnWindow"/> is <c>false</c>: the system hands such a click to the page underneath, which drops the focus of
    /// the field, AD-8, "Narożniki").
    /// The click is judged by where it lands
    /// (<see cref="PointerStroke.LandX"/>, <see cref="PointerStroke.LandY"/>: <c>pt</c> clipped by App to the clip the system holds),
    /// and by the raw <c>pt</c> when there is none; with an active clip the raw <c>pt</c> carries the target of an injected move
    /// outside the rectangle (DW-220). The release of a button follows the decision of its press, like a key-up follows its key-down
    /// (AD-8). The pointer never produces Actions, and an event with <see cref="InjectionMarker.MediaStation"/> is our own injection
    /// and always passes.
    /// </summary>
    public InputDecision OnPointer(PointerStroke pointer, ScreenRectangle? clip)
    {
        ArgumentNullException.ThrowIfNull(pointer);

        if (InjectionMarker.IsOurs(pointer.ExtraInfo))
        {
            return PassDecision;
        }

        if (pointer.Message == PointerMessage.ButtonUp)
        {
            // The release follows the press: a swallowed press swallows its release too, and the release of a press that passed
            // passes wherever it lands (the application got the down, so it must get the up).
            return _swallowedButtons.Remove(pointer.Button) ? new InputDecision(true, NoActions) : PassDecision;
        }

        if (pointer.Message != PointerMessage.ButtonDown)
        {
            return PassDecision;
        }

        var routing = _routing.Current;
        var outsideClip = routing.Mode == InputMode.Osk
            && clip is { } rectangle
            && (!rectangle.Contains(pointer.LandX ?? pointer.X, pointer.LandY ?? pointer.Y) || pointer.LandsOnWindow == false);

        if (outsideClip)
        {
            _swallowedButtons.Add(pointer.Button);
            return new InputDecision(true, NoActions);
        }

        _swallowedButtons.Remove(pointer.Button);
        return PassDecision;
    }

    /// <summary>
    /// Zdarzenie Raw Input klawiatury nie określa źródła Actions. Tylko dokładna para Consumer Home/Back i VK
    /// Browser Home/Back może nadać <c>remote</c>; pozostałe mapowane klawisze są <c>keyboard</c>.
    /// </summary>
    public void OnRawKeyboard(RawKeyboardInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        // Normalna rejestracja nie obejmuje klawiatury Raw Input. Pozostawiamy port w kontrakcie IInputTarget
        // dla kalibracji, ale zwykłe WM_INPUT nie może przypisać Action do urządzenia z input.json.
    }

    /// <summary>
    /// Callback terminu: long-press jak dotąd oraz jeden <c>repeat</c> na każdy klucz, którego termin minął.
    /// Spóźniony timer przeskakuje siatkę do najnowszego minionego terminu, a po <see cref="MaxRepeatHoldMs"/>
    /// kończy siatkę bez emisji. Timer nie jest zdarzeniem wejścia, więc nie połyka.
    /// </summary>
    public InputDecision OnTimer(DateTimeOffset now)
    {
        var actions = new List<ActionMessage>();

        // A mode change since the last event ends the grids and the waiting long without emission (AD-8, DW-6).
        _holds.SyncMode(_routing.Current.Mode);

        if (_holds.TakeDueLong(now) is { } pending)
        {
            actions.Add(new ActionMessage(
                pending.Kind,
                ActionPhase.Long,
                pending.Source,
                pending.DownTimeMs + _holds.LongPressMs));

            // A held OK keeps going in the osk mode (AD-8, ticket 8.16): the panel turns long on "Usuń" into one deletion and the repeats into the series.
            // In the shell mode its long opens the AppMenu, so the grid is not armed there.
            if (pending.Kind == ActionKind.Ok && _routing.Current.Mode == InputMode.Osk)
            {
                _holds.ArmRepeatAfterLong(pending);
            }
        }

        _holds.CollectRepeats(now, actions);

        return actions.Count == 0 ? PassDecision : new InputDecision(false, actions);
    }

    /// <summary>Okno pierwszego planu nie należy do MediaStation (bramka AD-8); bez sondy nigdy nie jest obce.</summary>
    private bool IsForeign() => _foreground is not null && !_foreground.IsManaged();

    /// <summary>
    /// <c>long</c> dotyczy wyłącznie OK w <see cref="InputMode.Shell"/> i <see cref="InputMode.Osk"/>; wiersz
    /// <c>app</c> dostaje <c>press</c> od razu, bo aplikacja sama obsługuje przytrzymanie.
    /// </summary>
    internal static bool RequiresLongPress(ActionKind kind, InputRouting routing) =>
        kind == ActionKind.Ok && routing.Mode is InputMode.Shell or InputMode.Osk;

    /// <summary>
    /// Tabela AD-8: Home jest połknięty w każdym wierszu, a D-pad i OK przechodzą do aplikacji wyłącznie
    /// w <c>app</c> + <c>moonlight</c>/<c>native</c>. <c>app</c> bez <c>appType</c> i <c>osk</c> połykają,
    /// jak <c>shell</c>, bo tabela nie ma dla nich wiersza przepuszczającego.
    /// </summary>
    private static bool ShouldSwallow(ActionKind kind, InputRouting routing)
    {
        if (kind == ActionKind.Home)
        {
            return true;
        }

        var passesThrough = routing.Mode == InputMode.App
            && routing.AppType is AppType.Moonlight or AppType.Native
            && kind is ActionKind.Up or ActionKind.Down or ActionKind.Left or ActionKind.Right or ActionKind.Ok;

        return !passesThrough;
    }

    /// <summary>
    /// Korelacja <c>source</c> wymaga raportu z podpisanego urządzenia <c>remote</c> oraz ścisłej pary
    /// Consumer Home/Browser Home albo Consumer Back/Browser Back. Pozostałe Actions pochodzą z <c>keyboard</c>.
    /// </summary>
    private ActionSource ResolveSource(KeyStroke key)
    {
        if (_pendingRemoteEvidence is { } evidence)
        {
            var ageMs = key.TimeMs - evidence.TimeMs;
            var isHomeOrBack = key.VirtualKey is BrowserHomeVirtualKey or BrowserBackVirtualKey;
            if (ageMs > CorrelationWindowMs || isHomeOrBack)
            {
                _pendingRemoteEvidence = null;
                if (ageMs >= 0
                    && ageMs <= CorrelationWindowMs
                    && isHomeOrBack
                    && key.Injected
                    && MatchesRemotePair(evidence.Usage, key.VirtualKey))
                {
                    return ActionSource.Remote;
                }
            }
        }

        return ActionSource.Keyboard;
    }

    private static bool MatchesRemotePair(int usage, int virtualKey) =>
        (usage == RemoteHomeUsage && virtualKey == BrowserHomeVirtualKey)
        || (usage == RemoteBackUsage && virtualKey == BrowserBackVirtualKey);

    /// <summary>
    /// Dopasowanie ścieżki Raw Input do sygnatury z configu, bez rozróżniania wielkości liter. Wpisy konkretne mają
    /// pierwszeństwo przed <see cref="InputDevice.WildcardSignature"/> niezależnie od kolejności w configu; wildcard
    /// jest fallbackiem i w korelacji <c>source</c> z raportu HID Consumer nie bierze udziału.
    /// </summary>
    private (string Signature, ActionSource Source)? MatchDevice(string devicePath, bool includeWildcard)
    {
        if (string.IsNullOrEmpty(devicePath))
        {
            return null;
        }

        foreach (var device in _devices)
        {
            if (device.Signature != InputDevice.WildcardSignature
                && DeviceSignature.Matches(devicePath, device.Signature))
            {
                return device;
            }
        }

        if (includeWildcard)
        {
            foreach (var device in _devices)
            {
                if (device.Signature == InputDevice.WildcardSignature)
                {
                    return device;
                }
            }
        }

        return null;
    }

    /// <summary>Klucz sekcji <c>hid</c> w formacie <c>0x&lt;strona&gt;:0x&lt;usage&gt;</c> (1-4 cyfry hex), jak w walidacji.</summary>
    private static bool TryParseHidKey(string key, out int page, out int usage)
    {
        page = 0;
        usage = 0;
        var separator = key.IndexOf(':', StringComparison.Ordinal);
        return separator > 0
            && TryParseHex(key.AsSpan(0, separator), out page)
            && TryParseHex(key.AsSpan(separator + 1), out usage);
    }

    private static bool TryParseHex(ReadOnlySpan<char> text, out int value)
    {
        value = 0;
        return text.Length is >= 3 and <= 6
            && text.StartsWith("0x", StringComparison.Ordinal)
            && int.TryParse(text[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseVirtualKey(string key, out int virtualKey)
    {
        virtualKey = 0;
        return key.Length == 4
            && key.StartsWith("0x", StringComparison.Ordinal)
            && int.TryParse(key.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out virtualKey);
    }

    /// <summary>Jednorazowy Consumer report oczekujący na zgodny, wstrzyknięty Browser Home/Back VK.</summary>
    private sealed record RemoteEvidence(long TimeMs, int Usage);

    /// <summary>Trzymany usage Consumer urządzenia <c>remote</c>: do rozpoznania przejścia „brak → usage”.</summary>
    private sealed record HidHeld(int Usage, long TimeMs);

}
