using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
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
/// certificate. A file that cannot be used gives an empty memory and <c>warn moonlightCatalogIgnored</c>. A file that is only locked is read again, and a
/// file of another schema version stays on disk under another name (DW-617). No log entry carries a text of an exception, because it can hold a name or a path.
/// </summary>
internal static class MoonlightCatalogFile
{
    public const string Src = "host";

    // Another program, for example a virus scanner, can lock the file for a moment.
    private const int LoadAttempts = 3;

    private static readonly TimeSpan LoadPause = TimeSpan.FromMilliseconds(100);

    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    /// <param name="time">The clock of the pauses before a locked file is read again.</param>
    public static CatalogMemory Load(string path, ILog log, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(log);

        for (var attempt = 1; ; attempt++)
        {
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
                if (attempt < LoadAttempts)
                {
                    Task.Delay(LoadPause, time ?? TimeProvider.System).GetAwaiter().GetResult();
                    continue;
                }

                reason = "unreadable";
            }

            log.Warn(Src, "moonlightCatalogIgnored", new Dictionary<string, object?> { ["reason"] = reason });
            return CatalogMemory.Empty;
        }
    }

    /// <summary>
    /// Writes the memory; a failed write leaves the old file and gives <c>warn moonlightCatalogWriteFailed</c> with the type of the exception. A file of
    /// another schema version first goes to <c>moonlight-catalog.schema-&lt;n&gt;.json</c>, and it stays there also when the write then fails; when it cannot
    /// go there, nothing is written.
    /// </summary>
    public static bool Save(string path, CatalogMemory memory, ILog log)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(log);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            SetAsideOtherVersion(path);
            AtomicFile.WriteAllBytes(path, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(memory, Options)));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn(Src, "moonlightCatalogWriteFailed", new Dictionary<string, object?> { ["reason"] = ex.GetType().Name });
            return false;
        }
    }

    // The file of another version, for example of a newer MediaStation, is not ours to write over. A file that is no JSON has no version.
    private static void SetAsideOtherVersion(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        int version;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("schemaVersion", out var value)
                || value.ValueKind != JsonValueKind.Number
                || !value.TryGetInt32(out version)
                || version == CatalogMemory.CurrentSchemaVersion)
            {
                return;
            }
        }
        catch (JsonException)
        {
            return;
        }

        File.Move(path, Path.ChangeExtension(path, $"schema-{version}.json"), overwrite: true);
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
