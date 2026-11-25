namespace MediaStation.App.Shell;

/// <summary>What kind of WebView2 process went away, reduced to what the recovery policy cares about.</summary>
public enum ShellFailureKind
{
    /// <summary>The WebView2 browser process: the control cannot be reloaded.</summary>
    Browser,

    /// <summary>The renderer of the shell (it exited or stopped responding): a <c>Reload</c> can bring the page back.</summary>
    Renderer,

    /// <summary>GPU, utility, frame, sandbox or an unknown kind: WebView2 restarts those itself and the shell has no frames.</summary>
    Other,
}

/// <summary>What the shell window does about a failure.</summary>
public enum ShellRecoveryKind
{
    /// <summary>Nothing to do.</summary>
    None,

    /// <summary>Reload the shell document.</summary>
    Reload,

    /// <summary>Log <c>shellFailed</c> and exit with <c>ExitCode.ShellProcessFailed</c> (a supervisor restarts the process).</summary>
    Exit,

    /// <summary>The first load never succeeded: take the start-failure path (<c>ExitCode.ShellStartFailed</c>).</summary>
    StartFailed,
}

/// <summary>A decision of <see cref="ShellRecovery"/>; <see cref="Reason"/> is set for <see cref="ShellRecoveryKind.Exit"/>.</summary>
public sealed record ShellRecoveryAction(ShellRecoveryKind Kind, string? Reason = null)
{
    public static ShellRecoveryAction None { get; } = new(ShellRecoveryKind.None);

    public static ShellRecoveryAction Reload { get; } = new(ShellRecoveryKind.Reload);

    public static ShellRecoveryAction StartFailed { get; } = new(ShellRecoveryKind.StartFailed);

    public static ShellRecoveryAction Exit(string reason) => new(ShellRecoveryKind.Exit, reason);

    /// <summary>The wire name of the action in the <c>webViewProcessFailed</c> entry.</summary>
    public string Name => Kind switch
    {
        ShellRecoveryKind.Reload => "reload",
        ShellRecoveryKind.Exit => "exit",
        _ => "none",
    };
}

/// <summary>
/// The recovery policy of the shell's WebView2 (ticket 11.4, DW-115, DW-116): pure, with a <see cref="TimeProvider"/> for the repeat
/// window and no WebView2 types, so each decision is a unit test. A renderer failure is a <c>Reload</c>; a second one within
/// <see cref="RepeatWindow"/> is a persistent fault and ends the process (the supervisor restarts it with a backoff); a dead browser
/// process cannot be reloaded and ends it at once; any other kind needs nothing. Used on the UI thread only.
/// </summary>
public sealed class ShellRecovery
{
    /// <summary>Two renderer failures closer than this are one persistent fault (same value as <c>SupervisorBackoff.StableAfter</c>).</summary>
    public static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(60);

    public const string BrowserProcessExited = "browserProcessExited";
    public const string RepeatedFailure = "repeatedFailure";
    public const string ReloadFailed = "reloadFailed";
    public const string LoadFailed = "loadFailed";

    private readonly TimeProvider _time;
    private long? _lastRendererFailure;
    private bool _loaded;

    public ShellRecovery(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
    }

    /// <summary>Maps the name of <c>CoreWebView2ProcessFailedKind</c> to a <see cref="ShellFailureKind"/>; an unknown name is <see cref="ShellFailureKind.Other"/>.</summary>
    public static ShellFailureKind Classify(string? kindName) => kindName switch
    {
        "BrowserProcessExited" => ShellFailureKind.Browser,
        "RenderProcessExited" or "RenderProcessUnresponsive" => ShellFailureKind.Renderer,
        _ => ShellFailureKind.Other,
    };

    /// <summary>The decision for a <c>ProcessFailed</c> event.</summary>
    public ShellRecoveryAction OnProcessFailed(ShellFailureKind kind)
    {
        switch (kind)
        {
            case ShellFailureKind.Browser:
                return ShellRecoveryAction.Exit(BrowserProcessExited);
            case ShellFailureKind.Renderer:
                var now = _time.GetTimestamp();
                var repeated = _lastRendererFailure is { } last && _time.GetElapsedTime(last, now) < RepeatWindow;
                _lastRendererFailure = now;
                return repeated ? ShellRecoveryAction.Exit(RepeatedFailure) : ShellRecoveryAction.Reload;
            default:
                return ShellRecoveryAction.None;
        }
    }

    /// <summary><c>Reload()</c> threw: the control is beyond repair in this process.</summary>
    public ShellRecoveryAction OnReloadFailed() => ShellRecoveryAction.Exit(ReloadFailed);

    /// <summary>The document load failed (not cancelled): the start path before the first success, an exit after it.</summary>
    public ShellRecoveryAction OnLoadFailed() => _loaded ? ShellRecoveryAction.Exit(LoadFailed) : ShellRecoveryAction.StartFailed;

    /// <summary>
    /// The decision for <c>NavigationCompleted</c>: a loaded document marks the shell loaded and needs nothing, a cancelled navigation is no failure,
    /// and any other outcome (a failed navigation, or an HTTP error answer) is <see cref="OnLoadFailed"/>.
    /// </summary>
    public ShellRecoveryAction OnNavigationCompleted(bool isSuccess, int httpStatusCode, bool canceled)
    {
        if (ShellNavigationPolicy.IsLoaded(isSuccess, httpStatusCode))
        {
            MarkLoaded();
            return ShellRecoveryAction.None;
        }

        return canceled ? ShellRecoveryAction.None : OnLoadFailed();
    }

    /// <summary>The document loaded: a later load failure is no longer a start failure.</summary>
    public void MarkLoaded() => _loaded = true;
}
