using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.Core.Config;

/// <summary>
/// The values that MediaStation takes for a missing technical file (AD-24, E01-REQ-05). They pass the same validation as the files. App never
/// writes them to <c>config\</c>.
/// </summary>
public static class BuiltInConfig
{
    /// <summary>The id of the tile of the whole Moonlight application (AD-25), in the built-in registry and as the internal entry.</summary>
    public const string MoonlightAppId = "moonlight-app";

    /// <summary>The id of the internal entry <c>link</c> that opens the website of Moonlight (AD-26); also the name of its browser profile.</summary>
    public const string LinkAppId = "moonlight-link";

    /// <summary>The id of the internal entry of the game session (AD-30).</summary>
    public const string MoonlightSessionId = "moonlight-session";

    /// <summary>The entry of the game session without a target: no tile, no probe and no file has it.</summary>
    public static MoonlightApp SessionTile(string id) => new(id, AppCategory.Game, "Moonlight", "moonlight.png") { IsSession = true };

    /// <summary>The entry of the whole Moonlight application: a <c>moonlight</c> entry in app mode.</summary>
    public static MoonlightApp MoonlightTile(string id) => new(id, AppCategory.Game, "Moonlight", "moonlight.png");

    /// <summary>
    /// The registry without <c>apps.json</c>: Netflix and the whole Moonlight application. <c>netflix</c> and its port are those of the sample
    /// config, so a user who deletes <c>apps.json</c> keeps the profile and the login; <c>moonlight-app</c> is the id of AD-25.
    /// </summary>
    public static AppsConfig Apps { get; } = new(
    [
        new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9224),
        MoonlightTile(MoonlightAppId),
    ]);

    /// <summary>The input without <c>input.json</c>: the base map (AD-28) for each keyboard, and Back with Start as Home of the gamepad.</summary>
    public static InputConfig Input { get; } = new(
        [
            new InputDevice(
                InputDevice.WildcardSignature,
                ActionSource.Keyboard,
                BaseInputMap.Keys.ToDictionary(
                    static key => string.Create(CultureInfo.InvariantCulture, $"0x{key.Key:X2}"),
                    static key => key.Value)),
        ],
        [GamepadButton.Back, GamepadButton.Start]);

    /// <summary>The settings without <c>settings.json</c>: the default values of the record.</summary>
    public static Settings Settings { get; } = new();

    /// <summary>
    /// The config of the config error screen (AD-24): the built-in input and settings and an empty registry, so nothing can start. It has no
    /// write of the migration.
    /// </summary>
    public static LoadedConfig ErrorScreen { get; } = new(new AppsConfig([]), Input, Settings);
}
