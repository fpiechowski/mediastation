using System.Collections.Concurrent;
using System.Diagnostics;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    /// <summary>
    /// Step P7 of <c>check-browserhost-restart</c> with a real child process instead of a real Edge (ticket 5.4). The test kills the
    /// child from outside, like <c>Stop-Process</c>. The exit watcher of the host, on a real <see cref="SystemHostProcess"/>, logs
    /// <c>processExited</c> with the real exit code and sends <see cref="ProcessExited"/>. <c>RestartApp</c> then drops
    /// <c>prepareClose</c> with reason <c>noSession</c> on <c>info</c> (AD-14) and a new real child comes to the foreground.
    /// The real Edge root, its profile and its foreground window stay in the live check (AD-18).
    /// </summary>
    [Fact]
    public async Task The_exit_watcher_reports_a_killed_real_child_and_j4_restarts_the_tile_with_prepare_close_dropped_no_session()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        var launcher = new RealChildLauncher();
        using var h = new Harness(
            findWindow: pid => Window with { Hwnd = 0x1000 + pid, Pid = pid },
            connect: FreshTransports(transports),
            launcher: launcher);
        var pump = new J4Pump(h) { RealPrepareClose = true };
        try
        {
            await pump.Launch();
            var first = Assert.Single(launcher.Children);

            using (var victim = Process.GetProcessById(first.Id))
            {
                victim.Kill();
            }

            await pump.Feed(3);
            var failedAt = pump.Fed;
            Assert.Equal(new ProcessExited(AppId), h.Posted[2]);
            Assert.Single(h.Posted.OfType<ProcessExited>());
            var exited = Assert.Single(h.Log.Entries, e => e.Msg == "processExited");
            Assert.Equal(AppId, exited.Data!["appId"]);
            await first.WaitForExitAsync(Ct);
            Assert.NotEqual(0, first.ExitCode);
            Assert.Equal(first.ExitCode, Assert.IsType<int>(exited.Data["exitCode"]));
            Assert.Equal(AppLifecycleState.Failed, pump.State);

            pump.Handle(new RestartApp(AppId));
            var prepare = Assert.Single(pump.Prepares);
            Assert.True(prepare.AppFailed);
            var dropped = await WaitPrepareCloseDropped(h, prepare.CmdId);
            await FeedUntil(h, pump, AppLifecycleState.Foreground);

            Assert.Equal("noSession", DropReason(dropped));
            Assert.Equal(LogLevel.Info, dropped.Level);
            Assert.Equal(new PagePrepareCloseDropped(AppId, prepare.CmdId, "noSession"), h.Posted[failedAt]);
            Assert.Equal(
                [
                    AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                    AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
                ],
                pump.States);
            Assert.Equal(2, launcher.Children.Count);
            var second = launcher.Children[1];
            Assert.NotEqual(first.Id, second.Id);
            Assert.True(first.HasExited);
            Assert.False(second.HasExited);
            Assert.Single(pump.Stops);
            Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pagePrepareCloseDropped" && e.Level != LogLevel.Info);
            await pump.AssertQuiet();
        }
        finally
        {
            await launcher.KillAllAsync(Ct);
        }
    }

    /// <summary>
    /// A launcher of real child processes without a window (<c>ping.exe</c>, not through <c>cmd.exe</c>, so a killed child leaves no
    /// grandchild): it ignores the browser path and arguments of the host and wraps each child in a real <see cref="SystemHostProcess"/>.
    /// It records every child, so the test ends all of them.
    /// </summary>
    private sealed class RealChildLauncher : IBrowserProcessLauncher
    {
        private readonly object _gate = new();
        private readonly List<SystemHostProcess> _children = [];
        private readonly List<Process> _processes = [];

        public IReadOnlyList<SystemHostProcess> Children
        {
            get { lock (_gate) { return _children.ToArray(); } }
        }

        public IHostProcess? Start(string executable, IReadOnlyList<string> arguments)
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "PING.EXE"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            };
            info.ArgumentList.Add("-n");
            info.ArgumentList.Add("600");
            info.ArgumentList.Add("127.0.0.1");

            var process = Process.Start(info);
            if (process is null)
            {
                return null;
            }

            // The output is drained so that the child never blocks on a full pipe.
            process.OutputDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            var child = new SystemHostProcess(process);
            lock (_gate)
            {
                _processes.Add(process);
                _children.Add(child);
            }

            return child;
        }

        /// <summary>Kills every child that is still alive and waits for its exit.</summary>
        public async Task KillAllAsync(CancellationToken ct)
        {
            Process[] processes;
            lock (_gate)
            {
                processes = _processes.ToArray();
            }

            // Every child is killed first, so a cancelled wait cannot leave a later child alive.
            foreach (var process in processes)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // The child has already exited or is exiting.
                }
            }

            foreach (var process in processes)
            {
                await process.WaitForExitAsync(ct);
            }
        }
    }
}
