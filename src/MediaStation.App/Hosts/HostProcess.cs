using System;
using System.Threading;
using System.Threading.Tasks;

namespace MediaStation.App.Hosts;

/// <summary>
/// A process started or adopted by an app host, as the host sees it (a seam for tests without processes). <see cref="IDisposable.Dispose"/> releases the
/// wrapper's process object only: the process keeps running, and after it the properties and <see cref="KillTree"/> do not throw (DW-391). The host
/// never releases the process of a live session, because its exit watcher uses it.
/// </summary>
internal interface IHostProcess : IDisposable
{
    int Id { get; }

    /// <summary><c>true</c> only when the end of the process is known; <c>false</c> also when Windows denies the read of its state.</summary>
    bool HasExited { get; }

    /// <summary>Exit code, or <c>null</c> when the process is alive or the code cannot be read.</summary>
    int? ExitCode { get; }

    /// <summary>Ends when the process has ended or <paramref name="cancellationToken"/> is cancelled; it throws when the process cannot be observed.</summary>
    Task WaitForExitAsync(CancellationToken cancellationToken);

    /// <summary>Graceful close of the main window; does not throw.</summary>
    void CloseMainWindow();

    /// <summary>Kills the whole process tree; does not throw when the process is already gone.</summary>
    void KillTree();
}
