using System;
using System.Text.Json;
using MediaStation.Core.Config;

namespace MediaStation.Core.Install;

/// <summary>What the host found at <c>..\install.json</c> (beside the version folder); the file I/O stays in App (AD-3).</summary>
public abstract record InstallFile
{
    private InstallFile()
    {
    }

    /// <summary>There is no such file: a build run from <c>bin\</c> or a publish folder.</summary>
    public sealed record Missing : InstallFile;

    /// <summary>The path exists but could not be read (locked, a directory, an I/O error).</summary>
    public sealed record Unreadable(string Reason) : InstallFile;

    /// <summary>The whole text of the file.</summary>
    public sealed record Text(string Json) : InstallFile;
}

/// <summary>The data root the process works in, or the reason <c>install.json</c> cannot be trusted.</summary>
public abstract record DataRootResolution
{
    /// <summary>The folder name under <c>LocalApplicationData</c> (AD-17): the only place that knows it.</summary>
    public const string DefaultFolderName = "MediaStation";

    /// <summary>The supported <c>schemaVersion</c> of <c>install.json</c>.</summary>
    public const int SchemaVersion = 1;

    private DataRootResolution()
    {
    }

    public sealed record Resolved(string DataRoot) : DataRootResolution;

    public sealed record Invalid(string Reason) : DataRootResolution;

    /// <summary>
    /// AD-17: the data root is the default folder unless <c>install.json</c> names another one. A missing file is the default;
    /// a file that cannot be read or does not hold what the contract says is <see cref="Invalid"/> and never falls back to the
    /// default (the process would work in data that is not the installed one's).
    /// </summary>
    public static DataRootResolution Resolve(InstallFile file, string localApplicationData)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(localApplicationData);

        return file switch
        {
            InstallFile.Missing => new Resolved(DefaultRoot(localApplicationData)),
            InstallFile.Unreadable unreadable => new Invalid($"install.json cannot be read: {unreadable.Reason}"),
            InstallFile.Text text => FromText(text.Json, localApplicationData),
            _ => throw new ArgumentOutOfRangeException(nameof(file)),
        };
    }

    private static string DefaultRoot(string localApplicationData) =>
        localApplicationData.TrimEnd('\\', '/') + "\\" + DefaultFolderName;

    private static DataRootResolution FromText(string json, string localApplicationData)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new Invalid("install.json is not a JSON object");
            }

            if (!root.TryGetProperty("schemaVersion", out var version))
            {
                return new Invalid("install.json has no schemaVersion");
            }

            if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != SchemaVersion)
            {
                return new Invalid($"install.json schemaVersion must be the number {SchemaVersion}");
            }

            if (!root.TryGetProperty("dataRoot", out var dataRoot))
            {
                return new Resolved(DefaultRoot(localApplicationData));
            }

            if (dataRoot.ValueKind != JsonValueKind.String)
            {
                return new Invalid("install.json dataRoot must be a string");
            }

            var value = dataRoot.GetString()!;
            if (string.IsNullOrWhiteSpace(value) || !WindowsPaths.IsFullyQualified(value))
            {
                return new Invalid("install.json dataRoot must be a fully qualified path");
            }

            return new Resolved(value);
        }
        catch (JsonException ex)
        {
            return new Invalid($"install.json is not valid JSON: {ex.Message}");
        }
    }
}
