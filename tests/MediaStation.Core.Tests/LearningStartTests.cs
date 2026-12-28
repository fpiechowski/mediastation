using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// The learning from the key to the file and back (AD-28): the real loader, policy, routing port, Orchestrator and store on a temporary folder. The
/// learned button works after a restart from the first press, and no path of the learning takes a button of the base map or of the pad.
/// </summary>
public sealed class LearningStartTests : IDisposable
{
    private const int RareKey = 0xB3;
    private static readonly string[] Technical = ["apps.json", "input.json", "settings.json"];

    private readonly string _config = Directory.CreateTempSubdirectory("ms-learning-").FullName;

    public LearningStartTests()
    {
        foreach (var file in Technical)
        {
            File.Copy(TextFieldPrivacyTests.Fixture(file), Path.Combine(_config, file));
        }
    }

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private sealed class SilentLog : ILog
    {
        public void Write(LogLevel level, string src, string msg, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null)
        {
        }
    }

    /// <summary>One start of the application, put together as <c>CompositionRoot</c> does it.</summary>
    private sealed class Run : IDisposable
    {
        private readonly BlockingCollection<IOrchestratorMessage> _posts = [];
        private readonly InputHubRoutingPort _port;
        private readonly PreferencesStore _store;
        private readonly CoreOrchestrator _orchestrator;
        private long _ms = 1000;

        public Run(string dir)
        {
            var log = new SilentLog();
            var load = ConfigLoader.Load(dir, log);
            var configError = load.Result.Config is null;
            var config = load.Result.Config ?? BuiltInConfig.ErrorScreen;
            var map = new InputMapState(config.Input, configError ? load.FileLearned : config.Preferences.Learned);
            var routing = new InputRoutingState();
            _port = new InputHubRoutingPort(routing, log, null, map);
            Policy = new InputPolicy(config.Input, Time, routing, null, map);
            _store = new PreferencesStore(dir, load.HasTechnicalFile, load.Loaded, _posts.Add, log, TimeProvider.System);
            _orchestrator = HostSelection.CreateOrchestrator(config, Time, foregroundLookup: null, configErrors: load.Result.Errors);
        }

        public FakeTimeProvider Time { get; } = new();

        public InputPolicy Policy { get; }

        public List<ShellLearning> Messages { get; } = [];

        public void Boot()
        {
            _store.OpenWrites();
            Handle(new OrchestratorStarted());
        }

        public void Handle(IOrchestratorMessage message)
        {
            var result = _orchestrator.Handle(message);
            if (result.Learning is { } learning)
            {
                Messages.Add(learning);
            }

            foreach (var command in result.Commands)
            {
                switch (command)
                {
                    case SetInputRouting routing:
                        _port.Execute(routing);
                        break;
                    case SetInputMap map:
                        _port.Execute(map);
                        break;
                    case ApplyPreferenceChange write:
                        _store.Apply(write);
                        Assert.True(_posts.TryTake(out var answer, TimeSpan.FromSeconds(30)), "the write gave no answer");
                        Handle(answer!);
                        break;
                }
            }
        }

        /// <summary>A press and a release of a key; the answer of the policy goes to the Orchestrator as <c>InputHub</c> sends it.</summary>
        public IReadOnlyList<Action> Press(int virtualKey)
        {
            var actions = new List<Action>();
            foreach (var transition in new[] { KeyTransition.Down, KeyTransition.Up })
            {
                _ms += 50;
                actions.AddRange(Send(Policy.OnKey(new KeyStroke(virtualKey, transition, false, _ms))));
            }

            return actions;
        }

        /// <summary>Esc held past the long press: the way out of the step.</summary>
        public void HoldBack()
        {
            _ms += 50;
            Send(Policy.OnKey(new KeyStroke(0x1B, KeyTransition.Down, false, _ms)));
            Time.Advance(TimeSpan.FromSeconds(1));
            Send(Policy.OnTimer(Time.GetUtcNow()));
            _ms += 1000;
            Send(Policy.OnKey(new KeyStroke(0x1B, KeyTransition.Up, false, _ms)));
        }

        public IReadOnlyList<Action> Pad(GamepadButton button)
        {
            var actions = new List<Action>();
            foreach (var buttons in new GamepadButton[][] { [button], [] })
            {
                _ms += 50;
                actions.AddRange(Send(Policy.OnGamepad(new GamepadSnapshot(_ms, buttons))));
            }

            return actions;
        }

        private IReadOnlyList<Action> Send(InputDecision decision)
        {
            if (decision.Button is { } button)
            {
                Handle(button);
            }

            foreach (var action in decision.Actions)
            {
                Handle(action);
            }

            return decision.Actions;
        }

        public void Dispose() => _store.Dispose();
    }

    private static ActionKind[] Kinds(IReadOnlyList<Action> actions) => [.. actions.Select(action => action.Kind)];

    private JsonNode? LearnedInFile()
    {
        var path = Path.Combine(_config, Preferences.FileName);
        return File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))!["remote"]?["learned"] : null;
    }

    private static void AssertBaseMapAndPadWork(Run run)
    {
        Assert.Equal([ActionKind.Up], Kinds(run.Press(0x26)));
        Assert.Equal([ActionKind.Down], Kinds(run.Press(0x28)));
        Assert.Equal([ActionKind.Left], Kinds(run.Press(0x25)));
        Assert.Equal([ActionKind.Right], Kinds(run.Press(0x27)));
        Assert.Equal([ActionKind.Ok], Kinds(run.Press(0x0D)));
        Assert.Equal([ActionKind.Back], Kinds(run.Press(0x1B)));
        Assert.Equal([ActionKind.Home], Kinds(run.Press(0x24)));
        Assert.Equal([ActionKind.Up], Kinds(run.Pad(GamepadButton.DpadUp)));
        Assert.Equal([ActionKind.Ok], Kinds(run.Pad(GamepadButton.A)));
        Assert.Equal([ActionKind.Back], Kinds(run.Pad(GamepadButton.B)));
    }

    [Fact]
    public void A_kept_button_writes_one_entry_and_works_at_once_and_after_a_restart()
    {
        var input = File.ReadAllBytes(Path.Combine(_config, "input.json"));
        using (var first = new Run(_config))
        {
            first.Boot();
            Assert.Empty(first.Press(RareKey));

            first.Handle(new StartLearning(ActionKind.Ok));
            first.Press(RareKey);
            Assert.Equal(LearningStage.Trial, first.Messages[^1].Stage);
            first.Handle(new DecideLearning(first.Messages[^1].LearnId, Keep: true));

            Assert.Equal(LearningResult.Saved, first.Messages[^1].Result);
            Assert.Equal("""[{"function":"ok","source":"key","code":179}]""", LearnedInFile()!.ToJsonString());
            Assert.Equal([ActionKind.Ok], Kinds(first.Press(RareKey)));
            AssertBaseMapAndPadWork(first);
        }

        // Before any command of the Orchestrator of the second start.
        using var second = new Run(_config);
        Assert.Equal([ActionKind.Ok], Kinds(second.Press(RareKey)));
        Assert.Equal(input, File.ReadAllBytes(Path.Combine(_config, "input.json")));
    }

    [Fact]
    public void A_kept_button_works_on_the_config_error_screen_from_the_first_press()
    {
        using (var first = new Run(_config))
        {
            first.Boot();
            first.Handle(new StartLearning(ActionKind.Ok));
            first.Press(RareKey);
            first.Handle(new DecideLearning(first.Messages[^1].LearnId, Keep: true));
        }

        File.WriteAllText(Path.Combine(_config, "apps.json"), "not json");

        using var second = new Run(_config);
        Assert.Equal([ActionKind.Ok], Kinds(second.Press(RareKey)));
    }

    [Fact]
    public void A_learned_usage_that_covers_a_device_of_input_json_leaves_one_entry_without_the_code()
    {
        // input.json of the fixture gives the usage 0x00CF to the dongle only.
        File.WriteAllText(
            Path.Combine(_config, Preferences.FileName),
            """{ "schemaVersion": 1, "remote": { "learned": [ { "function": "ok", "source": "hid", "code": 207 } ] } }""");
        var log = new RecordingLog();

        ConfigLoader.Load(_config, log);

        var entry = Assert.Single(log.Entries, entry => entry.Msg == "settingOverridden");
        Assert.Equal(["key"], entry.Data!.Keys);
        Assert.Equal("remote.learned", entry.Data["key"]);
    }

    [Theory]
    [InlineData("undo")]
    [InlineData("timeout")]
    [InlineData("silence")]
    [InlineData("heldBack")]
    [InlineData("foregroundInStep")]
    [InlineData("foregroundInTrial")]
    [InlineData("alreadyWorks")]
    [InlineData("failedWrite")]
    public void A_learning_without_keep_leaves_no_entry_and_takes_no_button(string way)
    {
        var input = File.ReadAllBytes(Path.Combine(_config, "input.json"));
        using var run = new Run(_config);
        run.Boot();
        run.Handle(new StartLearning(ActionKind.Ok));

        if (way == "silence")
        {
            run.Time.Advance(TimeSpan.FromSeconds(10));
            run.Handle(new TimerElapsed(LearningPolicy.TimerId));
        }
        else if (way == "heldBack")
        {
            run.HoldBack();
        }
        else if (way == "foregroundInStep")
        {
            run.Handle(new ForegroundChanged(0x9999, 5));
        }
        else if (way == "alreadyWorks")
        {
            run.Press(0x0D);
        }
        else
        {
            run.Press(RareKey);
            if (way == "undo")
            {
                run.Handle(new DecideLearning(run.Messages[^1].LearnId, Keep: false));
            }
            else if (way == "foregroundInTrial")
            {
                run.Handle(new ForegroundChanged(0x9999, 5));
            }
            else if (way == "failedWrite")
            {
                // The write cannot replace a file that another process holds.
                var path = Path.Combine(_config, Preferences.FileName);
                File.WriteAllText(path, """{ "schemaVersion": 1 }""");
                using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                run.Handle(new DecideLearning(run.Messages[^1].LearnId, Keep: true));
                Assert.Equal(LearningResult.SaveFailed, run.Messages[^1].Result);
            }
            else
            {
                run.Time.Advance(TimeSpan.FromSeconds(20));
                run.Handle(new TimerElapsed(LearningPolicy.TimerId));
            }
        }

        Assert.Equal(LearningStage.None, run.Messages[^1].Stage);
        Assert.Null(LearnedInFile());
        Assert.Empty(run.Press(RareKey));
        AssertBaseMapAndPadWork(run);
        Assert.Equal(input, File.ReadAllBytes(Path.Combine(_config, "input.json")));
    }
}
