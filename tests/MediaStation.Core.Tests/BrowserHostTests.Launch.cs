using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    // ── BrowserLaunch ─────────────────────────────────────────────────────────

    [Fact]
    public void Arguments_are_exactly_the_ad1_list_in_order()
    {
        var args = BrowserLaunch.BuildArguments(@"C:\d\profiles\netflix", 9222);

        Assert.Equal(
            [
                @"--user-data-dir=C:\d\profiles\netflix",
                "--remote-debugging-port=9222",
                "--no-first-run",
                "--no-default-browser-check",
                "--autoplay-policy=no-user-gesture-required",
                "--kiosk",
                "about:blank",
            ],
            args);
        Assert.DoesNotContain(args, a => a.StartsWith("--remote-allow-origins", StringComparison.Ordinal)
            || a.StartsWith("--remote-debugging-address", StringComparison.Ordinal)
            || a.StartsWith("--enable-automation", StringComparison.Ordinal));
    }

    [Fact]
    public void Init_script_wraps_the_bundle_verbatim_in_a_function_taking_the_json_config()
    {
        var script = BrowserLaunch.BuildInitScript("// banner\n(() => { go(__msPageConfig); })();\n", "__msBridge", "__msDeliver", "netflix", "0.0.0", PointerPolicy.Blocked);

        Assert.Equal(
            "(function (__msPageConfig) {\n// banner\n(() => { go(__msPageConfig); })();\n\n})({\"binding\":\"__msBridge\",\"deliverEvent\":\"__msDeliver\",\"service\":\"netflix\",\"driverVersion\":\"0.0.0\",\"pointer\":\"blocked\"});",
            script);
        Assert.Equal("__msPageConfig", BrowserLaunch.PageConfigParameter);
    }

    [Fact]
    public void Init_script_carries_null_driver_version()
    {
        var script = BrowserLaunch.BuildInitScript("(() => {})();", "__msBridge", "__msDeliver", "netflix", null, PointerPolicy.Blocked);

        Assert.EndsWith("\n})({\"binding\":\"__msBridge\",\"deliverEvent\":\"__msDeliver\",\"service\":\"netflix\",\"driverVersion\":null,\"pointer\":\"blocked\"});", script, StringComparison.Ordinal);
    }

    // Plik poprawiony ręcznie (hotfix) może kończyć się średnikiem albo komentarzem: zostaje dosłownie, a nowa linia przed
    // zamknięciem funkcji nie pozwala komentarzowi połknąć `})(...)`.
    [Theory]
    [InlineData("(() => {})();")]
    [InlineData("(() => {})()\n// x")]
    [InlineData("(() => {})(); // x")]
    public void Init_script_keeps_a_trailing_semicolon_or_comment_verbatim(string file)
    {
        var script = BrowserLaunch.BuildInitScript(file, "__msBridge", "__msDeliver", "netflix", "1", PointerPolicy.Blocked);

        Assert.Equal("(function (__msPageConfig) {\n" + file + "\n})({\"binding\":\"__msBridge\",\"deliverEvent\":\"__msDeliver\",\"service\":\"netflix\",\"driverVersion\":\"1\",\"pointer\":\"blocked\"});", script);
    }

    // AD-8: `pointer` z apps.json dochodzi do strony, która chowa kursor w bezruchu tylko przy `blocked`.
    [Theory]
    [InlineData(PointerPolicy.Blocked, "blocked")]
    [InlineData(PointerPolicy.Allowed, "allowed")]
    public void Init_script_carries_the_pointer_policy(PointerPolicy pointer, string expected)
    {
        var script = BrowserLaunch.BuildInitScript("(() => {})();", "__msBridge", "__msDeliver", "netflix", "1", pointer);

        Assert.EndsWith($"\"driverVersion\":\"1\",\"pointer\":\"{expected}\"}});", script, StringComparison.Ordinal);
    }

    // Zgodność z nazwą w bundlu: main.ts deklaruje parametr, którego host używa w BuildInitScript.
    [Fact]
    public void Page_config_parameter_matches_the_bundle_entry()
    {
        var main = File.ReadAllText(Path.Combine(RepoRoot(), "web", "page", "runtime", "main.ts"));

        Assert.Contains($"declare const {BrowserLaunch.PageConfigParameter}: PageConfig;", main, StringComparison.Ordinal);
        Assert.Contains($"start({BrowserLaunch.PageConfigParameter}, window);", main, StringComparison.Ordinal);
    }

    // AD-13 (hotfix of a driver): a runtime and a manifest that change on disk between two starts reach the second start
    // with no new build: the start script has the new text, and `cdpConnected` carries the new `driverVersion` (ticket 11.9).
    [Fact]
    public async Task Changed_runtime_and_manifest_on_disk_reach_the_next_start_without_a_rebuild()
    {
        var transports = new List<FakeTransport>();
        using var h = new Harness(connect: (_, _) =>
        {
            var transport = new FakeTransport();
            transports.Add(transport);
            return Task.FromResult<ICdpTransport?>(transport);
        });

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        h.Files[RuntimePath] = "(config) => { /* hotfix */ }";
        h.Files[ManifestPath] = """{ "service": "netflix", "matches": ["https://www.netflix.com/*"], "startUrl": "https://www.netflix.com/browse", "driverVersion": "0.0.0-hotfix.1" }""";
        h.Host.Start(new StartApp(8, AppId));
        await h.WaitPosted(4);

        Assert.Equal(2, transports.Count);
        var before = transports[0].Sent[2].GetProperty("params").GetProperty("source").GetString()!;
        var after = transports[1].Sent[2].GetProperty("params").GetProperty("source").GetString()!;
        Assert.Contains("(config) => {}", before, StringComparison.Ordinal);
        Assert.Contains("\"driverVersion\":\"0.0.0\"", before, StringComparison.Ordinal);
        Assert.Contains("(config) => { /* hotfix */ }", after, StringComparison.Ordinal);
        Assert.Contains("\"driverVersion\":\"0.0.0-hotfix.1\"", after, StringComparison.Ordinal);
        Assert.Equal(["0.0.0", "0.0.0-hotfix.1"], h.Log.Entries.Where(e => e.Msg == "cdpConnected").Select(e => e.Data!["driverVersion"]));
    }

    // ── BrowserHost ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Happy_path_launches_with_exact_args_attaches_then_completes_after_cdp_setup()
    {
        using var h = new Harness();

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(
            [new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)],
            h.Posted);
        var (exe, args) = Assert.Single(h.Launcher.Starts);
        Assert.Equal(Exe, exe);
        Assert.Equal(BrowserLaunch.BuildArguments(Path.Combine(ProfilesDir, AppId), 9222), args);
        Assert.Equal(StartSetup, h.Transport.Methods());
        Assert.Equal("__msBridge", h.Transport.Sent[0].GetProperty("params").GetProperty("name").GetString());
        var source = h.Transport.Sent[2].GetProperty("params").GetProperty("source").GetString()!;
        Assert.StartsWith(WrappedRuntime, source, StringComparison.Ordinal);
        Assert.Contains("\"binding\":\"__msBridge\",\"deliverEvent\":\"__msDeliver\",\"service\":\"netflix\",\"driverVersion\":\"0.0.0\",\"pointer\":\"blocked\"", source, StringComparison.Ordinal);
        Assert.Equal(StartUrl, h.Transport.Sent[4].GetProperty("params").GetProperty("url").GetString());
        Assert.Equal(9222, h.ConnectedPort);

        var launch = h.Log.Entries.Single(e => e.Msg == "appLaunch");
        Assert.Equal("browser", launch.Src);
        Assert.Contains("--kiosk", (IEnumerable<string>)launch.Data!["args"]!);
        Assert.Contains(h.Log.Entries, e => e.Msg == "appWindowAttached" && Equals(e.Data!["rootPid"], 4242));
        Assert.Contains(h.Log.Entries, e => e.Msg == "cdpConnected");
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    [Fact]
    public async Task Pointer_from_the_app_reaches_the_page_config()
    {
        using var h = new Harness(app: Netflix with { Pointer = PointerPolicy.Allowed });

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var script = h.Transport.Sent.Single(m => m.GetProperty("method").GetString() == "Page.addScriptToEvaluateOnNewDocument");
        Assert.Contains("\"pointer\":\"allowed\"", script.GetProperty("params").GetProperty("source").GetString()!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_browser_fails_without_launching()
    {
        using var h = new Harness(resolve: _ => null);

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        Assert.Equal([new CommandFailed(7, ErrorCode.Unexpected)], h.Posted);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal("browserNotFound", StartFailure(h).Data!["reason"]);
    }

    [Theory]
    [InlineData("runtime")]
    [InlineData("manifest")]
    public async Task Missing_page_asset_fails_naming_the_file_without_launching(string missing)
    {
        var file = missing == "runtime" ? RuntimePath : ManifestPath;
        using var h = new Harness();
        h.Files.TryRemove(file, out _);

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        Assert.Equal([new CommandFailed(7, ErrorCode.Unexpected)], h.Posted);
        Assert.Empty(h.Launcher.Starts);
        var failure = StartFailure(h);
        Assert.Equal("pageAssetMissing", failure.Data!["reason"]);
        Assert.Equal(file, failure.Data["file"]);
    }

    [Fact]
    public async Task Invalid_manifest_fails_naming_the_file_without_launching()
    {
        using var h = new Harness();
        h.Files[ManifestPath] = """{ "service": "prime", "matches": ["https://a.example/*"], "startUrl": "https://a.example/", "driverVersion": "1" }""";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        Assert.Empty(h.Launcher.Starts);
        var failure = StartFailure(h);
        Assert.Equal("pageAssetInvalid", failure.Data!["reason"]);
        Assert.Equal(ManifestPath, failure.Data["file"]);
    }

    [Fact]
    public async Task Launcher_exit_before_a_window_fails_and_kills_the_tree()
    {
        using var h = new Harness(findWindow: _ => null);
        h.Process.Exit(5);

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        Assert.Equal([new CommandFailed(7, ErrorCode.Unexpected)], h.Posted);
        var failure = StartFailure(h);
        Assert.Equal("launcherExited", failure.Data!["reason"]);
        Assert.Equal(5, failure.Data["exitCode"]);
        Assert.Equal(1, h.Process.KillCalls);
        Assert.Equal(0, h.ConnectCalls);
    }

    [Fact]
    public async Task No_window_within_20_seconds_fails_and_kills_the_tree()
    {
        var polls = 0;
        using var h = new Harness(findWindow: _ =>
        {
            Interlocked.Increment(ref polls);
            return null;
        });

        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => Volatile.Read(ref polls) >= 1);
        h.Time.Advance(TimeSpan.FromMilliseconds(19_900));
        await Task.Delay(100, Ct);
        Assert.Empty(h.Posted);

        h.Time.Advance(TimeSpan.FromMilliseconds(100));
        await h.WaitPosted(1);

        // Rozróżnienie AD-13: bez okna nie ma AppWindowAttached ani CdpUnavailable, tylko Unexpected z windowTimeout.
        Assert.Equal([new CommandFailed(7, ErrorCode.Unexpected)], h.Posted);
        Assert.Equal("windowTimeout", StartFailure(h).Data!["reason"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "appWindowAttached" or "cdpUnavailable" or "processExited");
        Assert.Equal(1, h.Process.KillCalls);
        Assert.Equal(TimeSpan.FromSeconds(20), h.Time.GetUtcNow() - Harness.T0);
    }

    [Fact]
    public async Task Stop_during_window_wait_fails_the_start_and_kills_the_tree()
    {
        using var h = new Harness(findWindow: _ => null);
        h.Host.Start(new StartApp(7, AppId));
        await Eventually(() => h.Launcher.Starts.Count == 1);

        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(3);
        await Task.Delay(100, Ct);

        AssertStoppedDuringStart(h, expectedPosted: 3);
        Assert.Equal(0, h.ConnectCalls);
    }

    [Fact]
    public async Task Launcher_returning_no_process_fails_with_process_start_failed()
    {
        using var h = new Harness();
        h.Launcher.ReturnNull = true;

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        Assert.Equal([new CommandFailed(7, ErrorCode.Unexpected)], h.Posted);
        Assert.Equal("processStartFailed", StartFailure(h).Data!["reason"]);
        Assert.Equal(0, h.ConnectCalls);
    }

    [Fact]
    public async Task Unknown_app_fails_without_launching()
    {
        using var h = new Harness();

        h.Host.Start(new StartApp(7, "prime"));
        await h.WaitPosted(1);

        Assert.Equal([new CommandFailed(7, ErrorCode.AppNotRegistered)], h.Posted);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal("unknownApp", StartFailure(h).Data!["reason"]);
    }

    [Fact]
    public async Task Blank_runtime_is_invalid_and_fails_naming_the_file_without_launching()
    {
        using var h = new Harness();
        h.Files[RuntimePath] = " \n\t";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);

        Assert.Empty(h.Launcher.Starts);
        var failure = StartFailure(h);
        Assert.Equal("pageAssetInvalid", failure.Data!["reason"]);
        Assert.Equal(RuntimePath, failure.Data["file"]);
    }

    // ── Story 6.4: wersja przeglądarki i rozróżnialne błędy startu ────────────

    [Fact]
    public async Task Changed_version_is_logged_before_app_launch_and_confirmed_by_get_version()
    {
        using var h = new Harness();
        h.Files[LastVersionPath] = "155.0.4283.45";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)], h.Posted);
        Assert.Equal([Exe], h.VersionReads);
        var messages = h.Log.Messages();
        Assert.True(Array.IndexOf(messages, "browserVersion") < Array.IndexOf(messages, "browserVersionChanged"));
        Assert.True(Array.IndexOf(messages, "browserVersionChanged") < Array.IndexOf(messages, "appLaunch"));

        var version = h.Log.Entries.Single(e => e.Msg == "browserVersion");
        Assert.Equal(LogLevel.Info, version.Level);
        Assert.Equal("browser", version.Src);
        Assert.Equal(AppId, version.Data!["appId"]);
        Assert.Equal(CurrentVersion, version.Data["version"]);
        Assert.Equal("155.0.4283.45", version.Data["previous"]);

        var changed = h.Log.Entries.Single(e => e.Msg == "browserVersionChanged");
        Assert.Equal(LogLevel.Info, changed.Level);
        Assert.Equal(AppId, changed.Data!["appId"]);
        Assert.Equal("155.0.4283.45", changed.Data["from"]);
        Assert.Equal(CurrentVersion, changed.Data["to"]);

        Assert.Equal(CurrentVersion, h.Log.Entries.Single(e => e.Msg == "cdpConnected").Data!["browserVersion"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    [Theory]
    [InlineData("156.0.4314.50", "156.0.4314.50")]
    [InlineData("156.0.4314.050", "156.0.4314.50")]
    [InlineData("156.0.4314", "156.0.4314.0")]
    [InlineData("156.0.4314.0", "156.0.4314")]
    [InlineData("156.0.4314.50\r\n", "156.0.4314.50")]
    public async Task Same_version_logs_only_browser_version_before_app_launch(string lastVersion, string exeVersion)
    {
        using var h = new Harness();
        h.Files[LastVersionPath] = lastVersion;
        h.ExeVersion = exeVersion;

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal(new CommandCompleted(7), h.Posted[1]);
        var messages = h.Log.Messages();
        Assert.True(Array.IndexOf(messages, "browserVersion") < Array.IndexOf(messages, "appLaunch"));
        var version = h.Log.Entries.Single(e => e.Msg == "browserVersion");
        Assert.Equal(version.Data!["previous"], version.Data["version"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "browserVersionChanged");
    }

    [Theory]
    [InlineData(null, CurrentVersion, CurrentVersion, "unknown")]
    [InlineData("", CurrentVersion, CurrentVersion, "unknown")]
    [InlineData("  \r\n", CurrentVersion, CurrentVersion, "unknown")]
    [InlineData("garbage", CurrentVersion, CurrentVersion, "unknown")]
    [InlineData("155.0.4283.45", null, "unknown", "155.0.4283.45")]
    [InlineData(null, null, "unknown", "unknown")]
    public async Task Unknown_version_is_logged_as_unknown_without_a_change_entry_and_the_start_continues(
        string? lastVersion, string? exeVersion, string expectedVersion, string expectedPrevious)
    {
        using var h = new Harness();
        if (lastVersion is not null)
        {
            h.Files[LastVersionPath] = lastVersion;
        }

        h.ExeVersion = exeVersion;

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7)], h.Posted);
        var version = h.Log.Entries.Single(e => e.Msg == "browserVersion");
        Assert.Equal(expectedVersion, version.Data!["version"]);
        Assert.Equal(expectedPrevious, version.Data["previous"]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "browserVersionChanged" or "browserVersionMismatch");

        // Nieznana wersja binarki nie blokuje potwierdzenia: cdpConnected niesie wersję z product.
        Assert.Equal(CurrentVersion, h.Log.Entries.Single(e => e.Msg == "cdpConnected").Data!["browserVersion"]);
    }

    [Fact]
    public async Task Cdp_unavailable_carries_unknown_version_when_the_exe_version_is_unreadable()
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        h.ExeVersion = null;

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);
        h.Time.Advance(TimeSpan.FromSeconds(15));
        await h.WaitPosted(2);

        Assert.Equal(new CommandFailed(7, ErrorCode.CdpUnavailable), h.Posted[1]);
        Assert.Equal("unknown", h.Log.Entries.Single(e => e.Msg == "cdpUnavailable").Data!["browserVersion"]);
    }

    [Fact]
    public async Task Version_change_is_logged_before_launch_even_when_cdp_then_never_answers()
    {
        using var h = new Harness(connect: async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        h.Files[LastVersionPath] = "155.0.4283.45";

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);
        h.Time.Advance(TimeSpan.FromSeconds(15));
        await h.WaitPosted(2);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandFailed(7, ErrorCode.CdpUnavailable)], h.Posted);
        var messages = h.Log.Messages();
        Assert.True(Array.IndexOf(messages, "browserVersionChanged") < Array.IndexOf(messages, "appLaunch"));
        var changed = h.Log.Entries.Single(e => e.Msg == "browserVersionChanged");
        Assert.Equal("155.0.4283.45", changed.Data!["from"]);
        Assert.Equal(CurrentVersion, changed.Data["to"]);
        Assert.Equal(CurrentVersion, h.Log.Entries.Single(e => e.Msg == "cdpUnavailable").Data!["browserVersion"]);
    }

    [Theory]
    [InlineData(true, false, ErrorCode.ProfileInUse)]
    [InlineData(false, true, ErrorCode.PortInUse)]
    [InlineData(true, true, ErrorCode.ProfileInUse)]
    public async Task Held_profile_or_port_fails_without_launching_and_a_later_start_works(bool profileHeld, bool portHeld, ErrorCode expected)
    {
        using var h = new Harness();
        h.ProfileHeld = profileHeld;
        h.PortHeld = portHeld;

        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(1);
        await Task.Delay(100, Ct);

        Assert.Equal([new CommandFailed(7, expected)], h.Posted);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal(0, h.ConnectCalls);
        Assert.Empty(h.VersionReads);
        var failure = StartFailure(h);
        if (expected == ErrorCode.ProfileInUse)
        {
            Assert.Equal("profileInUse", failure.Data!["reason"]);
            Assert.Equal(ProfileDir, failure.Data["profileDir"]);
            Assert.Empty(h.PortChecks);
        }
        else
        {
            Assert.Equal("portInUse", failure.Data!["reason"]);
            Assert.Equal(9222, failure.Data["cdpPort"]);
            Assert.Equal([9222], h.PortChecks);
        }

        Assert.Equal(ProfileDir, Assert.Single(h.ProfileChecks).Dir);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "appLaunch" or "browserVersion");

        // Sesja jest wyrejestrowana: kolejny start po zwolnieniu zasobów działa normalnie.
        h.ProfileHeld = false;
        h.PortHeld = false;
        h.Host.Start(new StartApp(8, AppId));
        await h.WaitPosted(3);

        Assert.Equal([new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(8)], h.Posted.Skip(1));
        Assert.Single(h.Launcher.Starts);
        Assert.Equal(0, h.Process.CloseCalls);
    }

    [Fact]
    public async Task Restart_checks_profile_and_port_only_after_the_old_root_has_exited()
    {
        using var h = new Harness(connect: (_, _) => Task.FromResult<ICdpTransport?>(new FakeTransport()));
        h.Process.IgnoreClose = true;
        h.Process.IgnoreKill = true;
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Host.Start(new StartApp(8, AppId));
        await Eventually(() => h.Process.TimedWaits == 1);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await Eventually(() => h.Process.TimedWaits == 2);
        h.Time.Advance(TimeSpan.FromSeconds(1));
        await Task.Delay(100, Ct);
        Assert.Single(h.ProfileChecks);

        // Stary korzeń kończy się dopiero po zabiciu drzewa: kontrola nowego startu idzie po jego wyjściu.
        h.Process.Exit(1);
        await h.WaitPosted(4);

        Assert.Equal([new AppWindowAttached(AppId, 0x1235, 4243, Adopted: false), new CommandCompleted(8)], h.Posted.Skip(2));
        Assert.Equal(2, h.ProfileChecks.Count);
        Assert.False(h.ProfileChecks[0].FirstExited);
        Assert.True(h.ProfileChecks[1].FirstExited);
        Assert.Equal([9222, 9222], h.PortChecks);
        Assert.Equal(2, h.Launcher.Starts.Count);
    }

    [Fact]
    public async Task Starting_window_attached_after_home_gets_compensation_not_foreground()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        var start = Assert.Single(orchestrator.Handle(new LaunchApp(AppId)).Commands.OfType<StartApp>());
        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.Contains(home.Commands, c => c is ShowShell);
        using var h = new Harness();

        h.Host.Start(start);
        await h.WaitPosted(2);
        var attached = orchestrator.Handle(h.Posted[0]);

        Assert.Equal(AppLifecycleState.Background, OrchestratorTestSupport.StateOf(attached.Snapshot!, AppId));
        Assert.Contains(attached.Commands, c => c is MuteProcessTree { RootPid: 4242 });
        Assert.Contains(attached.Commands, c => c is MinimizeWindow { Hwnd: 0x1234 });
        Assert.DoesNotContain(attached.Commands, c => c is ActivateWindow);
    }
}
