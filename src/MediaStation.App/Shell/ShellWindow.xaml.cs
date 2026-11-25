using System.Collections.Generic;
using System.IO;
using System.Windows;
using MediaStation.Core.Logging;
using Microsoft.Web.WebView2.Core;

namespace MediaStation.App.Shell;

/// <summary>
/// Pusty host WPF dla WebView2: okno bez ramki, pełnoekranowe, tło ground. UI powstaje w web/shell (AD-2).
/// </summary>
public partial class ShellWindow : Window
{
    private static readonly Uri ShellUri = ShellOrigin.Uri;

    private static readonly ShellNavigationPolicy _policy = new(ShellUri);

    private readonly ShellBridge _bridge;
    private readonly string _userDataDir;
    private readonly string _iconsDir;
    private readonly ILog _log;
    private readonly bool _supervised;

    public ShellWindow(ShellBridge bridge, string userDataDir, string iconsDir, ILog log, bool supervised)
    {
        _bridge = bridge;
        _userDataDir = userDataDir;
        _iconsDir = iconsDir;
        _log = log;
        _supervised = supervised;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_userDataDir);
            var environment = await CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: _userDataDir);
            await WebView.EnsureCoreWebView2Async(environment);

            var core = WebView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsPinchZoomEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;
            Directory.CreateDirectory(_iconsDir);
            core.SetVirtualHostNameToFolderMapping(ShellOrigin.IconsHost, _iconsDir, CoreWebView2HostResourceAccessKind.DenyCors);
#if !SHELL_DEV_SERVER
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.SetVirtualHostNameToFolderMapping(
                ShellOrigin.Host,
                Path.Combine(AppContext.BaseDirectory, "shell"),
                CoreWebView2HostResourceAccessKind.DenyCors);
#endif

            core.NavigationStarting += (_, args) => args.Cancel = IsBlocked(args.Uri, isMainFrame: true);
            core.FrameNavigationStarting += (_, args) => args.Cancel = IsBlocked(args.Uri, isMainFrame: false);
            core.NavigationCompleted += OnNavigationCompleted;
            core.ProcessFailed += OnProcessFailed;
            core.NewWindowRequested += OnNewWindowRequested;
            _bridge.Attach(core);
            core.Navigate(ShellUri.ToString());
        }
        catch (Exception ex)
        {
            // Without WebView2 or the shell files there is no UI: log it, show the reason (not under a supervisor, which
            // restarts the child instead) and end the process with the host failure code.
            ShellStartFailure.Report(
                _log,
                ex,
                _supervised,
                message => MessageBox.Show(this, message, "MediaStation", MessageBoxButton.OK, MessageBoxImage.Error),
                code => Application.Current.Shutdown(code));
        }
    }

    private bool IsBlocked(string? uri, bool isMainFrame)
    {
        if (_policy.IsAllowed(uri))
        {
            return false;
        }

        _log.Warn("shell", "navigationBlocked", new Dictionary<string, object?>
        {
            ["uri"] = uri,
            ["isMainFrame"] = isMainFrame,
        });
        return true;
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!ShellNavigationPolicy.ShouldLogFailure(e.IsSuccess, e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled))
        {
            return;
        }

        _log.Error("shell", "navigationFailed", data: new Dictionary<string, object?>
        {
            ["uri"] = ShellUri.ToString(),
            ["webErrorStatus"] = e.WebErrorStatus,
            ["httpStatusCode"] = e.HttpStatusCode,
        });
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        _log.Error("shell", "webViewProcessFailed", data: new Dictionary<string, object?>
        {
            ["kind"] = e.ProcessFailedKind,
            ["reason"] = e.Reason,
            ["exitCode"] = e.ExitCode,
            ["processDescription"] = e.ProcessDescription,
        });
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        _log.Warn("shell", "newWindowBlocked", new Dictionary<string, object?>
        {
            ["uri"] = e.Uri,
        });
    }
}
