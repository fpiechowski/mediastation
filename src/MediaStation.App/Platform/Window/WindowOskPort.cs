using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The window of the on-screen keyboard as the port sees it (AD-9): a surface that draws the panel and has a handle. Every member runs on the window's
/// own thread; the port calls them only from there. WPF types stay behind this interface, so the port is testable without a window.
/// </summary>
internal interface IOskSurface
{
    /// <summary>
    /// Handle of the window; known from its creation, when App also gives it to <c>Win32ForegroundLookup.OskHwnd</c> (AD-8). The port reads it once, in its
    /// constructor, because <see cref="WindowOskPort.Hide"/> hands the hide to the WindowManager on the caller's thread (ticket 8.8, DW-231).
    /// </summary>
    long Hwnd { get; }

    /// <summary>
    /// Puts the window where the panel belongs for the current screen (AD-9: bottom of the stage, centered like <c>fitStage</c>). The window is usually hidden
    /// then, but not always: after a hide that the WindowManager has not run yet (a hide and the next show in one drain) it is still visible, so this must be
    /// safe on a visible window.
    /// </summary>
    void Reposition();

    /// <summary>
    /// Draws the panel as <paramref name="view"/> says: its layer, the key with the focus (the <c>focus-pill</c>) and the variants row when one is open. Opening or
    /// closing the row changes the height of the window, which grows upward so the panel does not move down (AD-9).
    /// </summary>
    void Present(OskView view);

    /// <summary>
    /// The labels of the keys and the hint take <paramref name="language"/> (AD-25). The keys, the layout and the size stay. A surface with no texts (a test
    /// double) keeps the empty default.
    /// </summary>
    void SetLanguage(SettingsLanguage language)
    {
    }

    /// <summary>The font family WPF loaded for the panel (not the one asked for), or <c>null</c> when it cannot be told.</summary>
    string? LoadedFontFamily();

    /// <summary>The font family WPF loaded for the hint line (<c>typography.body</c>, weight 400, ticket 8.25), or <c>null</c> when it cannot be told.</summary>
    string? LoadedBodyFontFamily();

    /// <summary>
    /// A mouse message of the window (AD-9, "Wskaźnik"): the cursor moved, the left button went down or up, with the key under the cursor. Raised on the
    /// window's own thread; the port hands it to the panel, which decides what it means.
    /// </summary>
    event global::System.Action<OskPointerEvent>? Pointer;

    /// <summary>
    /// Where the system holds the cursor now, as a <see cref="OskPointerKind.Move"/> with the key under it (<c>null</c> outside the window or over no key), or
    /// <c>null</c> when it cannot be read (DW-339). The port asks at each term of a hold, because a window that gets no <c>MouseLeave</c> and no release (the cursor left
    /// through a rounded corner, the button went up over another window) gets no message that could end the hold. The read does not judge the state of the button:
    /// a release inside the window has its own <see cref="OskPointerKind.Up"/> message in the queue, and a read that raced it could lose a click.
    /// </summary>
    OskPointerEvent? ReadPointer() => null;

    /// <summary>
    /// The DPI of the window changed while it exists (AD-8, <c>Shell/OskWindow</c>; the scale of its monitor changed in the session), raised on the window's own thread. The
    /// port treats it as a change of the screen (<see cref="WindowOskPort.DisplayChanged"/>), because WPF scales the window to the new DPI and its region would stay the
    /// old one. A change the window causes itself while it places itself is not raised. A surface that never changes its DPI (a test double) keeps the empty default.
    /// </summary>
    event global::System.Action? ScaleChanged
    {
        add { }
        remove { }
    }
}

/// <summary>
/// The one-shot timer of the window thread that measures the hold of the left button (AD-8, "Przytrzymanie w `osk`", ticket 8.16). <see cref="Arm"/> replaces
/// any earlier term, <see cref="Cancel"/> drops it, and <see cref="Elapsed"/> is raised once on the window's own thread. WPF types stay behind it.
/// </summary>
internal interface IOskHoldTimer
{
    /// <summary>Arms the timer to elapse once after <paramref name="delay"/>; an earlier term is dropped.</summary>
    void Arm(TimeSpan delay);

    /// <summary>Drops the term that waits, if any.</summary>
    void Cancel();

    /// <summary>The term passed; raised on the window's thread.</summary>
    event global::System.Action? Elapsed;
}

/// <summary>
/// What the port needs to measure the hold of the left button: the thresholds of the loaded <c>input.json</c> (the same <c>timing.longPressMs</c> and
/// <c>timing.repeatIntervalMs</c> that InputHub gets, AD-8) and the timer of the window thread.
/// </summary>
internal sealed record OskHoldSettings(int LongPressMs, int RepeatIntervalMs, IOskHoldTimer Timer);

/// <summary>
/// The real on-screen keyboard port (AD-9, AD-15; ticket 8.4), replacing the log-only adapter. Showing and hiding go to the WindowManager
/// (<see cref="IOskWindowVisibility"/>), never to the window itself. The panel decides which Actions it takes (<see cref="OskPanelController"/>: another
/// <c>showId</c>, an Action older than the bridge threshold and anything after <see cref="HideOsk"/> are dropped). A letter goes straight to the
/// <see cref="IWebTextSink"/> of the target app (a <c>web</c> target) or to the <see cref="IForegroundTextSink"/> with the handle of the target window (a
/// <c>foreground</c> target, ticket 8.7), bypassing the Orchestrator, and <see cref="OskCloseRequested"/> goes back to its queue; no text is in any command,
/// event or log entry (AD-9). Fire-and-forget and exception-safe (AD-4).
/// <para>
/// Two paths (ticket 8.8, DW-231, DW-237). <see cref="Show"/>, <see cref="Deliver"/>, <see cref="SetLanguage"/> and the item of <see cref="Hide"/> go through one FIFO drained on the
/// window's thread, so a <see cref="SendOskAction"/> can never overtake the <see cref="ShowOsk"/> before it. <see cref="Hide"/> does not wait for that FIFO: it
/// notes the highest <c>showId</c> asked for and, when it is the current show, closes it on the caller's thread: it remembers <c>closedThrough</c> and queues the
/// window's hide at the WindowManager at once, ahead of the window commands the router sends next. What the window thread then takes for a closed
/// <c>showId</c> is dropped: a show is skipped, an Action, a click, a character and a deletion write nothing. A show the WindowManager did not make visible
/// asks the Orchestrator to close it (<see cref="OskCloseRequested"/> with Back).
/// </para>
/// </summary>
internal sealed class WindowOskPort : IOskPort, IDisposable
{
    /// <summary>Source of the keyboard log entries.</summary>
    public const string Src = "osk";

    private readonly IOskSurface _surface;
    private readonly IOskWindowVisibility _visibility;
    private readonly IWebTextSink _textSink;
    private readonly IForegroundTextSink _foregroundSink;
    private readonly IShellTextSink? _shellSink;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly long _hwnd;
    private readonly Func<long> _nowMs;
    private readonly Action<global::System.Action> _runOnWindowThread;
    private readonly ILog _log;
    private readonly ConcurrentQueue<Item> _items = new();
    private readonly OskPanelController _panel;
    private readonly IOskHoldTimer? _holdTimer;
    private readonly object _gate = new();

    // Written under _gate on the caller's thread, read anywhere. `_requestedThrough` is the highest showId given to Show or Hide, `_closedThrough` the highest
    // one closed by an accepted Hide, `_failedThrough` the highest one the WindowManager did not make visible.
    private long _requestedThrough;
    private long _closedThrough;
    private long _failedThrough;
    private int _scheduled;
    private volatile bool _disposed;
    private OskTarget? _target;
    private bool _fontLogged;

    // The language of the last SetLanguage, for the endings of the address row; Polish until the first one, like the labels of the window. Read and written on the
    // window's thread only.
    private SettingsLanguage _language = SettingsLanguage.Pl;

    // The owner (process and thread) of the window a `foreground(hwnd)` target named when it was shown (DW-250, ticket 10.9); `0` when it had none then, or
    // the lookup failed. Read and written on the window's thread only, like `_target`.
    private readonly Func<long, long>? _windowOwner;
    private long _targetOwner;

    // Whether the handle of a `foreground(hwnd)` target is the GA_ROOT of the window in front (`Win32ForegroundTarget.IsForeground`, the function of the sink; DW-250,
    // ticket 11.7). Window thread only.
    private readonly Func<long, bool>? _isForeground;

    // The show that already sent `OskCloseRequested{TargetLost}`, so a second refused character or deletion of it sends no second request; keyed by showId, so the next
    // show starts clean. Window thread only.
    private long? _targetLostShowId;

    // Thresholds of a port without the hold: far beyond any press, so the controller never reaches them (the port arms no timer either).
    private const int NoHoldMs = int.MaxValue / 4;

    /// <param name="nowMs">Clock on the scale of <see cref="Action.TsMono"/> (ms since the start of the system), the shell bridge's clock.</param>
    /// <param name="runOnWindowThread">Runs the delegate on the window's thread, after the caller returns; it must not run it inline.</param>
    /// <param name="hold">
    /// The thresholds and the timer of the hold of the left button (ticket 8.16). Without it the port has no long click and no series of the mouse; the thresholds of
    /// the panel then only serve the rules, which never run a timer.
    /// </param>
    /// <param name="windowOwner">
    /// The owner of a window handle as one number (<c>Win32ForegroundTarget.OwnerOf</c>: process and thread, <c>0</c> for no window), DW-250 of ticket 10.9.
    /// The port reads it when a <c>foreground(hwnd)</c> target is shown and again before every character and deletion; a handle that names another owner
    /// now (or none, or whose lookup threw) gets nothing, with <c>warn oskTextDropped {showId, reason: targetChanged}</c>. Without it the port does not check.
    /// </param>
    /// <param name="shellSink">The text sink of a <c>shell</c> target, a field of the Shell (AD-27); without it its characters are dropped like with no sink.</param>
    /// <param name="isForeground">
    /// Whether the <c>GA_ROOT</c> of the foreground window is the window of the handle (<c>Win32ForegroundTarget.IsForeground</c>, the very function the foreground
    /// text sink uses), ticket 11.7, DW-250. Asked before every character and deletion of a <c>foreground(hwnd)</c> target, after the owner check and only when the
    /// owner is the same; <c>false</c>, or a delegate that threw, gives <c>warn oskTextDropped {showId, reason: targetNotForeground}</c>. Without it the port does not ask.
    /// </param>
    public WindowOskPort(
        IOskSurface surface,
        IOskWindowVisibility visibility,
        IWebTextSink textSink,
        IForegroundTextSink foregroundSink,
        Action<IOrchestratorMessage> post,
        Func<long> nowMs,
        Action<global::System.Action> runOnWindowThread,
        ILog log,
        OskHoldSettings? hold = null,
        Func<long, long>? windowOwner = null,
        Func<long, bool>? isForeground = null,
        IShellTextSink? shellSink = null)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(visibility);
        ArgumentNullException.ThrowIfNull(textSink);
        ArgumentNullException.ThrowIfNull(foregroundSink);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(nowMs);
        ArgumentNullException.ThrowIfNull(runOnWindowThread);
        ArgumentNullException.ThrowIfNull(log);

        _surface = surface;
        _visibility = visibility;
        _textSink = textSink;
        _foregroundSink = foregroundSink;
        _shellSink = shellSink;
        _windowOwner = windowOwner;
        _isForeground = isForeground;
        _post = post;
        _nowMs = nowMs;
        _runOnWindowThread = runOnWindowThread;
        _log = log;
        _hwnd = surface.Hwnd;
        _panel = hold is { } settings ? new OskPanelController(settings.LongPressMs, settings.RepeatIntervalMs) : new OskPanelController(NoHoldMs, NoHoldMs);
        _holdTimer = hold?.Timer;
        if (_holdTimer is not null)
        {
            _holdTimer.Elapsed += OnHoldElapsed;
        }

        _surface.Pointer += OnPointer;
        _surface.ScaleChanged += DisplayChanged;
        _visibility.OskShowFailed += OnShowFailed;
    }

    /// <inheritdoc />
    public void Show(ShowOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);

        lock (_gate)
        {
            _requestedThrough = Math.Max(_requestedThrough, command.ShowId);
        }

        Enqueue(new Item.ShowItem(command));
    }

    /// <inheritdoc />
    /// <remarks>
    /// Synchronous on the caller's thread: the hide of the current show (the highest <c>showId</c> asked for, not closed yet) goes to the WindowManager now and
    /// is remembered as <c>closedThrough</c>; the panel itself is reset by the item queued for the window thread. Any other hide is stale and only logged.
    /// </remarks>
    public void Hide(HideOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_disposed)
        {
            return;
        }

        bool current;
        long requested;
        lock (_gate)
        {
            requested = _requestedThrough;
            current = command.ShowId == requested && command.ShowId > _closedThrough;
            if (current)
            {
                _closedThrough = command.ShowId;
                try
                {
                    _visibility.HideOsk(_hwnd, command.ShowId);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _log.Error(Src, "oskCommandFailed", ex);
                }
            }
        }

        if (!current)
        {
            _log.Info(Src, "oskHideIgnored", new Dictionary<string, object?>
            {
                ["showId"] = command.ShowId,
                ["current"] = requested,
            });
            return;
        }

        Enqueue(new Item.HideItem(command));
    }

    /// <inheritdoc />
    /// <remarks>Queued with the shows and Actions, so it keeps their order: an Action sent after it already sees the new target.</remarks>
    public void SetTarget(SetOskTarget command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(new Item.SetTargetItem(command));
    }

    /// <inheritdoc />
    public void Deliver(SendOskAction command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(new Item.DeliverItem(command));
    }

    /// <inheritdoc />
    public void FocusDone(FocusOskDone command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(new Item.FocusDoneItem(command));
    }

    /// <inheritdoc />
    public void SetLanguage(SetLanguage command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(new Item.SetLanguageItem(command));
    }

    /// <summary>
    /// The screen changed (a TV turned off and on, another resolution; DW-40) or the DPI of the window did (<see cref="IOskSurface.ScaleChanged"/>, AD-8). Queued with the
    /// shows and Actions, so it keeps their order and runs on the window's thread: an open keyboard is put again where the panel belongs on the monitor of the shell, a closed or never shown one is left alone. Never throws (AD-4).
    /// </summary>
    public void DisplayChanged() => Enqueue(new Item.DisplayChangedItem());

    /// <summary>Stops taking commands; what is queued is dropped. The window itself dies with the process.</summary>
    public void Dispose()
    {
        _disposed = true;
        if (_holdTimer is not null)
        {
            _holdTimer.Elapsed -= OnHoldElapsed;
        }

        _surface.Pointer -= OnPointer;
        _surface.ScaleChanged -= DisplayChanged;
        _visibility.OskShowFailed -= OnShowFailed;
    }

    /// <summary>The show was closed by an accepted <see cref="Hide"/>: nothing of it may reach the window, the text sinks or the panel.</summary>
    private bool IsClosed(long showId)
    {
        lock (_gate)
        {
            return showId <= _closedThrough;
        }
    }

    /// <summary>Closed, or never made visible: a key pressed for it would type into a keyboard nobody sees.</summary>
    private bool IsUnusable(long showId)
    {
        lock (_gate)
        {
            return showId <= Math.Max(_closedThrough, _failedThrough);
        }
    }

    /// <summary>
    /// The WindowManager did not show the window (ticket 8.8, DW-233), on its thread. The Orchestrator still holds the show and the <c>osk</c> routing, so the
    /// port asks to close it as Back would, unless it is already closed: the routing then goes back to the app instead of swallowing every key until
    /// <c>Keyboard</c> or Home. Touches no panel state, which belongs to the window thread; it only makes the show unusable for what follows.
    /// </summary>
    private void OnShowFailed(long showId)
    {
        if (_disposed)
        {
            return;
        }

        bool alreadyClosed;
        lock (_gate)
        {
            _failedThrough = Math.Max(_failedThrough, showId);
            alreadyClosed = showId <= _closedThrough;
        }

        _log.Warn(Src, "oskShowFailed", new Dictionary<string, object?>
        {
            ["showId"] = showId,
            ["closed"] = alreadyClosed,
        });
        if (!alreadyClosed)
        {
            _post(new OskCloseRequested(showId, OskCloseKey.Back));
        }
    }

    private void Enqueue(Item item)
    {
        if (_disposed)
        {
            return;
        }

        _items.Enqueue(item);
        if (Interlocked.CompareExchange(ref _scheduled, 1, 0) == 0)
        {
            try
            {
                _runOnWindowThread(Drain);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The window thread is gone (shutdown): nothing can be shown, and the entry says why the commands were lost.
                Interlocked.Exchange(ref _scheduled, 0);
                _log.Warn(Src, "oskPortUnavailable", new Dictionary<string, object?> { ["error"] = ex.GetType().Name });
            }
        }
    }

    /// <summary>Runs on the window thread: takes everything queued in order; an item that throws costs only itself (AD-4).</summary>
    private void Drain()
    {
        while (true)
        {
            while (!_disposed && _items.TryDequeue(out var item))
            {
                try
                {
                    Process(item);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _log.Error(Src, "oskCommandFailed", ex);
                }
            }

            Interlocked.Exchange(ref _scheduled, 0);
            if (_disposed || _items.IsEmpty || Interlocked.CompareExchange(ref _scheduled, 1, 0) != 0)
            {
                return;
            }
        }
    }

    private void Process(Item item)
    {
        switch (item)
        {
            case Item.ShowItem show:
                OnShow(show.Command);
                break;
            case Item.HideItem hide:
                OnHide(hide.Command);
                break;
            case Item.DeliverItem deliver:
                OnDeliver(deliver.Command);
                break;
            case Item.SetTargetItem setTarget:
                OnSetTarget(setTarget.Command);
                break;
            case Item.DisplayChangedItem:
                OnDisplayChanged();
                break;
            case Item.FocusDoneItem focusDone:
                OnFocusDone(focusDone.Command);
                break;
            case Item.SetLanguageItem setLanguage:
                _language = setLanguage.Command.Language;
                _surface.SetLanguage(setLanguage.Command.Language);
                _log.Info(Src, "oskLanguageSet", new Dictionary<string, object?> { ["language"] = setLanguage.Command.Language });
                break;
        }
    }

    /// <summary>
    /// The screen changed, on the window's thread (DW-40). Only an open, usable show is moved: after <see cref="Hide"/> or a show the WindowManager did not make
    /// visible the window is not on the screen, and the next <see cref="OnShow"/> places it. A throw from <c>Reposition</c> costs only this item (Drain logs it).
    /// </summary>
    private void OnDisplayChanged()
    {
        if (_panel.ShowId is not { } showId || IsUnusable(showId))
        {
            return;
        }

        _surface.Reposition();
        _log.Info(Src, "oskRepositioned", new Dictionary<string, object?> { ["showId"] = showId });
    }

    private void OnShow(ShowOsk command)
    {
        if (IsClosed(command.ShowId))
        {
            SkipShow(command.ShowId);
            return;
        }

        _target = command.Target;
        _targetOwner = OwnerOfTarget(command.Target);
        // A field of the Shell gets a row above the letters (AD-27): the address row for the address of a website, with the endings of the language; else the row
        // of a name, where the length and the limit tell the panel when "Aa" is on.
        if (command.Target is { Kind: OskTargetKind.Shell, Field: { } field })
        {
            var row = field == OskTextField.SiteAddress ? OskExtraRow.Address : OskExtraRow.Name;
            _panel.Show(command.ShowId, extraRow: row, length: command.Target.Length ?? 0, limit: TextFieldRules.Limit(field), language: _language);
        }
        else
        {
            _panel.Show(command.ShowId, hint: command.Target.Kind == OskTargetKind.None);
        }
        UpdateHoldTimer();
        try
        {
            _surface.Reposition();
            _surface.Present(_panel.View);
        }
        catch
        {
            // The window stays hidden, so the panel must not look open: a key would go to a keyboard nobody sees. Drain logs the failure.
            // The Orchestrator still holds this show and the osk routing, and a closed panel never asks to close, so the port asks for it now,
            // as Back would: the routing goes back to the app instead of swallowing every key until Keyboard or Home.
            _panel.Hide(command.ShowId);
            _target = null;
            _post(new OskCloseRequested(command.ShowId, OskCloseKey.Back));
            throw;
        }

        var data = new Dictionary<string, object?>
        {
            ["showId"] = command.ShowId,
            ["targetKind"] = command.Target.Kind,
        };
        if (command.Target.AppId is { } appId)
        {
            data["appId"] = appId;
        }

        // Which field of the Shell, never its length (E01-REQ-12).
        if (command.Target.Field is { } textField)
        {
            data["textField"] = textField;
        }

        _log.Info(Src, "oskPanelShown", data);

        // The hide of this show may have come while the panel was drawn: the check and the request are one step against Hide, so a hide never overtakes its
        // show at the WindowManager. The panel stays open until the queued hide item resets it.
        bool closed;
        lock (_gate)
        {
            closed = command.ShowId <= _closedThrough;
            if (!closed)
            {
                _visibility.ShowOsk(_hwnd, command.ShowId);
            }
        }

        if (closed)
        {
            SkipShow(command.ShowId);
            return;
        }

        // After the first show, so the family WPF actually used is the one that drew the panel (AD-9).
        // A diagnostic only: a failure to read the family must not turn a show that succeeded into oskCommandFailed.
        if (!_fontLogged)
        {
            _fontLogged = true;
            var font = new Dictionary<string, object?> { ["requested"] = OskFont.Requested };
            try
            {
                font["loaded"] = _surface.LoadedFontFamily();
                font["loadedBody"] = _surface.LoadedBodyFontFamily();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                font["loaded"] = null;
                font["loadedBody"] = null;
                font["error"] = ex.GetType().Name;
            }

            _log.Info(Src, "oskFont", font);
        }
    }

    private void SkipShow(long showId) =>
        _log.Info(Src, "oskShowSkipped", new Dictionary<string, object?> { ["showId"] = showId });

    /// <summary>
    /// Resets the panel of the show that <see cref="Hide"/> closed. The WindowManager already has the hide, so there is no visibility request here; a show that
    /// was skipped never opened the panel, so there is nothing to reset.
    /// </summary>
    private void OnHide(HideOsk command)
    {
        var hidden = _panel.Hide(command.ShowId);
        UpdateHoldTimer();
        if (!hidden)
        {
            return;
        }

        _target = null;
        _log.Info(Src, "oskPanelHidden", new Dictionary<string, object?> { ["showId"] = command.ShowId });
    }

    /// <summary>
    /// The page reported a field after the keyboard opened without one (AD-8 "Klawiatura bez pola"), on the window's thread. A closed or unusable show, and any
    /// <c>showId</c> but the open one, is dropped like an Action would be. Otherwise only the target changes: no <see cref="OskPanelController.Show"/>, so the panel
    /// keeps its focus and layer, and the window is drawn again without the hint, which makes it shorter by the row of the hint.
    /// </summary>
    private void OnSetTarget(SetOskTarget command)
    {
        if (IsUnusable(command.ShowId))
        {
            DropClosed(command.ShowId);
            return;
        }

        if (_panel.ShowId != command.ShowId)
        {
            _log.Info(Src, "oskActionDropped", new Dictionary<string, object?>
            {
                ["showId"] = command.ShowId,
                ["reason"] = _panel.ShowId is null ? OskDropReasons.Closed : OskDropReasons.StaleShowId,
            });
            return;
        }

        _target = command.Target;
        _targetOwner = OwnerOfTarget(command.Target);
        if (_panel.ClearHint(command.ShowId))
        {
            _surface.Present(_panel.View);
        }
    }

    // A physical keyboard typed into the field (AD-27): a command of a closed or other show is dropped like an Action.
    private void OnFocusDone(FocusOskDone command)
    {
        if (IsUnusable(command.ShowId))
        {
            DropClosed(command.ShowId);
            return;
        }

        if (!_panel.FocusDone(command.ShowId))
        {
            _log.Info(Src, "oskActionDropped", new Dictionary<string, object?>
            {
                ["showId"] = command.ShowId,
                ["reason"] = _panel.ShowId is null ? OskDropReasons.Closed : OskDropReasons.StaleShowId,
            });
            return;
        }

        _surface.Present(_panel.View);
    }

    private void OnDeliver(SendOskAction command)
    {
        if (IsUnusable(command.ShowId))
        {
            DropClosed(command.ShowId);
            return;
        }

        var delivery = _panel.Deliver(command.ShowId, command.Action, _nowMs());
        if (!delivery.Applied)
        {
            _log.Info(Src, "oskActionDropped", new Dictionary<string, object?>
            {
                ["showId"] = command.ShowId,
                ["reason"] = delivery.DropReason,
            });
            return;
        }

        var step = delivery.Step;

        // An OK repeat outside the series of "Usuń" changes nothing (AD-8, "Przytrzymanie w `osk`"): a held OK gives one every interval for as long as it is held,
        // so an entry for each would flood the log and count the length of the hold (review of 8.16). The long before it already left its entry.
        if (command.Action is { Kind: ActionKind.Ok, Phase: ActionPhase.Repeat } && step == OskStep.Nothing)
        {
            return;
        }

        // What the panel did, never which key: the focus position, the character and the Action's kind and phase would spell the typed text out (AD-9, AD-13).
        _log.Info(Src, "oskActionApplied", new Dictionary<string, object?>
        {
            ["showId"] = command.ShowId,
            ["focusChanged"] = step.FocusChanged,
            ["typed"] = step.Text is not null,
            ["deleted"] = step.Delete,
            ["close"] = step.Close,
        });
        Perform(command.ShowId, step);
    }

    /// <summary>
    /// A mouse message of the window, on the window's thread (AD-9, "Wskaźnik"). The panel decides: a closed panel and a message that changes nothing (the first
    /// position, a move over no key, the press of a click) end here without a trace; a step that did something leaves one <c>oskPointerApplied</c> entry that
    /// says what the panel did and never which key, where the cursor was or what was typed, then goes the way of an Action of the panel (<see cref="Perform"/>).
    /// The hold of the button (ticket 8.16) is the panel's too: after every message the one-shot timer of the window is armed for the term the panel names, or dropped.
    /// </summary>
    private void OnPointer(OskPointerEvent pointer)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            // A click on a keyboard that is already closed, before the window thread reset the panel, does nothing (ticket 8.8, DW-237).
            if (_panel.ShowId is { } open && IsUnusable(open))
            {
                if (pointer.Kind == OskPointerKind.Up)
                {
                    DropClosed(open);
                }

                return;
            }

            ApplyPointerDelivery(_panel.Pointer(pointer, _nowMs()), pointer.Kind);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // An event handler of the window must not throw into WPF: the message costs only itself (AD-4).
            _log.Error(Src, "oskPointerFailed", ex);
        }
        finally
        {
            UpdateHoldTimer();
        }
    }

    /// <summary>
    /// The term of the hold passed, on the window's thread (ticket 8.16): the long click of the held button, or the next deletion of its series on "Usuń". The step goes
    /// through the same gate as a click: after <see cref="HideOsk"/> (<c>closedThrough</c>) or a show that never became visible nothing is deleted, the entry says
    /// <c>oskActionDropped</c> with <c>closed</c>, and the timer is not armed again.
    /// </summary>
    private void OnHoldElapsed()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            if (_panel.ShowId is { } open && IsUnusable(open))
            {
                DropClosed(open);
                return;
            }

            var now = _nowMs();

            // DW-339: the window may get no MouseLeave and no release outside it, so the cursor is read here, at the term, and handed to the panel as the move it
            // would have got from a message. A cursor outside the window or over another key ends the hold by the rule of the panel; the same key changes nothing.
            if (_panel.HoldDeadlineMs is not null && _surface.ReadPointer() is { } cursor)
            {
                ApplyPointerDelivery(_panel.Pointer(cursor, now), OskPointerKind.Move);
            }

            ApplyPointerDelivery(_panel.Tick(now), OskPointerKind.Hold);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "oskPointerFailed", ex);
        }
        finally
        {
            UpdateHoldTimer();
        }
    }

    /// <summary>One path of a step of the cursor, for a mouse message and for the timer: the entry <c>oskPointerApplied</c> (no key, no position, no counter), then <see cref="Perform"/>.</summary>
    private void ApplyPointerDelivery(OskDelivery delivery, OskPointerKind kind)
    {
        if (!delivery.Applied || delivery.Step == OskStep.Nothing || _panel.ShowId is not { } showId)
        {
            return;
        }

        var step = delivery.Step;
        _log.Info(Src, "oskPointerApplied", new Dictionary<string, object?>
        {
            ["showId"] = showId,
            ["event"] = delivery.FromHold ? OskPointerKind.Hold : kind,
            ["focusChanged"] = step.FocusChanged,
            ["typed"] = step.Text is not null,
            ["deleted"] = step.Delete,
            ["close"] = step.Close,
        });
        Perform(showId, step);
    }

    /// <summary>
    /// Arms the one-shot timer of the window for the term of the hold that the panel names, or drops it when nothing waits. A tick that is a few milliseconds early
    /// (the tick counter is coarse) finds nothing due and arms the timer again for the rest.
    /// </summary>
    private void UpdateHoldTimer()
    {
        if (_holdTimer is null || _disposed)
        {
            return;
        }

        try
        {
            // A closed show has no term to wait for, even before the window thread has reset the panel (ticket 8.16).
            if (_panel.ShowId is { } open && IsUnusable(open))
            {
                _holdTimer.Cancel();
            }
            else if (_panel.HoldDeadlineMs is { } deadline)
            {
                _holdTimer.Arm(TimeSpan.FromMilliseconds(Math.Max(1, deadline - _nowMs())));
            }
            else
            {
                _holdTimer.Cancel();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "oskPointerFailed", ex);
        }
    }

    /// <summary>What a step of the panel asks for, the same for an Action and for the cursor: redraw, type, delete, ask to close.</summary>
    private void Perform(long showId, OskStep step)
    {
        if (step.FocusChanged)
        {
            _surface.Present(_panel.View);
        }

        if (step.Text is { } text)
        {
            Type(showId, text);
        }

        if (step.Delete)
        {
            Delete(showId);
        }

        if (step.Close is { } key)
        {
            // The panel does not hide itself: the Orchestrator answers with HideOsk when this is still the current show.
            _post(new OskCloseRequested(showId, key));
        }
    }

    /// <summary>
    /// One character (a letter, a symbol, a space or a variant) to the target. A <c>web</c> target goes through the web text sink (CDP <c>Input.insertText</c>);
    /// a <c>foreground</c> target goes through the foreground text sink with the handle of its window (<c>SendInput</c> Unicode, ticket 8.7). A
    /// <c>foreground</c> target without a handle has no sink, so the character is dropped with a <c>warn</c> without it (AD-9). A <c>foreground</c> target whose window
    /// changed owner or is not in front is not typed into either: see <see cref="TargetAccepts"/>.
    /// </summary>
    private void Type(long showId, string text)
    {
        if (IsUnusable(showId))
        {
            DropClosed(showId);
            return;
        }

        if (_target is { Kind: OskTargetKind.Web, AppId: { } appId })
        {
            _textSink.InsertText(appId, text);
            return;
        }

        if (_target is { Kind: OskTargetKind.Shell } && _shellSink is not null)
        {
            _shellSink.InsertShellText(showId, text);
            return;
        }

        if (_target is { Kind: OskTargetKind.Foreground, Hwnd: { } hwnd })
        {
            if (!TargetAccepts(showId, hwnd))
            {
                return;
            }

            _foregroundSink.TypeText(hwnd, text);
            return;
        }

        // A keyboard without a field (AD-8 "Klawiatura bez pola"): the panel answers, the character goes nowhere, and that is no failure, so no entry.
        if (_target is { Kind: OskTargetKind.None })
        {
            return;
        }

        DropNoSink(showId);
    }

    /// <summary>
    /// "Usuń" to the target. Only here is <see cref="IWebTextSink.DeleteBackward"/> called (AD-1), and only for an Action the panel took (the current
    /// <c>showId</c>, fresh, before <see cref="HideOsk"/>) while the target is <c>web</c>. A <c>foreground</c> target goes to
    /// <see cref="IForegroundTextSink.EraseBackward"/> (<c>VK_BACK</c>, ticket 8.7), a method of another name, so that rule does not cover it (AD-9).
    /// </summary>
    private void Delete(long showId)
    {
        if (IsUnusable(showId))
        {
            DropClosed(showId);
            return;
        }

        if (_target is { Kind: OskTargetKind.Web, AppId: { } appId })
        {
            _textSink.DeleteBackward(appId);
            return;
        }

        if (_target is { Kind: OskTargetKind.Shell } && _shellSink is not null)
        {
            _shellSink.EraseShellText(showId);
            return;
        }

        if (_target is { Kind: OskTargetKind.Foreground, Hwnd: { } hwnd })
        {
            if (!TargetAccepts(showId, hwnd))
            {
                return;
            }

            _foregroundSink.EraseBackward(hwnd);
            return;
        }

        if (_target is { Kind: OskTargetKind.None })
        {
            return;
        }

        DropNoSink(showId);
    }

    private void DropClosed(long showId) =>
        _log.Info(Src, "oskActionDropped", new Dictionary<string, object?>
        {
            ["showId"] = showId,
            ["reason"] = OskDropReasons.Closed,
        });

    /// <summary>
    /// The owner of the window a <c>foreground</c> target names, read when it is shown (DW-250); <c>0</c> for any other target, without a delegate, without a
    /// handle, for a window that is gone, and when the lookup threw (which then counts as "changed" at every character, the safe direction).
    /// </summary>
    private long OwnerOfTarget(OskTarget target)
    {
        if (_windowOwner is null || target is not { Kind: OskTargetKind.Foreground, Hwnd: { } hwnd })
        {
            return 0;
        }

        try
        {
            return _windowOwner(hwnd);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Whether the handle of a <c>foreground</c> target now names a window of another owner than at the show, or no window (DW-250). Only the handle's
    /// owner is compared; which top-level window of that process is in the foreground stays the business of the <c>GA_ROOT</c> gate of the sink. Without
    /// the delegate the port does not check.
    /// </summary>
    private bool TargetChanged(long hwnd)
    {
        if (_windowOwner is null)
        {
            return false;
        }

        if (_targetOwner == 0)
        {
            return true;
        }

        try
        {
            return _windowOwner(hwnd) != _targetOwner;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return true;
        }
    }

    /// <summary>
    /// Whether the window of a <c>foreground(hwnd)</c> target still takes the character or deletion (AD-9, "Cel <c>foreground</c> po zmianie okna"): the owner of the
    /// handle is the one remembered at the show, and the <c>GA_ROOT</c> of the foreground window is the target's window, in this order, so a changed owner never asks
    /// <see cref="_isForeground"/>. A refusal is one <c>warn oskTextDropped</c> and, the first one of the show, a request to close the keyboard with
    /// <see cref="OskCloseKey.TargetLost"/>: the keyboard would otherwise stay open over a window that loses every character.
    /// </summary>
    private bool TargetAccepts(long showId, long hwnd)
    {
        string reason;
        if (TargetChanged(hwnd))
        {
            reason = DropReasonTargetChanged;
        }
        else if (!IsTargetForeground(hwnd))
        {
            reason = DropReasonTargetNotForeground;
        }
        else
        {
            return true;
        }

        DropText(showId, reason);
        if (_targetLostShowId != showId)
        {
            _targetLostShowId = showId;
            _post(new OskCloseRequested(showId, OskCloseKey.TargetLost));
        }

        return false;
    }

    /// <summary>Whether the window of the handle is the <c>GA_ROOT</c> of the foreground window; a delegate that threw counts as no (the safe direction). Without the delegate the port does not ask.</summary>
    private bool IsTargetForeground(long hwnd)
    {
        if (_isForeground is null)
        {
            return true;
        }

        try
        {
            return _isForeground(hwnd);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    private void DropNoSink(long showId) => DropText(showId, "noSink");

    /// <summary>The one <c>warn oskTextDropped</c> of a character or deletion that reached no sink: <c>showId</c> and <c>reason</c> only, never the text (AD-9, AD-13).</summary>
    private void DropText(long showId, string reason) =>
        _log.Warn(Src, "oskTextDropped", new Dictionary<string, object?>
        {
            ["showId"] = showId,
            ["reason"] = reason,
        });

    // `reason` values of `oskTextDropped` that name the window of a `foreground` target (the third one, `noSink`, is a target without a handle).
    private const string DropReasonTargetChanged = "targetChanged";
    private const string DropReasonTargetNotForeground = "targetNotForeground";

    private abstract record Item
    {
        public sealed record ShowItem(ShowOsk Command) : Item;

        public sealed record HideItem(HideOsk Command) : Item;

        public sealed record DeliverItem(SendOskAction Command) : Item;

        public sealed record SetTargetItem(SetOskTarget Command) : Item;

        public sealed record DisplayChangedItem : Item;

        public sealed record FocusDoneItem(FocusOskDone Command) : Item;

        public sealed record SetLanguageItem(SetLanguage Command) : Item;
    }
}

/// <summary>The font of the panel (DESIGN <c>typography.tab</c>): the family asked for and the file it comes from.</summary>
internal static class OskFont
{
    /// <summary>The family of the panel's text (Stack: Roboto Flex).</summary>
    public const string Requested = "Roboto Flex";
}
