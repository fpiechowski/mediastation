using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts;

/// <summary>
/// Adapter „brak hosta” do czasu epik hostów: <see cref="StartApp"/> i <see cref="StopApp"/> nie robią niczego,
/// tylko logują <c>startWithoutHost</c>/<c>stopWithoutHost</c> i odpowiadają <see cref="CommandFailed"/> z tym samym
/// <c>cmdId</c> (AD-4). <see cref="ProbeExisting"/> jest trzecim no-opem: brak hosta to brak czegokolwiek do
/// adopcji, więc sonda milczy bez Eventu i bez wpisu logu (cisza jest poprawną odpowiedzią). Czwartym jest
/// <see cref="RenewSession"/>: bez CDP nie ma sesji do odświeżenia, więc komenda też milczy. Tak samo
/// <see cref="SendPageAction"/>, <see cref="SendPageBack"/>, <see cref="SendPagePause"/> i <see cref="SendPagePrepareClose"/>: Orchestrator wysyła je tylko do hosta <c>web</c>, a tu nie ma strony.
/// Composition root stawia po jednym adapterze na <see cref="AppType"/>, żeby epiki hostów podmieniały osobno.
/// </summary>
public sealed class MissingHostPort : IAppHostPort
{
    /// <summary>Źródło wpisów logu adaptera hosta.</summary>
    public const string Src = "host";

    private readonly ILog _log;
    private readonly Action<IOrchestratorMessage> _post;

    public MissingHostPort(ILog log, Action<IOrchestratorMessage> post)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);

        _log = log;
        _post = post;
    }

    /// <summary>Loguje jawny fakt braku hosta startu i wkłada wynik komendy do kolejki Orchestratora; nie rzuca.</summary>
    public void Start(StartApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _log.Warn(Src, "startWithoutHost", new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
        });

        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    /// <summary>Loguje jawny fakt braku hosta stopu i wkłada wynik komendy do kolejki Orchestratora; nie rzuca.</summary>
    public void Stop(StopApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _log.Warn(Src, "stopWithoutHost", new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
        });

        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    /// <summary>
    /// Brak hosta to brak żywej aplikacji do adopcji, więc sonda milczy: bez Eventu i bez wpisu logu (cmdId nie ma
    /// korelacji, a <c>warn</c> per aplikacja przy każdym starcie byłby stałym szumem).
    /// </summary>
    public void Probe(ProbeExisting command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>
    /// Brak hosta to brak sesji CDP do odświeżenia, więc komenda milczy: bez Eventu i bez wpisu logu — wynik
    /// nie jest korelowany, a <c>warn</c> przy każdym wybudzeniu byłby stałym szumem.
    /// </summary>
    public void Renew(RenewSession command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Brak hosta to brak strony: komenda milczy jak <see cref="Renew"/>, bez Eventu i bez wpisu logu.</summary>
    public void SendAction(SendPageAction command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Brak hosta to brak strony: komenda milczy jak <see cref="Renew"/>, a wyjście daje termin w Orchestratorze.</summary>
    public void SendBack(SendPageBack command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Brak hosta to brak strony: komenda milczy jak <see cref="Renew"/>, a resztę opuszczenia daje termin w Orchestratorze.</summary>
    public void SendPause(SendPagePause command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Brak hosta to brak strony: komenda milczy jak <see cref="Renew"/>, a <see cref="StopApp"/> daje termin w Orchestratorze.</summary>
    public void SendPrepareClose(SendPagePrepareClose command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>No host means no page: the command stays silent like <see cref="Renew"/>, without an Event or a log entry.</summary>
    public void SendOsk(SendPageOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }
}
