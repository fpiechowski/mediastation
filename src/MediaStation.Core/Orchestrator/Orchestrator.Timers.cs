using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    /// <summary>
    /// Timeout <c>Starting</c> albo <c>Stopping</c>: o żywotności terminu decyduje wyłącznie korelacja
    /// <c>timerId → appId</c>, więc spóźniony <see cref="TimerElapsed"/> po potwierdzonym starcie/stopie,
    /// po <see cref="AppWindowAttached"/> albo po wejściu w <c>Failed</c> nie daje komend ani snapshotu.
    /// Żywy termin kończy start albo stop w <c>Failed</c> bez shella i fokusu (nie ma okna na pierwszym planie).
    /// Korelacja znika przed <see cref="EnterFailed"/>, więc timeout nie anuluje sam siebie. Timeout <c>Starting</c>
    /// zostawia flagę spóźnionego okna (DW-4): proces mógł jeszcze nie pokazać okna, a jego późniejszy
    /// <see cref="AppWindowAttached"/> dostaje jedną kompensację zamiast zostać na wierzchu nad shellem.
    /// </summary>
    private OrchestratorResult OnTimerElapsed(TimerElapsed elapsed)
    {
        if (elapsed.TimerId == StaleMuteCleanupPolicy.TimerId)
        {
            return OnStaleMuteCheck();
        }

        if (_settleTimerId != 0 && elapsed.TimerId == _settleTimerId)
        {
            return OnSettled();
        }

        if (_windowResultTimerId != 0 && elapsed.TimerId == _windowResultTimerId)
        {
            return OnWindowResultTimeout();
        }

        if (OnPauseDeadline(elapsed.TimerId) is { } paused)
        {
            return paused;
        }

        if (OnPrepareCloseDeadline(elapsed.TimerId) is { } closing)
        {
            return closing;
        }

        if (_back is { } pending && BackPolicy.OnDeadline(pending.TimerId == elapsed.TimerId) == BackDecision.ExitToHome)
        {
            return ExitBackToHome(pending, BackOutcome.Timeout, cancelDeadline: false);
        }

        if (_startTimers.Remove(elapsed.TimerId, out var appId))
        {
            if (!_appsById.TryGetValue(appId, out var app) || app.State != AppLifecycleState.Starting)
            {
                return OrchestratorResult.None;
            }

            var failed = EnterFailed(app, wasForeground: false, processAlive: true);
            app.LateWindowExpected = true;
            return failed;
        }

        if (_stopTimers.Remove(elapsed.TimerId, out var stoppingAppId))
        {
            return _appsById.TryGetValue(stoppingAppId, out var app) && app.State == AppLifecycleState.Stopping
                ? EnterFailed(app, wasForeground: false, processAlive: true)
                : OrchestratorResult.None;
        }

        return OrchestratorResult.None;
    }

    /// <summary>
    /// Planuje timeout na wstrzykniętym zegarze: <c>timerId</c> nadaje wyłącznie Orchestrator, a korelacja
    /// <c>timerId → appId</c> żyje w przekazanej mapie, więc spóźniony <see cref="TimerElapsed"/> odpada bez
    /// zaglądania w stan schedulera. Komenda timera idzie na koniec batcha. Jeden licznik <c>timerId</c> dla obu
    /// timeoutów daje globalnie unikalne identyfikatory.
    /// </summary>
    private ScheduleTimer ScheduleTimeout(Dictionary<long, string> timers, string appId, TimeSpan timeout)
    {
        var timerId = ++_timerId;
        timers.Add(timerId, appId);
        return new ScheduleTimer(NextCmdId(), timerId, appId, _time.GetUtcNow() + timeout);
    }

    /// <summary>
    /// Zdejmuje korelację timeoutu aplikacji i zwraca komendę anulowania; <c>null</c>, gdy termin już nie żyje
    /// (np. po <see cref="AppWindowAttached"/>, potwierdzonym stopie albo po samym timeoucie).
    /// </summary>
    private CancelTimer? CancelTimeout(Dictionary<long, string> timers, string appId)
    {
        var timerId = FindTimeout(timers, appId);
        if (timerId is not { } id)
        {
            return null;
        }

        timers.Remove(id);
        return new CancelTimer(NextCmdId(), id);
    }

    /// <summary><c>timerId</c> timeoutu aplikacji w mapie; <c>null</c>, gdy termin już nie żyje.</summary>
    private static long? FindTimeout(Dictionary<long, string> timers, string appId)
    {
        foreach (var (timerId, owner) in timers)
        {
            if (owner == appId)
            {
                return timerId;
            }
        }

        return null;
    }

    /// <summary>Timeout <c>Starting</c> aplikacji na <c>startingTimeout</c>.</summary>
    private ScheduleTimer ScheduleStartTimeout(string appId) => ScheduleTimeout(_startTimers, appId, _startingTimeout);

    /// <summary>Anulowanie timeoutu <c>Starting</c>; <c>null</c>, gdy termin już nie żyje.</summary>
    private CancelTimer? CancelStartTimeout(string appId) => CancelTimeout(_startTimers, appId);
}
