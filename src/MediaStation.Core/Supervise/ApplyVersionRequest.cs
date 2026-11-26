using System;
using System.Text.Json;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The file <c>staging\apply-version.request.json</c> (ticket 11.11): <c>MediaStation.exe --apply-version &lt;path&gt;</c> leaves it
/// in the data root; the running child takes it and sends <c>ApplyVersionRequested</c> to the Orchestrator. A file, not a named
/// object, because AD-17 names the kernel objects of the supervisor pair by the supervisor's pid.
/// </summary>
public static class ApplyVersionRequest
{
    public const int SchemaVersion = 1;

    public const string FileName = "apply-version.request.json";

    public static string Serialize(string path) =>
        JsonSerializer.Serialize(new { schemaVersion = SchemaVersion, path });

    public static RequestParse<string> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new RequestParse<string>.Invalid("notAnObject");
            }

            if (!root.TryGetProperty("schemaVersion", out var schema) || schema.ValueKind != JsonValueKind.Number
                || !schema.TryGetInt32(out var number) || number != SchemaVersion)
            {
                return new RequestParse<string>.Invalid("badSchemaVersion");
            }

            if (!root.TryGetProperty("path", out var path) || path.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(path.GetString()))
            {
                return new RequestParse<string>.Invalid("noPath");
            }

            return new RequestParse<string>.Parsed(path.GetString()!);
        }
        catch (JsonException)
        {
            return new RequestParse<string>.Invalid("notJson");
        }
    }
}
