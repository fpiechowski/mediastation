using MediaStation.App.Shell;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

public class ShellMessageGateTests
{
    private const string Origin = "http://localhost:5173/";

    private static readonly ShellMessageGate Gate = new(new Uri(Origin));

    private static string Message(string type, string payload = "null", int v = 1) =>
        "{\"v\":" + v + ",\"type\":\"" + type + "\",\"payload\":" + payload + "}";

    private static ShellMessage.Rejected Rejected(string json, string? source = Origin) =>
        Assert.IsType<ShellMessage.Rejected>(Gate.Evaluate(json, source));

    [Fact]
    public void Ready_from_shell_origin_is_accepted()
    {
        Assert.IsType<ShellMessage.Ready>(Gate.Evaluate(Message("ready"), Origin));
        Assert.IsType<ShellMessage.Ready>(Gate.Evaluate(Message("ready"), "http://localhost:5173/index.html?x=1"));
    }

    [Theory]
    [InlineData("launchApp", typeof(LaunchApp))]
    [InlineData("restartApp", typeof(RestartApp))]
    [InlineData("closeApp", typeof(CloseApp))]
    public void Intent_from_shell_origin_is_accepted(string type, Type expected)
    {
        var result = Gate.Evaluate(Message(type, "{\"appId\":\"netflix\"}"), Origin);

        var accepted = Assert.IsType<ShellMessage.IntentAccepted>(result);
        Assert.IsType(expected, accepted.Intent);
    }

    [Fact]
    public void Install_update_intent_with_an_empty_payload_is_accepted_and_with_no_object_is_rejected()
    {
        var accepted = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("installUpdate", "{}"), Origin));
        Assert.IsType<InstallUpdate>(accepted.Intent);

        Assert.Equal("installUpdate", Rejected(Message("installUpdate", "null")).Type);
        Assert.Equal("installUpdate", Rejected(Message("installUpdate", "{}"), "https://example.com/").Type);
    }

    [Theory]
    [InlineData("restore", ConfigRecoveryAction.Restore)]
    [InlineData("startOver", ConfigRecoveryAction.StartOver)]
    [InlineData("retry", ConfigRecoveryAction.Retry)]
    public void Config_recovery_intent_carries_the_action(string action, ConfigRecoveryAction expected)
    {
        var accepted = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("configRecovery", $"{{\"action\":\"{action}\"}}"), Origin));

        Assert.Equal(new ConfigRecovery(expected), accepted.Intent);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"action\":null}")]
    [InlineData("{\"action\":\"reset\"}")]
    [InlineData("{\"action\":0}")]
    public void Bad_config_recovery_payload_is_rejected(string payload)
    {
        Assert.Equal("configRecovery", Rejected(Message("configRecovery", payload)).Type);
    }

    [Fact]
    public void The_intents_of_the_learning_carry_their_values()
    {
        var start = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("startLearning", "{\"function\":\"home\"}"), Origin));
        var decide = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("decideLearning", "{\"learnId\":3,\"keep\":true}"), Origin));

        Assert.Equal(new StartLearning(ActionKind.Home), start.Intent);
        Assert.Equal(new DecideLearning(3, true), decide.Intent);
    }

    [Theory]
    [InlineData("startLearning", "{\"function\":\"pointerToggle\"}")]
    [InlineData("startLearning", "{}")]
    [InlineData("decideLearning", "{\"learnId\":\"3\",\"keep\":true}")]
    [InlineData("learning", "{}")]
    public void A_bad_message_of_the_learning_is_rejected(string type, string payload)
    {
        Assert.Equal(type, Rejected(Message(type, payload)).Type);
    }

    [Fact]
    public void Launch_intent_carries_app_id()
    {
        var accepted = Assert.IsType<ShellMessage.IntentAccepted>(
            Gate.Evaluate(Message("launchApp", "{\"appId\":\"netflix\"}"), Origin));

        Assert.Equal(new LaunchApp("netflix"), accepted.Intent);
    }

    [Theory]
    [InlineData("http://evil.example/")]
    [InlineData("http://localhost:5174/")]
    [InlineData("https://localhost:5173/")]
    [InlineData("http://localhost:5173.evil.example/")]
    [InlineData("http://localhost.evil.example:5173/")]
    [InlineData("not a uri")]
    [InlineData("")]
    [InlineData(null)]
    public void Foreign_or_unreadable_origin_is_rejected_for_any_type(string? source)
    {
        Assert.Equal("ready", Rejected(Message("ready"), source).Type);
        Assert.Equal("launchApp", Rejected(Message("launchApp", "{\"appId\":\"netflix\"}"), source).Type);
    }

    [Theory]
    [InlineData("snapshot")]
    [InlineData("action")]
    [InlineData("showShell")]
    [InlineData("nope")]
    public void Types_other_than_ready_and_intents_are_rejected(string type)
    {
        var rejected = Rejected(Message(type, "{\"appId\":\"netflix\"}"));

        Assert.Equal(type, rejected.Type);
        Assert.Equal(1, rejected.V);
    }

    [Fact]
    public void Wrong_version_is_rejected()
    {
        Assert.Equal(2, Rejected(Message("ready", v: 2)).V);
        Assert.Equal(2, Rejected(Message("launchApp", "{\"appId\":\"x\"}", v: 2)).V);
    }

    [Theory]
    [InlineData("{\"appId\":\"\"}")]
    [InlineData("{\"appId\":null}")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("\"netflix\"")]
    [InlineData("[]")]
    [InlineData("{\"appId\":5}")]
    public void Bad_intent_payload_is_rejected(string payload)
    {
        Assert.Equal("launchApp", Rejected(Message("launchApp", payload)).Type);
    }

    [Fact]
    public void View_changed_carries_the_screen_and_the_tab()
    {
        var home = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("viewChanged", "{\"view\":\"home\",\"tab\":\"game\"}"), Origin));
        var settings = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("viewChanged", "{\"view\":\"settings\"}"), Origin));

        Assert.Equal(new ViewChanged(ShellView.Home, AppCategory.Game), home.Intent);
        Assert.Equal(new ViewChanged(ShellView.Settings), settings.Intent);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"view\":\"computer\"}")]
    [InlineData("{\"view\":0}")]
    [InlineData("{\"view\":\"home\",\"tab\":\"computers\"}")]
    [InlineData("{\"view\":\"computer\",\"hostId\":\"\"}")]
    public void Bad_view_changed_payload_is_rejected(string payload)
    {
        Assert.Equal("viewChanged", Rejected(Message("viewChanged", payload)).Type);
    }

    [Fact]
    public void The_intents_of_the_screen_of_a_computer_are_accepted()
    {
        var screen = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("viewChanged", "{\"view\":\"computer\",\"hostId\":\"host-a\"}"), Origin));
        var refresh = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("refreshHosts", "{\"hostId\":\"host-a\"}"), Origin));
        var open = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("openMoonlight", "{}"), Origin));

        Assert.Equal(new ViewChanged(ShellView.Computer, HostId: "host-a"), screen.Intent);
        Assert.Equal(new RefreshHosts("host-a"), refresh.Intent);
        Assert.Equal(new OpenMoonlight(), open.Intent);
    }

    // A refreshHosts without a computer is the whole list of the Moonlight section (ticket 3.8).
    [Fact]
    public void The_intents_of_the_Moonlight_section_are_accepted()
    {
        var refresh = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("refreshHosts", "{}"), Origin));
        var link = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("openLink", "{\"link\":\"moonlightDownload\"}"), Origin));

        Assert.Equal(new RefreshHosts(), refresh.Intent);
        Assert.Equal(new OpenLink(ShellLink.MoonlightDownload), link.Intent);
    }

    [Fact]
    public void A_launch_of_a_game_is_accepted_with_a_game_and_without_it()
    {
        var game = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("launchGame", "{\"requestId\":\"g1\",\"hostId\":\"host-a\",\"gameId\":2}"), Origin));
        var back = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("launchGame", "{\"requestId\":\"g2\",\"hostId\":\"host-a\"}"), Origin));

        Assert.Equal(new LaunchGame("g1", "host-a", 2), game.Intent);
        Assert.Equal(new LaunchGame("g2", "host-a"), back.Intent);
    }

    [Theory]
    [InlineData("{\"requestId\":\"\",\"hostId\":\"host-a\",\"gameId\":2}")]
    [InlineData("{\"requestId\":\"g1\",\"hostId\":\"\",\"gameId\":2}")]
    [InlineData("{\"requestId\":\"g1\",\"gameId\":2}")]
    public void A_launch_of_a_game_without_its_ids_is_rejected(string payload)
    {
        Assert.Equal("launchGame", Rejected(Message("launchGame", payload)).Type);
    }

    [Fact]
    public void The_end_and_the_disconnect_of_a_game_and_replaceRunning_are_accepted()
    {
        var end = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("endGame", "{\"requestId\":\"e1\",\"hostId\":\"host-a\",\"gameId\":2}"), Origin));
        var disconnect = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("disconnectGame", "{\"requestId\":\"d1\",\"hostId\":\"host-a\"}"), Origin));
        var replace = Assert.IsType<ShellMessage.IntentAccepted>(Gate.Evaluate(Message("launchGame", "{\"requestId\":\"g1\",\"hostId\":\"host-a\",\"gameId\":2,\"replaceRunning\":true}"), Origin));

        Assert.Equal(new EndGame("e1", "host-a", 2), end.Intent);
        Assert.Equal(new DisconnectGame("d1", "host-a"), disconnect.Intent);
        Assert.Equal(new LaunchGame("g1", "host-a", 2, ReplaceRunning: true), replace.Intent);
    }

    [Theory]
    [InlineData("endGame", "{\"requestId\":\"\",\"hostId\":\"host-a\",\"gameId\":2}")]
    [InlineData("endGame", "{\"requestId\":\"e1\",\"hostId\":\"\",\"gameId\":2}")]
    [InlineData("disconnectGame", "{\"requestId\":\"\",\"hostId\":\"host-a\"}")]
    [InlineData("disconnectGame", "{\"requestId\":\"d1\"}")]
    public void An_end_or_a_disconnect_without_its_ids_is_rejected(string type, string payload)
    {
        Assert.Equal(type, Rejected(Message(type, payload)).Type);
    }

    [Theory]
    [InlineData("openLink", "{\"link\":\"https://kino.example\"}")]
    [InlineData("refreshHosts", "{\"hostId\":\"\"}")]
    [InlineData("openMoonlight", "null")]
    public void Bad_intents_of_the_screen_of_a_computer_are_rejected(string type, string payload)
    {
        Assert.Equal(type, Rejected(Message(type, payload)).Type);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"v\":1,\"type\":\"ready\"}")]
    public void Bad_json_is_rejected(string json)
    {
        Assert.IsType<ShellMessage.Rejected>(Gate.Evaluate(json, Origin));
    }
}
