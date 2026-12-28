using System;
using System.Collections.Generic;
using System.Globalization;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Input;

/// <summary>
/// The effective input map of the keys and of the HID buttons (AD-28), built from three layers: the base map in code, then <c>input.json</c>
/// (<see cref="BaseInputMap.Effective"/>), then the learned buttons. A lower layer always wins: a learned entry only adds a code (E04-REQ-05).
/// </summary>
public sealed class InputMap
{
    /// <summary>The page of the Consumer usages, the only HID page with a function.</summary>
    public const int ConsumerUsagePage = 0x0C;

    private readonly Dictionary<int, ActionKind> _keys;
    private readonly Dictionary<string, Dictionary<int, ActionKind>> _deviceHid = new(StringComparer.Ordinal);
    private readonly Dictionary<int, ActionKind> _learnedHid = [];

    private InputMap(InputConfig input, IReadOnlyList<LearnedButton> learned)
    {
        Learned = learned;
        _keys = new Dictionary<int, ActionKind>(BaseInputMap.Effective(input));

        foreach (var device in input.Devices)
        {
            if (device is not { Source: ActionSource.Remote, Hid: { } hid }
                || string.IsNullOrWhiteSpace(device.Signature)
                || device.Signature == InputDevice.WildcardSignature)
            {
                continue;
            }

            foreach (var (key, kind) in hid)
            {
                if (kind == ActionKind.Keyboard && TryParseHidKey(key, out var page, out var usage) && page == ConsumerUsagePage)
                {
                    if (!_deviceHid.TryGetValue(device.Signature, out var usages))
                    {
                        _deviceHid[device.Signature] = usages = [];
                    }

                    usages[usage] = kind;
                }
            }
        }

        foreach (var button in learned)
        {
            if (button.Source == ButtonSource.Key)
            {
                _keys.TryAdd(button.Code, button.Function);
            }
            else
            {
                _learnedHid.TryAdd(button.Code, button.Function);
            }
        }
    }

    /// <summary>The learned layer that this map was built with.</summary>
    public IReadOnlyList<LearnedButton> Learned { get; }

    public static InputMap Compose(InputConfig input, IReadOnlyList<LearnedButton> learned)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(learned);

        return new InputMap(input, learned);
    }

    public bool TryGetKey(int virtualKey, out ActionKind kind) => _keys.TryGetValue(virtualKey, out kind);

    /// <summary>
    /// The function of a Consumer usage of one device: the entry of <c>input.json</c> of <paramref name="signature"/>, else the learned entry, which is for
    /// every device. <paramref name="signature"/> is <c>null</c> for a device that <c>input.json</c> does not name.
    /// </summary>
    public bool TryGetHid(string? signature, int usage, out ActionKind kind)
    {
        if (signature is not null && _deviceHid.TryGetValue(signature, out var usages) && usages.TryGetValue(usage, out kind))
        {
            return true;
        }

        return _learnedHid.TryGetValue(usage, out kind);
    }

    /// <summary>
    /// The function that a lower layer or a learned entry gives the code, when the code cannot get <paramref name="function"/> (AD-28). <c>null</c> means that
    /// the code can get it. A usage that <c>input.json</c> gives one device cannot get another function; it can get the same function for another device.
    /// </summary>
    public ActionKind? HolderOf(ButtonSource source, int code, ActionKind function)
    {
        if (source == ButtonSource.Key)
        {
            return _keys.TryGetValue(code, out var held) && held != function ? held : null;
        }

        foreach (var usages in _deviceHid.Values)
        {
            if (usages.TryGetValue(code, out var given) && given != function)
            {
                return given;
            }
        }

        return _learnedHid.TryGetValue(code, out var learned) && learned != function ? learned : null;
    }

    /// <summary>
    /// Whether the learned entry changes what <c>input.json</c> says for its code (E04-REQ-06): a usage that the file gives one device only, and that the
    /// entry gives every device. A key that the file maps keeps the file's function, so it changes nothing.
    /// </summary>
    public static bool Overrides(InputConfig input, LearnedButton button)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(button);

        return button.Source == ButtonSource.Hid && Compose(input, []).IsDeviceUsage(button.Code);
    }

    private bool IsDeviceUsage(int usage)
    {
        foreach (var usages in _deviceHid.Values)
        {
            if (usages.ContainsKey(usage))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The key of the <c>hid</c> section: <c>0x&lt;page&gt;:0x&lt;usage&gt;</c> (1 to 4 hex digits), as in the validation.</summary>
    private static bool TryParseHidKey(string key, out int page, out int usage)
    {
        page = 0;
        usage = 0;
        var separator = key.IndexOf(':', StringComparison.Ordinal);
        return separator > 0
            && TryParseHex(key.AsSpan(0, separator), out page)
            && TryParseHex(key.AsSpan(separator + 1), out usage);
    }

    private static bool TryParseHex(ReadOnlySpan<char> text, out int value)
    {
        value = 0;
        return text.Length is >= 3 and <= 6
            && text.StartsWith("0x", StringComparison.Ordinal)
            && int.TryParse(text[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }
}
