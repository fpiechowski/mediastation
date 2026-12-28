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
        // The check and the round are the last parts of the step (PlanAvailabilityCheck, PlanMoonlight).
        if (elapsed.TimerId is AvailabilityPolicy.TimerId or MoonlightPolicy.TimerId)
        {
            return OrchestratorResult.None;
        }

        if (elapsed.TimerId == StaleMuteCleanupPolicy.TimerId)
        {
            return OnStaleMuteCheck();
        }

        if (elapsed.TimerId == UpdateCheckPolicy.TimerId)
        {
            return OnUpdateCheckTimer();
        }

        if (elapsed.TimerId == LearningPolicy.TimerId)
        {
            return OnLearningTimer();
        }

        if (elapsed.TimerId == ConfigRecoveryPolicy.TimerId)
        {
            return OnRestartDelayOver();
        }

        if (_request is { } request && request.TimerId == elapsed.TimerId)
        {
            return OnStartAnswerTimeout();
        }

        if (_textTimerId != 0 && elapsed.TimerId == _textTimerId)
        {
            return OnTextFinishTimeout();
        }

        if (_settleTimerId != 0 && elapsed.TimerId == _settleTimerId)
        {
            return OnSettled();
        }

        if (_windowResultTimerId != 0 && elapsed.TimerId == _windowResultTimerId)
        {
            return OnWindowResultTimeout();
        }

        if (_adoptionTimers.Remove(elapsed.TimerId, out var windowAppId))
        {
            // A window that was lowered earlier removed its correlation, so only a live flag gets here (DW-190).
            if (!_appsById.TryGetValue(windowAppId, out var windowApp) || !windowApp.AdoptionPending)
            {
                return OrchestratorResult.None;
            }

            windowApp.AdoptionPending = false;
            return OrchestratorResult.None with { AdoptionWindowExpired = new AdoptionWindowExpired(windowAppId) };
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

            // The session asks its computer and closes its client; no late window is expected (AD-30).
            if (ReferenceEquals(app, _session))
            {
                return OnSessionStartFailed(processAlive: true);
            }

            var failed = EnterFailed(app, wasForeground: false, processAlive: true);
            app.LateWindowExpected = true;
            return failed;
        }

        if (_stopTimers.Remove(elapsed.TimerId, out var stoppingAppId))
        {
            if (!_appsById.TryGetValue(stoppingAppId, out var app) || app.State != AppLifecycleState.Stopping)
            {
                return OrchestratorResult.None;
            }

            var stopFailed = EnterFailed(app, wasForeground: false, processAlive: true);

            // Only the process hosts keep a program that survived its stop and report its end later (ticket 2.12).
            app.StopFailed = app.Type is AppType.Native or AppType.Moonlight;
            return stopFailed;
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

    /// <summary>
    /// The one place that raises <c>AdoptionPending</c> (AD-14, "Okno adopcji"): only for a <c>web</c> app, and it schedules the fixed deadline
    /// <c>cdpConnectTimeout + 3 × cdpReconnectTimeout</c> that commands in the window do not move (DW-190). <c>null</c> when the app is not <c>web</c>
    /// or a deadline is already running.
    /// </summary>
    private ScheduleTimer? RaiseAdoptionWindow(AppState app)
    {
        if (app.Type != AppType.Web)
        {
            return null;
        }

        app.AdoptionPending = true;
        if (FindTimeout(_adoptionTimers, app.AppId) is not null)
        {
            return null;
        }

        var timerId = ++_timerId;
        _adoptionTimers.Add(timerId, app.AppId);
        return new ScheduleTimer(NextCmdId(), timerId, AdoptionWindowTimerOwner, _time.GetUtcNow() + _adoptionWindow);
    }

    /// <summary>The one place that lowers <c>AdoptionPending</c> by a decision: the flag goes down and the deadline is cancelled in the same result; <c>null</c> when no deadline was running.</summary>
    private CancelTimer? LowerAdoptionWindow(AppState app)
    {
        app.AdoptionPending = false;
        return CancelTimeout(_adoptionTimers, app.AppId);
    }

    /// <summary>Timeout <c>Starting</c> aplikacji na <c>startingTimeout</c>.</summary>
    private ScheduleTimer ScheduleStartTimeout(string appId) => ScheduleTimeout(_startTimers, appId, _startingTimeout);

    /// <summary>Anulowanie timeoutu <c>Starting</c>; <c>null</c>, gdy termin już nie żyje.</summary>
    private CancelTimer? CancelStartTimeout(string appId) => CancelTimeout(_startTimers, appId);
}
