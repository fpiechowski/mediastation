using System.Threading;

namespace MediaStation.App.Hosts;

/// <summary>
/// One session of a process host (<c>NativeAppHost</c>, <c>MoonlightHost</c>; DW-319): the process a host started or adopted and the flags of its
/// stop and exit (DW-58). <c>MoonlightHost</c> derives its own session with the client file and the game host.
/// </summary>
internal class HostSession
{
    public volatile IHostProcess? Process;

    /// <summary>The process was found alive by a probe or a start, not started by this instance: the repeated fact of this session says so (<see cref="MediaStation.Core.Contracts.AppWindowAttached.Adopted"/>).</summary>
    public bool Adopted;

    /// <summary>Handle of the attached window for the graceful close; 0 while the window is not found yet.</summary>
    public long Hwnd;

    /// <summary>The session is being closed (Stop, restart or window timeout): the watcher does not report <see cref="MediaStation.Core.Contracts.ProcessExited"/>.</summary>
    public volatile bool Stopping;

    /// <summary>Closing was requested from outside (Stop or restart), not by the window timeout.</summary>
    public volatile bool StopRequested;

    /// <summary>The watcher reported this process's exit; read and set under the host's gate.</summary>
    public bool ExitReported;

    /// <summary>
    /// The <see cref="MediaStation.Core.Contracts.AppWindowAttached.Elevated"/> of this run so far: it goes only from <c>false</c> to <c>true</c>. Read
    /// and set under the lock of the session.
    /// </summary>
    public bool? Elevated;
}
