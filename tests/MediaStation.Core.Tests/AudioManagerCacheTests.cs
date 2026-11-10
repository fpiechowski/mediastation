using MediaStation.App.Platform.Audio;

namespace MediaStation.Core.Tests;

/// <summary>
/// The cache of device session managers between the scans of the Core Audio backend (DW-174), without COM: the manager of a device
/// whose scan threw is released and the next scan creates a new one; the other devices keep theirs.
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
