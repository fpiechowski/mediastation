using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;

namespace MediaStation.App.Hosts.Browser;

/// <summary>Produkcyjne adaptery seamów <see cref="BrowserHost"/>: proces, okno w drzewie procesów, pliki i ścieżka przeglądarki.</summary>
internal static class BrowserPlatform
{
    /// <summary>Plik wykonywalny Edge/Chrome z kandydatów <see cref="BrowserLaunch.ExecutableCandidates"/> albo <c>null</c>.</summary>
    public static string? ResolveBrowser(BrowserKind browser) =>
        BrowserLaunch.ResolveExecutable(
            BrowserLaunch.ExecutableCandidates(
                browser,
                Environment.GetEnvironmentVariable("ProgramFiles"),
                Environment.GetEnvironmentVariable("ProgramFiles(x86)"),
                Environment.GetEnvironmentVariable("LocalAppData")),
            File.Exists);

    /// <summary>Treść pliku albo <c>null</c>, gdy pliku nie ma lub nie da się go odczytać.</summary>
    public static string? ReadFile(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Główne okno przeglądarki (<c>Chrome_WidgetWin_1</c>, widoczne, bez właściciela) w drzewie procesu <paramref name="rootPid"/>.</summary>
    public static Func<int, WindowInfo?> WindowFinder(IWindowApi windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        return rootPid => WindowTreePicker.FindInTree(
            windows.EnumerateTopLevel(), Win32ProcessSnapshot.ParentMap(), rootPid, WindowTreePicker.BrowserWindowClass);
    }

    /// <summary>
    /// Every browser window of the process tree of <paramref name="rootPid"/> (the rule of <see cref="WindowFinder"/>), in Z-order with
    /// the topmost first: a website tile can have several (AD-31).
    /// </summary>
    public static Func<int, IReadOnlyList<long>> WindowLister(IWindowApi windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        return rootPid =>
        {
            var tree = WindowTreePicker.Descendants(rootPid, Win32ProcessSnapshot.ParentMap());
            return windows.EnumerateTopLevel()
                .Where(window => window.Visible && !window.HasOwner && window.ClassName == WindowTreePicker.BrowserWindowClass && tree.Contains(window.Pid))
                .Select(window => window.Hwnd)
                .ToArray();
        };
    }
}

/// <summary>Start przeglądarki przez <see cref="Process.Start(ProcessStartInfo)"/> z listą argumentów (bez powłoki).</summary>
internal sealed class ProcessBrowserLauncher : IBrowserProcessLauncher
{
    public IHostProcess? Start(string executable, IReadOnlyList<string> arguments)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false };

        // Odziedziczone `__COMPAT_LAYER` (np. DetectorsAppHealth) każe Edge uruchomić się ponownie bez warstwy
        // zgodności: uruchomiony korzeń kończy się od razu, a host zgłosiłby fałszywe wyjście (sonda UM760, story 6.4).
        info.Environment.Remove("__COMPAT_LAYER");
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return SystemHostProcess.Start(info);
    }
}
