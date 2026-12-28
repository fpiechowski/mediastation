using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Orchestrator;

/// <summary>
/// Jedno wyjście Orchestratora do wykonawców (decyzja epiki): <see cref="StartApp"/>, <see cref="StopApp"/>, <see cref="QuitGame"/>,
/// <see cref="ProbeExisting"/>, <see cref="RenewSession"/>, <see cref="SendPageAction"/>, <see cref="SendPageBack"/>, <see cref="NavigateBack"/>, <see cref="SendPagePause"/> i <see cref="SendPagePrepareClose"/> i <see cref="SendPageOsk"/> trafiają do hosta wybranego po <see cref="AppType"/>
/// z mapy <c>appId → AppType</c> z ostatniego <see cref="SetAppRegistry"/> (AD-25), komendy okienkowe do <see cref="IWindowManagerPort"/>, komendy audio do <see cref="IAudioRouterPort"/>, komendy timerów
/// do <see cref="ITimerPort"/>, <see cref="SendKey"/> do <see cref="IKeyInjectionPort"/>, <see cref="ShowOsk"/>, <see cref="HideOsk"/>,
/// <see cref="SendOskAction"/>, <see cref="FocusOskDone"/> i <see cref="SetLanguage"/> do <see cref="IOskPort"/>, <see cref="ReadAutostart"/> i <see cref="SetAutostart"/>
/// do <see cref="IAutostartPort"/>, <see cref="ReadPrograms"/> do <see cref="IProgramListPort"/>, <see cref="CheckAvailability"/> to <see cref="IAvailabilityPort"/> (which also takes each <see cref="SetAppRegistry"/>), a <see cref="SetInputRouting"/>
/// do <see cref="IInputRoutingPort"/>, <see cref="ReadMoonlightStore"/>, <see cref="AskMoonlightComputers"/> and <see cref="ReadMoonlightGames"/> to <see cref="IMoonlightCatalog"/>, <see cref="FindMoonlightProgram"/>, <see cref="InspectMoonlightProgram"/> and <see cref="UseMoonlightProgram"/> to <see cref="IMoonlightProgramPort"/>, <see cref="RepairConfig"/> and <see cref="RequestRestart"/> to <see cref="IConfigRecoveryPort"/>. Komenda bez portu i komenda dla nieznanej aplikacji kończą się wpisem
/// <c>warn</c>, nigdy wyjątkiem.
/// <see cref="SetAppRegistry"/> goes once to each distinct host. An app command with an unknown <c>appId</c> is also answered with
/// <see cref="CommandFailed"/> <see cref="ErrorCode.AppNotRegistered"/>.
/// </summary>
public sealed class CommandRouter
{
    private const string Src = "orchestrator";

    /// <summary>Replaced by each <see cref="SetAppRegistry"/>; only the thread of <see cref="Dispatch"/> reads and writes it.</summary>
    private IReadOnlyDictionary<string, AppType> _appTypes = new Dictionary<string, AppType>(StringComparer.Ordinal);
    private readonly IReadOnlyDictionary<AppType, IAppHostPort> _hosts;
    private readonly IWindowManagerPort _windowManager;
    private readonly IAudioRouterPort _audioRouter;
    private readonly IInputRoutingPort _inputRouting;
    private readonly IKeyInjectionPort _keyInjection;
    private readonly ITimerPort _timers;
    private readonly IOskPort _osk;
    private readonly IUpdatePort? _update;
    private readonly IUpdaterPort? _updater;
    private readonly IPreferencesPort? _preferences;
    private readonly IAutostartPort? _autostart;
    private readonly IAvailabilityPort? _availability;
    private readonly IProgramListPort? _programs;
    private readonly IMoonlightCatalog? _moonlight;
    private readonly IMoonlightProgramPort? _moonlightProgram;
    private readonly IConfigRecoveryPort? _configRecovery;
    private readonly Action<IOrchestratorMessage>? _post;
    private readonly ILog _log;

    public CommandRouter(
        IReadOnlyDictionary<AppType, IAppHostPort> hosts,
        IWindowManagerPort windowManager,
        IAudioRouterPort audioRouter,
        IInputRoutingPort inputRouting,
        IKeyInjectionPort keyInjection,
        ITimerPort timers,
        IOskPort osk,
        ILog log,
        IUpdatePort? update = null,
        IUpdaterPort? updater = null,
        IPreferencesPort? preferences = null,
        IAutostartPort? autostart = null,
        Action<IOrchestratorMessage>? post = null,
        IAvailabilityPort? availability = null,
        IProgramListPort? programs = null,
        IMoonlightCatalog? moonlight = null,
        IConfigRecoveryPort? configRecovery = null,
        IMoonlightProgramPort? moonlightProgram = null)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(windowManager);
        ArgumentNullException.ThrowIfNull(audioRouter);
        ArgumentNullException.ThrowIfNull(inputRouting);
        ArgumentNullException.ThrowIfNull(keyInjection);
        ArgumentNullException.ThrowIfNull(timers);
        ArgumentNullException.ThrowIfNull(osk);
        ArgumentNullException.ThrowIfNull(log);

        _hosts = hosts;
        _windowManager = windowManager;
        _audioRouter = audioRouter;
        _inputRouting = inputRouting;
        _keyInjection = keyInjection;
        _timers = timers;
        _osk = osk;
        _update = update;
        _updater = updater;
        _preferences = preferences;
        _autostart = autostart;
        _availability = availability;
        _programs = programs;
        _moonlight = moonlight;
        _moonlightProgram = moonlightProgram;
        _configRecovery = configRecovery;
        _post = post;
        _log = log;
    }

    /// <summary>Wysyła komendy z jednego kroku Orchestratora do portów po typie komendy i <see cref="AppType"/>.</summary>
    public void Dispatch(IReadOnlyList<Command> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);

        foreach (var command in commands)
        {
            switch (command)
            {
                case SetAppRegistry registry:
                    Register(registry);
                    break;
                case StartApp start:
                    if (TryGetHost(start.CmdId, start.AppId, out var startHost))
                    {
                        startHost.Start(start);
                    }

                    break;
                case StopApp stop:
                    if (TryGetHost(stop.CmdId, stop.AppId, out var stopHost))
                    {
                        stopHost.Stop(stop);
                    }

                    break;
                case QuitGame quit:
                    if (TryGetHost(quit.CmdId, quit.AppId, out var quitHost))
                    {
                        quitHost.QuitGame(quit);
                    }

                    break;
                case ProbeExisting probe:
                    if (TryGetHost(probe.CmdId, probe.AppId, out var probeHost))
                    {
                        probeHost.Probe(probe);
                    }

                    break;
                case RenewSession renew:
                    if (TryGetHost(renew.CmdId, renew.AppId, out var renewHost))
                    {
                        renewHost.Renew(renew);
                    }

                    break;
                case SendPageAction send:
                    if (TryGetHost(send.CmdId, send.AppId, out var sendHost))
                    {
                        sendHost.SendAction(send);
                    }

                    break;
                case SendPageBack back:
                    if (TryGetHost(back.CmdId, back.AppId, out var backHost))
                    {
                        backHost.SendBack(back);
                    }

                    break;
                case NavigateBack navigate:
                    if (TryGetHost(navigate.CmdId, navigate.AppId, out var navigateHost))
                    {
                        navigateHost.NavigateBack(navigate);
                    }

                    break;
                case SendPagePause pause:
                    if (TryGetHost(pause.CmdId, pause.AppId, out var pauseHost))
                    {
                        pauseHost.SendPause(pause);
                    }

                    break;
                case SendPagePrepareClose prepareClose:
                    if (TryGetHost(prepareClose.CmdId, prepareClose.AppId, out var prepareCloseHost))
                    {
                        prepareCloseHost.SendPrepareClose(prepareClose);
                    }

                    break;
                case SendPageOsk osk:
                    if (TryGetHost(osk.CmdId, osk.AppId, out var oskHost))
                    {
                        oskHost.SendOsk(osk);
                    }

                    break;
                case WindowCommand window:
                    _windowManager.Execute(window);
                    break;
                case AudioCommand audio:
                    _audioRouter.Execute(audio);
                    break;
                case TimerCommand timer:
                    _timers.Execute(timer);
                    break;
                case SetInputRouting routing:
                    _inputRouting.Execute(routing);
                    break;
                case SetInputMap map:
                    _inputRouting.Execute(map);
                    break;
                case SetManagedWindows managed:
                    _inputRouting.Execute(managed);
                    break;
                case SendKey key:
                    _keyInjection.Execute(key);
                    break;
                case ShowOsk show:
                    _osk.Show(show);
                    break;
                case HideOsk hide:
                    _osk.Hide(hide);
                    break;
                case SetOskTarget setTarget:
                    _osk.SetTarget(setTarget);
                    break;
                case SendOskAction oskAction:
                    _osk.Deliver(oskAction);
                    break;
                case FocusOskDone focusDone:
                    _osk.FocusDone(focusDone);
                    break;
                case SetLanguage language:
                    _osk.SetLanguage(language);
                    break;
                case ReadAutostart read when _autostart is not null:
                    _autostart.Read(read);
                    break;
                case SetAutostart set when _autostart is not null:
                    _autostart.Set(set);
                    break;
                case CheckAvailability check when _availability is not null:
                    _availability.Check(check);
                    break;
                case ReadPrograms programs when _programs is not null:
                    _programs.Read(programs);
                    break;
                case ReadMoonlightStore readStore when _moonlight is not null:
                    _moonlight.ReadStore(readStore);
                    break;
                case AskMoonlightComputers ask when _moonlight is not null:
                    _moonlight.Ask(ask);
                    break;
                case ReadMoonlightGames games when _moonlight is not null:
                    _moonlight.ReadGames(games);
                    break;
                case FindMoonlightProgram find when _moonlightProgram is not null:
                    _moonlightProgram.Find(find);
                    break;
                case InspectMoonlightProgram inspect when _moonlightProgram is not null:
                    _moonlightProgram.Inspect(inspect);
                    break;
                case UseMoonlightProgram use when _moonlightProgram is not null:
                    _moonlightProgram.Use(use);
                    break;
                case ApplyUpdate apply when _update is not null:
                    _update.Apply(apply);
                    break;
                case CheckForUpdate check when _updater is not null:
                    _updater.Check(check);
                    break;
                case DownloadUpdate download when _updater is not null:
                    _updater.Download(download);
                    break;
                case ApplyPreferenceChange preference when _preferences is not null:
                    _preferences.Apply(preference);
                    break;
                case RepairConfig repair when _configRecovery is not null:
                    _configRecovery.Repair(repair);
                    break;
                case RequestRestart restart when _configRecovery is not null:
                    _configRecovery.Restart(restart);
                    break;
                default:
                    _log.Warn(Src, "commandWithoutPort", new Dictionary<string, object?>
                    {
                        ["cmdId"] = command.CmdId,
                        ["type"] = command.GetType().Name,
                    });
                    break;
            }
        }
    }

    private void Register(SetAppRegistry registry)
    {
        var appTypes = new Dictionary<string, AppType>(StringComparer.Ordinal);
        foreach (var entry in registry.Entries)
        {
            appTypes[entry.Id] = AppEntry.AppTypeOf(entry);
        }

        _appTypes = appTypes;
        _availability?.SetRegistry(registry);
        foreach (var host in _hosts.Values.Distinct())
        {
            host.SetRegistry(registry);
        }
    }

    /// <summary>
    /// Wspólne wyjście do hosta dla komend aplikacji: nieznana aplikacja (<c>commandForUnknownApp</c>)
    /// i brak hosta dla jej typu (<c>commandWithoutPort</c>) to <c>warn</c> bez wyjątku.
    /// </summary>
    private bool TryGetHost(long cmdId, string appId, out IAppHostPort host)
    {
        if (!_appTypes.TryGetValue(appId, out var appType))
        {
            _log.Warn(Src, "commandForUnknownApp", new Dictionary<string, object?>
            {
                ["cmdId"] = cmdId,
                ["appId"] = appId,
            });
            _post?.Invoke(new CommandFailed(cmdId, ErrorCode.AppNotRegistered));
            host = null!;
            return false;
        }

        if (!_hosts.TryGetValue(appType, out var resolved))
        {
            _log.Warn(Src, "commandWithoutPort", new Dictionary<string, object?>
            {
                ["cmdId"] = cmdId,
                ["appId"] = appId,
                ["appType"] = appType,
            });
            host = null!;
            return false;
        }

        host = resolved;
        return true;
    }
}
