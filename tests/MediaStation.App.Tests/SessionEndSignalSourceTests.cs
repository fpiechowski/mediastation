using System.ComponentModel;
using MediaStation.App.Platform.System;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// The adapter of the end of the Windows session (AD-17, "Koniec sesji Windows", ticket 14.14, DW-328): the rows "Adapter" of the I/O matrix of the plan on a fake platform,
/// the mapping of the reasons, and the real shutdown order of the process of the tests (no window, no <c>SystemEvents</c>).
/// </summary>
public class SessionEndSignalSourceTests
{
    [Fact]
    public void The_source_subscribes_first_then_sets_the_order_and_reads_it_back_and_logs_it()
    {
        var platform = new FakePlatform();
        var log = new RecordingLog();

        using var source = new SessionEndSignalSource(log, platform);

        Assert.Equal(["subscribe", "set 1023 1", "get"], platform.Calls);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal(SupervisorRun.Src, entry.Src);
        Assert.Equal("superviseShutdownOrder", entry.Msg);
        Assert.Equal(1023, entry.Data!["level"]);
        Assert.Equal(1, entry.Data["flags"]);
        Assert.Null(source.Reason);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_shutdown_order_that_fails_is_a_warning_with_the_win32_error_and_the_subscription_goes_on(bool setFails)
    {
        var platform = setFails ? new FakePlatform { SetError = new Win32Exception(5) } : new FakePlatform { GetError = new Win32Exception(5) };
        var log = new RecordingLog();

        using var source = new SessionEndSignalSource(log, platform);
        platform.Raise(SessionEndReason.Shutdown);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("superviseShutdownOrderFailed", entry.Msg);
        Assert.Equal(5, entry.Data!["win32Error"]);
        Assert.Equal(SessionEndReason.Shutdown, source.Reason);
    }

    [Fact]
    public void The_first_signal_wins_and_Dispose_unsubscribes()
    {
        var platform = new FakePlatform();
        var source = new SessionEndSignalSource(new RecordingLog(), platform);

        platform.Raise(SessionEndReason.Logoff);
        platform.Raise(SessionEndReason.Shutdown);

        Assert.Equal(SessionEndReason.Logoff, source.Reason);
        Assert.False(platform.Unsubscribed);
        source.Dispose();
        source.Dispose();
        Assert.True(platform.Unsubscribed);
        Assert.Equal(1, platform.Unsubscribes);
        Assert.Equal(SessionEndReason.Logoff, source.Reason);
    }

    [Fact]
    public void A_subscription_that_throws_is_a_warning_and_the_order_is_still_set()
    {
        var platform = new FakePlatform { SubscribeError = new InvalidOperationException("no SystemEvents") };
        var log = new RecordingLog();

        using var source = new SessionEndSignalSource(log, platform);

        Assert.Equal(["subscribe", "set 1023 1", "get"], platform.Calls);
        Assert.Equal(["superviseSessionEndUnavailable", "superviseShutdownOrder"], log.Messages());
        var unavailable = log.Entries[0];
        Assert.Equal(LogLevel.Warn, unavailable.Level);
        Assert.Equal(nameof(InvalidOperationException), unavailable.Data!["error"]);
        Assert.Null(source.Reason);
    }

    [Theory]
    [InlineData(SessionEndReasons.Logoff, SessionEndReason.Logoff)]
    [InlineData(SessionEndReasons.SystemShutdown, SessionEndReason.Shutdown)]
    public void The_reasons_of_SystemEvents_map_to_the_reasons_of_the_port(SessionEndReasons reason, SessionEndReason expected) =>
        Assert.Equal(expected, SystemSessionEndPlatform.Map(reason));

    [Fact]
    public void The_real_platform_sets_the_shutdown_order_of_the_process_and_reads_it_back()
    {
        var platform = new SystemSessionEndPlatform();

        platform.SetShutdownOrder(SessionEndSignalSource.ShutdownLevel, SessionEndSignalSource.ShutdownNoRetry);

        Assert.Equal((0x3FFu, 1u), platform.GetShutdownOrder());
    }

    private sealed class FakePlatform : ISessionEndPlatform
    {
        private Action<SessionEndReason>? _signal;

        public List<string> Calls { get; } = [];

        public Exception? SetError { get; init; }

        public Exception? GetError { get; init; }

        public Exception? SubscribeError { get; init; }

        public int Unsubscribes { get; private set; }

        public bool Unsubscribed => Unsubscribes > 0;

        public void Raise(SessionEndReason reason) => _signal?.Invoke(reason);

        public void SetShutdownOrder(uint level, uint flags)
        {
            Calls.Add($"set {level} {flags}");
            if (SetError is { } error)
            {
                throw error;
            }
        }

        public (uint Level, uint Flags) GetShutdownOrder()
        {
            Calls.Add("get");
            return GetError is { } error ? throw error : (SessionEndSignalSource.ShutdownLevel, SessionEndSignalSource.ShutdownNoRetry);
        }

        public IDisposable Subscribe(Action<SessionEndReason> signal)
        {
            Calls.Add("subscribe");
            if (SubscribeError is { } error)
            {
                throw error;
            }

            _signal = signal;
            return new Handle(this);
        }

        private sealed class Handle(FakePlatform owner) : IDisposable
        {
            public void Dispose()
            {
                owner.Unsubscribes++;
                owner._signal = null;
            }
        }
    }
}
