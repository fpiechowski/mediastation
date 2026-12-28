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
        Assert.Contains("OnHomeScreen, readiness.SignalConfigBlocked", call, StringComparison.Ordinal);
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

    // Ticket 14.14 (DW-328): the adapter of the end of the Windows session must exist before the first start of the child and be the last port; every unit test gives its own latch.

    [Fact]
    public void The_session_end_adapter_is_made_before_the_ports_and_is_their_last_argument()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "Supervise", "SuperviseMode.cs"));

        var adapter = source.IndexOf("SessionEndSignalSource.Start(log)", StringComparison.Ordinal);
        var ports = source.IndexOf("new SupervisorPorts(", StringComparison.Ordinal);
        var end = source.IndexOf(");", ports, StringComparison.Ordinal);
        var run = source.IndexOf("SupervisorRun", ports, StringComparison.Ordinal);

        Assert.True(adapter >= 0, "no SessionEndSignalSource.Start(log) in SuperviseMode");
        Assert.True(ports > adapter, "SessionEndSignalSource.Start(log) must stand before new SupervisorPorts(");
        Assert.True(end > ports && run > end, "no end of the SupervisorPorts call");
        Assert.EndsWith("sessionEnd", source[ports..end].TrimEnd(), StringComparison.Ordinal);
        Assert.Contains("using var sessionEnd = SessionEndSignalSource.Start(log);", source, StringComparison.Ordinal);
    }

    // backlog-52 (DW-488): the test of the launcher with the stand-in supervisor builds its own ports, so only the text holds the wiring of Start.

    [Fact]
    public void The_product_launcher_with_the_pid_of_the_supervisor_is_the_first_supervisor_port()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "Supervise", "SuperviseMode.cs"));
        const string Ports = "new SupervisorPorts(";

        Assert.True(source.Contains("var supervisorPid = Environment.ProcessId;", StringComparison.Ordinal), "supervisorPid must be the pid of this process");
        var ports = source.IndexOf(Ports, StringComparison.Ordinal);
        Assert.True(ports >= 0, "no new SupervisorPorts( in SuperviseMode");
        var first = source[(ports + Ports.Length)..].TrimStart();
        Assert.True(first.StartsWith("new ProcessChildLauncher(supervisorPid),", StringComparison.Ordinal), "the first supervisor port must be new ProcessChildLauncher(supervisorPid)");
    }

    // AD-32: with another event name `--shutdown` would set an event that nobody waits for; the unit tests give their own events.
    [Fact]
    public void The_supervisor_waits_for_the_shutdown_event_of_the_product_as_the_port_before_the_session_end()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MediaStation.App", "Supervise", "SuperviseMode.cs"));

        Assert.Contains("using var shutdown = new NamedReadinessEvent(ShutdownListener.Open(InstallDefaults.ShutdownEventName, log));", source, StringComparison.Ordinal);
        Assert.Matches(@"new ConfigFolderStamp\(configDir\),\s+shutdown,\s+sessionEnd\);", source);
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
