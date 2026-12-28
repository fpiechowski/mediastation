using System.Linq;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Config;

/// <summary>
/// The tile of a pinned game (AD-29). One rule for the first snapshot (<see cref="ShellSnapshotFactory"/>) and for every next one of the Orchestrator: the name
/// is the one the user typed, or the cleaned title of the pin, and the picture is the cover that the catalog has.
/// </summary>
public static class PinnedGameTile
{
    /// <summary>The name of the game without a name of the user: the cleaned title of the pin, or the raw one when nothing stays.</summary>
    public static string NameOf(PinnedGame pin)
    {
        System.ArgumentNullException.ThrowIfNull(pin);

        return MoonlightGameList.CleanTitle(pin.Title) is { Length: > 0 } title ? title : pin.Title;
    }

    /// <param name="computer">The computer of the game in the catalog, or <c>null</c> when Moonlight does not know it.</param>
    public static AppSnapshot Snapshot(
        PinnedGame pin, Preferences preferences, MoonlightComputer? computer, AppLifecycleState state, UnavailableReason? reason,
        PinnedGameSnapshot game, string? otherGameTitle)
    {
        System.ArgumentNullException.ThrowIfNull(pin);
        System.ArgumentNullException.ThrowIfNull(preferences);

        var cover = computer?.Games.FirstOrDefault(known => known.Id == pin.GameId)?.Cover;
        return new AppSnapshot(
            pin.Id, AppCategory.Game, state, preferences.TitleOf(pin.Id, NameOf(pin)), cover is { } file ? new ImageRef(ImageHost.Images, file) : null,
            AppType.Moonlight, null, reason, null, otherGameTitle, game);
    }
}
