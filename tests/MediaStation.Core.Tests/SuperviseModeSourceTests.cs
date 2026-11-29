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
        var start = source.IndexOf("SuperviseMode.Start(app, log,", branch, StringComparison.Ordinal);

        Assert.True(branch >= 0 && stop > branch, "no AttachStopLogging in the supervise branch");
        Assert.True(start > stop, "AttachStopLogging must precede SuperviseMode.Start in the supervise branch");
    }

    // Ticket 14.4 (DW-376): the wiring of the config-blocked path compiles with a missing or swapped argument, and every unit test injects its own callback or port.

    [Fact]
    public void The_shell_bridge_of_the_main_run_gets_the_config_blocked_signal_of_the_readiness_latch()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "CompositionRoot.cs"));

        var bridge = source.IndexOf("new ShellBridge(", StringComparison.Ordinal);
        var end = source.IndexOf(");", bridge, StringComparison.Ordinal);

        Assert.True(bridge >= 0 && end > bridge, "no ShellBridge in the composition root");
        var call = source[bridge..end];
        Assert.Contains("readiness.Signal, readiness.SignalConfigBlocked", call, StringComparison.Ordinal);
    }

    [Fact]
    public void The_supervise_branch_gives_the_config_folder_of_the_data_root_to_the_supervisor()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "CompositionRoot.cs"));

        var start = source.IndexOf("SuperviseMode.Start(app, log,", StringComparison.Ordinal);
        var end = source.IndexOf(");", start, StringComparison.Ordinal);

        Assert.True(start >= 0 && end > start, "no SuperviseMode.Start in the composition root");
        Assert.EndsWith("Paths.RejectedVersions, Paths.Probation, Paths.Config", source[start..end], StringComparison.Ordinal);
    }

    [Fact]
    public void The_supervisor_ports_get_the_config_blocked_event_by_its_own_name_and_the_config_folder_stamp()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "Supervise", "SuperviseMode.cs"));

        Assert.Contains("new NamedReadinessEvent(SupervisedChild.ConfigBlockedEventName(supervisorPid))", source, StringComparison.Ordinal);
        Assert.Contains("new ConfigFolderStamp(configDir)", source, StringComparison.Ordinal);
        // The readiness event keeps the readiness name; the ports are given in the order of the record: readiness first, config-blocked and the stamp last.
        Assert.Contains("new NamedReadinessEvent(supervisorPid)", source, StringComparison.Ordinal);
        Assert.True(
            source.IndexOf("new ProbationFileStore(probationFile),", StringComparison.Ordinal) < source.IndexOf("configBlocked,", StringComparison.Ordinal),
            "the config-blocked port follows the probation port");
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
