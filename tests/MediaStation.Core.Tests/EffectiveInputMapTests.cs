using System.Text.Json;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 1.4 (E01-REQ-15, INV-5): the effective input map, read from the behavior of <see cref="InputPolicy"/> in the shell mode. The record
/// <c>tests/fixtures/input-before-1.4/effective-map.json</c> was written by the code from before the base map, so a change of the map for the
/// sample <c>input.json</c> turns these tests red.
/// </summary>
public class EffectiveInputMapTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    internal sealed record EffectiveMap(
        SortedDictionary<string, string> Keys,
        SortedDictionary<string, string> Gamepad,
        string GamepadHome);

    [Fact]
    public void SampleInput_GivesTheSameMapAsBeforeTheBaseMap()
    {
        AssertSameMap(Recorded(), Of(ReadInput("tools", "samples", "config")));
    }

    /// <summary>E01-REQ-15: without <c>input.json</c> the base map gives what the sample <c>input.json</c> gave, keys and gamepad.</summary>
    [Fact]
    public void NoInputFile_GivesTheSameKindsAsTheSample()
    {
        AssertSameMap(Recorded(), Of(BuiltInConfig.Input));
    }

    [Fact]
    public void InputWithoutEsc_TakesBackFromTheBaseMap()
    {
        var remoteOnly = new InputConfig(
            [new InputDevice("VID_1915&PID_1025", ActionSource.Remote, new Dictionary<string, ActionKind> { ["0x0D"] = ActionKind.Ok })],
            [GamepadButton.Back, GamepadButton.Start]);

        Assert.Equal("back:press", Of(remoteOnly).Keys["0x1B"]);
    }

    [Fact]
    public void InputFile_WinsOverTheBaseMap()
    {
        var changed = new InputConfig(
            [new InputDevice(InputDevice.WildcardSignature, ActionSource.Keyboard, new Dictionary<string, ActionKind> { ["0x71"] = ActionKind.Home })],
            [GamepadButton.Back, GamepadButton.Start]);

        Assert.Equal("home:press", Of(changed).Keys["0x71"]);
    }

    internal static EffectiveMap Recorded() =>
        JsonSerializer.Deserialize<EffectiveMap>(
            File.ReadAllText(Path.Combine(RepoRoot(), "tests", "fixtures", "input-before-1.4", "effective-map.json")),
            JsonSerializerOptions.Web)!;

    internal static void AssertSameMap(EffectiveMap expected, EffectiveMap actual)
    {
        Assert.Equal(expected.Keys, actual.Keys);
        Assert.Equal(expected.Gamepad, actual.Gamepad);
        Assert.Equal(expected.GamepadHome, actual.GamepadHome);
    }

    internal static InputConfig ReadInput(params string[] folder) =>
        JsonSerializer.Deserialize<InputConfig>(
            File.ReadAllText(Path.Combine([RepoRoot(), .. folder, ConfigPreflight.InputFile])),
            ConfigJson.Options)!;

    /// <summary>Every VK from <c>0x01</c> to <c>0xFE</c>, the 14 buttons of the gamepad and the <c>gamepadHome</c> combination.</summary>
    internal static EffectiveMap Of(InputConfig config)
    {
        var keys = new SortedDictionary<string, string>(StringComparer.Ordinal);
        for (var virtualKey = 0x01; virtualKey <= 0xFE; virtualKey++)
        {
            var policy = Policy(config);
            var down = policy.OnKey(new KeyStroke(virtualKey, KeyTransition.Down, Injected: false, TimeMs: 1000));
            var up = policy.OnKey(new KeyStroke(virtualKey, KeyTransition.Up, Injected: false, TimeMs: 1010));
            if (Describe(down.Actions.Concat(up.Actions)) is { } kinds)
            {
                Assert.True(down.Swallow && up.Swallow, $"0x{virtualKey:X2} gives an Action and is not swallowed.");
                keys[$"0x{virtualKey:X2}"] = kinds;
            }
            else
            {
                Assert.False(down.Swallow || up.Swallow, $"0x{virtualKey:X2} is swallowed and gives no Action.");
            }
        }

        var gamepad = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var button in Enum.GetValues<GamepadButton>())
        {
            if (Press(config, button) is { } kinds)
            {
                gamepad[JsonNamingPolicy.CamelCase.ConvertName(button.ToString())] = kinds;
            }
        }

        var home = Press(config, [.. config.GamepadHome]);
        return new EffectiveMap(keys, gamepad, $"{string.Join("+", config.GamepadHome.Select(static b => JsonNamingPolicy.CamelCase.ConvertName(b.ToString())))}={home}");
    }

    private static string? Press(InputConfig config, params GamepadButton[] buttons)
    {
        var policy = Policy(config);
        var down = policy.OnGamepad(new GamepadSnapshot(1000, buttons));
        var up = policy.OnGamepad(new GamepadSnapshot(1010, []));
        return Describe(down.Actions.Concat(up.Actions));
    }

    private static string? Describe(IEnumerable<Contracts.Action> actions)
    {
        var parts = actions
            .Select(static a => $"{JsonNamingPolicy.CamelCase.ConvertName(a.Kind.ToString())}:{JsonNamingPolicy.CamelCase.ConvertName(a.Phase.ToString())}")
            .ToArray();
        return parts.Length == 0 ? null : string.Join(",", parts);
    }

    private static InputPolicy Policy(InputConfig config) => new(config, new FakeTimeProvider(T0), new InputRoutingState());

    internal static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }
}
