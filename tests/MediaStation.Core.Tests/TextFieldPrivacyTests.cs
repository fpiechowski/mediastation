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

    internal static string Fixture(string file)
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

    internal sealed class View : IShellView
    {
        private readonly ConcurrentQueue<string> _sent = new();

        public IReadOnlyList<JsonNode> Sent => [.. _sent.Select(json => JsonNode.Parse(json)!)];

        /// <summary>From now on the send of <c>settings</c> throws, as the closed view does.</summary>
        public volatile bool RefusesSettings;

        public void PostWebMessageAsJson(string json)
        {
            if (RefusesSettings && (string)JsonNode.Parse(json)!["type"]! == "settings")
            {
                throw new InvalidOperationException("the view is gone");
            }

            _sent.Enqueue(json);
        }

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

    internal sealed class Ports : IAppHostPort, IAudioRouterPort, IKeyInjectionPort
    {
        public void SetRegistry(SetAppRegistry command)
        {
        }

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

        // Ticket 2.2: the address and the name of a website tile (E02-REQ-10). A refused address, then an accepted one.
        var third = Finish("""{"v":1,"type":"openTextField","payload":{"field":"siteAddress","length":0}}""", 3);
        FromShell($$$"""{"v":1,"type":"commitText","payload":{"showId":{{{third}}},"changeId":"s3","field":"siteAddress","value":"{{{Marker}}} example"}}""");
        WaitFor(() => Count("textResult") == 3);
        Assert.False((bool)Last("textResult")["ok"]!);
        loop.Post(new OskCloseRequested(third, OskCloseKey.Done));
        WaitFor(() => Count("textFinish") == 4);
        FromShell($$$"""{"v":1,"type":"commitText","payload":{"showId":{{{third}}},"changeId":"s4","field":"siteAddress","value":"{{{Marker}}}.example/{{{Marker}}}"}}""");
        WaitFor(() => Count("textClose") == 3);

        FromShell($$$$"""{"v":1,"type":"changeSetting","payload":{"changeId":"s5","change":{"kind":"addWebsite","url":"https://{{{{Marker}}}}.example","title":7,"category":"video"}}}""");
        FromShell($$$$"""{"v":1,"type":"changeSetting","payload":{"changeId":"s6","change":{"kind":"addWebsite","url":"https://{{{{Marker}}}}.example","title":"{{{{Marker}}}}","category":"video"}}}""");
        WaitFor(() => Count("settingResult") == 1);
        var site = (string)Last("settingResult")["args"]!["appId"]!;
        FromShell($$$$"""{"v":1,"type":"changeSetting","payload":{"changeId":"s7","change":{"kind":"setWebsiteUrl","appId":"{{{{site}}}}","url":"{{{{Marker}}}}.example/new"}}}""");
        WaitFor(() => Count("settingResult") == 2);
        view.RefusesSettings = true;
        FromShell($$$$"""{"v":1,"type":"changeSetting","payload":{"changeId":"s8","change":{"kind":"setWebsiteUrl","appId":"{{{{site}}}}","url":"{{{{Marker}}}}.example/last"}}}""");
        WaitFor(() => Count("settingResult") == 3);
        Assert.Contains(Marker + ".example/last", File.ReadAllText(Path.Combine(_config, Preferences.FileName)), StringComparison.Ordinal);

        // Ticket 2.4: the move to another tab and the removal of the tile with the marker in its address and name. The send of settings still throws.
        FromShell($$$$"""{"v":1,"type":"changeSetting","payload":{"changeId":"s9","change":{"kind":"setTileCategory","appId":"{{{{site}}}}","category":"audio"}}}""");
        WaitFor(() => Count("settingResult") == 4);
        FromShell($$$$"""{"v":1,"type":"changeSetting","payload":{"changeId":"s10","change":{"kind":"removeTile","appId":"{{{{site}}}}"}}}""");
        WaitFor(() => Count("settingResult") == 5);
        Assert.True((bool)Last("settingResult")["ok"]!);

        var entries = log.Entries;
        Assert.Contains(entries, entry => entry.Msg == "shellSendFailed");
        Assert.Equal(3, entries.Count(entry => entry.Msg == "bridgeMessageRejected"));
        Assert.Contains(entries, entry => entry.Msg == "textCommitted");
        Assert.Contains(entries, entry => entry.Msg == "textResult");
        Assert.Contains(entries, entry => entry.Msg == "oskPanelShown");
        // Ignoring the case: the host of an address is in lower case in the name from it.
        Assert.All(entries, entry => Assert.DoesNotContain(Marker, entry.Line, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Marker + ".example/last", File.ReadAllText(Path.Combine(_config, Preferences.FileName)), StringComparison.Ordinal);
    }

    // Ticket 2.2: each text of a record with an address or a name is an address or a name, or one of the listed ids, and ToString() holds no address and no name.
    [Fact]
    public void No_record_of_a_website_tile_shows_its_address_or_name_as_text()
    {
        var site = new WebsiteApp("site-0a1b2c3d", AppCategory.Video, Marker, Marker);
        var program = new NativeApp("program-0a1b2c3d", AppCategory.Video, Marker, Marker, Marker) { Args = [Marker], Back = Marker };
        object[] records =
        [
            site,
            new AddWebsite(Marker, Marker, AppCategory.Video),
            new SetWebsiteUrl("site-0a1b2c3d", Marker),
            new OwnWebsitePreference("site-0a1b2c3d", AppCategory.Video, Marker, Marker),
            new WebsiteUrlPreference("site-0a1b2c3d", Marker),
            new TextResult(1, true, null, Marker, Marker, "netflix"),
            new SettingsTile("site-0a1b2c3d", AppCategory.Video, SettingsTileKind.Website, Marker, false, Marker, true, Marker, false),
            new CommitText(1, "s1", OskTextField.SiteAddress, Marker, "site-0a1b2c3d"),
            new ChangeSetting("s1", new AddWebsite(Marker, Marker, AppCategory.Video)),
            new ApplyPreferenceChange(1, new OwnWebsitePreference("site-0a1b2c3d", AppCategory.Video, Marker, Marker)),
            new SetAppRegistry(1) { Entries = [site] },
            // Ticket 2.6: the same for a program and its records.
            program,
            new OwnProgramPreference(program.Id, AppCategory.Video, Marker, Marker, [Marker], Marker) { Aumid = Marker },
            new ProgramPreference(program.Id, Marker, Marker, [Marker], Marker) { Aumid = Marker },
            new ApplyPreferenceChange(2, new OwnProgramPreference(program.Id, AppCategory.Video, Marker, Marker, [Marker], Marker) { Aumid = Marker }),
            new ProgramEntry("k", Marker, Marker, [Marker], Marker) { Aumid = Marker },
            new ProgramsRead(1) { Programs = [new ProgramEntry("k", Marker, Marker, [Marker], Marker) { Aumid = Marker }] },
            new SettingsTile(program.Id, AppCategory.Video, SettingsTileKind.Program, Marker, false, Marker, true, Marker, true),
            new SetAppRegistry(2) { Entries = [program] },
        ];
        string[] ids = ["AppId", "Id", "ChangeId", "KnownService", "Icon", "ProgramKey"];

        foreach (var record in records)
        {
            var texts = record.GetType().GetProperties().Where(property => property.PropertyType == typeof(string) && !ids.Contains(property.Name));
            Assert.All(texts, property => Assert.Equal(Marker, property.GetValue(record)));
            Assert.DoesNotContain(Marker, record.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        // Ticket 2.7: a program of the Store has no path, so it is not in the list above.
        var store = new StoreApp(program.Id, AppCategory.Video, Marker, Marker, Marker) { Back = Marker };
        Assert.DoesNotContain(Marker, store.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Marker, new SetAppRegistry(3) { Entries = [store] }.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
