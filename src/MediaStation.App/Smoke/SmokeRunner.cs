using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Ports;
using MediaStation.Core.Smoke;

namespace MediaStation.App.Smoke;

/// <summary>
/// Pętla przebiegu <c>--smoke</c> (AD-13): fakty hosta i WindowManagera z wątków tła idą kanałem do <see cref="SmokeFlow"/>, a czas od startu
/// przebiegu podaje wstrzyknięty <see cref="TimeProvider"/> (AD-14). Automat zwraca termin budzenia, a zdarzenie bez nowego terminu go nie przesuwa.
/// Sam niczego nie decyduje: wykonuje komendy kroków w kolejności i czeka na fakt albo na termin.
/// </summary>
internal sealed class SmokeRunner(SmokeFlow flow, TimeProvider time)
{
    private readonly Channel<IOrchestratorMessage> _inbox = Channel.CreateUnbounded<IOrchestratorMessage>(new UnboundedChannelOptions { SingleReader = true });

    private int _handled;

    /// <summary>Wkłada fakt do kanału; wołane z dowolnego wątku, także przed <see cref="RunAsync"/>.</summary>
    public void Post(IOrchestratorMessage message) => _inbox.Writer.TryWrite(message);

    /// <summary>
    /// Liczba faktów, które automat już obsłużył (<see cref="SmokeFlow.Handle"/> wrócił). Tylko dla testów (DW-155): pusta kolejka nie mówi,
    /// że fakt jest obsłużony, bo jest pusta także między zdjęciem faktu a <c>Handle</c>.
    /// </summary>
    internal int Handled => Volatile.Read(ref _handled);

    /// <summary>Uruchamia aplikację i wykonuje przebieg do raportu; przeglądarka dostaje stop na każdej ścieżce po starcie.</summary>
    public async Task<SmokeReport> RunAsync(IAppHostPort host, IWindowManagerPort windowManager)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(windowManager);

        var started = time.GetTimestamp();
        TimeSpan Now() => time.GetElapsedTime(started);

        TimeSpan? wakeAt = null;
        CancellationTokenSource? deadline = null;
        try
        {
            var step = flow.Begin(Now());
            while (true)
            {
                if (step.Report is { } report)
                {
                    return report;
                }

                // Termin przed komendami: wynik komendy nie może wyprzedzić swojego terminu.
                if (step.WakeAt is { } at && (at != wakeAt || deadline!.IsCancellationRequested))
                {
                    deadline?.Dispose();
                    wakeAt = at;
                    var delay = at - Now();
                    deadline = new CancellationTokenSource(delay > TimeSpan.Zero ? delay : TimeSpan.Zero, time);
                }

                Execute(step.Commands, host, windowManager);

                IOrchestratorMessage? message;
                try
                {
                    message = await _inbox.Reader.ReadAsync(deadline?.Token ?? CancellationToken.None).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    message = null;
                }

                if (message is null)
                {
                    step = flow.Wake(Now());
                }
                else
                {
                    step = flow.Handle(message, Now());
                    Interlocked.Increment(ref _handled);
                }
            }
        }
        finally
        {
            deadline?.Dispose();
        }
    }

    /// <summary>Komendy hosta idą do hosta, okienne do WindowManagera (AD-15); porty nie rzucają.</summary>
    private static void Execute(IReadOnlyList<Command> commands, IAppHostPort host, IWindowManagerPort windowManager)
    {
        foreach (var command in commands)
        {
            switch (command)
            {
                case StartApp start:
                    host.Start(start);
                    break;
                case StopApp stop:
                    host.Stop(stop);
                    break;
                case SendPageAction action:
                    host.SendAction(action);
                    break;
                case SendPageBack back:
                    host.SendBack(back);
                    break;
                case SendPagePrepareClose prepare:
                    host.SendPrepareClose(prepare);
                    break;
                case WindowCommand window:
                    windowManager.Execute(window);
                    break;

                // Automat nie daje innych komend; wyjątek tutaj zostawiłby uruchomioną przeglądarkę bez stopu.
            }
        }
    }
}
