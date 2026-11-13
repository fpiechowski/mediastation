using MediaStation.Core.Config;
using MediaStation.Core.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.XboxController;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// XInput polling of <see cref="InputHub"/> (pad index 0) on the Input thread. It keeps the last button state and
/// hands each new snapshot to the hub's delivery callback; failures go through the hub's report delegate. The hub
/// owns the poll timer; this type only reads XInput.
/// </summary>
internal sealed class GamepadPoller
{
    /// <summary><c>ERROR_DEVICE_NOT_CONNECTED</c> zwracane przez XInput, gdy pad nie jest podłączony.</summary>
    private const uint ErrorDeviceNotConnected = (uint)WIN32_ERROR.ERROR_DEVICE_NOT_CONNECTED;

    private readonly global::System.Action<string, int?> _report;
    private readonly global::System.Action<long, IReadOnlyList<GamepadButton>, bool> _deliver;
    private readonly List<GamepadButton> _gamepadButtons = [];
    private ushort _gamepadState;
    private bool _gamepadPolled;
    private bool _gamepadFaulted;

    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    /// <param name="deliver">The hub's snapshot delivery (time, buttons, available).</param>
    internal GamepadPoller(
        global::System.Action<string, int?> report,
        global::System.Action<long, IReadOnlyList<GamepadButton>, bool> deliver)
    {
        _report = report;
        _deliver = deliver;
    }

    /// <summary>
    /// Polling XInput na wątku Input: migawka powstaje tylko przy zmianie stanu, więc powtarzany odczyt nic nie daje,
    /// a brak pada albo błąd XInput daje jedną migawkę oznaczoną jako niedostępna (zwolnienie trzymań bez Actions).
    /// Porażka inna niż brak urządzenia daje jeden wpis <c>inputHubError {operation: gamepad}</c> na przejście
    /// w błąd, nigdy wpis na poll.
    /// </summary>
    internal void PollGamepad()
    {
        ushort buttons;
        try
        {
            if (!TryReadGamepad(out buttons))
            {
                MarkGamepadUnavailable();
                return;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Zły odczyt pada nie może wywrócić pętli komunikatów ani zatrzymać klawiatury.
            if (!_gamepadFaulted)
            {
                _gamepadFaulted = true;
                _report(InputHubOperations.Gamepad, null);
            }

            MarkGamepadUnavailable();
            return;
        }

        if (_gamepadPolled && buttons == _gamepadState)
        {
            return;
        }

        _gamepadPolled = true;
        _gamepadState = buttons;
        BuildGamepadButtons(buttons);
        _deliver(Environment.TickCount64, _gamepadButtons, true);
    }

    /// <summary>
    /// Jeden odczyt XInput: sukces zwraca bitmaskę przycisków, a brak pada albo błąd — <c>false</c>.
    /// Porażka inna niż <c>ERROR_DEVICE_NOT_CONNECTED</c> daje jeden wpis na przejście w błąd.
    /// </summary>
    private bool TryReadGamepad(out ushort buttons)
    {
        buttons = 0;
        var result = PInvoke.XInputGetState(dwUserIndex: 0, out var state);
        if (result == (uint)WIN32_ERROR.ERROR_SUCCESS)
        {
            _gamepadFaulted = false;
            buttons = (ushort)state.Gamepad.wButtons;
            return true;
        }

        if (result == ErrorDeviceNotConnected)
        {
            // Odpięcie i ponowne podpięcie kończy poprzedni błąd, więc następny fault znów jest nowym przejściem.
            _gamepadFaulted = false;
            return false;
        }

        if (!_gamepadFaulted)
        {
            _gamepadFaulted = true;
            _report(InputHubOperations.Gamepad, (int)result);
        }

        return false;
    }

    /// <summary>
    /// Buduje migawkę przycisków z bitmaski <c>XINPUT_GAMEPAD</c> w kolejności <see cref="GamepadButton"/>; lista
    /// jest wielokrotnego użytku, bo <see cref="IInputTarget.OnGamepad"/> czyta ją synchronicznie.
    /// </summary>
    private void BuildGamepadButtons(ushort buttons)
    {
        _gamepadButtons.Clear();
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_UP, GamepadButton.DpadUp);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_DOWN, GamepadButton.DpadDown);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_LEFT, GamepadButton.DpadLeft);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_DPAD_RIGHT, GamepadButton.DpadRight);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_START, GamepadButton.Start);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_BACK, GamepadButton.Back);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_LEFT_THUMB, GamepadButton.LeftThumb);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_RIGHT_THUMB, GamepadButton.RightThumb);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_LEFT_SHOULDER, GamepadButton.LeftShoulder);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_RIGHT_SHOULDER, GamepadButton.RightShoulder);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_A, GamepadButton.A);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_B, GamepadButton.B);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_X, GamepadButton.X);
        AddGamepadButton(buttons, XINPUT_GAMEPAD_BUTTON_FLAGS.XINPUT_GAMEPAD_Y, GamepadButton.Y);
    }

    private void AddGamepadButton(ushort buttons, XINPUT_GAMEPAD_BUTTON_FLAGS flag, GamepadButton button)
    {
        if (((XINPUT_GAMEPAD_BUTTON_FLAGS)buttons & flag) != 0)
        {
            _gamepadButtons.Add(button);
        }
    }

    /// <summary>
    /// Brak pada albo błąd XInput: jedna niedostępna migawka na przejście zwalnia trzymania pada bez Actions,
    /// a kolejne pollowanie nie wysyła nic, dopóki odczyt nie wróci.
    /// </summary>
    private void MarkGamepadUnavailable()
    {
        if (!_gamepadPolled)
        {
            return;
        }

        _gamepadPolled = false;
        _gamepadState = 0;
        _deliver(Environment.TickCount64, Array.Empty<GamepadButton>(), false);
    }
}
