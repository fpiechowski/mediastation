using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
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
        var configDir = Directory.CreateDirectory(Path.Combine(_root, "config")).FullName;
        var images = Path.Combine(_root, "images");
        foreach (var file in (string[])["apps.json", "input.json", "settings.json"])
        {
            File.Copy(TextFieldPrivacyTests.Fixture(file), Path.Combine(configDir, file));
        }

        var rig = new NativeAppHostTests.Rig();
        var log = rig.Log;
        var view = new TextFieldPrivacyTests.View();
        var ports = new TextFieldPrivacyTests.Ports();
        OrchestratorLoop? postsTo = null;
        var load = ConfigLoader.Load(configDir, log);
        using var store = new PreferencesStore(configDir, load.HasTechnicalFile, load.Loaded, message => postsTo!.Post(message), log, TimeProvider.System);
        var bridge = new ShellBridge(ShellSnapshotFactory.FromConfig(load.Result, rev: 0), log, work => work(), static () => 100, intent => postsTo!.Post(intent));
        bridge.Attach(view);
        using var timers = new TimerScheduler(rig.Time, message => postsTo?.Post(message));
        using var programList = new ProgramListPort(
            static () =>
            [
                new RawProgram("VLC", Vlc, [], static () => null),
                new RawProgram("Kodi", Kodi, ["--fs", "two words"], static () => [1, 2, 3]),
            ],
            static _ => true,
            images,
            message => postsTo!.Post(message),
            log);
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
        using var loop = new OrchestratorLoop(
            HostSelection.CreateOrchestrator(load.Result.Config!, rig.Time, foregroundLookup: null),
            router.Dispatch,
            bridge.Publish,
            bridge.PublishAction,
            log,
            bridge.PublishSettings,
            bridge.PublishSettingResult,
            bridge.PublishText,
            bridge.PublishPrograms);
        postsTo = loop;
        rig.Forward = loop.Post;

        void Send(string type, string payload) => bridge.OnWebMessage(() => $$"""{"v":1,"type":"{{type}}","payload":{{payload}}}""", ShellUri);
        JsonNode[] All(string type) => [.. view.Sent.Where(node => (string)node["type"]! == type).Select(node => node["payload"]!)];
        void WaitFor(Func<bool> condition, string what) =>
            TestWait.Until(condition, () => $"Timed out waiting for {what}; log: {string.Join(", ", log.Messages())}.");
        JsonNode Change(string id, string change)
        {
            Send("changeSetting", $$"""{"changeId":"{{id}}","change":{{change}}}""");
            WaitFor(() => All("settingResult").Any(answer => (string)answer["changeId"]! == id), $"the answer to {id}");
            var answer = All("settingResult").Single(answer => (string)answer["changeId"]! == id);
            Assert.True((bool)answer["ok"]!);
            return answer;
        }

        Send("ready", "null");
        loop.Start();
        store.OpenWrites();
        loop.Post(new ReadinessReported());

        Send("requestPrograms", "{}");
        WaitFor(() => All("programs").Length == 1, "the list");
        var list = All("programs")[0]["programs"]!.AsArray();
        Assert.Equal(["Kodi", "VLC"], list.Select(program => (string)program!["name"]!));
        Assert.Equal("images", (string)list[0]!["icon"]!["host"]!);
        var icon = (string)list[0]!["icon"]!["file"]!;
        Assert.True(File.Exists(Path.Combine(images, icon)));

        var added = Change("s1", $$"""{"kind":"addProgram","programKey":"{{list[0]!["programKey"]}}"}""");
        var appId = (string)added["args"]!["appId"]!;
        JsonNode Tile() => All("snapshot")[^1]["apps"]!.AsArray().Single(app => (string)app!["appId"]! == appId)!;
        Assert.Equal(("Kodi", icon), ((string)Tile()["title"]!, (string)Tile()["icon"]!["file"]!));

        var process = rig.Prepare();
        rig.AddWindow(process.Id);
        Send("launchApp", $$"""{"appId":"{{appId}}"}""");
        WaitFor(() => rig.Posted.OfType<CommandCompleted>().Count() == 1, "the start");
        var first = Assert.Single(rig.Starts);
        Assert.Equal(Kodi, first.FileName);
        Assert.Equal(["--fs", "two words"], first.ArgumentList);

        // Another program for the running tile: the window stays, and the next start runs the new one.
        Change("s2", $$"""{"kind":"setProgram","appId":"{{appId}}","programKey":"{{list[1]!["programKey"]}}"}""");
        Assert.Empty(rig.PostedCloses);
        Assert.Equal("VLC", (string)Tile()["title"]!);
        Assert.Null(Tile()["icon"]);
        process.Exit();
        WaitFor(() => (string)Tile()["state"]! == "notRunning", "the end of the first program");

        rig.AddWindow(rig.Prepare().Id);
        Send("launchApp", $$"""{"appId":"{{appId}}"}""");
        WaitFor(() => rig.Starts.Count == 2, "the second start");
        Assert.Equal(Vlc, rig.Starts[1].FileName);
        Assert.Empty(rig.Starts[1].ArgumentList);
    }
}
