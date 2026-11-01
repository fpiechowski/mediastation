using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Definicja obserwacji foreground (AD-15, DW-61), bez Win32: zdarzenie haka jest sygnałem, a treścią raportu jest okno z
/// <paramref name="current"/> w tej chwili, bo ostatnie zdarzenie Alt+Tab bywa nieaktualne (przełącznik zadań), choć
/// foreground wskazuje już cel. Pierwsze podniesienie okna bywa ciche, więc <see cref="Reconcile"/> porównuje foreground
/// z ostatnim raportem tej klasy; odpowiedź na <see cref="ReportForeground"/> idzie obok niej, więc sonda może ją powtórzyć.
/// Wszystkie metody woła jeden wątek (WindowManagera), więc stan nie wymaga blokad. Nie rzuca (AD-4).
/// </summary>
/// <param name="log">Log aplikacji; awaria raportu zostawia wpis <c>foregroundReportFailed</c>.</param>
/// <param name="current">Okno na wierzchu w chwili wywołania; <c>(0, 0)</c>, gdy brak okna.</param>
/// <param name="post">Wejście do kolejki Orchestratora.</param>
internal sealed class ForegroundReporter(ILog log, Func<ForegroundWindow> current, Action<IOrchestratorMessage> post)
{
    private ForegroundWindow? _lastReported;

    /// <summary>Raport startowy po założeniu haka: także <c>(0, 0)</c>, które Orchestrator rozpoznaje jako <c>foreign</c>.</summary>
    public void ReportCurrent()
    {
        try
        {
            Report(current());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(ex);
        }
    }

    /// <summary>
    /// Zdarzenie haka: raport <c>current</c>, a <paramref name="eventWindow"/> tylko przy pustym foreground, bo przy zmianie
    /// aktywacji bywa pusty, a kolejnego zdarzenia może już nie być. Powtórzone zdarzenie daje kolejny komunikat: Core
    /// (re)startuje nim ustalenie, więc dedupe dotyczy tylko <see cref="Reconcile"/>.
    /// </summary>
    public void OnEvent(ForegroundWindow eventWindow)
    {
        try
        {
            var window = current();
            Report(window.Hwnd != 0 ? window : eventWindow);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(ex);
        }
    }

    /// <summary>
    /// Sonda: raportuje foreground różny od ostatniego raportu, co łapie zmianę bez zdarzenia. Brak okna (secure desktop,
    /// przejście) nie jest obserwacją, więc ostatni raport zostaje bez zmian.
    /// </summary>
    public void Reconcile()
    {
        try
        {
            var window = current();
            if (window.Hwnd != 0 && window != _lastReported)
            {
                // Przed raportem: ślad cichej zmiany zostaje w logu także wtedy, gdy `post` rzuci.
                log.Info(WindowCommandExecutor.Src, "foregroundProbeDetected", new Dictionary<string, object?>
                {
                    ["hwnd"] = window.Hwnd,
                    ["pid"] = window.Pid,
                });
                Report(window);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(ex);
        }
    }

    private void Report(ForegroundWindow window)
    {
        post(new ForegroundChanged(window.Hwnd, window.Pid));
        _lastReported = window;
    }

    private void LogFailure(Exception ex) => log.Error(WindowCommandExecutor.Src, "foregroundReportFailed", ex);
}
