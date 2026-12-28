using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>The three layers of the input map (AD-28): a lower layer always wins, a learned entry only adds a code (E04-REQ-05).</summary>
public class InputMapTests
{
    private static InputConfig Input() => new(
        [
            new InputDevice("VID_1915&PID_1025", ActionSource.Remote, new Dictionary<string, ActionKind> { ["0xB3"] = ActionKind.Keyboard })
            {
                Hid = new Dictionary<string, ActionKind> { ["0x000C:0x00CF"] = ActionKind.Keyboard },
            },
        ],
        []);

    private static LearnedButton Key(ActionKind function, int code) => new(function, ButtonSource.Key, code);

    private static LearnedButton Hid(ActionKind function, int usage) => new(function, ButtonSource.Hid, usage);

    [Fact]
    public void A_learned_key_adds_its_code_and_never_changes_a_lower_layer()
    {
        var map = InputMap.Compose(Input(), [Key(ActionKind.Ok, 0xB0), Key(ActionKind.Ok, 0x1B), Key(ActionKind.Up, 0xB3)]);

        Assert.True(map.TryGetKey(0xB0, out var added));
        Assert.Equal(ActionKind.Ok, added);
        // Esc is Back in the base map, and input.json gives B3 to Keyboard.
        Assert.True(map.TryGetKey(0x1B, out var fromBase));
        Assert.True(map.TryGetKey(0xB3, out var fromFile));
        Assert.Equal((ActionKind.Back, ActionKind.Keyboard), (fromBase, fromFile));
    }

    [Fact]
    public void A_learned_usage_counts_for_every_device_and_the_file_wins_for_its_device()
    {
        var map = InputMap.Compose(Input(), [Hid(ActionKind.Ok, 0xCF), Hid(ActionKind.Home, 0x40)]);

        Assert.True(map.TryGetHid("VID_1915&PID_1025", 0xCF, out var ofDevice));
        Assert.True(map.TryGetHid(null, 0xCF, out var ofOther));
        Assert.True(map.TryGetHid("VID_1915&PID_1025", 0x40, out var learned));
        Assert.Equal((ActionKind.Keyboard, ActionKind.Ok, ActionKind.Home), (ofDevice, ofOther, learned));
        Assert.False(map.TryGetHid(null, 0x41, out _));
    }

    [Theory]
    [InlineData(ButtonSource.Key, 0x26, ActionKind.Ok, ActionKind.Up)]
    [InlineData(ButtonSource.Key, 0x26, ActionKind.Up, null)]
    [InlineData(ButtonSource.Key, 0xB1, ActionKind.Ok, null)]
    [InlineData(ButtonSource.Hid, 0xCF, ActionKind.Ok, ActionKind.Keyboard)]
    [InlineData(ButtonSource.Hid, 0xCF, ActionKind.Keyboard, null)]
    [InlineData(ButtonSource.Hid, 0x40, ActionKind.Ok, ActionKind.Home)]
    [InlineData(ButtonSource.Hid, 0x41, ActionKind.Ok, null)]
    public void HolderOf_names_the_function_that_keeps_a_code_from_another_one(ButtonSource source, int code, ActionKind function, ActionKind? holder)
    {
        var map = InputMap.Compose(Input(), [Hid(ActionKind.Home, 0x40)]);

        Assert.Equal(holder, map.HolderOf(source, code, function));
    }

    [Theory]
    [InlineData(ButtonSource.Hid, 0xCF, true)]
    [InlineData(ButtonSource.Hid, 0x40, false)]
    [InlineData(ButtonSource.Key, 0xB3, false)]
    public void Only_a_usage_that_input_json_gives_one_device_is_overridden(ButtonSource source, int code, bool expected)
    {
        Assert.Equal(expected, InputMap.Overrides(Input(), new LearnedButton(ActionKind.Keyboard, source, code)));
    }

    [Fact]
    public void The_state_starts_with_its_buttons_and_swaps_the_whole_map()
    {
        var state = new InputMapState(Input(), [Key(ActionKind.Ok, 0xB0)]);
        var first = state.Current;
        Assert.True(first.TryGetKey(0xB0, out _));

        state.Apply(new SetInputMap(1) { Learned = [Key(ActionKind.Up, 0xB1)] });

        Assert.False(state.Current.TryGetKey(0xB0, out _));
        Assert.True(state.Current.TryGetKey(0xB1, out var added));
        Assert.Equal(ActionKind.Up, added);
        // The old map that a thread holds does not change under it.
        Assert.True(first.TryGetKey(0xB0, out _));
    }

    [Fact]
    public void No_text_of_a_button_or_of_its_command_has_the_code()
    {
        var button = Key(ActionKind.Ok, 0xB1);
        var command = new SetInputMap(3) { Learned = [button] };

        Assert.Equal("LearnedButton { Function = Ok, Source = Key }", button.ToString());
        Assert.DoesNotContain("177", command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("B1", command.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
