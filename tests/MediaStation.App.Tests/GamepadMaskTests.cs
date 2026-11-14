using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using Windows.Win32.UI.Input.XboxController;

namespace MediaStation.App.Tests;

/// <summary>
/// The button masks of <see cref="GamepadPoller"/> are plain numbers since its XInput seam (DW-224), so the Core tests pin them against a hand-typed table.
/// This project has CsWin32, so here each mask is the SDK's <c>XINPUT_GAMEPAD_BUTTON_FLAGS</c> value: a literal mistyped in the poller and copied into the
/// Core table still fails here.
/// </summary>
public class GamepadMaskTests
{
    public static TheoryData<int, GamepadButton> SdkMasks => new()
    {
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_UP, GamepadButton.DpadUp },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_DOWN, GamepadButton.DpadDown },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_LEFT, GamepadButton.DpadLeft },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_RIGHT, GamepadButton.DpadRight },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_START, GamepadButton.Start },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_BACK, GamepadButton.Back },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_LEFT_THUMB, GamepadButton.LeftThumb },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_RIGHT_THUMB, GamepadButton.RightThumb },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_LEFT_SHOULDER, GamepadButton.LeftShoulder },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_RIGHT_SHOULDER, GamepadButton.RightShoulder },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_A, GamepadButton.A },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_B, GamepadButton.B },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_X, GamepadButton.X },
        { (int)XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_Y, GamepadButton.Y },
    };

    [Theory]
    [MemberData(nameof(SdkMasks))]
    public void Each_sdk_mask_maps_to_its_own_button(int mask, GamepadButton expected)
    {
        var snapshots = new List<GamepadButton[]>();
        var poller = new GamepadPoller((_, _) => { }, (_, buttons, _) => snapshots.Add(buttons.ToArray()), () => (0, (ushort)mask));

        poller.PollGamepad();

        var snapshot = Assert.Single(snapshots);
        Assert.Equal([expected], snapshot);
    }
}
