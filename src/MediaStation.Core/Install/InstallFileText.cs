using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MediaStation.Core.Install;

/// <summary>The text of <c>install.json</c> (AD-17) that <c>--register</c> writes; <see cref="DataRootResolution"/> is its one reader.</summary>
public static class InstallFileText
{
    // The relaxed encoder keeps letters such as "ł" readable in a file that a person can open.
    private static readonly JsonWriterOptions Options = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="dataRoot">The data root that the caller asked for; <c>null</c> leaves the field out, which means the default data root.</param>
    /// <param name="taskName">The scheduled task of the installation.</param>
    public static string Create(string? dataRoot, string taskName)
    {
        ArgumentException.ThrowIfNullOrEmpty(taskName);

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, Options))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", DataRootResolution.SchemaVersion);
            if (dataRoot is not null)
            {
                writer.WriteString("dataRoot", dataRoot);
            }

            writer.WriteString("taskName", taskName);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
