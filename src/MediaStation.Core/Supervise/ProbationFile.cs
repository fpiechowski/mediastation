using System;
using System.Text.Json;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The probation of a version (AD-17, ticket 14.3, DW-328): <paramref name="Version"/> is the version that is on probation, <paramref name="RollbackTo"/> the version to go back to and
/// <paramref name="FailedStarts"/> the failed starts of <paramref name="Version"/> so far, counted over restarts of Windows and logoffs.
/// </summary>
public sealed record ProbationRecord(string Version, string RollbackTo, int FailedStarts);

/// <summary>
/// The probation file (AD-17, ticket 14.3, DW-328): <c>&lt;data root&gt;\probation.json</c>, outside the version folders, <c>config\</c>, <c>data\</c>, <c>profiles\</c> and <c>logs\</c>.
/// It keeps the probation across a restart of Windows and a logoff, because the action of the scheduled task has no <c>--rollback-to</c>. The format lives in Core. Pure: text in, text out.
/// </summary>
public static class ProbationFile
{
    public const string FileName = "probation.json";

    public const int SchemaVersion = 1;

    /// <summary>The record in the text, or the reason the text is not one (<c>notJson</c>, <c>notAnObject</c>, <c>badSchemaVersion</c>, <c>invalidVersionName</c>, <c>invalidRollbackTo</c>, <c>badFailedStarts</c>).</summary>
    public static RequestParse<ProbationRecord> Parse(string text)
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

            if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String || !VersionFolder.IsValidName(version.GetString()))
            {
                return Invalid("invalidVersionName");
            }

            if (!root.TryGetProperty("rollbackTo", out var rollbackTo) || rollbackTo.ValueKind != JsonValueKind.String || !VersionFolder.IsValidName(rollbackTo.GetString()))
            {
                return Invalid("invalidRollbackTo");
            }

            if (!root.TryGetProperty("failedStarts", out var failed) || failed.ValueKind != JsonValueKind.Number
                || !failed.TryGetInt32(out var failedStarts) || failedStarts < 0)
            {
                return Invalid("badFailedStarts");
            }

            return new RequestParse<ProbationRecord>.Parsed(new ProbationRecord(version.GetString()!, rollbackTo.GetString()!, failedStarts));
        }
        catch (JsonException)
        {
            return Invalid("notJson");
        }
    }

    public static string Serialize(ProbationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return JsonSerializer.Serialize(new
        {
            schemaVersion = SchemaVersion,
            version = record.Version,
            rollbackTo = record.RollbackTo,
            failedStarts = record.FailedStarts,
        });
    }

    private static RequestParse<ProbationRecord> Invalid(string reason) => new RequestParse<ProbationRecord>.Invalid(reason);
}

/// <summary>What the supervisor found when it read the probation file at its start.</summary>
public abstract record ProbationRead
{
    private ProbationRead()
    {
    }

    /// <summary>There is no file.</summary>
    public sealed record None : ProbationRead;

    /// <summary>The file could not be read (<c>readFailed</c>, with the last exception; the supervisor tries three times, the readiness gate once) or is wrong (the reason of <see cref="ProbationFile.Parse"/>).</summary>
    public sealed record Unreadable(string Reason, Exception? Exception = null) : ProbationRead;

    public sealed record Parsed(ProbationRecord Record) : ProbationRead;
}

/// <summary>
/// What the supervisor does with the probation at its start (<see cref="ProbationStart.Resolve"/>): the version to go back to (<c>null</c> means no probation) and the failed starts to begin with,
/// whether to write the file, whether the probation comes from the file and not from the flag, and the version of a file that belongs to another version (<c>null</c> when there is none).
/// </summary>
public sealed record ProbationStartPlan(string? RollbackTo, int FailedStarts, bool Write, bool Resumed, string? StaleVersion);

/// <summary>The decision of the supervisor at its start (AD-17, ticket 14.3, the Read rule): pure, so a test needs no disk.</summary>
public static class ProbationStart
{
    /// <summary>
    /// The flag <c>--rollback-to</c> (<paramref name="flagRollbackTo"/>) and the file of the current version give the probation. When both have a <c>rollbackTo</c> and it differs, the flag wins, the count
    /// starts at 0 and the file is written again. A file that cannot be read is no file of this version: the flag writes it again, and without the flag there is no probation. A file of
    /// another version is stale.
    /// </summary>
    public static ProbationStartPlan Resolve(string? flagRollbackTo, string currentVersion, ProbationRead read)
    {
        ArgumentNullException.ThrowIfNull(currentVersion);
        ArgumentNullException.ThrowIfNull(read);

        var flag = VersionFolder.IsValidName(flagRollbackTo) ? flagRollbackTo : null;
        var parsed = (read as ProbationRead.Parsed)?.Record;
        var own = parsed is not null && Same(parsed.Version, currentVersion) ? parsed : null;
        var stale = parsed is not null && own is null ? parsed.Version : null;

        if (flag is not null)
        {
            return own is not null && Same(own.RollbackTo, flag)
                ? new ProbationStartPlan(flag, own.FailedStarts, Write: false, Resumed: false, stale)
                : new ProbationStartPlan(flag, 0, Write: true, Resumed: false, stale);
        }

        return own is not null
            ? new ProbationStartPlan(own.RollbackTo, own.FailedStarts, Write: false, Resumed: true, stale)
            : new ProbationStartPlan(null, 0, Write: false, Resumed: false, stale);
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
