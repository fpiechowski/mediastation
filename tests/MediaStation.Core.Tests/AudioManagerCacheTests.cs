using System.Runtime.InteropServices;
using MediaStation.App.Platform.Audio;

namespace MediaStation.Core.Tests;

/// <summary>
/// The cache of device session managers between the scans of the Core Audio backend (DW-174), without COM: the manager of a device
/// whose scan threw is released and the next scan creates a new one; the other devices keep theirs. The device loop of the backend
/// (<see cref="AudioManagerCache{TManager}.Scan{TDevice}"/>) is tested here with fake devices.
/// </summary>
public class AudioManagerCacheTests
{
    private sealed class Manager(string device)
    {
        public string Device { get; } = device;
    }

    private static (AudioManagerCache<Manager> Cache, List<Manager> Released, List<string> Created) Create()
    {
        var released = new List<Manager>();
        var created = new List<string>();
        return (new AudioManagerCache<Manager>(released.Add), released, created);
    }

    private static Manager Use(AudioManagerCache<Manager> cache, List<string> created, string id) =>
        cache.Use(id, () =>
        {
            created.Add(id);
            return new Manager(id);
        });

    /// <summary>One <see cref="AudioManagerCache{TManager}.Scan{TDevice}"/> over <paramref name="devices"/>; returns the devices whose manager was visited.</summary>
    private static List<string> Scan(AudioManagerCache<Manager> cache, List<string> created, params Device[] devices)
    {
        var visited = new List<string>();
        cache.Scan(
            (uint)devices.Length,
            index => devices[index],
            device => device.IdFailure is { } failure ? throw failure : device.Id,
            device =>
            {
                if (device.ActivateFailure is { } failure)
                {
                    throw failure;
                }

                created.Add(device.Id);
                return new Manager(device.Id);
            },
            manager =>
            {
                var device = devices.Single(candidate => candidate.Id == manager.Device);
                if (device.VisitFailure is { } failure)
                {
                    throw failure;
                }

                visited.Add(manager.Device);
            },
            device => device.Releases++);
        return visited;
    }

    /// <summary>A device of a scan whose id, activation or session enumeration can throw.</summary>
    private sealed class Device(string id)
    {
        public string Id { get; } = id;

        public Exception? IdFailure { get; set; }

        public Exception? ActivateFailure { get; set; }

        public Exception? VisitFailure { get; set; }

        public int Releases { get; set; }
    }

    [Fact]
    public void A_device_whose_scan_throws_loses_its_manager_and_the_next_scan_creates_a_new_one()
    {
        var (cache, released, created) = Create();
        cache.BeginScan();
        var a = Use(cache, created, "a");
        var b = Use(cache, created, "b");
        cache.EndScan();

        // Second scan: the session enumeration of device b throws.
        cache.BeginScan();
        Assert.Same(a, Use(cache, created, "a"));
        Assert.Same(b, Use(cache, created, "b"));
        cache.Failed("b");
        cache.EndScan();

        Assert.Equal([b], released);
        Assert.Equal(1, cache.Count);

        // Third scan: b gets a new manager, a keeps its own.
        cache.BeginScan();
        Assert.Same(a, Use(cache, created, "a"));
        var renewed = Use(cache, created, "b");
        cache.EndScan();

        Assert.NotSame(b, renewed);
        Assert.Equal(["a", "b", "b"], created);
        Assert.Equal([b], released);
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void A_device_missing_from_a_scan_is_released_and_a_failure_before_its_manager_releases_nothing_else()
    {
        var (cache, released, created) = Create();
        cache.BeginScan();
        var a = Use(cache, created, "a");
        Use(cache, created, "b");
        cache.EndScan();

        // b is no longer active; c throws on activation, before it got a manager.
        cache.BeginScan();
        Use(cache, created, "a");
        Assert.Throws<InvalidOperationException>(() => cache.Use("c", () => throw new InvalidOperationException("activate")));
        cache.Failed("c");
        cache.EndScan();

        Assert.Equal(["b"], released.Select(manager => manager.Device));
        Assert.Equal(1, cache.Count);
        Assert.Same(a, Use(cache, created, "a"));
    }

    [Fact]
    public void Scan_where_every_device_throws_rethrows_the_last_failure_after_releasing_every_manager()
    {
        var (cache, released, created) = Create();
        var a = new Device("a");
        var b = new Device("b");
        Scan(cache, created, a, b);
        Assert.Equal(2, cache.Count);

        var failureA = new COMException("a", unchecked((int)0x88890004));
        var failureB = new InvalidCastException("b");
        a.VisitFailure = failureA;
        b.VisitFailure = failureB;
        var thrown = Assert.Throws<InvalidCastException>(() => Scan(cache, created, a, b));

        Assert.Same(failureB, thrown);
        Assert.Equal(["a", "b"], released.Select(manager => manager.Device).Order());
        Assert.Equal(0, cache.Count);

        // The next scan activates both anew.
        a.VisitFailure = null;
        b.VisitFailure = null;
        Scan(cache, created, a, b);

        Assert.Equal(["a", "b", "a", "b"], created);
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void Scan_where_one_device_throws_renews_only_its_manager_and_does_not_throw()
    {
        var (cache, released, created) = Create();
        var a = new Device("a");
        var b = new Device("b");
        Scan(cache, created, a, b);

        b.VisitFailure = new COMException("b", unchecked((int)0x80004005));
        var visited = Scan(cache, created, a, b);

        Assert.Equal(["a"], visited);
        Assert.Equal(["b"], released.Select(manager => manager.Device));
        Assert.Equal(1, cache.Count);

        b.VisitFailure = null;
        Scan(cache, created, a, b);

        Assert.Equal(["a", "b", "b"], created);
        Assert.Equal(["b"], released.Select(manager => manager.Device));
    }

    [Fact]
    public void Scan_counts_a_device_whose_id_throws_as_a_failure_without_touching_the_others()
    {
        var (cache, released, created) = Create();
        var a = new Device("a");
        var b = new Device("b");
        Scan(cache, created, a, b);

        a.IdFailure = new COMException("id", unchecked((int)0x80004005));
        var visited = Scan(cache, created, a, b);

        Assert.Equal(["b"], visited);
        Assert.Equal(["a"], released.Select(manager => manager.Device));
        Assert.Equal(["a", "b"], created);

        // Every id throws: the scan fails with the last failure.
        b.IdFailure = new COMException("id b", unchecked((int)0x80004005));
        var thrown = Assert.Throws<COMException>(() => Scan(cache, created, a, b));
        Assert.Same(b.IdFailure, thrown);
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void Scan_without_devices_does_not_throw_and_releases_the_managers_of_vanished_devices()
    {
        var (cache, released, created) = Create();
        Scan(cache, created, new Device("a"));

        var visited = Scan(cache, created);

        Assert.Empty(visited);
        Assert.Equal(["a"], released.Select(manager => manager.Device));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void Scan_releases_every_device_including_the_ones_that_throw()
    {
        var (cache, released, created) = Create();
        var a = new Device("a") { IdFailure = new COMException("id", unchecked((int)0x80004005)) };
        var b = new Device("b") { ActivateFailure = new InvalidCastException("activate") };
        var c = new Device("c") { VisitFailure = new COMException("sessions", unchecked((int)0x88890004)) };
        var d = new Device("d");

        Scan(cache, created, a, b, c, d);

        Assert.All([a, b, c, d], device => Assert.Equal(1, device.Releases));
        Assert.Equal(["c"], released.Select(manager => manager.Device));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Scan_lets_any_other_exception_through_at_once()
    {
        var (cache, released, created) = Create();
        var a = new Device("a") { VisitFailure = new InvalidOperationException("bug") };
        var b = new Device("b");

        Assert.Throws<InvalidOperationException>(() => Scan(cache, created, a, b));

        Assert.Equal(1, a.Releases);
        Assert.Equal(0, b.Releases);
    }

    [Fact]
    public void Clear_releases_every_manager()
    {
        var (cache, released, created) = Create();
        cache.BeginScan();
        Use(cache, created, "a");
        Use(cache, created, "b");
        cache.EndScan();

        cache.Clear();

        Assert.Equal(["a", "b"], released.Select(manager => manager.Device).Order());
        Assert.Equal(0, cache.Count);
    }
}
