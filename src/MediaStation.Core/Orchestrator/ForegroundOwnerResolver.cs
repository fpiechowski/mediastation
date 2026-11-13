using System;
using System.Collections.Generic;

namespace MediaStation.Core.Orchestrator;

/// <summary>Do kogo należy okno pierwszego planu (AD-8, AD-15): shell, aplikacja zarządzana albo obce okno.</summary>
public enum ForegroundOwner
{
    Shell,
    App,
    Foreign,
}

/// <summary>Okno aplikacji znane Orchestratorowi: <c>hwnd</c> z <c>AppWindowAttached</c> i <c>rootPid</c> jej drzewa procesów.</summary>
public readonly record struct ForegroundApp(string AppId, long Hwnd, int RootPid);

/// <summary>Wynik rozpoznania właściciela okna (<see cref="Pid"/> pochodzi z <c>ForegroundChanged</c>): <see cref="AppId"/> jest wypełnione tylko dla <see cref="ForegroundOwner.App"/>.</summary>
public sealed record ForegroundObservation(long Hwnd, int Pid, ForegroundOwner Owner, string? AppId);

/// <summary>Platformowe fakty potrzebne do rozpoznania okna: uchwyt shella (znany tylko App). PID okna niesie <c>ForegroundChanged</c>.</summary>
public interface IForegroundLookup
{
    /// <summary>Uchwyt okna shella; <c>0</c>, gdy jeszcze nieznany.</summary>
    long ShellHwnd { get; }

    /// <summary>
    /// Handle of the on-screen keyboard window (AD-9, AD-15); <c>0</c> while it is unknown. Core does not know the window, so it reads the
    /// handle here, like <see cref="ShellHwnd"/>. A default member, so a lookup that knows no such window needs no change.
    /// </summary>
    long OskHwnd => 0;
}

/// <summary>
/// Czysta funkcja rozpoznania właściciela okna pierwszego planu (AD-8): najpierw uchwyt (shell, okno aplikacji),
/// potem PID korzenia aplikacji, bo okna dialogowe i potomne aplikacji mają inne uchwyty tego samego procesu.
/// Uchwyt <c>0</c> (brak okna, secure desktop) jest obcy.
/// </summary>
public static class ForegroundOwnerResolver
{
    public static ForegroundObservation Resolve(long hwnd, int pid, long shellHwnd, IReadOnlyList<ForegroundApp> apps)
    {
        ArgumentNullException.ThrowIfNull(apps);

        if (hwnd == 0)
        {
            return new ForegroundObservation(hwnd, pid, ForegroundOwner.Foreign, null);
        }

        if (hwnd == shellHwnd)
        {
            return new ForegroundObservation(hwnd, pid, ForegroundOwner.Shell, null);
        }

        foreach (var app in apps)
        {
            if (app.Hwnd == hwnd)
            {
                return new ForegroundObservation(hwnd, pid, ForegroundOwner.App, app.AppId);
            }
        }

        if (pid != 0)
        {
            foreach (var app in apps)
            {
                if (app.RootPid == pid)
                {
                    return new ForegroundObservation(hwnd, pid, ForegroundOwner.App, app.AppId);
                }
            }
        }

        return new ForegroundObservation(hwnd, pid, ForegroundOwner.Foreign, null);
    }
}
