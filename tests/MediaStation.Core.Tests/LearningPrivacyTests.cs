using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>The code of a button is in no log entry, no message and no <c>ToString()</c> (E04-REQ-09, AD-28).</summary>
public sealed class LearningPrivacyTests : IDisposable
{
    // A code whose text nothing else of the run holds: 247, and 0xF7 as the input log writes a key.
    private const int Code = 0xF7;
    private static readonly string CodeText = Code.ToString(CultureInfo.InvariantCulture);
    private static readonly string HexText = $"0x{Code:X2}";
    private static readonly string[] Technical = ["apps.json", "input.json", "settings.json"];

    private readonly string _config = Directory.CreateTempSubdirectory("ms-learning-privacy-").FullName;

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private sealed class LineLog : ILog
    {
        private readonly ConcurrentQueue<(string Msg, string Line)> _entries = new();

        public IReadOnlyList<(string Msg, string Line)> Entries => [.. _entries];

        /// <summary>The <c>data</c> of each entry with this name, as the file has it.</summary>
        public IReadOnlyList<string> Data(string msg) =>
            [.. _entries.Where(entry => entry.Msg == msg).Select(entry => JsonNode.Parse(entry.Line)!["data"]!.ToJsonString())];

        public void Write(LogLevel level, string src, string msg, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null) =>
            _entries.Enqueue((msg, JsonLinesLog.Format(DateTimeOffset.UnixEpoch, level, src, msg, data, error)));
    }

    [Fact]
    public void No_record_of_a_learning_shows_the_code()
    {
        var button = new LearnedButton(ActionKind.Home, ButtonSource.Key, Code);
        var change = new LearnButtonPreference { Buttons = [button] };
        object[] records =
        [
            button,
            change,
            new RawButtonObserved(1, ButtonSource.Key, null, ButtonPress.Short, false) { Code = Code },
            new SetInputMap(1) { Learned = [button] },
            new ApplyPreferenceChange(1, change, null),
            new Preferences(UiLanguage.Auto, string.Empty, new WizardPreference(WizardState.Done, null)) { Learned = [button] },
        ];

        Assert.All(records, record =>
        {
            Assert.DoesNotContain(CodeText, record.ToString()!, StringComparison.Ordinal);
            Assert.DoesNotContain(CodeText, JsonSerializer.Serialize(record, record.GetType(), ContractJson.Options), StringComparison.Ordinal);
        });
    }

    [Fact]
    public void No_exported_schema_of_the_learning_has_a_field_for_a_code()
    {
        var schemas = ContractJson.ExportSchemas();
        string[] files =
        [
            "apply-preference-change.schema.json",
            "raw-button-observed.schema.json",
            "set-input-map.schema.json",
            "shell-learning.schema.json",
            "shell-settings.schema.json",
            "start-learning.schema.json",
            "decide-learning.schema.json",
        ];

        Assert.All(files, file => Assert.DoesNotContain("\"code\"", schemas[file], StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void No_log_entry_and_no_message_to_the_shell_of_a_whole_learning_holds_the_code()
    {
        foreach (var file in Technical)
        {
            File.Copy(TextFieldPrivacyTests.Fixture(file), Path.Combine(_config, file));
        }

        var log = new LineLog();
        var view = new TextFieldPrivacyTests.View();
        OrchestratorLoop? postsTo = null;
        var time = new FakeTimeProvider();
        var load = ConfigLoader.Load(_config, log);
        var config = load.Result.Config!;
        using var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, message => postsTo!.Post(message), log, TimeProvider.System);
        var bridge = new ShellBridge(ShellSnapshotFactory.FromConfig(load.Result, rev: 0), log, work => work(), static () => 100, intent => postsTo!.Post(intent));
        bridge.Attach(view);
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var ports = new TextFieldPrivacyTests.Ports();
        var routing = new InputRoutingState();
        var map = new InputMapState(config.Input, config.Preferences.Learned);
        var router = new CommandRouter(
            new Dictionary<AppType, IAppHostPort> { [AppType.Web] = ports, [AppType.Moonlight] = ports, [AppType.Native] = ports },
            new LogWindowManagerPort(log),
            ports,
            new InputHubRoutingPort(routing, log, null, map),
            ports,
            timers,
            new LogOskPort(log),
            log,
            preferences: store,
            autostart: new SilentAutostartPort());
        using var loop = new OrchestratorLoop(
            HostSelection.CreateOrchestrator(config, time, foregroundLookup: null),
            router.Dispatch,
            bridge.Publish,
            bridge.PublishAction,
            log,
            bridge.PublishSettings,
            bridge.PublishSettingResult,
            bridge.PublishText,
            publishLearning: bridge.PublishLearning);
        postsTo = loop;

        void FromShell(string json) => bridge.OnWebMessage(() => json, ShellOrigin.Uri.ToString());
        JsonNode? Last(string type) => view.Sent.LastOrDefault(node => (string)node["type"]! == type)?["payload"];
        void WaitFor(Func<bool> condition) => TestWait.Until(condition, () => "the run did not get there in time", pollMs: 5);

        FromShell("""{"v":1,"type":"ready","payload":null}""");
        loop.Start();
        store.OpenWrites();
        loop.Post(new ReadinessReported());

        FromShell("""{"v":1,"type":"startLearning","payload":{"function":"home"}}""");
        WaitFor(() => (string?)Last("learning")?["stage"] == "step" && routing.Current.Mode == InputMode.Learning);
        var learnId = (long)Last("learning")!["learnId"]!;
        // The press goes through the real policy with the trace of MS_INPUT_TRACE=1 around it.
        var input = new TracingInputTarget(new InputPolicy(config.Input, time, routing, map: map), log, routing);
        Assert.Null(input.OnKey(new KeyStroke(Code, KeyTransition.Down, false, 1000)).Button);
        loop.Post(Assert.IsType<RawButtonObserved>(input.OnKey(new KeyStroke(Code, KeyTransition.Up, false, 1100)).Button));
        WaitFor(() => (string?)Last("learning")?["stage"] == "trial");
        FromShell($$$"""{"v":1,"type":"decideLearning","payload":{"learnId":{{{learnId}}},"keep":true}}""");
        WaitFor(() => (string?)Last("learning")?["result"] == "saved");

        Assert.Contains(CodeText, File.ReadAllText(Path.Combine(_config, Preferences.FileName)), StringComparison.Ordinal);
        var entries = log.Entries;
        Assert.Equal(["""{"function":"home","outcome":"learned"}"""], log.Data("learningStep"));
        Assert.Equal(["""{"added":1,"kept":true}"""], log.Data("learningFinished"));
        Assert.Contains(entries, entry => entry.Msg == "inputMap");
        foreach (var text in new[] { CodeText, HexText })
        {
            Assert.All(entries, entry => Assert.DoesNotContain(text, entry.Line, StringComparison.OrdinalIgnoreCase));
            Assert.All(view.Sent, message => Assert.DoesNotContain(text, message.ToJsonString(), StringComparison.OrdinalIgnoreCase));
        }
    }
}
