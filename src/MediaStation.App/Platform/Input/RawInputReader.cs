using System.Runtime.InteropServices;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using ActionMessage = MediaStation.Core.Contracts.Action;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The Raw Input side of <see cref="InputHub"/> on the Input thread: registers HID Consumer for the hub's window and
/// reads <c>WM_INPUT</c> into Core reports for the target. Actions and the deadline timer go back through the hub's
/// callbacks, failures through its report delegate, and time through the hub's clock shared with the hooks.
/// </summary>
internal sealed unsafe class RawInputReader
{
    /// <summary>Strona usage HID Consumer rejestrowana w Raw Input (<c>usUsagePage = 0x0C</c>).</summary>
    private const int HidConsumerUsagePage = 0x0C;

    private readonly IInputTarget _target;
    private readonly InputClock _clock;
    private readonly ILog? _registrationTraceLog;
    private readonly global::System.Action<string, int?> _report;
    private readonly global::System.Action<IReadOnlyList<ActionMessage>> _enqueue;
    private readonly global::System.Action _armTimer;
    private readonly Dictionary<IntPtr, string> _devicePaths = [];
    private byte[] _rawBuffer = new byte[256];

    /// <param name="target">The hub's input target.</param>
    /// <param name="clock">The hub's clock, shared with the keyboard and mouse hooks.</param>
    /// <param name="registrationTraceLog">Optional log for the <c>rawInputRegistration</c> entry.</param>
    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    /// <param name="enqueue">The hub's Action queueing.</param>
    /// <param name="armTimer">The hub's deadline timer arming.</param>
    internal RawInputReader(
        IInputTarget target,
        InputClock clock,
        ILog? registrationTraceLog,
        global::System.Action<string, int?> report,
        global::System.Action<IReadOnlyList<ActionMessage>> enqueue,
        global::System.Action armTimer)
    {
        _target = target;
        _clock = clock;
        _registrationTraceLog = registrationTraceLog;
        _report = report;
        _enqueue = enqueue;
        _armTimer = armTimer;
    }

    /// <summary>
    /// Rejestruje wyłącznie HID Consumer. Rejestracja Raw Input klawiatury wyciszała LL keyboard hook przy shellu
    /// na wierzchu, więc HookCallback pozostaje jedynym źródłem klawiaturowych Actions.
    /// </summary>
    internal void RegisterRawInput(HWND target)
    {
        var consumer = new RAWINPUTDEVICE
        {
            usUsagePage = 0x0C,
            usUsage = 0x01,
            dwFlags = RAWINPUTDEVICE_FLAGS.RIDEV_INPUTSINK,
            hwndTarget = target,
        };

        ReadOnlySpan<RAWINPUTDEVICE> devices = [consumer];
        bool registered = PInvoke.RegisterRawInputDevices(devices, (uint)sizeof(RAWINPUTDEVICE));
        if (_registrationTraceLog is not null)
        {
            _registrationTraceLog.Info("input", "rawInputRegistration", new Dictionary<string, object?>
            {
                ["keyboard"] = false,
                ["hidConsumer"] = true,
                ["usagePage"] = "0x0C",
                ["usage"] = "0x01",
                ["success"] = registered,
            });
        }

        if (!registered)
        {
            _report(InputHubOperations.RawInput, Marshal.GetLastWin32Error());
        }
    }

    /// <summary>
    /// Czyta <c>WM_INPUT</c>: ścieżkę urządzenia z cache, ciało raportu bez Win32 (<see cref="RawInputBody"/>) i czas
    /// w tej samej jednostce co hook, a potem oddaje celowi sam raport (Consumer) albo <c>WM_INPUT</c> klawiatury —
    /// decyzja o <c>source</c> jest w Core. Timer uzbrajamy także po <c>WM_INPUT</c>, bo kalibracja domyka wpis
    /// terminem <c>flushAt</c> liczonym od zdarzenia urządzenia.
    /// </summary>
    internal void OnRawInput(HRAWINPUT raw)
    {
        try
        {
            var headerSize = (uint)sizeof(RAWINPUTHEADER);
            uint size = 0;
            var query = PInvoke.GetRawInputData(raw, RAW_INPUT_DATA_COMMAND_FLAGS.RID_INPUT, Span<byte>.Empty, ref size, headerSize);
            if (query == uint.MaxValue)
            {
                // Uszkodzona ścieżka Raw Input nie może zniknąć bez śladu w logu.
                _report(InputHubOperations.RawInput, Marshal.GetLastWin32Error());
                return;
            }

            if (size == 0)
            {
                return;
            }

            if (size > _rawBuffer.Length)
            {
                _rawBuffer = new byte[size];
            }

            var buffer = _rawBuffer.AsSpan();
            uint copied = (uint)buffer.Length;

            // GetRawInputData zwraca liczbę skopiowanych bajtów; pcbSize to rozmiar bufora na wejściu (API go nie
            // zmniejsza), więc wynik sprawdza helper, a nie porównanie z `copied`.
            var read = PInvoke.GetRawInputData(raw, RAW_INPUT_DATA_COMMAND_FLAGS.RID_INPUT, buffer, ref copied, headerSize);
            if (!RawInputReport.IsValid(read, headerSize))
            {
                // Kod Win32 ma sens tylko przy uint.MaxValue; krótszy odczyt to już uszkodzony raport.
                _report(InputHubOperations.RawInput, read == uint.MaxValue ? Marshal.GetLastWin32Error() : null);
                return;
            }

            var header = MemoryMarshal.Read<RAWINPUTHEADER>(buffer);
            var devicePath = DevicePath(header.hDevice);
            if (devicePath is null)
            {
                return;
            }

            var body = buffer.Slice((int)headerSize, (int)(read - headerSize));
            var timeMs = CurrentTimeMs();
            if (header.dwType == (uint)RID_DEVICE_INFO_TYPE.RIM_TYPEKEYBOARD)
            {
                if (!RawInputBody.TryReadKeyboard(body, out var virtualKey, out var scan, out var down))
                {
                    // Ciało niezgodne z RAWKEYBOARD: surowe wartości nieznane, ale polityka nadal dostaje
                    // urządzenie i czas, żeby korelacja source w trybie głównym nie znikła.
                    virtualKey = 0;
                    scan = 0;
                    down = false;
                }

                _target.OnRawKeyboard(new RawKeyboardInput(devicePath, timeMs, virtualKey, scan, down));
                _armTimer();
            }
            else if (header.dwType == (uint)RID_DEVICE_INFO_TYPE.RIM_TYPEHID)
            {
                if (!RawInputBody.TryReadHidUsage(body, out var usage))
                {
                    // Nieczytelny raport nie jest zwolnieniem (usage 0 zmienia stan polityki): pomijamy go.
                    return;
                }

                var decision = _target.OnHidConsumer(new HidConsumerReport(devicePath, timeMs, HidConsumerUsagePage, usage));
                _enqueue(decision.Actions);
                _armTimer();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Zły raport nie może wywrócić pętli komunikatów ani zgubić kolejnych klawiszy.
            _report(InputHubOperations.RawInput, null);
        }
    }

    /// <summary>Czas <c>WM_INPUT</c> w jednostce hooka (ms od startu systemu), po zdjęciu zawinięcia 32 bitów.</summary>
    private long CurrentTimeMs() => _clock.Normalize(unchecked((uint)PInvoke.GetMessageTime()));

    /// <summary>
    /// Ścieżka urządzenia Raw Input bez wielokrotnego <c>GetRawInputDeviceInfo</c>; cache po uchwycie.
    /// Brak uchwytu to wejście wstrzyknięte (np. własne <c>SendInput</c>) i nie jest porażką; realne urządzenie,
    /// którego ścieżki nie da się odczytać, daje <c>inputHubError {operation: rawInput}</c>, bo korelacja
    /// <c>source</c> spadłaby do <c>keyboard</c> bez śladu.
    /// </summary>
    private string? DevicePath(HANDLE device)
    {
        if (device.IsNull)
        {
            return null;
        }

        var key = (IntPtr)device;
        if (_devicePaths.TryGetValue(key, out var cached))
        {
            return cached;
        }

        // RIDI_DEVICENAME zwraca długość w znakach; pierwsze wywołanie z NULL tylko mierzy.
        uint chars = 0;
        var probe = PInvoke.GetRawInputDeviceInfo(device, RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME, null, &chars);
        if (probe == uint.MaxValue)
        {
            _report(InputHubOperations.RawInput, Marshal.GetLastWin32Error());
            return null;
        }

        if (chars == 0)
        {
            _report(InputHubOperations.RawInput, null);
            return null;
        }

        var buffer = new byte[((int)chars + 1) * 2];
        string? path;
        fixed (byte* name = buffer)
        {
            var count = chars + 1;
            if (PInvoke.GetRawInputDeviceInfo(device, RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME, name, &count) == uint.MaxValue)
            {
                _report(InputHubOperations.RawInput, Marshal.GetLastWin32Error());
                return null;
            }

            path = Marshal.PtrToStringUni((IntPtr)name);
        }

        if (string.IsNullOrEmpty(path))
        {
            _report(InputHubOperations.RawInput, null);
            return null;
        }

        _devicePaths[key] = path;
        return path;
    }
}
