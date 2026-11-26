using System.Text.Json;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Adapter tylko-log wejścia (AD-13): jedno <c>action {kind, phase, source}</c> na Action i jedno
/// <c>inputHubError {operation[, errorCode]}</c> na porażkę — bez <c>tsMono</c> i bez surowych kodów
/// (<c>vk</c>, <c>scan</c>, <c>usage</c>) w całej linii logu.
/// </summary>
public class LogActionSinkTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Every_delivered_action_yields_one_entry_with_kind_phase_and_source()
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log);

        sink.Deliver(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Keyboard, 1234));
        sink.Deliver(new Action(ActionKind.Home, ActionPhase.Long, ActionSource.Remote, 5678));

        var entries = log.Entries;
        Assert.Equal(2, entries.Count);
        Assert.All(entries, entry =>
        {
            Assert.Equal(LogLevel.Info, entry.Level);
            Assert.Equal(LogActionSink.Src, entry.Src);
            Assert.Equal("action", entry.Msg);
            Assert.Equal(["kind", "phase", "source"], entry.Data!.Keys.ToArray());
        });

        Assert.Equal(ActionKind.Ok, entries[0].Data!["kind"]);
        Assert.Equal(ActionPhase.Press, entries[0].Data!["phase"]);
        Assert.Equal(ActionSource.Keyboard, entries[0].Data!["source"]);
        Assert.Equal(ActionKind.Home, entries[1].Data!["kind"]);
        Assert.Equal(ActionPhase.Long, entries[1].Data!["phase"]);
        Assert.Equal(ActionSource.Remote, entries[1].Data!["source"]);

        var data = FormatData(entries[0]);
        Assert.Equal(["kind", "phase", "source"], data.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("ok", data.GetProperty("kind").GetString());
        Assert.Equal("press", data.GetProperty("phase").GetString());
        Assert.Equal("keyboard", data.GetProperty("source").GetString());
    }

    private static InputRoutingState RoutingIn(InputMode mode)
    {
        var routing = new InputRoutingState();
        Assert.True(routing.Apply(new SetInputRouting(1, mode, mode == InputMode.App ? AppType.Web : null, PointerPolicy.Blocked, 1)));
        return routing;
    }

    public static TheoryData<ActionKind, ActionPhase, ActionSource> PanelActionsInAnyForm()
    {
        var data = new TheoryData<ActionKind, ActionPhase, ActionSource>();
        foreach (var kind in new[] { ActionKind.Up, ActionKind.Down, ActionKind.Left, ActionKind.Right, ActionKind.Ok, ActionKind.Back })
        {
            foreach (var phase in Enum.GetValues<ActionPhase>())
            {
                foreach (var source in Enum.GetValues<ActionSource>())
                {
                    data.Add(kind, phase, source);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(PanelActionsInAnyForm))]
    public void A_panel_action_in_osk_mode_leaves_no_entry(ActionKind kind, ActionPhase phase, ActionSource source)
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log, RoutingIn(InputMode.Osk));

        sink.Deliver(new Action(kind, phase, source, 1));

        Assert.Empty(log.Entries);
    }

    [Theory]
    [InlineData(ActionKind.Home, ActionPhase.Press, ActionSource.Remote)]
    [InlineData(ActionKind.Home, ActionPhase.Long, ActionSource.Keyboard)]
    [InlineData(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Remote)]
    [InlineData(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Gamepad)]
    public void Home_and_keyboard_in_osk_mode_keep_the_action_entry(ActionKind kind, ActionPhase phase, ActionSource source)
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log, RoutingIn(InputMode.Osk));

        sink.Deliver(new Action(kind, phase, source, 1));

        var entry = Assert.Single(log.Entries);
        Assert.Equal("action", entry.Msg);
        Assert.Equal(["kind", "phase", "source"], entry.Data!.Keys.ToArray());
        Assert.Equal(kind, entry.Data["kind"]);
        Assert.Equal(phase, entry.Data["phase"]);
        Assert.Equal(source, entry.Data["source"]);
    }

    [Theory]
    [InlineData(InputMode.Shell)]
    [InlineData(InputMode.App)]
    public void Every_action_outside_osk_mode_keeps_the_action_entry_with_the_same_keys_and_order(InputMode mode)
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log, RoutingIn(mode));
        var kinds = Enum.GetValues<ActionKind>();

        foreach (var kind in kinds)
        {
            sink.Deliver(new Action(kind, ActionPhase.Repeat, ActionSource.Remote, 1));
        }

        var entries = log.Entries;
        Assert.Equal(kinds.Length, entries.Count);
        Assert.All(entries, entry =>
        {
            Assert.Equal(LogLevel.Info, entry.Level);
            Assert.Equal(LogActionSink.Src, entry.Src);
            Assert.Equal("action", entry.Msg);
            Assert.Equal(["kind", "phase", "source"], entry.Data!.Keys.ToArray());
        });
        Assert.Equal(kinds, entries.Select(entry => (ActionKind)entry.Data!["kind"]!));
    }

    [Fact]
    public void The_mode_is_read_at_delivery_so_the_entry_returns_when_the_panel_closes()
    {
        var log = new RecordingLog();
        var routing = RoutingIn(InputMode.Osk);
        var sink = new LogActionSink(log, routing);

        sink.Deliver(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.True(routing.Apply(new SetInputRouting(2, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2)));
        sink.Deliver(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 2));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(ActionKind.Ok, entry.Data!["kind"]);
    }

    [Fact]
    public void Action_entries_carry_no_monotonic_time_and_no_raw_key_codes()
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log);

        sink.Deliver(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 987_654_321));

        var entry = Assert.Single(log.Entries);
        var line = Line(entry);
        Assert.DoesNotContain("tsMono", line);
        Assert.DoesNotContain("\"vk\"", line);
        Assert.DoesNotContain("\"scan\"", line);
        Assert.DoesNotContain("\"usage\"", line);
        Assert.DoesNotContain("987654321", line);
    }

    [Fact]
    public void Error_report_logs_operation_and_error_code()
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log);

        sink.Report(new InputHubError(InputHubOperations.RawInput, 87));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(LogActionSink.Src, entry.Src);
        Assert.Equal("inputHubError", entry.Msg);

        var data = FormatData(entry);
        Assert.Equal(["operation", "errorCode"], data.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("rawInput", data.GetProperty("operation").GetString());
        Assert.Equal(87, data.GetProperty("errorCode").GetInt32());
    }

    [Fact]
    public void Error_report_without_code_omits_the_error_code_key()
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log);

        sink.Report(new InputHubError(InputHubOperations.KeyboardHook, null));

        var entry = Assert.Single(log.Entries);
        Assert.Equal("inputHubError", entry.Msg);
        Assert.False(entry.Data!.ContainsKey("errorCode"));

        var data = FormatData(entry);
        Assert.Equal(["operation"], data.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("keyboardHook", data.GetProperty("operation").GetString());
        Assert.False(data.TryGetProperty("errorCode", out _));
    }

    [Fact]
    public void A_clip_failure_with_the_result_of_its_release_adds_the_released_field_after_the_code()
    {
        // DW-294: the result of the ClipCursor(NULL) that came with the failed clip is in the entry; a failure without a release result has no such key.
        var log = new RecordingLog();
        var sink = new LogActionSink(log);

        sink.Report(new InputHubError(InputHubOperations.ClipCursor, 5, Released: false));
        sink.Report(new InputHubError(InputHubOperations.ClipCursor, 5, Released: true));
        sink.Report(new InputHubError(InputHubOperations.ClipCursor, 5));

        Assert.Equal(["operation", "errorCode", "released"], log.Entries[0].Data!.Keys.ToArray());
        Assert.Equal(false, log.Entries[0].Data!["released"]);
        Assert.Equal(true, log.Entries[1].Data!["released"]);
        Assert.False(log.Entries[2].Data!.ContainsKey("released"));
    }

    [Theory]
    [InlineData(InputHubOperations.MouseHook)]
    [InlineData(InputHubOperations.ClipCursor)]
    public void Pointer_failure_logs_one_entry_with_only_the_operation_and_code(string operation)
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log);

        sink.Report(new InputHubError(operation, 1400));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("inputHubError", entry.Msg);
        Assert.Equal(["operation", "errorCode"], entry.Data!.Keys.ToArray());
        Assert.Equal(operation, entry.Data["operation"]);

        var line = Line(entry);
        Assert.DoesNotContain("\"vk\"", line);
        Assert.DoesNotContain("\"scan\"", line);
        Assert.DoesNotContain("\"usage\"", line);
        Assert.DoesNotContain("\"x\"", line);
        Assert.DoesNotContain("\"y\"", line);
    }

    [Fact]
    public void Mapped_enter_before_the_long_threshold_gives_exactly_one_press_entry()
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log);
        var time = new FakeTimeProvider(T0);
        var policy = Policy(time);

        Deliver(sink, policy.OnKey(new KeyStroke(0x0D, KeyTransition.Down, Injected: false, TimeMs: 1000)));
        Deliver(sink, policy.OnKey(new KeyStroke(0x0D, KeyTransition.Up, Injected: false, TimeMs: 1200)));

        var entry = Assert.Single(log.Entries);
        Assert.Equal("action", entry.Msg);
        Assert.Equal(ActionKind.Ok, entry.Data!["kind"]);
        Assert.Equal(ActionPhase.Press, entry.Data["phase"]);
        Assert.Equal(ActionSource.Keyboard, entry.Data["source"]);

        var line = Line(entry);
        Assert.DoesNotContain("\"vk\"", line);
        Assert.DoesNotContain("\"scan\"", line);
        Assert.DoesNotContain("\"usage\"", line);
    }

    [Fact]
    public void Mapped_enter_past_the_long_threshold_gives_exactly_one_long_entry_and_no_press()
    {
        var log = new RecordingLog();
        var sink = new LogActionSink(log);
        var time = new FakeTimeProvider(T0);
        var policy = Policy(time);

        Deliver(sink, policy.OnKey(new KeyStroke(0x0D, KeyTransition.Down, Injected: false, TimeMs: 1000)));
        time.Advance(TimeSpan.FromMilliseconds(600));
        Deliver(sink, policy.OnTimer(time.GetUtcNow()));
        Deliver(sink, policy.OnKey(new KeyStroke(0x0D, KeyTransition.Up, Injected: false, TimeMs: 1700)));

        var entry = Assert.Single(log.Entries);
        Assert.Equal(ActionKind.Ok, entry.Data!["kind"]);
        Assert.Equal(ActionPhase.Long, entry.Data["phase"]);
        Assert.Equal(ActionSource.Keyboard, entry.Data["source"]);
    }

    private static InputPolicy Policy(TimeProvider time) => new(
        new InputConfig(
            [new InputDevice(
                "VID_1915&PID_1025",
                ActionSource.Remote,
                new Dictionary<string, ActionKind> { ["0x0D"] = ActionKind.Ok })],
            [GamepadButton.Back, GamepadButton.Start])
        {
            Timing = new InputTiming { LongPressMs = 600 },
        },
        time,
        new InputRoutingState());

    private static void Deliver(LogActionSink sink, InputDecision decision)
    {
        foreach (var action in decision.Actions)
        {
            sink.Deliver(action);
        }
    }

    private static string Line(LogEntry entry) => JsonLinesLog.Format(T0, entry.Level, entry.Src, entry.Msg, entry.Data, null);

    private static JsonElement FormatData(LogEntry entry) => JsonDocument.Parse(Line(entry)).RootElement.GetProperty("data");
}
