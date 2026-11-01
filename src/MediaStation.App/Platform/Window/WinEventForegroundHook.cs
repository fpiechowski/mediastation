using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Hook <c>EVENT_SYSTEM_FOREGROUND</c> (AD-15): cienka warstwa Win32 nad <see cref="ForegroundReporter"/>, który decyduje
/// o raporcie. Zdarzenie to tylko sygnał, bo ostatnie zdarzenie Alt+Tab bywa nieaktualne (przełącznik zadań), a
/// pierwsze podniesienie okna bywa ciche (DW-61), dlatego raportem jest okno z <c>GetForegroundWindow</c>, a
/// <see cref="Reconcile"/> łapie zmianę bez zdarzenia. Tryb <c>WINEVENT_OUTOFCONTEXT</c> dostarcza callback przez pętlę
/// komunikatów wątku, który zarejestrował hook, więc tworzy go i zwalnia wyłącznie wątek WindowManagera.
/// </summary>
internal sealed class WinEventForegroundHook : IDisposable
{
    private readonly ILog _log;
    private readonly ForegroundReporter _reporter;

    // Delegat musi żyć tak długo jak hook: system trzyma na niego wskaźnik.
    private readonly WINEVENTPROC _callback;
    private HWINEVENTHOOK _hook;

    public WinEventForegroundHook(ILog log, Action<IOrchestratorMessage> post)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);

        _log = log;
        _reporter = new ForegroundReporter(log, static () => Win32WindowApi.Describe(PInvoke.GetForegroundWindow()), post);
        _callback = OnEvent;
    }

    /// <summary>Rejestruje hook na wątku wołającego; błąd rejestracji jest logowany, bez rzucania (AD-4).</summary>
    public void Start()
    {
        var hook = PInvoke.SetWinEventHook(
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            HMODULE.Null,
            _callback,
            0,
            0,
            PInvoke.WINEVENT_OUTOFCONTEXT);
        if (hook.IsNull)
        {
            _log.Warn(WindowCommandExecutor.Src, "foregroundHookFailed");
            return;
        }

        _hook = hook;
    }

    /// <summary>Raportuje bieżące okno na wierzchu jako <see cref="ForegroundChanged"/>; nie rzuca (AD-4).</summary>
    public void ReportCurrent() => _reporter.ReportCurrent();

    /// <summary>Zgłasza okno na wierzchu różne od ostatniego raportu haka lub sondy; nie rzuca (AD-4).</summary>
    public void Reconcile() => _reporter.Reconcile();

    public void Dispose()
    {
        if (!_hook.IsNull)
        {
            PInvoke.UnhookWinEvent(_hook);
            _hook = default;
        }
    }

    private unsafe void OnEvent(HWINEVENTHOOK hook, uint eventType, HWND hwnd, int idObject, int idChild, uint eventThread, uint eventTime)
    {
        try
        {
            if (eventType != PInvoke.EVENT_SYSTEM_FOREGROUND || hwnd.IsNull)
            {
                return;
            }

            _reporter.OnEvent(Win32WindowApi.Describe(hwnd));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(WindowCommandExecutor.Src, "foregroundHookCallbackFailed", ex);
        }
    }
}
