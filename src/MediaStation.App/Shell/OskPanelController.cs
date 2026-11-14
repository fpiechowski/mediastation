using System;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Shell;

/// <summary>Why an Action of the on-screen keyboard was not applied (<c>reason</c> of the <c>oskActionDropped</c> log entry).</summary>
public static class OskDropReasons
{
    /// <summary>The panel is closed (before the first show or after <see cref="HideOsk"/>).</summary>
    public const string Closed = "closed";

    /// <summary>The Action belongs to another show than the current one.</summary>
    public const string StaleShowId = "staleShowId";

    /// <summary>The Action is older than <see cref="ActionAge.MaxMs"/>.</summary>
    public const string Stale = "stale";
}

/// <summary>Result of <see cref="OskPanelController.Deliver"/>: either the <see cref="Step"/> the panel took, or the <see cref="DropReason"/>.</summary>
public readonly record struct OskDelivery(OskStep Step, string? DropReason)
{
    public bool Applied => DropReason is null;
}

/// <summary>The kind of a mouse message the window of the keyboard hands to the panel.</summary>
public enum OskPointerKind
{
    /// <summary>The cursor moved (or WPF said so: see <see cref="OskPanelController.Pointer"/>).</summary>
    Move,

    /// <summary>The left button went down.</summary>
    Down,

    /// <summary>The left button went up.</summary>
    Up,
}

/// <summary>
/// One mouse message of the keyboard window (AD-9, "Wskaźnik"): <paramref name="X"/>, <paramref name="Y"/> is the cursor position on the screen in pixels (only
/// compared with the previous one, so any consistent unit does) and <paramref name="Key"/> the key under the cursor from the window's hit test, or <c>null</c>
/// over the gap between keys and the panel's padding.
/// </summary>
public readonly record struct OskPointerEvent(OskPointerKind Kind, int X, int Y, OskKey? Key);

/// <summary>
/// State of the on-screen keyboard that does not need a window (AD-9, AD-16): whether a show is open, which <c>showId</c> it has and the panel model.
/// It decides which Actions reach the panel: one of another <c>showId</c>, one older than the shell bridge threshold (<see cref="ActionAge"/>) and any
/// after <see cref="HideOsk"/> are rejected, so a late or repeated key can never type a character. Not thread-safe: the window thread calls it, in
/// the FIFO order of the commands.
/// </summary>
public sealed class OskPanelController
{
    private readonly OskPanelModel _model = new();
    private (int X, int Y)? _lastPosition;
    private OskKey? _pressed;

    /// <summary>The <c>showId</c> of the open show, or <c>null</c> when the panel is closed.</summary>
    public long? ShowId { get; private set; }

    /// <summary>The key with the focus (the <c>focus-pill</c>).</summary>
    public OskKey Focus => _model.Focus;

    /// <summary>What the window draws now: the layer, the focus and the variants row when one is open.</summary>
    public OskView View => _model.View;

    /// <summary>Opens a show: the letters layer with the focus on the first letter and no variants row, and the new <paramref name="showId"/> replaces any previous one.</summary>
    public void Show(long showId)
    {
        ShowId = showId;
        _model.Reset();
        ResetPointer();
    }

    /// <summary>Closes the show of <paramref name="showId"/>; any other <c>showId</c> is ignored (<c>false</c>), so a late hide cannot close a newer show.</summary>
    public bool Hide(long showId)
    {
        if (ShowId != showId)
        {
            return false;
        }

        ShowId = null;
        ResetPointer();
        return true;
    }

    /// <summary>
    /// Offers one mouse message of the window to the panel (AD-9, "Wskaźnik"). Closed panel: ignored. The first message after a show only sets the position
    /// base and moves no focus, whatever caused it (also the clip that put the cursor at the edge of the window). After it the focus follows the cursor only
    /// when the position differs from the previous one, so a <c>MouseEnter</c> or a move that WPF raises when the layout changes under a still cursor moves
    /// nothing. A press is remembered with its key; the release on the same key is the click and acts like OK <c>press</c> (focus, then the key), a release on
    /// another key or outside any key cancels it. A click does not depend on the position base.
    /// </summary>
    public OskDelivery Pointer(OskPointerEvent pointer)
    {
        if (ShowId is null)
        {
            return new OskDelivery(default, OskDropReasons.Closed);
        }

        var position = (pointer.X, pointer.Y);
        var previous = _lastPosition;
        _lastPosition = position;
        switch (pointer.Kind)
        {
            case OskPointerKind.Move:
                return new OskDelivery(
                    previous is { } last && last != position && pointer.Key is { } over ? _model.PointAt(over) : OskStep.Nothing,
                    null);
            case OskPointerKind.Down:
                // The key is remembered even when the panel cannot act on it: with the variants row open a click on a key outside the row closes the row.
                _pressed = pointer.Key;
                return new OskDelivery(OskStep.Nothing, null);
            default:
                var pressed = _pressed;
                _pressed = null;
                return new OskDelivery(
                    pressed is { } start && pointer.Key == start ? _model.Click(start) : OskStep.Nothing,
                    null);
        }
    }

    private void ResetPointer()
    {
        _lastPosition = null;
        _pressed = null;
    }

    /// <summary>
    /// Offers one Action of the show <paramref name="showId"/> to the panel. <paramref name="nowMs"/> is on the scale of <see cref="Action.TsMono"/>
    /// (ms since the start of the system), like the bridge's clock.
    /// </summary>
    public OskDelivery Deliver(long showId, Action action, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (ShowId is not { } current)
        {
            return new OskDelivery(default, OskDropReasons.Closed);
        }

        if (current != showId)
        {
            return new OskDelivery(default, OskDropReasons.StaleShowId);
        }

        if (ActionAge.IsStale(nowMs, action.TsMono))
        {
            return new OskDelivery(default, OskDropReasons.Stale);
        }

        return new OskDelivery(_model.Apply(action), null);
    }
}
