using System.Collections.Generic;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;

namespace MediaStation.App.Shell;

/// <summary>
/// What happens when the shell cannot start (no WebView2, no shell files): the entry, the dialog and the exit code. Under a
/// supervisor (<c>--supervise</c>) there is no dialog, because nobody would close it and the supervisor could not restart the
/// child; without one the dialog tells the person at the screen why the window never came. WPF-free so a test can run it.
/// </summary>
public static class ShellStartFailure
{
    public static void Report(ILog log, Exception error, bool supervised, Action<string> showDialog, Action<int> shutdown)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(showDialog);
        ArgumentNullException.ThrowIfNull(shutdown);

        log.Error("shell", "webView2StartFailed", error, new Dictionary<string, object?> { ["supervised"] = supervised });
        if (!supervised)
        {
            showDialog($"Nie udało się uruchomić shella:\n{error.Message}");
        }

        shutdown((int)ExitCode.ShellStartFailed);
    }
}
