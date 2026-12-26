using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using Microsoft.Extensions.Time.Testing;
using MediaStation.Core.Orchestrator;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

public class OrchestratorStartupTests
{
    /// <summary>The check of the end of the adoption window (AD-5, AD-14): a reserved timer id and no cmdId, so it shifts no number of the other commands.</summary>
    private static ScheduleTimer StaleMuteCheckAt(int seconds) =>
        new(0, StaleMuteCleanupPolicy.TimerId, StaleMuteCleanupPolicy.TimerOwner, T0.AddSeconds(seconds));

    [Fact]
    public void Snapshot_carries_icon_and_type_from_the_same_entries_as_the_factory()
    {
        var config = OrchestratorTestSupport.WebAndMoonlight() with { MissingIcons = new HashSet<string> { "moonlight-pc" } };

        var (_, started) = OrchestratorTestSupport.StartedWith(config);

        Assert.Equal(new ImageRef(ImageHost.Icons, "netflix.png"), started.Apps[0].Icon);
        Assert.Equal(AppType.Web, started.Apps[0].Type);
        Assert.Null(started.Apps[1].Icon);
        Assert.Equal(AppType.Moonlight, started.Apps[1].Type);
    }

    [Fact]
    public void First_started_yields_placeholder_with_not_running_apps_and_default_focus()
    {
        var orchestrator = Create();

        var result = orchestrator.Handle(new OrchestratorStarted());

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(
                new SetInputRouting(1, InputMode.Shell, null, PointerPolicy.Blocked, 1),
                command),
            command => Assert.Equal(2, Assert.IsType<SetAppRegistry>(command).Entries.Count),
            command => Assert.Equal(new ProbeExisting(2, "netflix"), command),
            command => Assert.Equal(new ProbeExisting(3, "plex"), command),
            command => Assert.Equal(StaleMuteCheckAt(10), command),
            command => Assert.Equal(new SetLanguage(0, SettingsLanguage.En), command),
            command => Assert.Equal(new ReadAutostart(0), command));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(1, snapshot.Rev);
        Assert.Equal(ShellScreen.Placeholder, snapshot.Screen);
        Assert.Empty(snapshot.ConfigErrors);
        Assert.Collection(
            snapshot.Apps,
            app =>
            {
                Assert.Equal("netflix", app.AppId);
                Assert.Equal(AppCategory.Video, app.Category);
                Assert.Equal(AppLifecycleState.NotRunning, app.State);
            },
            app =>
            {
                Assert.Equal("plex", app.AppId);
                Assert.Equal(AppCategory.Game, app.Category);
                Assert.Equal(AppLifecycleState.NotRunning, app.State);
            });
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 1), snapshot.FocusRequest);
    }

    [Fact]
    public void Next_started_advances_rev_focus_seq_and_routing_epoch()
    {
        var orchestrator = Create();

        var firstResult = orchestrator.Handle(new OrchestratorStarted());
        var first = Assert.IsType<ShellSnapshot>(firstResult.Snapshot);
        var secondResult = orchestrator.Handle(new OrchestratorStarted());
        var second = Assert.IsType<ShellSnapshot>(secondResult.Snapshot);

        Assert.Equal(1, first.Rev);
        Assert.Equal(1, first.FocusRequest!.Seq);
        Assert.Equal(2, second.Rev);
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 2), second.FocusRequest);
        Assert.Collection(
            firstResult.Commands,
            command => Assert.Equal(
                new SetInputRouting(1, InputMode.Shell, null, PointerPolicy.Blocked, 1),
                command),
            command => Assert.Equal(2, Assert.IsType<SetAppRegistry>(command).Entries.Count),
            command => Assert.Equal(new ProbeExisting(2, "netflix"), command),
            command => Assert.Equal(new ProbeExisting(3, "plex"), command),
            command => Assert.Equal(StaleMuteCheckAt(10), command),
            command => Assert.Equal(new SetLanguage(0, SettingsLanguage.En), command),
            command => Assert.Equal(new ReadAutostart(0), command));

        // The second start plans no second cleanup: the command goes once per process (AD-5).
        Assert.Collection(
            secondResult.Commands,
            command => Assert.Equal(
                new SetInputRouting(4, InputMode.Shell, null, PointerPolicy.Blocked, 2),
                command),
            command => Assert.IsType<SetAppRegistry>(command),
            command => Assert.Equal(new ProbeExisting(5, "netflix"), command),
            command => Assert.Equal(new ProbeExisting(6, "plex"), command),
            command => Assert.Equal(new SetLanguage(0, SettingsLanguage.En), command),
            command => Assert.Equal(new ReadAutostart(0), command));
    }

    /// <summary>
    /// Wybudzenie bez żadnej żywej aplikacji pokazuje shell (AD-10): jedyna komenda to <see cref="ShowShell"/>,
    /// bez routingu, bo tryb jest już <c>shell</c>; snapshot ma nowy <c>rev</c> i <c>seq</c>.
    /// </summary>
    [Fact]
    public void System_resumed_with_nothing_running_shows_shell_with_new_rev_and_seq()
    {
        var orchestrator = Create();
        var started = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);

        var result = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Equal(new ShowShell(4), Assert.Single(result.Commands));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(2, snapshot.Rev);
        Assert.Equal(ShellScreen.Placeholder, snapshot.Screen);
        Assert.Equal(started.Apps, snapshot.Apps);
        Assert.Empty(snapshot.ConfigErrors);
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 2), snapshot.FocusRequest);
    }

    /// <summary>
    /// Wybudzenie z pierwszego planu planuje termin <c>pause</c>, bo wyciszenie i minimalizacja aplikacji webowej czekają na wynik, i oddaje shellowi wejście,
    /// a na końcu odświeża sesję każdej żywej aplikacji webowej. Aplikacja w <c>NotRunning</c> nie dostaje <see cref="RenewSession"/>,
    /// a Moonlight nie ma sesji CDP do odświeżenia.
    /// </summary>
    [Fact]
    public void System_resumed_from_foreground_schedules_the_pause_deadline_shows_shell_routes_shell_and_renews_only_live_web_apps()
    {
        var (orchestrator, started) = StartedWith(TwoWebAndMoonlight());
        Background(orchestrator, "moonlight-pc", 0x3C4D);
        Foreground(orchestrator, "netflix", 0x1A2B);

        var result = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new ScheduleTimer(23, 3, "pause", T0.AddMilliseconds(500)), command),
            command => Assert.Equal(new ShowShell(26), command),
            command => Assert.Equal(
                new SetInputRouting(27, InputMode.Shell, null, PointerPolicy.Blocked, 5),
                command),
            command => Assert.Equal(new RenewSession(28, "netflix"), command));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(started.Rev + 6, snapshot.Rev);
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 2), snapshot.FocusRequest);
        Assert.Equal(AppLifecycleState.Background, StateOf(snapshot, "netflix"));
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, "plex-web"));
        Assert.Equal(AppLifecycleState.Background, StateOf(snapshot, "moonlight-pc"));
    }

    /// <summary>
    /// Wybudzenie z Home nie ma czego chować ani przestawiać: komendy to <see cref="ShowShell"/>, bo obce okno mogło
    /// zakryć shell, i odświeżenie sesji webowej aplikacji z <c>Background</c>, bez minimalizacji i routingu.
    /// </summary>
    [Fact]
    public void System_resumed_from_home_shows_shell_and_renews_only_the_web_app()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        Background(orchestrator, "plex", 0x2B3C);

        var result = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new ShowShell(29), command),
            command => Assert.Equal(new RenewSession(30, "netflix"), command));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 2), snapshot.FocusRequest);
        Assert.Equal(AppLifecycleState.Background, StateOf(snapshot, "netflix"));
        Assert.Equal(AppLifecycleState.Background, StateOf(snapshot, "plex"));
    }

    /// <summary>
    /// Po <see cref="ShowShell"/> kolejność <see cref="RenewSession"/> idzie za <c>apps.json</c>, a nie za kolejnością zmian stanu:
    /// <c>plex-web</c> schodzi do <c>Background</c> pierwsze, ale odświeżenie dostaje po <c>netflix</c>.
    /// Moonlight nie ma sesji CDP, więc nie dostaje komendy odświeżenia.
    /// </summary>
    [Fact]
    public void System_resumed_shows_shell_then_renews_web_apps_in_apps_json_order_and_skips_moonlight()
    {
        var (orchestrator, _) = StartedWith(TwoWebAndMoonlight());
        Background(orchestrator, "plex-web", 0x2B3C);
        Background(orchestrator, "netflix", 0x1A2B);

        var result = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new ShowShell(33), command),
            command => Assert.Equal(new RenewSession(34, "netflix"), command),
            command => Assert.Equal(new RenewSession(35, "plex-web"), command));
    }

    /// <summary>
    /// Wybudzenie w trakcie <c>Starting</c> pokazuje shell, ale nie odświeża sesji, bo aplikacja nie ma jej jeszcze czym odświeżyć;
    /// spóźnione okno przegrywa z nowszą decyzją i dostaje kompensację bez aktywacji.
    /// </summary>
    [Fact]
    public void System_resumed_while_app_is_starting_shows_shell_skips_renew_and_late_window_is_compensated()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));

        var resumed = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Equal(new ShowShell(6), Assert.Single(resumed.Commands));
        Assert.Equal(
            new FocusRequest(FocusRequest.DefaultTarget, 2),
            Assert.IsType<ShellSnapshot>(resumed.Snapshot).FocusRequest);

        var attached = orchestrator.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        Assert.Collection(
            attached.Commands,
            command => Assert.Equal(new MuteProcessTree(7, 4321), command),
            command => Assert.Equal(new MinimizeWindow(8, 0x1A2B), command),
            command => Assert.Equal(new CancelTimer(9, 1), command),
            command => AssertManaged(command, 10, 1, (0x1A2B, 4321)));
        Assert.DoesNotContain(attached.Commands, command => command is ActivateWindow or RenewSession);
        Assert.Equal(
            AppLifecycleState.Background,
            StateOf(Assert.IsType<ShellSnapshot>(attached.Snapshot), "netflix"));
    }

    /// <summary>
    /// Timeout <c>Starting</c> biegnie przez wybudzenie dalej: bez okna aplikacja kończy start w <c>Failed</c>,
    /// bez komend i bez nowego fokusu.
    /// </summary>
    [Fact]
    public void Start_timeout_after_system_resumed_enters_failed_without_new_focus()
    {
        var time = new FakeTimeProvider(T0);
        var (orchestrator, _) = Started(time);
        orchestrator.Handle(new LaunchApp("netflix"));
        var resumed = Assert.IsType<ShellSnapshot>(
            orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC")).Snapshot);
        time.Advance(TimeSpan.FromSeconds(30));

        var result = orchestrator.Handle(new TimerElapsed(1));

        Assert.Empty(result.Commands);
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(resumed.Rev + 1, snapshot.Rev);
        Assert.Equal(resumed.FocusRequest, snapshot.FocusRequest);
        Assert.Equal(AppLifecycleState.Failed, StateOf(snapshot, "netflix"));
    }

    /// <summary>
    /// Wybudzenie nie odświeża sesji aplikacji w <c>Failed</c> ani w <c>Stopping</c>: pierwsza nie ma żywego CDP,
    /// a druga należy do korelacji stopu; shell wraca na wierzch, a stan aplikacji się nie zmienia.
    /// </summary>
    [Theory]
    [InlineData("failed")]
    [InlineData("stopping")]
    public void System_resumed_shows_shell_but_does_not_renew_web_app_that_is_failed_or_stopping(string state)
    {
        var (orchestrator, _) = Started();
        ShellSnapshot before;
        if (state == "failed")
        {
            Foreground(orchestrator, "netflix");
            before = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new CdpLost("netflix")).Snapshot);
        }
        else
        {
            Background(orchestrator, "netflix");
            before = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new CloseApp("netflix")).Snapshot);
        }

        var result = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.IsType<ShowShell>(Assert.Single(result.Commands));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(before.Rev + 1, snapshot.Rev);
        Assert.Equal(
            state == "failed" ? AppLifecycleState.Failed : AppLifecycleState.Stopping,
            StateOf(snapshot, "netflix"));
    }

    /// <summary>
    /// Ticket 14.13 (AD-10): every wake with no app in <c>Foreground</c> sends exactly one <see cref="ShowShell"/>,
    /// whatever the state of the web app, and no routing and no <see cref="MinimizeWindow"/>: the mode is already <c>shell</c>.
    /// </summary>
    [Theory]
    [InlineData("notRunning")]
    [InlineData("background")]
    [InlineData("starting")]
    [InlineData("stopping")]
    [InlineData("failed")]
    public void System_resumed_without_a_foreground_app_sends_one_show_shell_and_no_routing_or_minimize(string state)
    {
        var (orchestrator, _) = Started();
        switch (state)
        {
            case "background":
                Background(orchestrator, "netflix");
                break;
            case "starting":
                orchestrator.Handle(new LaunchApp("netflix"));
                break;
            case "stopping":
                Background(orchestrator, "netflix");
                orchestrator.Handle(new CloseApp("netflix"));
                break;
            case "failed":
                Foreground(orchestrator, "netflix");
                orchestrator.Handle(new CdpLost("netflix"));
                break;
        }

        var result = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Single(result.Commands, command => command is ShowShell);
        Assert.IsType<ShowShell>(result.Commands[0]);
        Assert.DoesNotContain(result.Commands, command => command is SetInputRouting or MinimizeWindow or MuteProcessTree);
        Assert.Equal(state == "background", result.Commands.Any(command => command is RenewSession));
        var expected = state switch
        {
            "background" => AppLifecycleState.Background,
            "starting" => AppLifecycleState.Starting,
            "stopping" => AppLifecycleState.Stopping,
            "failed" => AppLifecycleState.Failed,
            _ => AppLifecycleState.NotRunning,
        };
        Assert.Equal(expected, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "netflix"));
    }

    /// <summary>
    /// Ticket 14.13: an app in <c>Foreground</c> without a known <c>hwnd</c> (DW-42) stays as it is on a wake: no window command and no routing,
    /// because <see cref="ShowShell"/> without the routing change would leave the app <c>Foreground</c> under the shell. Its session is renewed.
    /// </summary>
    [Fact]
    public void System_resumed_from_foreground_without_hwnd_sends_no_window_command_and_renews()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        ClearHwnd(orchestrator, "netflix");

        var result = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Single(result.Commands, command => command is RenewSession);
        Assert.DoesNotContain(result.Commands, command => command is ShowShell or SetInputRouting or MinimizeWindow or MuteProcessTree);
        Assert.Equal(
            AppLifecycleState.Foreground,
            StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "netflix"));
    }

    /// <summary>The state <c>Foreground</c> without <c>hwnd</c> is not reachable through the public messages, so the test clears it by reflection.</summary>
    private static void ClearHwnd(CoreOrchestrator orchestrator, string appId)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var apps = (System.Collections.IEnumerable)typeof(CoreOrchestrator).GetField("_apps", flags)!.GetValue(orchestrator)!;
        foreach (var app in apps)
        {
            var type = app.GetType();
            if ((string)type.GetProperty("AppId")!.GetValue(app)! == appId)
            {
                type.GetProperty("Hwnd")!.SetValue(app, null);
            }
        }
    }
}
