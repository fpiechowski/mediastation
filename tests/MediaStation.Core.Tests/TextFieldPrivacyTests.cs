using System.Collections.Concurrent;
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

/// <summary>
/// A whole run of a text field with the real loop, bridge, keyboard port and store on a temporary folder (ticket 1.7; E01-REQ-12): no entry of the log
/// holds the typed value, also after a bad envelope and after a disk error.
/// </summary>
public sealed class TextFieldPrivacyTests : IDisposable
{
    private const string Marker = "Zosia42secret";
    private static readonly string[] Technical = ["apps.json", "input.json", "settings.json"];
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly string ShellUri = ShellOrigin.Uri.ToString();

    private readonly string _config = Directory.CreateTempSubdirectory("ms-privacy-").FullName;

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private static string Fixture(string file)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "tests", "fixtures", "config-v0.3.0", file);
    }

    /// <summary>Each entry as the file has it, also with its exception.</summary>
    private sealed class LineLog : ILog
    {
        private readonly ConcurrentQueue<(string Msg, string Line)> _entries = new();

        public IReadOnlyList<(string Msg, string Line)> Entries => [.. _entries];

        public void Write(LogLevel level, string src, string msg, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null) =>
            _entries.Enqueue((msg, JsonLinesLog.Format(DateTimeOffset.UnixEpoch, level, src, msg, data, error)));
    }

    private sealed class View : IShellView
    {
        private readonly ConcurrentQueue<string> _sent = new();

        public IReadOnlyList<JsonNode> Sent => [.. _sent.Select(json => JsonNode.Parse(json)!)];

        public void PostWebMessageAsJson(string json) => _sent.Enqueue(json);

        public void Focus()
        {
        }
    }

    private sealed class Surface : IOskSurface
    {
        public long Hwnd => 0x7777;

        public void Reposition()
        {
        }

        public void Present(OskView view)
        {
        }

        public string? LoadedFontFamily() => "Roboto Flex";

        public string? LoadedBodyFontFamily() => "Roboto Flex";

        public event global::System.Action<OskPointerEvent>? Pointer
        {
            add { }
            remove { }
        }
    }

    private sealed class Visibility : IOskWindowVisibility
    {
        public event global::System.Action<long>? OskShowFailed
        {
            add { }
            remove { }
        }

        public void ShowOsk(long hwnd, long showId)
        {
        }

        public void HideOsk(long hwnd, long showId)
        {
        }
    }

    private sealed class Sinks : IWebTextSink, IForegroundTextSink
    {
        public void InsertText(string appId, string text)
        {
        }

        public void DeleteBackward(string appId)
        {
        }

        public void TypeText(long hwnd, string text)
        {
        }

        public void EraseBackward(long hwnd)
        {
        }
    }

    private sealed class Ports : IAppHostPort, IAudioRouterPort, IKeyInjectionPort
    {
        public void Start(StartApp command)
        {
        }

        public void Stop(StopApp command)
        {
        }

        public void Probe(ProbeExisting command)
        {
        }

        public void SendBack(SendPageBack command)
        {
        }

        public void NavigateBack(NavigateBack command)
        {
        }

        public void SendOsk(SendPageOsk command)
        {
        }

        public void SendAction(SendPageAction command)
        {
        }

        public void SendPause(SendPagePause command)
        {
        }

        public void SendPrepareClose(SendPagePrepareClose command)
        {
        }

        public void Renew(RenewSession command)
        {
        }

        public void Execute(AudioCommand command)
        {
        }

        public void Execute(SendKey command)
        {
        }
    }

    private static void WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "the run did not get there in time");
            Thread.Sleep(5);
        }
    }

    [Fact]
    public void No_entry_of_a_whole_run_holds_a_typed_value()
    {
        foreach (var file in Technical)
        {
            File.Copy(Fixture(file), Path.Combine(_config, file));
        }

        var log = new LineLog();
        var view = new View();
        OrchestratorLoop? postsTo = null;
        var time = new FakeTimeProvider();
        var load = ConfigLoader.Load(_config, log);
        var config = load.Result.Config!;
        using var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, message => postsTo!.Post(message), log, TimeProvider.System);
        var bridge = new ShellBridge(ShellSnapshotFactory.FromConfig(load.Result, rev: 0), log, work => work(), static () => 100, intent => postsTo!.Post(intent));
        bridge.Attach(view);
        var port = new WindowOskPort(new Surface(), new Visibility(), new Sinks(), new Sinks(), message => postsTo!.Post(message), () => 100, work => work(), log, shellSink: bridge);
        using var timers = new TimerScheduler(time, message => postsTo?.Post(message));
        var ports = new Ports();
        var router = new CommandRouter(
            config.Apps.Apps.ToDictionary(app => app.Id, AppEntry.AppTypeOf, StringComparer.Ordinal),
            new Dictionary<AppType, IAppHostPort> { [AppType.Web] = ports, [AppType.Moonlight] = ports, [AppType.Native] = ports },
            new LogWindowManagerPort(log),
            ports,
            new InputHubRoutingPort(new InputRoutingState(), log),
            ports,
            timers,
            port,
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
            bridge.PublishText);
        postsTo = loop;

        void FromShell(string json) => bridge.OnWebMessage(() => json, ShellUri);
        long Count(string type) => view.Sent.Count(node => (string)node["type"]! == type);
        JsonNode Last(string type) => view.Sent.Last(node => (string)node["type"]! == type)["payload"]!;

        FromShell("""{"v":1,"type":"ready","payload":null}""");
        loop.Start();
        store.OpenWrites();
        loop.Post(new ReadinessReported());

        // Opens the field, types one key of the keyboard and finishes; the value of the Shell carries the marker.
        long Finish(string open, int expected)
        {
            FromShell(open);
            WaitFor(() => Count("textOpen") == expected);
            var showId = (long)Last("textOpen")["showId"]!;
            loop.Post(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 100));
            WaitFor(() => Count("textInsert") == expected);
            loop.Post(new OskCloseRequested(showId, OskCloseKey.Done));
            WaitFor(() => Count("textFinish") == expected);
            return showId;
        }

        var first = Finish("""{"v":1,"type":"openTextField","payload":{"field":"userName"}}""", 1);
        // Bad envelopes of the value: the wrong type of a field, and half of a surrogate pair.
        FromShell($$$"""{"v":1,"type":"commitText","payload":{"showId":"x","changeId":"s0","field":"userName","value":"{{{Marker}}}"}}""");
        FromShell($$$"""{"v":1,"type":"commitText","payload":{"showId":{{{first}}},"changeId":"s0","field":"userName","value":"{{{Marker}}}\uD800"}}""");
        FromShell($$$"""{"v":1,"type":"commitText","payload":{"showId":{{{first}}},"changeId":"s1","field":"userName","value":"{{{Marker}}}"}}""");
        WaitFor(() => Count("textClose") == 1);
        Assert.True((bool)Last("textResult")["ok"]!);

        // The second value cannot be written: the file is held, so the move onto it fails.
        var second = Finish("""{"v":1,"type":"openTextField","payload":{"field":"tileTitle","appId":"plex"}}""", 2);
        var written = File.ReadAllBytes(Path.Combine(_config, Preferences.FileName));
        using (new FileStream(Path.Combine(_config, Preferences.FileName), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            FromShell($$$"""{"v":1,"type":"commitText","payload":{"showId":{{{second}}},"changeId":"s2","field":"tileTitle","appId":"plex","value":"{{{Marker}}}"}}""");
            WaitFor(() => Count("textResult") == 2);
        }

        Assert.False((bool)Last("textResult")["ok"]!);
        Assert.Equal(written, File.ReadAllBytes(Path.Combine(_config, Preferences.FileName)));
        FromShell($$$"""{"v":1,"type":"cancelText","payload":{"showId":{{{second}}}}}""");
        WaitFor(() => Count("textClose") == 2);

        var entries = log.Entries;
        Assert.Equal(2, entries.Count(entry => entry.Msg == "bridgeMessageRejected"));
        Assert.Contains(entries, entry => entry.Msg == "textCommitted");
        Assert.Contains(entries, entry => entry.Msg == "textResult");
        Assert.Contains(entries, entry => entry.Msg == "oskPanelShown");
        Assert.All(entries, entry => Assert.DoesNotContain(Marker, entry.Line, StringComparison.Ordinal));
        Assert.Contains(Marker, File.ReadAllText(Path.Combine(_config, Preferences.FileName)), StringComparison.Ordinal);
    }
}
