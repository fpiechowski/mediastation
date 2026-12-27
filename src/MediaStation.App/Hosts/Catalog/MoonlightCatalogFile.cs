using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using MediaStation.App.Supervise;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// One remembered computer. <see cref="Leading"/> marks a computer of the first list that had any computer, and <see cref="SawRunningGame"/> a computer that
/// once reported a running game over HTTP, so its zero means "no game" (AD-29).
/// </summary>
internal sealed record RememberedComputer(
    string Uuid, string Name, bool Paired, bool Leading, bool SawRunningGame, IReadOnlyList<StoredAddress> Addresses, IReadOnlyList<MoonlightGame> Games)
{
    /// <summary>The computer as the Orchestrator sees it: with no address.</summary>
    public MoonlightComputer ToComputer() => new(MoonlightComputer.HostIdOf(Uuid), Name, Paired, Games, Leading);

    /// <summary><see cref="ToComputer()"/> with only the covers that are files in <paramref name="images"/>; the memory keeps each name.</summary>
    public MoonlightComputer ToComputer(string? images) =>
        ToComputer() with { Games = [.. Games.Select(game => game.Cover is null ? game : game with { Cover = MoonlightCovers.Present(images, game.Cover) })] };

    // A name is in no log and in no ToString().
    public override string ToString() => $"RememberedComputer {{ Paired = {Paired}, Addresses = {Addresses.Count}, Games = {Games.Count} }}";
}

/// <summary>The content of the memory. <see cref="EverListed"/> says that some read gave a computer, so a later new one is not leading.</summary>
internal sealed record CatalogMemory(int SchemaVersion, bool EverListed, IReadOnlyList<RememberedComputer> Computers)
{
    public const int CurrentSchemaVersion = 1;

    public static CatalogMemory Empty { get; } = new(CurrentSchemaVersion, false, []);
}

/// <summary>
/// The memory of the last good read of the store of Moonlight, <c>data\moonlight-catalog.json</c> (AD-29), written atomically. It has no key and no
/// certificate. A file that cannot be used gives an empty memory and <c>warn moonlightCatalogIgnored</c>. No log entry carries a text of an exception, because
/// it can hold a name or a path.
/// </summary>
internal static class MoonlightCatalogFile
{
    public const string Src = "host";

    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    public static CatalogMemory Load(string path, ILog log)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(log);

        string reason;
        try
        {
            if (!File.Exists(path))
            {
                return CatalogMemory.Empty;
            }

            var memory = JsonSerializer.Deserialize<CatalogMemory>(File.ReadAllBytes(path), Options);
            if (memory is not null && memory.SchemaVersion != CatalogMemory.CurrentSchemaVersion)
            {
                reason = "schemaVersion";
            }
            else if (memory is not null && IsComplete(memory))
            {
                return memory;
            }
            else
            {
                reason = "badJson";
            }
        }
        catch (JsonException)
        {
            reason = "badJson";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            reason = "unreadable";
        }

        log.Warn(Src, "moonlightCatalogIgnored", new Dictionary<string, object?> { ["reason"] = reason });
        return CatalogMemory.Empty;
    }

    /// <summary>Writes the memory; a failed write leaves the old file and gives <c>warn moonlightCatalogWriteFailed</c> with the type of the exception.</summary>
    public static bool Save(string path, CatalogMemory memory, ILog log)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(log);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AtomicFile.WriteAllBytes(path, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(memory, Options)));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn(Src, "moonlightCatalogWriteFailed", new Dictionary<string, object?> { ["reason"] = ex.GetType().Name });
            return false;
        }
    }

    // A file written by hand can miss a list or a text; the constructor gives null then.
    private static bool IsComplete(CatalogMemory memory) =>
        memory.Computers is not null
        && memory.Computers.All(computer => computer is { Uuid.Length: > 0, Name: not null, Addresses: not null, Games: not null }
            && computer.Addresses.All(address => address is { Host.Length: > 0, Port: > 0 and <= 65535 })
            && computer.Games.All(game => game is { Title: not null }))
        // Two entries of one computer would give two tiles with one id.
        && memory.Computers.DistinctBy(computer => computer.Uuid, StringComparer.OrdinalIgnoreCase).Count() == memory.Computers.Count;
}
