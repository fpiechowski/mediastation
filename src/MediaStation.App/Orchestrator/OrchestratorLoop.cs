using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Orchestrator;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.App.Orchestrator;

/// <summary>
/// Wątek Orchestratora (AD-2): jedna kolejka i jeden konsument. Core pozostaje czystym handlerem,
/// a App dostarcza kolejkę, wątek i publikację snapshotów (AD-14). Pętla pamięta ostatni znany stan każdej aplikacji
/// i loguje każdą jego zmianę jako <c>appStateChanged</c> z przyczyną (typem komunikatu), żeby kolejność stanów
/// (np. J4: <c>failed → stopping → starting → foreground</c>) była widoczna w logu bez zgadywania ze skutków ubocznych.
/// Wejście w <c>Failed</c> jest na <c>warn</c> przy każdej przyczynie, a każde inne przejście na <c>info</c> (AD-14, „Wejście w <c>Failed</c>”).
/// </summary>
public sealed class OrchestratorLoop : IDisposable
{
    private const string Src = "orchestrator";

    private readonly CoreOrchestrator _orchestrator;
    private readonly Action<IReadOnlyList<Command>> _dispatch;
    private readonly Action<ShellSnapshot> _publish;
    private readonly Action<Action> _publishAction;
    private readonly Action<ShellSettings>? _publishSettings;
    private readonly Action<SettingResult>? _publishSettingResult;
    private readonly Action<TextFieldMessage>? _publishText;
    private readonly Action<ShellPrograms>? _publishPrograms;
    private readonly Action<ShellLearning>? _publishLearning;
    private readonly Action<ShellMoonlight>? _publishMoonlight;
    private readonly Action<GameResult>? _publishGameResult;
    private readonly ILog _log;
    private readonly BlockingCollection<IOrchestratorMessage> _queue = new();

    /// <summary>Ostatni znany stan aplikacji z opublikowanych snapshotów; czytany i pisany tylko na wątku pętli.</summary>
    private readonly Dictionary<string, AppLifecycleState> _lastStates = new(StringComparer.Ordinal);
    private readonly Thread _thread;
    private bool _started;
    private volatile bool _disposed;

    public OrchestratorLoop(
        CoreOrchestrator orchestrator,
        Action<IReadOnlyList<Command>> dispatch,
        Action<ShellSnapshot> publish,
        Action<Action> publishAction,
        ILog log,
        Action<ShellSettings>? publishSettings = null,
        Action<SettingResult>? publishSettingResult = null,
        Action<TextFieldMessage>? publishText = null,
        Action<ShellPrograms>? publishPrograms = null,
        Action<ShellMoonlight>? publishMoonlight = null,
        Action<GameResult>? publishGameResult = null,
        Action<ShellLearning>? publishLearning = null)
    {
        ArgumentNullException.ThrowIfNull(orchestrator);
        ArgumentNullException.ThrowIfNull(dispatch);
        ArgumentNullException.ThrowIfNull(publish);
        ArgumentNullException.ThrowIfNull(publishAction);
        ArgumentNullException.ThrowIfNull(log);

        _orchestrator = orchestrator;
        _dispatch = dispatch;
        _publish = publish;
        _publishAction = publishAction;
        _publishSettings = publishSettings;
        _publishPrograms = publishPrograms;
        _publishLearning = publishLearning;
        _publishMoonlight = publishMoonlight;
        _publishSettingResult = publishSettingResult;
        _publishText = publishText;
        _publishGameResult = publishGameResult;
        _log = log;
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "orchestrator",
        };

        // Już w konstruktorze (DW-60): adapter może postować przed Start, a jego komunikat zostaje w kolejce za tym.
        _queue.Add(new OrchestratorStarted());
    }

    /// <summary>
    /// Startuje wątek konsumenta. Pierwszym komunikatem kolejki jest <see cref="OrchestratorStarted"/> włożony przez
    /// konstruktor, więc komunikaty z <see cref="Post"/> sprzed tego wywołania czekają i go nie wyprzedzają.
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            throw new InvalidOperationException("Pętla Orchestratora została już wystartowana.");
        }

        _started = true;
        _thread.Start();
    }

    /// <summary>
    /// Wkłada komunikat do kolejki: jedyne wejście dla źródeł spoza pętli (adaptery, wykonawcy).
    /// Po <see cref="Dispose"/> jest no-opem, a wyścig z <see cref="BlockingCollection{T}.CompleteAdding"/>
    /// nie wypuszcza wyjątku z wywołania.
    /// </summary>
    public void Post(IOrchestratorMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (_disposed)
        {
            return;
        }

        try
        {
            _queue.Add(message);
        }
        catch (InvalidOperationException)
        {
            // CompleteAdding/Dispose wygrało wyścig (ObjectDisposedException też jest InvalidOperationException):
            // komunikat odpada razem z zamkniętą kolejką, bez wyjątku u wołającego.
        }
    }

    /// <summary>Kończy kolejkę i czeka na konsumenta; wywoływane na <c>Application.Exit</c>.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _queue.CompleteAdding();
        if (_started)
        {
            _thread.Join();
        }

        _queue.Dispose();
    }

    private static string OwnerName(ForegroundOwner owner) => owner switch
    {
        ForegroundOwner.Shell => "shell",
        ForegroundOwner.App => "app",
        _ => "foreign",
    };

    /// <summary>Stan aplikacji z wynikowego snapshotu kroku albo <c>null</c>, gdy krok nie dał snapshotu (fakt zignorowany).</summary>
    private static AppLifecycleState? StateIn(OrchestratorResult result, string appId)
    {
        if (result.Snapshot is not { } handled)
        {
            return null;
        }

        foreach (var app in handled.Apps)
        {
            if (app.AppId == appId)
            {
                return app.State;
            }
        }

        return null;
    }

    /// <summary>
    /// Jeden wpis <c>appStateChanged</c> na każdą aplikację, której stan w snapshocie kroku różni się od ostatnio znanego.
    /// Pierwsze pojawienie się <c>appId</c> tylko zapamiętuje stan (zimny start nie daje wpisu na kafelek). Wejście w <c>Failed</c>
    /// to <c>warn</c> (DW-175, AD-14), także gdy przyczyną jest nagła śmierć procesu aplikacji (<c>ProcessExited</c>); reszta to <c>info</c>.
    /// </summary>
    private void LogStateChanges(IOrchestratorMessage message, ShellSnapshot snapshot)
    {
        foreach (var app in snapshot.Apps)
        {
            if (!_lastStates.TryGetValue(app.AppId, out var from))
            {
                _lastStates[app.AppId] = app.State;
                continue;
            }

            if (from == app.State)
            {
                continue;
            }

            _lastStates[app.AppId] = app.State;
            var data = new Dictionary<string, object?>
            {
                ["appId"] = app.AppId,
                ["from"] = from,
                ["to"] = app.State,
                ["cause"] = message.GetType().Name,
            };
            // What the tile misses (AD-31); a type without a host has no reason.
            if (app.UnavailableReason is { } reason)
            {
                data["reason"] = JsonNamingPolicy.CamelCase.ConvertName(reason.ToString());
            }

            if (app.State == AppLifecycleState.Failed)
            {
                _log.Warn(Src, "appStateChanged", data);
            }
            else
            {
                _log.Info(Src, "appStateChanged", data);
            }
        }
    }

    /// <summary>
    /// Wpis <c>pauseResolved</c>: strona nie zatrzymała się albo nie odpowiedziała to ostrzeżenie, a <c>reason</c> ma tylko pauza niedostarczona.
    /// An undelivered pause with <c>reason: adoptionPending</c>, which the host gives only while the adoption waits for the page, is
    /// <c>info</c> (DW-189), and so is a <c>timeout</c> of a pause that was sent in that window (the Orchestrator gives it the same reason, DW-192); the level follows
    /// the reason, never the flag. <c>notPaused</c> and any other <c>timeout</c> stay warnings.
    /// </summary>
    private void LogPauseResolved(PauseResolved pause)
    {
        var data = new Dictionary<string, object?>
        {
            ["appId"] = pause.AppId,
            ["cmdId"] = pause.CmdId,
            ["outcome"] = JsonNamingPolicy.CamelCase.ConvertName(pause.Outcome.ToString()),
        };
        if (pause.Reason is not null)
        {
            data["reason"] = pause.Reason;
        }

        var expected = pause.Outcome is PauseOutcome.Dropped or PauseOutcome.Timeout && pause.Reason == PageDropReasons.AdoptionPending;
        if (pause.Outcome == PauseOutcome.NotPaused || (pause.Outcome is PauseOutcome.Timeout or PauseOutcome.Dropped && !expected))
        {
            _log.Warn(Src, "pauseResolved", data);
        }
        else
        {
            _log.Info(Src, "pauseResolved", data);
        }
    }

    /// <summary>
    /// The <c>closeResolved</c> entry: a page that does not answer in time is a warning unless the close started while the adoption waited for the page
    /// (<c>reason: adoptionPending</c>, DW-192), and an unreachable page is a warning
    /// unless the close started in <c>Failed</c> (<see cref="CloseResolved.AppFailed"/>), where no live page session is expected and
    /// the failure already has its own entry when the page was lost (<c>cdpLost</c> or <c>pageMessageRejected</c>, both warn; <c>processExited</c>
    /// is an info entry of the host and <c>appStateChanged</c> to <c>failed</c> is a warn entry, DW-175) (AD-14), or the host reported <c>reason: adoptionPending</c>, which it gives only while
    /// the adoption waits for the page (ticket 12.12). Only an undelivered prepare carries <c>reason</c>.
    /// </summary>
    private void LogCloseResolved(CloseResolved close)
    {
        var data = new Dictionary<string, object?>
        {
            ["appId"] = close.AppId,
            ["cmdId"] = close.CmdId,
            ["outcome"] = JsonNamingPolicy.CamelCase.ConvertName(close.Outcome.ToString()),
        };
        if (close.Reason is not null)
        {
            data["reason"] = close.Reason;
        }

        var expectedDrop = close.AppFailed || close.Reason == PageDropReasons.AdoptionPending;
        var timedOutInWindow = close.Outcome == CloseOutcome.Timeout && close.Reason == PageDropReasons.AdoptionPending;
        if ((close.Outcome == CloseOutcome.Timeout && !timedOutInWindow) || (close.Outcome == CloseOutcome.Dropped && !expectedDrop))
        {
            _log.Warn(Src, "closeResolved", data);
        }
        else
        {
            _log.Info(Src, "closeResolved", data);
        }
    }

    private void LogGameSession(GameSessionTrace trace)
    {
        var data = new Dictionary<string, object?>
        {
            ["state"] = Name(trace.State),
            ["hostId"] = trace.HostId,
            ["gameId"] = trace.GameId,
            ["outcome"] = trace.Outcome is { } outcome ? Name(outcome) : null,
            ["exitCode"] = trace.ExitCode,
        };
        if (trace.Outcome is SessionOutcome.Lost or SessionOutcome.StartFailed)
        {
            _log.Warn(Src, "moonlightSession", data);
        }
        else
        {
            _log.Info(Src, "moonlightSession", data);
        }
    }

    /// <summary>The update state (AD-17, ticket 11.13): <c>updateState</c> with the phase before and the offer after, the message that caused it and a detail, or <c>installUpdateIgnored</c> with the phase and whether an offer exists.</summary>
    private void LogUpdate(UpdateTrace trace)
    {
        var data = new Dictionary<string, object?>();
        if (trace.Msg == "installUpdateIgnored")
        {
            data["phase"] = PhaseName(trace.To.Phase);
            data["available"] = trace.To.Available;
        }
        else
        {
            data["from"] = PhaseName(trace.From);
            data["to"] = new Dictionary<string, object?>
            {
                ["available"] = trace.To.Available,
                ["version"] = trace.To.Version,
                ["phase"] = PhaseName(trace.To.Phase),
            };
            data["cause"] = trace.Cause;
            data["detail"] = trace.Detail;
        }

        _log.Info(Src, trace.Msg, data);
    }

    private static string PhaseName(UpdatePhase phase) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(phase.ToString());

    /// <summary>
    /// The <c>oskOpened</c>, <c>oskClosed</c>, <c>oskIgnored</c> and <c>oskFieldGained</c> entries (<c>info</c>): the show, the app (none over the home screen) and why;
    /// <c>oskOpened</c> also says whether it has a field; never text (AD-9).
    /// </summary>
    private void LogOsk(OskTrace osk)
    {
        var data = new Dictionary<string, object?> { ["reason"] = osk.Reason };
        if (osk.ShowId is { } showId)
        {
            data["showId"] = showId;
        }

        if (osk.AppId is not null)
        {
            data["appId"] = osk.AppId;
        }

        // What closed the keyboard (ticket 8.21): a name from a closed list, never a key or a character.
        if (osk.Action is { } action)
        {
            data["action"] = action.ToString().ToLowerInvariant();
        }

        if (osk.Field is { } field)
        {
            data["field"] = field;
        }

        // A keyboard over a field of the Shell (AD-27): which field, never its text and never its length.
        if (osk.TextField is { } textField)
        {
            data["targetKind"] = Name(OskTargetKind.Shell);
            data["textField"] = Name(textField);
        }

        var message = osk.Kind switch
        {
            OskTraceKind.Opened => "oskOpened",
            OskTraceKind.Closed => "oskClosed",
            OskTraceKind.FieldGained => "oskFieldGained",
            _ => "oskIgnored",
        };
        _log.Info(Src, message, data);
    }

    private static string Name<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private void Run()
    {
        foreach (var message in _queue.GetConsumingEnumerable())
        {
            try
            {
                var result = _orchestrator.Handle(message);

                // Porażka wykonawcy zostawia ślad w logu; stan ustala Orchestrator: `Failed` po nieudanym
                // `StartApp`, a `Stopping` zostaje po nieudanym `StopApp` (domyka go `ProcessExited`).
                if (message is CommandFailed failed)
                {
                    _log.Warn(Src, "commandFailed", new Dictionary<string, object?>
                    {
                        ["cmdId"] = failed.CmdId,
                        ["errorCode"] = failed.ErrorCode,
                    });
                }

                // Zerwane CDP (AD-10): stan kafelka z wynikowego snapshotu (`failed`) albo null, gdy fakt zignorowano.
                if (message is CdpLost lost)
                {
                    _log.Info(Src, "cdpLostHandled", new Dictionary<string, object?>
                    {
                        ["appId"] = lost.AppId,
                        ["state"] = StateIn(result, lost.AppId),
                    });
                }

                // Koperta strony z innym major `v` (AD-7, DW-54): tak samo jak CdpLost, z odrzuconym `v`.
                if (message is PageVersionRejected rejected)
                {
                    _log.Info(Src, "pageVersionRejectedHandled", new Dictionary<string, object?>
                    {
                        ["appId"] = rejected.AppId,
                        ["v"] = rejected.Version,
                        ["state"] = StateIn(result, rejected.AppId),
                    });
                }

                // Fakt `playback` dotarł do Orchestratora (AD-7): `state` to stan odtwarzacza, bo fakt nie zmienia stanu aplikacji. Bez tytułu i id.
                if (message is PagePlaybackReported reported)
                {
                    _log.Info(Src, "pagePlaybackHandled", new Dictionary<string, object?>
                    {
                        ["appId"] = reported.AppId,
                        ["state"] = JsonNamingPolicy.CamelCase.ConvertName(reported.Playback.State.ToString()),
                    });
                }

                // A `textFocus` fact reached the Orchestrator (AD-7): no field content; `ignored` means an unknown app, an app that is not `web` or a state that forgets the fact.
                if (result.TextFocus is { } textFocus)
                {
                    _log.Info(Src, "pageTextFocusHandled", new Dictionary<string, object?>
                    {
                        ["appId"] = textFocus.AppId,
                        ["active"] = textFocus.Active,
                        ["ignored"] = textFocus.Ignored,
                    });
                }

                // Zmiany stanów aplikacji przed dispatch: `starting` w logu wyprzedza `appLaunch` hosta.
                // Krok bez snapshotu (fakt albo intencja zignorowane) nie zmienia stanu, więc nie daje wpisu.
                if (result.Snapshot is { } changed)
                {
                    LogStateChanges(message, changed);
                }

                // Obserwacja foregroundu to fakt zapisany w logu (AD-8): jeden komunikat (hak, sonda albo raport), jeden wpis.
                if (result.Foreground is { } foreground)
                {
                    _log.Info(Src, "foregroundChanged", new Dictionary<string, object?>
                    {
                        ["hwnd"] = foreground.Hwnd,
                        ["pid"] = foreground.Pid,
                        ["owner"] = OwnerName(foreground.Owner),
                        ["appId"] = foreground.AppId,
                    });
                }

                if (result.ForegroundSwitch is { } switched)
                {
                    _log.Info(Src, "foregroundSwitch", new Dictionary<string, object?>
                    {
                        ["owner"] = OwnerName(switched.Owner),
                        ["appId"] = switched.AppId,
                        ["transitionId"] = switched.TransitionId,
                    });
                }

                if (result.ForegroundTransitionFailed is { } mismatched)
                {
                    _log.Warn(Src, "foregroundTransitionFailed", new Dictionary<string, object?>
                    {
                        ["hwnd"] = mismatched.Hwnd,
                        ["pid"] = mismatched.Pid,
                        ["owner"] = OwnerName(mismatched.Owner),
                        ["appId"] = mismatched.AppId,
                    });
                }

                // Wykonawca nie odpowiedział w terminie (złamane AD-4): ślad w logu, ocenę wznawia sam Orchestrator.
                if (result.WindowResultsLost.Count > 0)
                {
                    _log.Warn(Src, "windowResultLost", new Dictionary<string, object?>
                    {
                        ["cmdIds"] = result.WindowResultsLost,
                    });
                }

                // The adoption window ran out with the flag up (AD-14, DW-190): a program error, because the host always ends the wait with a verdict.
                if (result.AdoptionWindowExpired is { } expired)
                {
                    _log.Warn(Src, "adoptionWindowExpired", new Dictionary<string, object?> { ["appId"] = expired.AppId });
                }

                // Rozstrzygnięcie Back (AD-7): termin to ostrzeżenie, bo strona nie odpowiedziała na czas. A Back sent while the adoption waited for the page
                // (`reason: adoptionPending`) is `info` (DW-192); the level follows the reason, and a Back without it keeps the old shape `{appId, cmdId}`.
                if (result.BackResolved is { } back)
                {
                    if (back.Outcome == BackOutcome.Timeout)
                    {
                        var timeoutData = new Dictionary<string, object?>
                        {
                            ["appId"] = back.AppId,
                            ["cmdId"] = back.CmdId,
                        };
                        if (back.Reason == PageDropReasons.AdoptionPending)
                        {
                            timeoutData["reason"] = back.Reason;
                            _log.Info(Src, "backTimeout", timeoutData);
                        }
                        else
                        {
                            _log.Warn(Src, "backTimeout", timeoutData);
                        }
                    }
                    else
                    {
                        _log.Info(Src, "backResolved", new Dictionary<string, object?>
                        {
                            ["appId"] = back.AppId,
                            ["cmdId"] = back.CmdId,
                            ["outcome"] = JsonNamingPolicy.CamelCase.ConvertName(back.Outcome.ToString()),
                        });
                    }
                }

                // Back of a moonlight/native app decided by its `back` policy (AD-8): the trace tells a Back exit from the Home key in the log.
                // `vk` and `cmdId` exist only for `key:<name>`; JsonLinesLog writes a null value, so the keys are left out.
                if (result.BackApplied is { } applied)
                {
                    var fields = new Dictionary<string, object?>
                    {
                        ["appId"] = applied.AppId,
                        ["policy"] = applied.Policy.IsHome ? "home" : "key",
                    };
                    if (applied.Policy.Vk is { } vk)
                    {
                        fields["vk"] = vk;
                    }

                    if (applied.CmdId is { } cmdId)
                    {
                        fields["cmdId"] = cmdId;
                    }

                    _log.Info(Src, "backPolicyApplied", fields);
                }

                // Rozstrzygnięcie pauzy przed dispatch (AD-14): wpis poprzedza `mute` i `minimize` tego kroku w logu.
                if (result.PauseResolved is { } pause)
                {
                    LogPauseResolved(pause);
                }

                // Rozstrzygnięcie zamknięcia przed dispatch (AD-14): wpis poprzedza `StopApp` tego kroku w logu.
                if (result.CloseResolved is { } close)
                {
                    LogCloseResolved(close);
                }

                // Keyboard decision (AD-9): no field content and no characters, only the `showId`, the app and the reason.
                if (result.Osk is { } osk)
                {
                    LogOsk(osk);
                }

                // Komendy są fire-and-forget (AD-14): dispatcher kieruje je do portów bez czekania na wynik.
                // Snapshot publikujemy dopiero po wysłaniu komend, żeby wykonawca nie wyprzedził widoku.
                _dispatch(result.Commands);

                if (result.Snapshot is { } snapshot)
                {
                    _publish(snapshot);
                }

                // The settings values come before the answer that depends on them (AD-26).
                if (result.Settings is { } settings)
                {
                    _publishSettings?.Invoke(settings);
                }

                // AD-28: the function and the outcome only, never a code of a key or a usage (E04-REQ-09).
                if (result.LearningStep is { } step)
                {
                    _log.Info(Src, "learningStep", new Dictionary<string, object?>
                    {
                        ["function"] = Name(step.Function),
                        ["outcome"] = Name(step.Outcome),
                    });
                }

                if (result.LearningFinished is { } finished)
                {
                    _log.Info(Src, "learningFinished", new Dictionary<string, object?>
                    {
                        ["added"] = finished.Added,
                        ["kept"] = finished.Kept,
                    });
                }

                // After the settings, so the list says "learned" when the result of the learning comes.
                if (result.Learning is { } learning)
                {
                    _publishLearning?.Invoke(learning);
                }

                if (result.Moonlight is { } moonlight)
                {
                    _publishMoonlight?.Invoke(moonlight);
                }

                // AD-30: the answer to `launchGame` goes after the `moonlight` of the same step. The log gets ids and codes only, never a title.
                foreach (var answer in result.GameResults)
                {
                    _log.Info(Src, "gameResult", new Dictionary<string, object?>
                    {
                        ["requestId"] = answer.RequestId,
                        ["action"] = Name(answer.Action),
                        ["ok"] = answer.Ok,
                        ["errorCode"] = answer.ErrorCode is { } gameError ? Name(gameError) : null,
                        ["conflictGameId"] = answer.Conflict?.GameId,
                    });
                    _publishGameResult?.Invoke(answer);
                }

                if (result.GameSession is { } session)
                {
                    LogGameSession(session);
                }

                // AD-30: the end of a game. Ids, the exit code of `quit`, the state of the computer and the result; never a title or a name.
                if (result.GameEnd is { } end)
                {
                    _log.Info(Src, "moonlightGameEnd", new Dictionary<string, object?>
                    {
                        ["hostId"] = end.HostId,
                        ["gameId"] = end.GameId,
                        ["exitCode"] = end.ExitCode,
                        ["state"] = end.State is { } state ? Name(state) : "noAnswer",
                        ["ok"] = end.Ok,
                    });
                }

                if (result.Programs is { } programs)
                {
                    _publishPrograms?.Invoke(programs);
                }

                foreach (var answer in result.SettingResults)
                {
                    _log.Info(Src, "settingResult", new Dictionary<string, object?>
                    {
                        ["changeId"] = answer.ChangeId,
                        ["ok"] = answer.Ok,
                        ["errorCode"] = answer.ErrorCode is { } code ? JsonNamingPolicy.CamelCase.ConvertName(code.ToString()) : null,
                    });
                    _publishSettingResult?.Invoke(answer);
                }

                // A text field (AD-27): the logs carry the field, the length and the outcome, never the value (E01-REQ-12).
                if (result.TextCommit is { } commit)
                {
                    _log.Info(Src, "textCommitted", new Dictionary<string, object?>
                    {
                        ["field"] = Name(commit.Field),
                        ["length"] = commit.Length,
                        ["outcome"] = Name(commit.Outcome),
                    });
                }

                if (result.TextResultTrace is { } answered)
                {
                    _log.Info(Src, "textResult", new Dictionary<string, object?>
                    {
                        ["field"] = Name(answered.Field),
                        ["showId"] = answered.ShowId,
                        ["ok"] = answered.Ok,
                        ["errorCode"] = answered.ErrorCode is { } textError ? Name(textError) : null,
                    });
                }

                foreach (var text in result.TextMessages)
                {
                    _publishText?.Invoke(text);
                }

                // Actions dla Shell po snapshocie tego samego kroku (AD-8): Shell ocenia je na stanie z kroku lub nowszym.
                foreach (var action in result.Actions)
                {
                    _publishAction(action);
                }

                // The update state (AD-17, ticket 11.13): the transition with its cause, or the Intent that found nothing to do. No version text of a page, no path.
                if (result.Update is { } update)
                {
                    LogUpdate(update);
                }

                // AD-29: a code and an appId only, never a name, an address or a game. `checking` is no state, so a round gives no entry.
                if (result.MoonlightStoreUnreadable is { } storeError)
                {
                    _log.Warn(Src, "moonlightStoreUnreadable", new Dictionary<string, object?> { ["reason"] = storeError });
                }

                // AD-29: the state, the version and the source only; a path can hold the name of the Windows account.
                if (result.MoonlightProgram is { } moonlightProgram)
                {
                    _log.Info(Src, "moonlightProgram", new Dictionary<string, object?>
                    {
                        ["state"] = moonlightProgram.State,
                        ["version"] = moonlightProgram.Version,
                        ["source"] = moonlightProgram.Source,
                    });
                }

                foreach (var computer in result.ComputerStateChanges)
                {
                    _log.Info(Src, "computerStateChanged", new Dictionary<string, object?>
                    {
                        ["appId"] = computer.AppId,
                        ["from"] = computer.From,
                        ["to"] = computer.To,
                    });
                }

                if (result.IgnoredIntent is { } ignored)
                {
                    _log.Warn(Src, "intentIgnored", new Dictionary<string, object?>
                    {
                        ["intent"] = ignored.Intent,
                        ["appId"] = ignored.AppId,
                        ["reason"] = ignored.Reason,
                    });
                }
            }
            catch (Exception ex)
            {
                // Jeden zły komunikat nie może zabić pętli ani Home (AD-2).
                _log.Error(Src, "orchestratorFailed", ex, new Dictionary<string, object?>
                {
                    ["type"] = message.GetType().Name,
                });
            }
        }
    }
}
