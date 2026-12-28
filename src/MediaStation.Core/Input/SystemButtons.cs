namespace MediaStation.Core.Input;

/// <summary>
/// The closed list of the buttons that Windows or a text field needs (AD-28): the learning cannot give them a function. One list for the policy, which lets
/// them go to Windows, and for the read of <c>preferences.json</c>, which skips an entry with one of them.
/// </summary>
public static class SystemButtons
{
    /// <summary>The usage <c>0x0223</c> (Home) and <c>0x0224</c> (Back) of the Consumer page come with a VK too, so a HID button cannot be one of them (AD-8).</summary>
    public static bool IsCollidingUsage(int usage) => usage is 0x0223 or 0x0224;

    /// <summary>
    /// Backspace, Tab, Shift, Ctrl, Alt, space, Delete, digits, letters, the Windows keys, sleep, the numeric keypad, volume, punctuation and the
    /// Unicode character key.
    /// </summary>
    public static bool IsSystemKey(int virtualKey) => virtualKey is
        0x08 or 0x09
        or (>= 0x10 and <= 0x12)
        or (>= 0xA0 and <= 0xA5)
        or 0x20 or 0x2E
        or (>= 0x30 and <= 0x39)
        or (>= 0x41 and <= 0x5A)
        or 0x5B or 0x5C or 0x5F
        or (>= 0x60 and <= 0x6F)
        or (>= 0xAD and <= 0xAF)
        or (>= 0xBA and <= 0xC0)
        or (>= 0xDB and <= 0xDF)
        or 0xE2 or 0xE7;

    /// <summary>Power, sleep, mute and volume of the Consumer page.</summary>
    public static bool IsSystemUsage(int usage) => usage is 0x30 or 0x32 or 0xE2 or 0xE9 or 0xEA;
}
