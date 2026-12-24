using System;
using System.Collections.Generic;
using System.Globalization;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Input;

/// <summary>
/// The base keyboard map (AD-28, E01-REQ-15): the arrows, Enter, Esc, Home, F2 and the Back and Home keys of a browser. It always works, under
/// <c>input.json</c>, and this is the one source of these keys. The base layer of the gamepad is the default values of <see cref="InputGamepad"/>.
/// </summary>
public static class BaseInputMap
{
    /// <summary>VK code → logical key.</summary>
    public static IReadOnlyDictionary<int, ActionKind> Keys { get; } = new Dictionary<int, ActionKind>
    {
        [0x25] = ActionKind.Left,
        [0x26] = ActionKind.Up,
        [0x27] = ActionKind.Right,
        [0x28] = ActionKind.Down,
        [0x0D] = ActionKind.Ok,
        [0x1B] = ActionKind.Back,
        [0xA6] = ActionKind.Back,
        [0x24] = ActionKind.Home,
        [0xAC] = ActionKind.Home,
        [0x71] = ActionKind.Keyboard,
    };

    /// <summary>
    /// The effective keyboard map: the keys of all devices of <paramref name="input"/> (the first device wins), then the base map for the codes
    /// that no device maps. So <c>input.json</c> can give a base key another function.
    /// </summary>
    public static IReadOnlyDictionary<int, ActionKind> Effective(InputConfig input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var map = new Dictionary<int, ActionKind>();
        foreach (var device in input.Devices)
        {
            if (device is null)
            {
                continue;
            }

            foreach (var (key, kind) in device.Keys)
            {
                if (TryParseVirtualKey(key, out var virtualKey))
                {
                    map.TryAdd(virtualKey, kind);
                }
            }
        }

        foreach (var (virtualKey, kind) in Keys)
        {
            map.TryAdd(virtualKey, kind);
        }

        return map;
    }

    private static bool TryParseVirtualKey(string key, out int virtualKey)
    {
        virtualKey = 0;
        return key.Length == 4
            && key.StartsWith("0x", StringComparison.Ordinal)
            && int.TryParse(key.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out virtualKey);
    }
}
