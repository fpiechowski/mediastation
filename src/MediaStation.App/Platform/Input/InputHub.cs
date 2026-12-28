using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using MediaStation.Core.Config;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using ActionMessage = MediaStation.Core.Contracts.Action;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// Wątek Input (AD-2, AD-8): własna pętla komunikatów i okno message-only, na nich hooki <c>WH_KEYBOARD_LL</c>
/// i <c>WH_MOUSE_LL</c>, Raw Input <c>RIDEV_INPUTSINK</c> tylko dla HID Consumer, polling XInput (indeks 0,
/// co 10 ms) oraz <c>WM_TIMER</c> terminu long-press albo końca kalibracji. W trybie <c>osk</c> z <c>clipHwnd</c>
/// hub więzi kursor w prostokącie okna klawiatury (<c>ClipCursor</c>) i zwalnia clip przy każdej zmianie wiersza
/// routingu oraz w <see cref="Dispose"/>. Adapter nie decyduje o niczym: połknięcie, <c>kind</c> i <c>source</c>
/// pochodzą wprost z <see cref="IInputTarget"/> (tryb główny dostaje <see cref="InputPolicy"/>,
/// <c>--calibrate-input</c> — <see cref="InputCalibration"/>), a callback hooka tylko wkłada Actions do
/// <see cref="ActionQueue"/> i uzbraja timer — nie czeka, nie loguje i nie gubi Action (także Home przy
/// zawieszonym UI).
/// Hook watchdog (DW-6, DW-333): a <c>WM_TIMER</c> every <see cref="HookWatchdogPeriodMs"/> asks the target whether a held key went silent (a lost key-up); then
/// <see cref="HookWatchdog"/> registers the hooks again and resets the hook state of the target. It also registers both hooks again every
/// <see cref="HookWatchdog.HookRefreshMs"/> whatever the keys do, because the system removes a slow hook without a word. All of it runs on the Input thread,
/// outside any callback.
/// Porażki rejestracji degradują: brak okna kończy wątek, brak Raw Input zostawia hooki (tylko <c>source</c>
/// spada do <c>keyboard</c>), brak hooka myszy wyłącza połknięcia wskaźnika, a brak hooka klawiatury kończy wątek
/// po wpisie <c>inputHubError</c>.
/// </summary>
internal sealed unsafe class InputHub : IDisposable
{
    private const string WindowClassName = "MediaStationInputHub";

    /// <summary>Identyfikator timera progu long-press (i końca kalibracji) w oknie Input.</summary>
    private static readonly nuint DeadlineTimerId = 1;

    /// <summary>Identyfikator timera pollingu pada XInput w oknie Input.</summary>
    private static readonly nuint GamepadTimerId = 2;

    /// <summary>Id of the hook watchdog timer (DW-6) in the Input window.</summary>
    private static readonly nuint WatchdogTimerId = 3;

    /// <summary><c>WM_APP + 1</c>: powiadomienie z wątku Orchestratora, że wiersz routingu się zmienił.</summary>
    private const uint RoutingChangedMessage = 0x8000 + 1;

    /// <summary>Okres pollingu XInput; bez <c>timeBeginPeriod</c> ziarno zegara systemowego jest większe.</summary>
    private const uint GamepadPollMs = 10;

    /// <summary>
    /// Period of the hook watchdog; a hold silent for longer than <see cref="InputPolicy.HookSilenceMs"/> is found with this delay at most (DW-6), and a hook
    /// that the system removed, <see cref="HookWatchdog.HookRefreshMs"/> after the last registration at most (DW-333).
    /// </summary>
    private const uint HookWatchdogPeriodMs = 500;

    /// <summary>Górna granica czekania na zakończenie wątku w <see cref="Dispose"/>; zawieszony wątek nie może zamrozić wyjścia.</summary>
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(10);

    private readonly IInputTarget _target;
    private readonly ActionQueue _queue;
    private readonly IInputHubErrorSink _errors;
    private readonly TimeProvider _time;
    private readonly InputRoutingState _routing;
    private readonly InputClock _clock = new();
    private readonly GamepadPoller _gamepad;
    private readonly PointerInput _pointer;
    private readonly RawInputReader _rawInput;
    private readonly HookWatchdog _watchdog;
    private readonly ManualResetEventSlim _threadReady = new(initialState: false);
    private readonly Thread _thread;
    // Delegate w polach: GC nie może zebrać callbacków, dopóki hook i okno ich używają.
    private WNDPROC? _windowProc;
    private HOOKPROC? _hookProc;
    private HOOKPROC? _mouseHookProc;

    private HWND _window;
    private HHOOK _hook;
    private HHOOK _mouseHook;
    private uint _threadId;
    private bool _started;
    private bool _disposed;

    public InputHub(
        IInputTarget target,
        ActionQueue queue,
        IInputHubErrorSink errors,
        TimeProvider time,
        InputRoutingState routing,
        ILog? registrationTraceLog,
        IForegroundProbe? foreground,
        ILog? log = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(errors);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(routing);

        _target = target;
        _queue = queue;
        _errors = errors;
        _time = time;
        _routing = routing;
        _gamepad = new GamepadPoller(Report, DeliverGamepad, XInputGamepadReader.Read);
        _pointer = new PointerInput(_clock, routing, ReportError, foreground ?? AlwaysManagedForeground.Instance);
        _rawInput = new RawInputReader(target, _clock, registrationTraceLog, Report, Enqueue, ArmTimer);
        _watchdog = new HookWatchdog(target, time, ReinstallHooks, log, Report);
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "input",
        };

        // Każda przyjęta zmiana wiersza routingu musi zwolnić albo przestawić clip kursora, nawet gdy wątek Input
        // stoi w GetMessage; handler tylko kolejkuje komunikat na wątku Input.
        _routing.Changed += OnRoutingChanged;
    }

    /// <summary>Startuje wątek Input; kolejne wywołanie jest błędem wołającego.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            throw new InvalidOperationException("Wątek Input został już wystartowany.");
        }

        _thread.Start();
        _started = true;
    }

    /// <summary>
    /// Kończy pętlę komunikatów przez <c>WM_QUIT</c> i czeka na wątek; hook, timer i okno zwalnia wątek Input,
    /// bo tylko on może zniszczyć własne okno. Kolejne wywołanie jest no-opem.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _routing.Changed -= OnRoutingChanged;

        if (!_started)
        {
            _threadReady.Dispose();
            return;
        }

        // Wątek ustawia znacznik po utworzeniu kolejki komunikatów, więc WM_QUIT zawsze ma gdzie trafić;
        // przy wcześniejszej porażce wątek kończy się sam i Join wraca od razu. Oba czekania są ograniczone:
        // zawieszony wątek Input nie może zamrozić wyjścia aplikacji (zostaje po nim wpis w logu).
        if (!_threadReady.Wait(ShutdownTimeout))
        {
            Report(InputHubOperations.MessageWindow, null);
            return;
        }

        PInvoke.PostThreadMessage(_threadId, PInvoke.WM_QUIT, default, default);
        if (!_thread.Join(ShutdownTimeout))
        {
            Report(InputHubOperations.MessageWindow, null);
            return;
        }

        _threadReady.Dispose();
    }

    private void Run()
    {
        _threadId = PInvoke.GetCurrentThreadId();

        try
        {
            if (!CreateMessageWindow())
            {
                return;
            }

            // Od utworzenia okna kolejka komunikatów istnieje, więc Dispose może przerwać pętlę.
            _threadReady.Set();

            _rawInput.RegisterRawInput(_window);

            if (!InstallHook())
            {
                return;
            }

            // The watchdog counts its refresh period from the hooks as they stand now; a mouse hook that failed here is already reported.
            _watchdog.Installed(new HookReregistration(true, !_mouseHook.IsNull));

            // Termin startowy celu (koniec kalibracji albo brak long-press) uzbrajamy po hooku: od tej chwili
            // każdy WM_TIMER ma już prawo przyjść, a kalibracja kończy się także bez żadnego wejścia.
            ArmTimer();
            ArmGamepadPoll();
            ArmWatchdog();

            PumpMessages();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nieoczekiwany błąd setupu nie może wywrócić procesu ani zostawić pustego wątku z hookiem.
            Report(InputHubOperations.MessageWindow, null);
        }
        finally
        {
            // Porażka przed utworzeniem okna też musi zwolnić Dispose.
            _threadReady.Set();
            ReleaseNativeResources();
        }
    }

    private bool CreateMessageWindow()
    {
        _windowProc = WindowProc;
        var module = PInvoke.GetModuleHandle(default(PCWSTR));

        fixed (char* className = WindowClassName)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = _windowProc,
                hInstance = module,
                lpszClassName = className,
            };

            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Report(InputHubOperations.MessageWindow, Marshal.GetLastWin32Error());
                return false;
            }

            _window = PInvoke.CreateWindowEx(
                dwExStyle: 0,
                className,
                lpWindowName: className,
                dwStyle: 0,
                X: 0,
                Y: 0,
                nWidth: 0,
                nHeight: 0,
                hWndParent: HWND.HWND_MESSAGE,
                hMenu: default,
                hInstance: module,
                lpParam: null);
        }

        if (_window.IsNull)
        {
            Report(InputHubOperations.MessageWindow, Marshal.GetLastWin32Error());
            return false;
        }

        return true;
    }

    /// <summary>
    /// Registers both hooks again (DW-6, DW-333), for the watchdog, on the Input thread outside any callback: the new hook comes first and the old one is
    /// removed only after it, in this one handler, so no callback comes between them. A new hook that fails leaves the old one in place; its Win32 error code
    /// goes back in the result and the watchdog decides whether to report it (once for each change to failing, not every period). A mouse hook that failed at
    /// the start gets its second try here.
    /// </summary>
    private HookReregistration ReinstallHooks()
    {
        var module = PInvoke.GetModuleHandle(default(PCWSTR));

        var keyboard = false;
        int? keyboardError = null;
        var freshKeyboard = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, _hookProc, module, dwThreadId: 0);
        if (freshKeyboard.IsNull)
        {
            keyboardError = Marshal.GetLastWin32Error();
        }
        else
        {
            if (!_hook.IsNull)
            {
                PInvoke.UnhookWindowsHookEx(_hook);
            }

            _hook = freshKeyboard;
            keyboard = true;
        }

        var mouse = false;
        int? mouseError = null;
        var freshMouse = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_MOUSE_LL, _mouseHookProc, module, dwThreadId: 0);
        if (freshMouse.IsNull)
        {
            mouseError = Marshal.GetLastWin32Error();
        }
        else
        {
            if (!_mouseHook.IsNull)
            {
                PInvoke.UnhookWindowsHookEx(_mouseHook);
            }

            _mouseHook = freshMouse;
            mouse = true;
        }

        return new HookReregistration(keyboard, mouse, keyboardError, mouseError);
    }

    private bool InstallHook()
    {
        _hookProc = HookCallback;
        _mouseHookProc = MouseHookCallback;
        var module = PInvoke.GetModuleHandle(default(PCWSTR));

        _hook = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, _hookProc, module, dwThreadId: 0);
        if (_hook.IsNull)
        {
            Report(InputHubOperations.KeyboardHook, Marshal.GetLastWin32Error());
            return false;
        }

        // Porażka hooka myszy tylko degraduje: kliknięcia poza OSK nie są wtedy połykane, ale klawiatura,
        // pad i timer działają dalej (AD-8), a wątek Input nie może stanąć z powodu brakującego hooka.
        _mouseHook = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_MOUSE_LL, _mouseHookProc, module, dwThreadId: 0);
        if (_mouseHook.IsNull)
        {
            Report(InputHubOperations.MouseHook, Marshal.GetLastWin32Error());
        }

        return true;
    }

    private void PumpMessages()
    {
        while (true)
        {
            var result = PInvoke.GetMessage(out var message, default, wMsgFilterMin: 0, wMsgFilterMax: 0);

            // GetMessage zwraca -1 przy błędzie: pętla na martwej kolejce kręciłaby się bez końca.
            if (result.Value < 0)
            {
                Report(InputHubOperations.MessageWindow, Marshal.GetLastWin32Error());
                return;
            }

            // WM_QUIT kończy pętlę, zanim pojawi się komunikat.
            if (!result)
            {
                return;
            }

            PInvoke.TranslateMessage(message);
            PInvoke.DispatchMessage(message);
        }
    }

    private LRESULT WindowProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        if (message == PInvoke.WM_INPUT)
        {
            _rawInput.OnRawInput((HRAWINPUT)(nint)lParam);
        }
        else if (message == PInvoke.WM_TIMER && (nuint)wParam == DeadlineTimerId)
        {
            OnTimer();
        }
        else if (message == PInvoke.WM_TIMER && (nuint)wParam == GamepadTimerId)
        {
            _gamepad.PollGamepad();
        }
        else if (message == PInvoke.WM_TIMER && (nuint)wParam == WatchdogTimerId)
        {
            // The watchdog runs here, on the Input thread, never in a hook callback (AD-8): the reset drops a waiting long, so the deadline timer is armed again.
            _watchdog.Tick();
            ArmTimer();
        }
        else if (message == RoutingChangedMessage)
        {
            // Powiadomienie z wątku Orchestratora: clip przelicza wyłącznie wątek Input (jeden właściciel cache).
            _pointer.SyncClip();
        }

        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }

    /// <summary>Callback hooka: jedyna decyzja z <see cref="IInputTarget"/> i natychmiastowy powrót do systemu.</summary>
    private LRESULT HookCallback(int code, WPARAM wParam, LPARAM lParam)
    {
        if (code >= 0)
        {
            try
            {
                // Zmiana foreground (Alt+Tab, UAC) jest widoczna w callbacku: clip przelicza się tu, nie tylko przy zdarzeniu myszy (AD-8).
                _pointer.SyncClip();

                var data = *(KBDLLHOOKSTRUCT*)(nint)lParam;
                return DeliverKeyboardHook((uint)wParam, in data) ? (LRESULT)1 : PInvoke.CallNextHookEx(_hook, code, wParam, lParam);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Hook nie może przerzucić wyjątku do systemu; klawisz przepuszczamy, żeby nie zawiesić klawiatury.
                Report(InputHubOperations.HookCallback, null);
            }
        }

        return PInvoke.CallNextHookEx(_hook, code, wParam, lParam);
    }

    /// <summary>
    /// The decision half of the keyboard hook (ticket 8.21): what <see cref="HookCallback"/> does after <c>SyncClip</c>, as a seam a test can feed without
    /// hardware. Builds the stroke on the hub's clock, hands it to the target, queues the Actions and arms the timer; the result is the target's
    /// <c>Swallow</c>.
    /// </summary>
    internal bool DeliverKeyboardHook(uint message, in KBDLLHOOKSTRUCT data)
    {
        var down = message == PInvoke.WM_KEYDOWN || message == PInvoke.WM_SYSKEYDOWN;
        var stroke = new KeyStroke(
            (int)data.vkCode,
            down ? KeyTransition.Down : KeyTransition.Up,
            (data.flags & KBDLLHOOKSTRUCT_FLAGS.LLKHF_INJECTED) != 0,
            _clock.Normalize(data.time),
            (int)data.scanCode,
            unchecked((long)data.dwExtraInfo));

        var decision = _target.OnKey(stroke);
        Enqueue(decision);
        ArmTimer();

        return decision.Swallow;
    }

    /// <summary>
    /// The HID Consumer half of <c>WM_INPUT</c> as a seam (ticket 8.21): the usage lands on the hub's clock, the one the keyboard hook uses, as
    /// <see cref="RawInputReader"/> does for a real report. <paramref name="messageTime"/> is in the unit of the hook's <c>time</c> field.
    /// </summary>
    internal void DeliverHidConsumer(string devicePath, uint messageTime, int usage) =>
        _rawInput.DeliverHidUsage(devicePath, _clock.Normalize(messageTime), usage);

    /// <summary>
    /// Callback hooka myszy: przelicza clip (jeśli wiersz routingu się zmienił), oddaje zdarzenie polityce i wraca
    /// natychmiast do systemu (AD-8: <c>LowLevelHooksTimeout</c>). Wskaźnik nigdy nie daje Actions, a jego wyjątek
    /// nie może wrócić do systemu — zdarzenie wtedy przechodzi.
    /// </summary>
    private LRESULT MouseHookCallback(int code, WPARAM wParam, LPARAM lParam)
    {
        if (code >= 0)
        {
            try
            {
                var data = *(MSLLHOOKSTRUCT*)(nint)lParam;
                if (DeliverMouseHook((uint)wParam, in data))
                {
                    return (LRESULT)1;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Hook nie może przerzucić wyjątku do systemu; zdarzenie przepuszczamy, żeby nie zawiesić myszy.
                Report(InputHubOperations.HookCallback, null);
            }
        }

        return PInvoke.CallNextHookEx(_mouseHook, code, wParam, lParam);
    }

    /// <summary>
    /// The decision half of the mouse hook (DW-244) as a seam a test can feed without hardware: what <see cref="MouseHookCallback"/> does after it read the
    /// structure. The event goes through <see cref="PointerInput"/> (which recomputes the clip with the foreground probe of the hub), the target decides, the
    /// Actions are queued; the result is the target's <c>Swallow</c>, and <c>false</c> for a message outside the hook's set.
    /// </summary>
    internal bool DeliverMouseHook(uint message, in MSLLHOOKSTRUCT data)
    {
        if (_pointer.Process(message, in data) is not { } pointer)
        {
            return false;
        }

        // ClickClip, not Clip: the clip engages only with the cursor inside the window, and a press outside an unengaged window must not
        // reach the page (ticket 8.23, AD-8).
        var decision = _target.OnPointer(pointer, _pointer.ClickClip);
        Enqueue(decision);
        return decision.Swallow;
    }

    /// <summary>
    /// Powiadomienie o nowym wierszu routingu z wątku Orchestratora: tylko nieblokujące <c>PostMessage</c>, bo zapis
    /// kopii nie może czekać na wątek Input. Komunikat wysłany przed utworzeniem okna po prostu nie ma dokąd trafić —
    /// pierwsze zdarzenie myszy i tak porówna <c>epoch</c>.
    /// </summary>
    private void OnRoutingChanged(InputRouting routing)
    {
        if (_window.IsNull)
        {
            return;
        }

        PInvoke.PostMessage(_window, RoutingChangedMessage, default, default);
    }

    /// <summary>
    /// Timer progu long-press albo końca kalibracji: <see cref="IInputTarget.OnTimer"/> sam sprawdza termin
    /// i nigdy nie połyka. Internal as a seam: the hub of a test has no window, so no timer calls it.
    /// </summary>
    internal void OnTimer()
    {
        try
        {
            var decision = _target.OnTimer(_time.GetUtcNow());
            Enqueue(decision);
            ArmTimer();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Report(InputHubOperations.HookCallback, null);
        }
    }

    /// <summary>
    /// Oddaje migawkę celowi i uzbraja timer terminu. Wyjątek celu nie może wrócić do <c>WndProc</c>; raport idzie
    /// jako <c>hookCallback</c>, bo <c>gamepad</c> jest zarezerwowane dla porażki odczytu XInput.
    /// </summary>
    private void DeliverGamepad(long timeMs, IReadOnlyList<GamepadButton> buttons, bool available)
    {
        try
        {
            var decision = _target.OnGamepad(new GamepadSnapshot(timeMs, buttons, available));
            Enqueue(decision);
            ArmTimer();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Report(InputHubOperations.HookCallback, null);
        }
    }

    // The Actions, then the button of a learning step (AD-28), on one queue, so their order stays.
    private void Enqueue(InputDecision decision)
    {
        var actions = decision.Actions;
        for (var i = 0; i < actions.Count; i++)
        {
            _queue.Enqueue(actions[i]);
        }

        if (decision.Button is { } button)
        {
            _queue.Enqueue(button);
        }
    }

    /// <summary>
    /// Ustawia timer na <see cref="IInputTarget.NextDeadline"/> liczony na <see cref="TimeProvider"/>. Wczesny
    /// albo spóźniony <c>WM_TIMER</c> nic nie psuje: <see cref="IInputTarget.OnTimer"/> porównuje termin,
    /// a hub uzbraja timer ponownie, dopóki termin został.
    /// </summary>
    private void ArmTimer()
    {
        // No window, no timer: the hub in a test (ticket 8.21) has none, and in production the hook and Raw Input exist only after the window does.
        if (_window.IsNull)
        {
            return;
        }

        if (InputTimerDelay.Compute(_target.NextDeadline, _time.GetUtcNow()) is not { } elapsed)
        {
            PInvoke.KillTimer(_window, DeadlineTimerId);
            return;
        }

        // Ten sam identyfikator zastępuje poprzedni termin; brak timera zostawiłby `long` bez terminu.
        if (PInvoke.SetTimer(_window, DeadlineTimerId, elapsed, default) == 0)
        {
            Report(InputHubOperations.MessageWindow, Marshal.GetLastWin32Error());
        }
    }

    /// <summary>
    /// Uzbraja polling pada po starcie wątku. Porażka timera to <c>messageWindow</c>: degraduje tylko wejście z pada,
    /// a hook i kalibracja działają dalej.
    /// </summary>
    private void ArmGamepadPoll()
    {
        if (PInvoke.SetTimer(_window, GamepadTimerId, GamepadPollMs, default) == 0)
        {
            Report(InputHubOperations.MessageWindow, Marshal.GetLastWin32Error());
        }
    }

    /// <summary>
    /// Arms the hook watchdog after the hook is in place (DW-6). A failure of the timer is <c>messageWindow</c>: only the watchdog is lost, the hook and
    /// the rest keep working.
    /// </summary>
    private void ArmWatchdog()
    {
        if (PInvoke.SetTimer(_window, WatchdogTimerId, HookWatchdogPeriodMs, default) == 0)
        {
            Report(InputHubOperations.MessageWindow, Marshal.GetLastWin32Error());
        }
    }

    /// <summary>Zwalnia hooki, clip kursora, timer i okno na wątku, który je utworzył.</summary>
    private void ReleaseNativeResources()
    {
        if (!_hook.IsNull)
        {
            PInvoke.UnhookWindowsHookEx(_hook);
            _hook = default;
        }

        if (!_mouseHook.IsNull)
        {
            PInvoke.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = default;
        }

        _pointer.ReleaseClip();

        if (_window.IsNull)
        {
            return;
        }

        PInvoke.KillTimer(_window, DeadlineTimerId);
        PInvoke.KillTimer(_window, GamepadTimerId);
        PInvoke.KillTimer(_window, WatchdogTimerId);
        PInvoke.DestroyWindow(_window);
        _window = default;
    }

    /// <summary>
    /// Raport porażki; wołany także z callbacków Win32 (hook, <c>WndProc</c>), więc wyjątek kanału błędów
    /// nie może wrócić do systemu ani wywrócić wątku Input.
    /// </summary>
    private void Report(string operation, int? errorCode) => ReportError(new InputHubError(operation, errorCode));

    private void ReportError(InputHubError error)
    {
        try
        {
            _errors.Report(error);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Kanał błędów nie jest częścią decyzji o wejściu: jego awaria nie może przerwać callbacku Win32.
        }
    }
}
