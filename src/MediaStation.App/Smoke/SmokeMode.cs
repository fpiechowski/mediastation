using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using MediaStation.Core.Smoke;

namespace MediaStation.App.Smoke;

/// <summary>
/// Sekwencja trybu <c>--smoke</c> (AD-13), bez WPF: config, odrzucenie, fabryki hosta i WindowManagera, <see cref="SmokeRunner"/>, jeden wpis
/// <c>smokeReport</c> i zakończenie procesu kodem raportu. Seamy podaje <c>CompositionRoot</c>, więc każda gałąź wykonuje się w <c>dotnet test</c>.
/// WindowManager powstaje po hoście, a obie fabryki przed startem przeglądarki, więc wyjątek fabryki nie zostawia uruchomionej przeglądarki.
/// </summary>
internal static class SmokeMode
{
    private const string Src = "app";

    public static async Task RunAsync(
        ILog log,
        TimeProvider time,
        string appId,
        Func<ConfigResult> loadConfig,
        Func<LoadedConfig, Action<IOrchestratorMessage>, IAppHostPort> createHost,
        Func<Action<IOrchestratorMessage>, IWindowManagerPort> createWindowManager,
        Action<int> shutdown)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(shutdown);

        var report = await ReportAsync(log, time, appId, loadConfig, createHost, createWindowManager).ConfigureAwait(false);
        log.Write(report.Passed ? LogLevel.Info : LogLevel.Error, Src, "smokeReport", report.ToLogData());
        shutdown((int)report.ExitCode);
    }

    private static async Task<SmokeReport> ReportAsync(
        ILog log,
        TimeProvider time,
        string appId,
        Func<ConfigResult> loadConfig,
        Func<LoadedConfig, Action<IOrchestratorMessage>, IAppHostPort> createHost,
        Func<Action<IOrchestratorMessage>, IWindowManagerPort> createWindowManager)
    {
        IWindowManagerPort? windowManager = null;
        try
        {
            if (loadConfig().Config is not { } config)
            {
                return SmokeFlow.ConfigInvalid(appId);
            }

            if (SmokeFlow.Reject(config.Apps, appId) is { } rejected)
            {
                return rejected;
            }

            var service = config.Apps.Apps.OfType<WebApp>().First(app => app.Id == appId).Service;
            var runner = new SmokeRunner(new SmokeFlow(appId, service, SmokeFlow.StopTimeout(config.Settings.StoppingTimeout)), time);
            var host = createHost(config, runner.Post);
            windowManager = createWindowManager(runner.Post);
            return await runner.RunAsync(host, windowManager).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Metody portów nie rzucają, a obie fabryki działają przed startem, więc wyjątek pada przed startem przeglądarki:
            // nie ma czego zamykać, a proces nie może wisieć.
            log.Error(Src, "smokeUnexpected", ex, new Dictionary<string, object?> { ["appId"] = appId });
            return SmokeFlow.Unexpected(appId);
        }
        finally
        {
            DisposeWindowManager(log, windowManager);
        }
    }

    /// <summary>Wątek WindowManagera kończy się po raporcie i przy wyjątku; błąd zwolnienia zostaje w logu i nie zmienia raportu.</summary>
    private static void DisposeWindowManager(ILog log, IWindowManagerPort? windowManager)
    {
        try
        {
            (windowManager as IDisposable)?.Dispose();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Error(Src, "smokeWindowManagerDisposeFailed", ex);
        }
    }
}
