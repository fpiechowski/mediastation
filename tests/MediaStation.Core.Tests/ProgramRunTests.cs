using System.Globalization;
using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Native;
using MediaStation.App.Hosts.Programs;
using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.6 (E02-REQ-12, E02-REQ-15, E02-REQ-16): the whole way from <c>requestPrograms</c> to the start of the program, with the messages of the Shell
/// as JSON and the real bridge, loop, router, port of the list, store on a temporary folder and native host. Only the read of the Start menu, the process
/// and its window are fake; the WebView2 is not here.
/// </summary>
public sealed class ProgramRunTests : IDisposable
{
    private const string Kodi = @"C:\Program Files\Kodi\kodi.exe";
    private const string Vlc = @"C:\Apps\VLC\vlc.exe";

    private static readonly string ShellUri = ShellOrigin.Uri.ToString();

    private readonly string _root = Directory.CreateTempSubdirectory("ms-programs-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_program_of_the_list_becomes_a_tile_that_starts_it_and_then_its_next_program()
    {
        using var app = Start(new NativeAppHostTests.Rig());
        var rig = app.Rig;

        app.Send("requestPrograms", "{}");
        app.WaitFor(() => app.All("programs").Length == 1, "the list");
        var list = app.All("programs")[0]["programs"]!.AsArray();
        Assert.Equal(["Kodi", "VLC"], list.Select(program => (string)program!["name"]!));
        Assert.Equal("images", (string)list[0]!["icon"]!["host"]!);
        var icon = (string)list[0]!["icon"]!["file"]!;
        Assert.True(File.Exists(Path.Combine(app.Images, icon)));

        var added = app.Change("s1", $$"""{"kind":"addProgram","programKey":"{{list[0]!["programKey"]}}"}""");
        var appId = (string)added["args"]!["appId"]!;
        JsonNode Tile() => app.All("snapshot")[^1]["apps"]!.AsArray().Single(app => (string)app!["appId"]! == appId)!;
        Assert.Equal(("Kodi", icon), ((string)Tile()["title"]!, (string)Tile()["icon"]!["file"]!));

        var process = rig.Prepare();
        rig.AddWindow(process.Id);
        app.Send("launchApp", $$"""{"appId":"{{appId}}"}""");
        app.WaitFor(() => rig.Posted.OfType<CommandCompleted>().Count() == 1, "the start");
        var first = Assert.Single(rig.Starts);
        Assert.Equal(Kodi, first.FileName);
        Assert.Equal(["--fs", "two words"], first.ArgumentList);

        // Another program for the running tile: the window stays, and the next start runs the new one.
        app.Change("s2", $$"""{"kind":"setProgram","appId":"{{appId}}","programKey":"{{list[1]!["programKey"]}}"}""");
        Assert.Empty(rig.PostedCloses);
        Assert.Equal("VLC", (string)Tile()["title"]!);
        Assert.Null(Tile()["icon"]);
        process.Exit();
        app.WaitFor(() => (string)Tile()["state"]! == "notRunning", "the end of the first program");

        rig.AddWindow(rig.Prepare().Id);
        app.Send("launchApp", $$"""{"appId":"{{appId}}"}""");
        app.WaitFor(() => rig.Starts.Count == 2, "the second start");
        Assert.Equal(Vlc, rig.Starts[1].FileName);
        Assert.Empty(rig.Starts[1].ArgumentList);
    }

    /// <summary>
    /// Ticket 2.10 (E02-REQ-20): a program that runs as administrator gets the fact into <c>preferences.json</c> and into <c>settings</c>, the value lives
    /// through a restart of MediaStation, and another program of the tile removes it.
    /// </summary>
    [Fact]
    public void A_program_that_runs_as_administrator_warns_after_a_restart_until_the_tile_gets_another_program()
    {
        string appId;
        string PreferencesFile() => File.ReadAllText(Path.Combine(_root, "config", "preferences.json"));
        static bool Elevated(Instance app, string appId) =>
            app.All("settings") is { Length: > 0 } settings
            && settings[^1]["tiles"]!.AsArray().SingleOrDefault(tile => (string)tile!["appId"]! == appId) is { } tile
            && (bool)tile["elevated"]!;

        using (var app = Start(new NativeAppHostTests.Rig { ReadElevated = static _ => true }))
        {
            app.Send("requestPrograms", "{}");
            app.WaitFor(() => app.All("programs").Length == 1, "the list");
            var key = (string)app.All("programs")[0]["programs"]![0]!["programKey"]!;
            appId = (string)app.Change("s1", $$"""{"kind":"addProgram","programKey":"{{key}}"}""")["args"]!["appId"]!;
            Assert.False(Elevated(app, appId));

            app.Rig.AddWindow(app.Rig.Prepare().Id);
            app.Send("launchApp", $$"""{"appId":"{{appId}}"}""");
            app.WaitFor(() => Elevated(app, appId), "the warning");

            Assert.True((bool)JsonNode.Parse(PreferencesFile())!["tiles"]![appId]!["elevated"]!);
        }

        using var next = Start(new NativeAppHostTests.Rig());
        next.WaitFor(() => next.All("settings").Length > 0, "the settings of the start");
        Assert.True(Elevated(next, appId));
        Assert.Empty(next.Rig.Starts);

        next.Send("requestPrograms", "{}");
        next.WaitFor(() => next.All("programs").Length == 1, "the list");
        var other = (string)next.All("programs")[0]["programs"]![1]!["programKey"]!;
        next.Change("s2", $$"""{"kind":"setProgram","appId":"{{appId}}","programKey":"{{other}}"}""");

        Assert.False(Elevated(next, appId));
        Assert.DoesNotContain("elevated", PreferencesFile());
    }

    /// <summary>
    /// Ticket 2.7 (E02-REQ-17): the same way for a program of the Store. Its AUMID goes to <c>preferences.json</c> and to <c>appLaunch</c>, and to no
    /// message of the Shell. The second start of the tile in the background brings the same window back without a second activation.
    /// </summary>
    [Fact]
    public void A_program_of_the_Store_becomes_a_tile_that_activates_it_once_and_then_its_next_program()
    {
        const string Aumid = "Contoso.App_0123456789abc!App";
        const int ActivatedPid = 900;
        const long FrameHwnd = (ActivatedPid * 10) + 1;
        using var app = Start(
            new NativeAppHostTests.Rig(),
            new RawProgram("Contoso", null, [], static () => [4, 5]) { ParsingName = Aumid });
        var rig = app.Rig;
        JsonNode Saved() => JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "config", "preferences.json")))!["ownApps"]![0]!["program"]!;

        app.Send("requestPrograms", "{}");
        app.WaitFor(() => app.All("programs").Length == 1, "the list");
        var list = app.All("programs")[0]["programs"]!.AsArray();
        Assert.Equal(["Contoso", "Kodi", "VLC"], list.Select(program => (string)program!["name"]!));
        Assert.Equal(["icon", "name", "programKey", "tileAppId"], list[0]!.AsObject().Select(field => field.Key).Order(StringComparer.Ordinal));
        var icon = (string)list[0]!["icon"]!["file"]!;

        var appId = (string)app.Change("s1", $$"""{"kind":"addProgram","programKey":"{{list[0]!["programKey"]}}"}""")["args"]!["appId"]!;
        JsonNode Tile() => app.All("snapshot")[^1]["apps"]!.AsArray().Single(app => (string)app!["appId"]! == appId)!;
        Assert.Equal(("Contoso", icon), ((string)Tile()["title"]!, (string)Tile()["icon"]!["file"]!));
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["aumid"] = Aumid }, Saved()), Saved().ToJsonString());

        var process = rig.Openable(ActivatedPid);
        rig.OnActivate = _ =>
        {
            rig.Parents.Add(new KeyValuePair<int, int>(ActivatedPid, 800));
            rig.Windows.Add(new WindowInfo(FrameHwnd, 77, "ApplicationFrameWindow", Visible: true, HasOwner: false), Aumid);
            return new StoreActivation(0, ActivatedPid);
        };
        app.Send("launchApp", $$"""{"appId":"{{appId}}"}""");
        app.WaitFor(() => (string)Tile()["state"]! == "foreground", "the start");
        Assert.Equal(FrameHwnd, Assert.Single(rig.Posted.OfType<AppWindowAttached>()).Hwnd);

        app.Post(new Contracts.Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 5));
        app.WaitFor(() => (string)Tile()["state"]! == "background", "Home");
        app.Send("launchApp", $$"""{"appId":"{{appId}}"}""");
        app.WaitFor(() => (string)Tile()["state"]! == "foreground", "the second open");

        Assert.Contains(rig.Log.Entries, e => e.Msg == "windowCommand" && (string)e.Data!["type"]! == "ActivateWindow" && Convert.ToInt64(e.Data["hwnd"], CultureInfo.InvariantCulture) == FrameHwnd);
        Assert.Equal([Aumid], rig.Activations);
        Assert.Empty(rig.Starts);
        Assert.Equal(0, process.KillCalls);

        app.Change("s2", $$"""{"kind":"setProgram","appId":"{{appId}}","programKey":"{{list[1]!["programKey"]}}"}""");

        Assert.Equal("Kodi", (string)Tile()["title"]!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "exe": "C:\\Program Files\\Kodi\\kodi.exe", "args": ["--fs", "two words"] }"""), Saved()), Saved().ToJsonString());
        Assert.All(app.Messages(), message => Assert.DoesNotContain("Contoso.App", message, StringComparison.OrdinalIgnoreCase));
        Assert.All(
            rig.Log.Entries.Where(e => e.Msg != "appLaunch"),
            e => Assert.DoesNotContain(e.Data?.Values ?? [], value => value?.ToString()?.Contains("Contoso.App", StringComparison.OrdinalIgnoreCase) == true));
    }

    /// <summary>One MediaStation on <see cref="_root"/>, ready, with the fake process world of <paramref name="rig"/>.</summary>
    private Instance Start(NativeAppHostTests.Rig rig, params RawProgram[] more) => new(_root, rig, more);

    private sealed class Instance : IDisposable
    {
        private readonly List<IDisposable> _disposables = [];
        private readonly TextFieldPrivacyTests.View _view = new();
        private readonly ShellBridge _bridge;

        private readonly OrchestratorLoop _loop;

        public Instance(string root, NativeAppHostTests.Rig rig, RawProgram[] more)
        {
            var configDir = Directory.CreateDirectory(Path.Combine(root, "config")).FullName;
            Images = Path.Combine(root, "images");
            foreach (var file in (string[])["apps.json", "input.json", "settings.json"])
            {
                File.Copy(TextFieldPrivacyTests.Fixture(file), Path.Combine(configDir, file), overwrite: true);
            }

            Rig = rig;
            var log = rig.Log;
            var ports = new TextFieldPrivacyTests.Ports();
            OrchestratorLoop? postsTo = null;
            var load = ConfigLoader.Load(configDir, log);
            var store = Own(new PreferencesStore(configDir, load.HasTechnicalFile, load.Loaded, message => postsTo!.Post(message), log, TimeProvider.System));
            _bridge = new ShellBridge(ShellSnapshotFactory.FromConfig(load.Result, rev: 0), log, work => work(), static () => 100, intent => postsTo!.Post(intent));
            _bridge.Attach(_view);
            var timers = Own(new TimerScheduler(rig.Time, message => postsTo?.Post(message)));
            var programList = Own(new ProgramListPort(
                () =>
                [
                    new RawProgram("VLC", Vlc, [], static () => null),
                    new RawProgram("Kodi", Kodi, ["--fs", "two words"], static () => [1, 2, 3]),
                    .. more,
                ],
                static _ => true,
                Images,
                message => postsTo!.Post(message),
                log));
            var router = new CommandRouter(
                new Dictionary<AppType, IAppHostPort> { [AppType.Web] = ports, [AppType.Moonlight] = ports, [AppType.Native] = rig.Port },
                new LogWindowManagerPort(log),
                ports,
                new InputHubRoutingPort(new InputRoutingState(), log),
                ports,
                timers,
                new LogOskPort(log),
                log,
                preferences: store,
                autostart: new SilentAutostartPort(),
                programs: programList);
            var loop = Own(new OrchestratorLoop(
                HostSelection.CreateOrchestrator(load.Result.Config!, rig.Time, foregroundLookup: null),
                router.Dispatch,
                _bridge.Publish,
                _bridge.PublishAction,
                log,
                _bridge.PublishSettings,
                _bridge.PublishSettingResult,
                _bridge.PublishText,
                _bridge.PublishPrograms));
            postsTo = loop;
            _loop = loop;
            rig.Forward = loop.Post;

            Send("ready", "null");
            loop.Start();
            store.OpenWrites();
            loop.Post(new ReadinessReported());
        }

        public NativeAppHostTests.Rig Rig { get; }

        public string Images { get; }

        public void Post(IOrchestratorMessage message) => _loop.Post(message);

        /// <summary>Every message that the Shell got, as JSON text.</summary>
        public string[] Messages() => [.. _view.Sent.Select(node => node.ToJsonString())];

        public void Send(string type, string payload) => _bridge.OnWebMessage(() => $$"""{"v":1,"type":"{{type}}","payload":{{payload}}}""", ShellUri);

        public JsonNode[] All(string type) => [.. _view.Sent.Where(node => (string)node["type"]! == type).Select(node => node["payload"]!)];

        public void WaitFor(Func<bool> condition, string what) =>
            TestWait.Until(condition, () => $"Timed out waiting for {what}; log: {string.Join(", ", Rig.Log.Messages())}.");

        /// <summary>A change of a setting that succeeds; its answer.</summary>
        public JsonNode Change(string id, string change)
        {
            Send("changeSetting", $$"""{"changeId":"{{id}}","change":{{change}}}""");
            WaitFor(() => All("settingResult").Any(answer => (string)answer["changeId"]! == id), $"the answer to {id}");
            var answer = All("settingResult").Single(answer => (string)answer["changeId"]! == id);
            Assert.True((bool)answer["ok"]!);
            return answer;
        }

        // The last made goes first: the loop stops before the ports and the store that it uses.
        public void Dispose()
        {
            for (var index = _disposables.Count - 1; index >= 0; index--)
            {
                _disposables[index].Dispose();
            }
        }

        private T Own<T>(T disposable)
            where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }
    }
}
