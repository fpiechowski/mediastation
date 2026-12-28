using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using Microsoft.Win32;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// The reader of the store of Moonlight in the registry (AD-29, ticket 3.10); only it knows the format. It opens each key for read only, uses no network and
/// throws nothing. A shape that it does not know is unreadable and never an empty list, which would drop every remembered computer.
/// </summary>
internal sealed class MoonlightStoreReader : IMoonlightStoreReader
{
    /// <summary>The key of the store under <c>HKCU</c>.</summary>
    public const string KeyPath = @"Software\Moonlight Game Streaming Project\Moonlight";

    // Moonlight can save while this reader reads; it then reads again.
    private const int Attempts = 3;

    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    // The kinds of address of a computer: each has the values <kind>address and <kind>port.
    private static readonly string[] AddressKinds = ["local", "manual", "remote", "ipv6"];

    private static readonly string[] QtWrappers = ["@ByteArray(", "@String("];

    private readonly RegistryKey _root;
    private readonly ILog _log;
    private readonly TimeProvider _time;

    /// <param name="root"><c>HKCU</c>, or the root of the hive of a test.</param>
    /// <param name="time">The clock of the pauses between two attempts.</param>
    public MoonlightStoreReader(RegistryKey root, ILog log, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(time);
        _root = root;
        _log = log;
        _time = time;
    }

    public StoreRead Read()
    {
        var (read, notes) = ReadOnce();
        for (var attempt = 1; attempt < Attempts && CanPass(read); attempt++)
        {
            Task.Delay(Pause, _time).GetAwaiter().GetResult();
            (read, notes) = ReadOnce();
        }

        Log(read, notes);
        return read;
    }

    // Only counts, the type of an exception and the fixed name of a part of the format: no value of the store is in a log.
    private void Log(StoreRead read, Notes notes)
    {
        if (read.Status == MoonlightStoreStatus.Ok)
        {
            if (notes.SkippedAddresses > 0)
            {
                Warn("moonlightStoreAddressSkipped", "count", notes.SkippedAddresses);
            }

            if (notes.IgnoredGameLists > 0)
            {
                Warn("moonlightStoreGamesIgnored", "count", notes.IgnoredGameLists);
            }
        }
        else if (read.Error == MoonlightStoreError.UnknownFormat)
        {
            Warn("moonlightStoreUnknownShape", "part", notes.BadPart);
        }
        else if (read.Error == MoonlightStoreError.ReadFailed)
        {
            Warn("moonlightStoreReadFailed", "reason", notes.Exception);
        }
    }

    private void Warn(string msg, string name, object? value) => _log.Warn(MoonlightCatalogFile.Src, msg, new Dictionary<string, object?> { [name] = value });

    // What a save of Moonlight in progress can give: an unknown shape, a failed read or no array of computers. A denied key stays denied.
    private static bool CanPass(StoreRead read) =>
        read.Status == MoonlightStoreStatus.Ok ? !read.HasList : read.Error != MoonlightStoreError.AccessDenied;

    // One attempt, with its notes for the log.
    private (StoreRead Read, Notes Notes) ReadOnce()
    {
        var notes = new Notes();
        try
        {
            using var store = _root.OpenSubKey(KeyPath);
            return (store is null ? Unknown(notes, "store") : ReadStore(store, notes), notes);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException)
        {
            return (StoreRead.Unreadable(MoonlightStoreError.AccessDenied), notes);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            notes.Exception = ex.GetType().Name;
            return (StoreRead.Unreadable(MoonlightStoreError.ReadFailed), notes);
        }
    }

    // Moonlight saves in this order: it writes hostsbackup with no games, removes hosts, writes hosts with its size last and removes hostsbackup. So a backup
    // with computers wins, as at the start of Moonlight.
    private static StoreRead ReadStore(RegistryKey store, Notes notes)
    {
        var client = ClientOf(store);
        using var backup = store.OpenSubKey("hostsbackup");
        if (backup is not null && CountOf(backup) is { } saved && saved > 0)
        {
            return ReadComputers(backup, saved, withGames: false, client, notes);
        }

        using var hosts = store.OpenSubKey("hosts");
        if (hosts is null)
        {
            // A new Moonlight has neither array. Whether this can be true is for the catalog to say.
            return backup is null ? StoreRead.Ok([], client) with { HasList = false } : Unknown(notes, "hosts");
        }

        return CountOf(hosts) is { } count ? ReadComputers(hosts, count, withGames: true, client, notes) : Unknown(notes, "size");
    }

    // One computer that is not of the known shape makes the whole store unreadable: a computer that is left out would leave the memory.
    private static StoreRead ReadComputers(RegistryKey array, long count, bool withGames, StoredClient? client, Notes notes)
    {
        var computers = new List<StoredComputer>();
        for (var index = 1L; index <= count; index++)
        {
            using var key = array.OpenSubKey(index.ToString(CultureInfo.InvariantCulture));
            if (key is null)
            {
                return Unknown(notes, "computer");
            }

            if (ComputerOf(key, withGames, notes) is not { } computer)
            {
                return Unknown(notes, notes.BadPart);
            }

            computers.Add(computer);
        }

        return StoreRead.Ok(computers, client);
    }

    // Only the values that MediaStation uses are strict; the notes get the name of the first bad one. A non-empty srvcert is the sign of the pairing.
    private static StoredComputer? ComputerOf(RegistryKey key, bool withGames, Notes notes)
    {
        notes.BadPart = "uuid";
        if (TextOf(key, "uuid") is not { Length: > 0 } uuid)
        {
            return null;
        }

        notes.BadPart = "hostname";
        if (TextOf(key, "hostname") is not { Length: > 0 } name)
        {
            return null;
        }

        notes.BadPart = "srvcert";
        if (TextOf(key, "srvcert") is not { } certificate)
        {
            return null;
        }

        var addresses = new List<StoredAddress>();
        foreach (var kind in AddressKinds)
        {
            notes.BadPart = kind + "address";
            if (TextOf(key, kind + "address") is not { } host)
            {
                return null;
            }

            notes.BadPart = kind + "port";
            var port = ValueOf(key, kind + "port");
            if (port is not (null or int))
            {
                return null;
            }

            if (host.Length == 0)
            {
                continue;
            }

            var number = port is int given && given != 0 ? given : StoredAddress.DefaultPort;
            if (number is < 0 or > 65535 || Uri.CheckHostName(host) == UriHostNameType.Unknown)
            {
                notes.SkippedAddresses++;
            }
            else if (!addresses.Any(known => known.Port == number && string.Equals(known.Host, host, StringComparison.OrdinalIgnoreCase)))
            {
                addresses.Add(new StoredAddress(host, number));
            }
        }

        IReadOnlyList<MoonlightGame>? games = withGames ? GamesOf(key) : [];
        if (games is null)
        {
            notes.IgnoredGameLists++;
        }

        var paired = certificate.Length > 0;
        return new StoredComputer(uuid, name, addresses, paired, games ?? [], paired ? certificate : null);
    }

    // The games of one computer, or null for a list of another shape: the catalog then keeps the known games.
    private static List<MoonlightGame>? GamesOf(RegistryKey computer)
    {
        using var apps = computer.OpenSubKey("apps");
        if (apps is null)
        {
            return [];
        }

        if (CountOf(apps) is not { } count)
        {
            return null;
        }

        var games = new List<MoonlightGame>();
        for (var index = 1L; index <= count; index++)
        {
            using var app = apps.OpenSubKey(index.ToString(CultureInfo.InvariantCulture));
            if (app is null || ValueOf(app, "id") is not int id || TextOf(app, "name") is not { } title)
            {
                return null;
            }

            var hidden = TextOf(app, "hidden");
            if (hidden is not ("true" or "false"))
            {
                return null;
            }

            games.Add(new MoonlightGame(id, title, hidden == "true"));
        }

        return games;
    }

    // The pair of the client, or null: the question over HTTPS then has no key.
    private static StoredClient? ClientOf(RegistryKey store) =>
        TextOf(store, "certificate") is { Length: > 0 } certificate && TextOf(store, "key") is { Length: > 0 } key
            ? new StoredClient(certificate, key)
            : null;

    // The size of an array: a QWord or a DWord that is not negative.
    private static long? CountOf(RegistryKey array) => ValueOf(array, "size") switch
    {
        int count when count >= 0 => count,
        long count when count >= 0 => count,
        _ => null,
    };

    // A text as Qt writes it: it wraps a byte array and doubles a first "@". "@String(" is its other wrapper; Qt writes a text with a zero as a binary
    // value, which is no text here. Null for another kind of value or no value.
    private static string? TextOf(RegistryKey key, string name)
    {
        if (ValueOf(key, name) is not string text)
        {
            return null;
        }

        foreach (var wrapper in QtWrappers)
        {
            if (text.StartsWith(wrapper, StringComparison.Ordinal) && text.EndsWith(')'))
            {
                return text[wrapper.Length..^1];
            }
        }

        return text.StartsWith("@@", StringComparison.Ordinal) ? text[1..] : text;
    }

    private static object? ValueOf(RegistryKey key, string name) => key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);

    private static StoreRead Unknown(Notes notes, string? part)
    {
        notes.BadPart = part;
        return StoreRead.Unreadable(MoonlightStoreError.UnknownFormat);
    }

    // What one attempt tells the log.
    private sealed class Notes
    {
        public int SkippedAddresses { get; set; }

        public int IgnoredGameLists { get; set; }

        /// <summary>The name of the key or value that is not of the known shape; it counts only for a read with an unknown format.</summary>
        public string? BadPart { get; set; }

        public string? Exception { get; set; }
    }
}
