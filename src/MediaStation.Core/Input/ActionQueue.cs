using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Input;

/// <summary>
/// Kolejka Actions z wątku Input do wątku, który je opróżnia (AD-2, AD-8). Bez ograniczenia rozmiaru:
/// zapis z callbacku hooka nigdy nie czeka i nigdy nie gubi Action, także Home. <c>wake</c> jest wołany po
/// każdym zapisie na wątku wołającego, więc czytelnik zbudzony nim widzi już Action; musi nie blokować i nie
/// rzucać (App daje nim sygnał dla wątku ze story 2, a wyjątek z callbacku trafiłby do hooka LL).
/// The buttons of a learning step (<see cref="RawButtonObserved"/>) go on the same queue, so their order with the Actions stays (AD-28).
/// Wątkowo bezpieczna.
/// </summary>
public sealed class ActionQueue
{
    private readonly ConcurrentQueue<IOrchestratorMessage> _queue = new();
    private readonly System.Action? _wake;

    public ActionQueue(System.Action? wake = null)
    {
        _wake = wake;
    }

    /// <summary>Odkłada Action i budzi czytelnika; nigdy nie czeka i nie gubi Action.</summary>
    public void Enqueue(ActionMessage action) => Add(action);

    /// <summary>Queues a button of a learning step; like an Action it never waits.</summary>
    public void Enqueue(RawButtonObserved button) => Add(button);

    /// <summary>Zabiera najstarszy komunikat (<see cref="ActionMessage"/> albo <see cref="RawButtonObserved"/>) w kolejności FIFO; <c>false</c>, gdy kolejka jest pusta.</summary>
    public bool TryDequeue([MaybeNullWhen(false)] out IOrchestratorMessage message) => _queue.TryDequeue(out message);

    private void Add(IOrchestratorMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        _queue.Enqueue(message);
        _wake?.Invoke();
    }
}
