using System;
using System.Threading;
using MediaStation.Core.Input;
using MediaStation.Core.Orchestrator;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Fakty o oknie dla Orchestratora (<see cref="IForegroundLookup"/>): uchwyt shella z <see cref="ManagedWindows"/> i uchwyt okna OSK. Tylko odczyt, bez zmiany okna.
/// </summary>
internal sealed class Win32ForegroundLookup : IForegroundLookup
{
    private readonly ManagedWindows _managed;
    private long _oskHwnd;

    public Win32ForegroundLookup(ManagedWindows managed)
    {
        ArgumentNullException.ThrowIfNull(managed);
        _managed = managed;
    }

    public long ShellHwnd => _managed.Shell;

    /// <summary>
    /// Handle of the on-screen keyboard window (AD-8, AD-9; ticket 8.4, DW-226): the window exists from the start of App, so App writes it right after
    /// creating the window and the first <c>SetManagedWindows</c> after a show already carries it. <c>0</c> until then. Written on the UI thread,
    /// read on the Orchestrator's, so every access is volatile.
    /// </summary>
    public long OskHwnd => Volatile.Read(ref _oskHwnd);

    /// <summary>Records the handle of the keyboard window; called once, right after the window is created.</summary>
    public void SetOskHwnd(long hwnd) => Volatile.Write(ref _oskHwnd, hwnd);
}
