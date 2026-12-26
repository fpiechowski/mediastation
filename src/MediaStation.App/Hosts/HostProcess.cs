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

    bool HasExited { get; }

    /// <summary>Exit code, or <c>null</c> when the process is alive or the code cannot be read.</summary>
    int? ExitCode { get; }

    Task WaitForExitAsync(CancellationToken cancellationToken);

    /// <summary>Graceful close of the main window; does not throw.</summary>
    void CloseMainWindow();

    /// <summary>Kills the whole process tree; does not throw when the process is already gone.</summary>
    void KillTree();
}
