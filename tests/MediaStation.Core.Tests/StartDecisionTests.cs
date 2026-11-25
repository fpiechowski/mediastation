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

        Assert.IsType<StartDecision.CalibrateInput>(decision);
        Assert.Equal(1, acquireCalls);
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
}
