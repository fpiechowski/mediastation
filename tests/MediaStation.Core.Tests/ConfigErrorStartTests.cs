using System.Collections.Concurrent;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using Microsoft.Extensions.Time.Testing;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 1.4 (E01-REQ-15, INV-7, INV-8): the snapshots of the Orchestrator on the config error screen through the real <see cref="ShellBridge"/>,
/// <see cref="ReadinessGate"/> and <see cref="PreferencesStore"/>: no readiness, one blocked config for the supervisor, and <c>config\</c> unchanged.
/// </summary>
public sealed class ConfigErrorStartTests : IDisposable
{
    private readonly string _config = Directory.CreateTempSubdirectory("ms-config-error-").FullName;
    private readonly RecordingLog _log = new();

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private sealed class View : IShellView
    {
        public void PostWebMessageAsJson(string json)
        {
        }

        public void Focus()
        {
        }
    }

    [Theory]
    [InlineData("apps.json")]
    [InlineData("preferences.json")]
    public void The_error_screen_gives_no_readiness_blocks_once_and_writes_nothing(string broken)
    {
        File.Copy(Path.Combine(EffectiveInputMapTests.RepoRoot(), "tools", "samples", "config", "input.json"), Path.Combine(_config, "input.json"));
        File.WriteAllText(Path.Combine(_config, broken), "{");
        var before = Files();

        var load = ConfigLoader.Load(_config, _log);
        Assert.Equal([broken], load.Result.Errors.Select(e => e.File));

        var recovery = ConfigRecoverySource.Read(_config, load, installedVersion: null, static () => null, "pl-PL");
        var orchestrator = HostSelection.CreateOrchestrator(
            load.Result.Config ?? BuiltInConfig.ErrorScreen, new FakeTimeProvider(), foregroundLookup: null, configErrors: load.Result.Errors, configRecovery: recovery.Context);
        var signals = 0;
        var blocked = 0;
        var answers = new ConcurrentQueue<IOrchestratorMessage>();
        var gate = new ReadinessGate(
            () =>
            {
                signals++;
                return true;
            },
            installedVersion: null,
            static () => null,
            _log);

        using (var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, answers.Enqueue, _log, new FakeTimeProvider()))
        {
            var bridge = new ShellBridge(
                ShellSnapshotFactory.FromConfig(load.Result, rev: 0, recovery.Context.Snapshot(restarting: false)), _log, work => work(), static () => 100, _ => { }, gate.OnHomeScreen, () => blocked++);
            bridge.Attach(new View());

            void Handle(IOrchestratorMessage message)
            {
                var result = orchestrator.Handle(message);
                if (result.Snapshot is { } snapshot)
                {
                    bridge.Publish(snapshot);
                }

                foreach (var action in result.Actions)
                {
                    bridge.PublishAction(action);
                }
            }

            gate.Attach(store.OpenWrites, Handle);
            bridge.OnWebMessage(() => "{\"v\":1,\"type\":\"ready\",\"payload\":null}", ShellOrigin.Uri.ToString());
            Handle(new OrchestratorStarted());
            foreach (var kind in Enum.GetValues<ActionKind>())
            {
                Handle(new ActionMessage(kind, ActionPhase.Press, ActionSource.Keyboard, 100));
            }
        }

        Assert.Equal(0, signals);
        Assert.Equal(1, blocked);
        Assert.Empty(answers);
        Assert.Equal(before, Files());
    }

    private SortedDictionary<string, string> Files()
    {
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(_config, "*", SearchOption.AllDirectories))
        {
            files[Path.GetRelativePath(_config, path)] = Convert.ToBase64String(File.ReadAllBytes(path));
        }

        return files;
    }
}
