using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Shell;

/// <summary>
/// Most WebView2 postMessage z kopertą <c>{ v, type, payload }</c> (AD-16), bez typów WebView2 i WPF: widok to port
/// <see cref="IShellView"/> (adapter <see cref="CoreWebView2ShellView"/>), a wątek UI to delegat <c>scheduleOnUi</c>, więc most
/// da się testować z fake widokiem (11.4). Most sam rozstrzyga nawigację (<see cref="OnNavigationStarting"/>): tylko przepuszczona
/// nawigacja głównej ramki zrywa <c>ready</c> (DW-114). Wyjątek wysyłki (<c>COMException</c>, <c>InvalidOperationException</c>)
/// to wpis <c>shellSendFailed</c>, a reszta kolejki idzie dalej (DW-116).
/// Logika leży poza WebView2: <see cref="ShellOutbox"/> (kolejka host → UI) i <see cref="ShellMessageGate"/>
/// (walidacja UI → host). <see cref="Publish"/> i <see cref="PublishAction"/> tylko zapisują do outboxa i planują
/// jeden <see cref="Flush"/> na wątku UI (AD-14); <c>ready</c> z UI odsyła najnowszy snapshot (wpis <c>shellReady</c>), więc handshake
/// usuwa wyścig nawigacji z pierwszą publikacją.
/// A snapshot published before <c>ready</c> (or after an allowed main-frame navigation, until the next <c>ready</c>) is not sent
/// and not logged. The <c>snapshotPublished</c> entry means "a snapshot reached a page after its <c>ready</c>", the home screen
/// (11.23, DW-323). Odrzucone wiadomości trafiają do logu jako <c>bridgeMessageRejected</c>,
/// a odrzucone Actions jako <c>shellActionDropped</c>.
/// </summary>
public sealed class ShellBridge : IShellTextSink
{
    private const string Src = "shell";

    private readonly ILog _log;
    private readonly Action<global::System.Action> _scheduleOnUi;
    private readonly ShellOutbox _outbox;
    private readonly ShellMessageGate _gate;
    private readonly ShellNavigationPolicy _policy;
    private readonly Action<Intent> _postIntent;
    private readonly global::System.Action? _onHomeScreen;
    private readonly global::System.Action? _onConfigBlocked;
    private bool _homeScreenReported;
    private bool _configBlockedReported;
    private bool _pageReady;
    private IShellView? _view;

    /// <param name="scheduleOnUi">Planuje pracę na wątku UI bez czekania (w aplikacji <c>Dispatcher.BeginInvoke</c>).</param>
    /// <param name="nowMs">Zegar o skali <c>Action.TsMono</c> (patrz <see cref="ShellOutbox"/>).</param>
    /// <param name="postIntent">Kolejka Orchestratora; wołana tylko dla Intentów z origin shella.</param>
    /// <param name="onHomeScreen">
    /// Called once, after the first snapshot without config errors reached a page that had said `ready` (the home screen, ticket 11.11): the readiness signal of the supervised
    /// child. Not called for a snapshot that carries config errors, and never before a send succeeded.
    /// </param>
    /// <param name="onConfigBlocked">
    /// Called once, after the first snapshot with config errors reached a page that had said `ready` (ticket 14.4, DW-376): the config-blocked signal of the supervised child, so a supervisor on probation
    /// fails the start at once. Not called for a snapshot without config errors, never before the page said `ready` and never after the home screen was reported (the child is then ready).
    /// </param>
    public ShellBridge(ShellSnapshot snapshot, ILog log, Action<global::System.Action> scheduleOnUi, Func<long> nowMs, Action<Intent> postIntent, global::System.Action? onHomeScreen = null, global::System.Action? onConfigBlocked = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(scheduleOnUi);
        ArgumentNullException.ThrowIfNull(nowMs);
        ArgumentNullException.ThrowIfNull(postIntent);

        _outbox = new ShellOutbox(snapshot, nowMs);
        _gate = new ShellMessageGate(ShellOrigin.Uri);
        _policy = new ShellNavigationPolicy(ShellOrigin.Uri);
        _log = log;
        _scheduleOnUi = scheduleOnUi;
        _postIntent = postIntent;
        _onHomeScreen = onHomeScreen;
        _onConfigBlocked = onConfigBlocked;
    }

    /// <summary>Podłącza widok; do tego czasu nic nie jest wysyłane (snapshot czeka na <c>ready</c>).</summary>
    public void Attach(IShellView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        _view = view;
    }

    /// <summary>
    /// Decyzja dla <c>NavigationStarting</c> i <c>FrameNavigationStarting</c>: zwraca <c>Cancel</c>. Obcy URI jest anulowany
    /// z wpisem <c>navigationBlocked</c> i nie rusza stanu <c>ready</c> (anulowana nawigacja nie zostawia shella bez <c>ready</c>,
    /// DW-114); przepuszczona nawigacja głównej ramki zrywa <c>ready</c> do następnej wiadomości <c>ready</c>; ramka go nie zmienia.
    /// </summary>
    public bool OnNavigationStarting(string? uri, bool isMainFrame)
    {
        if (!_policy.IsAllowed(uri))
        {
            _log.Warn(Src, "navigationBlocked", new Dictionary<string, object?>
            {
                ["uri"] = uri,
                ["isMainFrame"] = isMainFrame,
            });
            return true;
        }

        if (isMainFrame)
        {
            _outbox.MarkNavigated();
            _pageReady = false;
        }

        return false;
    }

    /// <summary>
    /// Zapisuje najnowszy snapshot i planuje jeden flush na wątku UI. Kolejne wywołania przed flushem
    /// tylko podmieniają snapshot — wywołujący nigdy nie czeka na UI (AD-14).
    /// </summary>
    public void Publish(ShellSnapshot snapshot)
    {
        if (_outbox.PublishSnapshot(snapshot))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Dokłada Action dla Shell (po snapshocie tego samego kroku) i planuje flush; bez czekania na UI.</summary>
    public void PublishAction(Action action)
    {
        if (_outbox.PublishAction(action))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Keeps the latest settings values (AD-26) and plans one flush; never waits for the UI.</summary>
    public void PublishSettings(ShellSettings settings)
    {
        if (_outbox.PublishSettings(settings))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Keeps the latest <c>learning</c> message (AD-28) and plans one flush; never waits for the UI.</summary>
    public void PublishLearning(ShellLearning learning)
    {
        if (_outbox.PublishLearning(learning))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Keeps the latest content of the screen of a computer (AD-29) and plans one flush; never waits for the UI.</summary>
    public void PublishMoonlight(ShellMoonlight moonlight)
    {
        if (_outbox.PublishMoonlight(moonlight))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Keeps the newest program list (AD-26) and plans a flush; before <c>ready</c> it is dropped with a log entry.</summary>
    public void PublishPrograms(ShellPrograms programs)
    {
        if (_outbox.PublishPrograms(programs))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Adds the answer to one <c>changeSetting</c> and plans a flush; before <c>ready</c> it is dropped with a log entry.</summary>
    public void PublishSettingResult(SettingResult result)
    {
        if (_outbox.PublishSettingResult(result))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Adds the answer to one <c>launchGame</c> and plans a flush; before <c>ready</c> it is dropped with a log entry.</summary>
    public void PublishGameResult(GameResult result)
    {
        if (_outbox.PublishGameResult(result))
        {
            ScheduleFlush();
        }
    }

    /// <summary>Adds one message of a text field (AD-27) and plans a flush; before <c>ready</c> it is dropped with a log entry.</summary>
    public void PublishText(TextFieldMessage message)
    {
        if (_outbox.PublishText(message))
        {
            ScheduleFlush();
        }
    }

    public void InsertShellText(long showId, string text) => PublishText(new TextInsert(showId, text));

    public void EraseShellText(long showId) => PublishText(new TextDelete(showId));

    private void ScheduleFlush() => _scheduleOnUi(Flush);

    /// <summary>
    /// Wiadomość UI → host. <paramref name="readJson"/> czyta JSON leniwie, bo <c>WebMessageAsJson</c> rzuca <c>ArgumentException</c>
    /// dla nieczytelnej wiadomości; <paramref name="source"/> to <c>e.Source</c>.
    /// </summary>
    public void OnWebMessage(Func<string> readJson, string? source)
    {
        ArgumentNullException.ThrowIfNull(readJson);

        string json;
        try
        {
            json = readJson();
        }
        catch (ArgumentException ex)
        {
            Reject(null, null, $"nieczytelna wiadomość: {ex.Message}");
            return;
        }

        switch (_gate.Evaluate(json, source))
        {
            case ShellMessage.Ready:
                // MarkReady takes a snapshot that waited for the page off the slot, then returns the latest one (DW-323).
                var latest = _outbox.MarkReady();
                _pageReady = true;
                // shellReady is the proof that the page got its snapshot: a failed send leaves shellSendFailed only.
                if (TrySend(ContractJson.Serialize(Envelope.Snapshot(latest)), "ready", latest.Rev, null))
                {
                    _log.Info(Src, "shellReady", new Dictionary<string, object?> { ["rev"] = latest.Rev });
                    // The snapshot the page got on ready is a published snapshot too, and the first one: a snapshot published
                    // before `ready` waits in the outbox, so `snapshotPublished` means "a snapshot reached a page that said `ready`",
                    // the home-screen marker of the checks (11.4, E2E attempt 1; 11.23, DW-323).
                    LogSnapshotPublished(latest);
                }

                if (_outbox.LatestSettings is { } settings)
                {
                    TrySend(ContractJson.Serialize(Envelope.Settings(settings)), Envelope.SettingsType, settings.Rev, null);
                }

                // A step or a trial comes back to a page that loaded again (AD-28).
                if (_outbox.LatestLearning is { } learning)
                {
                    TrySend(ContractJson.Serialize(Envelope.Learning(learning)), Envelope.LearningType, learning.Rev, null);
                }

                if (_outbox.LatestMoonlight is { } moonlight)
                {
                    TrySend(ContractJson.Serialize(Envelope.Moonlight(moonlight)), Envelope.MoonlightType, moonlight.Rev, null);
                }

                break;
            case ShellMessage.IntentAccepted accepted:
                _postIntent(accepted.Intent);
                break;
            case ShellMessage.Rejected rejected:
                Reject(rejected.V, rejected.Type, rejected.Reason);
                break;
        }
    }

    /// <summary>Wysyła na wątku UI to, co czeka w outboxie: snapshot (z logiem), <c>settings</c>, <c>programs</c>, <c>settingResult</c>, <c>gameResult</c> i Actions; wyjątek wysyłki nie przerywa reszty.</summary>
    private void Flush()
    {
        foreach (var delivery in _outbox.Drain())
        {
            switch (delivery)
            {
                case ShellDelivery.SnapshotDelivery { Snapshot: var pending }:
                    if (TrySend(ContractJson.Serialize(Envelope.Snapshot(pending)), "snapshot", pending.Rev, null))
                    {
                        LogSnapshotPublished(pending);
                    }

                    break;
                case ShellDelivery.SettingsDelivery { Settings: var values }:
                    TrySend(ContractJson.Serialize(Envelope.Settings(values)), Envelope.SettingsType, values.Rev, null);
                    break;
                case ShellDelivery.LearningDelivery { Learning: var state }:
                    TrySend(ContractJson.Serialize(Envelope.Learning(state)), Envelope.LearningType, state.Rev, null);
                    break;
                case ShellDelivery.MoonlightDelivery { Moonlight: var computers }:
                    TrySend(ContractJson.Serialize(Envelope.Moonlight(computers)), Envelope.MoonlightType, computers.Rev, null);
                    break;
                case ShellDelivery.ProgramsDelivery { Programs: var list }:
                    TrySend(ContractJson.Serialize(Envelope.Programs(list)), Envelope.ProgramsType, null, null);
                    break;
                case ShellDelivery.DroppedPrograms { Programs: var unsent }:
                    // Only the number: the names of the programs stay out of the log (E02-REQ-12).
                    _log.Warn(Src, "shellProgramsDropped", new Dictionary<string, object?>
                    {
                        ["count"] = unsent.Programs.Count,
                        ["reason"] = ShellOutbox.NotReady,
                    });
                    break;
                case ShellDelivery.SettingResultDelivery { Result: var answer }:
                    TrySend(ContractJson.Serialize(Envelope.SettingResult(answer)), Envelope.SettingResultType, null, null);
                    break;
                case ShellDelivery.DroppedSettingResult { Result: var lost }:
                    _log.Warn(Src, "shellSettingResultDropped", new Dictionary<string, object?>
                    {
                        ["changeId"] = lost.ChangeId,
                        ["reason"] = ShellOutbox.NotReady,
                    });
                    break;
                case ShellDelivery.GameResultDelivery { Result: var started }:
                    TrySend(ContractJson.Serialize(Envelope.GameResult(started)), Envelope.GameResultType, null, null);
                    break;
                case ShellDelivery.DroppedGameResult { Result: var unheard }:
                    _log.Warn(Src, "shellGameResultDropped", new Dictionary<string, object?>
                    {
                        ["requestId"] = unheard.RequestId,
                        ["reason"] = ShellOutbox.NotReady,
                    });
                    break;
                case ShellDelivery.TextDelivery { Message: var message }:
                    // The field has the DOM focus of the page; the page needs the keyboard focus of the window for a physical keyboard (AD-27).
                    if (message is TextOpen)
                    {
                        TryFocus();
                    }

                    TrySend(ContractJson.Serialize(Envelope.TextField(message)), Envelope.TextFieldTypeOf(message), null, null);
                    break;
                case ShellDelivery.DroppedText { Message: var dropped }:
                    _log.Warn(Src, "shellTextDropped", new Dictionary<string, object?>
                    {
                        ["type"] = Envelope.TextFieldTypeOf(dropped),
                        ["showId"] = dropped.ShowId,
                        ["reason"] = ShellOutbox.NotReady,
                    });
                    break;
                case ShellDelivery.ActionDelivery { Action: var action }:
                    TrySend(ContractJson.SerializeEnvelope(action), "action", null, action.Kind);
                    break;
                case ShellDelivery.DroppedAction { Action: var dropped, Reason: var reason }:
                    _log.Warn(Src, "shellActionDropped", new Dictionary<string, object?>
                    {
                        ["kind"] = dropped.Kind,
                        ["phase"] = dropped.Phase,
                        ["reason"] = reason,
                    });
                    break;
            }
        }
    }

    private void TryFocus()
    {
        try
        {
            _view?.Focus();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            _log.Warn(Src, "shellFocusFailed", new Dictionary<string, object?> { ["error"] = $"{ex.GetType().Name}: {ex.Message}" });
        }
    }

    private void LogSnapshotPublished(ShellSnapshot snapshot)
    {
        LogSnapshotPublishedEntry(snapshot);
        // Only after the page said `ready` (it is loaded and asked for the snapshot): a snapshot without config errors is the home screen, one with config errors is the config error screen.
        if (!_homeScreenReported && _pageReady && snapshot.ConfigErrors.Count == 0)
        {
            _homeScreenReported = true;
            _onHomeScreen?.Invoke();
        }
        else if (!_configBlockedReported && !_homeScreenReported && _pageReady && snapshot.ConfigErrors.Count > 0)
        {
            _configBlockedReported = true;
            _onConfigBlocked?.Invoke();
        }
    }

    private void LogSnapshotPublishedEntry(ShellSnapshot snapshot) =>
        _log.Info(Src, "snapshotPublished", new Dictionary<string, object?>
        {
            ["rev"] = snapshot.Rev,
            ["shellOsk"] = snapshot.ShellOsk,
            ["update"] = new Dictionary<string, object?>
            {
                ["available"] = snapshot.Update.Available,
                ["version"] = snapshot.Update.Version,
                ["phase"] = System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(snapshot.Update.Phase.ToString()),
            },
            ["focusRequest"] = snapshot.FocusRequest is { } focus
                ? new Dictionary<string, object?>
                {
                    ["target"] = focus.Target,
                    ["seq"] = focus.Seq,
                }
                : null,
        });

    private void Reject(int? v, string? type, string reason) =>
        _log.Warn(Src, "bridgeMessageRejected", new Dictionary<string, object?>
        {
            ["v"] = v,
            ["type"] = type,
            ["reason"] = reason,
        });

    /// <summary>
    /// Wysyła do widoku; <c>false</c>, gdy nie ma widoku (przed <see cref="Attach"/>) albo wysyłka rzuciła (wpis <c>shellSendFailed</c>
    /// na <c>warn</c>, wyjątek nie wychodzi). Snapshot, który nie poszedł, nie jest logowany jako opublikowany; po <c>ready</c> UI
    /// dostaje najnowszy snapshot z outboxa.
    /// </summary>
    private bool TrySend(string json, string type, long? rev, object? kind)
    {
        if (_view is not { } view)
        {
            return false;
        }

        try
        {
            view.PostWebMessageAsJson(json);
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            _log.Warn(Src, "shellSendFailed", new Dictionary<string, object?>
            {
                ["type"] = type,
                ["rev"] = rev,
                ["kind"] = kind,
                ["error"] = $"{ex.GetType().Name}: {ex.Message}",
            });
            return false;
        }
    }
}
