using Microsoft.Web.WebView2.Core;

namespace MediaStation.App.Shell;

/// <summary>Adapter of <see cref="IShellView"/> over <see cref="CoreWebView2"/>: the only bridge-side class that holds a WebView2 type.</summary>
public sealed class CoreWebView2ShellView : IShellView
{
    private readonly CoreWebView2 _core;

    public CoreWebView2ShellView(CoreWebView2 core)
    {
        ArgumentNullException.ThrowIfNull(core);
        _core = core;
    }

    public void PostWebMessageAsJson(string json) => _core.PostWebMessageAsJson(json);
}
