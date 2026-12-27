using System;
using System.Collections.Generic;

namespace MediaStation.App.Hosts.Browser;

/// <summary>The closed list of CDP methods of each app type of the BrowserHost (AD-1, AD-31). <see cref="CdpSession"/> sends nothing else.</summary>
internal static class CdpMethods
{
    /// <summary>The methods of a <c>web</c> app (AD-1).</summary>
    public static readonly IReadOnlySet<string> Web = new HashSet<string>(StringComparer.Ordinal)
    {
        "Page.enable",
        "Page.navigate",
        "Page.addScriptToEvaluateOnNewDocument",
        "Runtime.addBinding",
        BrowserHost.EvaluateMethod,
        BrowserHost.DispatchKeyMethod,
        BrowserHost.InsertTextMethod,
        "Browser.getVersion",
        "Page.getFrameTree",
        "Page.reload",
    };

    /// <summary>
    /// The methods of a <c>website</c> tile (AD-31): its small script and binding, both in an isolated world (<c>worldName</c> and
    /// <c>executionContextName</c>), navigation and history, the windows that the page opens, and no input on the page.
    /// </summary>
    public static readonly IReadOnlySet<string> Website = new HashSet<string>(StringComparer.Ordinal)
    {
        "Page.enable",
        "Page.navigate",
        "Browser.getVersion",
        "Page.getNavigationHistory",
        "Page.navigateToHistoryEntry",
        "Page.addScriptToEvaluateOnNewDocument",
        "Runtime.addBinding",
        "Page.close",
        "Browser.getWindowForTarget",
        "Browser.setWindowBounds",
    };
}
