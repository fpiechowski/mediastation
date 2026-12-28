using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts;

/// <summary>
/// The "no host" adapter: <see cref="StartApp"/> and <see cref="StopApp"/> do nothing but log <c>startWithoutHost</c>/<c>stopWithoutHost</c>
/// and answer <see cref="CommandFailed"/> with the same <c>cmdId</c> (AD-4). <see cref="ProbeExisting"/> is the third no-op: no host means nothing
/// to adopt, so the probe stays silent without an event or a log entry (silence is the right answer). The fourth is
/// <see cref="RenewSession"/>: without CDP there is no session to renew, so the command stays silent too. So do
/// <see cref="SendPageAction"/>, <see cref="SendPageBack"/>, <see cref="SendPagePause"/> and <see cref="SendPagePrepareClose"/>: the Orchestrator
/// sends them only to the <c>web</c> host, and there is no page here.
/// Every <see cref="AppType"/> has a host now, so the composition root builds this adapter only for a future type without one
/// (see <see cref="HostChoice.Missing"/>); tests use it too.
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

    /// <summary>No host, no entries to keep.</summary>
    public void SetRegistry(SetAppRegistry command)
    {
        ArgumentNullException.ThrowIfNull(command);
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

    /// <summary>No host, no <c>quit</c>: the failure goes to the Orchestrator, which then asks the computer.</summary>
    public void QuitGame(QuitGame command)
    {
        ArgumentNullException.ThrowIfNull(command);

        _log.Warn(Src, "quitWithoutHost", new Dictionary<string, object?>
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

    /// <summary>No host, no page: silent like <see cref="Renew"/>, and the deadline of the Orchestrator goes Home.</summary>
    public void NavigateBack(NavigateBack command)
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
