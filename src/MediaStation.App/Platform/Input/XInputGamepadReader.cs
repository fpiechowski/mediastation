using Windows.Win32;

namespace MediaStation.App.Platform.Input;

/// <summary>The production XInput read of <see cref="GamepadPoller"/>: pad index 0, Win32 result plus button mask.</summary>
internal static class XInputGamepadReader
{
    internal static (uint Result, ushort Buttons) Read()
    {
        var result = PInvoke.XInputGetState(dwUserIndex: 0, out var state);
        return (result, (ushort)state.Gamepad.wButtons);
    }
}
