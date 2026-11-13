using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    /// <summary>
    /// Bramka foreground (AD-8): gdy zbiór okien z <c>Hwnd</c> różni się od ostatnio opublikowanego (attach, adopcja,
    /// zamknięcie, awaria), wynik dostaje na końcu <see cref="SetManagedWindows"/> z nowym <c>epoch</c> własnego licznika (niezależnego od routingu). Komenda idzie
    /// po routingu i aktywacji: okno bez wpisu w zbiorze jest dla hooka obce, więc klawisze przechodzą do aplikacji,
    /// nie giną. Jedno miejsce publikacji obejmuje każdą ścieżkę zmieniającą <c>Hwnd</c>. The keyboard window (<c>oskHwnd</c>) is part of the set from
    /// the show to the hide, when <see cref="IForegroundLookup.OskHwnd"/> is known.
    /// </summary>
    private OrchestratorResult WithManagedWindows(OrchestratorResult result)
    {
        var current = new List<ManagedWindow>();
        foreach (var app in _apps)
        {
            if (app.Hwnd is { } hwnd)
            {
                current.Add(new ManagedWindow(hwnd, app.RootPid));
            }
        }

        // The keyboard window counts only from the show to the hide, and only when its handle is known (AD-9, AD-15).
        long? oskHwnd = _osk is not null && _foreground is { OskHwnd: not 0 and var known } ? known : null;
        if (current.SequenceEqual(_publishedWindows) && oskHwnd == _publishedOskHwnd)
        {
            return result;
        }

        _publishedWindows = current;
        _publishedOskHwnd = oskHwnd;
        _windowsChanged = true;
        var commands = new List<Command>(result.Commands)
        {
            new SetManagedWindows(NextCmdId(), oskHwnd, [.. current], ++_managedEpoch),
        };
        return result with { Commands = commands };
    }
}
