using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace MediaStation.Core.Supervise;

/// <summary>One entry of the list of rejected versions: a version that did not report readiness <see cref="FailedStarts"/> times in a row.</summary>
public sealed record RejectedVersion(string Version, DateTimeOffset RejectedAt, string Reason, int FailedStarts);

/// <summary>An entry that <see cref="RejectedVersions.ClearOnReady"/> removed, with the reason (<see cref="RejectedVersions.VersionReady"/>, <see cref="RejectedVersions.ConfigRecovered"/> or <see cref="RejectedVersions.ConfigChanged"/>).</summary>
public sealed record RemovedVersion(RejectedVersion Entry, string Reason);

/// <summary>The result of <see cref="RejectedVersions.ClearOnReady"/>: the entries that stay and the entries that go.</summary>
public sealed record ClearedList(IReadOnlyList<RejectedVersion> Kept, IReadOnlyList<RemovedVersion> Removed);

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

    /// <summary>The reason of a version whose child showed the config error screen on probation (AD-17, ticket 14.4, DW-376): the version is good, the config is not.</summary>
    public const string ConfigErrors = "configErrors";

    /// <summary>The reason a <see cref="ClearOnReady"/> removed the entry of the running version: the version reported readiness.</summary>
    public const string VersionReady = "versionReady";

    /// <summary>The reason a <see cref="ClearOnReady"/> removed a <see cref="ConfigErrors"/> entry: a file of <c>config\</c> was written after the rejection.</summary>
    public const string ConfigChanged = "configChanged";

    /// <summary>The reason a <see cref="ClearOnReady"/> removed a <see cref="ConfigErrors"/> entry: this readiness came after a repair on the config error screen (AD-17, DW-594).</summary>
    public const string ConfigRecovered = "configRecovered";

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

    /// <summary>
    /// The list with the version added. A version already on the list (any case) gets its entry replaced in the same place (AD-17, ticket 14.4: a new rejection replaces the entry), so the order
    /// of the list does not change and a version is never on it twice.
    /// </summary>
    public static IReadOnlyList<RejectedVersion> Add(IReadOnlyList<RejectedVersion> list, string version, DateTimeOffset rejectedAt, int failedStarts, string reason = NotReady)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(reason);

        var entry = new RejectedVersion(version, rejectedAt, reason, failedStarts);
        var index = -1;
        for (var i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Version, version, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return [.. list, entry];
        }

        var replaced = list.ToList();
        replaced[index] = entry;
        return replaced;
    }

    /// <summary>
    /// The list after a child of <paramref name="currentVersion"/> reported readiness (AD-17, ticket 14.4): (a) a <see cref="ConfigErrors"/> entry whose <c>RejectedAt</c> is earlier than
    /// <paramref name="configWrittenAt"/> goes (the config changed since the rejection; <c>null</c> skips this rule), (b) the entry of the running version goes, in any case,
    /// (c) with <paramref name="configRecovered"/> (the first readiness after a restart from the config error screen) every <see cref="ConfigErrors"/> entry goes. Other entries stay.
    /// </summary>
    public static ClearedList ClearOnReady(IReadOnlyList<RejectedVersion> list, string currentVersion, DateTimeOffset? configWrittenAt, bool configRecovered = false)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(currentVersion);

        var kept = new List<RejectedVersion>();
        var removed = new List<RemovedVersion>();
        foreach (var entry in list)
        {
            if (string.Equals(entry.Version, currentVersion, StringComparison.OrdinalIgnoreCase))
            {
                removed.Add(new RemovedVersion(entry, VersionReady));
            }
            else if (configRecovered && entry.Reason == ConfigErrors)
            {
                removed.Add(new RemovedVersion(entry, ConfigRecovered));
            }
            else if (configWrittenAt is { } written && entry.Reason == ConfigErrors && entry.RejectedAt < written)
            {
                removed.Add(new RemovedVersion(entry, ConfigChanged));
            }
            else
            {
                kept.Add(entry);
            }
        }

        return new ClearedList(kept, removed);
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
