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

/// <summary>
/// State of the on-screen keyboard that does not need a window (AD-9, AD-16): whether a show is open, which <c>showId</c> it has and the panel model.
/// It decides which Actions reach the panel: one of another <c>showId</c>, one older than the shell bridge threshold (<see cref="ActionAge"/>) and any
/// after <see cref="HideOsk"/> are rejected, so a late or repeated key can never type a character. Not thread-safe: the window thread calls it, in
/// the FIFO order of the commands.
/// </summary>
public sealed class OskPanelController
{
    private readonly OskPanelModel _model = new();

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
    }

    /// <summary>Closes the show of <paramref name="showId"/>; any other <c>showId</c> is ignored (<c>false</c>), so a late hide cannot close a newer show.</summary>
    public bool Hide(long showId)
    {
        if (ShowId != showId)
        {
            return false;
        }

        ShowId = null;
        return true;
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
