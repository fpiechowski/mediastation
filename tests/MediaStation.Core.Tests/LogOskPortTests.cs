using System.Text.Json;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Log-only adapter of the on-screen keyboard port (ticket 8.3): <c>oskCommand {type, cmdId, showId, targetKind, appId?, hwnd?, kind?, phase?}</c>,
/// no side effect and never any text (AD-9).
/// </summary>
public class LogOskPortTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Show_over_a_web_app_logs_the_target_kind_and_app_id_without_hwnd()
    {
        var log = new RecordingLog();

        new LogOskPort(log).Show(new ShowOsk(4, OskTarget.Web("netflix"), 2));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal(LogOskPort.Src, entry.Src);
        Assert.Equal("oskCommand", entry.Msg);
        Assert.Equal("ShowOsk", entry.Data!["type"]);
        Assert.Equal(4L, entry.Data["cmdId"]);
        Assert.Equal(2L, entry.Data["showId"]);
        Assert.Equal(OskTargetKind.Web, entry.Data["targetKind"]);
        Assert.Equal("netflix", entry.Data["appId"]);
        Assert.False(entry.Data.ContainsKey("hwnd"));
    }

    [Fact]
    public void Show_over_a_window_logs_the_hwnd_without_app_id()
    {
        var log = new RecordingLog();

        new LogOskPort(log).Show(new ShowOsk(5, OskTarget.Foreground(6699), 3));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(OskTargetKind.Foreground, entry.Data!["targetKind"]);
        Assert.Equal(6699L, entry.Data["hwnd"]);
        Assert.False(entry.Data.ContainsKey("appId"));
    }

    [Fact]
    public void Hide_logs_only_type_cmd_id_and_show_id()
    {
        var log = new RecordingLog();

        new LogOskPort(log).Hide(new HideOsk(6, 3));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(["type", "cmdId", "showId"], entry.Data!.Keys);
        Assert.Equal("HideOsk", entry.Data["type"]);
        Assert.Equal(3L, entry.Data["showId"]);
    }

    [Fact]
    public void Deliver_logs_the_kind_and_phase_of_the_action()
    {
        var log = new RecordingLog();

        new LogOskPort(log).Deliver(new SendOskAction(7, 3, new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 99)));

        var entry = Assert.Single(log.Entries);
        Assert.Equal("SendOskAction", entry.Data!["type"]);
        Assert.Equal(3L, entry.Data["showId"]);
        Assert.Equal(ActionKind.Ok, entry.Data["kind"]);
        Assert.Equal(ActionPhase.Long, entry.Data["phase"]);
        Assert.False(entry.Data.ContainsKey("targetKind"));
    }

    [Fact]
    public void Every_entry_serializes_to_json_with_only_known_non_text_fields()
    {
        var log = new RecordingLog();
        var port = new LogOskPort(log);
        port.Show(new ShowOsk(1, OskTarget.Web("netflix"), 1));
        port.Deliver(new SendOskAction(2, 1, new Action(ActionKind.Down, ActionPhase.Repeat, ActionSource.Keyboard, 5)));
        port.Hide(new HideOsk(3, 1));

        string[] allowed = ["type", "cmdId", "showId", "targetKind", "appId", "hwnd", "kind", "phase"];
        var shown = default(JsonElement);
        foreach (var entry in log.Entries)
        {
            var line = JsonLinesLog.Format(T0, entry.Level, entry.Src, entry.Msg, entry.Data, null);
            var data = JsonDocument.Parse(line).RootElement.GetProperty("data");
            Assert.All(data.EnumerateObject().Select(property => property.Name), name => Assert.Contains(name, allowed));
            if (entry.Data!["type"] is "ShowOsk")
            {
                shown = data;
            }
        }

        Assert.Equal("web", shown.GetProperty("targetKind").GetString());
    }

    [Fact]
    public void Null_command_is_rejected()
    {
        var port = new LogOskPort(new RecordingLog());

        Assert.Throws<ArgumentNullException>(() => port.Show(null!));
        Assert.Throws<ArgumentNullException>(() => port.Hide(null!));
        Assert.Throws<ArgumentNullException>(() => port.Deliver(null!));
    }
}
