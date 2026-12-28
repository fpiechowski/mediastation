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
        var (read, skipped) = ReadOnce();
        for (var attempt = 1; attempt < Attempts && CanPass(read); attempt++)
        {
            Task.Delay(Pause, _time).GetAwaiter().GetResult();
            (read, skipped) = ReadOnce();
        }

        if (skipped > 0)
        {
            // Only the count: an address is in no log.
            _log.Warn(MoonlightCatalogFile.Src, "moonlightStoreAddressSkipped", new Dictionary<string, object?> { ["count"] = skipped });
        }

        return read;
    }

    // What a save of Moonlight in progress can give: an unknown shape, a failed read or no array of computers. A denied key stays denied.
    private static bool CanPass(StoreRead read) =>
        read.Status == MoonlightStoreStatus.Ok ? !read.HasList : read.Error != MoonlightStoreError.AccessDenied;

    // One attempt, with the number of addresses that it left out.
    private (StoreRead Read, int Skipped) ReadOnce()
    {
        try
        {
            using var store = _root.OpenSubKey(KeyPath);
            return store is null ? Unknown() : ReadStore(store);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException)
        {
            return (StoreRead.Unreadable(MoonlightStoreError.AccessDenied), 0);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return (StoreRead.Unreadable(MoonlightStoreError.ReadFailed), 0);
        }
    }

    // Moonlight saves in this order: it writes hostsbackup with no games, removes hosts, writes hosts with its size last and removes hostsbackup. So a backup
    // with computers wins, as at the start of Moonlight.
    private static (StoreRead Read, int Skipped) ReadStore(RegistryKey store)
    {
        var client = ClientOf(store);
        using var backup = store.OpenSubKey("hostsbackup");
        if (backup is not null && CountOf(backup) is { } saved && saved > 0)
        {
            return ReadComputers(backup, saved, withGames: false, client);
        }

        using var hosts = store.OpenSubKey("hosts");
        if (hosts is null)
        {
            // A new Moonlight has neither array. Whether this can be true is for the catalog to say.
            return backup is null ? (StoreRead.Ok([], client) with { HasList = false }, 0) : Unknown();
        }

        return CountOf(hosts) is { } count ? ReadComputers(hosts, count, withGames: true, client) : Unknown();
    }

    // One computer that is not of the known shape makes the whole store unreadable: a computer that is left out would leave the memory.
    private static (StoreRead Read, int Skipped) ReadComputers(RegistryKey array, long count, bool withGames, StoredClient? client)
    {
        var computers = new List<StoredComputer>();
        var skipped = 0;
        for (var index = 1L; index <= count; index++)
        {
            using var key = array.OpenSubKey(index.ToString(CultureInfo.InvariantCulture));
            if (key is null || ComputerOf(key, withGames, ref skipped) is not { } computer)
            {
                return Unknown();
            }

            computers.Add(computer);
        }

        return (StoreRead.Ok(computers, client), skipped);
    }

    // Only the values that MediaStation uses are strict. A non-empty srvcert is the sign of the pairing.
    private static StoredComputer? ComputerOf(RegistryKey key, bool withGames, ref int skipped)
    {
        if (TextOf(key, "uuid") is not { Length: > 0 } uuid
            || TextOf(key, "hostname") is not { Length: > 0 } name
            || TextOf(key, "srvcert") is not { } certificate)
        {
            return null;
        }

        var addresses = new List<StoredAddress>();
        foreach (var kind in AddressKinds)
        {
            var port = ValueOf(key, kind + "port");
            if (TextOf(key, kind + "address") is not { } host || port is not (null or int))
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
                skipped++;
            }
            else if (!addresses.Any(known => known.Port == number && string.Equals(known.Host, host, StringComparison.OrdinalIgnoreCase)))
            {
                addresses.Add(new StoredAddress(host, number));
            }
        }

        var paired = certificate.Length > 0;
        return new StoredComputer(uuid, name, addresses, paired, withGames ? GamesOf(key) : [], paired ? certificate : null);
    }

    // The games of one computer. A list of another shape is no list: the catalog then keeps the known games.
    private static IReadOnlyList<MoonlightGame> GamesOf(RegistryKey computer)
    {
        using var apps = computer.OpenSubKey("apps");
        if (apps is null || CountOf(apps) is not { } count)
        {
            return [];
        }

        var games = new List<MoonlightGame>();
        for (var index = 1L; index <= count; index++)
        {
            using var app = apps.OpenSubKey(index.ToString(CultureInfo.InvariantCulture));
            if (app is null || ValueOf(app, "id") is not int id || TextOf(app, "name") is not { } title)
            {
                return [];
            }

            var hidden = TextOf(app, "hidden");
            if (hidden is not ("true" or "false"))
            {
                return [];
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

    // A text as Qt writes it: it wraps a byte array and a text with a zero, and it doubles a first "@". Null for another kind of value or no value.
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

    private static (StoreRead Read, int Skipped) Unknown() => (StoreRead.Unreadable(MoonlightStoreError.UnknownFormat), 0);
}
