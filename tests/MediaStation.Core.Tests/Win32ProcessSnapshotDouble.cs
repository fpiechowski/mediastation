namespace MediaStation.App.Platform.Window;

/// <summary>
/// Test double of the CsWin32 process snapshot (ticket 5.4). It exists only so that <c>BrowserProcess.cs</c> (<c>ProcessBrowserLauncher</c>)
/// compiles in this project without CsWin32; the tests never walk the process tree, so the call throws.
/// </summary>
internal static class Win32ProcessSnapshot
{
    public static IReadOnlyList<KeyValuePair<int, int>> ParentMap() =>
        throw new NotSupportedException("The test double of Win32ProcessSnapshot has no process tree.");
}
