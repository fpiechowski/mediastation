using MediaStation.App.Shell;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>R7/N8 of the foundation retro: under a supervisor a failed shell start must not leave a modal dialog nobody can close.</summary>
public class ShellStartFailureTests
{
    [Fact]
    public void Under_a_supervisor_the_failure_is_logged_without_a_dialog_and_the_exit_code_is_5()
    {
        var log = new RecordingLog();
        var calls = new List<string>();

        ShellStartFailure.Report(
            log,
            new InvalidOperationException("no webview"),
            supervised: true,
            showDialog: _ => calls.Add("dialog"),
            shutdown: code =>
            {
                calls.Add($"shutdown {code}");
                Assert.Equal(["webView2StartFailed"], log.Messages());
            });

        Assert.Equal(["shutdown 5"], calls);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("shell", entry.Src);
        Assert.Equal(true, entry.Data!["supervised"]);
    }

    [Fact]
    public void Without_a_supervisor_the_dialog_shows_once_with_the_reason_and_then_the_exit_code_is_5()
    {
        var log = new RecordingLog();
        var calls = new List<string>();

        ShellStartFailure.Report(
            log,
            new InvalidOperationException("no webview"),
            supervised: false,
            showDialog: message => calls.Add("dialog: " + message),
            shutdown: code => calls.Add($"shutdown {code}"));

        Assert.Equal(2, calls.Count);
        Assert.StartsWith("dialog: ", calls[0], StringComparison.Ordinal);
        Assert.Contains("no webview", calls[0], StringComparison.Ordinal);
        Assert.Equal("shutdown 5", calls[1]);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("webView2StartFailed", entry.Msg);
        Assert.Equal(false, entry.Data!["supervised"]);
    }
}
