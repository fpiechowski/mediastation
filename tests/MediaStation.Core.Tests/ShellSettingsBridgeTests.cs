using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>The settings messages on the bridge (tickets 1.5 and 1.6; AD-16, AD-26): the gate, the outbox and the bridge without WebView2.</summary>
public class ShellSettingsBridgeTests
{
    private static readonly string ShellUri = ShellOrigin.Uri.ToString();
    private const string ReadyJson = """{"v":1,"type":"ready","payload":null}""";

    private static ShellSnapshot Snap(long rev) => new(rev, ShellScreen.Placeholder, [], [], null, false, UpdateSnapshot.None, "", false, null);

    private static ShellSettings Values(long rev) =>
        new(rev, SettingsLanguage.Pl, UiLanguage.Pl, SettingsLanguage.Pl, ClockFormat.H24, new AutostartSettings(true, null), [], "", []);

    private static ShellMoonlight Computers(long rev) => new(rev, null, null, [], false, null, null);

    private static SettingResult Answer(string changeId) => new(changeId, true, null, null);

    private static ShellMessage Evaluate(string payload) =>
        new ShellMessageGate(ShellOrigin.Uri).Evaluate($$"""{"v":1,"type":"changeSetting","payload":{{payload}}}""", ShellUri);

    // ── Gate ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Change_setting_from_the_shell_is_accepted()
    {
        var message = Evaluate("""{"changeId":"c1","change":{"kind":"setTileHidden","appId":"netflix","hidden":true}}""");

        var accepted = Assert.IsType<ShellMessage.IntentAccepted>(message);
        Assert.Equal(new ChangeSetting("c1", new SetTileHidden("netflix", true)), accepted.Intent);
    }

    [Theory]
    [InlineData("""{"changeId":"","change":{"kind":"setTileHidden","appId":"netflix","hidden":true}}""")]
    [InlineData("""{"change":{"kind":"setTileHidden","appId":"netflix","hidden":true}}""")]
    [InlineData("""{"changeId":"c1","change":{"kind":"setTheme","appId":"netflix","hidden":true}}""")]
    [InlineData("""{"changeId":"c1","change":{"appId":"netflix","hidden":true}}""")]
    [InlineData("""{"changeId":"c1","change":{"kind":"setTileHidden","appId":"netflix"}}""")]
    [InlineData("""{"changeId":"c1","change":null}""")]
    // `elevated` is a fact of the host, so no change of the Shell writes it (ticket 2.10, E02-REQ-20).
    [InlineData("""{"changeId":"c1","change":{"kind":"setTileElevated","appId":"netflix","elevated":true}}""")]
    [InlineData("""{"changeId":"c1"}""")]
    public void A_bad_change_setting_is_rejected(string payload)
    {
        Assert.IsType<ShellMessage.Rejected>(Evaluate(payload));
    }

    [Theory]
    [InlineData("""{"kind":"setLanguage","language":"auto"}""", typeof(SetLanguageChoice))]
    [InlineData("""{"kind":"setLanguage","language":"en"}""", typeof(SetLanguageChoice))]
    [InlineData("""{"kind":"setAutostart","enabled":false}""", typeof(SetStartWithWindows))]
    public void A_change_of_the_general_section_from_the_shell_is_accepted(string change, Type expected)
    {
        var message = Evaluate("""{"changeId":"c1","change":""" + change + "}");

        var intent = Assert.IsType<ChangeSetting>(Assert.IsType<ShellMessage.IntentAccepted>(message).Intent);
        Assert.IsType(expected, intent.Change);
    }

    [Theory]
    [InlineData("""{"kind":"setLanguage","language":"de"}""")]
    [InlineData("""{"kind":"setLanguage","language":"EN"}""")]
    [InlineData("""{"kind":"setLanguage"}""")]
    [InlineData("""{"kind":"setAutostart","enabled":"false"}""")]
    [InlineData("""{"kind":"setAutostart"}""")]
    public void A_bad_change_of_the_general_section_is_rejected(string change)
    {
        Assert.IsType<ShellMessage.Rejected>(Evaluate("""{"changeId":"c1","change":""" + change + "}"));
    }

    [Theory]
    [InlineData("""["plex","netflix"]""", 2)]
    // A bad list is not a bad envelope: Core answers it, so the Shell gets a result.
    [InlineData("""["plex",null]""", 2)]
    [InlineData("""[]""", 0)]
    public void A_change_of_the_order_from_the_shell_is_accepted(string appIds, int count)
    {
        var message = Evaluate("""{"changeId":"c1","change":{"kind":"setTileOrder","category":"video","appIds":""" + appIds + "}}");

        var intent = Assert.IsType<ChangeSetting>(Assert.IsType<ShellMessage.IntentAccepted>(message).Intent);
        var change = Assert.IsType<SetTileOrder>(intent.Change);
        Assert.Equal(AppCategory.Video, change.Category);
        Assert.Equal(count, change.AppIds.Count);
    }

    [Theory]
    [InlineData("""{"kind":"setTileOrder","category":"video"}""")]
    [InlineData("""{"kind":"setTileOrder","category":"video","appIds":null}""")]
    [InlineData("""{"kind":"setTileOrder","category":"video","appIds":"plex"}""")]
    [InlineData("""{"kind":"setTileOrder","category":"books","appIds":["plex"]}""")]
    [InlineData("""{"kind":"setTileOrder","category":"Video","appIds":["plex"]}""")]
    [InlineData("""{"kind":"setTileOrder","appIds":["plex"]}""")]
    public void A_bad_change_of_the_order_is_rejected_with_a_log_entry(string change)
    {
        var (bridge, view, log) = Bridge();

        bridge.OnWebMessage(() => """{"v":1,"type":"changeSetting","payload":{"changeId":"c1","change":""" + change + "}}", ShellUri);

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "bridgeMessageRejected");
        Assert.Equal("changeSetting", entry.Data!["type"]);
        Assert.Empty(view.Sent);
    }

    // ── Outbox ────────────────────────────────────────────────────────────────

    [Fact]
    public void The_drain_gives_the_snapshot_then_the_latest_settings_then_the_results_then_the_actions()
    {
        var outbox = new ShellOutbox(Snap(0), () => 100);
        outbox.MarkReady();

        Assert.True(outbox.PublishSnapshot(Snap(1)));
        Assert.True(outbox.PublishSettings(Values(1)));
        Assert.False(outbox.PublishSettings(Values(2)));
        Assert.False(outbox.PublishSettingResult(Answer("c1")));
        Assert.False(outbox.PublishAction(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Keyboard, 100)));

        Assert.Collection(
            outbox.Drain(),
            delivery => Assert.IsType<ShellDelivery.SnapshotDelivery>(delivery),
            delivery => Assert.Equal(2, Assert.IsType<ShellDelivery.SettingsDelivery>(delivery).Settings.Rev),
            delivery => Assert.Equal("c1", Assert.IsType<ShellDelivery.SettingResultDelivery>(delivery).Result.ChangeId),
            delivery => Assert.IsType<ShellDelivery.ActionDelivery>(delivery));
        Assert.Empty(outbox.Drain());
    }

    [Fact]
    public void Before_ready_the_settings_wait_and_a_result_is_dropped()
    {
        var outbox = new ShellOutbox(Snap(0), () => 100);

        outbox.PublishSettings(Values(1));
        outbox.PublishSettingResult(Answer("c1"));

        Assert.IsType<ShellDelivery.DroppedSettingResult>(Assert.Single(outbox.Drain()));
        Assert.Equal(1, outbox.LatestSettings!.Rev);
        outbox.MarkReady();
        Assert.Empty(outbox.Drain());
    }

    // Ticket 3.4 (AD-29): the message of the screen of a computer comes after the settings, and only the newest one is kept, also before ready.
    [Fact]
    public void The_drain_gives_the_latest_moonlight_between_the_settings_and_the_program_list()
    {
        var outbox = new ShellOutbox(Snap(0), () => 100);
        outbox.PublishMoonlight(Computers(1));
        Assert.Empty(outbox.Drain());
        Assert.Equal(1, outbox.LatestMoonlight!.Rev);
        outbox.MarkReady();

        Assert.True(outbox.PublishPrograms(new ShellPrograms([], null)));
        Assert.False(outbox.PublishMoonlight(Computers(2)));
        Assert.False(outbox.PublishMoonlight(Computers(3)));
        Assert.False(outbox.PublishSettings(Values(1)));

        Assert.Collection(
            outbox.Drain(),
            delivery => Assert.IsType<ShellDelivery.SettingsDelivery>(delivery),
            delivery => Assert.Equal(3, Assert.IsType<ShellDelivery.MoonlightDelivery>(delivery).Moonlight.Rev),
            delivery => Assert.IsType<ShellDelivery.ProgramsDelivery>(delivery));
        Assert.Empty(outbox.Drain());
    }

    // Ticket 2.6 (AD-26): the program list comes after the settings and before the results, and is not kept before ready.
    [Fact]
    public void The_drain_gives_the_program_list_between_the_settings_and_the_results()
    {
        var outbox = new ShellOutbox(Snap(0), () => 100);
        outbox.MarkReady();

        Assert.True(outbox.PublishSettingResult(Answer("c1")));
        Assert.False(outbox.PublishPrograms(new ShellPrograms([], null)));
        Assert.False(outbox.PublishSettings(Values(1)));

        Assert.Collection(
            outbox.Drain(),
            delivery => Assert.IsType<ShellDelivery.SettingsDelivery>(delivery),
            delivery => Assert.IsType<ShellDelivery.ProgramsDelivery>(delivery),
            delivery => Assert.IsType<ShellDelivery.SettingResultDelivery>(delivery));
        Assert.Empty(outbox.Drain());
    }

    [Fact]
    public void A_program_list_before_ready_is_logged_without_names_and_one_after_ready_is_sent()
    {
        var (bridge, view, log) = Bridge();
        var list = new ShellPrograms([new ShellProgram("k", "Secret name", new ImageRef(ImageHost.Images, "a.png"), null)], null);

        bridge.PublishPrograms(list);
        Assert.Empty(view.Sent);
        var dropped = Assert.Single(log.Entries, entry => entry.Msg == "shellProgramsDropped");
        Assert.Equal(1, dropped.Data!["count"]);
        Assert.DoesNotContain(dropped.Data.Values, value => value?.ToString()?.Contains("Secret", StringComparison.Ordinal) == true);

        bridge.OnWebMessage(() => ReadyJson, ShellUri);
        bridge.PublishPrograms(list);

        Assert.Equal(["snapshot", "programs"], Types(view));
        Assert.Equal(
            """{"v":1,"type":"programs","payload":{"programs":[{"programKey":"k","name":"Secret name","icon":{"host":"images","file":"a.png"},"tileAppId":null}],"moonlightProgramKey":null}}""",
            view.Sent[1]);
    }

    [Fact]
    public void A_request_for_the_programs_from_the_shell_is_accepted()
    {
        var gate = new ShellMessageGate(ShellOrigin.Uri);

        var accepted = Assert.IsType<ShellMessage.IntentAccepted>(gate.Evaluate("""{"v":1,"type":"requestPrograms","payload":{}}""", ShellUri));

        Assert.IsType<RequestPrograms>(accepted.Intent);
    }

    // ── Bridge ────────────────────────────────────────────────────────────────

    private sealed class FakeView : IShellView
    {
        public List<string> Sent { get; } = [];

        public void PostWebMessageAsJson(string json) => Sent.Add(json);

        public void Focus()
        {
        }
    }

    private static (ShellBridge Bridge, FakeView View, RecordingLog Log) Bridge()
    {
        var log = new RecordingLog();
        var view = new FakeView();
        var bridge = new ShellBridge(Snap(0), log, work => work(), static () => 100, _ => { });
        bridge.Attach(view);
        return (bridge, view, log);
    }

    private static string[] Types(FakeView view) =>
        [.. view.Sent.Select(json => System.Text.Json.Nodes.JsonNode.Parse(json)!["type"]!.GetValue<string>())];

    [Fact]
    public void Each_ready_gets_the_last_snapshot_and_the_last_settings()
    {
        var (bridge, view, _) = Bridge();
        bridge.Publish(Snap(1));
        bridge.PublishSettings(Values(7));
        Assert.Empty(view.Sent);

        bridge.OnWebMessage(() => ReadyJson, ShellUri);
        bridge.OnWebMessage(() => ReadyJson, ShellUri);

        Assert.Equal(["snapshot", "settings", "snapshot", "settings"], Types(view));
        Assert.Contains("\"rev\":7", view.Sent[3], StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_that_loads_again_gets_the_trial_back_after_the_settings()
    {
        var (bridge, view, _) = Bridge();
        bridge.PublishSettings(Values(7));
        bridge.PublishLearning(new ShellLearning(2, 1, LearningStage.Trial, ActionKind.Home, 12, null, null));

        bridge.OnWebMessage(() => ReadyJson, ShellUri);
        bridge.OnWebMessage(() => ReadyJson, ShellUri);

        Assert.Equal(["snapshot", "settings", "learning", "snapshot", "settings", "learning"], Types(view));
        Assert.Contains("\"stage\":\"trial\"", view.Sent[5], StringComparison.Ordinal);
    }

    [Fact]
    public void Each_ready_gets_the_computers_after_the_snapshot_and_the_settings()
    {
        var (bridge, view, _) = Bridge();
        bridge.Publish(Snap(1));
        bridge.PublishMoonlight(Computers(4));
        bridge.PublishSettings(Values(7));

        bridge.OnWebMessage(() => ReadyJson, ShellUri);

        Assert.Equal(["snapshot", "settings", "moonlight"], Types(view));
        Assert.Contains("\"rev\":4", view.Sent[2], StringComparison.Ordinal);
    }

    [Fact]
    public void The_computers_that_change_after_ready_are_sent()
    {
        var (bridge, view, _) = Bridge();
        bridge.Publish(Snap(1));
        bridge.OnWebMessage(() => ReadyJson, ShellUri);

        bridge.PublishMoonlight(Computers(5));

        Assert.Equal("moonlight", Types(view)[^1]);
        Assert.Contains("\"rev\":5", view.Sent[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_result_before_ready_is_logged_and_one_after_ready_is_sent()
    {
        var (bridge, view, log) = Bridge();
        bridge.PublishSettingResult(Answer("c1"));
        Assert.Empty(view.Sent);
        var dropped = Assert.Single(log.Entries, entry => entry.Msg == "shellSettingResultDropped");
        Assert.Equal("c1", dropped.Data!["changeId"]);

        bridge.OnWebMessage(() => ReadyJson, ShellUri);
        bridge.PublishSettings(Values(1));
        bridge.PublishSettingResult(Answer("c2"));

        Assert.Equal(["snapshot", "settings", "settingResult"], Types(view));
    }

    [Fact]
    public void An_answer_about_a_game_before_ready_is_logged_and_one_after_ready_is_sent()
    {
        var (bridge, view, log) = Bridge();
        bridge.PublishGameResult(new GameResult("g1", GameAction.Launch, true, null, null));
        Assert.Empty(view.Sent);
        var dropped = Assert.Single(log.Entries, entry => entry.Msg == "shellGameResultDropped");
        Assert.Equal("g1", dropped.Data!["requestId"]);

        bridge.OnWebMessage(() => ReadyJson, ShellUri);
        bridge.PublishGameResult(new GameResult("g2", GameAction.Launch, false, GameErrorCode.ComputerOff, null));

        Assert.Equal(["snapshot", "gameResult"], Types(view));
    }
}
