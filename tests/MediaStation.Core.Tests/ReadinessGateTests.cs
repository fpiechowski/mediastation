using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;
using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 1.1 (E01-REQ-04): the gate between the readiness signal and the writes in <c>config\</c>, as calls and with the real store.</summary>
public sealed class ReadinessGateTests : IDisposable
{
    private readonly string _config = Directory.CreateTempSubdirectory("ms-gate-").FullName;
    private readonly RecordingLog _log = new();
    private readonly List<string> _calls = [];

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private ReadinessGate Gate(bool signal) => new(
        () =>
        {
            _calls.Add("signal");
            return signal;
        },
        _log);

    private void Attach(ReadinessGate gate) => gate.Attach(() => _calls.Add("open"), message => _calls.Add(message.GetType().Name));

    [Fact]
    public void The_signal_the_open_and_the_event_come_in_this_order_and_once()
    {
        var gate = Gate(signal: true);
        Attach(gate);
        Assert.Empty(_calls);

        gate.OnHomeScreen();
        Assert.Equal(["signal", "open", nameof(ReadinessReported)], _calls);

        gate.OnHomeScreen();
        Assert.Single(_calls, "open");
        Assert.Single(_calls, nameof(ReadinessReported));
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void A_home_screen_before_the_steps_runs_them_when_they_come()
    {
        var gate = Gate(signal: true);

        gate.OnHomeScreen();
        Attach(gate);

        Assert.Equal(["signal", "open", nameof(ReadinessReported)], _calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_failed_signal_holds_the_writes_with_a_warning(bool homeScreenFirst)
    {
        var gate = Gate(signal: false);
        if (homeScreenFirst)
        {
            gate.OnHomeScreen();
            Attach(gate);
        }
        else
        {
            Attach(gate);
            gate.OnHomeScreen();
        }

        Assert.Equal(["signal"], _calls);
        Assert.Equal(["preferencesWritesHeld"], _log.Messages());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_migration_reaches_the_disk_only_through_a_gate_that_opened(bool signal)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "MediaStation.slnx")))
        {
            root = root.Parent!;
        }

        foreach (var file in ConfigPreflight.RequiredFiles)
        {
            File.Copy(Path.Combine(root.FullName, "tests", "fixtures", "config-v0.3.0", file), Path.Combine(_config, file));
        }

        var names = Directory.GetFileSystemEntries(_config);
        var load = ConfigLoader.Load(_config, _log);
        var orchestrator = new CoreOrchestrator(load.Result.Config!, new FakeTimeProvider());
        var answers = new ConcurrentQueue<IOrchestratorMessage>();
        using (var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, answers.Enqueue, _log))
        {
            var gate = Gate(signal);
            gate.Attach(store.OpenWrites, message =>
            {
                foreach (var command in orchestrator.Handle(message).Commands)
                {
                    store.Apply(Assert.IsType<ApplyPreferenceChange>(command));
                }
            });
            gate.OnHomeScreen();
        }

        if (signal)
        {
            Assert.IsType<PreferencesChanged>(Assert.Single(answers));
            Assert.True(File.Exists(Path.Combine(_config, Preferences.FileName)));
            Assert.True(File.Exists(Path.Combine(_config, LastGoodCopy.FolderName, "apps.json")));
        }
        else
        {
            Assert.Empty(answers);
            Assert.Equal(names, Directory.GetFileSystemEntries(_config));
        }
    }
}
