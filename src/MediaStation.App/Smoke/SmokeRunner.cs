using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Ports;
using MediaStation.Core.Smoke;

namespace MediaStation.App.Smoke;

/// <summary>
/// Pętla przebiegu <c>--smoke</c> (AD-13): fakty hosta z wątków tła idą kanałem do <see cref="SmokeFlow"/>, a termin ma
/// każda faza osobno, więc zdarzenie go nie przedłuża. Sam niczego nie decyduje: wykonuje kroki automatu.
/// </summary>
internal sealed class SmokeRunner(SmokeFlow flow, TimeSpan stopTimeout, TimeProvider time)
{
    private readonly Channel<IOrchestratorMessage> _inbox = Channel.CreateUnbounded<IOrchestratorMessage>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Wkłada fakt hosta do kanału; wołane z dowolnego wątku, także przed <see cref="RunAsync"/>.</summary>
    public void Post(IOrchestratorMessage message) => _inbox.Writer.TryWrite(message);

    /// <summary>Uruchamia aplikację i wykonuje przebieg do raportu; przeglądarka dostaje stop na każdej ścieżce po starcie.</summary>
    public async Task<SmokeReport> RunAsync(IAppHostPort host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.Start(flow.Begin());
        var deadline = new CancellationTokenSource(SmokeFlow.HelloTimeout, time);
        try
        {
            while (true)
            {
                SmokeFlowStep step;
                try
                {
                    step = flow.Handle(await _inbox.Reader.ReadAsync(deadline.Token).ConfigureAwait(false));
                }
                catch (OperationCanceledException)
                {
                    step = flow.DeadlinePassed();
                }

                if (step.Report is { } report)
                {
                    return report;
                }

                if (step.Stop is { } stop)
                {
                    // Termin przed komendą: wynik stopu nie może wyprzedzić swojego terminu.
                    deadline.Dispose();
                    deadline = new CancellationTokenSource(stopTimeout, time);
                    host.Stop(stop);
                }
            }
        }
        finally
        {
            deadline.Dispose();
        }
    }
}
