namespace MediaStation.Core.Contracts;

/// <summary>Where the on-screen keyboard types (AD-9): the <c>TextSink</c> route.</summary>
public enum OskTargetKind
{
    /// <summary>A <c>web</c> app: BrowserHost through CDP <c>Input.insertText</c>.</summary>
    Web,

    /// <summary>The window in the foreground: <c>SendInput</c> with <c>KEYEVENTF_UNICODE</c> (Plex, the Moonlight UI, a Shell field).</summary>
    Foreground,

    /// <summary>A field of the Shell (AD-27): the characters go through ShellBridge straight into the field, outside the Orchestrator queue.</summary>
    Shell,

    /// <summary>
    /// No target: the keyboard is open without a field to type into (AD-8 "Klawiatura bez pola", ticket 8.25). The panel works (focus, variants, click),
    /// but the characters go nowhere: there is no <c>TextSink</c> to call, so nothing is typed, buffered or logged.
    /// </summary>
    None,
}

/// <summary>The fields of the Shell that the keyboard types into (AD-27). Each ticket adds only the field it uses.</summary>
public enum OskTextField
{
    /// <summary>The name of the greeting (<c>userName</c>).</summary>
    UserName,

    /// <summary>The name of a tile (<c>tiles.&lt;appId&gt;.title</c>).</summary>
    TileTitle,

    /// <summary>The address of a website tile (AD-27). The field only checks the value; <c>changeSetting</c> writes it.</summary>
    SiteAddress,
}

/// <summary>
/// Target of the on-screen keyboard (AD-9): <see cref="OskTargetKind.Web"/> carries <see cref="AppId"/>,
/// <see cref="OskTargetKind.Foreground"/> carries <see cref="Hwnd"/>, <see cref="OskTargetKind.Shell"/> carries <see cref="Field"/> and
/// <see cref="Length"/> (the number of characters in the field when it opened); the other fields are <c>null</c>, and
/// <see cref="OskTargetKind.None"/> carries none. It never carries text (AD-9): the typed characters go straight from the panel to the <c>TextSink</c>.
/// </summary>
public sealed record OskTarget(OskTargetKind Kind, string? AppId, long? Hwnd, OskTextField? Field = null, int? Length = null)
{
    /// <summary>Target of a <c>web</c> app, typed through BrowserHost.</summary>
    public static OskTarget Web(string appId) => new(OskTargetKind.Web, appId, null);

    /// <summary>Target of the window with the given handle, typed through <c>SendInput</c>.</summary>
    public static OskTarget Foreground(long hwnd) => new(OskTargetKind.Foreground, null, hwnd);

    /// <summary>Target of a field of the Shell that holds <paramref name="length"/> characters.</summary>
    public static OskTarget Shell(OskTextField field, int length) => new(OskTargetKind.Shell, null, null, field, length);

    /// <summary>No target (AD-8 "Klawiatura bez pola"): the keyboard shows with a hint and types nowhere.</summary>
    public static OskTarget None { get; } = new(OskTargetKind.None, null, null);
}

/// <summary>
/// Command of the Orchestrator to the on-screen keyboard (AD-9): show the panel over <see cref="Target"/>. <see cref="ShowId"/> grows
/// with every show (from 1) and tags every later <see cref="SendOskAction"/> and <see cref="OskCloseRequested"/>, so a late message of an
/// earlier show is dropped. Fire-and-forget: no <see cref="CommandCompleted"/> and no <see cref="CommandFailed"/> (AD-4).
/// </summary>
public sealed record ShowOsk(long CmdId, OskTarget Target, long ShowId) : Command(CmdId);

/// <summary>
/// Command of the Orchestrator to the on-screen keyboard (AD-8 "Klawiatura bez pola", ticket 8.25): the page of the app the keyboard is over reported a
/// field after the keyboard had opened without one, so the open show of <see cref="ShowId"/> gets <see cref="Target"/> (a <c>web</c> target). It is
/// not a new show: no new <c>showId</c>, no routing, no <see cref="SendPageOsk"/>, and the panel keeps its focus and state. The port runs it in the same
/// queue as <see cref="ShowOsk"/> and <see cref="SendOskAction"/>; a stale or closed <see cref="ShowId"/> is dropped. Fire-and-forget.
/// </summary>
public sealed record SetOskTarget(long CmdId, long ShowId, OskTarget Target) : Command(CmdId);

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

/// <summary>
/// Command of the Orchestrator to the on-screen keyboard (AD-27): a physical keyboard typed into the field of the Shell, so the focus of the panel goes to
/// "Gotowe" and Enter finishes. A stale or closed <see cref="ShowId"/> is dropped. Fire-and-forget.
/// </summary>
public sealed record FocusOskDone(long CmdId, long ShowId) : Command(CmdId);

/// <summary>
/// Command of the Orchestrator to the on-screen keyboard (AD-25, AD-26): the labels of the keys and the hint take <see cref="Language"/>. It goes once
/// at the start and after each change of the language of the texts. It runs in the same queue as <see cref="ShowOsk"/>. Fire-and-forget.
/// </summary>
public sealed record SetLanguage(long CmdId, SettingsLanguage Language) : Command(CmdId);

/// <summary>
/// How the keyboard asked to close (AD-9): Back without a variants row, the "done" key, or the port's own request when a <c>foreground</c> target lost its
/// window (<see cref="TargetLost"/>, DW-250). Appended at the end: the JSON names are part of the contract.
/// </summary>
public enum OskCloseKey
{
    Back,
    Done,

    /// <summary>
    /// The port refused a character or a deletion because the window of a <c>foreground(hwnd)</c> target changed its owner or is no longer the
    /// <c>GA_ROOT</c> of the foreground window (AD-9, "Cel <c>foreground</c> po zmianie okna"). Never sent by the panel: only by <c>WindowOskPort</c>,
    /// once per show.
    /// </summary>
    TargetLost,
}

/// <summary>
/// Event of the on-screen keyboard (AD-9): the panel asks to close the show <see cref="ShowId"/> with <see cref="Key"/>. The panel does not
/// hide itself: the Orchestrator answers with <see cref="HideOsk"/> when <see cref="ShowId"/> is the current one.
/// </summary>
public sealed record OskCloseRequested(long ShowId, OskCloseKey Key) : Event;
