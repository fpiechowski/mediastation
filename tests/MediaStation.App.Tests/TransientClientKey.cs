using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MediaStation.App.Tests;

/// <summary>
/// Prototype of the spike of ticket 3.1. Ticket 3.3 moves it to <c>src/</c>. SChannel does not accept a client key that is only in memory (see the Notes
/// of ticket 3.1). Therefore the private key of <see cref="Certificate"/> is in a named CNG container of the user until <see cref="Dispose"/> deletes the
/// container. After a crash the container stays on disk, and <see cref="Sweep"/> deletes it by name. One container name has one owner. A caller never
/// gives the name of a key of another program.
/// </summary>
internal sealed class TransientClientKey : IDisposable
{
    private static readonly CngProvider Provider = CngProvider.MicrosoftSoftwareKeyStorageProvider;

    private static readonly CngKeyBlobFormat PrivateBlobFormat = new("RSAFULLPRIVATEBLOB");

    private readonly string _name;

    private bool _disposed;

    private TransientClientKey(string name, X509Certificate2 certificate)
    {
        _name = name;
        Certificate = certificate;
    }

    /// <summary>The certificate with its private key in the container.</summary>
    public X509Certificate2 Certificate { get; }

    /// <summary>
    /// Puts the RSA key of <paramref name="keyPem"/> in the container <paramref name="name"/> and joins it to the certificate of
    /// <paramref name="certPem"/>. A container that has this name already is replaced. Returns <c>null</c>, and makes no container, when
    /// <paramref name="keyPem"/> holds no RSA private key.
    /// </summary>
    public static TransientClientKey? Create(string certPem, string keyPem, string name)
    {
        var blob = PrivateBlob(keyPem);
        if (blob is null)
        {
            return null;
        }

        using var publicCertificate = X509Certificate2.CreateFromPem(certPem);
        var creation = new CngKeyCreationParameters
        {
            ExportPolicy = CngExportPolicies.None,
            KeyCreationOptions = CngKeyCreationOptions.OverwriteExistingKey,
            Provider = Provider,
        };
        creation.Parameters.Add(new CngProperty(PrivateBlobFormat.Format, blob, CngPropertyOptions.None));

        using var key = CngKey.Create(CngAlgorithm.Rsa, name, creation);
        CryptographicOperations.ZeroMemory(blob);
        try
        {
            using var rsa = new RSACng(key);
            return new TransientClientKey(name, publicCertificate.CopyWithPrivateKey(rsa));
        }
        catch
        {
            key.Delete(); // The key does not fit the certificate: nothing stays.
            throw;
        }
    }

    /// <summary>Deletes the container <paramref name="name"/>. Does nothing when there is none.</summary>
    public static void Sweep(string name)
    {
        if (!CngKey.Exists(name, Provider))
        {
            return;
        }

        using var key = CngKey.Open(name, Provider);
        key.Delete();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Certificate.Dispose();
        Sweep(_name);
        _disposed = true; // Only after the delete, so a caller can try again when the delete throws.
    }

    private static byte[]? PrivateBlob(string keyPem)
    {
        try
        {
            using var rsa = new RSACng();
            rsa.ImportFromPem(keyPem);
            return rsa.Key.Export(PrivateBlobFormat);
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            return null; // Not an RSA private key.
        }
    }
}
