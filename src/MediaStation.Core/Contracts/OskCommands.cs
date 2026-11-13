namespace MediaStation.Core.Contracts;

/// <summary>Where the on-screen keyboard types (AD-9): the <c>TextSink</c> route.</summary>
public enum OskTargetKind
{
    /// <summary>A <c>web</c> app: BrowserHost through CDP <c>Input.insertText</c>.</summary>
    Web,

    /// <summary>The window in the foreground: <c>SendInput</c> with <c>KEYEVENTF_UNICODE</c> (Plex, the Moonlight UI, a Shell field).</summary>
    Foreground,
}

/// <summary>
/// Target of the on-screen keyboard (AD-9): <see cref="OskTargetKind.Web"/> carries <see cref="AppId"/>,
/// <see cref="OskTargetKind.Foreground"/> carries <see cref="Hwnd"/>; the other field is <c>null</c>.
/// It never carries text (AD-9): the typed characters go straight from the panel to the <c>TextSink</c>.
/// </summary>
public sealed record OskTarget(OskTargetKind Kind, string? AppId, long? Hwnd)
{
    /// <summary>Target of a <c>web</c> app, typed through BrowserHost.</summary>
    public static OskTarget Web(string appId) => new(OskTargetKind.Web, appId, null);

    /// <summary>Target of the window with the given handle, typed through <c>SendInput</c>.</summary>
    public static OskTarget Foreground(long hwnd) => new(OskTargetKind.Foreground, null, hwnd);
}

/// <summary>
/// Command of the Orchestrator to the on-screen keyboard (AD-9): show the panel over <see cref="Target"/>. <see cref="ShowId"/> grows
/// with every show (from 1) and tags every later <see cref="SendOskAction"/> and <see cref="OskCloseRequested"/>, so a late message of an
/// earlier show is dropped. Fire-and-forget: no <see cref="CommandCompleted"/> and no <see cref="CommandFailed"/> (AD-4).
/// </summary>
public sealed record ShowOsk(long CmdId, OskTarget Target, long ShowId) : Command(CmdId);

/// <summary>
/// Command of the Orchestrator to the on-screen keyboard (AD-9): hide the panel of the show <see cref="ShowId"/>; the port ignores a
/// stale <see cref="ShowId"/>. Fire-and-forget like <see cref="ShowOsk"/>.
/// </summary>
public sealed record HideOsk(long CmdId, long ShowId) : Command(CmdId);

/// <summary>
/// Command of the Orchestrator to the on-screen keyboard (AD-8, AD-9): one Action of the <c>osk</c> mode (arrows, OK, Back), delivered in
/// order and only to the keyboard. <see cref="ShowId"/> names the show it belongs to; the panel drops a different one. Fire-and-forget.
/// </summary>
public sealed record SendOskAction(long CmdId, long ShowId, Action Action) : Command(CmdId);

/// <summary>How the panel asked to close (AD-9): Back without a variants row, or the "done" key.</summary>
public enum OskCloseKey
{
    Back,
    Done,
}

/// <summary>
/// Event of the on-screen keyboard (AD-9): the panel asks to close the show <see cref="ShowId"/> with <see cref="Key"/>. The panel does not
/// hide itself: the Orchestrator answers with <see cref="HideOsk"/> when <see cref="ShowId"/> is the current one.
/// </summary>
public sealed record OskCloseRequested(long ShowId, OskCloseKey Key) : Event;
