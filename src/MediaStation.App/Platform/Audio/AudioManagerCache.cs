using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MediaStation.App.Platform.Audio;

/// <summary>
/// The device session managers kept between the scans of <c>CoreAudioSessionBackend</c> (a file not linked into the tests), without
/// COM, so they can be tested. A scan starts with <see cref="BeginScan"/>, each device takes its manager through <see cref="Use"/>,
/// and a device whose scan threw drops out through <see cref="Failed"/>. <see cref="EndScan"/> releases the managers of the devices
/// outside this scan, the ones that threw included, so the next scan creates a new one for them instead of keeping a broken one (DW-174).
/// <see cref="Scan{TDevice}"/> is the backend's whole device loop in that order, with the COM calls passed in as delegates, so the
/// one copy of the order is the tested one.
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

    /// <summary>
    /// One scan of <paramref name="count"/> devices. For each device: <paramref name="item"/> outside the guard, then its id, its manager
    /// (from the cache or <paramref name="activate"/>) and <paramref name="visit"/>; a <see cref="COMException"/> or
    /// <see cref="InvalidCastException"/> there costs only that device (<see cref="Failed"/> when its id is known) and the device is always
    /// released. <see cref="EndScan"/> runs before the last failure is rethrown, which happens only when every one of a non-zero number of
    /// devices failed, so their managers are released and the next scan activates them anew. Other exceptions propagate at once.
    /// </summary>
    public void Scan<TDevice>(
        uint count,
        Func<uint, TDevice> item,
        Func<TDevice, string> readId,
        Func<TDevice, TManager> activate,
        Action<TManager> visit,
        Action<TDevice> releaseDevice)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(readId);
        ArgumentNullException.ThrowIfNull(activate);
        ArgumentNullException.ThrowIfNull(visit);
        ArgumentNullException.ThrowIfNull(releaseDevice);

        BeginScan();
        var failures = 0u;
        Exception? lastFailure = null;
        for (uint index = 0; index < count; index++)
        {
            var device = item(index);
            string? id = null;
            try
            {
                id = readId(device);
                visit(Use(id, () => activate(device)));
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException)
            {
                // One broken device must not take the sessions of the others; the service is unavailable only when all of them failed.
                // Its manager drops out of the scan, so EndScan releases it and the next scan creates a new one (DW-174).
                if (id is not null)
                {
                    Failed(id);
                }

                failures++;
                lastFailure = ex;
            }
            finally
            {
                releaseDevice(device);
            }
        }

        // Before the throw: even when every device failed, their managers are released and the next scan starts afresh.
        EndScan();

        if (count > 0 && failures == count)
        {
            throw lastFailure!;
        }
    }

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
