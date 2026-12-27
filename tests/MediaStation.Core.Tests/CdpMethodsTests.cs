using System.Text.RegularExpressions;
using MediaStation.App.Hosts.Browser;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.1: the closed CDP lists of the two app types of the BrowserHost (AD-1, AD-31).</summary>
public sealed partial class CdpMethodsTests
{
    [Fact]
    public void The_web_list_is_the_one_of_AD_1() =>
        Assert.Equal(
            [
                "Browser.getVersion", "Input.dispatchKeyEvent", "Input.insertText", "Page.addScriptToEvaluateOnNewDocument", "Page.enable",
                "Page.getFrameTree", "Page.navigate", "Page.reload", "Runtime.addBinding", "Runtime.evaluate",
            ],
            CdpMethods.Web.Order(StringComparer.Ordinal));

    [Fact]
    public void The_website_list_is_the_one_of_AD_31() =>
        Assert.Equal(
            [
                "Browser.getVersion", "Browser.getWindowForTarget", "Browser.setWindowBounds", "Page.addScriptToEvaluateOnNewDocument",
                "Page.close", "Page.enable", "Page.getNavigationHistory", "Page.navigate", "Page.navigateToHistoryEntry", "Runtime.addBinding",
            ],
            CdpMethods.Website.Order(StringComparer.Ordinal));

    [GeneratedRegex("\"((?:Page|Runtime|Input|Browser|Network|DOM|Fetch|Target|Emulation)\\.[a-z][A-Za-z]*)\"")]
    private static partial Regex Method();

    [Fact]
    public void Every_method_in_the_source_of_the_BrowserHost_is_on_a_list()
    {
        // The two events of the page and the forbidden method are names that the host does not send.
        string[] notSent = ["Page.frameNavigated", "Runtime.bindingCalled", "Runtime.enable"];
        var folder = Path.Combine(RepoRoot(), "src", "MediaStation.App", "Hosts", "Browser");

        var used = Directory.EnumerateFiles(folder, "*.cs")
            .SelectMany(file => Method().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .Except(notSent)
            .Distinct()
            .ToArray();

        Assert.NotEmpty(used);
        Assert.Empty(used.Where(method => !CdpMethods.Web.Contains(method) && !CdpMethods.Website.Contains(method)));
    }

    [Theory]
    [InlineData("Runtime.evaluate")]
    [InlineData("Input.insertText")]
    [InlineData("Input.dispatchKeyEvent")]
    [InlineData("Page.reload")]
    [InlineData("Page.getFrameTree")]
    [InlineData("Runtime.enable")]
    public async Task A_session_of_a_website_refuses_a_method_outside_its_list_before_it_sends(string method)
    {
        var transport = new CountingTransport();
        using var session = new CdpSession(transport, CdpMethods.Website, (_, _) => { });

        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SendAsync(method, null, TestContext.Current.CancellationToken));

        Assert.Equal(0, transport.Sends);
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }

    private sealed class CountingTransport : ICdpTransport
    {
        public int Sends { get; private set; }

        public Uri Endpoint { get; } = new("ws://127.0.0.1:9220/devtools/page/1");

        public Task SendAsync(string message, CancellationToken cancellationToken)
        {
            Sends++;
            return Task.CompletedTask;
        }

        public Task<string?> ReceiveAsync() => Task.FromResult<string?>(null);

        public void Dispose()
        {
        }
    }
}
