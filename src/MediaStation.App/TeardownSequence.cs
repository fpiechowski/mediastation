using System;
using System.Runtime.ExceptionServices;

namespace MediaStation.App;

/// <summary>
/// Kolejność zwalniania adapterów przy wyjściu z aplikacji (DW-5): hub wejścia, pompa Actions, pompa wstrzyknięć,
/// port OSK (przestaje przyjmować komendy, zanim WindowManager zniknie), ujście tekstu `foreground` (porzuca niewysłane znaki), wspólna kolejka `SendInput` (jedno czekanie na wątek, z `warn` przy przekroczeniu; producenci porzucili już swoje pozycje), WindowManager, AudioRouter (odcisza to, co wyciszył), adapter power, źródło zmian ustawień regionalnych, scheduler timerów, pętla Orchestratora, `PreferencesStore` i port zadania harmonogramu (oba kończą zaczętą pracę), a na końcu port sprawdzenia dostępności, port listy programów i katalog Moonlight. Composition root zna tę kolejność, ale typ jest wolny od
/// WPF/Win32, więc testy Core linkują go tak jak <c>UiHang.cs</c> i <c>ClipCursorGate.cs</c>.
/// </summary>
/// <remarks>
/// Każdy adapter jest zwalniany osobno: awaria jednego nie zostawia kolejnych niezamkniętych, a na zewnątrz leci
/// <b>pierwszy</b> wyjątek (macierz Intent). Dawna siatka <c>try/finally</c> przy dwóch awariach przepuszczała
/// ostatni wyjątek, bo kolejne <c>finally</c> zastępowały wcześniejszy — różnica obejmuje wyłącznie wyjście
/// z wieloma awariami i jest pinowana testem <c>Dispose_keeps_releasing_and_rethrows_the_first_exception</c>.
/// </remarks>
internal sealed class TeardownSequence : IDisposable
{
    private readonly IDisposable? _inputHub;
    private readonly IDisposable? _actionPump;
    private readonly IDisposable _keyInjection;
    private readonly IDisposable? _notifications;
    private readonly IDisposable? _reporter;
    private readonly IDisposable _timers;
    private readonly IDisposable _loop;
    private readonly IDisposable? _windowManager;
    private readonly IDisposable? _audioRouter;
    private readonly IDisposable? _oskPort;
    private readonly IDisposable? _foregroundText;
    private readonly IDisposable? _inputQueue;
    private readonly IDisposable? _preferences;
    private readonly IDisposable? _regionSource;
    private readonly IDisposable? _autostart;
    private readonly IDisposable? _availability;
    private readonly IDisposable? _programList;
    private readonly IDisposable? _moonlightCatalog;

    /// <summary>
    /// Sloty opcjonalne (<c>null</c>) odpowiadają adapterom, których start padł albo jeszcze się nie odbył; pola
    /// wymagane to te, które composition root tworzy przed rejestracją handlera wyjścia.
    /// </summary>
    internal TeardownSequence(
        IDisposable? inputHub,
        IDisposable? actionPump,
        IDisposable keyInjection,
        IDisposable? notifications,
        IDisposable? reporter,
        IDisposable timers,
        IDisposable loop,
        IDisposable? windowManager = null,
        IDisposable? audioRouter = null,
        IDisposable? oskPort = null,
        IDisposable? foregroundText = null,
        IDisposable? inputQueue = null,
        IDisposable? preferences = null,
        IDisposable? regionSource = null,
        IDisposable? autostart = null,
        IDisposable? availability = null,
        IDisposable? programList = null,
        IDisposable? moonlightCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(keyInjection);
        ArgumentNullException.ThrowIfNull(timers);
        ArgumentNullException.ThrowIfNull(loop);

        _inputHub = inputHub;
        _actionPump = actionPump;
        _keyInjection = keyInjection;
        _notifications = notifications;
        _reporter = reporter;
        _timers = timers;
        _loop = loop;
        _windowManager = windowManager;
        _audioRouter = audioRouter;
        _oskPort = oskPort;
        _foregroundText = foregroundText;
        _inputQueue = inputQueue;
        _preferences = preferences;
        _regionSource = regionSource;
        _autostart = autostart;
        _availability = availability;
        _programList = programList;
        _moonlightCatalog = moonlightCatalog;
    }

    /// <summary>
    /// Zwalnia adaptery w kolejności teardownu i rzuca pierwszy wyjątek po zwolnieniu reszty; brak wyjątku kończy
    /// wyjście normalnie.
    /// </summary>
    public void Dispose()
    {
        ExceptionDispatchInfo? first = null;

        // Handler `app.Exit` powstaje przed startem adapterów, więc sekwencję buduje się w chwili wyjścia,
        // a nie przy rejestracji: część slotów jest wtedy jeszcze `null`.
        Release(_inputHub, ref first);
        Release(_actionPump, ref first);
        Release(_keyInjection, ref first);
        Release(_oskPort, ref first);
        Release(_foregroundText, ref first);

        // Both producers of the shared SendInput queue (the pump above, the text sink) have dropped their items; the queue waits once for its thread (ticket 10.9).
        Release(_inputQueue, ref first);

        Release(_windowManager, ref first);
        Release(_audioRouter, ref first);
        Release(_notifications, ref first);
        Release(_reporter, ref first);
        Release(_regionSource, ref first);
        Release(_timers, ref first);
        Release(_loop, ref first);

        // After the loop, its only producer of writes: the queued writes end, with a time limit (AD-24).
        Release(_preferences, ref first);
        Release(_autostart, ref first);

        // After the loop too: a late answer of a check or of a program read goes to a disposed loop, which drops it.
        Release(_availability, ref first);
        Release(_programList, ref first);
        Release(_moonlightCatalog, ref first);

        first?.Throw();
    }

    private static void Release(IDisposable? adapter, ref ExceptionDispatchInfo? first)
    {
        if (adapter is null)
        {
            return;
        }

        try
        {
            adapter.Dispose();
        }
        catch (Exception ex)
        {
            // Ten sam obiekt i ślad stosu wyjątku lecą dalej z `Dispose`, po zwolnieniu pozostałych adapterów.
            first ??= ExceptionDispatchInfo.Capture(ex);
        }
    }
}
