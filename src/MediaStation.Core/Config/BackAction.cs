using System;
using System.Collections.Generic;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace MediaStation.Core.Config;

/// <summary>
/// Parsed <c>back</c> policy of a <c>moonlight</c> or <c>native</c> entry (AD-8, AD-11): <c>home</c> leaves for the home screen
/// like the Home key, <c>key:&lt;name&gt;</c> sends one virtual key to the foreground app. One parser for the config validation
/// and for the Orchestrator, so a name the validation accepts is a name the Orchestrator can send.
/// </summary>
/// <param name="Vk">Virtual-key code to send, or <c>null</c> for <c>home</c>.</param>
public sealed record BackAction(int? Vk)
{
    /// <summary>The <c>home</c> policy.</summary>
    public static readonly BackAction Home = new((int?)null);

    /// <summary>
    /// Key names allowed after <c>key:</c>, matched exactly (<see cref="StringComparer.Ordinal"/>, like <c>home</c>).
    /// A new name is a new row here; the Orchestrator does not change.
    /// </summary>
    public static IReadOnlyDictionary<string, int> KeyNames { get; } = new Dictionary<string, int>
    {
        ["Escape"] = 0x1B,
        ["Backspace"] = 0x08,
        ["BrowserBack"] = 0xA6,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Prefix of a key policy: <c>key:&lt;name&gt;</c>.</summary>
    public const string KeyPrefix = "key:";

    /// <summary><c>true</c> for the <c>home</c> policy.</summary>
    public bool IsHome => Vk is null;

    /// <summary>Parses <c>home</c> or <c>key:&lt;name&gt;</c>; <c>false</c> for any other value, including an unknown key name.</summary>
    public static bool TryParse(string? value, [NotNullWhen(true)] out BackAction? action)
    {
        action = null;
        if (value is null)
        {
            return false;
        }

        if (string.Equals(value, "home", StringComparison.Ordinal))
        {
            action = Home;
            return true;
        }

        if (value.StartsWith(KeyPrefix, StringComparison.Ordinal) && KeyNames.TryGetValue(value[KeyPrefix.Length..], out var vk))
        {
            action = new BackAction(vk);
            return true;
        }

        return false;
    }

    /// <summary>Parses a value the config validation has already accepted; anything else is a programming error.</summary>
    public static BackAction Parse(string? value) =>
        TryParse(value, out var action)
            ? action
            : throw new InvalidOperationException($"The back policy \"{value}\" did not pass the config validation.");

    /// <summary>Names of <see cref="KeyNames"/>, sorted, for messages.</summary>
    public static string AllowedNames => string.Join(", ", KeyNames.Keys.OrderBy(name => name, StringComparer.Ordinal));
}
