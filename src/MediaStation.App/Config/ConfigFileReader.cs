using System.IO;
using System.Text;
using MediaStation.Core.Config;

namespace MediaStation.App.Config;

/// <summary>
/// Czyta pliki configu z dysku i zamienia wyjątki I/O na <see cref="ConfigFileState"/>; Core dostaje tylko treść albo stan.
/// </summary>
public static class ConfigFileReader
{
    public static IReadOnlyDictionary<string, ConfigFileState> ReadAll(string configDir, IEnumerable<string> fileNames)
    {
        var result = new Dictionary<string, ConfigFileState>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in fileNames)
        {
            result[name] = Read(Path.Combine(configDir, name));
        }

        return result;
    }

    public static ConfigFileState Read(string path) => Read(path, out _);

    /// <summary>As <see cref="Read(string)"/>, and gives the bytes of a file that was read.</summary>
    public static ConfigFileState Read(string path, out byte[]? bytes)
    {
        try
        {
            bytes = File.ReadAllBytes(path);
            using var text = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return new ConfigFileState.Present(text.ReadToEnd());
        }
        catch (Exception ex) when (ConfigFileState.FromReadError(ex) is { } state)
        {
            bytes = null;
            return state;
        }
    }
}
