using System.IO;
using System.Text.Json;
using MediaStation.App.Hosts.Catalog;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// The store of Moonlight of <c>tests/fixtures/moonlight/store/hosts.json</c> (ticket 3.10) in a registry key of a test, with certificates and a key that the
/// test makes at run time.
/// </summary>
internal static class MoonlightStoreFixture
{
    public const string Uuid = "00000000-0000-4000-8000-000000000001";
    public const string Name = "TEST-PC-1";
    public const string LocalAddress = "127.0.0.1";
    public const string RemoteAddress = "203.0.113.7";

    public static string Json() => File.ReadAllText(Path.Combine(RepoRoot(), "tests", "fixtures", "moonlight", "store", "hosts.json"));

    /// <summary>Writes the fixture under <see cref="MoonlightStoreReader.KeyPath"/> of <paramref name="root"/>.</summary>
    public static void Write(RegistryKey root, (string Certificate, string Key) client, string serverCertificate)
    {
        using var store = root.CreateSubKey(MoonlightStoreReader.KeyPath);
        using var document = JsonDocument.Parse(Json());
        foreach (var entry in document.RootElement.GetProperty("keys").EnumerateArray())
        {
            var path = entry.GetProperty("path").GetString()!;
            using var key = store.CreateSubKey(path);
            foreach (var value in entry.GetProperty("values").EnumerateArray())
            {
                var name = value.GetProperty("name").GetString()!;
                var data = value.GetProperty("value");
                switch (value.GetProperty("kind").GetString())
                {
                    case "String":
                        var text = data.GetString()!
                            .Replace("{{clientCertificate}}", client.Certificate, StringComparison.Ordinal)
                            .Replace("{{clientKey}}", client.Key, StringComparison.Ordinal)
                            .Replace("{{serverCertificate}}", serverCertificate, StringComparison.Ordinal);
                        key.SetValue(name, text, RegistryValueKind.String);
                        break;
                    case "DWord":
                        key.SetValue(name, data.GetInt32(), RegistryValueKind.DWord);
                        break;
                    case "QWord":
                        key.SetValue(name, data.GetInt64(), RegistryValueKind.QWord);
                        break;
                    case "Binary":
                        key.SetValue(name, data.GetBytesFromBase64(), RegistryValueKind.Binary);
                        break;
                    case var kind:
                        throw new InvalidOperationException($"The fixture has the kind {kind}.");
                }
            }
        }
    }

    private static string RepoRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }
}
