using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Orchestrator;

namespace MediaStation.App.Hosts.Browser;

/// <summary>
/// The part of the BrowserHost for an own website tile (AD-31): the same Edge start as for a <c>web</c> app, but on a port that
/// the host picks, with only the small script of the tile and its binding in an isolated world, Back through the history of the
/// browser, and the adoption of a running tile without a navigation. No entry of this part carries the address, the title or an
/// exception text.
/// </summary>
internal sealed partial class BrowserHost
{
    [GeneratedRegex(@"^net::ERR_[A-Z0-9_]+\z")]
    private static partial Regex NetError();

    /// <summary>The step back of a history: the entry to go to, or <c>null</c> on the first page.</summary>
    internal readonly record struct HistoryStep(long? EntryId);

    /// <summary>
    /// The first port of the AD-11 range that no <c>web</c> app of <c>apps.json</c> has, that nothing listens on and that no
    /// other session holds; the session takes it at once. <c>null</c> when there is none.
    /// </summary>
    private int? PickWebsitePort(Session session)
    {
        var range = Enumerable.Range(ConfigValidation.CdpPortMin, ConfigValidation.CdpPortMax - ConfigValidation.CdpPortMin + 1).ToArray();

        // The listener table is read before the lock: it is a system call.
        var taken = range.Where(_isPortInUse).ToHashSet();
        taken.UnionWith(_apps.Values.OfType<WebApp>().Select(static app => app.CdpPort));
        lock (_gate)
        {
            taken.UnionWith(_sessions.Values.Where(other => !ReferenceEquals(other, session)).Select(static other => other.CdpPort));
            foreach (var port in range)
            {
                if (!taken.Contains(port))
                {
                    session.CdpPort = port;
                    return port;
                }
            }
        }

        return null;
    }

    private async Task ConnectWebsiteCdpAsync(StartApp command, WebsiteApp app, int port, string script, Session session, CancellationToken token)
    {
        if (await AttachCdpAsync(command, app.Id, port, session, token).ConfigureAwait(false) is not { } cdp)
        {
            return;
        }

        try
        {
            await InstallWebsiteAsync(cdp, script, addBinding: true, token).ConfigureAwait(false);
            var confirmed = await ConfirmVersionAsync(cdp, app.Id, session, token).ConfigureAwait(false);

            // As for a web app, the navigation does not count against the CDP deadline.
            var navigated = await cdp.SendAsync("Page.navigate", new Dictionary<string, object?> { ["url"] = new Uri(app.Url).AbsoluteUri }, session.StopToken).ConfigureAwait(false);
            if (navigated.ValueKind == JsonValueKind.Object
                && navigated.TryGetProperty("errorText", out var errorText)
                && errorText.ValueKind == JsonValueKind.String
                && errorText.GetString() is { Length: > 0 } error)
            {
                var data = new Dictionary<string, object?> { ["appId"] = app.Id };
                if (NetError().IsMatch(error))
                {
                    // Only a browser error name: another text could hold the address.
                    data["errorText"] = error;
                }

                _log.Warn(Src, "pageNavigateFailed", data);
            }

            _log.Info(Src, "cdpConnected", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["cdpPort"] = port,
                ["browserVersion"] = BrowserVersion.Format(confirmed),
            });
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            session.Detach(cdp);
            cdp.Dispose();
            CdpFailed(command, app.Id, port, session, "setupFailed", null);
            return;
        }

        session.MarkReady(script);
        _post(new CommandCompleted(command.CmdId));
        WatchCdp(session, app, script, cdp);
        _ = ObserveSiteWindowsAsync(session);
    }

    /// <summary>
    /// CDP after the adoption of a website tile (AD-31): the port of its command line (<paramref name="port"/> is 0 without one),
    /// <c>Page.enable</c> and the script for the next documents, and nothing else: no question to the page, no reload and no
    /// navigation. The binding comes with the first new document, so until then only the Keyboard button opens the keyboard.
    /// A failure with a live root gives <c>cdpUnavailable</c> and <see cref="CdpLost"/>, and the session stays for Close and Restart.
    /// </summary>
    private async Task AdoptWebsiteCdpAsync(WebsiteApp app, Session session, int port)
    {
        var assets = LoadWebsiteAssets();
        if (assets.InitScript is not { } script)
        {
            AdoptedCdpFailed(app.Id, port, session, assets.Reason ?? "pageAssetInvalid", assets.File, null);
            return;
        }

        if (port == 0)
        {
            AdoptedCdpFailed(app.Id, port, session, "noDebuggingPort", null, null);
            return;
        }

        using var deadline = new CancellationTokenSource(_cdpConnectTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
        if (await AttachAdoptedCdpAsync(app.Id, port, session, linked.Token).ConfigureAwait(false) is not { } cdp)
        {
            return;
        }

        try
        {
            await InstallWebsiteAsync(cdp, script, addBinding: false, linked.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            session.Detach(cdp);
            cdp.Dispose();
            AdoptedCdpFailed(app.Id, port, session, "setupFailed", null, null);
            return;
        }

        if (!session.IsCurrent(cdp))
        {
            session.Detach(cdp);
            cdp.Dispose();
            AdoptedCdpFailed(app.Id, port, session, "setupFailed", null, null);
            return;
        }

        _log.Info(Src, "cdpConnected", new Dictionary<string, object?>
        {
            ["appId"] = app.Id,
            ["cdpPort"] = port,
            ["adopted"] = true,
        });
        session.MarkReady(script);
        WatchCdp(session, app, script, cdp);
        _ = ObserveSiteWindowsAsync(session);
    }

    /// <summary>
    /// Goes one entry back in the history of the current page (AD-31), fire-and-forget: <see cref="PageBackAnswered"/> with <c>handled: true</c> after the
    /// step, with <c>handled: false</c> on the first page of the main window. On the first page of a page that the tile opened, Back closes it
    /// and answers <c>handled: true</c>. Without an answer within <see cref="BackPolicy.PageAnswerTimeout"/> the
    /// Orchestrator goes home, and a late history does not move the page.
    /// </summary>
    public void NavigateBack(NavigateBack command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = NavigateBackAsync(command);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    private async Task NavigateBackAsync(NavigateBack command)
    {
        try
        {
            Session? session;
            lock (_gate)
            {
                _sessions.TryGetValue(command.AppId, out session);
            }

            if (session is null)
            {
                DropNavigateBack(command, "noSession");
                return;
            }

            var (page, channel) = BackTarget(session);
            if (channel is not { } cdp)
            {
                DropNavigateBack(command, "noChannel");
                return;
            }

            using var deadline = new CancellationTokenSource(BackPolicy.PageAnswerTimeout, _time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
            try
            {
                var reply = await cdp.SendAsync("Page.getNavigationHistory", null, linked.Token).ConfigureAwait(false);
                if (PreviousPage(reply) is not { } step)
                {
                    DropNavigateBack(command, "badReply");
                    return;
                }

                if (step.EntryId is { } entryId)
                {
                    // A history that came too late must not move the page after the exit to the home screen.
                    linked.Token.ThrowIfCancellationRequested();
                    await cdp.SendAsync("Page.navigateToHistoryEntry", new Dictionary<string, object?> { ["entryId"] = entryId }, linked.Token).ConfigureAwait(false);
                }
                else if (page is not null)
                {
                    linked.Token.ThrowIfCancellationRequested();
                    await ClosePageAsync(session, page, cdp, linked.Token).ConfigureAwait(false);
                }

                _post(new PageBackAnswered(command.AppId, command.CmdId, step.EntryId is not null || page is not null));
            }
            catch (CdpException) when (page is not null && cdp.Closed.IsCompleted && !session.Stopping)
            {
                // The page closed its window while Back asked it: the user is on the window below, so the tile stays.
                _post(new PageBackAnswered(command.AppId, command.CmdId, true));
            }
            catch (CdpException)
            {
                DropNavigateBack(command, "sendFailed");
            }
            catch (OperationCanceledException) when (!session.StopToken.IsCancellationRequested)
            {
                DropNavigateBack(command, "timeout");
            }
            catch (OperationCanceledException)
            {
                // The session is closing: nothing is left to go back.
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    private void DropNavigateBack(NavigateBack command, string reason) =>
        _log.Warn(Src, "navigateBackDropped", new Dictionary<string, object?>
        {
            ["appId"] = command.AppId,
            ["cmdId"] = command.CmdId,
            ["reason"] = reason,
        });

    /// <summary>
    /// The first-page rule of a <c>Page.getNavigationHistory</c> reply, pure. The first entry, or the second one over the
    /// blank page of the start (<see cref="BrowserLaunch.InitialUrl"/>), is the first page. <c>null</c> for a reply of another shape.
    /// </summary>
    internal static HistoryStep? PreviousPage(JsonElement reply)
    {
        if (reply.ValueKind != JsonValueKind.Object
            || !reply.TryGetProperty("currentIndex", out var current)
            || current.ValueKind != JsonValueKind.Number
            || !current.TryGetInt32(out var index)
            || !reply.TryGetProperty("entries", out var entries)
            || entries.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        if (index <= 0)
        {
            return new HistoryStep(null);
        }

        if (index >= entries.GetArrayLength())
        {
            return null;
        }

        var previous = entries[index - 1];
        if (previous.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (index == 1
            && previous.TryGetProperty("url", out var url)
            && url.ValueKind == JsonValueKind.String
            && url.GetString() == BrowserLaunch.InitialUrl)
        {
            return new HistoryStep(null);
        }

        return previous.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var entryId)
            ? new HistoryStep(entryId)
            : null;
    }
}
