using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// One client key of Moonlight in a named CNG container of the user (AD-29). SChannel does not accept a client key that is only in memory (see the Notes
/// of ticket 3.1). Therefore the private key of <see cref="Certificate"/> is in the container until <see cref="Dispose"/> deletes it. After a crash the
/// container stays on disk, and <see cref="Sweep"/> deletes it by name. One container name has one owner (<see cref="MoonlightClientKey"/>): the delete is
/// by name, so an old instance would delete the key of a new one. A name must start with <see cref="NamePrefix"/>, so no call can touch a key of another
/// program.
/// </summary>
internal sealed class TransientClientKey : IDisposable
{
    public const string NamePrefix = "MediaStation.";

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
    /// <paramref name="certPem"/>. A container that has this name already is replaced. The pair is rejected, with <c>null</c> and no change of a
    /// container, when <paramref name="certPem"/> holds no certificate, <paramref name="keyPem"/> holds no RSA private key or the two do not fit.
    /// Throws <see cref="CryptographicException"/> when Windows cannot export or store the key.
    /// </summary>
    public static TransientClientKey? Create(string certPem, string keyPem, string name)
    {
        CheckName(name);

        // ImportFromPem also takes a public key, and only the export of its private part would fail then, as an error of the key store.
        if (!keyPem.Contains("PRIVATE KEY", StringComparison.Ordinal))
        {
            return null;
        }

        using var rsa = new RSACng();
        X509Certificate2 publicCertificate;
        try
        {
            rsa.ImportFromPem(keyPem);
            publicCertificate = X509Certificate2.CreateFromPem(certPem);
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            return null; // Not an RSA private key, or not a certificate.
        }

        using (publicCertificate)
        {
            if (!publicCertificate.PublicKey.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(rsa.ExportSubjectPublicKeyInfo()))
            {
                return null; // The key does not fit the certificate.
            }

            var blob = rsa.Key.Export(PrivateBlobFormat);
            try
            {
                return Store(publicCertificate, blob, name);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(blob); // CngProperty has its own copy, and the PEM text stays too: this only makes the copies fewer.
            }
        }
    }

    /// <summary>Deletes the container <paramref name="name"/>. Does nothing when there is none.</summary>
    public static void Sweep(string name)
    {
        CheckName(name);
        if (!CngKey.Exists(name, Provider))
        {
            return;
        }

        try
        {
            using var key = CngKey.Open(name, Provider);
            key.Delete();
        }
        catch (CryptographicException) when (!CngKey.Exists(name, Provider))
        {
            // Another thread or process deleted it first.
        }
    }

    /// <summary>
    /// Deletes the container. Throws <see cref="CryptographicException"/> when Windows refuses the delete; the caller can then call it again, or leave the
    /// container to the next <see cref="Sweep"/>.
    /// </summary>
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

    private static void CheckName(string name)
    {
        if (!name.StartsWith(NamePrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException("The container name must start with " + NamePrefix, nameof(name));
        }
    }

    private static TransientClientKey Store(X509Certificate2 publicCertificate, byte[] blob, string name)
    {
        var creation = new CngKeyCreationParameters
        {
            ExportPolicy = CngExportPolicies.None,
            KeyCreationOptions = CngKeyCreationOptions.OverwriteExistingKey,
            Provider = Provider,
        };
        creation.Parameters.Add(new CngProperty(PrivateBlobFormat.Format, blob, CngPropertyOptions.None));

        using var key = CngKey.Create(CngAlgorithm.Rsa, name, creation);
        try
        {
            using var rsa = new RSACng(key);
            return new TransientClientKey(name, publicCertificate.CopyWithPrivateKey(rsa));
        }
        catch
        {
            try
            {
                key.Delete();
            }
            catch (CryptographicException)
            {
                // The first error is the one to report. The next sweep by name deletes the container.
            }

            throw;
        }
    }
}
