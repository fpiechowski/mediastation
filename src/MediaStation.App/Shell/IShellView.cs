namespace MediaStation.App.Shell;

/// <summary>
/// The one thing <see cref="ShellBridge"/> needs from the shell's WebView2: a way to post a JSON message to the page and to give it the keyboard focus. Keeping it
/// behind a port leaves the bridge free of WebView2 types, so a test drives it with a fake view (ticket 11.4, DW-114).
/// </summary>
public interface IShellView
{
    /// <summary>Posts <paramref name="json"/> to the page. May throw <c>COMException</c> or <c>InvalidOperationException</c> (the control is gone or closing).</summary>
    void PostWebMessageAsJson(string json);

    /// <summary>Gives the page the keyboard focus of its window, so a physical keyboard types into it (AD-27). May throw like <see cref="PostWebMessageAsJson"/>.</summary>
    void Focus();
}
