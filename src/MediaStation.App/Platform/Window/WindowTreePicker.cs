using System;
using System.Collections.Generic;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Picks the main window of an app from its process tree: only a visible window without an owner, of the given class (the browser's
/// <c>Chrome_WidgetWin_1</c> by default) and of a process in the tree. Helper windows (owned, hidden) are not the app window.
/// </summary>
internal static class WindowTreePicker
{
    /// <summary>Klasa okna głównego Chromium i Edge.</summary>
    public const string BrowserWindowClass = "Chrome_WidgetWin_1";

    /// <summary>
    /// Returns the first matching window, or <c>null</c> while the tree has no main window yet. The class is a parameter:
    /// <c>null</c> accepts any class (the native host), and the Moonlight host passes its <c>SDL_app</c> stream window class.
    /// </summary>
    public static WindowInfo? Pick(
        IEnumerable<WindowInfo> candidates,
        ISet<int> treePids,
        string? windowClass = BrowserWindowClass)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(treePids);

        foreach (var window in candidates)
        {
            if (window.Visible
                && !window.HasOwner
                && (windowClass is null || string.Equals(window.ClassName, windowClass, StringComparison.Ordinal))
                && treePids.Contains(window.Pid))
            {
                return window;
            }
        }

        return null;
    }

    /// <summary>
    /// Every window of the process tree rooted at <paramref name="rootPid"/> that the rule of <see cref="Pick"/> accepts, in the order of
    /// <paramref name="candidates"/> (the Z-order of the enumeration, the topmost first).
    /// </summary>
    public static IReadOnlyList<long> AllInTree(
        IEnumerable<WindowInfo> candidates,
        IEnumerable<KeyValuePair<int, int>> parentOf,
        int rootPid,
        string windowClass = BrowserWindowClass)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var tree = Descendants(rootPid, parentOf);
        var windows = new List<long>();
        foreach (var window in candidates)
        {
            if (Pick([window], tree, windowClass) is not null)
            {
                windows.Add(window.Hwnd);
            }
        }

        return windows;
    }

    /// <summary>
    /// Main window of the process tree rooted at <paramref name="rootPid"/>: <see cref="Descendants"/> followed by
    /// <see cref="Pick"/>. The one helper shared by the browser, Moonlight and native hosts.
    /// </summary>
    public static WindowInfo? FindInTree(
        IEnumerable<WindowInfo> candidates,
        IEnumerable<KeyValuePair<int, int>> parentOf,
        int rootPid,
        string? windowClass = BrowserWindowClass)
    {
        return Pick(candidates, Descendants(rootPid, parentOf), windowClass);
    }

    /// <summary>Korzeń i wszyscy potomkowie z par <c>(pid, ppid)</c>; odporny na cykle (ponowne użycie PID).</summary>
    public static HashSet<int> Descendants(int rootPid, IEnumerable<KeyValuePair<int, int>> parentOf)
    {
        ArgumentNullException.ThrowIfNull(parentOf);

        var children = new Dictionary<int, List<int>>();
        foreach (var (pid, parent) in parentOf)
        {
            if (!children.TryGetValue(parent, out var list))
            {
                list = [];
                children[parent] = list;
            }

            list.Add(pid);
        }

        var tree = new HashSet<int> { rootPid };
        var pending = new Queue<int>();
        pending.Enqueue(rootPid);
        while (pending.Count > 0)
        {
            if (!children.TryGetValue(pending.Dequeue(), out var kids))
            {
                continue;
            }

            foreach (var kid in kids)
            {
                if (tree.Add(kid))
                {
                    pending.Enqueue(kid);
                }
            }
        }

        return tree;
    }
}
