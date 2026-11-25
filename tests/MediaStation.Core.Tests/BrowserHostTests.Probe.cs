using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    [Fact]
    public async Task Probe_and_renew_without_any_process_are_silent()
    {
        using var h = new Harness();

        h.Host.Probe(new ProbeExisting(1, AppId));
        h.Host.Renew(new RenewSession(2, AppId));
        var probe = await h.WaitLog("probeExisting");
        var renew = await h.WaitLog("renewSession");

        Assert.Equal("notRunning", probe.Data!["outcome"]);
        Assert.Equal("noSession", renew.Data!["outcome"]);
        Assert.Empty(h.Posted);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal(0, h.ConnectCalls);
    }

    // ── Story 6.5: ProbeExisting i RenewSession ───────────────────────────────

    [Fact]
    public async Task Probe_adopts_the_live_root_without_a_launch_and_installs_only_binding_page_enable_and_script()
    {
        using var h = new Harness();
        // Proces pomocniczy z oknem przed korzeniem: `--type=` wyklucza go mimo okna.
        h.AddOrphan(Harness.OrphanPid - 1, Harness.BrowserLine() + " --type=renderer");
        h.AddOrphan();

        h.Host.Probe(new ProbeExisting(1, AppId));
        var probe = await h.WaitLog("probeExisting");
        await h.WaitLog("adoptionProbed");

        Assert.Equal("adopted", probe.Data!["outcome"]);
        Assert.Equal(Harness.OrphanPid, probe.Data["rootPid"]);
        Assert.Equal([OrphanAttached], h.Posted);
        Assert.Equal(AdoptSetup, h.Transport.Methods());
        Assert.Equal("__msBridge", h.Transport.Sent[0].GetProperty("params").GetProperty("name").GetString());
        Assert.StartsWith(WrappedRuntime, h.Transport.Sent[2].GetProperty("params").GetProperty("source").GetString(), StringComparison.Ordinal);
        Assert.Equal(9222, h.ConnectedPort);
        Assert.Equal([Harness.OrphanPid], h.Opened);

        // Bez drugiego procesu i bez kontroli startu albo odczytu wersji (AD-13: „nie przy adopcji”).
        Assert.Empty(h.Launcher.Starts);
        Assert.Empty(h.ProfileChecks);
        Assert.Empty(h.PortChecks);
        Assert.Empty(h.VersionReads);

        var adopted = Assert.Single(h.Log.Entries, e => e.Msg == "appAdopted");
        Assert.Equal(LogLevel.Info, adopted.Level);
        Assert.Equal(AppId, adopted.Data!["appId"]);
        Assert.Equal(Harness.OrphanPid, adopted.Data["rootPid"]);
        Assert.Equal(Harness.OrphanHwnd, adopted.Data["hwnd"]);
        Assert.Equal("Chrome_WidgetWin_1", adopted.Data["class"]);
        var connected = Assert.Single(h.Log.Entries, e => e.Msg == "cdpConnected");
        Assert.Equal(true, connected.Data!["adopted"]);
        Assert.Equal(9222, connected.Data["cdpPort"]);
        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("appAdopted") < messages.IndexOf("cdpConnected"));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "appLaunch" or "browserVersion" or "appWindowAttached");
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);

        // Most działa jak po starcie: binding po nawigacji głównej ramki i hello strony.
        h.Transport.Push(MainFrameNavigated);
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");
        await Eventually(() => h.Transport.Methods().Length == 6);
        Assert.Equal("Runtime.addBinding", h.Transport.Methods()[5]);
    }

    [Theory]
    [InlineData("none", "notRunning")]
    [InlineData("helperOnly", "notRunning")]
    [InlineData("siblingProfile", "notRunning")]
    [InlineData("otherProfile", "notRunning")]
    [InlineData("rootGone", "notRunning")]
    [InlineData("rootWithoutWindow", "noWindow")]
    public async Task Probe_without_an_adoptable_root_is_silent_and_never_retried(string scenario, string outcome)
    {
        using var h = new Harness();
        switch (scenario)
        {
            case "helperOnly":
                h.AddOrphan(commandLine: Harness.BrowserLine() + " --type=gpu-process");
                break;
            case "siblingProfile":
                h.AddOrphan(commandLine: Harness.BrowserLine(profileDir: ProfileDir + "2"));
                break;
            case "otherProfile":
                h.AddCommandLine(Harness.OrphanPid, Harness.BrowserLine(profileDir: Path.Combine(ProfilesDir, "other")));
                break;
            case "rootGone":
                h.AddOrphan().Exit(0);
                break;
            case "rootWithoutWindow":
                h.AddOrphan(window: false);
                break;
        }

        h.Host.Probe(new ProbeExisting(1, AppId));
        var probe = await h.WaitLog("probeExisting");
        h.Time.Advance(TimeSpan.FromMinutes(1));
        await Task.Delay(100, Ct);

        Assert.Equal(LogLevel.Info, probe.Level);
        Assert.Equal(outcome, probe.Data!["outcome"]);
        Assert.False(probe.Data.ContainsKey("rootPid"));
        Assert.Empty(h.Posted);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal(0, h.ConnectCalls);
        Assert.Equal(1, h.CommandLineScans);
        Assert.Single(h.Log.Entries, e => e.Msg == "probeExisting");
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "appAdopted" || e.Level is LogLevel.Warn or LogLevel.Error);
        Assert.All(h.Orphans.Values, orphan => Assert.Equal(0, orphan.KillCalls + orphan.CloseCalls));
    }

    [Fact]
    public async Task Failing_command_line_scan_logs_probe_failed_then_probe_existing_failed_and_posts_nothing()
    {
        using var h = new Harness();
        h.AddOrphan();
        h.CommandLinesThrow = new InvalidOperationException("WMI down");

        h.Host.Probe(new ProbeExisting(1, AppId));
        var probe = await h.WaitLog("probeExisting");

        Assert.Equal("failed", probe.Data!["outcome"]);
        Assert.False(probe.Data.ContainsKey("rootPid"));
        var messages = h.Log.Entries.Select(e => e.Msg).ToList();
        Assert.True(messages.IndexOf("browserProbeFailed") >= 0 && messages.IndexOf("browserProbeFailed") < messages.IndexOf("probeExisting"));
        Assert.Equal(LogLevel.Error, h.Log.Entries.Single(e => e.Msg == "browserProbeFailed").Level);
        Assert.Empty(h.Posted);
        Assert.Equal(0, h.ConnectCalls);
        Assert.Empty(h.Launcher.Starts);
    }

    [Fact]
    public async Task Probe_takes_the_first_root_that_has_a_window()
    {
        using var h = new Harness();
        h.AddOrphan(Harness.OrphanPid - 5, window: false);
        h.AddOrphan();

        h.Host.Probe(new ProbeExisting(1, AppId));
        var probe = await h.WaitLog("probeExisting");

        Assert.Equal("adopted", probe.Data!["outcome"]);
        Assert.Equal(Harness.OrphanPid, probe.Data["rootPid"]);
        Assert.Equal([OrphanAttached], h.Posted);
        Assert.Equal([Harness.OrphanPid], h.Opened);
    }

    [Fact]
    public async Task Probe_stands_down_when_the_app_already_has_a_session()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        h.AddOrphan();

        h.Host.Probe(new ProbeExisting(1, AppId));
        var probe = await h.WaitLog("probeExisting");

        Assert.Equal("sessionExists", probe.Data!["outcome"]);
        Assert.Equal(2, h.Posted.Count);
        Assert.Empty(h.Opened);
        Assert.Equal(1, h.ConnectCalls);
    }

    [Fact]
    public async Task Probe_of_an_unknown_app_logs_unknown_app()
    {
        using var h = new Harness();
        h.AddOrphan();

        h.Host.Probe(new ProbeExisting(1, "plex"));
        var probe = await h.WaitLog("probeExisting");

        Assert.Equal("unknownApp", probe.Data!["outcome"]);
        Assert.Equal("plex", probe.Data["appId"]);
        Assert.Empty(h.Posted);
        Assert.Equal(0, h.CommandLineScans);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(92220)]
    [InlineData(9223)]
    public async Task Adopted_root_without_the_app_debugging_port_is_cdp_lost_and_stop_still_kills_its_tree(int? port)
    {
        using var h = new Harness();
        var orphan = h.AddOrphan(commandLine: Harness.BrowserLine(port));
        orphan.IgnoreClose = true;

        h.Host.Probe(new ProbeExisting(1, AppId));
        var probe = await h.WaitLog("probeExisting");

        Assert.Equal("adopted", probe.Data!["outcome"]);
        Assert.Equal([OrphanAttached, new CdpLost(AppId)], h.Posted);
        var warn = Assert.Single(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(AppId, warn.Data!["appId"]);
        Assert.Equal("portMismatch", warn.Data["reason"]);
        Assert.Equal(true, warn.Data["adopted"]);
        Assert.Equal(9222, warn.Data["cdpPort"]);
        Assert.Equal(0, h.ConnectCalls);
        Assert.False(orphan.HasExited);
        Assert.Equal(0, orphan.KillCalls);

        // Sesja zostaje zarejestrowana: Close z AppMenu zamyka okno (3 s), potem zabija drzewo sieroty.
        h.Host.Stop(new StopApp(8, AppId));
        await Eventually(() => orphan.TimedWaits == 1);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await h.WaitPosted(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.Equal(1, orphan.CloseCalls);
        Assert.Equal(1, orphan.KillCalls);
        Assert.True(orphan.HasExited);
        Assert.Empty(h.Launcher.Starts);
    }

    [Fact]
    public async Task Adopted_cdp_that_never_answers_is_cdp_lost_exactly_at_the_connect_deadline()
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        var orphan = h.AddOrphan();

        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitPosted(1);
        await Eventually(() => h.ConnectCalls == 1);
        Assert.Equal([OrphanAttached], h.Posted);

        h.Time.Advance(TimeSpan.FromMilliseconds(14_900));
        await Task.Delay(100, Ct);
        Assert.Single(h.Posted);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpUnavailable" or "probeExisting");

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(2);
        var probe = await h.WaitLog("probeExisting");

        Assert.Equal(new CdpLost(AppId), h.Posted[1]);
        var warn = Assert.Single(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.Equal("notConnected", warn.Data!["reason"]);
        Assert.Equal(true, warn.Data["adopted"]);
        Assert.Equal("adopted", probe.Data!["outcome"]);
        Assert.False(orphan.HasExited);

        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);
        Assert.Equal(2, h.Posted.Count);
        Assert.Equal(0, orphan.KillCalls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Adopted_cdp_cut_by_stop_or_process_exit_posts_no_cdp_lost(bool stop)
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        var orphan = h.AddOrphan();
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitPosted(1);
        await Eventually(() => h.ConnectCalls == 1);

        if (stop)
        {
            h.Host.Stop(new StopApp(8, AppId));
        }
        else
        {
            orphan.Exit(0);
        }

        await h.WaitLog("probeExisting");
        h.Time.Advance(TimeSpan.FromSeconds(60));
        await Task.Delay(100, Ct);

        IOrchestratorMessage[] expected = stop
            ? [OrphanAttached, new ProcessExited(AppId), new CommandCompleted(8)]
            : [OrphanAttached, new ProcessExited(AppId)];
        Assert.Equal(expected, h.Posted);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpUnavailable" or "cdpLost");
        var abandoned = Assert.Single(h.Log.Entries, e => e.Msg == "cdpAbandoned");
        Assert.Equal(true, abandoned.Data!["adopted"]);
    }

    [Fact]
    public async Task Adopted_setup_error_is_cdp_unavailable_and_cdp_lost()
    {
        using var h = new Harness();
        h.Transport.FailMethod = "Page.enable";

        await Adopt(h);

        Assert.Equal([OrphanAttached, new CdpLost(AppId)], h.Posted);
        var warn = Assert.Single(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.Equal("setupFailed", warn.Data!["reason"]);
        Assert.Equal(true, warn.Data["adopted"]);
        Assert.Equal(["Runtime.addBinding", "Page.enable"], h.Transport.Methods());
        Assert.True(h.Transport.Disposed);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpConnected");
    }

    [Theory]
    [InlineData("runtime")]
    [InlineData("manifest")]
    public async Task Missing_page_asset_on_adoption_is_cdp_lost_without_connecting(string missing)
    {
        using var h = new Harness();
        var path = missing == "runtime" ? RuntimePath : ManifestPath;
        h.Files.TryRemove(path, out _);

        await Adopt(h);

        Assert.Equal([OrphanAttached, new CdpLost(AppId)], h.Posted);
        var warn = Assert.Single(h.Log.Entries, e => e.Msg == "cdpUnavailable");
        Assert.Equal("pageAssetMissing", warn.Data!["reason"]);
        Assert.Equal(path, warn.Data["file"]);
        Assert.Equal(0, h.ConnectCalls);
    }

    [Fact]
    public async Task Adopted_session_reconnects_after_a_drop_to_the_same_endpoint()
    {
        using var h = new Harness();
        var second = new FakeTransport { Endpoint = OtherTarget };
        h.Reconnects.Enqueue(second);
        await Adopt(h);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        var reconnected = await h.WaitLog("cdpReconnected");

        Assert.Equal("cdpClosed", reconnected.Data!["trigger"]);
        Assert.Equal(1, reconnected.Data["attempts"]);
        Assert.Equal([h.Transport.Endpoint], h.ReconnectEndpoints);
        Assert.Equal(ReconnectSetup, second.Methods());
        Assert.Equal([OrphanAttached], h.Posted);
    }

    [Fact]
    public async Task Adopted_session_drop_without_recovery_is_cdp_lost_at_30_seconds()
    {
        using var h = new Harness();
        var orphan = await Adopt(h);

        await Drop(h, h.Transport);
        h.Time.Advance(TimeSpan.FromMilliseconds(29_900));
        await Task.Delay(100, Ct);
        Assert.Single(h.Posted);

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(2);

        Assert.Equal(new CdpLost(AppId), h.Posted[1]);
        var lost = await h.WaitLog("cdpLost");
        Assert.Equal("cdpClosed", lost.Data!["trigger"]);
        Assert.False(orphan.HasExited);
    }

    [Fact]
    public async Task Stop_of_an_adopted_session_closes_the_window_kills_the_tree_and_reports_exit()
    {
        using var h = new Harness();
        var orphan = h.AddOrphan();
        orphan.IgnoreClose = true;
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitLog("probeExisting");

        h.Host.Stop(new StopApp(8, AppId));
        await Eventually(() => orphan.TimedWaits == 1);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await h.WaitPosted(3);
        await Task.Delay(100, Ct);

        Assert.Equal([OrphanAttached, new ProcessExited(AppId), new CommandCompleted(8)], h.Posted);
        Assert.Equal(1, orphan.CloseCalls);
        Assert.Equal(1, orphan.KillCalls);
        Assert.True(orphan.HasExited);
        Assert.True(h.Transport.Disposed);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "cdpClosed" or "processExited");
    }

    [Fact]
    public async Task Start_during_the_probe_waits_for_it_and_reuses_the_adopted_session_without_a_launch()
    {
        var connect = new TaskCompletionSource<ICdpTransport?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var h = new Harness(connect: (_, token) => connect.Task.WaitAsync(token));
        h.AddOrphan();
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitPosted(1);
        await Eventually(() => h.ConnectCalls == 1);

        h.Host.Start(new StartApp(7, AppId));
        await Task.Delay(200, Ct);
        Assert.Equal([OrphanAttached], h.Posted);

        connect.SetResult(h.Transport);
        await h.WaitPosted(3);
        await Task.Delay(100, Ct);

        Assert.Equal([OrphanAttached, OrphanAttached, new CommandCompleted(7)], h.Posted);
        Assert.Empty(h.Launcher.Starts);
        Assert.Empty(h.ProfileChecks);
        Assert.Empty(h.PortChecks);
        await h.WaitLog("adoptionProbed");
        Assert.Equal(AdoptSetup, h.Transport.Methods());
        var reused = Assert.Single(h.Log.Entries, e => e.Msg == "startReusedAdopted");
        Assert.Equal(AppId, reused.Data!["appId"]);
        Assert.Equal(Harness.OrphanPid, reused.Data["rootPid"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "appLaunch" or "browserStartFailed");
    }

    [Fact]
    public async Task Start_after_an_adoption_without_cdp_stops_the_orphan_and_launches_as_before()
    {
        using var h = new Harness();
        var orphan = h.AddOrphan(commandLine: Harness.BrowserLine(cdpPort: null));
        h.Host.Probe(new ProbeExisting(1, AppId));
        await h.WaitLog("probeExisting");

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(4);

        Assert.Equal(
            [OrphanAttached, new CdpLost(AppId), new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)],
            h.Posted);
        Assert.True(orphan.HasExited);
        Assert.Equal(1, orphan.CloseCalls);
        Assert.Single(h.Launcher.Starts);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "startReusedAdopted" or "processExited");
    }

    [Fact]
    public async Task Start_after_an_adopted_session_lost_cdp_stops_the_orphan_and_launches_instead_of_reusing()
    {
        // Pierwsze połączenie (adopcja) dostaje Harness.Transport, start po CdpLost świeży transport.
        var fresh = new FakeTransport();
        Harness? harness = null;
        var connects = 0;
        using var h = harness = new Harness(connect: (_, _) =>
            Task.FromResult<ICdpTransport?>(Interlocked.Increment(ref connects) == 1 ? harness!.Transport : fresh));
        var orphan = await Adopt(h);
        await Drop(h, h.Transport);
        h.Time.Advance(TimeSpan.FromSeconds(30));
        await h.WaitPosted(2);
        Assert.Equal(new CdpLost(AppId), h.Posted[1]);

        // Sesja jest gotowa i ma żywy korzeń, ale nie ma kanału CDP: Start idzie ścieżką 6.4.
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(4);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)], h.Posted.Skip(2));
        Assert.True(orphan.HasExited);
        Assert.Equal(1, orphan.CloseCalls);
        Assert.Single(h.Launcher.Starts);
        Assert.Equal(StartSetup, fresh.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "startReusedAdopted");
        fresh.Dispose();
    }

    // ── Story 6.5: spóźnione fakty hosta na prawdziwym Orchestratorze ────────

    [Fact]
    public async Task Probe_adoption_on_the_orchestrator_is_background_with_mute_minimize_and_shell()
    {
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        using var h = new Harness();
        h.AddOrphan();
        h.Host.Probe(probe);
        await h.WaitLog("probeExisting");

        var adopted = orchestrator.Handle(Assert.Single(h.Posted));

        Assert.Equal(AppLifecycleState.Background, OrchestratorTestSupport.StateOf(adopted.Snapshot!, AppId));
        var commands = adopted.Commands.ToList();
        Assert.Contains(commands, c => c is ShowShell);
        Assert.DoesNotContain(commands, c => c is ActivateWindow or MuteProcessTree or MinimizeWindow);

        // Host zgłasza gotową sesję, `pause` idzie do strony, a wyciszenie i minimalizacja po terminie, bo atrapa strony nie odpowiada.
        await h.WaitSessionReady(1);
        var ready = orchestrator.Handle(Assert.Single(h.PostedWithSessionReady, message => message is PageSessionReady));
        Assert.Equal(AppId, Assert.IsType<SendPagePause>(Assert.Single(ready.Commands.OfType<SendPagePause>())).AppId);
        var rest = orchestrator.Handle(new TimerElapsed(commands.OfType<ScheduleTimer>().First().TimerId));
        var mute = rest.Commands.ToList().FindIndex(c => c is MuteProcessTree { RootPid: Harness.OrphanPid });
        var minimize = rest.Commands.ToList().FindIndex(c => c is MinimizeWindow m && m.Hwnd == Harness.OrphanHwnd);
        Assert.True(mute >= 0 && mute < minimize);
    }

    [Fact]
    public async Task Adoption_after_another_app_was_launched_mutes_and_minimizes_without_showing_the_shell()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        Assert.Contains(orchestrator.Handle(new LaunchApp("plex")).Commands, c => c is StartApp);
        using var h = new Harness();
        await Adopt(h);

        var adopted = orchestrator.Handle(Assert.Single(h.Posted));

        Assert.Equal(AppLifecycleState.Background, OrchestratorTestSupport.StateOf(adopted.Snapshot!, AppId));
        Assert.DoesNotContain(adopted.Commands, c => c is ShowShell or ActivateWindow);
        var rest = orchestrator.Handle(new TimerElapsed(adopted.Commands.OfType<ScheduleTimer>().First().TimerId));
        Assert.Contains(rest.Commands, c => c is MuteProcessTree { RootPid: Harness.OrphanPid });
        Assert.Contains(rest.Commands, c => c is MinimizeWindow m && m.Hwnd == Harness.OrphanHwnd);
    }

    [Fact]
    public async Task Adoption_after_a_wake_is_background_without_activation()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        using var h = new Harness();
        await Adopt(h);

        var adopted = orchestrator.Handle(Assert.Single(h.Posted));

        Assert.Equal(AppLifecycleState.Background, OrchestratorTestSupport.StateOf(adopted.Snapshot!, AppId));
        Assert.Contains(adopted.Commands, c => c is ScheduleTimer { Owner: "pause" });
        Assert.DoesNotContain(adopted.Commands, c => c is ActivateWindow);
    }

    [Fact]
    public async Task Start_during_the_probe_on_the_orchestrator_gives_one_foreground_with_the_adopted_window()
    {
        var orchestrator = OrchestratorTestSupport.Create();
        var probe = orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<ProbeExisting>().Single(p => p.AppId == AppId);
        var connect = new TaskCompletionSource<ICdpTransport?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var h = new Harness(connect: (_, token) => connect.Task.WaitAsync(token));
        h.AddOrphan();
        h.Host.Probe(probe);
        await h.WaitPosted(1);
        await Eventually(() => h.ConnectCalls == 1);

        // Kafelek wybrany, zanim Orchestrator zobaczył adopcję: StartApp idzie do hosta w trakcie sondy.
        var start = Assert.Single(orchestrator.Handle(new LaunchApp(AppId)).Commands.OfType<StartApp>());
        h.Host.Start(start);
        connect.SetResult(h.Transport);
        await h.WaitPosted(3);

        var results = h.Posted.Select(orchestrator.Handle).ToList();

        Assert.Equal([OrphanAttached, OrphanAttached, new CommandCompleted(start.CmdId)], h.Posted);
        var activations = results.SelectMany(r => r.Commands).OfType<ActivateWindow>().ToList();
        Assert.Equal(Harness.OrphanHwnd, Assert.Single(activations).Hwnd);
        Assert.Equal(AppLifecycleState.Foreground, OrchestratorTestSupport.StateOf(results[0].Snapshot!, AppId));
        Assert.Empty(results[1].Commands);
        Assert.Null(results[1].Snapshot);
        Assert.Empty(h.Launcher.Starts);
    }
}
