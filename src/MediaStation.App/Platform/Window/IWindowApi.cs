using System.Collections.Generic;

namespace MediaStation.App.Platform.Window;

/// <summary>Sposób pokazania okna w <see cref="IWindowApi.ShowAsync"/>; mapowanie na <c>SW_*</c> robi adapter Win32.</summary>
internal enum WindowShow
{
    /// <summary>Przywrócenie zminimalizowanego okna (<c>SW_RESTORE</c>).</summary>
    Restore,

    /// <summary>
    /// Restores a minimized window to its last size and place without activating it (<c>SW_SHOWNOACTIVATE</c>). Only the Chromium kiosk window
    /// uses it on re-entry: <c>SW_RESTORE</c> activates the window from its own thread, Windows denies that to a background process and
    /// flashes its taskbar button, which uncovers the taskbar. The foreground comes after, through the unlock chain (14.11).
    /// </summary>
    RestoreNoActivate,

    /// <summary>Pokazanie okna w obecnym rozmiarze (<c>SW_SHOW</c>).</summary>
    Show,

    /// <summary>
    /// Minimizes the window that is on top (<c>SW_MINIMIZE</c>): the window's own thread passes the foreground to the next window in the Z-order,
    /// with no input event (the handoff, DW-306). Never <c>SW_HIDE</c> (AD-5).
    /// </summary>
    Minimize,

    /// <summary>Minimizes every other window without activating it (<c>SW_SHOWMINNOACTIVE</c>); never <c>SW_HIDE</c> (AD-5).</summary>
    MinimizeNoActivate,

    /// <summary>
    /// Schowanie okna (<c>SW_HIDE</c>), tylko dla okna OSK MediaStation (AD-9, ticket 8.4): okno jest nasze, nie ma paska zadań ani procesu do utrzymania.
    /// Okna przeglądarki ta wartość nie dotyczy (AD-5).
    /// </summary>
    HideOsk,
}

/// <summary>Okno najwyższego poziomu i PID jego procesu; <c>(0, 0)</c>, gdy brak okna.</summary>
internal readonly record struct ForegroundWindow(long Hwnd, int Pid);

/// <summary>
/// Jedyna granica logiki WindowManagera do Win32 (AD-15). Operacje na cudzych oknach są asynchroniczne
/// (<c>ShowWindowAsync</c>, <c>SWP_ASYNCWINDOWPOS</c>), żeby zawieszone okno nie blokowało wątku WindowManagera.
/// </summary>
internal interface IWindowApi
{
    bool IsWindow(long hwnd);

    bool IsIconic(long hwnd);

    bool IsVisible(long hwnd);

    /// <summary>The <c>AppUserModel.ID</c> property of the window (<c>PKEY_AppUserModel_ID</c>), or <c>null</c> without one or when the read fails.</summary>
    string? AppUserModelId(long hwnd);

    /// <summary>Whether DWM hides the window (<c>DWMWA_CLOAKED</c>): the frame of a suspended app of the Store; <c>false</c> when the read fails.</summary>
    bool IsCloaked(long hwnd);

    /// <summary>Rozpoznaje główne okno Chromium/Edge, które może być utrzymywane nad paskiem zadań.</summary>
    bool IsChromiumKiosk(long hwnd);

    /// <summary>Zleca zmianę stanu okna (<c>ShowWindowAsync</c>); <c>false</c>, gdy system nie przyjął polecenia.</summary>
    bool ShowAsync(long hwnd, WindowShow show);

    /// <summary>Zleca postawienie okna na szczycie Z-order (asynchroniczne <c>SetWindowPos</c>, bez ruchu i zmiany rozmiaru).</summary>
    bool RaiseAsync(long hwnd);

    /// <summary>
    /// Pokazuje okno OSK bez aktywacji i na wierzchu (AD-9): <c>SetWindowPos(HWND_TOPMOST, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE |
    /// SWP_NOOWNERZORDER | SWP_SHOWWINDOW | SWP_ASYNCWINDOWPOS)</c>. Nigdy <c>SW_SHOW</c>, <c>SetForegroundWindow</c> ani <c>SetActiveWindow</c>.
    /// </summary>
    bool ShowOskWindow(long hwnd);

    /// <summary>Bezpośrednie <c>SetForegroundWindow</c>.</summary>
    bool SetForeground(long hwnd);

    /// <summary>Symulowany Alt ze znacznikiem MediaStation (odblokowanie foregroundu, helper <c>KeyInjector</c>).</summary>
    bool SimulateAlt();

    /// <summary>Drugi stopień odblokowania (po bezpośrednim, przed Alt): <c>AttachThreadInput</c> do wątku okna pierwszego planu, <c>SetForegroundWindow</c> i odpięcie.</summary>
    bool SetForegroundAttached(long hwnd);

    /// <summary>Okno na wierzchu (<c>GA_ROOT</c>) i jego PID; <c>(0, 0)</c>, gdy brak okna.</summary>
    ForegroundWindow GetForeground();

    /// <summary>Okna najwyższego poziomu (<c>EnumWindows</c>).</summary>
    IReadOnlyList<WindowInfo> EnumerateTopLevel();
}
