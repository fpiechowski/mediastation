using System;
using System.Text.Json;

namespace MediaStation.Core.Supervise;

/// <summary>Result of reading a request file: the value, or the reason the text is not a request.</summary>
public abstract record RequestParse<T>
{
    private RequestParse()
    {
    }

    public sealed record Parsed(T Value) : RequestParse<T>;

    public sealed record Invalid(string Reason) : RequestParse<T>;
}

/// <summary>
/// The file <c>staging\handoff-&lt;supervisorPid&gt;.json</c> (ticket 11.11): the child leaves it for its supervisor before it exits
/// with <c>ExitCode.ApplyVersion</c>. It carries the name of the version, never a path (AD-17: no paths between the
/// processes of the pair); the supervisor builds the path from its own install root and checks it again.
/// </summary>
public static class HandoffRequest
{
    public const int SchemaVersion = 1;

    public static string FileName(int supervisorPid) =>
        $"handoff-{supervisorPid.ToString(System.Globalization.CultureInfo.InvariantCulture)}.json";

    public static string Serialize(string version) =>
        JsonSerializer.Serialize(new { schemaVersion = SchemaVersion, version });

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

            if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String
                || !VersionFolder.IsValidName(version.GetString()))
            {
                return new RequestParse<string>.Invalid("invalidVersionName");
            }

            return new RequestParse<string>.Parsed(version.GetString()!);
        }
        catch (JsonException)
        {
            return new RequestParse<string>.Invalid("notJson");
        }
    }
}
