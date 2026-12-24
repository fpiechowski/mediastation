using Microsoft.Web.WebView2.Core;

namespace MediaStation.App.Shell;

/// <summary>Adapter of <see cref="IShellView"/> over <see cref="CoreWebView2"/>: the only bridge-side class that holds a WebView2 type.</summary>
public sealed class CoreWebView2ShellView : IShellView
{
    private readonly CoreWebView2 _core;

    private readonly global::System.Action _focus;

    /// <param name="focus">Gives the WebView2 control of <paramref name="core"/> the keyboard focus; the control is not a part of <see cref="CoreWebView2"/>.</param>
    public CoreWebView2ShellView(CoreWebView2 core, global::System.Action focus)
    {
        ArgumentNullException.ThrowIfNull(core);
        ArgumentNullException.ThrowIfNull(focus);
        _core = core;
        _focus = focus;
    }

    public void PostWebMessageAsJson(string json) => _core.PostWebMessageAsJson(json);

    public void Focus() => _focus();
}
