using System;
using System.Collections.Generic;

namespace MediaStation.App.Platform.Audio;

/// <summary>
/// The device session managers kept between the scans of <c>CoreAudioSessionBackend</c> (a file not linked into the tests), without
/// COM, so they can be tested. A scan starts with <see cref="BeginScan"/>, each device takes its manager through <see cref="Use"/>,
/// and a device whose scan threw drops out through <see cref="Failed"/>. <see cref="EndScan"/> releases the managers of the devices
/// outside this scan, the ones that threw included, so the next scan creates a new one for them instead of keeping a broken one (DW-174).
/// </summary>
internal sealed class AudioManagerCache<TManager>(Action<TManager> release)
    where TManager : class
{
    private readonly Dictionary<string, TManager> _managers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _active = new(StringComparer.Ordinal);

    /// <summary>The number of managers held.</summary>
    public int Count => _managers.Count;

    /// <summary>Starts a scan: no device is seen in it yet.</summary>
    public void BeginScan() => _active.Clear();

    /// <summary>The device is in this scan; its manager from the cache or a new one from <paramref name="create"/>.</summary>
    public TManager Use(string id, Func<TManager> create)
    {
        _active.Add(id);
        if (!_managers.TryGetValue(id, out var manager))
        {
            manager = create();
            _managers[id] = manager;
        }

        return manager;
    }

    /// <summary>The device's scan threw: its manager does not survive <see cref="EndScan"/>.</summary>
    public void Failed(string id) => _active.Remove(id);

    /// <summary>Ends a scan: releases the managers of the devices that were not in it or that threw.</summary>
    public void EndScan() => ReleaseExcept(_active);

    /// <summary>Releases every manager (the backend is disposed).</summary>
    public void Clear()
    {
        _active.Clear();
        ReleaseExcept(_active);
    }

    private void ReleaseExcept(HashSet<string> keep)
    {
        foreach (var id in new List<string>(_managers.Keys))
        {
            if (keep.Contains(id))
            {
                continue;
            }

            var manager = _managers[id];
            _managers.Remove(id);
            release(manager);
        }
    }
}
