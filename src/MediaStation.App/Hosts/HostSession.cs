using System.Threading;

namespace MediaStation.App.Hosts;

/// <summary>
/// One session of a process host (<c>NativeAppHost</c>, <c>MoonlightHost</c>; DW-319): the process a host started or adopted and the flags of its
/// stop and exit (DW-58). <c>MoonlightHost</c> derives its own session with the client file and the game host.
/// </summary>
internal class HostSession
{
    public volatile IHostProcess? Process;

    /// <summary>
    /// The AUMID of the program of the Store that this session runs, or <c>null</c> for a program with an exe (AD-31). The window search and the
    /// elevation read of <c>NativeAppHost</c> use it: after <c>setProgram</c> the old program still runs, so the entry of the registry does not say it.
    /// </summary>
    public string? Aumid { get; init; }

    /// <summary>The process was found alive by a probe or a start, not started by this instance: the repeated fact of this session says so (<see cref="MediaStation.Core.Contracts.AppWindowAttached.Adopted"/>).</summary>
    public bool Adopted;

    /// <summary>Handle of the attached window for the graceful close; 0 while the window is not found yet.</summary>
    public long Hwnd;

    /// <summary>
    /// The session is being closed (Stop, restart or window timeout): no fact of its window goes out, and the watcher does not report
    /// <see cref="MediaStation.Core.Contracts.ProcessExited"/> unless the host kept the session after a failed stop (ticket 2.12).
    /// </summary>
    public volatile bool Stopping;

    /// <summary>Closing was requested from outside (Stop or restart), not by the window timeout.</summary>
    public volatile bool StopRequested;

    /// <summary>The watcher reported this process's exit; read and set under the host's gate.</summary>
    public bool ExitReported;

    /// <summary>
    /// The <see cref="MediaStation.Core.Contracts.AppWindowAttached.Elevated"/> of this run so far: it goes only from <c>false</c> to <c>true</c>. Read
    /// and set under the host's gate.
    /// </summary>
    public bool? Elevated;
}
