using MediaStation.App.Diagnostics;
using MediaStation.Core.Diagnostics;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>The switch that raises an unhandled exception for the live check of the last chance (AD-5): parsing, and the one timer behind it.</summary>
public class DebugCrashTests
{
    [Fact]
    public void The_variable_has_a_name_that_belongs_to_the_debug_switches()
    {
        Assert.Equal("MEDIASTATION_DEBUG_CRASH", DebugCrash.EnvVarName);
    }

    [Theory]
    [InlineData("dispatcher:5", DebugCrashMode.Dispatcher, 5000)]
    [InlineData("thread:0.5", DebugCrashMode.Thread, 500)]
    [InlineData("thread:30", DebugCrashMode.Thread, 30000)]
    [InlineData("Dispatcher:2", DebugCrashMode.Dispatcher, 2000)]
    [InlineData(" thread : 1.5 ", DebugCrashMode.Thread, 1500)]
    public void A_mode_and_a_positive_number_of_seconds_give_a_request(string value, DebugCrashMode mode, int milliseconds)
    {
        var request = DebugCrash.Parse(value);

        Assert.NotNull(request);
        Assert.Equal(mode, request.Mode);
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), request.Delay);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("crash:5")]
    [InlineData("dispatcher")]
    [InlineData(":5")]
    [InlineData("dispatcher:")]
    [InlineData("dispatcher:0")]
    [InlineData("dispatcher:-1")]
    [InlineData("dispatcher:abc")]
    [InlineData("thread:NaN")]
    [InlineData("thread:Infinity")]
    [InlineData("dispatcher:1e12")]
    [InlineData("dispatcher:1e-9")]
    [InlineData("dispatcher:2147484")]
    [InlineData("5")]
    public void Anything_else_is_ignored(string? value)
    {
        Assert.Null(DebugCrash.Parse(value));
    }

    [Theory]
    [InlineData("dispatcher:0.05@1.0.2", DebugCrashMode.Dispatcher, 50, "1.0.2")]
    [InlineData("thread:5@0.0.2-check.20261126120000", DebugCrashMode.Thread, 5000, "0.0.2-check.20261126120000")]
    [InlineData("dispatcher:2@ 1.0.2 ", DebugCrashMode.Dispatcher, 2000, "1.0.2")]
    public void A_version_suffix_names_the_only_version_folder_that_crashes(string value, DebugCrashMode mode, int milliseconds, string version)
    {
        var request = DebugCrash.Parse(value);

        Assert.NotNull(request);
        Assert.Equal((mode, TimeSpan.FromMilliseconds(milliseconds), version), (request.Mode, request.Delay, request.Version));
    }

    [Theory]
    [InlineData("dispatcher:5@")]
    [InlineData("dispatcher:5@zła")]
    [InlineData("dispatcher:5@1.0")]
    [InlineData("dispatcher:5@..")]
    [InlineData("dispatcher:5@1.0.2@1.0.3")]
    [InlineData("dispatcher@1.0.2:5")]
    [InlineData("@1.0.2")]
    [InlineData("dispatcher:abc@1.0.2")]
    [InlineData("dispatcher:0@1.0.2")]
    public void A_wrong_suffix_or_a_wrong_rest_of_a_value_with_a_suffix_is_ignored(string value)
    {
        Assert.Null(DebugCrash.Parse(value));
    }

    [Fact]
    public void A_value_without_a_suffix_has_no_version_and_applies_to_every_exe()
    {
        var request = DebugCrash.Parse("dispatcher:5")!;

        Assert.Null(request.Version);
        Assert.True(DebugCrash.AppliesTo(request, null));
        Assert.True(DebugCrash.AppliesTo(request, "1.0.1"));
    }

    [Theory]
    [InlineData("1.0.2", true)]
    [InlineData("1.0.1", false)]
    [InlineData("1.0.20", false)]
    [InlineData(null, false)]
    public void A_value_with_a_suffix_applies_only_to_the_installed_exe_with_that_version_folder(string? currentVersion, bool applies)
    {
        var request = DebugCrash.Parse("dispatcher:0.05@1.0.2")!;

        Assert.Equal(applies, DebugCrash.AppliesTo(request, currentVersion));
    }

    [Fact]
    public void The_suffix_compares_the_version_folder_without_regard_to_case()
    {
        var request = DebugCrash.Parse("thread:1@1.0.2-RC.1")!;

        Assert.True(DebugCrash.AppliesTo(request, "1.0.2-rc.1"));
    }

    [Fact]
    public void The_comma_is_not_a_decimal_separator_whatever_the_culture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("pl-PL");

            Assert.Null(DebugCrash.Parse("thread:0,5"));
            Assert.Equal(TimeSpan.FromMilliseconds(500), DebugCrash.Parse("thread:0.5")!.Delay);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void The_schedule_logs_a_warning_and_throws_on_the_dispatcher_after_the_delay()
    {
        var log = new RecordingLog();
        using var posted = new ManualResetEventSlim();
        System.Action? work = null;

        DebugCrashSchedule.Schedule(
            new DebugCrashRequest(DebugCrashMode.Dispatcher, TimeSpan.FromMilliseconds(20)),
            log,
            action =>
            {
                work = action;
                posted.Set();
            });

        var entry = Assert.Single(log.Entries, candidate => candidate.Msg == "debugCrashScheduled");
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("dispatcher", entry.Data!["mode"]);
        Assert.Equal(20L, entry.Data["delayMs"]);
        Assert.True(posted.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Throws<DebugCrashException>(() => work!());
    }

    [Fact]
    public void The_schedule_throws_on_a_new_thread_in_thread_mode_and_never_on_the_dispatcher()
    {
        var log = new RecordingLog();
        using var thrown = new ManualResetEventSlim();
        System.Action? body = null;
        var dispatcherUsed = false;

        DebugCrashSchedule.Schedule(
            new DebugCrashRequest(DebugCrashMode.Thread, TimeSpan.FromMilliseconds(20)),
            log,
            _ => dispatcherUsed = true,
            throwOnThread: action =>
            {
                body = action;
                thrown.Set();
            });

        Assert.True(thrown.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.False(dispatcherUsed);
        Assert.Equal("thread", Assert.Single(log.Entries, candidate => candidate.Msg == "debugCrashScheduled").Data!["mode"]);
        Assert.Throws<DebugCrashException>(() => body!());
    }
}
