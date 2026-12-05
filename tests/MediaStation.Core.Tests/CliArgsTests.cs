using MediaStation.Core.Cli;

namespace MediaStation.Core.Tests;

public class CliArgsTests
{
    [Fact]
    public void No_args_is_run_mode()
    {
        var mode = ParsedMode();

        Assert.IsType<CliMode.Run>(mode);
        Assert.Equal("run", mode.LogName);
    }

    [Fact]
    public void Smoke_with_app_id_is_smoke_mode()
    {
        var mode = ParsedMode("--smoke", "netflix");

        var smoke = Assert.IsType<CliMode.Smoke>(mode);
        Assert.Equal("netflix", smoke.AppId);
        Assert.Equal("smoke", mode.LogName);
    }

    [Fact]
    public void Smoke_keeps_inner_dashes_of_app_id()
    {
        var smoke = Assert.IsType<CliMode.Smoke>(ParsedMode("--smoke", "plex-htpc"));

        Assert.Equal("plex-htpc", smoke.AppId);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("a b")]
    [InlineData("Netflix-PL")]
    [InlineData("netflix\n")]
    [InlineData("a--b")]
    [InlineData("a-")]
    [InlineData("1a")]
    public void Smoke_with_app_id_outside_the_rule_is_invalid(string appId)
    {
        Assert.Equal($"appId „{appId}” nie jest w kebab-case (np. „netflix”, „plex-htpc”)", InvalidReason("--smoke", appId));
    }

    [Fact]
    public void Calibrate_input_is_calibrate_mode()
    {
        var mode = ParsedMode("--calibrate-input");

        var calibrate = Assert.IsType<CliMode.CalibrateInput>(mode);
        Assert.False(calibrate.PickKeyboard);
        Assert.Equal("calibrateInput", mode.LogName);
    }

    [Fact]
    public void Calibrate_input_with_pick_keyboard_is_calibrate_mode_with_the_pick()
    {
        var mode = ParsedMode("--calibrate-input", "--pick-keyboard");

        var calibrate = Assert.IsType<CliMode.CalibrateInput>(mode);
        Assert.True(calibrate.PickKeyboard);
        Assert.Equal("calibrateInput", mode.LogName);
    }

    [Fact]
    public void Pick_keyboard_alone_is_an_unknown_argument()
    {
        Assert.Equal("nieznany argument: --pick-keyboard", InvalidReason("--pick-keyboard"));
    }

    [Fact]
    public void Pick_keyboard_before_calibrate_input_is_an_unknown_argument()
    {
        Assert.Equal("nieznany argument: --pick-keyboard", InvalidReason("--pick-keyboard", "--calibrate-input"));
    }

    [Fact]
    public void Calibrate_input_with_pick_keyboard_and_an_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: x", InvalidReason("--calibrate-input", "--pick-keyboard", "x"));
    }

    [Fact]
    public void Calibrate_input_with_a_repeated_pick_keyboard_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: --pick-keyboard", InvalidReason("--calibrate-input", "--pick-keyboard", "--pick-keyboard"));
    }

    [Fact]
    public void Calibrate_input_with_another_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: x", InvalidReason("--calibrate-input", "x"));
    }

    [Fact]
    public void Supervise_is_supervise_mode()
    {
        var mode = ParsedMode("--supervise");

        Assert.IsType<CliMode.Supervise>(mode);
        Assert.Equal("supervise", mode.LogName);
    }

    [Fact]
    public void Supervise_with_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: x", InvalidReason("--supervise", "x"));
    }

    [Fact]
    public void Supervise_then_smoke_is_a_repeated_mode()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--supervise", "--smoke"));
    }

    [Fact]
    public void Smoke_then_supervise_is_a_repeated_mode()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--smoke", "--supervise"));
    }

    [Fact]
    public void Smoke_with_app_id_then_supervise_is_a_repeated_mode()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--smoke", "netflix", "--supervise"));
    }

    [Fact]
    public void Repeated_supervise_mode_is_invalid()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--supervise", "--supervise"));
    }

    [Fact]
    public void Version_is_version_mode()
    {
        var mode = ParsedMode("--version");

        Assert.IsType<CliMode.Version>(mode);
        Assert.Equal("version", mode.LogName);
    }

    [Fact]
    public void Version_with_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: x", InvalidReason("--version", "x"));
    }

    [Fact]
    public void Version_then_supervise_is_a_repeated_mode()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--version", "--supervise"));
    }

    [Fact]
    public void Smoke_then_version_is_a_repeated_mode()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--smoke", "--version"));
    }

    [Fact]
    public void Smoke_with_app_id_then_version_is_a_repeated_mode()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--smoke", "netflix", "--version"));
    }

    [Fact]
    public void Repeated_version_mode_is_invalid()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--version", "--version"));
    }

    [Fact]
    public void Supervise_with_rollback_to_carries_the_version_name()
    {
        var supervise = Assert.IsType<CliMode.Supervise>(ParsedMode("--supervise", "--rollback-to", "1.0.0"));

        Assert.Equal("1.0.0", supervise.RollbackTo);
        Assert.Equal("supervise", supervise.LogName);
    }

    [Fact]
    public void Supervise_without_rollback_to_has_none()
    {
        Assert.Null(Assert.IsType<CliMode.Supervise>(ParsedMode("--supervise")).RollbackTo);
    }

    [Theory]
    [InlineData("1.0.0-check.20261126")]
    [InlineData("10.20.30")]
    public void Rollback_to_accepts_a_version_folder_name(string version)
    {
        Assert.Equal(version, Assert.IsType<CliMode.Supervise>(ParsedMode("--supervise", "--rollback-to", version)).RollbackTo);
    }

    [Fact]
    public void Rollback_to_without_a_value_is_invalid()
    {
        Assert.Equal("missing version after --rollback-to", InvalidReason("--supervise", "--rollback-to"));
    }

    [Theory]
    [InlineData(@"..\x")]
    [InlineData("1.0")]
    [InlineData("")]
    [InlineData("--supervise")]
    [InlineData("1.0.0\n")]
    public void Rollback_to_with_anything_but_a_version_name_is_invalid(string value)
    {
        Assert.Equal($"--rollback-to needs a version name such as 1.2.3, not \"{value}\"", InvalidReason("--supervise", "--rollback-to", value));
    }

    [Fact]
    public void Rollback_to_with_an_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: x", InvalidReason("--supervise", "--rollback-to", "1.0.0", "x"));
    }

    [Fact]
    public void Rollback_to_without_supervise_is_unknown()
    {
        Assert.Equal("nieznany argument: --rollback-to", InvalidReason("--rollback-to", "1.0.0"));
    }

    [Fact]
    public void Apply_version_carries_the_path()
    {
        var mode = ParsedMode("--apply-version", @"C:\i\1.0.1");

        var apply = Assert.IsType<CliMode.ApplyVersion>(mode);
        Assert.Equal(@"C:\i\1.0.1", apply.Path);
        Assert.Equal("applyVersion", mode.LogName);
    }

    [Fact]
    public void Apply_version_without_a_path_is_invalid()
    {
        Assert.Equal("missing path after --apply-version", InvalidReason("--apply-version"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-x")]
    public void Apply_version_with_an_empty_path_or_a_dash_is_invalid(string path)
    {
        Assert.Equal("--apply-version needs a path to a version folder", InvalidReason("--apply-version", path));
    }

    [Theory]
    [InlineData("--supervise")]
    [InlineData("--smoke")]
    [InlineData("--version")]
    [InlineData("--apply-version")]
    public void Apply_version_followed_by_a_mode_is_a_repeated_mode(string flag)
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--apply-version", flag));
    }

    [Fact]
    public void Apply_version_with_an_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: x", InvalidReason("--apply-version", @"C:\i\1.0.1", "x"));
    }

    [Fact]
    public void A_mode_followed_by_apply_version_is_a_repeated_mode()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--smoke", "--apply-version"));
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--supervise", "--apply-version"));
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--version", "--apply-version"));
    }

    // ── --check-config (backlog-34) ───────────────────────────────────────────

    [Fact]
    public void Check_config_without_a_folder_is_check_config_mode_with_no_directory()
    {
        var mode = ParsedMode("--check-config");

        var check = Assert.IsType<CliMode.CheckConfig>(mode);
        Assert.Null(check.Directory);
        Assert.Equal("checkConfig", mode.LogName);
    }

    [Fact]
    public void Check_config_with_a_folder_carries_the_folder()
    {
        var mode = ParsedMode("--check-config", @"C:\x\config");

        var check = Assert.IsType<CliMode.CheckConfig>(mode);
        Assert.Equal(@"C:\x\config", check.Directory);
        Assert.Equal("checkConfig", mode.LogName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-x")]
    public void Check_config_with_an_empty_folder_or_a_dash_is_invalid(string folder)
    {
        Assert.Equal("--check-config needs a path to a config folder", InvalidReason("--check-config", folder));
    }

    [Theory]
    [InlineData("--version")]
    [InlineData("--smoke")]
    [InlineData("--supervise")]
    [InlineData("--apply-version")]
    [InlineData("--calibrate-input")]
    [InlineData("--check-config")]
    public void Check_config_followed_by_a_mode_is_a_repeated_mode(string flag)
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--check-config", flag));
    }

    [Fact]
    public void Check_config_with_an_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: y", InvalidReason("--check-config", @"C:\x", "y"));
    }

    [Theory]
    [InlineData("--smoke", "netflix", "--check-config")]
    [InlineData("--apply-version", @"C:\v", "--check-config")]
    [InlineData("--version", "--check-config")]
    [InlineData("--supervise", "--check-config")]
    [InlineData("--calibrate-input", "--check-config")]
    public void A_mode_followed_by_check_config_is_a_repeated_mode(params string[] args)
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason(args));
    }

    [Fact]
    public void Check_config_flag_is_case_sensitive()
    {
        Assert.Equal("nieznany argument: --Check-Config", InvalidReason("--Check-Config"));
    }

    [Fact]
    public void Version_flag_is_case_sensitive()
    {
        Assert.Equal("nieznany argument: --Version", InvalidReason("--Version"));
    }

    [Fact]
    public void Smoke_without_app_id_is_invalid()
    {
        Assert.Equal("brak appId po --smoke", InvalidReason("--smoke"));
    }

    [Fact]
    public void Smoke_with_option_instead_of_app_id_is_invalid()
    {
        Assert.Equal("appId nie może zaczynać się od '-'", InvalidReason("--smoke", "--x"));
    }

    [Fact]
    public void Smoke_with_leading_dash_app_id_is_invalid()
    {
        Assert.Equal("appId nie może zaczynać się od '-'", InvalidReason("--smoke", "-netflix"));
    }

    [Fact]
    public void Smoke_with_empty_app_id_is_invalid()
    {
        Assert.Equal("appId nie może być pusty", InvalidReason("--smoke", ""));
    }

    [Fact]
    public void Smoke_with_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: extra", InvalidReason("--smoke", "netflix", "extra"));
    }

    [Fact]
    public void Calibrate_input_with_extra_argument_is_invalid()
    {
        Assert.Equal("nadmiarowy argument: extra", InvalidReason("--calibrate-input", "extra"));
    }

    [Fact]
    public void Unknown_argument_is_invalid()
    {
        Assert.Equal("nieznany argument: --foo", InvalidReason("--foo"));
    }

    [Fact]
    public void Bare_argument_is_unknown()
    {
        Assert.Equal("nieznany argument: netflix", InvalidReason("netflix"));
    }

    [Fact]
    public void Mode_matching_is_case_sensitive()
    {
        Assert.Equal("nieznany argument: --SMOKE", InvalidReason("--SMOKE"));
    }

    [Fact]
    public void Repeated_smoke_mode_is_invalid()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--smoke", "netflix", "--smoke", "other"));
    }

    [Fact]
    public void Repeated_calibrate_mode_is_invalid()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--calibrate-input", "--calibrate-input"));
    }

    [Fact]
    public void Two_different_modes_are_invalid()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--calibrate-input", "--smoke", "netflix"));
    }

    [Fact]
    public void Smoke_mode_as_app_id_is_invalid()
    {
        Assert.Equal("tryb podano więcej niż raz", InvalidReason("--smoke", "--calibrate-input"));
    }

    [Fact]
    public void Null_args_throw()
    {
        Assert.Throws<ArgumentNullException>(() => CliArgs.Parse(null!));
    }

    private static CliMode ParsedMode(params string[] args) =>
        Assert.IsType<CliParseResult.Parsed>(CliArgs.Parse(args)).Mode;

    private static string InvalidReason(params string[] args) =>
        Assert.IsType<CliParseResult.Invalid>(CliArgs.Parse(args)).Reason;
}
