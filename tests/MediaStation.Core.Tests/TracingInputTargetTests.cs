using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Diagnostic trace of the input (<c>MS_INPUT_TRACE=1</c>, ticket 8.13): the entries <c>keyEnter</c>, <c>keyTrace</c> and <c>hidTrace</c> name the keys of the
/// D-pad, so they stay silent in the <c>osk</c> mode; in any other mode they are as before, and the decision of the inner target is never changed.
/// </summary>
public class TracingInputTargetTests
{
    private static readonly InputDecision Pass = new(false, []);

    private sealed class StubTarget : IInputTarget
    {
        public Exception? Throw { get; init; }

        public int Calls { get; private set; }

        public DateTimeOffset? NextDeadline => null;

        public InputDecision OnKey(KeyStroke key)
        {
            Calls++;
            return Throw is null ? new InputDecision(true, [new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Keyboard, 1)]) : throw Throw;
        }

        public InputDecision OnGamepad(GamepadSnapshot snapshot) => Pass;

        public InputDecision OnHidConsumer(HidConsumerReport report)
        {
            Calls++;
            return Pass;
        }

        public InputDecision OnPointer(PointerStroke pointer, ScreenRectangle? clip) => Pass;

        public void OnRawKeyboard(RawKeyboardInput input)
        {
        }

        public InputDecision OnTimer(DateTimeOffset now) => Pass;

        public bool Silent { get; init; }

        public int Resets { get; private set; }

        public bool IsKeyboardHoldSilent(DateTimeOffset now) => Silent;

        public void ResetHookState() => Resets++;
    }

    private static InputRoutingState RoutingIn(InputMode mode)
    {
        var routing = new InputRoutingState();
        Assert.True(routing.Apply(new SetInputRouting(1, mode, mode == InputMode.App ? AppType.Web : null, PointerPolicy.Blocked, 1)));
        return routing;
    }

    private static readonly KeyStroke Key = new(0x28, KeyTransition.Down, Injected: false, TimeMs: 5);

    private static readonly HidConsumerReport Report = new(@"\\?\hid#vid_1915", 5, 0x000C, 0x0042);

    [Theory]
    [InlineData(InputMode.Osk)]
    [InlineData(InputMode.Learning)]
    public void In_osk_and_learning_mode_a_key_and_a_hid_report_leave_no_entry_and_the_decision_is_the_inner_one(InputMode mode)
    {
        var log = new RecordingLog();
        var inner = new StubTarget();
        var target = new TracingInputTarget(inner, log, RoutingIn(mode));

        var key = target.OnKey(Key);
        var hid = target.OnHidConsumer(Report);

        Assert.Empty(log.Entries);
        Assert.True(key.Swallow);
        Assert.Single(key.Actions);
        Assert.False(hid.Swallow);
        Assert.Equal(2, inner.Calls);
    }

    [Theory]
    [InlineData(InputMode.Shell)]
    [InlineData(InputMode.Osk)]
    public void The_hook_watchdog_members_are_forwarded_to_the_inner_target_in_every_mode_and_leave_no_entry(InputMode mode)
    {
        // DW-6: under MS_INPUT_TRACE=1 the hub gets this wrapper, so the watchdog must see the same answers and resets as without it.
        var log = new RecordingLog();
        var inner = new StubTarget { Silent = true };
        var target = new TracingInputTarget(inner, log, RoutingIn(mode));

        Assert.True(target.IsKeyboardHoldSilent(DateTimeOffset.UnixEpoch));
        target.ResetHookState();

        Assert.Equal(1, inner.Resets);
        Assert.Empty(log.Entries);
        Assert.False(new TracingInputTarget(new StubTarget(), log, RoutingIn(mode)).IsKeyboardHoldSilent(DateTimeOffset.UnixEpoch));
    }

    [Theory]
    [InlineData(InputMode.Shell)]
    [InlineData(InputMode.App)]
    public void Outside_osk_mode_the_trace_entries_are_as_before(InputMode mode)
    {
        var log = new RecordingLog();
        var target = new TracingInputTarget(new StubTarget(), log, RoutingIn(mode));

        target.OnKey(Key);
        target.OnHidConsumer(Report);

        Assert.Equal(["keyEnter", "keyTrace", "hidTrace"], log.Messages());
        var entries = log.Entries;
        Assert.Equal(["vk", "transition"], entries[0].Data!.Keys.ToArray());
        Assert.Equal(["us", "vk", "transition", "injected", "swallow", "actions"], entries[1].Data!.Keys.ToArray());
        Assert.Equal(["usagePage", "usage"], entries[2].Data!.Keys.ToArray());
    }

    [Fact]
    public void A_failure_of_the_inner_target_in_osk_mode_is_logged_without_a_key_code_and_rethrown()
    {
        var log = new RecordingLog();
        var target = new TracingInputTarget(new StubTarget { Throw = new InvalidOperationException("policy") }, log, RoutingIn(InputMode.Osk));

        Assert.Throws<InvalidOperationException>(() => target.OnKey(Key));

        var entry = Assert.Single(log.Entries);
        Assert.Equal("keyTraceFailed", entry.Msg);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.DoesNotContain("vk", entry.Data?.Keys ?? []);
    }

    [Fact]
    public void The_mode_is_read_at_the_event_so_the_trace_returns_after_the_panel_closes()
    {
        var log = new RecordingLog();
        var routing = RoutingIn(InputMode.Osk);
        var target = new TracingInputTarget(new StubTarget(), log, routing);

        target.OnKey(Key);
        Assert.True(routing.Apply(new SetInputRouting(2, InputMode.Shell, null, PointerPolicy.Blocked, 2)));
        target.OnKey(Key);

        Assert.Equal(["keyEnter", "keyTrace"], log.Messages());
    }
}
