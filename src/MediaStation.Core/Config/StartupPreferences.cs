using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>
/// The result of the startup table. <see cref="Initial"/> is the change that App writes after the first readiness, or <c>null</c>
/// when the file exists. <see cref="Preferences"/> is <c>null</c> exactly when <see cref="Error"/> is set.
/// </summary>
public sealed record StartupResult(Preferences? Preferences, InitializePreferences? Initial, IReadOnlyList<string> Ignored, ConfigError? Error);

/// <summary>The startup table of AD-24: a pure function of the state of the files of <c>config\</c>.</summary>
public static class StartupPreferences
{
    /// <summary>The name that the home of the author had before the choices moved to a file. No other source line holds it.</summary>
    private const string MigrationUserName = "Eliza";

    /// <summary>A technical file is present when it is not missing, also when it is not valid.</summary>
    public static bool HasTechnicalFile(IReadOnlyDictionary<string, ConfigFileState> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        return ConfigPreflight.RequiredFiles.Any(name => files.TryGetValue(name, out var state) && state is not ConfigFileState.Missing);
    }

    public static StartupResult Resolve(ConfigFileState preferences, bool hasTechnicalFile)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        if (preferences is ConfigFileState.Missing)
        {
            var start = hasTechnicalFile
                ? new Preferences(UiLanguage.Pl, MigrationUserName, WizardPreference.Done)
                : Preferences.NewInstall;
            return new StartupResult(start, new InitializePreferences(start), [], null);
        }

        if (preferences is ConfigFileState.Present present)
        {
            var read = PreferencesReader.Read(present.Text, hasTechnicalFile);
            return new StartupResult(read.Preferences, null, read.Ignored, read.Error);
        }

        return new StartupResult(null, null, [], ConfigPreflight.CheckFile(Preferences.FileName, preferences));
    }
}
