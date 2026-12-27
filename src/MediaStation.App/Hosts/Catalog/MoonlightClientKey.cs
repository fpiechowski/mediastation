using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// The one owner of the key container of Moonlight (AD-29). The first connection makes the container and the end of the last one deletes it; all
/// connections that run at the same time share it. <see cref="SweepAtStart"/> deletes a container that a crash left. A delete that Windows refuses changes
/// no result: it gives <c>warn moonlightKeySweepFailed</c>, and the next sweep tries again. The class takes one lock for each create and delete.
/// </summary>
internal sealed class MoonlightClientKey : IDisposable
{
    /// <summary>The name of the container of the product.</summary>
    public const string ContainerName = TransientClientKey.NamePrefix + "MoonlightClient";

    private readonly string _name;
    private readonly ILog _log;
    private readonly Lock _gate = new();
    private TransientClientKey? _key;
    private int _connections;
    private bool _closed;

    public MoonlightClientKey(string name, ILog log)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(log);
        _name = name;
        _log = log;
    }

    /// <summary>Deletes a container that an earlier run left. Call it after the instance mutex and before the first connection.</summary>
    public void SweepAtStart()
    {
        lock (_gate)
        {
            if (_connections == 0 && !_closed)
            {
                Try(() => TransientClientKey.Sweep(_name), "start");
            }
        }
    }

    /// <summary>
    /// The key for one connection, or <c>null</c> when the pair is rejected (no RSA key, no certificate or a key that does not fit). While another
    /// connection holds the container, this one uses its key; a new key comes in after the last connection ended. Dispose the result when the connection
    /// ended. Throws <see cref="CryptographicException"/> when Windows cannot store the key, and <see cref="ObjectDisposedException"/> after
    /// <see cref="Dispose"/>.
    /// </summary>
    public Connection? Open(string certificatePem, string keyPem)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
            _key ??= TransientClientKey.Create(certificatePem, keyPem, _name);
            if (_key is null)
            {
                return null;
            }

            _connections++;
            return new Connection(this, _key.Certificate);
        }
    }

    /// <summary>
    /// Deletes the container at once, also while a connection runs, and lets no later connection make one. It also tries again a delete that failed
    /// before.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            Delete();
            Try(() => TransientClientKey.Sweep(_name), "read"); // Nothing to do when the delete above, or each earlier one, worked.
        }
    }

    private void Close()
    {
        lock (_gate)
        {
            if (!_closed && --_connections == 0)
            {
                Delete();
            }
        }
    }

    // The key is gone for this object also when the delete fails: its certificate is disposed, and the next connection writes over the container.
    private void Delete()
    {
        var key = _key;
        _key = null;
        if (key is not null)
        {
            Try(key.Dispose, "read");
        }
    }

    private void Try(System.Action delete, string at)
    {
        try
        {
            delete();
        }
        catch (CryptographicException ex)
        {
            // Only the code: the text of the exception can hold the path of the container.
            _log.Warn(MoonlightCatalogFile.Src, "moonlightKeySweepFailed", new Dictionary<string, object?> { ["at"] = at, ["code"] = $"0x{ex.HResult:X8}" });
        }
    }

    /// <summary>One connection that holds the container.</summary>
    internal sealed class Connection(MoonlightClientKey owner, X509Certificate2 certificate) : IDisposable
    {
        private bool _disposed;

        public X509Certificate2 Certificate { get; } = certificate;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                owner.Close();
            }
        }
    }
}
