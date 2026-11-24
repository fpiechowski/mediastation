using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// Adapter portu wstrzyknięć (AD-3, AD-4, AD-8, AD-14): <see cref="Execute"/> tylko kolejkuje komendę, a właściwe
/// <c>SendInput</c> idzie na wspólnym wątku <see cref="InputInjectionQueue"/> (<c>input-injection</c>), więc wątek pętli
/// Orchestratora nigdy nie woła Win32 i Home nie czeka na wstrzyknięcie. Kolejka bez ograniczenia rozmiaru nie blokuje
/// producenta, a kolejność wstrzyknięć odpowiada kolejności komend. Pompa sprawdza zakres <c>Vk</c> (1–255) i loguje
/// wyłącznie <c>{cmdId}</c> — bez kodów klawiszy (AD-13). Wyjątek delegata, także przyszły wariant Unicode/Alt,
/// ląduje jako <c>warn keyInjectionFailed {cmdId}</c> i nie przechodzi przez granicę portu (AD-4).
/// <see cref="Dispose"/> zamyka pompę i porzuca niewstrzyknięte komendy: wstrzyknięcie po zamknięciu nie ma sensu.
/// Order and gap relative to <see cref="ForegroundTextSink"/> (DW-251, DW-247): both producers queue on the same <see cref="InputInjectionQueue"/>, so a
/// <c>SendKey</c> and a character of the on-screen keyboard leave in the order of the calls and at least its gap apart; the single wait for the thread at exit
/// belongs to the queue, not to this adapter.
/// </summary>
internal sealed class KeyInjectionPump : IKeyInjectionPort, IDisposable
{
    /// <summary>Źródło wpisów logu wstrzyknięć; ta sama domena co routing wejścia.</summary>
    public const string Src = "input";

    /// <summary>Zakres kodów wirtualnych klawiszy, które system przyjmuje dla klawiatury.</summary>
    private const int MinVirtualKey = 1;
    private const int MaxVirtualKey = 255;

    private readonly InputInjectionQueue _queue;
    private readonly Func<int, bool> _sendKey;
    private readonly ILog _log;
    private volatile bool _stopping;

    /// <param name="queue">Wspólna kolejka wstrzyknięć, wystartowana przez wołającego.</param>
    /// <param name="sendKey">Wstrzyknięcie jednego naciśnięcia; <c>false</c>, gdy system nic nie wstawił.</param>
    /// <param name="log">Log aplikacji.</param>
    public KeyInjectionPump(InputInjectionQueue queue, Func<int, bool> sendKey, ILog log)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(sendKey);
        ArgumentNullException.ThrowIfNull(log);

        _queue = queue;
        _sendKey = sendKey;
        _log = log;
    }

    /// <summary>
    /// Przyjmuje komendę do kolejki bez czekania na Win32. Wywołanie po <see cref="Dispose"/> jest no-opem,
    /// a wyścig z domykaniem kolejki nie przepuszcza wyjątku przez granicę portu (AD-4).
    /// </summary>
    public void Execute(SendKey command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (_stopping)
        {
            return;
        }

        _queue.Enqueue(() => Inject(command));
    }

    /// <summary>
    /// Zamyka pompę: komendy, których kolejka nie zdążyła wstrzyknąć, są porzucane bez wpisu. Kolejki nie zwalnia.
    /// Kolejne wywołanie jest no-opem.
    /// </summary>
    public void Dispose() => _stopping = true;

    /// <summary>Jedna komenda na wątku kolejki; zwraca, czy doszło do próby <c>SendInput</c>.</summary>
    private bool Inject(SendKey command)
    {
        // Zamknięta pompa porzuca resztę swoich komend bez wpisu i bez wstrzyknięcia.
        if (_stopping)
        {
            return false;
        }

        if (command.Vk is < MinVirtualKey or > MaxVirtualKey)
        {
            _log.Warn(Src, "keyInjectionFailed", CmdId(command));
            return false;
        }

        try
        {
            if (_sendKey(command.Vk))
            {
                _log.Info(Src, "keyInjection", CmdId(command));
                return true;
            }

            _log.Warn(Src, "keyInjectionFailed", CmdId(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Port nie przepuszcza wyjątku (AD-4): porażka jednego wstrzyknięcia nie może zgubić kolejnych ani wątku.
            _log.Warn(Src, "keyInjectionFailed", CmdId(command));
        }

        return true;
    }

    /// <summary>Wpis logu bez VK (AD-13): sam identyfikator komendy.</summary>
    private static Dictionary<string, object?> CmdId(SendKey command) =>
        new() { ["cmdId"] = command.CmdId };
}
