using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using MediaStation.App.Shell;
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
    /// <summary>Handle of the window; known from its creation, when App also gives it to <c>Win32ForegroundLookup.OskHwnd</c> (AD-8).</summary>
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

    /// <summary>The font family WPF loaded for the panel (not the one asked for), or <c>null</c> when it cannot be told.</summary>
    string? LoadedFontFamily();

    /// <summary>
    /// A mouse message of the window (AD-9, "Wskaźnik"): the cursor moved, the left button went down or up, with the key under the cursor. Raised on the
    /// window's own thread; the port hands it to the panel, which decides what it means.
    /// </summary>
    event global::System.Action<OskPointerEvent>? Pointer;
}

/// <summary>
/// The real on-screen keyboard port (AD-9, AD-15; ticket 8.4), replacing the log-only adapter. It is a single FIFO of the three commands, drained on the
/// window's thread, so a <see cref="SendOskAction"/> can never overtake the <see cref="ShowOsk"/> before it. Showing and hiding go to the WindowManager
/// (<see cref="IOskWindowVisibility"/>), never to the window itself. The panel decides which Actions it takes (<see cref="OskPanelController"/>: another
/// <c>showId</c>, an Action older than the bridge threshold and anything after <see cref="HideOsk"/> are dropped). A letter goes straight to the
/// <see cref="IWebTextSink"/> of the target app (a <c>web</c> target) or to the <see cref="IForegroundTextSink"/> with the handle of the target window (a
/// <c>foreground</c> target, ticket 8.7), bypassing the Orchestrator, and <see cref="OskCloseRequested"/> goes back to its queue; no text is in any command,
/// event or log entry (AD-9). Fire-and-forget and exception-safe (AD-4).
/// </summary>
internal sealed class WindowOskPort : IOskPort, IDisposable
{
    /// <summary>Source of the keyboard log entries.</summary>
    public const string Src = "osk";

    private readonly IOskSurface _surface;
    private readonly IOskWindowVisibility _visibility;
    private readonly IWebTextSink _textSink;
    private readonly IForegroundTextSink _foregroundSink;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly Func<long> _nowMs;
    private readonly Action<global::System.Action> _runOnWindowThread;
    private readonly ILog _log;
    private readonly ConcurrentQueue<Item> _items = new();
    private readonly OskPanelController _panel = new();
    private int _scheduled;
    private volatile bool _disposed;
    private OskTarget? _target;
    private bool _fontLogged;

    /// <param name="nowMs">Clock on the scale of <see cref="Action.TsMono"/> (ms since the start of the system), the shell bridge's clock.</param>
    /// <param name="runOnWindowThread">Runs the delegate on the window's thread, after the caller returns; it must not run it inline.</param>
    public WindowOskPort(
        IOskSurface surface,
        IOskWindowVisibility visibility,
        IWebTextSink textSink,
        IForegroundTextSink foregroundSink,
        Action<IOrchestratorMessage> post,
        Func<long> nowMs,
        Action<global::System.Action> runOnWindowThread,
        ILog log)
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
        _post = post;
        _nowMs = nowMs;
        _runOnWindowThread = runOnWindowThread;
        _log = log;
        _surface.Pointer += OnPointer;
    }

    /// <inheritdoc />
    public void Show(ShowOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(new Item.ShowItem(command));
    }

    /// <inheritdoc />
    public void Hide(HideOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(new Item.HideItem(command));
    }

    /// <inheritdoc />
    public void Deliver(SendOskAction command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(new Item.DeliverItem(command));
    }

    /// <summary>Stops taking commands; what is queued is dropped. The window itself dies with the process.</summary>
    public void Dispose()
    {
        _disposed = true;
        _surface.Pointer -= OnPointer;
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
        }
    }

    private void OnShow(ShowOsk command)
    {
        _target = command.Target;
        _panel.Show(command.ShowId);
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

        _log.Info(Src, "oskPanelShown", data);
        _visibility.ShowOsk(_surface.Hwnd, command.ShowId);

        // After the first show, so the family WPF actually used is the one that drew the panel (AD-9).
        // A diagnostic only: a failure to read the family must not turn a show that succeeded into oskCommandFailed.
        if (!_fontLogged)
        {
            _fontLogged = true;
            var font = new Dictionary<string, object?> { ["requested"] = OskFont.Requested };
            try
            {
                font["loaded"] = _surface.LoadedFontFamily();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                font["loaded"] = null;
                font["error"] = ex.GetType().Name;
            }

            _log.Info(Src, "oskFont", font);
        }
    }

    private void OnHide(HideOsk command)
    {
        if (!_panel.Hide(command.ShowId))
        {
            _log.Info(Src, "oskHideIgnored", new Dictionary<string, object?>
            {
                ["showId"] = command.ShowId,
                ["current"] = _panel.ShowId,
            });
            return;
        }

        _target = null;
        _log.Info(Src, "oskPanelHidden", new Dictionary<string, object?> { ["showId"] = command.ShowId });
        _visibility.HideOsk(_surface.Hwnd, command.ShowId);
    }

    private void OnDeliver(SendOskAction command)
    {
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

        // What the panel did, never which key: the focus position and the character would spell the typed text out (AD-9, AD-13).
        _log.Info(Src, "oskActionApplied", new Dictionary<string, object?>
        {
            ["showId"] = command.ShowId,
            ["kind"] = command.Action.Kind,
            ["phase"] = command.Action.Phase,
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
    /// </summary>
    private void OnPointer(OskPointerEvent pointer)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            var delivery = _panel.Pointer(pointer);
            if (!delivery.Applied || delivery.Step == OskStep.Nothing || _panel.ShowId is not { } showId)
            {
                return;
            }

            var step = delivery.Step;
            _log.Info(Src, "oskPointerApplied", new Dictionary<string, object?>
            {
                ["showId"] = showId,
                ["event"] = pointer.Kind,
                ["focusChanged"] = step.FocusChanged,
                ["typed"] = step.Text is not null,
                ["deleted"] = step.Delete,
                ["close"] = step.Close,
            });
            Perform(showId, step);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // An event handler of the window must not throw into WPF: the message costs only itself (AD-4).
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
    /// <c>foreground</c> target without a handle has no sink, so the character is dropped with a <c>warn</c> without it (AD-9).
    /// </summary>
    private void Type(long showId, string text)
    {
        if (_target is { Kind: OskTargetKind.Web, AppId: { } appId })
        {
            _textSink.InsertText(appId, text);
            return;
        }

        if (_target is { Kind: OskTargetKind.Foreground, Hwnd: { } hwnd })
        {
            _foregroundSink.TypeText(hwnd, text);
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
        if (_target is { Kind: OskTargetKind.Web, AppId: { } appId })
        {
            _textSink.DeleteBackward(appId);
            return;
        }

        if (_target is { Kind: OskTargetKind.Foreground, Hwnd: { } hwnd })
        {
            _foregroundSink.EraseBackward(hwnd);
            return;
        }

        DropNoSink(showId);
    }

    private void DropNoSink(long showId) =>
        _log.Warn(Src, "oskTextDropped", new Dictionary<string, object?>
        {
            ["showId"] = showId,
            ["reason"] = "noSink",
        });

    private abstract record Item
    {
        public sealed record ShowItem(ShowOsk Command) : Item;

        public sealed record HideItem(HideOsk Command) : Item;

        public sealed record DeliverItem(SendOskAction Command) : Item;
    }
}

/// <summary>The font of the panel (DESIGN <c>typography.tab</c>): the family asked for and the file it comes from.</summary>
internal static class OskFont
{
    /// <summary>The family of the panel's text (Stack: Roboto Flex).</summary>
    public const string Requested = "Roboto Flex";
}
