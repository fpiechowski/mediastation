using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private async Task StartCoreAsync(StartApp command)
    {
        try
        {
            if (!_apps.TryGetValue(command.AppId, out var app))
            {
                FailStart(command, "unknownApp", errorCode: ErrorCode.AppNotRegistered);
                return;
            }

            // Start w trakcie sondy czeka na nią: bez tego nowa sesja trafiłaby w ProfileInUse, a sierota nie zginęłaby.
            await AwaitProbeAsync(app.Id).ConfigureAwait(false);
            if (TryReuseAdopted(command, app))
            {
                return;
            }

            // Zasoby strony czytane z dysku przy każdym starcie (hotfix drivera, AD-13); bez nich nic nie startuje.
            // A website tile has only its script (AD-31).
            var web = app as WebApp;
            var assets = web is null ? LoadWebsiteAssets() : LoadPageAssets(web);
            if (assets.InitScript is null || (web is not null && assets.Manifest is null))
            {
                FailStart(command, assets.Reason ?? "pageAssetInvalid", assets.File, assets.Detail);
                return;
            }

            var exe = _resolveBrowser(web?.Browser ?? BrowserKind.Edge);
            if (exe is null)
            {
                FailStart(command, "browserNotFound");
                return;
            }

            var profileDir = Path.Combine(_profilesDir, app.Id);

            // Sesja jest zarejestrowana przed startem procesu, więc Stop z luki nie ginie; ponowny start najpierw
            // zamyka poprzednią sesję, zamiast ją osierocić.
            var session = new Session(app.Id) { CdpPort = web?.CdpPort ?? 0, Website = web is null };
            Session? previous;
            lock (_gate)
            {
                _sessions.Remove(app.Id, out previous);
                _sessions[app.Id] = session;
                _exitsReported.Remove(app.Id);
            }

            if (previous is not null)
            {
                await StopSessionAsync(previous).ConfigureAwait(false);
            }

            // Kontrole po zamknięciu poprzedniej sesji (Stop czeka na wyjście jej korzenia), więc ponowny start nie
            // widzi własnej starej przeglądarki. Zajęty profil wygrywa z zajętym portem; nic nie jest uruchamiane.
            if (_isProfileInUse(profileDir))
            {
                Unregister(session);
                FailStart(command, "profileInUse", errorCode: ErrorCode.ProfileInUse, extra: ("profileDir", profileDir));
                return;
            }

            if ((web?.CdpPort ?? PickWebsitePort(session)) is not { } port)
            {
                Unregister(session);
                FailStart(command, "noFreePort", errorCode: ErrorCode.PortInUse);
                return;
            }

            if (_isPortInUse(port))
            {
                Unregister(session);
                FailStart(command, "portInUse", errorCode: ErrorCode.PortInUse, extra: ("cdpPort", port));
                return;
            }

            var args = BrowserLaunch.BuildArguments(profileDir, port);
            session.BrowserVersion = LogBrowserVersion(app.Id, exe, profileDir);

            // Termin CDP liczy się od startu procesu (AD-13), także przez czas szukania okna.
            using var cdpDeadline = new CancellationTokenSource(_cdpConnectTimeout, _time);
            using var cdpToken = CancellationTokenSource.CreateLinkedTokenSource(cdpDeadline.Token, session.StopToken);

            var process = _launcher.Start(exe, args);
            if (process is null)
            {
                Unregister(session);
                FailStart(command, "processStartFailed");
                return;
            }

            session.Process = process;
            _log.Info(Src, "appLaunch", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["commandLine"] = $"\"{exe}\" {string.Join(' ', args)}",
                ["args"] = args,
                ["cdpPort"] = port,
                ["pid"] = process.Id,
            });

            var window = await WaitForWindowAsync(session, process).ConfigureAwait(false);
            if (window is null)
            {
                Unregister(session);
                var stopped = session.StopRequested;
                var exited = process.HasExited;

                // Zawsze: Stop mógł przyjść przed przypisaniem Process i nie zabić tego drzewa (idempotentne).
                session.MarkStopping();
                process.KillTree();

                FailStart(
                    command,
                    stopped ? "stoppedDuringStart" : exited ? "launcherExited" : "windowTimeout",
                    exitCode: exited ? process.ExitCode : null);
                return;
            }

            _log.Info(Src, "appWindowAttached", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["hwnd"] = window.Hwnd,
                ["class"] = window.ClassName,
                ["rootPid"] = process.Id,
            });
            lock (_gate)
            {
                session.Windows.Start(window.Hwnd);
            }

            _post(new AppWindowAttached(app.Id, window.Hwnd, process.Id, Adopted: false));
            WatchExit(session, process);

            if (web is not null)
            {
                await ConnectCdpAsync(command, web, assets.Manifest!, assets.InitScript!, session, cdpToken.Token).ConfigureAwait(false);
            }
            else
            {
                await ConnectWebsiteCdpAsync(command, (WebsiteApp)app, port, assets.InitScript, session, cdpToken.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>Zasoby strony aplikacji: skrypt PageRuntime z configiem i manifest drivera albo powód porażki z plikiem.</summary>
    private readonly record struct PageAssets(string? InitScript, DriverManifest? Manifest, string? Reason, string? File, string? Detail);

    /// <summary>
    /// <c>runtime.js</c> i manifest drivera czytane z dysku przy każdym użyciu (hotfix drivera, AD-13), wspólne dla
    /// startu i adopcji: brak pliku to <c>pageAssetMissing</c>, pusty runtime albo zły manifest <c>pageAssetInvalid</c>.
    /// </summary>
    private PageAssets LoadPageAssets(WebApp app)
    {
        var runtimePath = Path.Combine(_pageDir, RuntimeFileName);
        var runtime = _readFile(runtimePath);
        if (string.IsNullOrWhiteSpace(runtime))
        {
            return new PageAssets(null, null, runtime is null ? "pageAssetMissing" : "pageAssetInvalid", runtimePath, null);
        }

        var manifestPath = Path.Combine(_pageDir, "drivers", app.Service, "manifest.json");
        var manifestText = _readFile(manifestPath);
        if (manifestText is null)
        {
            return new PageAssets(null, null, "pageAssetMissing", manifestPath, null);
        }

        var parsed = DriverManifest.Parse(manifestText, app.Service);
        if (parsed.Manifest is not { } manifest)
        {
            return new PageAssets(null, null, "pageAssetInvalid", manifestPath, parsed.Reason);
        }

        var initScript = BrowserLaunch.BuildInitScript(runtime, PageProtocol.BindingName, PageProtocol.DeliverEventName, app.Service, manifest.DriverVersion, app.Pointer);
        return new PageAssets(initScript, manifest, null, null, null);
    }

    /// <summary>
    /// The script of a website tile, <c>page\website.js</c>, read from the disk at each use as the runtime of a <c>web</c> app:
    /// no file is <c>pageAssetMissing</c>, an empty one <c>pageAssetInvalid</c>. It has no manifest (AD-31).
    /// </summary>
    private PageAssets LoadWebsiteAssets()
    {
        var path = Path.Combine(_pageDir, WebsiteScriptFileName);
        var source = _readFile(path);
        return string.IsNullOrWhiteSpace(source)
            ? new PageAssets(null, null, source is null ? "pageAssetMissing" : "pageAssetInvalid", path, null)
            : new PageAssets(BrowserLaunch.BuildWebsiteScript(source, PageProtocol.BindingName), null, null, null, null);
    }

    /// <summary>
    /// Wersja przed startem (AD-13): bieżąca to <c>FileVersion</c> binarki użytej do startu, poprzednia to
    /// <c>Last Version</c> profilu. Oba wpisy idą przed <c>appLaunch</c>, zanim przeglądarka nadpisze plik, więc awaria
    /// po starcie nie gubi zmiany. Nieznana wersja nie daje wpisu o zmianie. Zwraca bieżącą wersję albo <c>null</c>.
    /// </summary>
    private Version? LogBrowserVersion(string appId, string exe, string profileDir)
    {
        var current = BrowserVersion.Parse(_readFileVersion(exe));
        var previous = BrowserVersion.Parse(_readFile(Path.Combine(profileDir, LastVersionFileName)));

        _log.Info(Src, "browserVersion", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["version"] = BrowserVersion.Format(current),
            ["previous"] = BrowserVersion.Format(previous),
        });

        if (BrowserVersion.Changed(previous, current))
        {
            _log.Info(Src, "browserVersionChanged", new Dictionary<string, object?>
            {
                ["appId"] = appId,
                ["from"] = BrowserVersion.Format(previous),
                ["to"] = BrowserVersion.Format(current),
            });
        }

        return current;
    }

    /// <summary>Czeka do 20 s na główne okno w drzewie procesu; <c>null</c> po timeoucie, wyjściu procesu albo stopie.</summary>
    private async Task<WindowInfo?> WaitForWindowAsync(Session session, IHostProcess process)
    {
        var started = _time.GetTimestamp();
        while (!session.Stopping)
        {
            if (_findWindow(process.Id) is { } window)
            {
                return window;
            }

            if (process.HasExited || _time.GetElapsedTime(started) >= WindowTimeout)
            {
                return null;
            }

            try
            {
                await Task.Delay(PollInterval, _time, session.StopToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }

        return null;
    }

    private void Unregister(Session session)
    {
        lock (_gate)
        {
            if (_sessions.TryGetValue(session.AppId, out var current) && ReferenceEquals(current, session))
            {
                _sessions.Remove(session.AppId);
            }
        }
    }

    private void FailStart(
        StartApp command,
        string reason,
        string? file = null,
        string? detail = null,
        int? exitCode = null,
        ErrorCode errorCode = ErrorCode.Unexpected,
        (string Key, object? Value)? extra = null)
    {
        var data = new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
            ["reason"] = reason,
        };
        if (file is not null)
        {
            data["file"] = file;
        }

        if (detail is not null)
        {
            data["detail"] = detail;
        }

        if (exitCode is not null)
        {
            data["exitCode"] = exitCode;
        }

        if (extra is { } field)
        {
            data[field.Key] = field.Value;
        }

        _log.Warn(Src, "browserStartFailed", data);
        _post(new CommandFailed(command.CmdId, errorCode));
    }
}
