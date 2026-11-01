using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Smoke;

/// <summary>Wynik przebiegu <c>--smoke</c> (AD-13): App zapisuje go jako jeden wpis <c>smokeReport</c> i kończy proces kodem <see cref="ExitCode"/>.</summary>
/// <param name="Steps">Przebyte kroki w kolejności: <c>window</c>, <c>hello</c>, <c>stop</c>.</param>
/// <param name="Failure">Pierwszy powód porażki przebiegu albo <c>null</c>.</param>
/// <param name="ErrorCode">Kod z <see cref="CommandFailed"/>; pierwszy, gdy zawiodły obie komendy.</param>
/// <param name="StopFailure">Powód porażki zamknięcia przeglądarki albo <c>null</c>.</param>
public sealed record SmokeReport(
    string AppId,
    ExitCode ExitCode,
    IReadOnlyList<string> Steps,
    string? Failure,
    ErrorCode? ErrorCode,
    string? StopFailure)
{
    public bool Passed => ExitCode == ExitCode.Ok;

    public IReadOnlyDictionary<string, object?> ToLogData() => new Dictionary<string, object?>
    {
        ["appId"] = AppId,
        ["passed"] = Passed,
        ["exitCode"] = (int)ExitCode,
        ["steps"] = Steps,
        ["failure"] = Failure,
        ["errorCode"] = ErrorCode is { } code ? JsonNamingPolicy.CamelCase.ConvertName(code.ToString()) : null,
        ["stopFailure"] = StopFailure,
    };
}

/// <summary>Reakcja automatu: komenda stopu do wysłania, końcowy raport albo nic.</summary>
public sealed record SmokeFlowStep(StopApp? Stop, SmokeReport? Report);

/// <summary>
/// Czysty automat przebiegu <c>--smoke</c> (AD-3, AD-13), bez I/O i bez czasu; termin zgłasza App przez
/// <see cref="DeadlinePassed"/>. Fazy: <c>Starting</c> trwa do pary <see cref="PageHelloAccepted"/> i potwierdzenia startu,
/// w dowolnej kolejności, albo do pierwszej porażki, i oba końce dają <see cref="StopApp"/>, bo przeglądarka uruchomiona
/// przez smoke zawsze musi się zamknąć. Stop przed potwierdzeniem startu przerwałby <c>Page.navigate</c> i dał fałszywy wpis
/// <c>warn</c>. <see cref="PageSessionReady"/> nie jest dowodem: przychodzi też po reconnekcie bez <c>hello</c>. <c>Stopping</c> daje
/// raport po wyniku stopu albo po terminie; w <c>Done</c> wszystko jest ignorowane. Klasa nie jest bezpieczna wątkowo: używa jej tylko pętla runnera.
/// </summary>
/// <param name="appId">Aplikacja przebiegu.</param>
/// <param name="service"><c>service</c> z wpisu <c>apps.json</c>, z którym <c>hello</c> musi się zgadzać.</param>
public sealed class SmokeFlow(string appId, string service)
{
    /// <summary>
    /// Termin <c>hello</c>: większy od domyślnych 15 s CDP i 20 s szukania okna, więc tamte porażki przychodzą jako
    /// <see cref="CommandFailed"/>, oraz od 45 s z <c>check-browserhost-tracer.ps1</c>.
    /// </summary>
    public static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Dolna granica terminu stopu: host zamyka do 3 s + 5 s, a koniec procesu przed tym czasem przerwałby <c>KillTree</c>.</summary>
    private static readonly TimeSpan MinStopTimeout = TimeSpan.FromSeconds(10);

    private const long StartCmdId = 1;
    private const long StopCmdId = 2;

    private const string WindowStep = "window";
    private const string HelloStep = "hello";
    private const string StopStep = "stop";

    private static readonly SmokeFlowStep Nothing = new(null, null);

    private readonly List<string> _steps = [];
    private Phase _phase = Phase.Starting;
    private bool _helloAccepted;
    private bool _startCompleted;
    private string? _failure;
    private ErrorCode? _errorCode;

    private enum Phase
    {
        Starting,
        Stopping,
        Done,
    }

    /// <summary>Termin stopu z <c>stoppingTimeout</c> configu, nie krótszy niż budżet zamknięcia hosta.</summary>
    public static TimeSpan StopTimeout(int stoppingTimeoutSeconds)
    {
        var configured = TimeSpan.FromSeconds(stoppingTimeoutSeconds);
        return configured > MinStopTimeout ? configured : MinStopTimeout;
    }

    /// <summary>Raport odrzucenia przed startem przeglądarki albo <c>null</c>, gdy <paramref name="appId"/> to aplikacja <c>web</c>.</summary>
    public static SmokeReport? Reject(AppsConfig apps, string appId)
    {
        ArgumentNullException.ThrowIfNull(apps);

        return apps.Apps.FirstOrDefault(app => app.Id == appId) switch
        {
            null => Failed(appId, "unknownApp", ExitCode.SmokeFailed),
            WebApp => null,
            _ => Failed(appId, "notWebApp", ExitCode.SmokeFailed),
        };
    }

    /// <summary>Raport przebiegu, który nie doszedł do startu przez zły config.</summary>
    public static SmokeReport ConfigInvalid(string appId) => Failed(appId, "configInvalid", ExitCode.ConfigInvalid);

    /// <summary>Raport przebiegu przerwanego nieoczekiwanym wyjątkiem w App.</summary>
    public static SmokeReport Unexpected(string appId) => Failed(appId, "unexpected", ExitCode.SmokeFailed);

    public StartApp Begin() => new(StartCmdId, appId);

    public SmokeFlowStep Handle(IOrchestratorMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return _phase switch
        {
            Phase.Starting => HandleStarting(message),
            Phase.Stopping => HandleStopping(message),
            _ => Nothing,
        };
    }

    /// <summary>
    /// Minął termin bieżącej fazy: w <c>Starting</c> to brak <c>hello</c> albo, po <c>hello</c>, brak potwierdzenia startu;
    /// w <c>Stopping</c> brak wyniku stopu.
    /// </summary>
    public SmokeFlowStep DeadlinePassed() => _phase switch
    {
        Phase.Starting => FailStart(_helloAccepted ? "startTimeout" : "helloTimeout"),
        Phase.Stopping => Finish("stopTimeout"),
        _ => Nothing,
    };

    private SmokeFlowStep HandleStarting(IOrchestratorMessage message)
    {
        switch (message)
        {
            case AppWindowAttached attached when attached.AppId == appId:
                AddStep(WindowStep);
                return Nothing;
            case PageHelloAccepted accepted when accepted.AppId == appId:
                return OnHello(accepted.Hello);
            case CommandCompleted completed when completed.CmdId == StartCmdId:
                _startCompleted = true;
                return StopWhenStartedAndGreeted();
            case CommandFailed failed when failed.CmdId == StartCmdId:
                _errorCode = failed.ErrorCode;
                return FailStart("commandFailed");
            case ProcessExited exited when exited.AppId == appId:
                return FailStart("processExited");
            case CdpLost lost when lost.AppId == appId:
                return FailStart("cdpLost");
            case PageVersionRejected rejected when rejected.AppId == appId:
                return FailStart("pageVersionRejected");
            default:
                return Nothing;
        }
    }

    private SmokeFlowStep OnHello(PageHello hello)
    {
        if (hello.Webdriver)
        {
            return FailStart("webdriverDetected");
        }

        if (hello.Service != service)
        {
            return FailStart("serviceMismatch");
        }

        AddStep(HelloStep);
        _helloAccepted = true;
        return StopWhenStartedAndGreeted();
    }

    private SmokeFlowStep StopWhenStartedAndGreeted() => _helloAccepted && _startCompleted ? BeginStop() : Nothing;

    private SmokeFlowStep HandleStopping(IOrchestratorMessage message)
    {
        switch (message)
        {
            case CommandCompleted completed when completed.CmdId == StopCmdId:
                AddStep(StopStep);
                return Finish(stopFailure: null);
            case CommandFailed failed when failed.CmdId == StopCmdId:
                _errorCode ??= failed.ErrorCode;
                return Finish("commandFailed");
            default:
                return Nothing;
        }
    }

    private void AddStep(string step)
    {
        if (!_steps.Contains(step))
        {
            _steps.Add(step);
        }
    }

    private SmokeFlowStep FailStart(string failure)
    {
        _failure = failure;
        return BeginStop();
    }

    private SmokeFlowStep BeginStop()
    {
        _phase = Phase.Stopping;
        return new SmokeFlowStep(new StopApp(StopCmdId, appId), null);
    }

    private SmokeFlowStep Finish(string? stopFailure)
    {
        _phase = Phase.Done;
        var code = _failure is null && stopFailure is null ? ExitCode.Ok : ExitCode.SmokeFailed;
        return new SmokeFlowStep(null, new SmokeReport(appId, code, _steps.ToArray(), _failure, _errorCode, stopFailure));
    }

    private static SmokeReport Failed(string appId, string failure, ExitCode code) =>
        new(appId, code, [], failure, null, null);
}
