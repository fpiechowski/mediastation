using System.Text.Json.Nodes;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>The messages of a text field on the bridge (ticket 1.7; AD-26, AD-27): the gate, the order to the page, the focus and the drop before <c>ready</c>.</summary>
public class ShellTextFieldBridgeTests
{
    private static readonly string ShellUri = ShellOrigin.Uri.ToString();
    private const string ReadyJson = """{"v":1,"type":"ready","payload":null}""";

    private static ShellSnapshot Snap(long rev) => new(rev, ShellScreen.Placeholder, [], [], null, false, UpdateSnapshot.None, "", false, null);

    private sealed class FakeView : IShellView
    {
        public List<string> Events { get; } = [];

        public void PostWebMessageAsJson(string json) => Events.Add((string)JsonNode.Parse(json)!["type"]!);

        public void Focus() => Events.Add("focus");
    }

    /// <summary>A bridge whose flushes wait until the test runs them, so several messages go in one.</summary>
    private sealed class Rig
    {
        public Rig()
        {
            Bridge = new ShellBridge(Snap(0), Log, _flushes.Enqueue, static () => 100, Intents.Add);
            Bridge.Attach(View);
        }

        private readonly Queue<global::System.Action> _flushes = new();

        public ShellBridge Bridge { get; }

        public FakeView View { get; } = new();

        public RecordingLog Log { get; } = new();

        public List<Intent> Intents { get; } = [];

        public void Flush()
        {
            while (_flushes.TryDequeue(out var flush))
            {
                flush();
            }
        }

        public void Receive(string json) => Bridge.OnWebMessage(() => json, ShellUri);
    }

    [Fact]
    public void The_four_intents_of_a_field_from_the_shell_are_accepted()
    {
        var rig = new Rig();

        rig.Receive("""{"v":1,"type":"openTextField","payload":{"field":"userName"}}""");
        rig.Receive("""{"v":1,"type":"openTextField","payload":{"field":"tileTitle","appId":"plex"}}""");
        rig.Receive("""{"v":1,"type":"commitText","payload":{"showId":4,"changeId":"s1","field":"userName","value":"Ala"}}""");
        rig.Receive("""{"v":1,"type":"cancelText","payload":{"showId":4}}""");
        rig.Receive("""{"v":1,"type":"textTyped","payload":{"showId":4}}""");

        Assert.Equal(
            [
                new OpenTextField(OskTextField.UserName),
                new OpenTextField(OskTextField.TileTitle, "plex"),
                new CommitText(4, "s1", OskTextField.UserName, "Ala"),
                new CancelText(4),
                new TextTyped(4),
            ],
            rig.Intents);
    }

    [Theory]
    [InlineData("""{"showId":4,"changeId":"","field":"userName","value":"Zosia"}""")]
    [InlineData("""{"showId":"4","changeId":"s1","field":"userName","value":"Zosia"}""")]
    [InlineData("""{"showId":4,"changeId":"s1","field":"password","value":"Zosia"}""")]
    [InlineData("""{"showId":4,"changeId":"s1","field":"userName","value":"Zosia\uD800"}""")]
    public void A_bad_commit_is_rejected_with_no_value_in_the_log(string payload)
    {
        var rig = new Rig();

        rig.Receive("""{"v":1,"type":"commitText","payload":""" + payload + "}");

        Assert.Empty(rig.Intents);
        var entry = Assert.Single(rig.Log.Entries, entry => entry.Msg == "bridgeMessageRejected");
        Assert.Equal("commitText", entry.Data!["type"]);
        Assert.DoesNotContain("Zosia", string.Join(' ', entry.Data.Values));
    }

    [Fact]
    public void The_messages_of_a_field_go_after_the_results_and_before_the_actions_in_their_order()
    {
        var rig = new Rig();
        rig.Receive(ReadyJson);
        rig.View.Events.Clear();

        rig.Bridge.PublishAction(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Keyboard, 100));
        rig.Bridge.PublishText(new TextOpen(4, OskTextField.UserName));
        rig.Bridge.InsertShellText(4, "a");
        rig.Bridge.EraseShellText(4);
        rig.Bridge.PublishText(new TextFinish(4));
        rig.Bridge.PublishSettingResult(new SettingResult("s1", true, null, null));
        rig.Bridge.PublishText(new TextResult(4, true, null));
        rig.Bridge.PublishText(new TextClose(4, TextCloseReason.Accepted));
        rig.Flush();

        // The window gets the keyboard focus before the page gets textOpen.
        Assert.Equal(["settingResult", "focus", "textOpen", "textInsert", "textDelete", "textFinish", "textResult", "textClose", "action"], rig.View.Events);
    }

    [Fact]
    public void A_message_before_ready_is_dropped_with_an_entry_without_its_text()
    {
        var rig = new Rig();

        rig.Bridge.InsertShellText(4, "Z");
        rig.Flush();

        Assert.Empty(rig.View.Events);
        var dropped = Assert.Single(rig.Log.Entries, entry => entry.Msg == "shellTextDropped");
        Assert.Equal(("textInsert", 4L), ((string)dropped.Data!["type"]!, (long)dropped.Data["showId"]!));
        Assert.Equal(3, dropped.Data.Count);
        rig.Receive(ReadyJson);
        rig.Flush();
        Assert.Equal(["snapshot"], rig.View.Events);
    }
}
