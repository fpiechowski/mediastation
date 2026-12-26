using System.Collections.Generic;
using System.IO;
using System.Windows;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using Microsoft.Web.WebView2.Core;

namespace MediaStation.App.Shell;

/// <summary>
/// Pusty host WPF dla WebView2: okno bez ramki, pełnoekranowe, tło ground. UI powstaje w web/shell (AD-2).
/// </summary>
public partial class ShellWindow : Window
{
    private static readonly Uri ShellUri = ShellOrigin.Uri;

    private readonly ShellBridge _bridge;
    private readonly ShellRecovery _recovery;
    private readonly string _userDataDir;
    private readonly string _iconsDir;
    private readonly string _imagesDir;
    private readonly ILog _log;
    private readonly bool _supervised;
    private bool _exiting;

    public ShellWindow(ShellBridge bridge, ShellRecovery recovery, string userDataDir, string iconsDir, string imagesDir, ILog log, bool supervised)
    {
        _bridge = bridge;
        _recovery = recovery;
        _userDataDir = userDataDir;
        _iconsDir = iconsDir;
        _imagesDir = imagesDir;
        _log = log;
        _supervised = supervised;
        InitializeComponent();
        Loaded += OnLoaded;
        // An intended close or shutdown must not turn into a failure exit when WebView2 reports its processes going away while the window closes.
        Closing += (_, _) => _exiting = true;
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
            Directory.CreateDirectory(_imagesDir);
            core.SetVirtualHostNameToFolderMapping(ShellOrigin.ImagesHost, _imagesDir, CoreWebView2HostResourceAccessKind.DenyCors);
#if !SHELL_DEV_SERVER
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.SetVirtualHostNameToFolderMapping(
                ShellOrigin.Host,
                Path.Combine(AppContext.BaseDirectory, "shell"),
                CoreWebView2HostResourceAccessKind.DenyCors);
#endif

            // The bridge decides on navigation (it owns the ready state); the window only copies its verdict into Cancel.
            core.NavigationStarting += (_, args) => args.Cancel = _bridge.OnNavigationStarting(args.Uri, isMainFrame: true);
            core.FrameNavigationStarting += (_, args) => args.Cancel = _bridge.OnNavigationStarting(args.Uri, isMainFrame: false);
            core.WebMessageReceived += (_, args) => _bridge.OnWebMessage(() => args.WebMessageAsJson, args.Source);
            core.NavigationCompleted += OnNavigationCompleted;
            core.ProcessFailed += OnProcessFailed;
            core.NewWindowRequested += OnNewWindowRequested;
            _bridge.Attach(new CoreWebView2ShellView(core, () => WebView.Focus()));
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

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        var canceled = e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled;
        var action = _recovery.OnNavigationCompleted(e.IsSuccess, e.HttpStatusCode, canceled);
        if (ShellNavigationPolicy.ShouldLogFailure(ShellNavigationPolicy.IsLoaded(e.IsSuccess, e.HttpStatusCode), canceled))
        {
            _log.Error("shell", "navigationFailed", data: new Dictionary<string, object?>
            {
                ["uri"] = ShellUri.ToString(),
                ["webErrorStatus"] = e.WebErrorStatus,
                ["httpStatusCode"] = e.HttpStatusCode,
            });
        }

        if (_exiting || action.Kind == ShellRecoveryKind.None)
        {
            return;
        }

        if (action.Kind == ShellRecoveryKind.StartFailed)
        {
            // Before the first successful load this is a start failure: the same entry and code 5 as a missing WebView2.
            _exiting = true;
            ShellStartFailure.Report(
                _log,
                new InvalidOperationException($"The shell document did not load ({e.WebErrorStatus}, HTTP {e.HttpStatusCode})."),
                _supervised,
                message => MessageBox.Show(this, message, "MediaStation", MessageBoxButton.OK, MessageBoxImage.Error),
                code => Application.Current.Shutdown(code));
            return;
        }

        ExitAfterFailure(action.Reason ?? ShellRecovery.LoadFailed);
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        var action = _exiting ? ShellRecoveryAction.None : _recovery.OnProcessFailed(ShellRecovery.Classify(e.ProcessFailedKind.ToString()));
        var reloadFailed = false;
        if (action.Kind == ShellRecoveryKind.Reload)
        {
            // The entry goes first, so the log shows the failure even when Reload throws or the process exits right after.
            LogProcessFailed(e, action);
            try
            {
                WebView.CoreWebView2.Reload();
            }
            catch (Exception ex)
            {
                _log.Warn("shell", "shellReloadFailed", new Dictionary<string, object?> { ["error"] = $"{ex.GetType().Name}: {ex.Message}" });
                reloadFailed = true;
            }

            if (reloadFailed)
            {
                ExitAfterFailure(_recovery.OnReloadFailed().Reason ?? ShellRecovery.ReloadFailed);
            }

            return;
        }

        LogProcessFailed(e, action);
        if (action.Kind == ShellRecoveryKind.Exit)
        {
            ExitAfterFailure(action.Reason ?? ShellRecovery.BrowserProcessExited);
        }
    }

    private void LogProcessFailed(CoreWebView2ProcessFailedEventArgs e, ShellRecoveryAction action) =>
        _log.Warn("shell", "webViewProcessFailed", new Dictionary<string, object?>
        {
            ["kind"] = e.ProcessFailedKind.ToString(),
            ["reason"] = e.Reason.ToString(),
            ["exitCode"] = e.ExitCode,
            ["processDescription"] = e.ProcessDescription,
            ["action"] = action.Name,
        });

    /// <summary>
    /// The WebView2 cannot be brought back in this process: log <c>shellFailed</c> and end with the shell-failure code, without a dialog
    /// in either mode (a modal window over an empty shell would only block). Under <c>--supervise</c> the supervisor restarts the process.
    /// </summary>
    private void ExitAfterFailure(string reason)
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _log.Error("shell", "shellFailed", data: new Dictionary<string, object?>
        {
            ["reason"] = reason,
            ["exitCode"] = (int)ExitCode.ShellProcessFailed,
        });
        Application.Current.Shutdown((int)ExitCode.ShellProcessFailed);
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
