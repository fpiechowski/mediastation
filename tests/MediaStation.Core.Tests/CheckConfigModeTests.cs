using MediaStation.App;
using MediaStation.App.Config;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Install;

namespace MediaStation.Core.Tests;

/// <summary>
/// Backlog-34 (rule P7 of the release strategy): <c>--check-config [&lt;folder&gt;]</c> on the fixtures of <c>tools/samples/config/</c> and
/// <c>tools/samples/config/invalid/</c>. The tests call the mode as <c>CompositionRoot</c> does (parse, then run with the folder of the mode),
/// with no process; they read only the fixtures and folders under the temp folder, never the config of a device.
/// </summary>
public sealed class CheckConfigModeTests : IDisposable
{
    private const string Apps = "apps.json";
    private const string Input = "input.json";
    private const string Settings = "settings.json";

    private readonly List<string> _folders = [];

    public void Dispose()
    {
        foreach (var folder in _folders)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
                // A leftover temp folder is not a failure of the test.
            }
        }
    }

    [Fact]
    public void A_preferences_file_that_does_not_parse_gives_exit_6_and_is_not_changed()
    {
        var folder = SampleCopy();
        var path = Path.Combine(folder, "preferences.json");
        File.WriteAllText(path, "{");
        var names = Directory.GetFileSystemEntries(folder);

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.ConfigInvalid, code);
        Assert.StartsWith("preferences.json: ", Assert.Single(lines), StringComparison.Ordinal);
        Assert.Equal("{", File.ReadAllText(path));
        Assert.Equal(names, Directory.GetFileSystemEntries(folder));
    }

    [Fact]
    public void A_bad_choice_beside_an_error_is_a_warning_line_after_the_error()
    {
        var folder = SampleCopy();
        File.Delete(Path.Combine(folder, Input));
        File.Copy(Path.Combine(SampleDir(), "invalid", "settings-unknown-field.json"), Path.Combine(folder, Settings), overwrite: true);
        File.WriteAllText(Path.Combine(folder, "preferences.json"), """{ "language": "de" }""");

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.ConfigInvalid, code);
        Assert.Equal(
            ["settings.json: $.x: nieznane pole „x”", Defaulted(Input), $"warning: preferences.json: $.language: {ConfigCheck.IgnoredReason}"],
            lines);
    }

    public static TheoryData<string, string> InvalidSamples => new()
    {
        { "apps-duplicate-port.json", Apps },
        { "apps-port-out-of-range.json", Apps },
        { "input-gamepad-home-mapped.json", Input },
        { "settings-unknown-field.json", Settings },
        { "settings-update-channel-unknown.json", Settings },
    };

    [Fact]
    public void A_folder_with_the_three_valid_samples_gives_exit_0_and_one_confirmation_line()
    {
        var folder = SampleCopy();

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal([$"config ok: {Path.GetFullPath(folder)}"], lines);
    }

    [Theory]
    [MemberData(nameof(InvalidSamples))]
    public void An_invalid_sample_gives_exit_6_and_one_line_equal_to_the_one_validation_error(string sample, string file)
    {
        var folder = SampleCopy();
        File.Copy(Path.Combine(SampleDir(), "invalid", sample), Path.Combine(folder, file), overwrite: true);

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.ConfigInvalid, code);
        var error = Assert.Single(ConfigValidation.Validate(ReadFiles(folder)).Errors);
        Assert.Equal(file, error.File);
        var line = Assert.Single(lines);
        Assert.Equal($"{error.File}: {error.Path}: {error.Reason}", line);
    }

    /// <summary>P6 of the release strategy: a field that the version under check does not know is a config error, so the stable tag waits.</summary>
    [Fact]
    public void A_field_the_candidate_does_not_know_gives_exit_6_naming_settings_json()
    {
        var folder = SampleCopy();
        File.Copy(Path.Combine(SampleDir(), "invalid", "settings-unknown-field.json"), Path.Combine(folder, Settings), overwrite: true);

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.ConfigInvalid, code);
        Assert.Equal(["settings.json: $.x: nieznane pole „x”"], lines);
    }

    [Fact]
    public void A_missing_file_gives_exit_0_with_a_warning_line_after_the_confirmation()
    {
        var folder = SampleCopy();
        File.Delete(Path.Combine(folder, Input));

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal([$"config ok: {Path.GetFullPath(folder)}", "warning: input.json: brak pliku, obowiązuje wartość wbudowana"], lines);
    }

    [Fact]
    public void Without_a_folder_a_data_root_with_no_config_folder_is_a_new_installation()
    {
        var root = NewTempFolder();
        var configFolder = new DataPaths(root).Config;

        var (code, lines) = RunFromArgs(["--check-config"], () => new DataRootResolution.Resolved(root));

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal([$"config ok: {Path.GetFullPath(configFolder)}", Defaulted(Apps), Defaulted(Input), Defaulted(Settings)], lines);
        Assert.False(Directory.Exists(configFolder));
    }

    [Fact]
    public void Broken_json_gives_exit_6_naming_the_file()
    {
        var folder = SampleCopy();
        File.WriteAllText(Path.Combine(folder, Apps), "{");

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.ConfigInvalid, code);
        var line = Assert.Single(lines);
        Assert.StartsWith("apps.json: ", line, StringComparison.Ordinal);
        Assert.Contains("nieczytelny JSON", line, StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_that_does_not_exist_gives_exit_6_with_one_line_that_names_it()
    {
        var folder = Path.Combine(NewTempFolder(), "no-such-folder");

        var (code, lines) = RunFromArgs("--check-config", folder);

        Assert.Equal(ExitCode.ConfigInvalid, code);
        Assert.Equal([$"{Path.GetFullPath(folder)}: brak folderu"], lines);
    }

    [Fact]
    public void A_folder_name_that_windows_cannot_use_gives_exit_6_and_does_not_crash()
    {
        var (code, lines) = RunFromArgs("--check-config", "bad\0folder");

        Assert.Equal(ExitCode.ConfigInvalid, code);
        Assert.Equal(3, lines.Count);
        Assert.StartsWith("apps.json: nie można odczytać pliku", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("input.json: nie można odczytać pliku", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("settings.json: nie można odczytać pliku", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public void A_relative_folder_is_read_from_the_current_folder_and_named_with_its_full_path()
    {
        var folder = SampleCopy();
        var relative = Path.GetRelativePath(Environment.CurrentDirectory, folder);

        var (code, lines) = RunFromArgs("--check-config", relative);

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal([$"config ok: {Path.GetFullPath(folder)}"], lines);
    }

    [Fact]
    public void Without_a_folder_the_mode_reads_the_config_folder_of_the_resolved_data_root()
    {
        var root = NewTempFolder();
        var configFolder = new DataPaths(root).Config;
        CopySamples(configFolder);
        var resolveCalls = 0;

        var (code, lines) = RunFromArgs(
            ["--check-config"],
            () =>
            {
                resolveCalls++;
                return new DataRootResolution.Resolved(root);
            });

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal([$"config ok: {Path.GetFullPath(configFolder)}"], lines);
        Assert.Equal(1, resolveCalls);
    }

    [Fact]
    public void Without_a_folder_an_invalid_install_file_gives_exit_10_and_reads_no_config_file()
    {
        var (code, lines) = RunFromArgs(["--check-config"], () => new DataRootResolution.Invalid("install.json cannot be read: locked"));

        Assert.Equal(ExitCode.InstallInvalid, code);
        Assert.Equal(["install.json: install.json cannot be read: locked"], lines);
    }

    [Fact]
    public void With_a_folder_the_install_file_is_not_resolved()
    {
        var folder = SampleCopy();

        var (code, _) = RunFromArgs(["--check-config", folder], () => throw new InvalidOperationException("install.json must not be read with a folder"));

        Assert.Equal(ExitCode.Ok, code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("settings-unknown-field.json")]
    [InlineData("missing-input")]
    public void The_mode_changes_nothing_in_the_folder(string? scenario)
    {
        var folder = SampleCopy();
        if (scenario == "missing-input")
        {
            File.Delete(Path.Combine(folder, Input));
        }
        else if (scenario is not null)
        {
            File.Copy(Path.Combine(SampleDir(), "invalid", scenario), Path.Combine(folder, Settings), overwrite: true);
        }

        var before = Snapshot(folder);

        RunFromArgs("--check-config", folder);

        Assert.Equal(before, Snapshot(folder));
    }

    [Fact]
    public void Every_line_is_written_with_the_line_terminator_of_the_writer()
    {
        var folder = SampleCopy();
        File.Delete(Path.Combine(folder, Input));
        File.Delete(Path.Combine(folder, Settings));
        using var output = new StringWriter { NewLine = "\n" };

        CheckConfigMode.Run(folder, () => throw new InvalidOperationException("not expected"), output);

        Assert.Equal($"config ok: {Path.GetFullPath(folder)}\n{Defaulted(Input)}\n{Defaulted(Settings)}\n", output.ToString());
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private static string Defaulted(string file) => $"warning: {file}: {ConfigCheck.DefaultedReason}";

    private static (ExitCode Code, IReadOnlyList<string> Lines) RunFromArgs(params string[] args) =>
        RunFromArgs(args, () => throw new InvalidOperationException("install.json must not be read with a folder"));

    /// <summary>What <c>CompositionRoot.Start</c> does: parse the arguments, then run the mode with the folder the parser took.</summary>
    private static (ExitCode Code, IReadOnlyList<string> Lines) RunFromArgs(string[] args, Func<DataRootResolution> resolveDataRoot)
    {
        var parsed = Assert.IsType<CliParseResult.Parsed>(CliArgs.Parse(args));
        var mode = Assert.IsType<CliMode.CheckConfig>(parsed.Mode);
        using var output = new StringWriter { NewLine = "\n" };

        var code = CheckConfigMode.Run(mode.Directory, resolveDataRoot, output);

        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return (code, lines);
    }

    private static IReadOnlyDictionary<string, ConfigFileState> ReadFiles(string folder) =>
        ConfigFileReader.ReadAll(folder, ConfigPreflight.RequiredFiles);

    private string SampleCopy()
    {
        var folder = Path.Combine(NewTempFolder(), "config");
        CopySamples(folder);
        return folder;
    }

    private static void CopySamples(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var name in new[] { Apps, Input, Settings })
        {
            File.Copy(Path.Combine(SampleDir(), name), Path.Combine(folder, name));
        }
    }

    private string NewTempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "mediastation-check-config-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        _folders.Add(folder);
        return folder;
    }

    private static List<string> Snapshot(string folder) =>
        Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(path => File.Exists(path)
                ? $"{path}|{new FileInfo(path).Length}|{File.GetLastWriteTimeUtc(path).Ticks}"
                : $"{path}|dir")
            .ToList();

    private static string SampleDir() => Path.Combine(RepoRoot(), "tools", "samples", "config");

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }
}
