using System.Collections.Generic;
using System.Text.Json.Serialization;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Input;

/// <summary>
/// One button that the user taught MediaStation (AD-28): an entry of <c>remote.learned</c> in <c>preferences.json</c>. <see cref="Code"/> is the VK code
/// of a key, or the usage of the Consumer page (<c>0x000C</c>) of a HID button that gives no key. It works for every device. The code is only in the file
/// and in memory (E04-REQ-09): no log, no message and no <c>ToString()</c> has it.
/// </summary>
public sealed record LearnedButton(ActionKind Function, ButtonSource Source, [property: JsonIgnore] int Code)
{
    public override string ToString() => $"LearnedButton {{ Function = {Function}, Source = {Source} }}";
}

/// <summary>The functions that a button can have (E04-REQ-07), in the order of the list on the screen.</summary>
public static class RemoteFunctions
{
    public static IReadOnlyList<ActionKind> All { get; } =
    [
        ActionKind.Ok,
        ActionKind.Back,
        ActionKind.Home,
        ActionKind.Keyboard,
        ActionKind.Up,
        ActionKind.Down,
        ActionKind.Left,
        ActionKind.Right,
    ];
}
