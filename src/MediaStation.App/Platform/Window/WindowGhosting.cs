using System;
using System.Collections.Generic;
using MediaStation.Core.Cli;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Port of the one process-wide switch that stops Windows from putting a ghost window (class <c>Ghost</c>, owned by <c>dwm</c>) over a window that
/// does not answer for about 5 s (AD-8, AD-15; DW-31). Without it a hung shell is covered by a window the low-level keyboard hook cannot see through,
/// and Home from the keyboard opens the default browser instead of giving the Action <c>home</c>.
/// </summary>
internal interface IWindowGhosting
{
    /// <summary>Turns ghosting off for the whole process. The call has no undo and must come before the first window of the process.</summary>
    void DisableForProcess();
}

/// <summary>
/// The start seam of the process (<c>App.OnStartup</c>): runs the ghosting port when the arguments ask for the main mode, then always runs the start of
/// the composition. The decision is a pure function in Core (<see cref="StartDecision.DisablesWindowGhosting"/>); this seam only fixes the order, so a
/// test sees it without WPF and without a real window.
/// </summary>
internal static class WindowGhostingStartup
{
    /// <summary>
    /// Calls <paramref name="ghosting"/> once when <paramref name="args"/> are the main mode, then runs <paramref name="start"/>. A port that throws
    /// never stops <paramref name="start"/>: a ghost is no reason to leave the product down. No log entry is written here, because the log exists
    /// only after <c>CompositionRoot.Start</c>.
    /// </summary>
    public static void Run(IReadOnlyList<string> args, IWindowGhosting ghosting, global::System.Action start)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(ghosting);
        ArgumentNullException.ThrowIfNull(start);

        if (StartDecision.DisablesWindowGhosting(args))
        {
            try
            {
                ghosting.DisableForProcess();
            }
            catch (Exception)
            {
                // Best effort: see the summary. The start of the composition below runs either way.
            }
        }

        start();
    }
}
