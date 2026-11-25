namespace MediaStation.Core.Tests;

/// <summary>
/// Source guard for <c>--supervise</c> (AD-2): the composition root and WPF cannot run in a test, so the "minimal parent"
/// rule is held on the text, in the style of <see cref="CompositionRootStartupOrderTests"/>.
/// </summary>
public class SuperviseModeSourceTests
{
    [Theory]
    [InlineData("SingleInstance")]
    [InlineData("LoadConfig")]
    [InlineData("ConfigDir")]
    [InlineData("WebView2")]
    [InlineData("CoreWebView2")]
    [InlineData("ShellWindow")]
    public void The_supervisor_source_does_not_reach_the_mutex_config_or_webview(string forbidden)
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "Supervise", "SuperviseMode.cs"));

        Assert.DoesNotContain(forbidden, source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_supervise_branch_comes_before_calibration_and_the_main_run()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "CompositionRoot.cs"));

        var branch = source.IndexOf("decision is StartDecision.Supervise", StringComparison.Ordinal);
        var calibration = source.IndexOf("StartCalibration(", StringComparison.Ordinal);
        var run = source.IndexOf("StartRun(", StringComparison.Ordinal);

        Assert.True(branch >= 0, "no StartDecision.Supervise branch");
        Assert.True(branch < calibration, "the supervise branch must precede StartCalibration(");
        Assert.True(branch < run, "the supervise branch must precede StartRun(");
    }

    [Fact]
    public void The_supervise_branch_registers_the_stop_entry_before_it_starts_the_child()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "CompositionRoot.cs"));

        var branch = source.IndexOf("decision is StartDecision.Supervise", StringComparison.Ordinal);
        var stop = source.IndexOf("AttachStopLogging(app, log);", branch, StringComparison.Ordinal);
        var start = source.IndexOf("SuperviseMode.Start(app, log);", branch, StringComparison.Ordinal);

        Assert.True(branch >= 0 && stop > branch, "no AttachStopLogging in the supervise branch");
        Assert.True(start > stop, "AttachStopLogging must precede SuperviseMode.Start in the supervise branch");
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

        throw new InvalidOperationException("MediaStation.slnx not found above the test output.");
    }
}
