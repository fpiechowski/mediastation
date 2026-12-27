using System.Runtime.InteropServices;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.4 (DW-114, DW-116): the bridge over a fake <see cref="IShellView"/> and a synchronous UI, so the wiring of navigation to the
/// ready state, the send errors and the log entries are tested, not just <see cref="ShellOutbox"/>.
/// </summary>
public class ShellBridgeTests
{
    private static readonly string ShellUri = ShellOrigin.Uri.ToString();
    private const string Foreign = "https://example.com/";
    private const string ReadyJson = "{\"v\":1,\"type\":\"ready\",\"payload\":null}";

    private static ShellSnapshot Snap(long rev) => new(rev, ShellScreen.Placeholder, [], [], null, false, UpdateSnapshot.None, "", false, null);

    private static Action Act(ActionKind kind = ActionKind.Right) => new(kind, ActionPhase.Press, ActionSource.Keyboard, 100);

    private sealed class FakeView : IShellView
    {
        public List<string> Sent { get; } = [];

        /// <summary>When set, the next post throws it once.</summary>
        public Exception? ThrowNext { get; set; }

        public void Focus()
        {
        }

        public void PostWebMessageAsJson(string json)
        {
            if (ThrowNext is { } error)
            {
                ThrowNext = null;
                throw error;
            }

            Sent.Add(json);
        }
    }

    private sealed class Rig
    {
        public Rig(bool attach = true, ShellSnapshot? first = null)
        {
            Log = new RecordingLog();
            View = new FakeView();
            Bridge = new ShellBridge(first ?? Snap(0), Log, work => work(), static () => 100, intent => Intents.Add(intent), () => HomeScreenCalls++, () => ConfigBlockedCalls++);
            if (attach)
            {
                Bridge.Attach(View);
            }
        }

        public RecordingLog Log { get; }

        public FakeView View { get; }

        public ShellBridge Bridge { get; }

        public List<Intent> Intents { get; } = [];

        /// <summary>How many times the home-screen callback (the readiness signal) ran.</summary>
        public int HomeScreenCalls { get; private set; }

        /// <summary>How many times the config-blocked callback (ticket 14.4) ran.</summary>
        public int ConfigBlockedCalls { get; private set; }

        public void SendReady() => Bridge.OnWebMessage(() => ReadyJson, ShellUri);

        public int Sent(string type) => View.Sent.Count(json => json.Contains($"\"type\":\"{type}\"", StringComparison.Ordinal));

        public LogEntry[] Entries(string msg) => Log.Entries.Where(entry => entry.Msg == msg).ToArray();
    }

    [Fact]
    public void The_home_screen_callback_runs_once_after_the_first_snapshot_reached_the_page()
    {
        var rig = new Rig();
        Assert.Equal(0, rig.HomeScreenCalls);

        rig.SendReady();
        Assert.Equal(1, rig.HomeScreenCalls);
        Assert.Single(rig.Entries("snapshotPublished"));

        rig.Bridge.Publish(Snap(1));
        rig.Bridge.Publish(Snap(2));
        rig.SendReady();

        Assert.Equal(1, rig.HomeScreenCalls);
    }

    private static ShellSnapshot SnapWithConfigError(long rev) =>
        new(rev, ShellScreen.Placeholder, [new ConfigError("apps.json", "$.apps[0]", "bad")], [], null, false, UpdateSnapshot.None, "", false, null);

    [Fact]
    public void The_config_blocked_callback_runs_once_after_a_snapshot_with_config_errors_reached_the_page()
    {
        var rig = new Rig(first: SnapWithConfigError(0));
        Assert.Equal(0, rig.ConfigBlockedCalls);

        rig.SendReady();
        Assert.Equal(1, rig.ConfigBlockedCalls);
        Assert.Equal(0, rig.HomeScreenCalls);

        rig.Bridge.Publish(SnapWithConfigError(1));
        rig.SendReady();

        Assert.Equal(1, rig.ConfigBlockedCalls);
        Assert.Equal(0, rig.HomeScreenCalls);
    }

    [Fact]
    public void The_config_blocked_callback_does_not_run_before_the_page_is_ready()
    {
        var rig = new Rig(first: SnapWithConfigError(0));

        rig.Bridge.Publish(SnapWithConfigError(1));

        Assert.Equal(0, rig.ConfigBlockedCalls);
        Assert.Equal(0, rig.HomeScreenCalls);
    }

    [Fact]
    public void The_config_blocked_callback_does_not_run_for_a_snapshot_without_config_errors()
    {
        var rig = new Rig();

        rig.SendReady();
        rig.Bridge.Publish(Snap(1));

        Assert.Equal(0, rig.ConfigBlockedCalls);
        Assert.Equal(1, rig.HomeScreenCalls);
    }

    [Fact]
    public void The_config_blocked_callback_does_not_run_after_the_home_screen_was_reported()
    {
        var rig = new Rig();

        rig.SendReady();
        rig.Bridge.Publish(SnapWithConfigError(1));

        // The child that showed the home screen is ready; a later snapshot with config errors (a reload) is not a blocked start.
        Assert.Equal(1, rig.HomeScreenCalls);
        Assert.Equal(0, rig.ConfigBlockedCalls);
    }

    [Fact]
    public void The_config_blocked_callback_does_not_run_when_the_send_failed()
    {
        var rig = new Rig(first: SnapWithConfigError(0));
        rig.View.ThrowNext = new InvalidOperationException("webview gone");

        rig.SendReady();

        Assert.Equal(0, rig.ConfigBlockedCalls);
    }

    [Fact]
    public void The_home_screen_callback_does_not_run_before_the_page_is_ready()
    {
        var rig = new Rig();

        rig.Bridge.Publish(Snap(1));

        // The snapshot may reach a page that is not loaded yet; only the ready message of the page makes it the home screen.
        Assert.Equal(0, rig.HomeScreenCalls);
    }

    [Fact]
    public void The_home_screen_callback_does_not_run_without_a_view()
    {
        var rig = new Rig(attach: false);

        rig.Bridge.Publish(Snap(1));
        rig.SendReady();

        Assert.Equal(0, rig.HomeScreenCalls);
    }

    [Fact]
    public void The_home_screen_callback_does_not_run_when_the_send_failed()
    {
        var rig = new Rig();
        rig.View.ThrowNext = new InvalidOperationException("webview gone");

        rig.SendReady();

        Assert.Equal(0, rig.HomeScreenCalls);
        Assert.Empty(rig.Entries("snapshotPublished"));
    }

    [Fact]
    public void A_snapshot_with_config_errors_is_not_the_home_screen_and_the_next_clean_one_is()
    {
        var withError = new ShellSnapshot(0, ShellScreen.Placeholder, [new ConfigError("apps.json", "$.apps[0]", "bad")], [], null, false, UpdateSnapshot.None, "", false, null);
        var rig = new Rig(first: withError);

        rig.SendReady();
        Assert.Equal(0, rig.HomeScreenCalls);
        Assert.Single(rig.Entries("snapshotPublished"));

        rig.Bridge.Publish(Snap(1));

        Assert.Equal(1, rig.HomeScreenCalls);
    }

    [Fact]
    public void The_snapshot_entry_carries_the_update_state_for_the_live_checks()
    {
        var rig = new Rig(first: Snap(1) with { Update = new UpdateSnapshot(true, "0.0.1", UpdatePhase.Downloading) });

        rig.SendReady();

        var entry = Assert.Single(rig.Entries("snapshotPublished"));
        var update = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(entry.Data!["update"]);
        Assert.Equal(true, update["available"]);
        Assert.Equal("0.0.1", update["version"]);
        Assert.Equal("downloading", update["phase"]);
    }

    [Fact]
    public void The_snapshot_entry_names_no_update_when_there_is_none()
    {
        var rig = new Rig();

        rig.SendReady();

        var update = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(Assert.Single(rig.Entries("snapshotPublished")).Data!["update"]);
        Assert.Equal(false, update["available"]);
        Assert.Null(update["version"]);
        Assert.Equal("idle", update["phase"]);
    }

    [Fact]
    public void An_install_update_intent_from_the_shell_goes_to_the_orchestrator()
    {
        var rig = new Rig();

        rig.Bridge.OnWebMessage(() => "{\"v\":1,\"type\":\"installUpdate\",\"payload\":{}}", ShellUri);

        Assert.IsType<InstallUpdate>(Assert.Single(rig.Intents));
    }

    [Fact]
    public void The_home_screen_callback_runs_after_the_snapshot_entry_is_logged()
    {
        var log = new RecordingLog();
        var seen = new List<string>();
        var bridge = new ShellBridge(Snap(0), log, work => work(), static () => 100, _ => { }, () => seen.AddRange(log.Entries.Select(entry => entry.Msg)));
        bridge.Attach(new FakeView());

        bridge.OnWebMessage(() => ReadyJson, ShellUri);

        Assert.Contains("snapshotPublished", seen);
    }
    [Fact]
    public void A_blocked_main_frame_navigation_leaves_the_bridge_ready_so_the_next_action_is_delivered()
    {
        var rig = new Rig();
        rig.SendReady();

        var cancel = rig.Bridge.OnNavigationStarting(Foreign, isMainFrame: true);
        rig.Bridge.PublishAction(Act());

        Assert.True(cancel);
        var blocked = Assert.Single(rig.Entries("navigationBlocked"));
        Assert.Equal(LogLevel.Warn, blocked.Level);
        Assert.Equal(Foreign, blocked.Data!["uri"]);
        Assert.Equal(true, blocked.Data["isMainFrame"]);
        Assert.Equal(1, rig.Sent("action"));
        Assert.Empty(rig.Entries("shellActionDropped"));
    }

    [Theory]
    [InlineData(Foreign, false)]
    [InlineData("https://shell.mediastation.example/index.html", false)]
    public void A_frame_navigation_keeps_the_ready_state_whether_it_is_blocked_or_allowed(string uri, bool isMainFrame)
    {
        var rig = new Rig();
        rig.SendReady();

        var cancel = rig.Bridge.OnNavigationStarting(uri, isMainFrame);
        rig.Bridge.PublishAction(Act());

        Assert.Equal(!string.Equals(uri, ShellUri, StringComparison.OrdinalIgnoreCase), cancel);
        Assert.Equal(1, rig.Sent("action"));
        Assert.Empty(rig.Entries("shellActionDropped"));
    }

    [Fact]
    public void An_allowed_main_frame_navigation_drops_actions_until_the_next_ready_and_then_delivers()
    {
        var rig = new Rig();
        rig.SendReady();

        var cancel = rig.Bridge.OnNavigationStarting(ShellUri, isMainFrame: true);
        rig.Bridge.PublishAction(Act());

        Assert.False(cancel);
        Assert.Equal(0, rig.Sent("action"));
        Assert.Equal("notReady", Assert.Single(rig.Entries("shellActionDropped")).Data!["reason"]);

        rig.Bridge.Publish(Snap(3));
        rig.SendReady();
        rig.Bridge.PublishAction(Act());

        Assert.Equal(1, rig.Sent("action"));
        var ready = rig.Entries("shellReady").Last();
        Assert.Equal(3L, rig.Entries("snapshotPublished").Last().Data!["rev"]);
        Assert.Equal(LogLevel.Info, ready.Level);
        Assert.Equal(3L, ready.Data!["rev"]);
    }

    [Fact]
    public void A_send_that_throws_logs_shellSendFailed_without_a_published_entry_and_the_action_behind_it_is_still_sent()
    {
        var rig = new Rig();
        rig.SendReady();
        var publishedOnReady = rig.Entries("snapshotPublished").Length;
        rig.View.ThrowNext = new COMException("webview gone");

        rig.Bridge.Publish(Snap(1));
        rig.Bridge.PublishAction(Act());

        var failed = Assert.Single(rig.Entries("shellSendFailed"));
        Assert.Equal(LogLevel.Warn, failed.Level);
        Assert.Equal("snapshot", failed.Data!["type"]);
        Assert.Equal(1L, failed.Data["rev"]);
        Assert.Contains("COMException", (string)failed.Data["error"]!, StringComparison.Ordinal);
        Assert.Equal(publishedOnReady, rig.Entries("snapshotPublished").Length);
        Assert.Equal(1, rig.Sent("action"));
    }

    [Fact]
    public void An_action_send_that_throws_is_logged_with_its_kind_and_does_not_stop_the_next_flush()
    {
        var rig = new Rig();
        rig.SendReady();
        var publishedOnReady = rig.Entries("snapshotPublished").Length;
        rig.View.ThrowNext = new InvalidOperationException("closing");

        rig.Bridge.PublishAction(Act(ActionKind.Left));
        rig.Bridge.Publish(Snap(2));

        var failed = Assert.Single(rig.Entries("shellSendFailed"));
        Assert.Equal("action", failed.Data!["type"]);
        Assert.Equal(ActionKind.Left, failed.Data["kind"]);
        Assert.Equal(publishedOnReady + 1, rig.Entries("snapshotPublished").Length);
    }

    [Fact]
    public void A_ready_whose_snapshot_cannot_be_sent_is_logged_and_does_not_throw()
    {
        var rig = new Rig();
        rig.View.ThrowNext = new COMException("webview gone");

        rig.SendReady();

        Assert.Equal("ready", Assert.Single(rig.Entries("shellSendFailed")).Data!["type"]);
        Assert.Empty(rig.Entries("shellReady"));
        Assert.Empty(rig.Entries("snapshotPublished"));
    }

    [Fact]
    public void A_publication_before_attach_sends_nothing_and_ready_after_attach_returns_the_latest_snapshot()
    {
        var rig = new Rig(attach: false);

        rig.Bridge.Publish(Snap(5));

        Assert.Empty(rig.View.Sent);
        Assert.Empty(rig.Entries("snapshotPublished"));
        Assert.Empty(rig.Entries("shellSendFailed"));

        rig.Bridge.Attach(rig.View);
        rig.SendReady();

        Assert.Equal(1, rig.Sent("snapshot"));
        Assert.Contains("\"rev\":5", rig.View.Sent.Single(), StringComparison.Ordinal);
        Assert.Equal(5L, Assert.Single(rig.Entries("shellReady")).Data!["rev"]);
        // The snapshot sent on ready is the first one logged as published: the home-screen marker of the checks.
        Assert.Equal(5L, Assert.Single(rig.Entries("snapshotPublished")).Data!["rev"]);
    }

    [Fact]
    public void A_published_snapshot_is_logged_once_after_it_was_sent()
    {
        var rig = new Rig();
        rig.SendReady();

        rig.Bridge.Publish(Snap(1));

        // Two entries: the snapshot sent on ready and the published one.
        var published = rig.Entries("snapshotPublished");
        Assert.Equal(2, published.Length);
        Assert.Equal(LogLevel.Info, published[1].Level);
        Assert.Equal(1L, published[1].Data!["rev"]);
        Assert.Equal(2, rig.Sent("snapshot"));
    }

    [Fact]
    public void An_unreadable_message_is_rejected_and_an_intent_from_the_shell_origin_is_posted()
    {
        var rig = new Rig();

        rig.Bridge.OnWebMessage(() => throw new ArgumentException("not json"), ShellUri);
        rig.Bridge.OnWebMessage(() => "{\"v\":1,\"type\":\"launchApp\",\"payload\":{\"appId\":\"netflix\"}}", ShellUri);
        rig.Bridge.OnWebMessage(() => "{\"v\":1,\"type\":\"launchApp\",\"payload\":{\"appId\":\"netflix\"}}", Foreign);

        Assert.Equal(2, rig.Entries("bridgeMessageRejected").Length);
        Assert.IsType<LaunchApp>(Assert.Single(rig.Intents));
    }

    // Ticket 11.23 (DW-323): snapshotPublished means "a snapshot reached a page that said ready".

    [Fact]
    public void A_snapshot_published_after_attach_and_before_ready_is_not_sent_and_not_logged()
    {
        var rig = new Rig();

        rig.Bridge.Publish(Snap(1));

        Assert.Empty(rig.View.Sent);
        Assert.Empty(rig.Entries("snapshotPublished"));
        Assert.Empty(rig.Entries("shellSendFailed"));
        Assert.Equal(0, rig.HomeScreenCalls);
    }

    [Fact]
    public void Ready_after_a_held_snapshot_sends_the_latest_once_and_logs_one_published_entry()
    {
        var rig = new Rig();
        rig.Bridge.Publish(Snap(1));

        rig.SendReady();

        Assert.Equal(1, rig.Sent("snapshot"));
        Assert.Contains("\"rev\":1", rig.View.Sent.Single(), StringComparison.Ordinal);
        Assert.Equal(1L, Assert.Single(rig.Entries("shellReady")).Data!["rev"]);
        Assert.Equal(1L, Assert.Single(rig.Entries("snapshotPublished")).Data!["rev"]);
        Assert.Equal(1, rig.HomeScreenCalls);
    }

    [Fact]
    public void A_snapshot_published_after_ready_is_sent_and_logged()
    {
        var rig = new Rig();
        rig.Bridge.Publish(Snap(1));
        rig.SendReady();

        rig.Bridge.Publish(Snap(2));

        Assert.Equal(2, rig.Sent("snapshot"));
        Assert.Equal(2L, rig.Entries("snapshotPublished").Last().Data!["rev"]);
    }

    [Fact]
    public void A_publication_after_a_held_snapshot_and_ready_still_asks_for_a_flush()
    {
        var rig = new Rig();
        rig.Bridge.Publish(Snap(1));
        rig.SendReady();

        rig.Bridge.Publish(Snap(3));

        Assert.Equal(3L, rig.Entries("snapshotPublished").Last().Data!["rev"]);
        Assert.Equal(2, rig.Sent("snapshot"));
    }

    [Fact]
    public void A_snapshot_published_after_an_allowed_main_frame_navigation_waits_for_the_next_ready()
    {
        var rig = new Rig();
        rig.SendReady();
        var publishedBefore = rig.Entries("snapshotPublished").Length;
        var sentBefore = rig.Sent("snapshot");

        rig.Bridge.OnNavigationStarting(ShellUri, isMainFrame: true);
        rig.Bridge.Publish(Snap(4));

        Assert.Equal(sentBefore, rig.Sent("snapshot"));
        Assert.Equal(publishedBefore, rig.Entries("snapshotPublished").Length);

        rig.SendReady();

        Assert.Equal(sentBefore + 1, rig.Sent("snapshot"));
        Assert.Equal(4L, rig.Entries("snapshotPublished").Last().Data!["rev"]);
        Assert.Equal(4L, rig.Entries("shellReady").Last().Data!["rev"]);
    }
}
