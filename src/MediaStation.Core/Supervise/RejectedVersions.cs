using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace MediaStation.Core.Supervise;

/// <summary>One entry of the list of rejected versions: a version that did not report readiness <see cref="FailedStarts"/> times in a row.</summary>
public sealed record RejectedVersion(string Version, DateTimeOffset RejectedAt, string Reason, int FailedStarts);

/// <summary>
/// The list of rejected versions (AD-17, ticket 11.12): <c>&lt;data root&gt;\rejected-versions.json</c>, outside the version folders, <c>config\</c>,
/// <c>data\</c>, <c>profiles\</c> and <c>logs\</c>. The supervisor writes it when it rolls back; the Updater (ticket 13) reads it, so a
/// rejected version is not proposed again. The format lives in Core for both. Pure: text in, text out.
/// </summary>
public static class RejectedVersions
{
    public const string FileName = "rejected-versions.json";

    public const int SchemaVersion = 1;

    /// <summary>The reason of a version that did not report readiness the allowed number of times.</summary>
    public const string NotReady = "notReady";

    /// <summary>The list in the text, or the reason the text is not a list (<c>notJson</c>, <c>notAnObject</c>, <c>badSchemaVersion</c>, <c>badVersions</c>, <c>badEntry</c>).</summary>
    public static RequestParse<IReadOnlyList<RejectedVersion>> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Invalid("notAnObject");
            }

            if (!root.TryGetProperty("schemaVersion", out var schema) || schema.ValueKind != JsonValueKind.Number
                || !schema.TryGetInt32(out var number) || number != SchemaVersion)
            {
                return Invalid("badSchemaVersion");
            }

            if (!root.TryGetProperty("versions", out var versions) || versions.ValueKind != JsonValueKind.Array)
            {
                return Invalid("badVersions");
            }

            var list = new List<RejectedVersion>();
            foreach (var item in versions.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String
                    || !VersionFolder.IsValidName(version.GetString())
                    || !item.TryGetProperty("rejectedAt", out var at) || at.ValueKind != JsonValueKind.String
                    || !DateTimeOffset.TryParse(at.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var rejectedAt)
                    || !item.TryGetProperty("reason", out var reason) || reason.ValueKind != JsonValueKind.String
                    || !item.TryGetProperty("failedStarts", out var failed) || failed.ValueKind != JsonValueKind.Number
                    || !failed.TryGetInt32(out var failedStarts))
                {
                    return Invalid("badEntry");
                }

                list.Add(new RejectedVersion(version.GetString()!, rejectedAt, reason.GetString()!, failedStarts));
            }

            return new RequestParse<IReadOnlyList<RejectedVersion>>.Parsed(list);
        }
        catch (JsonException)
        {
            return Invalid("notJson");
        }
    }

    /// <summary>The list with the version added; a version already on the list (any case) is not added twice and keeps its first entry.</summary>
    public static IReadOnlyList<RejectedVersion> Add(IReadOnlyList<RejectedVersion> list, string version, DateTimeOffset rejectedAt, int failedStarts)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(version);

        return Contains(list, version) ? list : [.. list, new RejectedVersion(version, rejectedAt, NotReady, failedStarts)];
    }

    public static bool Contains(IReadOnlyList<RejectedVersion> list, string version)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(version);

        return list.Any(entry => string.Equals(entry.Version, version, StringComparison.OrdinalIgnoreCase));
    }

    public static string Serialize(IReadOnlyList<RejectedVersion> list)
    {
        ArgumentNullException.ThrowIfNull(list);

        return JsonSerializer.Serialize(new
        {
            schemaVersion = SchemaVersion,
            versions = list.Select(entry => new
            {
                version = entry.Version,
                rejectedAt = entry.RejectedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                reason = entry.Reason,
                failedStarts = entry.FailedStarts,
            }),
        });
    }

    private static RequestParse<IReadOnlyList<RejectedVersion>> Invalid(string reason) =>
        new RequestParse<IReadOnlyList<RejectedVersion>>.Invalid(reason);
}
