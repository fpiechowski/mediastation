using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;
using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Supervise;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 1.1 (E01-REQ-04) and ticket 1.5 (AD-24, "Nieudany sygnał gotowości"): the gate between the readiness signal and the writes in <c>config\</c>,
/// as calls and with the real store.
/// </summary>
public sealed class ReadinessGateTests : IDisposable
{
    private const string Version = "1.2.3";

    private readonly string _config = Directory.CreateTempSubdirectory("ms-gate-").FullName;
    private readonly RecordingLog _log = new();
    private readonly List<string> _calls = [];

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private static string Probation(string version) => ProbationFile.Serialize(new ProbationRecord(version, "1.2.2", 0));

    private ReadinessGate Gate(bool signal, string? version = null, Func<string?>? probation = null) => new(
        () =>
        {
            _calls.Add("signal");
            return signal;
        },
        version,
        () =>
        {
            _calls.Add("probation");
            return probation?.Invoke();
        },
        _log);

    private void Attach(ReadinessGate gate) => gate.Attach(() => _calls.Add("open"), message => _calls.Add(message.GetType().Name));

    [Fact]
    public void The_signal_the_open_and_the_event_come_in_this_order_and_once()
    {
        // An installed exe whose signal works never reads the probation file.
        var gate = Gate(signal: true, Version, () => Probation(Version));
        Attach(gate);
        Assert.Empty(_calls);

        gate.OnHomeScreen();
        Assert.Equal(["signal", "open", nameof(ReadinessReported)], _calls);

        gate.OnHomeScreen();
        Assert.Equal(["signal", "open", nameof(ReadinessReported)], _calls);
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

    // Ticket 6.2 (AD-32): the repair of the "Apps" entry runs after the two steps of the gate, never before them and never with a held gate.
    [Fact]
    public void The_step_after_readiness_runs_last_and_once()
    {
        var gate = Gate(signal: true);
        gate.Attach(() => _calls.Add("open"), message => _calls.Add(message.GetType().Name), () => _calls.Add("after"));
        Assert.Empty(_calls);

        gate.OnHomeScreen();
        gate.OnHomeScreen();

        Assert.Equal(["signal", "open", nameof(ReadinessReported), "after"], _calls);
    }

    [Fact]
    public void A_held_gate_does_not_run_the_step_after_readiness()
    {
        var gate = Gate(signal: false, Version, () => Probation(Version));
        gate.Attach(() => _calls.Add("open"), message => _calls.Add(message.GetType().Name), () => _calls.Add("after"));

        gate.OnHomeScreen();

        Assert.Equal(["signal", "probation"], _calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_held_gate_stays_closed_and_reads_the_probation_once(bool homeScreenFirst)
    {
        var gate = Gate(signal: false, Version, () => Probation(Version));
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

        gate.OnHomeScreen();

        Assert.Equal(["signal", "probation"], _calls);
        var warn = Assert.Single(_log.Entries);
        Assert.Equal(("preferencesWritesHeld", "probation"), (warn.Msg, warn.Data!["reason"]));
    }

    [Fact]
    public void Without_install_json_the_probation_file_is_not_read()
    {
        var gate = Gate(signal: false, version: null, () => throw new InvalidOperationException("must not be read"));
        Attach(gate);

        gate.OnHomeScreen();

        Assert.Equal(["signal", "open", nameof(ReadinessReported)], _calls);
        Assert.Equal(["preferencesWritesOpenedWithoutSignal"], _log.Messages());
    }

    // Every row of the table of AD-24, on the real store and a home from before the change.
    [Theory]
    [InlineData("signal", null)]
    [InlineData("noInstall", null)]
    [InlineData("noFile", null)]
    [InlineData("otherVersion", null)]
    [InlineData("ownVersion", "probation")]
    [InlineData("notJson", "probationUnreadable")]
    [InlineData("wrongContent", "probationUnreadable")]
    [InlineData("readThrows", "probationUnreadable")]
    public void The_migration_reaches_the_disk_only_through_a_gate_that_opened(string row, string? heldReason)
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

        var before = Snapshot();
        var load = ConfigLoader.Load(_config, _log);
        var orchestrator = new CoreOrchestrator(load.Result.Config!, new FakeTimeProvider());
        var answers = new ConcurrentQueue<IOrchestratorMessage>();
        var readiness = row == "signal";
        var version = row == "noInstall" ? null : Version;
        Func<string?> probation = row switch
        {
            "noFile" => () => null,
            "otherVersion" => () => Probation("1.2.2"),
            "ownVersion" => () => Probation(Version),
            "notJson" => () => "{",
            "wrongContent" => () => """{ "schemaVersion": 1 }""",
            "readThrows" => () => throw new IOException("locked"),
            _ => () => Probation(Version),
        };

        using (var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, answers.Enqueue, _log, new FakeTimeProvider()))
        {
            var gate = Gate(readiness, version, probation);
            gate.Attach(store.OpenWrites, message =>
            {
                foreach (var command in orchestrator.Handle(message).Commands)
                {
                    store.Apply(Assert.IsType<ApplyPreferenceChange>(command));
                }
            });
            gate.OnHomeScreen();

            if (heldReason is not null)
            {
                // A change of a setting on a closed gate is a failed write.
                store.Apply(new ApplyPreferenceChange(9, load.Result.Config!.InitialPreferences!));
            }
        }

        if (heldReason is null)
        {
            Assert.IsType<PreferencesChanged>(Assert.Single(answers));
            Assert.True(File.Exists(Path.Combine(_config, Preferences.FileName)));
            Assert.True(File.Exists(Path.Combine(_config, LastGoodCopy.FolderName, "apps.json")));
            Assert.Equal(
                row == "signal" ? [] : ["preferencesWritesOpenedWithoutSignal"],
                _log.Messages().Where(msg => msg.StartsWith("preferencesWrite", StringComparison.Ordinal)));
        }
        else
        {
            Assert.IsType<CommandFailed>(Assert.Single(answers));
            Assert.Equal(before, Snapshot());
            var warn = _log.Entries.Single(entry => entry.Msg == "preferencesWritesHeld");
            Assert.Equal(heldReason, warn.Data!["reason"]);
        }
    }

    // Names and bytes of everything in the config folder.
    private string[] Snapshot() =>
    [
        .. Directory.GetFileSystemEntries(_config, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => $"{path}|{(File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : "dir")}"),
    ];
}
