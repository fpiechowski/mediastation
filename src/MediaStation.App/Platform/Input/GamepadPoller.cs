using MediaStation.Core.Config;
using MediaStation.Core.Input;
namespace MediaStation.App.Platform.Input;

/// <summary>
/// XInput polling of <see cref="InputHub"/> (pad index 0) on the Input thread. It keeps the last button state and
/// hands each new snapshot to the hub's delivery callback; failures go through the hub's report delegate. The hub
/// owns the poll timer; this type only reads XInput. The read itself is a delegate (<c>(Result, Buttons)</c>) and the
/// Win32 constants are plain numbers, so the file links into MediaStation.Core.Tests without CsWin32 (DW-224); the
/// production read is <see cref="XInputGamepadReader"/>.
/// </summary>
internal sealed class GamepadPoller
{
    /// <summary><c>ERROR_SUCCESS</c> returned by XInput for a pad that answered.</summary>
    private const uint ErrorSuccess = 0;

    /// <summary><c>ERROR_DEVICE_NOT_CONNECTED</c> (1167) returned by XInput when no pad is connected.</summary>
    private const uint ErrorDeviceNotConnected = 1167;

    private readonly global::System.Action<string, int?> _report;
    private readonly global::System.Action<long, IReadOnlyList<GamepadButton>, bool> _deliver;
    private readonly global::System.Func<(uint Result, ushort Buttons)> _read;
    private readonly List<GamepadButton> _gamepadButtons = [];
    private ushort _gamepadState;
    private bool _gamepadPolled;
    private bool _gamepadFaulted;

    /// <param name="report">The hub's failure report (operation, Win32 error code).</param>
    /// <param name="deliver">The hub's snapshot delivery (time, buttons, available).</param>
    /// <param name="read">One XInput read of pad 0: the Win32 result code and the button mask (may throw).</param>
    internal GamepadPoller(
        global::System.Action<string, int?> report,
        global::System.Action<long, IReadOnlyList<GamepadButton>, bool> deliver,
        global::System.Func<(uint Result, ushort Buttons)> read)
    {
        _report = report;
        _deliver = deliver;
        _read = read;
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
        var (result, mask) = _read();
        if (result == ErrorSuccess)
        {
            _gamepadFaulted = false;
            buttons = mask;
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
    /// Buduje migawkę przycisków z bitmaski <c>XINPUT_GAMEPAD</c> (wartości <c>XINPUT_GAMEPAD_*</c> z xinput.h) w kolejności <see cref="GamepadButton"/>; lista
    /// jest wielokrotnego użytku, bo <see cref="IInputTarget.OnGamepad"/> czyta ją synchronicznie.
    /// </summary>
    private void BuildGamepadButtons(ushort buttons)
    {
        _gamepadButtons.Clear();
        AddGamepadButton(buttons, 0x0001, GamepadButton.DpadUp);
        AddGamepadButton(buttons, 0x0002, GamepadButton.DpadDown);
        AddGamepadButton(buttons, 0x0004, GamepadButton.DpadLeft);
        AddGamepadButton(buttons, 0x0008, GamepadButton.DpadRight);
        AddGamepadButton(buttons, 0x0010, GamepadButton.Start);
        AddGamepadButton(buttons, 0x0020, GamepadButton.Back);
        AddGamepadButton(buttons, 0x0040, GamepadButton.LeftThumb);
        AddGamepadButton(buttons, 0x0080, GamepadButton.RightThumb);
        AddGamepadButton(buttons, 0x0100, GamepadButton.LeftShoulder);
        AddGamepadButton(buttons, 0x0200, GamepadButton.RightShoulder);
        AddGamepadButton(buttons, 0x1000, GamepadButton.A);
        AddGamepadButton(buttons, 0x2000, GamepadButton.B);
        AddGamepadButton(buttons, 0x4000, GamepadButton.X);
        AddGamepadButton(buttons, 0x8000, GamepadButton.Y);
    }

    private void AddGamepadButton(ushort buttons, ushort flag, GamepadButton button)
    {
        if ((buttons & flag) != 0)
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
