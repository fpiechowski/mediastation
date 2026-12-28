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
    /// <summary>
    /// <c>GetRawInputData</c> as a seam (DW-256): writes the packet into <paramref name="buffer"/> and returns the bytes it copied, or <c>uint.MaxValue</c> on failure;
    /// with an empty buffer it only writes the size the packet needs into <paramref name="size"/>.
    /// </summary>
    internal delegate uint RawInputDataRead(Span<byte> buffer, ref uint size);

    /// <summary>Strona usage HID Consumer rejestrowana w Raw Input (<c>usUsagePage = 0x0C</c>).</summary>
    private const int HidConsumerUsagePage = 0x0C;

    private readonly IInputTarget _target;
    private readonly InputClock _clock;
    private readonly ILog? _registrationTraceLog;
    private readonly global::System.Action<string, int?> _report;
    private readonly global::System.Action<InputDecision> _enqueue;
    private readonly global::System.Action _armTimer;
    private readonly DevicePathCache _devicePaths;
    private byte[] _rawBuffer = new byte[256];

    /// <param name="target">The hub's input target.</param>
    /// <param name="clock">The hub's clock, shared with the keyboard and mouse hooks.</param>
    /// <param name="registrationTraceLog">Optional log for the <c>rawInputRegistration</c> entry.</param>
    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    /// <param name="enqueue">The hub's queueing of a decision: its Actions and the button of a learning step.</param>
    /// <param name="armTimer">The hub's deadline timer arming.</param>
    /// <param name="readDevicePath">Seam: the read of a device path by its handle (default: <c>GetRawInputDeviceInfo</c>, <see cref="ReadDevicePath"/>).</param>
    internal RawInputReader(
        IInputTarget target,
        InputClock clock,
        ILog? registrationTraceLog,
        global::System.Action<string, int?> report,
        global::System.Action<InputDecision> enqueue,
        global::System.Action armTimer,
        global::System.Func<nint, (string? Path, int? Error)>? readDevicePath = null)
    {
        _target = target;
        _clock = clock;
        _registrationTraceLog = registrationTraceLog;
        _report = report;
        _enqueue = enqueue;
        _armTimer = armTimer;
        _devicePaths = new DevicePathCache(readDevicePath ?? ReadDevicePath, report);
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
    internal void OnRawInput(HRAWINPUT raw) =>
        Read((Span<byte> buffer, ref uint size) => PInvoke.GetRawInputData(raw, RAW_INPUT_DATA_COMMAND_FLAGS.RID_INPUT, buffer, ref size, (uint)RawInputPacket.HeaderSize), CurrentTimeMs);

    /// <summary>
    /// The body of <see cref="OnRawInput"/> as a seam (DW-256): <paramref name="read"/> is <c>GetRawInputData</c> (called twice: with no buffer for the size, then with a
    /// buffer of that size), <paramref name="timeMs"/> is the clock of the hub, and the packet is taken apart by <see cref="RawInputPacket"/>, so a test feeds the bytes of
    /// a fixture and no <c>WM_INPUT</c>. A failed read, a short one and a throwing seam are <c>rawInput</c> reports; a packet of a type other than keyboard and HID is
    /// ignored without one.
    /// </summary>
    internal void Read(RawInputDataRead read, global::System.Func<long> timeMs)
    {
        try
        {
            uint size = 0;
            var query = read(Span<byte>.Empty, ref size);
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
            var bytesRead = read(buffer, ref copied);
            if (!RawInputPacket.TryParse(buffer, bytesRead, out var packet))
            {
                // Kod Win32 ma sens tylko przy uint.MaxValue; krótszy odczyt to już uszkodzony raport.
                _report(InputHubOperations.RawInput, bytesRead == uint.MaxValue ? Marshal.GetLastWin32Error() : null);
                return;
            }

            if (packet.Kind == RawInputPacketKind.Other)
            {
                return;
            }

            var devicePath = _devicePaths.Get(packet.Device);
            if (devicePath is null)
            {
                return;
            }

            var time = timeMs();
            if (packet.Kind == RawInputPacketKind.Keyboard)
            {
                if (!RawInputBody.TryReadKeyboard(packet.Body, out var virtualKey, out var scan, out var down))
                {
                    // Ciało niezgodne z RAWKEYBOARD: surowe wartości nieznane, ale polityka nadal dostaje
                    // urządzenie i czas, żeby korelacja source w trybie głównym nie znikła.
                    virtualKey = 0;
                    scan = 0;
                    down = false;
                }

                _target.OnRawKeyboard(new RawKeyboardInput(devicePath, time, virtualKey, scan, down));
                _armTimer();
            }
            else
            {
                if (!RawInputBody.TryReadHidUsage(packet.Body, out var usage))
                {
                    // Nieczytelny raport nie jest zwolnieniem (usage 0 zmienia stan polityki): pomijamy go.
                    return;
                }

                DeliverHidUsage(devicePath, time, usage);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Zły raport nie może wywrócić pętli komunikatów ani zgubić kolejnych klawiszy.
            _report(InputHubOperations.RawInput, null);
        }
    }

    /// <summary>
    /// The HID Consumer step of <see cref="OnRawInput"/> (ticket 8.21): hands the report to the target, queues its Actions and arms the timer. A seam so a
    /// test can feed a usage without a device; <paramref name="timeMs"/> is on the clock shared with the hooks.
    /// </summary>
    internal void DeliverHidUsage(string devicePath, long timeMs, int usage)
    {
        var decision = _target.OnHidConsumer(new HidConsumerReport(devicePath, timeMs, HidConsumerUsagePage, usage));
        _enqueue(decision);
        _armTimer();
    }

    /// <summary>Czas <c>WM_INPUT</c> w jednostce hooka (ms od startu systemu), po zdjęciu zawinięcia 32 bitów.</summary>
    private long CurrentTimeMs() => _clock.Normalize(unchecked((uint)PInvoke.GetMessageTime()));

    /// <summary>
    /// The production read of the device path (the cache is <see cref="DevicePathCache"/>): <c>RIDI_DEVICENAME</c> returns the length in characters,
    /// the first call with <c>NULL</c> only measures. A failed call carries its Win32 code; an empty answer carries none.
    /// </summary>
    private (string? Path, int? Error) ReadDevicePath(nint handle)
    {
        var device = (HANDLE)handle;
        uint chars = 0;
        var probe = PInvoke.GetRawInputDeviceInfo(device, RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME, null, &chars);
        if (probe == uint.MaxValue)
        {
            return (null, Marshal.GetLastWin32Error());
        }

        if (chars == 0)
        {
            return (null, null);
        }

        var buffer = new byte[((int)chars + 1) * 2];
        fixed (byte* name = buffer)
        {
            var count = chars + 1;
            if (PInvoke.GetRawInputDeviceInfo(device, RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME, name, &count) == uint.MaxValue)
            {
                return (null, Marshal.GetLastWin32Error());
            }

            return (Marshal.PtrToStringUni((IntPtr)name), null);
        }
    }
}
