using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public class StartDecisionTests
{
    [Fact]
    public void Invalid_arguments_exit_with_error_before_touching_mutex()
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(["--foo"], () =>
        {
            acquireCalls++;
            return true;
        });

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.InvalidArguments, exit.Code);
        Assert.Equal(LogLevel.Error, exit.Level);
        Assert.Equal("invalidArguments", exit.Msg);
        Assert.Equal("nieznany argument: --foo", exit.Data["reason"]);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Busy_instance_in_run_mode_exits_already_running()
    {
        var decision = StartDecision.Decide([], () => false);

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.AlreadyRunning, exit.Code);
        Assert.Equal(LogLevel.Warn, exit.Level);
        Assert.Equal("instanceRejected", exit.Msg);
        Assert.Equal("run", exit.Data["mode"]);
        Assert.Single(exit.Data);
    }

    [Fact]
    public void Busy_instance_in_smoke_mode_exits_already_running()
    {
        var decision = StartDecision.Decide(["--smoke", "netflix"], () => false);

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.AlreadyRunning, exit.Code);
        Assert.Equal("instanceRejected", exit.Msg);
        Assert.Equal("smoke", exit.Data["mode"]);
        Assert.Single(exit.Data);
    }

    [Fact]
    public void Free_instance_in_run_mode_runs()
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide([], () =>
        {
            acquireCalls++;
            return true;
        });

        Assert.IsType<StartDecision.Run>(decision);
        Assert.Equal(1, acquireCalls);
    }

    [Fact]
    public void Free_instance_in_smoke_mode_starts_smoke_with_app_id()
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(["--smoke", "netflix"], () =>
        {
            acquireCalls++;
            return true;
        });

        Assert.Equal("netflix", Assert.IsType<StartDecision.Smoke>(decision).AppId);
        Assert.Equal(1, acquireCalls);
    }

    [Theory]
    [InlineData(" ", "appId „ ” nie jest w kebab-case (np. „netflix”, „plex-htpc”)")]
    [InlineData("a b", "appId „a b” nie jest w kebab-case (np. „netflix”, „plex-htpc”)")]
    [InlineData("Netflix-PL", "appId „Netflix-PL” nie jest w kebab-case (np. „netflix”, „plex-htpc”)")]
    [InlineData("netflix\n", "appId „netflix\n” nie jest w kebab-case (np. „netflix”, „plex-htpc”)")]
    [InlineData("a--b", "appId „a--b” nie jest w kebab-case (np. „netflix”, „plex-htpc”)")]
    [InlineData("a-", "appId „a-” nie jest w kebab-case (np. „netflix”, „plex-htpc”)")]
    [InlineData("1a", "appId „1a” nie jest w kebab-case (np. „netflix”, „plex-htpc”)")]
    [InlineData("", "appId nie może być pusty")]
    [InlineData("-x", "appId nie może zaczynać się od '-'")]
    public void Bad_smoke_app_id_exits_invalid_without_touching_the_mutex(string appId, string reason)
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(["--smoke", appId], () =>
        {
            acquireCalls++;
            return true;
        });

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.InvalidArguments, exit.Code);
        Assert.Equal("invalidArguments", exit.Msg);
        Assert.Equal(reason, exit.Data["reason"]);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Free_instance_in_calibrate_mode_starts_calibration()
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(["--calibrate-input"], () =>
        {
            acquireCalls++;
            return true;
        });

        var calibrate = Assert.IsType<StartDecision.CalibrateInput>(decision);
        Assert.False(calibrate.PickKeyboard);
        Assert.Equal(1, acquireCalls);
    }

    [Fact]
    public void Free_instance_in_calibrate_mode_with_pick_keyboard_starts_calibration_with_the_pick()
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(["--calibrate-input", "--pick-keyboard"], () =>
        {
            acquireCalls++;
            return true;
        });

        var calibrate = Assert.IsType<StartDecision.CalibrateInput>(decision);
        Assert.True(calibrate.PickKeyboard);
        Assert.Equal(1, acquireCalls);
    }

    [Theory]
    [InlineData("--pick-keyboard")]
    [InlineData("--pick-keyboard", "--calibrate-input")]
    [InlineData("--calibrate-input", "--pick-keyboard", "x")]
    [InlineData("--calibrate-input", "--pick-keyboard", "--pick-keyboard")]
    [InlineData("--calibrate-input", "x")]
    public void Wrong_pick_keyboard_combination_exits_with_invalid_arguments_before_the_mutex(params string[] args)
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(args, () =>
        {
            acquireCalls++;
            return true;
        });

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.InvalidArguments, exit.Code);
        Assert.Equal("invalidArguments", exit.Msg);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Busy_instance_in_calibrate_mode_exits_already_running()
    {
        var decision = StartDecision.Decide(["--calibrate-input"], () => false);

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.AlreadyRunning, exit.Code);
        Assert.Equal(LogLevel.Warn, exit.Level);
        Assert.Equal("instanceRejected", exit.Msg);
        Assert.Equal("calibrateInput", exit.Data["mode"]);
        Assert.Single(exit.Data);
    }

    [Fact]
    public void Supervise_decision_never_touches_the_instance_mutex()
    {
        var acquireCalls = 0;

        // A delegate that would report a busy instance: the supervisor must not even ask.
        var decision = StartDecision.Decide(["--supervise"], () =>
        {
            acquireCalls++;
            return false;
        });

        Assert.IsType<StartDecision.Supervise>(decision);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Supervise_with_extra_argument_exits_invalid_arguments_without_the_mutex()
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(["--supervise", "x"], () =>
        {
            acquireCalls++;
            return true;
        });

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.InvalidArguments, exit.Code);
        Assert.Equal("nadmiarowy argument: x", exit.Data["reason"]);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Supervise_decision_carries_the_rollback_version()
    {
        var decision = StartDecision.Decide(["--supervise", "--rollback-to", "1.0.0"], () => false);

        Assert.Equal(new StartDecision.Supervise("1.0.0"), decision);
    }

    [Fact]
    public void Apply_version_decision_never_touches_the_instance_mutex_and_carries_the_path()
    {
        var acquireCalls = 0;

        // A delegate that would report a busy instance: the running child holds the mutex, and `--apply-version` is exactly for that case.
        var decision = StartDecision.Decide(["--apply-version", @"C:\i\1.0.1"], () =>
        {
            acquireCalls++;
            return false;
        });

        Assert.Equal(new StartDecision.ApplyVersion(@"C:\i\1.0.1"), decision);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Apply_version_without_a_path_exits_invalid_arguments()
    {
        var decision = StartDecision.Decide(["--apply-version"], () => true);

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.InvalidArguments, exit.Code);
        Assert.Equal("missing path after --apply-version", exit.Data["reason"]);
    }
    [Fact]
    public void Version_decision_never_touches_the_instance_mutex()
    {
        var acquireCalls = 0;

        // A delegate that would report a busy instance: the version query must not even ask (a running MediaStation is no obstacle).
        var decision = StartDecision.Decide(["--version"], () =>
        {
            acquireCalls++;
            return false;
        });

        Assert.IsType<StartDecision.ReportVersion>(decision);
        Assert.Equal(0, acquireCalls);
    }

    [Theory]
    [InlineData("--version", "x")]
    [InlineData("--smoke", "--version")]
    [InlineData("--version", "--supervise")]
    public void Version_with_another_argument_exits_invalid_arguments_without_the_mutex(params string[] args)
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(args, () =>
        {
            acquireCalls++;
            return true;
        });

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.InvalidArguments, exit.Code);
        Assert.Equal("invalidArguments", exit.Msg);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Version_with_extra_argument_gives_the_extra_argument_reason()
    {
        var exit = Assert.IsType<StartDecision.Exit>(StartDecision.Decide(["--version", "x"], () => true));

        Assert.Equal("nadmiarowy argument: x", exit.Data["reason"]);
    }

    [Theory]
    [InlineData("--smoke", "--version")]
    [InlineData("--version", "--supervise")]
    public void Repeated_mode_with_version_gives_the_repeated_mode_reason(params string[] args)
    {
        var exit = Assert.IsType<StartDecision.Exit>(StartDecision.Decide(args, () => true));

        Assert.Equal("tryb podano więcej niż raz", exit.Data["reason"]);
    }

    [Fact]
    public void Version_request_is_true_only_for_the_exact_version_argument()
    {
        Assert.True(StartDecision.IsVersionRequest(["--version"]));
        Assert.False(StartDecision.IsVersionRequest(["--Version"]));
        Assert.False(StartDecision.IsVersionRequest([]));
        Assert.False(StartDecision.IsVersionRequest(["--supervise"]));
        Assert.False(StartDecision.IsVersionRequest(["--version", "x"]));
        Assert.False(StartDecision.IsVersionRequest(["--smoke", "--version"]));
        Assert.False(StartDecision.IsVersionRequest(["--version", "--supervise"]));
    }

    // ── --check-config (backlog-34) ───────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData(@"C:\x\config")]
    public void Check_config_decision_never_touches_the_instance_mutex(string? folder)
    {
        var acquireCalls = 0;
        string[] args = folder is null ? ["--check-config"] : ["--check-config", folder];

        // A delegate that would report a busy instance: the check must not even ask (a running MediaStation is no obstacle).
        var decision = StartDecision.Decide(args, () =>
        {
            acquireCalls++;
            return false;
        });

        Assert.Equal(new StartDecision.CheckConfig(folder), decision);
        Assert.Equal(0, acquireCalls);
    }

    [Theory]
    [InlineData("--check-config", "")]
    [InlineData("--check-config", " ")]
    [InlineData("--check-config", "-x")]
    [InlineData("--check-config", "--version")]
    [InlineData("--check-config", @"C:\x", "y")]
    [InlineData("--smoke", "netflix", "--check-config")]
    [InlineData("--version", "--check-config")]
    public void Check_config_with_a_wrong_shape_exits_invalid_arguments_without_the_mutex(params string[] args)
    {
        var acquireCalls = 0;

        var decision = StartDecision.Decide(args, () =>
        {
            acquireCalls++;
            return true;
        });

        var exit = Assert.IsType<StartDecision.Exit>(decision);
        Assert.Equal(ExitCode.InvalidArguments, exit.Code);
        Assert.Equal("invalidArguments", exit.Msg);
        Assert.Equal(0, acquireCalls);
    }

    [Fact]
    public void Check_config_request_gives_the_folder_only_for_the_valid_shapes()
    {
        Assert.True(StartDecision.TryGetCheckConfig(["--check-config"], out var none));
        Assert.Null(none);

        Assert.True(StartDecision.TryGetCheckConfig(["--check-config", @"C:\x\config"], out var folder));
        Assert.Equal(@"C:\x\config", folder);

        foreach (var args in new[]
                 {
                     Array.Empty<string>(),
                     ["--Check-Config"],
                     ["--check-config", ""],
                     ["--check-config", "-x"],
                     ["--check-config", @"C:\x", "y"],
                     ["--check-config", "--version"],
                     ["--version"],
                     ["--smoke", "netflix", "--check-config"],
                 })
        {
            Assert.False(StartDecision.TryGetCheckConfig(args, out var other), string.Join(' ', args));
            Assert.Null(other);
        }
    }

    [Fact]
    public void Check_config_never_disables_window_ghosting()
    {
        Assert.False(StartDecision.DisablesWindowGhosting(["--check-config"]));
        Assert.False(StartDecision.DisablesWindowGhosting(["--check-config", @"C:\x"]));
    }

    [Fact]
    public void Calibration_exit_code_is_config_invalid_when_config_has_errors()
    {
        Assert.Equal(ExitCode.ConfigInvalid, StartDecision.CalibrationExit(new ConfigResult(null, [])));
    }

    [Fact]
    public void Calibration_exit_code_is_ok_for_a_valid_config()
    {
        var valid = new LoadedConfig(new AppsConfig([]), new InputConfig([], []), new Settings());

        Assert.Equal(ExitCode.Ok, StartDecision.CalibrationExit(new ConfigResult(valid, [])));
    }

    [Fact]
    public void Null_config_result_throws()
    {
        Assert.Throws<ArgumentNullException>(() => StartDecision.CalibrationExit(null!));
    }

    [Fact]
    public void Null_args_throw()
    {
        Assert.Throws<ArgumentNullException>(() => StartDecision.Decide(null!, () => true));
    }

    [Fact]
    public void Null_acquire_callback_throws()
    {
        Assert.Throws<ArgumentNullException>(() => StartDecision.Decide([], null!));
    }

    [Fact]
    public void Window_ghosting_is_disabled_in_the_main_mode()
    {
        Assert.True(StartDecision.DisablesWindowGhosting([]));
    }

    [Theory]
    [InlineData("--supervise")]
    [InlineData("--supervise", "--rollback-to", "1.2.3")]
    [InlineData("--version")]
    [InlineData("--calibrate-input")]
    [InlineData("--calibrate-input", "--pick-keyboard")]
    [InlineData("--smoke", "netflix")]
    [InlineData("--apply-version", @"C:\versions\1.2.3")]
    [InlineData("--bogus")]
    [InlineData("--smoke")]
    public void Window_ghosting_is_left_alone_in_every_other_mode_and_for_invalid_arguments(params string[] args)
    {
        Assert.False(StartDecision.DisablesWindowGhosting(args));
    }

    [Fact]
    public void Null_args_throw_for_the_ghosting_decision()
    {
        Assert.Throws<ArgumentNullException>(() => StartDecision.DisablesWindowGhosting(null!));
    }
}
