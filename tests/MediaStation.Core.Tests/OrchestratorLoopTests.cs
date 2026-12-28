using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using MediaStation.App.Hosts;
using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// <see cref="OrchestratorLoop.Post"/>: jedyne wejście do kolejki dla adapterów oraz zachowanie po
/// <c>Dispose</c> i w wyścigu z zamknięciem.
/// </summary>
public class OrchestratorLoopTests
{
    /// <summary>Punkt startowy zegara; <c>startingTimeout</c> z domyślnych <see cref="Settings"/> to 30 s, a <c>stoppingTimeout</c> — 45 s.</summary>
    private static readonly DateTimeOffset T0 = new(2026, 10, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Posted_event_is_handled_and_publishes_next_snapshot()
    {
        using var loop = CreateLoop(out var published, out _);

        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        WaitFor(() => published.Count >= 2);

        var first = published.ElementAt(0);
        var second = published.ElementAt(1);
        Assert.Equal(1, first.Rev);
        Assert.Equal(2, second.Rev);
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 2), second.FocusRequest);
    }

    [Fact]
    public void Startup_dispatches_shell_routing_before_publishing_snapshot()
    {
        var order = new List<string>();
        var published = new ManualResetEventSlim();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                lock (order)
                {
                    order.AddRange(batch.Select(command => "dispatch:" + command.GetType().Name));
                }
            },
            _ =>
            {
                lock (order)
                {
                    order.Add("publish");
                }

                published.Set();
            },
            _ => { },
            new NullLog());

        loop.Start();
        Assert.True(published.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        lock (order)
        {
            Assert.Equal(
                ["dispatch:SetInputRouting", "dispatch:SetAppRegistry", "dispatch:ProbeExisting", "dispatch:ProbeExisting", "dispatch:ScheduleTimer", "dispatch:SetLanguage", "dispatch:ReadAutostart", "publish"],
                order);
        }
    }

    [Fact]
    public void Posted_launch_app_reaches_dispatcher_and_snapshot_shows_starting()
    {
        using var loop = CreateLoop(out var published, out var dispatched);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => dispatched.Count >= 9);
        WaitFor(() => published.Count >= 2);

        // Index 1 is the registry; 4 is the check of the end of the adoption window that the start plans (AD-5); 5 and 6 are the language and the read of the task.
        Assert.Equal(new StartApp(4, "netflix"), dispatched.ElementAt(7));
        Assert.Equal(new ScheduleTimer(5, 1, "netflix", T0.AddSeconds(30)), dispatched.ElementAt(8));
        Assert.Equal(
            AppLifecycleState.Starting,
            published.ElementAt(1).Apps.Single(app => app.AppId == "netflix").State);
    }

    /// <summary>Netflix na pierwszym planie i Back wysłany do strony: <c>cmdId</c> i <c>timerId</c> terminu.</summary>
    private static (long CmdId, long TimerId) StartBack(OrchestratorLoop loop, ConcurrentQueue<ShellSnapshot> published, ConcurrentQueue<Command> dispatched)
    {
        loop.Start();
        WaitFor(() => published.Count >= 1);
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Any(snapshot => snapshot.Apps.Single(app => app.AppId == "netflix").State == AppLifecycleState.Foreground));

        loop.Post(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => dispatched.Any(command => command is ScheduleTimer { Owner: "back" }));
        return (dispatched.OfType<SendPageBack>().Single().CmdId, dispatched.OfType<ScheduleTimer>().Single(timer => timer.Owner == "back").TimerId);
    }

    [Theory]
    [InlineData(true, "handled")]
    [InlineData(false, "notHandled")]
    public void Page_back_answered_logs_back_resolved_with_the_outcome_in_camel_case(bool handled, string outcome)
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out var dispatched, log);
        var (cmdId, _) = StartBack(loop, published, dispatched);

        loop.Post(new PageBackAnswered("netflix", cmdId, handled));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "backResolved"));

        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "backResolved");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal("netflix", entry.Data!["appId"]);
        Assert.Equal(cmdId, entry.Data["cmdId"]);
        Assert.Equal(outcome, entry.Data["outcome"]);
        Assert.Equal(3, entry.Data.Count);
        Assert.DoesNotContain(log.Entries, candidate => candidate.Msg == "backTimeout");
    }

    /// <summary>The app in <c>Foreground</c> of <c>WebMoonlightAndNative()</c> with its <c>back</c> policy at the AD-11 default; returns the loop, its log and the dispatched commands, after Back.</summary>
    private static (OrchestratorLoop Loop, RecordingLog Log, ConcurrentQueue<Command> Dispatched) BackOn(string appId)
    {
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var dispatched = new ConcurrentQueue<Command>();
        var loop = new OrchestratorLoop(
            new CoreOrchestrator(WebMoonlightAndNative(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            published.Enqueue,
            _ => { },
            log);
        loop.Start();
        WaitFor(() => published.Count >= 1);
        loop.Post(new LaunchApp(appId));
        loop.Post(new AppWindowAttached(appId, 0x3C4D, 4321, Adopted: false));
        WaitFor(() => published.Any(snapshot => snapshot.Apps.Single(app => app.AppId == appId).State == AppLifecycleState.Foreground));
        loop.Post(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 1));
        return (loop, log, dispatched);
    }

    [Fact]
    public void Back_policy_key_logs_back_policy_applied_with_the_vk_and_the_cmd_id()
    {
        var (loop, log, dispatched) = BackOn("moonlight-pc");
        using var disposable = loop;
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "backPolicyApplied"));

        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "backPolicyApplied");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal("moonlight-pc", entry.Data!["appId"]);
        Assert.Equal("key", entry.Data["policy"]);
        Assert.Equal(0x1B, entry.Data["vk"]);
        Assert.Equal(Assert.Single(dispatched.OfType<SendKey>()).CmdId, entry.Data["cmdId"]);
        Assert.Equal(4, entry.Data.Count);
        Assert.DoesNotContain(log.Entries, candidate => candidate.Msg == "backResolved");
    }

    [Fact]
    public void Back_policy_home_logs_back_policy_applied_without_the_vk_and_the_cmd_id()
    {
        var (loop, log, _) = BackOn("plex");
        using var disposable = loop;
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "backPolicyApplied"));

        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "backPolicyApplied");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("plex", entry.Data!["appId"]);
        Assert.Equal("home", entry.Data["policy"]);
        Assert.Equal(2, entry.Data.Count);
        Assert.DoesNotContain(log.Entries, candidate => candidate.Msg == "backResolved");
    }

    [Fact]
    public void Back_deadline_logs_one_back_timeout_warning_and_a_late_answer_logs_stale_answer_with_no_state_change()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out var dispatched, log);
        var (cmdId, timerId) = StartBack(loop, published, dispatched);

        loop.Post(new TimerElapsed(timerId));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "backTimeout"));
        var changes = log.Entries.Count(entry => entry.Msg == "appStateChanged");

        loop.Post(new PageBackAnswered("netflix", cmdId, true));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "backResolved"));

        var timeout = Assert.Single(log.Entries, entry => entry.Msg == "backTimeout");
        Assert.Equal(LogLevel.Warn, timeout.Level);
        Assert.Equal("netflix", timeout.Data!["appId"]);
        Assert.Equal(cmdId, timeout.Data["cmdId"]);
        Assert.Equal(2, timeout.Data.Count);

        var stale = Assert.Single(log.Entries, entry => entry.Msg == "backResolved");
        Assert.Equal(LogLevel.Info, stale.Level);
        Assert.Equal("staleAnswer", stale.Data!["outcome"]);
        Assert.Equal(changes, log.Entries.Count(entry => entry.Msg == "appStateChanged"));
    }

    [Fact]
    public void Back_exit_publishes_the_home_action_after_its_snapshot()
    {
        var order = new ConcurrentQueue<string>();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            snapshot => order.Enqueue("snapshot:" + snapshot.Apps.Single(app => app.AppId == "netflix").State),
            action => order.Enqueue("action:" + action.Kind),
            new NullLog());
        loop.Start();
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        loop.Post(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => dispatched.Any(command => command is SendPageBack));

        loop.Post(new PageBackAnswered("netflix", dispatched.OfType<SendPageBack>().Single().CmdId, false));
        WaitFor(() => order.Contains("action:Home"));

        Assert.Equal(["snapshot:Background", "action:Home"], order.TakeLast(2));
    }

    [Fact]
    public void Command_failed_with_unknown_cmd_id_logs_warn_and_does_not_change_rev()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new CommandFailed(999, ErrorCode.CdpUnavailable));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "commandFailed"));

        Assert.Single(published);
        var entry = Assert.Single(log.Entries, entry => entry.Msg == "commandFailed");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal(999L, entry.Data!["cmdId"]);
        Assert.Equal(ErrorCode.CdpUnavailable, entry.Data["errorCode"]);
    }

    [Fact]
    public void Cdp_lost_of_a_live_app_logs_handled_with_the_failed_state()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);
        loop.Post(new CdpLost("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "cdpLostHandled"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "cdpLostHandled");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal("netflix", entry.Data!["appId"]);
        Assert.Equal(AppLifecycleState.Failed, entry.Data["state"]);
        WaitFor(() => published.Count >= 4);
        Assert.Equal(AppLifecycleState.Failed, published.Last().Apps.Single(app => app.AppId == "netflix").State);
    }

    // AD-29: the loop publishes the message of the screen of a computer, after the settings of the same step.
    [Fact]
    public void The_computers_of_a_step_are_published()
    {
        const string host = "host-00000000-0000-4000-8000-000000000001";
        var commands = new ConcurrentQueue<Command>();
        var published = new ConcurrentQueue<ShellMoonlight>();
        var config = TwoApps() with { Computers = [new MoonlightComputer(host, "TEST-PC-1", true, [])] };
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(config, new FakeTimeProvider(T0), moonlightCatalog: true),
            batch =>
            {
                foreach (var command in batch)
                {
                    commands.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            new RecordingLog(),
            publishMoonlight: published.Enqueue);
        loop.Start();
        TestWait.Until(() => commands.OfType<ReadMoonlightStore>().Any(), () => "no read of the store");

        loop.Post(new ViewChanged(ShellView.Computer, HostId: host));
        TestWait.Until(
            () => published.Any(message => message.Computers.Any(computer => computer.ListState == ComputerListState.Reading)),
            () => "no message with a read of the games");

        Assert.Equal(host, Assert.Single(published.First().Computers).HostId);
        Assert.Contains(commands, command => command is ReadMoonlightGames);
    }

    // E03-REQ-03 and E03-REQ-05: an unreadable store and a new state of a computer go to the log with codes and the appId only.
    [Fact]
    public void An_unreadable_store_and_a_state_of_a_computer_are_logged_without_names()
    {
        const string host = "host-00000000-0000-4000-8000-000000000001";
        var log = new RecordingLog();
        var commands = new ConcurrentQueue<Command>();
        var config = TwoApps() with { Computers = [new MoonlightComputer(host, "TEST-PC-1", true, [])] };
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(config, new FakeTimeProvider(T0), moonlightCatalog: true),
            batch =>
            {
                foreach (var command in batch)
                {
                    commands.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        WaitFor(() => commands.OfType<ReadMoonlightStore>().Any());

        loop.Post(new MoonlightStoreRead(commands.OfType<ReadMoonlightStore>().First().CmdId, MoonlightStoreStatus.Unreadable, MoonlightStoreError.AccessDenied, []));
        loop.Post(new ViewChanged(ShellView.Home, AppCategory.Game));
        WaitFor(() => commands.OfType<AskMoonlightComputers>().Any());
        loop.Post(new MoonlightComputerRead(commands.OfType<AskMoonlightComputers>().First().CmdId, host, true, RunningGame.Unknown));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "computerStateChanged"));

        var unreadable = Assert.Single(log.Entries, entry => entry.Msg == "moonlightStoreUnreadable");
        Assert.Equal(LogLevel.Warn, unreadable.Level);
        Assert.Equal(["reason"], unreadable.Data!.Keys);
        var changed = Assert.Single(log.Entries, entry => entry.Msg == "computerStateChanged");
        Assert.Equal(LogLevel.Info, changed.Level);
        Assert.Equal(["appId", "from", "to"], changed.Data!.Keys.Order());
        Assert.Equal(host, changed.Data["appId"]);
    }

    // E03-REQ-05: the program of Moonlight goes to the log with its state, version and source, never with its path.
    [Fact]
    public void The_moonlight_program_is_logged_without_its_path()
    {
        var log = new RecordingLog();
        var commands = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), moonlightProgram: true),
            batch =>
            {
                foreach (var command in batch)
                {
                    commands.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        WaitFor(() => commands.OfType<FindMoonlightProgram>().Any());

        loop.Post(new MoonlightProgramRead(commands.OfType<FindMoonlightProgram>().First().CmdId, MoonlightProgramState.Found, "6.2.0", MoonlightProgramSource.Choice)
        {
            Exe = @"C:\Test\Moonlight.exe",
        });
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "moonlightProgram"));

        var found = Assert.Single(log.Entries, entry => entry.Msg == "moonlightProgram");
        Assert.Equal(LogLevel.Info, found.Level);
        Assert.Equal(["source", "state", "version"], found.Data!.Keys.Order());
        Assert.Equal("6.2.0", found.Data["version"]);
    }

    [Fact]
    public void Ignored_cdp_lost_logs_handled_with_a_null_state()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new CdpLost("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "cdpLostHandled"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "cdpLostHandled");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("netflix", entry.Data!["appId"]);
        Assert.True(entry.Data.ContainsKey("state"));
        Assert.Null(entry.Data["state"]);
        Assert.Single(published);
    }

    [Fact]
    public void Page_version_rejected_of_a_live_app_logs_handled_with_v_and_the_failed_state()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);
        loop.Post(new PageVersionRejected("netflix", 2));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "pageVersionRejectedHandled"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "pageVersionRejectedHandled");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal("netflix", entry.Data!["appId"]);
        Assert.Equal(2, entry.Data["v"]);
        Assert.Equal(AppLifecycleState.Failed, entry.Data["state"]);
        Assert.DoesNotContain(log.Entries, e => e.Msg == "cdpLostHandled");
        WaitFor(() => published.Count >= 4);
        Assert.Equal(AppLifecycleState.Failed, published.Last().Apps.Single(app => app.AppId == "netflix").State);
    }

    [Fact]
    public void Ignored_page_version_rejected_logs_handled_with_a_null_state()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new PageVersionRejected("netflix", 3));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "pageVersionRejectedHandled"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "pageVersionRejectedHandled");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("netflix", entry.Data!["appId"]);
        Assert.Equal(3, entry.Data["v"]);
        Assert.True(entry.Data.ContainsKey("state"));
        Assert.Null(entry.Data["state"]);
        Assert.Single(published);
    }

    // Tytuł i identyfikatory zostają we wpisie hosta; `state` to stan odtwarzacza, bo fakt nie zmienia stanu aplikacji.
    [Theory]
    [InlineData("netflix", PagePlaybackState.Paused, "paused")]
    [InlineData("nie-ma-takiej", PagePlaybackState.Playing, "playing")]
    public void Page_playback_logs_handled_with_the_player_state_and_without_a_snapshot(string appId, PagePlaybackState state, string expected)
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new PagePlaybackReported(appId, new PagePlayback(state, 1, 0, "Tytuł", PagePlaybackKind.Episode, "11", "22", 1, 2, false)));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "pagePlaybackHandled"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "pagePlaybackHandled");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal(appId, entry.Data!["appId"]);
        Assert.Equal(expected, entry.Data["state"]);
        Assert.Equal(2, entry.Data.Count);
        Assert.Single(published);
        AssertNoTitleInLog(log);
    }

    // Snapshot z tytułem idzie do Shell, a log pętli nie ma ani tytułu, ani `appStateChanged`, bo fakt nie zmienia stanu.
    [Fact]
    public void Page_playback_publishes_the_title_and_keeps_it_out_of_the_log()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);
        var changes = log.Entries.Count(entry => entry.Msg == "appStateChanged");
        var publishedBefore = published.Count;

        loop.Post(new PagePlaybackReported("netflix", new PagePlayback(PagePlaybackState.Playing, 1, 0, "Tytuł", PagePlaybackKind.Episode, "11", "22", 1, 2, false)));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "pagePlaybackHandled"));
        WaitFor(() => published.Count > publishedBefore);

        Assert.Equal("Tytuł", published.Last().Apps.Single(app => app.AppId == "netflix").ContentTitle);
        Assert.Equal(changes, log.Entries.Count(entry => entry.Msg == "appStateChanged"));
        AssertNoTitleInLog(log);
    }

    private static void AssertNoTitleInLog(RecordingLog log)
    {
        foreach (var entry in log.Entries)
        {
            Assert.DoesNotContain("Tytuł", JsonSerializer.Serialize(entry.Data, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), StringComparison.Ordinal);
        }
    }

    // Tylko `appId`, `active` i `ignored`: treść pola nie dochodzi do Orchestratora.
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public void Page_text_focus_logs_handled_without_a_snapshot(bool foreground, bool active, bool ignored)
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        if (foreground)
        {
            loop.Post(new LaunchApp("netflix"));
            loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
            WaitFor(() => published.Count >= 3);
        }

        var publishedBefore = published.Count;
        loop.Post(new PageTextFocusReported("netflix", active));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "pageTextFocusHandled"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "pageTextFocusHandled");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal("netflix", entry.Data!["appId"]);
        Assert.Equal(active, entry.Data["active"]);
        Assert.Equal(ignored, entry.Data["ignored"]);
        Assert.Equal(3, entry.Data.Count);
        Assert.Equal(publishedBefore, published.Count);
    }

    // ── Story 6.7: appStateChanged ────────────────────────────────────────────

    [Fact]
    public void Restart_from_failed_logs_each_state_change_in_order_with_its_cause()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out var dispatched, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        loop.Post(new PageVersionRejected("netflix", 2));
        loop.Post(new RestartApp("netflix"));
        WaitFor(() => dispatched.OfType<SendPagePrepareClose>().Any());
        loop.Post(new PageCloseReady("netflix", dispatched.OfType<SendPagePrepareClose>().Single().CmdId));
        WaitFor(() => dispatched.OfType<StopApp>().Any());
        loop.Post(new CommandCompleted(dispatched.OfType<StopApp>().Single().CmdId));
        WaitFor(() => dispatched.OfType<StartApp>().Count() == 2);
        loop.Post(new AppWindowAttached("netflix", 0x1A2C, 4322, Adopted: false));
        WaitFor(() => log.Entries.Count(entry => entry.Msg == "appStateChanged") == 6);

        var entries = log.Entries.Where(entry => entry.Msg == "appStateChanged").ToArray();
        // Entering Failed is a warning whatever the cause, every other transition is info (AD-14, "Wejście w Failed", DW-175).
        Assert.All(entries, entry =>
        {
            Assert.Equal((AppLifecycleState)entry.Data!["to"]! == AppLifecycleState.Failed ? LogLevel.Warn : LogLevel.Info, entry.Level);
            Assert.Equal("orchestrator", entry.Src);
            Assert.Equal("netflix", entry.Data["appId"]);
        });
        Assert.Equal(
            [
                (AppLifecycleState.NotRunning, AppLifecycleState.Starting, "LaunchApp"),
                (AppLifecycleState.Starting, AppLifecycleState.Foreground, "AppWindowAttached"),
                (AppLifecycleState.Foreground, AppLifecycleState.Failed, "PageVersionRejected"),
                (AppLifecycleState.Failed, AppLifecycleState.Stopping, "RestartApp"),
                (AppLifecycleState.Stopping, AppLifecycleState.Starting, "CommandCompleted"),
                (AppLifecycleState.Starting, AppLifecycleState.Foreground, "AppWindowAttached"),
            ],
            entries.Select(entry => (
                (AppLifecycleState)entry.Data!["from"]!,
                (AppLifecycleState)entry.Data["to"]!,
                (string)entry.Data["cause"]!)));

        // Kafelek bez zmian (plex) nie daje żadnego wpisu, choć jest w każdym snapshocie.
        Assert.DoesNotContain(log.Entries, entry => entry.Msg == "appStateChanged" && Equals(entry.Data!["appId"], "plex"));
    }

    /// <summary>
    /// DW-175 (AD-14, "Wejście w <c>Failed</c>"): a sudden death of the app process in a live state is one warning, <c>appStateChanged</c> to
    /// <c>failed</c> with <c>cause: ProcessExited</c>, whether the app was starting, in the foreground or adopted into the background.
    /// </summary>
    [Theory]
    [InlineData(AppLifecycleState.Starting)]
    [InlineData(AppLifecycleState.Foreground)]
    [InlineData(AppLifecycleState.Background)]
    public void A_process_that_dies_in_a_live_state_logs_exactly_one_warning_entering_failed(AppLifecycleState before)
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        if (before == AppLifecycleState.Background)
        {
            loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        }
        else
        {
            loop.Post(new LaunchApp("netflix"));
            if (before == AppLifecycleState.Foreground)
            {
                loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
            }
        }

        WaitFor(() => published.LastOrDefault()?.Apps.Single(app => app.AppId == "netflix").State == before);

        loop.Post(new ProcessExited("netflix"));
        WaitFor(() => published.LastOrDefault()?.Apps.Single(app => app.AppId == "netflix").State == AppLifecycleState.Failed);

        var warnings = log.Entries.Where(entry => entry.Level >= LogLevel.Warn).ToArray();
        var warning = Assert.Single(warnings);
        Assert.Equal("appStateChanged", warning.Msg);
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal("netflix", warning.Data!["appId"]);
        Assert.Equal(before, warning.Data["from"]);
        Assert.Equal(AppLifecycleState.Failed, warning.Data["to"]);
        Assert.Equal("ProcessExited", warning.Data["cause"]);
    }

    /// <summary>The other side of DW-175: a transition that does not enter <c>Failed</c> stays an info entry, including the one that leaves it.</summary>
    [Fact]
    public void Transitions_that_do_not_enter_failed_stay_info()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out var dispatched, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        loop.Post(new ProcessExited("netflix"));
        WaitFor(() => published.LastOrDefault()?.Apps.Single(app => app.AppId == "netflix").State == AppLifecycleState.Failed);
        loop.Post(new CloseApp("netflix"));
        WaitFor(() => log.Entries.Count(entry => entry.Msg == "appStateChanged") == 4);

        var entries = log.Entries.Where(entry => entry.Msg == "appStateChanged").ToArray();
        Assert.Equal(
            [LogLevel.Info, LogLevel.Info, LogLevel.Warn, LogLevel.Info],
            entries.Select(entry => entry.Level));
        Assert.Equal(AppLifecycleState.Failed, entries[3].Data!["from"]);
    }

    [Fact]
    public void State_change_is_logged_before_the_commands_of_its_step_are_dispatched()
    {
        var order = new ConcurrentQueue<string>();
        var log = new OrderLog(order);
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    order.Enqueue("dispatch:" + command.GetType().Name);
                }
            },
            _ => order.Enqueue("publish"),
            _ => { },
            log);
        loop.Start();
        WaitFor(() => order.Contains("publish"));

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => order.Contains("dispatch:StartApp"));

        var steps = order.ToList();
        var changed = steps.IndexOf("log:appStateChanged");
        Assert.True(changed >= 0);
        Assert.True(changed < steps.IndexOf("dispatch:StartApp"));
        Assert.Single(steps, step => step == "log:appStateChanged");
    }

    [Fact]
    public void Cold_start_and_a_snapshot_without_a_state_change_log_no_state_change()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        // SystemResumed publikuje snapshot z nowym `seq`, ale stany kafelków się nie zmieniają.
        loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        WaitFor(() => published.Count >= 2);
        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "appStateChanged"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "appStateChanged");
        Assert.Equal(AppLifecycleState.NotRunning, entry.Data!["from"]);
        Assert.Equal(AppLifecycleState.Starting, entry.Data["to"]);
        Assert.Equal("LaunchApp", entry.Data["cause"]);
    }

    [Fact]
    public void Ignored_intent_and_a_step_without_a_snapshot_log_no_state_change()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new RestartApp("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "intentIgnored"));
        loop.Post(new CdpLost("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "cdpLostHandled"));

        // Znacznik końca: kolejny krok ze zmianą stanu daje dokładnie jeden wpis, więc wcześniejsze kroki nie dały żadnego.
        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "appStateChanged"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "appStateChanged");
        Assert.Equal("LaunchApp", entry.Data!["cause"]);
        WaitFor(() => published.Count >= 2);
        Assert.Equal(2, published.Count);
    }

    [Fact]
    public void Foreground_changed_is_logged_without_changing_state()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new ForegroundChanged(1234, 8));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "foregroundChanged"));

        // Pętla loguje przed dispatch/publish, więc sam wpis nie dowodzi braku snapshotu: SystemResumed
        // publikuje kolejny snapshot z nowym `seq`, a gdyby `ForegroundChanged` też publikował, kolejka
        // miałaby o jeden wpis więcej (albo snapshot bez nowego `seq`).
        loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        WaitFor(() => published.Any(snapshot => snapshot.FocusRequest?.Seq == 2));

        var snapshots = published.ToArray();
        Assert.Collection(
            snapshots,
            snapshot =>
            {
                Assert.Equal(1, snapshot.Rev);
                Assert.Equal(1, snapshot.FocusRequest!.Seq);
            },
            snapshot =>
            {
                Assert.Equal(2, snapshot.Rev);
                Assert.Equal(2, snapshot.FocusRequest!.Seq);
            });
        var entry = Assert.Single(log.Entries, entry => entry.Msg == "foregroundChanged");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("orchestrator", entry.Src);
        Assert.Equal(1234L, entry.Data!["hwnd"]);
        Assert.Equal(8, entry.Data["pid"]);
        Assert.Equal("foreign", entry.Data["owner"]);
        Assert.Null(entry.Data["appId"]);
    }

    [Fact]
    public void Foreground_changed_log_names_shell_and_app_owners()
    {
        var log = new RecordingLog();
        var lookup = new FixedForegroundLookup(shell: 0x500);
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), lookup),
            _ => { },
            _ => { },
            _ => { },
            log);
        loop.Start();
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        loop.Post(new ForegroundChanged(0x500, 10));
        loop.Post(new ForegroundChanged(0x1A2B, 4321));
        WaitFor(() => log.Entries.Count(entry => entry.Msg == "foregroundChanged") == 2);

        var entries = log.Entries.Where(entry => entry.Msg == "foregroundChanged").ToArray();
        Assert.Equal("shell", entries[0].Data!["owner"]);
        Assert.Null(entries[0].Data!["appId"]);
        Assert.Equal("app", entries[1].Data!["owner"]);
        Assert.Equal("netflix", entries[1].Data!["appId"]);
    }

    [Fact]
    public void Settled_foreground_logs_switch_and_failed_transition()
    {
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), new FixedForegroundLookup(shell: 0x500)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => dispatched.OfType<ActivateWindow>().Any());
        loop.Post(new CommandCompleted(dispatched.OfType<ActivateWindow>().Single().CmdId));

        loop.Post(new ForegroundChanged(0x500, 10));
        WaitFor(() => dispatched.OfType<ScheduleTimer>().Any(timer => timer.Owner == "foreground"));
        loop.Post(new TimerElapsed(dispatched.OfType<ScheduleTimer>().Single(timer => timer.Owner == "foreground").TimerId));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "foregroundSwitch"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "foregroundSwitch");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("shell", entry.Data!["owner"]);
        Assert.Null(entry.Data["appId"]);
        Assert.IsType<long>(entry.Data["transitionId"]);

        // Netflix zszedł do tła, a Minimize z przełączenia jeszcze trwa: powrót na wierzch i porażka komendy.
        AnswerPause(loop, dispatched);
        WaitFor(() => dispatched.OfType<MinimizeWindow>().Any());
        loop.Post(new ForegroundChanged(0x1A2B, 4321));
        WaitFor(() => log.Entries.Count(entry => entry.Msg == "foregroundChanged") == 2);
        var minimize = dispatched.OfType<MinimizeWindow>().Last();
        loop.Post(new CommandFailed(minimize.CmdId, ErrorCode.Unexpected));
        WaitFor(() => log.Entries.Any(item => item.Msg == "foregroundTransitionFailed"));

        var failed = Assert.Single(log.Entries, item => item.Msg == "foregroundTransitionFailed");
        Assert.Equal(LogLevel.Warn, failed.Level);
        Assert.Equal("app", failed.Data!["owner"]);
        Assert.Equal("netflix", failed.Data["appId"]);
    }

    /// <summary>
    /// Ticket 14.13: after a wake in <c>shell</c> mode a foreign window can cover the shell. The wake sends one <see cref="ShowShell"/>;
    /// the foreign window that appears later changes no state and gets no <c>foregroundSwitch</c>; Home from the remote
    /// sends <see cref="ShowShell"/> again, and the log shows the shell on top again. The whole sequence in one loop.
    /// </summary>
    [Fact]
    public void Wake_in_shell_mode_shows_the_shell_and_home_over_a_foreign_window_shows_it_again()
    {
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        var routing = new InputRoutingState();
        var published = new ConcurrentQueue<ShellSnapshot>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), new FixedForegroundLookup(shell: 0x500)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            published.Enqueue,
            _ => { },
            log);
        loop.Start();
        WaitFor(() => dispatched.OfType<ProbeExisting>().Count() == 2);
        var routingBeforeWake = dispatched.OfType<SetInputRouting>().Count();

        // No app runs: the wake sends exactly one ShowShell, with no routing and no window command for an app.
        loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        WaitFor(() => dispatched.OfType<ShowShell>().Any());
        var wakeShow = dispatched.OfType<ShowShell>().Single();
        loop.Post(new CommandCompleted(wakeShow.CmdId));

        // A foreign window (Edge "New tab") comes on top: the owner is foreign and no switch is decided.
        loop.Post(new ForegroundChanged(0x900, 15620));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "foregroundChanged" && Equals(entry.Data!["owner"], "foreign")));
        WaitFor(() => dispatched.OfType<ScheduleTimer>().Any(timer => timer.Owner == "foreground"));
        loop.Post(new TimerElapsed(dispatched.OfType<ScheduleTimer>().Single(timer => timer.Owner == "foreground").TimerId));

        // The queue is FIFO: a handled marker means that everything posted before it was handled.
        loop.Post(new CdpLost("nieznana"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "cdpLostHandled"));
        Assert.DoesNotContain(log.Entries, entry => entry.Msg == "foregroundSwitch");

        // Home from the remote: the action is logged and the shell comes on top again.
        var sink = new OrchestratorActionSink(log, loop.Post, routing);
        sink.Deliver(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => dispatched.OfType<ShowShell>().Count() == 2);
        var homeShow = dispatched.OfType<ShowShell>().Last();
        Assert.NotEqual(wakeShow.CmdId, homeShow.CmdId);
        loop.Post(new CommandCompleted(homeShow.CmdId));
        loop.Post(new ForegroundChanged(0x500, 10));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "foregroundChanged" && Equals(entry.Data!["owner"], "shell")));

        var action = Assert.Single(log.Entries, entry => entry.Msg == "action");
        Assert.Equal(ActionKind.Home, action.Data!["kind"]);
        Assert.Equal(routingBeforeWake, dispatched.OfType<SetInputRouting>().Count());
        Assert.All(published.Last().Apps, app => Assert.Equal(AppLifecycleState.NotRunning, app.State));
        Assert.DoesNotContain(dispatched, command => command is MinimizeWindow or ActivateWindow or RenewSession);
        Assert.DoesNotContain(log.Entries, entry => entry.Msg == "foregroundSwitch");
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);
    }

    /// <summary>Wpis <c>pauseResolved</c> poprzedza wykonanie reszty tego kroku, a jego poziom mówi, czy strona zawiodła (AD-14).</summary>
    [Theory]
    [InlineData("paused", "Info", null)]
    [InlineData("notPaused", "Warn", null)]
    [InlineData("dropped", "Warn", "noChannel")]
    [InlineData("dropped", "Info", "adoptionPending")]
    [InlineData("timeout", "Warn", null)]
    [InlineData("sessionPending", "Info", null)]
    public void Pause_resolved_is_logged_before_the_rest_of_the_leave_with_its_level(string outcome, string level, string? reason)
    {
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        var entriesAtMute = new ConcurrentQueue<string>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    if (command is MuteProcessTree)
                    {
                        foreach (var entry in log.Entries)
                        {
                            entriesAtMute.Enqueue(entry.Msg);
                        }
                    }

                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        loop.Post(outcome == "sessionPending" ? new SystemResumed("PBT_APMRESUMEAUTOMATIC") : new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => dispatched.OfType<ScheduleTimer>().Any(timer => timer.Owner == "pause"));
        var deadline = dispatched.OfType<ScheduleTimer>().Single(timer => timer.Owner == "pause").TimerId;
        var cmdId = dispatched.OfType<SendPagePause>().SingleOrDefault()?.CmdId ?? 0;

        loop.Post(outcome switch
        {
            "paused" => new PagePauseAnswered("netflix", cmdId, true, 1),
            "notPaused" => new PagePauseAnswered("netflix", cmdId, false, 1),
            "dropped" => new PagePauseDropped("netflix", cmdId, reason!),
            _ => new TimerElapsed(deadline),
        });
        WaitFor(() => dispatched.Any(command => command is MinimizeWindow));

        var resolved = Assert.Single(log.Entries, entry => entry.Msg == "pauseResolved");
        Assert.Equal(level, resolved.Level.ToString());
        Assert.Equal("netflix", resolved.Data!["appId"]);
        Assert.Equal(outcome, resolved.Data["outcome"]);
        Assert.Equal(outcome == "sessionPending" ? null : cmdId, resolved.Data["cmdId"]);
        Assert.Equal(reason, resolved.Data.GetValueOrDefault("reason"));
        Assert.Contains("pauseResolved", entriesAtMute);
    }

    [Fact]
    public void Stale_pause_answer_is_an_info_entry_without_commands()
    {
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        WaitFor(() => dispatched.OfType<ProbeExisting>().Any());
        var before = dispatched.Count;

        loop.Post(new PagePauseAnswered("netflix", 99, true, 1));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "pauseResolved"));

        var resolved = Assert.Single(log.Entries, entry => entry.Msg == "pauseResolved");
        Assert.Equal(LogLevel.Info, resolved.Level);
        Assert.Equal("staleAnswer", resolved.Data!["outcome"]);
        Assert.Equal(before, dispatched.Count);
    }

    /// <summary>
    /// Wpis <c>closeResolved</c> poprzedza <c>StopApp</c> tego kroku, a jego poziom mówi, czy strona zawiodła (AD-14).
    /// A close from <c>Failed</c> logs <c>dropped</c> as <c>info</c> (no live page session is expected there), while <c>timeout</c> stays a warning.
    /// Ticket 12.12: so does a drop with <c>reason: adoptionPending</c>, which the host gives only while the adoption waits for the page.
    /// </summary>
    [Theory]
    [InlineData("ready", "Info", null, false)]
    [InlineData("dropped", "Warn", "noSession", false)]
    [InlineData("dropped", "Warn", "noChannel", false)]
    [InlineData("dropped", "Info", "adoptionPending", false)]
    [InlineData("dropped", "Warn", "noRuntime", false)]
    [InlineData("cdpLost", "Warn", "cdpLost", false)]
    [InlineData("timeout", "Warn", null, false)]
    [InlineData("ready", "Info", null, true)]
    [InlineData("dropped", "Info", "noSession", true)]
    [InlineData("dropped", "Info", "noChannel", true)]
    [InlineData("dropped", "Info", "version", true)]
    [InlineData("cdpLost", "Info", "cdpLost", true)]
    [InlineData("timeout", "Warn", null, true)]
    public void Close_resolved_is_logged_before_the_stop_with_its_level(string how, string level, string? reason, bool fromFailed)
    {
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        var entriesAtStop = new ConcurrentQueue<string>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    if (command is StopApp)
                    {
                        foreach (var entry in log.Entries)
                        {
                            entriesAtStop.Enqueue(entry.Msg);
                        }
                    }

                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        loop.Post(fromFailed ? new CdpLost("netflix") : new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        loop.Post(new CloseApp("netflix"));
        WaitFor(() => dispatched.OfType<ScheduleTimer>().Any(timer => timer.Owner == "close"));
        var prepare = dispatched.OfType<SendPagePrepareClose>().Single();
        var cmdId = prepare.CmdId;
        Assert.Equal(fromFailed, prepare.AppFailed);
        var deadline = dispatched.OfType<ScheduleTimer>().Single(timer => timer.Owner == "close").TimerId;
        Assert.Empty(dispatched.OfType<StopApp>());

        loop.Post(how switch
        {
            "ready" => new PageCloseReady("netflix", cmdId),
            "dropped" => new PagePrepareCloseDropped("netflix", cmdId, reason!),
            "cdpLost" => new CdpLost("netflix"),
            _ => new TimerElapsed(deadline),
        });
        WaitFor(() => dispatched.OfType<StopApp>().Any());

        var resolved = Assert.Single(log.Entries, entry => entry.Msg == "closeResolved");
        Assert.Equal(level, resolved.Level.ToString());
        Assert.Equal("orchestrator", resolved.Src);
        Assert.Equal("netflix", resolved.Data!["appId"]);
        Assert.Equal(cmdId, resolved.Data["cmdId"]);
        Assert.Equal(how == "cdpLost" ? "dropped" : how, resolved.Data["outcome"]);
        Assert.Equal(reason, resolved.Data.TryGetValue("reason", out var logged) ? logged : null);
        Assert.Contains("closeResolved", entriesAtStop);
    }

    [Fact]
    public void Stale_close_answer_is_an_info_entry_without_commands()
    {
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        WaitFor(() => dispatched.OfType<ProbeExisting>().Any());
        var before = dispatched.Count;

        loop.Post(new PageCloseReady("netflix", 99));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "closeResolved"));

        var resolved = Assert.Single(log.Entries, entry => entry.Msg == "closeResolved");
        Assert.Equal(LogLevel.Info, resolved.Level);
        Assert.Equal("staleAnswer", resolved.Data!["outcome"]);
        Assert.Equal(before, dispatched.Count);
    }

    /// <summary>
    /// Dispatcher jak wykonawcy w App: timery idą do prawdziwego <see cref="TimerScheduler"/>, komendy okienne dostają
    /// wynik w kolejce, a <see cref="ReportForeground"/> odpowiada świeżym <see cref="ForegroundChanged"/> przed wynikiem.
    /// <paramref name="drop"/> wybiera komendy, których wynik ginie (złamane AD-4).
    /// </summary>
    private static Action<IReadOnlyList<Command>> AnsweringDispatch(
        TimerScheduler timers,
        ConcurrentQueue<Command> dispatched,
        Func<OrchestratorLoop?> loop,
        Func<(long Hwnd, int Pid)> onTop,
        Func<WindowCommand, bool> drop) => batch =>
    {
        foreach (var command in batch)
        {
            if (command is TimerCommand timer)
            {
                timers.Execute(timer);
            }

            if (command is WindowCommand window && !drop(window))
            {
                if (window is ReportForeground)
                {
                    var (hwnd, pid) = onTop();
                    loop()!.Post(new ForegroundChanged(hwnd, pid));
                }

                loop()!.Post(new CommandCompleted(window.CmdId));
            }

            dispatched.Enqueue(command);
        }
    };

    [Fact]
    public void Lost_show_shell_result_logs_window_result_lost_and_the_recovery_report_switches()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        OrchestratorLoop? postsTo = null;
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), time, new FixedForegroundLookup(shell: 0x500)),
            AnsweringDispatch(timers, dispatched, () => postsTo, () => (0x1A2B, 4321), window => window is ShowShell),
            _ => { },
            _ => { },
            log);
        postsTo = loop;
        loop.Start();
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        loop.Post(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => dispatched.OfType<ShowShell>().Any());
        var showShell = dispatched.OfType<ShowShell>().Single();
        AnswerPause(loop, dispatched);
        WaitFor(() => dispatched.OfType<MinimizeWindow>().Any());

        // Użytkownik wrócił Alt+Tab do Netflix: ocena czeka na wynik ShowShell, który nigdy nie przyjdzie.
        loop.Post(new ForegroundChanged(0x1A2B, 4321));
        WaitFor(() => dispatched.OfType<ScheduleTimer>().Any(timer => timer.Owner == "windowResult"));
        Assert.DoesNotContain(dispatched, command => command is ReportForeground);

        time.Advance(TimeSpan.FromSeconds(5));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "windowResultLost"));
        WaitFor(() => log.Entries.Count(entry => entry.Msg == "foregroundChanged") == 2);

        // Świeża obserwacja i wynik raportu planują po jednym ustaleniu; ocenia się to ostatnie.
        WaitFor(() => dispatched.OfType<ScheduleTimer>().Count(timer => timer.Owner == "foreground") == 3);
        time.Advance(TimeSpan.FromMilliseconds(300));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "foregroundSwitch"));

        var lost = Assert.Single(log.Entries, entry => entry.Msg == "windowResultLost");
        Assert.Equal(LogLevel.Warn, lost.Level);
        Assert.Equal([showShell.CmdId], Assert.IsAssignableFrom<IReadOnlyList<long>>(lost.Data!["cmdIds"]));
        Assert.Contains($"\"cmdIds\":[{showShell.CmdId}]", JsonLinesLog.Format(T0, lost.Level, lost.Src, lost.Msg, lost.Data, null));
        Assert.Single(dispatched.OfType<ReportForeground>());
        var switched = Assert.Single(log.Entries, entry => entry.Msg == "foregroundSwitch");
        Assert.Equal("app", switched.Data!["owner"]);
        Assert.Equal("netflix", switched.Data["appId"]);
        Assert.DoesNotContain(log.Entries, entry => entry.Msg == "orchestratorFailed");
    }

    [Fact]
    public void Normal_results_of_launch_and_home_leave_no_deadline_and_no_window_result_lost()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        OrchestratorLoop? postsTo = null;
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), time, new FixedForegroundLookup(shell: 0x500)),
            AnsweringDispatch(timers, dispatched, () => postsTo, () => (0x500, 10), _ => false),
            _ => { },
            _ => { },
            log);
        postsTo = loop;
        loop.Start();
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        loop.Post(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => dispatched.OfType<ShowShell>().Any());
        AnswerPause(loop, dispatched);
        WaitFor(() => dispatched.OfType<MinimizeWindow>().Any());

        time.Advance(TimeSpan.FromSeconds(10));

        // Kolejka jest FIFO: wpis po znaczniku znaczy, że wszystko wcześniejsze zostało obsłużone.
        loop.Post(new CdpLost("nieznana"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "cdpLostHandled"));

        Assert.DoesNotContain(log.Entries, entry => entry.Msg == "windowResultLost");
        Assert.DoesNotContain(dispatched.OfType<ScheduleTimer>(), timer => timer.Owner == "windowResult");
        Assert.DoesNotContain(dispatched, command => command is ReportForeground);
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);
    }

    private sealed class FixedForegroundLookup(long shell) : IForegroundLookup
    {
        public long ShellHwnd => shell;
    }

    [Fact]
    public void Missing_host_start_failure_returns_to_the_queue_as_failed()
    {
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();

        // Jak w composition root: port „brak hosta” odpowiada w kolejce, a pętla powstaje po routerze.
        OrchestratorLoop? postsTo = null;
        var time = new FakeTimeProvider(T0);
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new MissingHostPort(log, message => postsTo?.Post(message)),
            [AppType.Moonlight] = new MissingHostPort(log, message => postsTo?.Post(message)),
            [AppType.Native] = new MissingHostPort(log, message => postsTo?.Post(message)),
        };
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(new CoreOrchestrator(TwoApps(), time), router.Dispatch, published.Enqueue, _ => { }, log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);

        // Sondy doszły do adapterów „brak hosta”: milczą, więc oba kafelki zostają `NotRunning`,
        // a log nie ma po nich śladu (jest tylko `inputRouting` z portu wejścia).
        var startup = Assert.Single(published);
        Assert.All(startup.Apps, app => Assert.Equal(AppLifecycleState.NotRunning, app.State));
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "commandFailed"));
        WaitFor(() => published.Count >= 3);

        var startWithoutHost = Assert.Single(log.Entries, entry => entry.Msg == "startWithoutHost");
        Assert.Equal(4L, startWithoutHost.Data!["cmdId"]);
        Assert.Equal("netflix", startWithoutHost.Data["appId"]);
        var commandFailed = Assert.Single(log.Entries, entry => entry.Msg == "commandFailed");
        Assert.Equal(LogLevel.Warn, commandFailed.Level);
        Assert.Equal(4L, commandFailed.Data!["cmdId"]);
        Assert.Equal(ErrorCode.Unexpected, commandFailed.Data["errorCode"]);

        // StartApp → snapshot `Starting`, a CommandFailed z adaptera domyka przejście w `Failed`.
        var snapshots = published.ToArray();
        Assert.Equal(1, snapshots[0].Rev);
        Assert.Equal(AppLifecycleState.Starting, snapshots[1].Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(3, snapshots[2].Rev);
        Assert.Equal(AppLifecycleState.Failed, snapshots[2].Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(snapshots[1].FocusRequest, snapshots[2].FocusRequest);
    }

    [Fact]
    public void Missing_host_tiles_end_in_unavailable_without_a_warning()
    {
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var config = OrchestratorTestSupport.WebMoonlightAndNative();

        // As in the composition root: the Orchestrator gets the set of types that have a host from the same selection as the host map.
        OrchestratorLoop? postsTo = null;
        var time = new FakeTimeProvider(T0);
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new MissingHostPort(log, message => postsTo?.Post(message)),
            [AppType.Moonlight] = new MissingHostPort(log, message => postsTo?.Post(message)),
            [AppType.Native] = new MissingHostPort(log, message => postsTo?.Post(message)),
        };
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(config, time, hostedTypes: new HashSet<AppType> { AppType.Web, AppType.Native }),
            router.Dispatch,
            published.Enqueue,
            _ => { },
            log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);

        const string appId = "moonlight-pc";
        loop.Post(new LaunchApp(appId));
        WaitFor(() => published.Last().Apps.Single(app => app.AppId == appId).State == AppLifecycleState.Unavailable);
        loop.Post(new RestartApp(appId));
        loop.Post(new LaunchApp(appId));
        loop.Post(new CloseApp(appId));
        WaitFor(() => published.Last().Apps.Single(app => app.AppId == appId).State == AppLifecycleState.NotRunning);

        // One attempt on the one tile without a host (native has one since 10.1): one snapshot into unavailable and one back; the restart and the second launch in unavailable publish nothing.
        var snapshots = published.ToArray();
        Assert.Equal(3, snapshots.Length);
        Assert.DoesNotContain(snapshots.SelectMany(snapshot => snapshot.Apps), app => app.State is AppLifecycleState.Starting or AppLifecycleState.Stopping or AppLifecycleState.Failed);

        var changes = log.Entries.Where(entry => entry.Msg == "appStateChanged").ToArray();
        Assert.Equal(2, changes.Length);
        Assert.All(changes, entry => Assert.Equal(LogLevel.Info, entry.Level));
        Assert.Collection(
            changes,
            entry => AssertChange(entry, "moonlight-pc", AppLifecycleState.NotRunning, AppLifecycleState.Unavailable, "LaunchApp"),
            entry => AssertChange(entry, "moonlight-pc", AppLifecycleState.Unavailable, AppLifecycleState.NotRunning, "CloseApp"));
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);
        Assert.DoesNotContain(log.Entries, entry => entry.Msg is "startWithoutHost" or "stopWithoutHost" or "commandFailed" or "intentIgnored");
    }

    private static void AssertChange(LogEntry entry, string appId, AppLifecycleState from, AppLifecycleState to, string cause)
    {
        Assert.Equal(appId, entry.Data!["appId"]);
        Assert.Equal(from, entry.Data["from"]);
        Assert.Equal(to, entry.Data["to"]);
        Assert.Equal(cause, entry.Data["cause"]);
    }

    [Fact]
    public void Start_timeout_without_host_response_publishes_failed_snapshot()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new SilentHost(),
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(new CoreOrchestrator(TwoApps(), time), router.Dispatch, published.Enqueue, _ => { }, log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);

        // Host przyjmuje StartApp bez odpowiedzi: tylko zegar może wyprowadzić aplikację ze stanu Starting.
        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => published.Count >= 2);
        Assert.Equal(
            AppLifecycleState.Starting,
            published.ElementAt(1).Apps.Single(app => app.AppId == "netflix").State);

        time.Advance(TimeSpan.FromSeconds(30));
        WaitFor(() => published.Count >= 3);

        var snapshots = published.ToArray();
        Assert.Equal(3, snapshots[2].Rev);
        Assert.Equal(AppLifecycleState.Failed, snapshots[2].Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(snapshots[1].FocusRequest, snapshots[2].FocusRequest);
    }

    [Fact]
    public void Stop_timeout_without_host_response_publishes_failed_snapshot_without_new_focus()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new SilentHost(),
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(new CoreOrchestrator(TwoApps(), time), router.Dispatch, published.Enqueue, _ => { }, log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => published.Count >= 2);
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);
        loop.Post(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => published.Count >= 4);
        loop.Post(new CloseApp("netflix"));
        WaitFor(() => published.Count >= 5);
        Assert.Equal(
            AppLifecycleState.Stopping,
            published.ElementAt(4).Apps.Single(app => app.AppId == "netflix").State);

        // Host przyjmuje StopApp bez odpowiedzi: tylko zegar może wyprowadzić aplikację ze stanu Stopping.
        time.Advance(TimeSpan.FromSeconds(45));
        WaitFor(() => published.Count >= 6);

        var snapshots = published.ToArray();
        Assert.Equal(6, snapshots[5].Rev);
        Assert.Equal(AppLifecycleState.Failed, snapshots[5].Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(snapshots[4].FocusRequest, snapshots[5].FocusRequest);
    }

    /// <summary>
    /// Home w trakcie <c>Starting</c> dochodzi do wykonawców jako <c>ShowShell</c>, a spóźnione
    /// <c>AppWindowAttached</c> jako kompensujące <c>MinimizeWindow</c> z anulowaniem terminu startu:
    /// snapshot pokazuje <c>Background</c>, a minięty deadline nie wprowadza <c>Failed</c>.
    /// </summary>
    [Fact]
    public void Home_while_starting_minimizes_late_window_and_cancels_start_timeout()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var dispatched = new ConcurrentQueue<Command>();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new SilentHost(),
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), time),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }

                router.Dispatch(batch);
            },
            published.Enqueue,
            _ => { },
            log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => published.Count >= 2);
        loop.Post(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => published.Count >= 3);
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 4);

        var snapshots = published.ToArray();
        Assert.Equal(AppLifecycleState.Starting, snapshots[2].Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(snapshots[2].FocusRequest, snapshots[3].FocusRequest);
        Assert.Contains(dispatched, command => command is MinimizeWindow minimize && minimize.Hwnd == 0x1A2B);
        Assert.Contains(dispatched, command => command is CancelTimer);
        Assert.DoesNotContain(dispatched, command => command is ActivateWindow);

        // Anulowany timeout nie odpala: po 30 s wybudzenie publikuje kolejny snapshot bez `Failed` pomiędzy.
        time.Advance(TimeSpan.FromSeconds(30));
        loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        WaitFor(() => published.Count >= 5);

        var afterDeadline = published.ToArray();
        Assert.Equal(5, afterDeadline.Length);
        Assert.Equal(AppLifecycleState.Background, afterDeadline[4].Apps.Single(app => app.AppId == "netflix").State);
    }

    /// <summary>Ticket 2.6 (AD-26): the list that the port read reaches the Shell through the loop.</summary>
    [Fact]
    public void The_program_list_of_a_step_is_published()
    {
        var published = new ConcurrentQueue<ShellPrograms>();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            new NullLog(),
            publishPrograms: published.Enqueue);
        loop.Start();

        loop.Post(new RequestPrograms());
        WaitFor(() => dispatched.OfType<ReadPrograms>().Any());
        loop.Post(new ProgramsRead(dispatched.OfType<ReadPrograms>().Single().CmdId) { Programs = [new ProgramEntry("k", "Kodi", @"C:\Kodi\kodi.exe", [], null)] });
        WaitFor(() => !published.IsEmpty);

        Assert.Equal("k", Assert.Single(Assert.Single(published).Programs).ProgramKey);
    }

    /// <summary>
    /// Ticket 1.7 (AD-26, AD-27): the messages of a text field go after the snapshot, the settings and the answers of their step, and the log names
    /// the field, the length and the outcome, never the value (E01-REQ-12).
    /// </summary>
    [Fact]
    public void A_text_field_step_publishes_its_messages_after_the_values_and_logs_no_value()
    {
        const string marker = "Zosia-42";
        var log = new RecordingLog();
        var order = new ConcurrentQueue<string>();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            _ => order.Enqueue("snapshot"),
            _ => { },
            log,
            publishSettings: _ => order.Enqueue("settings"),
            publishSettingResult: _ => order.Enqueue("settingResult"),
            publishText: message => order.Enqueue(message.GetType().Name));
        loop.Start();
        loop.Post(new OpenTextField(OskTextField.UserName));
        WaitFor(() => order.Contains(nameof(TextOpen)));
        var show = dispatched.OfType<ShowOsk>().Single();

        loop.Post(new OskCloseRequested(show.ShowId, OskCloseKey.Done));
        loop.Post(new CommitText(show.ShowId, "s1", OskTextField.UserName, marker));
        WaitFor(() => dispatched.OfType<ApplyPreferenceChange>().Any());
        var write = dispatched.OfType<ApplyPreferenceChange>().Single();

        loop.Post(new PreferencesChanged(write.CmdId, TwoApps().Preferences with { UserName = marker }));
        WaitFor(() => order.Contains(nameof(TextClose)));

        var sent = order.ToArray();
        var values = Array.LastIndexOf(sent, "settings");
        Assert.Equal("snapshot", sent[values - 1]);
        Assert.Equal([nameof(TextResult), nameof(TextClose)], sent[(values + 1)..]);
        var committed = Assert.Single(log.Entries, entry => entry.Msg == "textCommitted");
        Assert.Equal((LogLevel.Info, "userName", marker.Length), (committed.Level, (string)committed.Data!["field"]!, (int)committed.Data["length"]!));
        var answered = Assert.Single(log.Entries, entry => entry.Msg == "textResult");
        Assert.Equal((show.ShowId, true), ((long)answered.Data!["showId"]!, (bool)answered.Data["ok"]!));
        var opened = Assert.Single(log.Entries, entry => entry.Msg == "oskOpened");
        Assert.Equal(("shell", "userName"), ((string)opened.Data!["targetKind"]!, (string)opened.Data["textField"]!));
        Assert.All(log.Entries, entry => Assert.DoesNotContain(marker, JsonSerializer.Serialize(entry.Data)));
    }

    /// <summary>Ticket 3.6 (AD-30): <c>gameResult</c> goes after the <c>moonlight</c> of its step, and the log has ids and codes only.</summary>
    [Fact]
    public void The_answer_to_a_game_goes_after_the_computers_and_is_logged_with_ids()
    {
        const string host = "host-00000000-0000-4000-8000-000000000001";
        var log = new RecordingLog();
        var order = new ConcurrentQueue<string>();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), moonlightCatalog: true),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log,
            publishMoonlight: _ => order.Enqueue("moonlight"),
            publishGameResult: _ => order.Enqueue("gameResult"));
        loop.Start();
        WaitFor(() => dispatched.OfType<ReadMoonlightStore>().Any());
        loop.Post(new MoonlightStoreRead(
            dispatched.OfType<ReadMoonlightStore>().First().CmdId,
            MoonlightStoreStatus.Ok,
            null,
            [new MoonlightComputer(host, "TEST-PC-1", true, [new MoonlightGame(1, "TEST-GAME-1")])]));
        loop.Post(new LaunchGame("g1", host, 1));
        WaitFor(() => dispatched.OfType<AskMoonlightComputers>().Any(ask => ask.BeforeStart));
        var ask = dispatched.OfType<AskMoonlightComputers>().Single(ask => ask.BeforeStart);

        loop.Post(new MoonlightComputerRead(ask.CmdId, host, true, RunningGame.Of(9)));
        WaitFor(() => order.Contains("gameResult"));

        var sent = order.ToArray();
        Assert.Equal("moonlight", sent[Array.IndexOf(sent, "gameResult") - 1]);
        var answered = Assert.Single(log.Entries, entry => entry.Msg == "gameResult");
        Assert.Equal(("g1", false, (int?)9), ((string)answered.Data!["requestId"]!, (bool)answered.Data["ok"]!, (int?)answered.Data["conflictGameId"]));

        // The session: its window shows, the window goes, and the computer does not answer. The end is lost, which is a warning.
        loop.Post(new LaunchGame("g2", host, 1));
        WaitFor(() => dispatched.OfType<AskMoonlightComputers>().Count(ask => ask.BeforeStart) == 2);
        loop.Post(new MoonlightComputerRead(dispatched.OfType<AskMoonlightComputers>().Last(ask => ask.BeforeStart).CmdId, host, true, RunningGame.None));
        WaitFor(() => dispatched.OfType<StartApp>().Any());
        var session = dispatched.OfType<StartApp>().Last().AppId;
        loop.Post(new AppWindowAttached(session, 0x500, 5000, Adopted: false));
        loop.Post(new StreamWindowLost(session));
        WaitFor(() => dispatched.OfType<AskMoonlightComputers>().Last() is { BeforeStart: false } last && last.CmdId > ask.CmdId && log.Entries.Count(entry => entry.Msg == "moonlightSession") >= 2);
        loop.Post(new MoonlightComputerRead(dispatched.OfType<AskMoonlightComputers>().Last().CmdId, host, false, RunningGame.Unknown));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "moonlightSession" && entry.Level == LogLevel.Warn));

        var entries = log.Entries.Where(entry => entry.Msg == "moonlightSession").ToArray();
        Assert.All(entries[..^1], entry => Assert.Equal(LogLevel.Info, entry.Level));
        Assert.Equal((host, (int?)1, "lost"), ((string)entries[^1].Data!["hostId"]!, (int?)entries[^1].Data!["gameId"], (string)entries[^1].Data!["outcome"]!));
        Assert.All(log.Entries, entry => Assert.DoesNotContain("TEST-", JsonSerializer.Serialize(entry.Data)));
    }

    // Ticket 3.7: the log of an end has ids, the exit code, the state and the result, with no title and no name of a computer.
    [Fact]
    public void The_end_of_a_game_is_in_the_log_with_ids_only()
    {
        const string host = "host-00000000-0000-4000-8000-000000000001";
        var log = new RecordingLog();
        var dispatched = new ConcurrentQueue<Command>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), moonlightCatalog: true),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }
            },
            _ => { },
            _ => { },
            log);
        loop.Start();
        WaitFor(() => dispatched.OfType<ReadMoonlightStore>().Any());
        loop.Post(new MoonlightStoreRead(
            dispatched.OfType<ReadMoonlightStore>().First().CmdId,
            MoonlightStoreStatus.Ok,
            null,
            [new MoonlightComputer(host, "TEST-PC-1", true, [new MoonlightGame(1, "TEST-GAME-1")])]));

        loop.Post(new EndGame("e1", host, 1));
        WaitFor(() => dispatched.OfType<QuitGame>().Any());
        loop.Post(new GameQuitEnded(dispatched.OfType<QuitGame>().Single().CmdId, 1));
        WaitFor(() => dispatched.OfType<AskMoonlightComputers>().Any());
        loop.Post(new MoonlightComputerRead(dispatched.OfType<AskMoonlightComputers>().Last().CmdId, host, true, RunningGame.None));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "moonlightGameEnd"));

        var ended = Assert.Single(log.Entries, entry => entry.Msg == "moonlightGameEnd");
        Assert.Equal((host, (int?)1, (int?)1, "none", true), ((string)ended.Data!["hostId"]!, (int?)ended.Data["gameId"], (int?)ended.Data["exitCode"], (string)ended.Data["state"]!, (bool)ended.Data["ok"]!));
        var answered = Assert.Single(log.Entries, entry => entry.Msg == "gameResult");
        Assert.Equal("end", (string)answered.Data!["action"]!);
        Assert.All(log.Entries, entry => Assert.DoesNotContain("TEST-", JsonSerializer.Serialize(entry.Data)));
    }

    /// <summary>
    /// Ticket 8.3: the loop logs the keyboard decisions (<c>oskOpened</c>, <c>oskClosed</c>, <c>oskIgnored</c>) and the log-only port logs every command,
    /// both without any text.
    /// </summary>
    [Fact]
    public void Osk_decisions_and_commands_reach_the_log_without_text()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new SilentHost(),
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(new CoreOrchestrator(TwoApps(), time), router.Dispatch, published.Enqueue, _ => { }, log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);

        loop.Post(new Action(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Remote, 1));
        loop.Post(new PageTextFocusReported("netflix", true));
        loop.Post(new Action(ActionKind.Down, ActionPhase.Press, ActionSource.Remote, 2));
        loop.Post(new OskCloseRequested(9, OskCloseKey.Done));
        loop.Post(new OskCloseRequested(1, OskCloseKey.Back));
        WaitFor(() => log.Entries.Count(entry => entry.Msg == "oskCommand") >= 5);

        // The start gives the keyboard its language before any show (AD-25).
        Assert.Equal("SetLanguage", log.Entries.First(entry => entry.Msg == "oskCommand").Data!["type"]);

        // The keyboard opens without a field (ticket 8.25), the page then reports one, and the same show gets its target: `SetOskTarget`, no new show.
        string[] oskMessages = ["oskIgnored", "oskOpened", "oskFieldGained", "oskCommand", "oskClosed"];
        var osk = log.Entries.Where(entry => oskMessages.Contains(entry.Msg) && !(entry.Data!.TryGetValue("type", out var type) && Equals(type, "SetLanguage"))).ToArray();
        Assert.Equal(
            ["oskOpened", "oskCommand", "oskFieldGained", "oskCommand", "oskCommand", "oskIgnored", "oskClosed", "oskCommand"],
            osk.Select(entry => entry.Msg));
        Assert.Equal(1L, osk[0].Data!["showId"]);
        Assert.Equal("netflix", osk[0].Data!["appId"]);
        Assert.Equal(OskReasons.Keyboard, osk[0].Data!["reason"]);
        Assert.Equal(false, osk[0].Data!["field"]);
        Assert.Equal("ShowOsk", osk[1].Data!["type"]);
        Assert.Equal(OskTargetKind.None, osk[1].Data!["targetKind"]);
        Assert.Equal(1L, osk[2].Data!["showId"]);
        Assert.Equal("netflix", osk[2].Data!["appId"]);
        Assert.False(osk[2].Data!.ContainsKey("field"));
        Assert.Equal("SetOskTarget", osk[3].Data!["type"]);
        Assert.Equal("SendOskAction", osk[4].Data!["type"]);
        Assert.Equal(OskReasons.StaleShowId, osk[5].Data!["reason"]);
        Assert.Equal(9L, osk[5].Data!["showId"]);
        Assert.Equal(OskReasons.Back, osk[6].Data!["reason"]);
        Assert.Equal("HideOsk", osk[7].Data!["type"]);
        Assert.All(osk, entry => Assert.Equal(LogLevel.Info, entry.Level));
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn && entry.Msg.StartsWith("osk", StringComparison.Ordinal));
    }

    /// <summary>
    /// Ticket 8.21 (DW-285): the <c>oskClosed</c> entry names what closed the keyboard in <c>action</c> (<c>back</c>, <c>home</c>, <c>keyboard</c>,
    /// <c>done</c>), so a close with <c>reason=exit</c> tells Home apart from the app leaving. A close that no Action caused (<c>textFocusLost</c>, the
    /// process exiting) has no <c>action</c>. A Back leaves Netflix in <c>Foreground</c>: no <c>ShowShell</c> and no <c>appStateChanged</c> follows it.
    /// </summary>
    [Fact]
    public void Osk_closed_entries_name_the_closing_action_and_a_back_does_not_show_the_shell()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var routing = new InputRoutingState();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new SilentHost(),
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(routing, log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(new CoreOrchestrator(TwoApps(), time), router.Dispatch, published.Enqueue, _ => { }, log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);
        LaunchNetflix();

        // Opens the keyboard by the page's text field and returns the show it got.
        long OpenKeyboard()
        {
            var opened = log.Entries.Count(entry => entry.Msg == "oskOpened");
            loop.Post(new PageTextFocusReported("netflix", false));
            loop.Post(new PageTextFocusReported("netflix", true));
            WaitFor(() => log.Entries.Count(entry => entry.Msg == "oskOpened") > opened && routing.Current.Mode == InputMode.Osk);
            return (long)log.Entries.Last(entry => entry.Msg == "oskOpened").Data!["showId"]!;
        }

        // Runs `close`, waits for the one new oskClosed and for the routing that ends its step, and returns the entry's fields.
        IReadOnlyDictionary<string, object?> CloseWith(Func<long, IOrchestratorMessage> close, InputMode modeAfter)
        {
            var closed = log.Entries.Count(entry => entry.Msg == "oskClosed");
            loop.Post(close(OpenKeyboard()));
            WaitFor(() => log.Entries.Count(entry => entry.Msg == "oskClosed") > closed && routing.Current.Mode == modeAfter);
            return log.Entries.Last(entry => entry.Msg == "oskClosed").Data!;
        }

        void LaunchNetflix()
        {
            loop.Post(new LaunchApp("netflix"));
            loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
            WaitFor(() => published.LastOrDefault()?.Apps.Single(app => app.AppId == "netflix").State == AppLifecycleState.Foreground);
        }

        var shellsBefore = log.Entries.Count(entry => entry.Msg == "windowCommand" && Equals(entry.Data?["type"], nameof(ShowShell)));
        var statesBefore = log.Entries.Count(entry => entry.Msg == "appStateChanged");
        var back = CloseWith(show => new OskCloseRequested(show, OskCloseKey.Back), InputMode.App);
        Assert.Equal(OskReasons.Back, back["reason"]);
        Assert.Equal("back", back["action"]);
        Assert.Equal(shellsBefore, log.Entries.Count(entry => entry.Msg == "windowCommand" && Equals(entry.Data?["type"], nameof(ShowShell))));
        Assert.Equal(statesBefore, log.Entries.Count(entry => entry.Msg == "appStateChanged"));

        var done = CloseWith(show => new OskCloseRequested(show, OskCloseKey.Done), InputMode.App);
        Assert.Equal(OskReasons.Done, done["reason"]);
        Assert.Equal("done", done["action"]);

        var keyboard = CloseWith(_ => new Action(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Remote, 1), InputMode.App);
        Assert.Equal(OskReasons.Keyboard, keyboard["reason"]);
        Assert.Equal("keyboard", keyboard["action"]);

        var lost = CloseWith(_ => new PageTextFocusReported("netflix", false), InputMode.App);
        Assert.Equal(OskReasons.TextFocusLost, lost["reason"]);
        Assert.False(lost.ContainsKey("action"));

        // Ticket 11.7 (DW-250): the port gave up on the window of a foreground target; a reason, no Action behind it.
        var targetLost = CloseWith(show => new OskCloseRequested(show, OskCloseKey.TargetLost), InputMode.App);
        Assert.Equal("targetLost", targetLost["reason"]);
        Assert.Equal(OskReasons.TargetLost, targetLost["reason"]);
        Assert.False(targetLost.ContainsKey("action"));

        var home = CloseWith(_ => new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 2), InputMode.Shell);
        Assert.Equal(OskReasons.Exit, home["reason"]);
        Assert.Equal("home", home["action"]);
        Assert.Contains(log.Entries, entry => entry.Msg == "windowCommand" && Equals(entry.Data?["type"], nameof(ShowShell)));

        // Back in the foreground from the shell, then the process dies under the open keyboard: the same reason, and no Action behind it.
        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => published.LastOrDefault()?.Apps.Single(app => app.AppId == "netflix").State == AppLifecycleState.Foreground);
        var exited = CloseWith(_ => new ProcessExited("netflix"), InputMode.Shell);
        Assert.Equal(OskReasons.Exit, exited["reason"]);
        Assert.False(exited.ContainsKey("action"));

        // The whole run, after every step had time to settle: only the Home and the process exit took the user to the shell, and the Home is the only foreground>background of Netflix.
        var entries = log.Entries.ToArray();
        Assert.Equal(shellsBefore + 2, entries.Count(entry => entry.Msg == "windowCommand" && Equals(entry.Data?["type"], nameof(ShowShell))));
        Assert.Equal(1, entries.Count(entry => entry.Msg == "appStateChanged" && Equals(entry.Data?["from"], AppLifecycleState.Foreground) && Equals(entry.Data?["to"], AppLifecycleState.Background)));
    }

    /// <summary>
    /// Ticket 8.13 (independent review): the real routing path silences the panel keys. The loop's <see cref="SetInputRouting"/> goes through
    /// <see cref="InputHubRoutingPort"/> into the routing copy the action sink reads, so once the keyboard is open the panel keys from the sink reach the
    /// keyboard, and no entry of any source after <c>oskOpened</c> carries a panel kind, a phase or a raw key code.
    /// </summary>
    [Fact]
    public void Once_the_keyboard_is_open_no_entry_of_any_source_carries_a_panel_key()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var routing = new InputRoutingState();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new SilentHost(),
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(routing, log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(new CoreOrchestrator(TwoApps(), time), router.Dispatch, published.Enqueue, _ => { }, log);
        postsTo = loop;
        var sink = new OrchestratorActionSink(log, loop.Post, routing);
        loop.Start();
        WaitFor(() => published.Count >= 1);
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);

        loop.Post(new PageTextFocusReported("netflix", true));
        WaitFor(() => routing.Current.Mode == InputMode.Osk);

        Action[] keys =
        [
            new(ActionKind.Down, ActionPhase.Press, ActionSource.Remote, 10),
            new(ActionKind.Right, ActionPhase.Repeat, ActionSource.Keyboard, 11),
            new(ActionKind.Ok, ActionPhase.Long, ActionSource.Gamepad, 12),
            new(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 13),
            new(ActionKind.Left, ActionPhase.Press, ActionSource.Keyboard, 14),
            new(ActionKind.Up, ActionPhase.Press, ActionSource.Gamepad, 15),
            new(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 16),
        ];
        foreach (var key in keys)
        {
            sink.Deliver(key);
        }

        WaitFor(() => log.Entries.Count(entry => entry.Msg == "oskCommand" && Equals(entry.Data?["type"], "SendOskAction")) >= keys.Length);

        var entries = log.Entries.ToArray();
        var opened = Array.FindIndex(entries, entry => entry.Msg == "oskOpened");
        Assert.True(opened >= 0, "no oskOpened");
        ActionKind[] panelKinds = [ActionKind.Up, ActionKind.Down, ActionKind.Left, ActionKind.Right, ActionKind.Ok, ActionKind.Back];
        string[] keyFields = ["phase", "key", "vk", "usage"];
        foreach (var entry in entries[(opened + 1)..])
        {
            IReadOnlyDictionary<string, object?> data = entry.Data ?? new Dictionary<string, object?>();
            Assert.False(
                data.TryGetValue("kind", out var kind) && (kind is ActionKind actionKind ? panelKinds.Contains(actionKind) : panelKinds.Any(panel => string.Equals(panel.ToString(), kind?.ToString(), StringComparison.OrdinalIgnoreCase))),
                $"{entry.Src}/{entry.Msg} carries the panel kind {kind}");
            Assert.All(keyFields, field => Assert.False(data.ContainsKey(field), $"{entry.Src}/{entry.Msg} carries {field}"));
        }
    }

    /// <summary>
    /// Sondy po starcie znajdują żywe okna: oba kafelki lądują w <c>Background</c> z <c>MinimizeWindow</c> per
    /// <c>hwnd</c> i <c>ShowShell</c>, żaden routing aplikacji nie leci, fokus zostaje z <c>seq</c> 1, a <c>LaunchApp</c>
    /// wraca przez <c>ActivateWindow</c>.
    /// </summary>
    [Fact]
    public void Probes_find_live_windows_and_adopt_them_without_taking_focus()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var dispatched = new ConcurrentQueue<Command>();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new ProbingHost(0x1A2B, message => postsTo?.Post(message)),
            [AppType.Moonlight] = new ProbingHost(0x2B3C, message => postsTo?.Post(message)),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(WebAndMoonlight(), time),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }

                router.Dispatch(batch);
            },
            published.Enqueue,
            _ => { },
            log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 3);

        var adopted = published.Last();
        Assert.Equal(AppLifecycleState.Background, adopted.Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(AppLifecycleState.Background, adopted.Apps.Single(app => app.AppId == "moonlight-pc").State);
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 1), adopted.FocusRequest);
        Assert.Contains(dispatched, command => command is MinimizeWindow minimize && minimize.Hwnd == 0x2B3C);
        Assert.Equal(2, dispatched.Count(command => command is ShowShell));
        var startupRouting = Assert.Single(dispatched.OfType<SetInputRouting>());
        Assert.Equal(InputMode.Shell, startupRouting.Mode);
        Assert.DoesNotContain(dispatched, command => command is ActivateWindow);

        // Aplikacja `web` czeka na gotowość sesji; bez niej termin wypuszcza wyciszenie i minimalizację, a `sessionPending` to nie ostrzeżenie.
        var pauseTimer = Assert.Single(dispatched.OfType<ScheduleTimer>(), timer => timer.Owner == "pause");
        loop.Post(new TimerElapsed(pauseTimer.TimerId));
        WaitFor(() => dispatched.Any(command => command is MinimizeWindow minimize && minimize.Hwnd == 0x1A2B));
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => published.Count >= 4);

        var resumed = published.Last();
        Assert.Equal(AppLifecycleState.Foreground, resumed.Apps.Single(app => app.AppId == "netflix").State);
        Assert.Contains(dispatched, command => command is ActivateWindow activate && activate.Hwnd == 0x1A2B);
        Assert.Contains(dispatched, command => command is SetInputRouting { Mode: InputMode.App });
    }

    /// <summary>
    /// Wybudzenie z aplikacją na pierwszym planie dochodzi do wykonawców jako batch Home
    /// (<c>MinimizeWindow</c> → <c>ShowShell</c> → routing <c>shell</c>) plus <c>RenewSession</c>, a snapshot
    /// pokazuje <c>Background</c> i nowy fokus.
    /// </summary>
    [Fact]
    public void System_resumed_from_foreground_dispatches_shell_batch_and_renew_session()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var dispatched = new ConcurrentQueue<Command>();
        var web = new SilentHost();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = web,
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), time),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }

                router.Dispatch(batch);
            },
            published.Enqueue,
            _ => { },
            log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => published.Count >= 2);
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);
        loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        WaitFor(() => published.Count >= 4);

        var resumed = published.Last();
        Assert.Equal(AppLifecycleState.Background, resumed.Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(new FocusRequest(FocusRequest.DefaultTarget, 2), resumed.FocusRequest);
        Assert.Contains(dispatched, command => command is ShowShell);
        Assert.Contains(dispatched, command => command is SetInputRouting { Mode: InputMode.Shell });
        Assert.DoesNotContain(dispatched, command => command is MinimizeWindow);
        Assert.Equal(new RenewSession(16, "netflix"), Assert.Single(dispatched.OfType<RenewSession>()));
        Assert.Equal([new RenewSession(16, "netflix")], web.Renewed);

        // Gotowa sesja dostaje `pause`, a wynik daje wyciszenie i minimalizację.
        loop.Post(new PageSessionReady("netflix"));
        AnswerPause(loop, dispatched);
        WaitFor(() => dispatched.Any(command => command is MinimizeWindow minimize && minimize.Hwnd == 0x1A2B));
        Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warn);
    }

    /// <summary>
    /// Home z wątku Input wchodzi do pętli przez <see cref="OrchestratorActionSink"/> i domyka aplikację webową:
    /// dispatch ma <c>MinimizeWindow</c>, <c>ShowShell</c> i routing <c>shell</c>, a lokalna kopia routingu jest
    /// w <c>shell</c> z nowszym <c>epoch</c>.
    /// </summary>
    [Fact]
    public void Home_action_from_the_sink_returns_to_shell_and_updates_the_local_copy()
    {
        var time = new FakeTimeProvider(T0);
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        var dispatched = new ConcurrentQueue<Command>();
        var routing = new InputRoutingState();
        OrchestratorLoop? postsTo = null;
        var hosts = new Dictionary<AppType, IAppHostPort>
        {
            [AppType.Web] = new SilentHost(),
            [AppType.Moonlight] = new SilentHost(),
            [AppType.Native] = new SilentHost(),
        };
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var router = new CommandRouter(
            hosts,
            new LogWindowManagerPort(log),
            new FakeAudioRouter(),
            new InputHubRoutingPort(routing, log),
            new FakeKeyInjection(),
            timers,
            new LogOskPort(log),
            log, autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), time),
            batch =>
            {
                foreach (var command in batch)
                {
                    dispatched.Enqueue(command);
                }

                router.Dispatch(batch);
            },
            published.Enqueue,
            _ => { },
            log);
        postsTo = loop;
        loop.Start();
        WaitFor(() => published.Count >= 1);
        Assert.Equal(new InputRouting(InputMode.Shell, null, PointerPolicy.Blocked, 1), routing.Current);

        loop.Post(new LaunchApp("netflix"));
        WaitFor(() => published.Count >= 2);
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => published.Count >= 3);

        Assert.Equal(
            AppLifecycleState.Foreground,
            published.Last().Apps.Single(app => app.AppId == "netflix").State);
        Assert.Equal(new InputRouting(InputMode.App, AppType.Web, PointerPolicy.Blocked, 2), routing.Current);

        // Ta sama droga co w composition root: pompa woła sink z wątku Input, sink wkłada Action do kolejki.
        var sink = new OrchestratorActionSink(log, loop.Post, routing);
        sink.Deliver(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => published.Count >= 4);

        var afterHome = published.Last();
        Assert.Equal(AppLifecycleState.Background, afterHome.Apps.Single(app => app.AppId == "netflix").State);
        AnswerPause(loop, dispatched);
        WaitFor(() => dispatched.Any(command => command is MinimizeWindow minimize && minimize.Hwnd == 0x1A2B));
        Assert.Contains(dispatched, command => command is ShowShell);
        Assert.Contains(dispatched, command => command is SetInputRouting { Mode: InputMode.Shell });
        Assert.Equal(new InputRouting(InputMode.Shell, null, PointerPolicy.Blocked, 3), routing.Current);

        var action = Assert.Single(log.Entries, entry => entry.Msg == "action");
        Assert.Equal(ActionKind.Home, action.Data!["kind"]);
        Assert.Equal(ActionPhase.Press, action.Data["phase"]);
        Assert.Equal(ActionSource.Remote, action.Data["source"]);
    }

    /// <summary>
    /// DW-60: raport startowy z wątku WindowManagera może przyjść przed <see cref="OrchestratorLoop.Start"/>. Czeka w
    /// kolejce i nie wyprzedza <see cref="OrchestratorStarted"/>; jedna lista przypina kolejność publikacji i wpisu.
    /// </summary>
    [Fact]
    public void Foreground_report_posted_before_start_is_handled_after_the_first_snapshot()
    {
        var order = new ConcurrentQueue<string>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            _ => { },
            snapshot => order.Enqueue("publish:" + snapshot.Rev),
            _ => { },
            new OrderLog(order));
        var reporter = new ForegroundReporter(new NullLog(), () => new ForegroundWindow(0x500, 10), loop.Post);

        reporter.ReportCurrent();
        Assert.Empty(order);

        loop.Start();
        WaitFor(() => order.Contains("log:foregroundChanged"));

        Assert.Equal(["publish:1", "log:foregroundChanged"], order.Where(step => step.StartsWith("publish:", StringComparison.Ordinal) || step == "log:foregroundChanged"));
    }

    [Fact]
    public void Dispose_without_start_does_not_throw()
    {
        var loop = CreateLoop(out var published, out _);
        loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        var exception = Record.Exception(loop.Dispose);

        Assert.Null(exception);
        Assert.Empty(published);
    }

    [Fact]
    public void Post_after_dispose_is_a_noop()
    {
        var loop = CreateLoop(out var published, out _);
        loop.Start();
        WaitFor(() => published.Count >= 1);
        loop.Dispose();

        var exception = Record.Exception(() => loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC")));

        Assert.Null(exception);
        Assert.Single(published);
    }

    [Fact]
    public void Post_racing_with_dispose_never_throws()
    {
        var loop = CreateLoop(out var published, out _);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        var failures = new ConcurrentQueue<Exception>();
        using var go = new ManualResetEventSlim();
        var posters = Enumerable.Range(0, 4).Select(_ => new Thread(() =>
        {
            go.Wait();
            for (var i = 0; i < 500; i++)
            {
                try
                {
                    loop.Post(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
                }
                catch (Exception ex)
                {
                    failures.Enqueue(ex);
                }
            }
        })).ToArray();

        foreach (var poster in posters)
        {
            poster.Start();
        }

        go.Set();
        loop.Dispose();
        foreach (var poster in posters)
        {
            poster.Join();
        }

        Assert.Empty(failures);
    }

    /// <summary>Snapshot kroku wychodzi przed Action z tego samego kroku (Home z pierwszego planu).</summary>
    [Fact]
    public void Snapshot_is_published_before_actions_of_the_same_step()
    {
        var order = new ConcurrentQueue<string>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            _ => { },
            snapshot => order.Enqueue("snapshot:" + snapshot.Rev),
            action => order.Enqueue("action:" + action.Kind),
            new NullLog());
        loop.Start();
        WaitFor(() => order.Count >= 1);
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => order.Count >= 3);

        loop.Post(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        WaitFor(() => order.Count >= 5);

        Assert.Equal(["snapshot:4", "action:Home"], order.Skip(3).ToArray());
    }

    [Fact]
    public void Shell_actions_are_published_and_app_mode_actions_are_not()
    {
        var actions = new ConcurrentQueue<Action>();
        var snapshots = new ConcurrentQueue<ShellSnapshot>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            _ => { },
            snapshots.Enqueue,
            actions.Enqueue,
            new NullLog());
        loop.Start();
        WaitFor(() => snapshots.Count >= 1);

        var right = new Action(ActionKind.Right, ActionPhase.Press, ActionSource.Keyboard, 1);
        loop.Post(right);
        WaitFor(() => actions.Count >= 1);
        loop.Post(new LaunchApp("netflix"));
        loop.Post(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));
        WaitFor(() => snapshots.Count >= 3);
        loop.Post(new Action(ActionKind.Left, ActionPhase.Press, ActionSource.Keyboard, 2));
        var marker = new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Keyboard, 3);
        loop.Post(marker);
        WaitFor(() => actions.Count >= 2);

        Assert.Equal([right, marker with { FromAppId = "netflix" }], actions.ToArray());
    }

    [Fact]
    public void Ignored_intent_is_logged_as_warning()
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out _, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new LaunchApp("nope"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "intentIgnored"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "intentIgnored");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("LaunchApp", entry.Data!["intent"]);
        Assert.Equal("nope", entry.Data["appId"]);
        Assert.Equal("nieznany appId", entry.Data["reason"]);
        Assert.Single(published);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stop_intent_outside_background_or_failed_is_logged_as_ignored(bool restart)
    {
        var log = new RecordingLog();
        using var loop = CreateLoop(out var published, out var dispatched, log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        var dispatchedBefore = dispatched.Count;
        loop.Post(restart ? new RestartApp("netflix") : new CloseApp("netflix"));
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "intentIgnored"));

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "intentIgnored");
        Assert.Equal(restart ? "RestartApp" : "CloseApp", entry.Data!["intent"]);
        Assert.Equal("netflix", entry.Data["appId"]);
        Assert.Equal(dispatchedBefore, dispatched.Count);
        Assert.Single(published);
    }

    private static OrchestratorLoop CreateLoop(
        out ConcurrentQueue<ShellSnapshot> published,
        out ConcurrentQueue<Command> dispatched,
        ILog? log = null)
    {
        var snapshots = new ConcurrentQueue<ShellSnapshot>();
        var commands = new ConcurrentQueue<Command>();
        published = snapshots;
        dispatched = commands;
        return new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)),
            batch =>
            {
                foreach (var command in batch)
                {
                    commands.Enqueue(command);
                }
            },
            snapshots.Enqueue,
            _ => { },
            log ?? new NullLog());
    }

    private static LoadedConfig TwoApps() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new NativeApp("plex", AppCategory.Game, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
        ]),
        new InputConfig([], []),
        new Settings());

    /// <summary>Config z aplikacją webową i Moonlightem: dwie różne ścieżki hostów dla tej samej sondy.</summary>
    private static LoadedConfig WebAndMoonlight() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("moonlight-pc", AppCategory.Game, "Moonlight", "moonlight.png", "192.168.1.10", "Desktop"),
        ]),
        new InputConfig([], []),
        new Settings());

    /// <summary>Strona odpowiada na <see cref="SendPagePause"/>, który już poszedł: reszta opuszczenia wychodzi w tej samej kolejce.</summary>
    private static void AnswerPause(OrchestratorLoop loop, ConcurrentQueue<Command> dispatched)
    {
        WaitFor(() => dispatched.OfType<SendPagePause>().Any());
        var pause = dispatched.OfType<SendPagePause>().Last();
        loop.Post(new PagePauseAnswered(pause.AppId, pause.CmdId, true, 1));
    }

    /// <summary>Ticket 11.13: the loop writes the update state to the log with the shape that <c>tools/check-update.ps1</c> reads.</summary>
    [Fact]
    public void The_loop_logs_the_update_transitions_and_an_ignored_install_with_the_fields_the_live_check_reads()
    {
        var log = new RecordingLog();
        var published = new ConcurrentQueue<ShellSnapshot>();
        using var loop = new OrchestratorLoop(
            new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), updateChecks: true),
            _ => { },
            published.Enqueue,
            _ => { },
            log);
        loop.Start();
        WaitFor(() => published.Count >= 1);

        loop.Post(new InstallUpdate());
        WaitFor(() => log.Entries.Any(entry => entry.Msg == "installUpdateIgnored"));
        var ignored = log.Entries.Single(entry => entry.Msg == "installUpdateIgnored");
        Assert.Equal(LogLevel.Info, ignored.Level);
        Assert.Equal("orchestrator", ignored.Src);
        Assert.Equal("idle", ignored.Data!["phase"]);
        Assert.Equal(false, ignored.Data["available"]);

        loop.Post(new UpdateAvailable("0.0.1"));
        loop.Post(new InstallUpdate());
        WaitFor(() => log.Entries.Count(entry => entry.Msg == "updateState") >= 2);

        var states = log.Entries.Where(entry => entry.Msg == "updateState").ToArray();
        Assert.Equal("UpdateAvailable", states[0].Data!["cause"]);
        Assert.Equal("idle", states[0].Data["from"]);
        Assert.Equal("0.0.1", states[0].Data["detail"]);
        var offered = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(states[0].Data["to"]);
        Assert.Equal(true, offered["available"]);
        Assert.Equal("0.0.1", offered["version"]);
        Assert.Equal("idle", offered["phase"]);

        Assert.Equal("InstallUpdate", states[1].Data!["cause"]);
        Assert.Equal("idle", states[1].Data["from"]);
        Assert.Equal("downloading", Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(states[1].Data["to"])["phase"]);
        Assert.Equal(published.Last().Update, new UpdateSnapshot(true, "0.0.1", UpdatePhase.Downloading));
    }

    private static void WaitFor(Func<bool> condition) => TestWait.Until(condition, () => "Pętla Orchestratora nie opublikowała snapshotu w czasie testu.", pollMs: 10);

    private sealed class FakeAudioRouter : IAudioRouterPort
    {
        public void Execute(AudioCommand command)
        {
        }
    }

    private sealed class FakeKeyInjection : IKeyInjectionPort
    {
        public List<SendKey> Executed { get; } = [];

        public void Execute(SendKey command) => Executed.Add(command);
    }

    private sealed class NullLog : ILog
    {
        public void Write(LogLevel level, string src, string msg, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null)
        {
        }
    }

    /// <summary>Log, który dopisuje <c>log:msg</c> do wspólnej kolejki kroków (kolejność względem dispatch i publish).</summary>
    private sealed class OrderLog(ConcurrentQueue<string> order) : ILog
    {
        public void Write(LogLevel level, string src, string msg, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null) =>
            order.Enqueue("log:" + msg);
    }

    /// <summary>Host, który przyjmuje komendy i nigdy nie odpowiada: tylko timeout może zamknąć start.</summary>
    private sealed class SilentHost : IAppHostPort
    {
        public List<RenewSession> Renewed { get; } = [];

        public void SetRegistry(SetAppRegistry command)
        {
        }

        public void Start(StartApp command)
        {
        }

        public void Stop(StopApp command)
        {
        }

        public void Probe(ProbeExisting command)
        {
        }

        public void Renew(RenewSession command) => Renewed.Add(command);

        public void SendAction(SendPageAction command)
        {
        }

        public void SendBack(SendPageBack command)
        {
        }

        public void NavigateBack(NavigateBack command)
        {
        }

        public void SendPause(SendPagePause command)
        {
        }

        public void SendPrepareClose(SendPagePrepareClose command)
        {
        }

        public void SendOsk(SendPageOsk command)
        {
        }
    }

    /// <summary>Host odpowiadający na sondę <c>AppWindowAttached</c>: tak wygląda żywe okno po restarcie.</summary>
    private sealed class ProbingHost : IAppHostPort
    {
        private readonly long _hwnd;
        private readonly Action<IOrchestratorMessage> _post;

        public ProbingHost(long hwnd, Action<IOrchestratorMessage> post)
        {
            _hwnd = hwnd;
            _post = post;
        }

        public void SetRegistry(SetAppRegistry command)
        {
        }

        public void Start(StartApp command)
        {
        }

        public void Stop(StopApp command)
        {
        }

        public void Probe(ProbeExisting command) => _post(new AppWindowAttached(command.AppId, _hwnd, 4321, Adopted: false));

        public void Renew(RenewSession command)
        {
        }

        public void SendAction(SendPageAction command)
        {
        }

        public void SendBack(SendPageBack command)
        {
        }

        public void NavigateBack(NavigateBack command)
        {
        }

        public void SendPause(SendPagePause command)
        {
        }

        public void SendPrepareClose(SendPagePrepareClose command)
        {
        }

        public void SendOsk(SendPageOsk command)
        {
        }
    }
}
