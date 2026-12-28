using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Tests;

public class CoreMessageContractTests
{
    // ── Koperta: dokładny JSON i round-trip ───────────────────────────────────

    [Fact]
    public void Action_envelope_serializes_exactly_and_round_trips()
    {
        var action = new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 123456);

        var json = ContractJson.SerializeEnvelope(action);

        Assert.Equal(
            """{"v":1,"type":"action","payload":{"kind":"ok","phase":"long","source":"remote","tsMono":123456,"fromAppId":null}}""",
            json);
        Assert.Equal(action, ContractJson.DeserializeEnvelope<Action>(json));
    }

    [Fact]
    public void Set_input_routing_as_command_serializes_with_cmd_id_first_and_explicit_null()
    {
        Command command = new SetInputRouting(7, InputMode.Shell, null, PointerPolicy.Blocked, 3);

        var json = ContractJson.SerializeEnvelope(command);

        Assert.Equal(
            """{"v":1,"type":"setInputRouting","payload":{"cmdId":7,"mode":"shell","appType":null,"pointer":"blocked","epoch":3,"clipHwnd":null,"learnId":null}}""",
            json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<SetInputRouting>(back);
        Assert.Equal(command, back);
    }

    [Fact]
    public void Set_input_routing_with_app_type_round_trips()
    {
        var routing = new SetInputRouting(8, InputMode.App, AppType.Web, PointerPolicy.Allowed, 4);

        var json = ContractJson.SerializeEnvelope<Command>(routing);

        Assert.Equal(
            """{"v":1,"type":"setInputRouting","payload":{"cmdId":8,"mode":"app","appType":"web","pointer":"allowed","epoch":4,"clipHwnd":null,"learnId":null}}""",
            json);
        Assert.Equal(routing, ContractJson.DeserializeEnvelope<SetInputRouting>(json));
    }

    [Fact]
    public void Set_input_routing_with_clip_hwnd_round_trips()
    {
        var routing = new SetInputRouting(9, InputMode.Osk, null, PointerPolicy.Allowed, 5, ClipHwnd: 0x1234);

        var json = ContractJson.SerializeEnvelope<Command>(routing);

        Assert.Equal(
            """{"v":1,"type":"setInputRouting","payload":{"cmdId":9,"mode":"osk","appType":null,"pointer":"allowed","epoch":5,"clipHwnd":4660,"learnId":null}}""",
            json);
        Assert.Equal(routing, ContractJson.DeserializeEnvelope<SetInputRouting>(json));
    }

    [Fact]
    public void Set_input_routing_without_clip_hwnd_key_reads_as_null()
    {
        // Koperta w starym kształcie (sprzed 3.8) nie ma `clipHwnd`: brak klucza to brak clipu, nie błąd kontraktu.
        var routing = ContractJson.DeserializeEnvelope<SetInputRouting>(
            """{"v":1,"type":"setInputRouting","payload":{"cmdId":7,"mode":"shell","appType":null,"pointer":"blocked","epoch":3}}""");

        Assert.Null(routing.ClipHwnd);
        Assert.Equal(new SetInputRouting(7, InputMode.Shell, null, PointerPolicy.Blocked, 3), routing);
    }

    [Fact]
    public void Set_managed_windows_command_envelope_serializes_with_cmd_id_first_and_round_trips()
    {
        var managed = new SetManagedWindows(12, null, [new ManagedWindow(6699, 4321)], 7);

        var json = ContractJson.SerializeEnvelope<Command>(managed);

        Assert.Equal(
            """{"v":1,"type":"setManagedWindows","payload":{"cmdId":12,"oskHwnd":null,"apps":[{"hwnd":6699,"rootPid":4321}],"epoch":7}}""",
            json);
        var back = Assert.IsType<SetManagedWindows>(ContractJson.DeserializeEnvelope<Command>(json));
        Assert.Equal(managed.CmdId, back.CmdId);
        Assert.Equal(managed.Epoch, back.Epoch);
        Assert.Equal(managed.Apps, back.Apps);
    }

    [Fact]
    public void Show_osk_command_envelope_serializes_each_target_and_round_trips()
    {
        var web = new ShowOsk(21, OskTarget.Web("netflix"), 3);
        var foreground = new ShowOsk(22, OskTarget.Foreground(6699), 4);

        var webJson = ContractJson.SerializeEnvelope<Command>(web);
        var foregroundJson = ContractJson.SerializeEnvelope<Command>(foreground);

        Assert.Equal(
            """{"v":1,"type":"showOsk","payload":{"cmdId":21,"target":{"kind":"web","appId":"netflix","hwnd":null,"field":null,"length":null},"showId":3}}""",
            webJson);
        Assert.Equal(
            """{"v":1,"type":"showOsk","payload":{"cmdId":22,"target":{"kind":"foreground","appId":null,"hwnd":6699,"field":null,"length":null},"showId":4}}""",
            foregroundJson);
        Assert.Equal(web, ContractJson.DeserializeEnvelope<Command>(webJson));
        Assert.Equal(foreground, ContractJson.DeserializeEnvelope<Command>(foregroundJson));
    }

    [Fact]
    public void Hide_osk_and_send_osk_action_envelopes_round_trip()
    {
        var hide = new HideOsk(23, 3);
        var send = new SendOskAction(24, 3, new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 77));

        var hideJson = ContractJson.SerializeEnvelope<Command>(hide);
        var sendJson = ContractJson.SerializeEnvelope<Command>(send);

        Assert.Equal("""{"v":1,"type":"hideOsk","payload":{"cmdId":23,"showId":3}}""", hideJson);
        Assert.Equal(
            """{"v":1,"type":"sendOskAction","payload":{"cmdId":24,"showId":3,"action":{"kind":"ok","phase":"long","source":"remote","tsMono":77,"fromAppId":null}}}""",
            sendJson);
        Assert.Equal(hide, ContractJson.DeserializeEnvelope<Command>(hideJson));
        Assert.Equal(send, ContractJson.DeserializeEnvelope<Command>(sendJson));
    }

    [Fact]
    public void Set_osk_target_envelope_round_trips_and_the_none_target_has_no_app_and_no_window()
    {
        var set = new SetOskTarget(25, 3, OskTarget.Web("netflix"));
        var show = new ShowOsk(26, OskTarget.None, 4);

        var setJson = ContractJson.SerializeEnvelope<Command>(set);
        var showJson = ContractJson.SerializeEnvelope<Command>(show);

        Assert.Equal(
            """{"v":1,"type":"setOskTarget","payload":{"cmdId":25,"showId":3,"target":{"kind":"web","appId":"netflix","hwnd":null,"field":null,"length":null}}}""",
            setJson);
        Assert.Equal(
            """{"v":1,"type":"showOsk","payload":{"cmdId":26,"target":{"kind":"none","appId":null,"hwnd":null,"field":null,"length":null},"showId":4}}""",
            showJson);
        Assert.Equal(set, ContractJson.DeserializeEnvelope<Command>(setJson));
        Assert.Equal(show, ContractJson.DeserializeEnvelope<Command>(showJson));
    }

    [Theory]
    [InlineData(OskCloseKey.Back, "back")]
    [InlineData(OskCloseKey.Done, "done")]
    [InlineData(OskCloseKey.TargetLost, "targetLost")]
    public void Osk_close_requested_event_envelope_round_trips_with_key_in_camel_case(OskCloseKey key, string name)
    {
        var requested = new OskCloseRequested(5, key);

        var json = ContractJson.SerializeEnvelope<Event>(requested);

        Assert.Equal($$$"""{"v":1,"type":"oskCloseRequested","payload":{"showId":5,"key":"{{{name}}}"}}""", json);
        Assert.Equal(requested, ContractJson.DeserializeEnvelope<Event>(json));
    }

    /// <summary>AD-9: no text leaves the panel through the Orchestrator, so no keyboard record has a string property but the target's <c>appId</c>.</summary>
    [Fact]
    public void Osk_records_have_no_text_property_besides_the_target_app_id()
    {
        Type[] records = [typeof(ShowOsk), typeof(HideOsk), typeof(SetOskTarget), typeof(SendOskAction), typeof(FocusOskDone), typeof(OskCloseRequested), typeof(OskTarget)];

        var strings = records
            .SelectMany(type => type.GetProperties().Select(property => (type, property)))
            .Where(entry => entry.property.PropertyType == typeof(string))
            .Select(entry => $"{entry.type.Name}.{entry.property.Name}")
            .ToArray();

        Assert.Equal([$"{nameof(OskTarget)}.{nameof(OskTarget.AppId)}"], strings);
    }

    [Fact]
    public void Osk_schemas_have_title_required_and_named_enums()
    {
        var show = Schema("show-osk.schema.json");
        Assert.Equal("ShowOsk", show["title"]!.GetValue<string>());
        Assert.Equal(["cmdId", "target", "showId"], Strings(show["required"]));
        Assert.False(show["additionalProperties"]!.GetValue<bool>());
        var target = show["properties"]!["target"]!;
        Assert.Equal("OskTarget", target["title"]!.GetValue<string>());
        Assert.Equal(["kind", "appId", "hwnd"], Strings(target["required"]));
        AssertNamedEnum(target["properties"]!["kind"], "OskTargetKind", ["web", "foreground", "shell", "none"]);

        var hide = Schema("hide-osk.schema.json");
        Assert.Equal("HideOsk", hide["title"]!.GetValue<string>());
        Assert.Equal(["cmdId", "showId"], Strings(hide["required"]));

        var setTarget = Schema("set-osk-target.schema.json");
        Assert.Equal("SetOskTarget", setTarget["title"]!.GetValue<string>());
        Assert.Equal(["cmdId", "showId", "target"], Strings(setTarget["required"]));
        Assert.Equal("OskTarget", setTarget["properties"]!["target"]!["title"]!.GetValue<string>());

        var send = Schema("send-osk-action.schema.json");
        Assert.Equal("SendOskAction", send["title"]!.GetValue<string>());
        Assert.Equal(["cmdId", "showId", "action"], Strings(send["required"]));
        Assert.Equal("Action", send["properties"]!["action"]!["title"]!.GetValue<string>());

        var closed = Schema("osk-close-requested.schema.json");
        Assert.Equal("OskCloseRequested", closed["title"]!.GetValue<string>());
        Assert.Equal(["showId", "key"], Strings(closed["required"]));
        AssertNamedEnum(closed["properties"]!["key"], "OskCloseKey", ["back", "done", "targetLost"]);
    }

    [Fact]
    public void Send_key_as_command_serializes_with_cmd_id_first_and_round_trips()
    {
        Command command = new SendKey(11, 172);

        var json = ContractJson.SerializeEnvelope(command);

        Assert.Equal("""{"v":1,"type":"sendKey","payload":{"cmdId":11,"vk":172}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<SendKey>(back);
        Assert.Equal(command, back);
    }

    [Fact]
    public void Command_completed_envelope_serializes_exactly_and_round_trips()
    {
        Event completed = new CommandCompleted(7);

        var json = ContractJson.SerializeEnvelope(completed);

        Assert.Equal("""{"v":1,"type":"commandCompleted","payload":{"cmdId":7}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<CommandCompleted>(back);
        Assert.Equal(completed, back);
    }

    [Fact]
    public void Command_failed_read_as_event_is_equal_command_failed()
    {
        Event failed = new CommandFailed(9, ErrorCode.CdpUnavailable);

        var json = ContractJson.SerializeEnvelope(failed);

        Assert.Equal("""{"v":1,"type":"commandFailed","payload":{"cmdId":9,"errorCode":"cdpUnavailable"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<CommandFailed>(back);
        Assert.Equal(failed, back);
    }

    [Fact]
    public void Orchestrator_started_envelope_serializes_exactly_and_round_trips()
    {
        Event started = new OrchestratorStarted();

        var json = ContractJson.SerializeEnvelope(started);

        Assert.Equal("""{"v":1,"type":"orchestratorStarted","payload":{}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<OrchestratorStarted>(back);
    }

    [Fact]
    public void System_resumed_envelope_serializes_exactly_and_round_trips()
    {
        Event resumed = new SystemResumed("PBT_APMRESUMEAUTOMATIC");

        var json = ContractJson.SerializeEnvelope(resumed);

        Assert.Equal(
            """{"v":1,"type":"systemResumed","payload":{"source":"PBT_APMRESUMEAUTOMATIC"}}""",
            json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<SystemResumed>(back);
        Assert.Equal(resumed, back);
    }

    [Fact]
    public void Launch_app_intent_envelope_serializes_exactly_and_round_trips()
    {
        Intent launch = new LaunchApp("netflix");

        var json = ContractJson.SerializeEnvelope(launch);

        Assert.Equal("""{"v":1,"type":"launchApp","payload":{"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Intent>(json);
        Assert.IsType<LaunchApp>(back);
        Assert.Equal(launch, back);
    }

    [Fact]
    public void Close_app_intent_envelope_serializes_exactly_and_round_trips()
    {
        Intent close = new CloseApp("netflix");

        var json = ContractJson.SerializeEnvelope(close);

        Assert.Equal("""{"v":1,"type":"closeApp","payload":{"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Intent>(json);
        Assert.IsType<CloseApp>(back);
        Assert.Equal(close, back);
    }

    [Fact]
    public void Restart_app_intent_envelope_serializes_exactly_and_round_trips()
    {
        Intent restart = new RestartApp("netflix");

        var json = ContractJson.SerializeEnvelope(restart);

        Assert.Equal("""{"v":1,"type":"restartApp","payload":{"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Intent>(json);
        Assert.IsType<RestartApp>(back);
        Assert.Equal(restart, back);
    }

    [Fact]
    public void Start_app_command_envelope_serializes_with_cmd_id_first_and_round_trips()
    {
        Command start = new StartApp(2, "netflix");

        var json = ContractJson.SerializeEnvelope(start);

        Assert.Equal("""{"v":1,"type":"startApp","payload":{"cmdId":2,"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<StartApp>(back);
        Assert.Equal(start, back);
    }

    [Fact]
    public void Stop_app_command_envelope_serializes_with_cmd_id_first_and_round_trips()
    {
        Command stop = new StopApp(6, "netflix");

        var json = ContractJson.SerializeEnvelope(stop);

        Assert.Equal("""{"v":1,"type":"stopApp","payload":{"cmdId":6,"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<StopApp>(back);
        Assert.Equal(stop, back);
    }

    // Ticket 3.12: the close of the client of before, with no `quit`.
    [Fact]
    public void A_disconnect_of_a_stop_app_command_round_trips()
    {
        var back = ContractJson.DeserializeEnvelope<Command>(ContractJson.SerializeEnvelope<Command>(new StopApp(6, "moonlight-app", Disconnect: true)));

        Assert.True(Assert.IsType<StopApp>(back).Disconnect);
    }

    [Fact]
    public void Probe_existing_command_envelope_serializes_with_cmd_id_first_and_round_trips()
    {
        Command probe = new ProbeExisting(3, "netflix");

        var json = ContractJson.SerializeEnvelope(probe);

        Assert.Equal("""{"v":1,"type":"probeExisting","payload":{"cmdId":3,"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ProbeExisting>(back);
        Assert.Equal(probe, back);
    }

    [Fact]
    public void Renew_session_command_envelope_serializes_with_cmd_id_first_and_round_trips()
    {
        Command renew = new RenewSession(3, "netflix");

        var json = ContractJson.SerializeEnvelope(renew);

        Assert.Equal("""{"v":1,"type":"renewSession","payload":{"cmdId":3,"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<RenewSession>(back);
        Assert.Equal(renew, back);
    }

    [Fact]
    public void Process_exited_event_envelope_serializes_exactly_and_round_trips()
    {
        Event exited = new ProcessExited("netflix");

        var json = ContractJson.SerializeEnvelope(exited);

        // `exitCode` is optional in the contract (AD-10, AD-16) and carried as `null` when the host gives none, like `clipHwnd`.
        Assert.Equal("""{"v":1,"type":"processExited","payload":{"appId":"netflix","exitCode":null}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<ProcessExited>(back);
        Assert.Equal(exited, back);
    }

    [Fact]
    public void Process_exited_event_carries_the_exit_code_and_reads_an_envelope_without_it()
    {
        Event exited = new ProcessExited("moonlight-pc", 0);

        var json = ContractJson.SerializeEnvelope(exited);

        Assert.Equal("""{"v":1,"type":"processExited","payload":{"appId":"moonlight-pc","exitCode":0}}""", json);
        Assert.Equal(exited, ContractJson.DeserializeEnvelope<Event>(json));
        Assert.Equal(
            new ProcessExited("netflix"),
            ContractJson.DeserializeEnvelope<Event>("""{"v":1,"type":"processExited","payload":{"appId":"netflix"}}"""));
    }

    [Fact]
    public void Cdp_lost_event_envelope_serializes_exactly_and_round_trips()
    {
        Event lost = new CdpLost("netflix");

        var json = ContractJson.SerializeEnvelope(lost);

        Assert.Equal("""{"v":1,"type":"cdpLost","payload":{"appId":"netflix"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<CdpLost>(back);
        Assert.Equal(lost, back);
    }

    [Fact]
    public void Page_version_rejected_event_envelope_serializes_exactly_and_round_trips()
    {
        Event rejected = new PageVersionRejected("netflix", 2);

        var json = ContractJson.SerializeEnvelope(rejected);

        Assert.Equal("""{"v":1,"type":"pageVersionRejected","payload":{"appId":"netflix","version":2}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<PageVersionRejected>(back);
        Assert.Equal(rejected, back);
    }

    [Fact]
    public void Foreground_changed_event_envelope_serializes_exactly_and_round_trips()
    {
        Event changed = new ForegroundChanged(1234, 77);

        var json = ContractJson.SerializeEnvelope(changed);

        Assert.Equal("""{"v":1,"type":"foregroundChanged","payload":{"hwnd":1234,"pid":77}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<ForegroundChanged>(back);
        Assert.Equal(changed, back);
    }

    [Fact]
    public void Report_foreground_command_envelope_serializes_exactly_and_round_trips()
    {
        Command report = new ReportForeground(9);

        var json = ContractJson.SerializeEnvelope(report);

        Assert.Equal("""{"v":1,"type":"reportForeground","payload":{"cmdId":9}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ReportForeground>(back);
        Assert.Equal(report, back);
    }

    [Fact]
    public void App_window_attached_event_envelope_serializes_exactly_and_round_trips()
    {
        Event attached = new AppWindowAttached("netflix", 6699, 4321, Adopted: true);

        var json = ContractJson.SerializeEnvelope(attached);

        Assert.Equal(
            """{"v":1,"type":"appWindowAttached","payload":{"appId":"netflix","hwnd":6699,"rootPid":4321,"adopted":true,"elevated":null,"otherHwnds":null,"game":null}}""",
            json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<AppWindowAttached>(back);
        Assert.Equal(attached, back);
    }

    // Ticket 3.12: the adopted client of the session names its game.
    [Fact]
    public void The_game_of_an_adopted_window_fact_round_trips()
    {
        Event attached = new AppWindowAttached("moonlight-session", 5, 6, Adopted: true, Game: new AttachedGame("host-1", 2));

        var back = ContractJson.DeserializeEnvelope<Event>(ContractJson.SerializeEnvelope(attached));

        Assert.Equal(new AttachedGame("host-1", 2), Assert.IsType<AppWindowAttached>(back).Game);
    }

    // Ticket 3.12: the titles of the games go to the host in the process only, so the JSON of the command has none.
    [Fact]
    public void The_games_of_a_probe_are_not_in_its_json()
    {
        Command probe = new ProbeExisting(3, "moonlight-session") { Games = [new ProbeGame("host-1", 1, "uuid-1", "TEST-GAME-1")] };

        var json = ContractJson.SerializeEnvelope(probe);

        Assert.Equal("""{"v":1,"type":"probeExisting","payload":{"cmdId":3,"appId":"moonlight-session"}}""", json);
        Assert.DoesNotContain("TEST-", probe.ToString(), StringComparison.Ordinal);
    }

    // Ticket 2.8: a website tile with more windows gives their handles.
    [Fact]
    public void The_other_windows_of_a_window_fact_round_trip()
    {
        Event attached = new AppWindowAttached("site-0a1b2c3d", 5, 6, Adopted: false, OtherHwnds: [7, 8]);

        var back = Assert.IsType<AppWindowAttached>(ContractJson.DeserializeEnvelope<Event>(ContractJson.SerializeEnvelope(attached)));

        Assert.Equal([7, 8], back.OtherHwnds!);
    }

    [Theory]
    [InlineData(""" ,"elevated":true""", true)]
    [InlineData(""" ,"elevated":false""", false)]
    [InlineData(""" ,"elevated":null""", null)]
    [InlineData("", null)]
    public void Elevated_of_a_window_fact_is_optional(string field, bool? elevated)
    {
        var json = $$$$"""{"v":1,"type":"appWindowAttached","payload":{"appId":"plex","hwnd":1,"rootPid":2,"adopted":false{{{{field}}}}}}""";

        var back = ContractJson.DeserializeEnvelope<Event>(json);

        Assert.Equal(new AppWindowAttached("plex", 1, 2, Adopted: false, elevated), back);
    }

    [Fact]
    public void Activate_window_command_envelope_serializes_exactly_and_round_trips()
    {
        Command activate = new ActivateWindow(3, 6699);

        var json = ContractJson.SerializeEnvelope(activate);

        Assert.Equal("""{"v":1,"type":"activateWindow","payload":{"cmdId":3,"hwnd":6699}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ActivateWindow>(back);
        Assert.Equal(activate, back);
    }

    [Fact]
    public void Minimize_window_command_envelope_serializes_exactly_and_round_trips()
    {
        Command minimize = new MinimizeWindow(4, 6699);

        var json = ContractJson.SerializeEnvelope(minimize);

        Assert.Equal("""{"v":1,"type":"minimizeWindow","payload":{"cmdId":4,"hwnd":6699}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<MinimizeWindow>(back);
        Assert.Equal(minimize, back);
    }

    [Fact]
    public void Show_shell_command_envelope_serializes_exactly_and_round_trips()
    {
        Command show = new ShowShell(5);

        var json = ContractJson.SerializeEnvelope(show);

        Assert.Equal("""{"v":1,"type":"showShell","payload":{"cmdId":5}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ShowShell>(back);
        Assert.Equal(show, back);
    }

    [Fact]
    public void Mute_process_tree_command_envelope_serializes_exactly_and_round_trips()
    {
        Command mute = new MuteProcessTree(6, 4321);

        var json = ContractJson.SerializeEnvelope(mute);

        Assert.Equal("""{"v":1,"type":"muteProcessTree","payload":{"cmdId":6,"rootPid":4321}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<MuteProcessTree>(back);
        Assert.Equal(mute, back);
    }

    [Fact]
    public void Apply_update_command_envelope_serializes_exactly_and_round_trips()
    {
        Command apply = new ApplyUpdate(9, @"C:\i\1.0.1");

        var json = ContractJson.SerializeEnvelope(apply);

        Assert.Equal("""{"v":1,"type":"applyUpdate","payload":{"cmdId":9,"path":"C:\\i\\1.0.1"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ApplyUpdate>(back);
        Assert.Equal(apply, back);
    }

    [Fact]
    public void Apply_version_requested_event_envelope_serializes_exactly_and_round_trips()
    {
        Event requested = new ApplyVersionRequested(@"C:\i\1.0.1");

        var json = ContractJson.SerializeEnvelope(requested);

        Assert.Equal("""{"v":1,"type":"applyVersionRequested","payload":{"path":"C:\\i\\1.0.1"}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<ApplyVersionRequested>(back);
        Assert.Equal(requested, back);
    }

    [Fact]
    public void Check_for_update_and_download_update_command_envelopes_serialize_exactly_and_round_trip()
    {
        Command check = new CheckForUpdate(0);
        Command download = new DownloadUpdate(12, "0.0.1");

        var checkJson = ContractJson.SerializeEnvelope(check);
        var downloadJson = ContractJson.SerializeEnvelope(download);

        Assert.Equal("""{"v":1,"type":"checkForUpdate","payload":{"cmdId":0}}""", checkJson);
        Assert.Equal("""{"v":1,"type":"downloadUpdate","payload":{"cmdId":12,"version":"0.0.1"}}""", downloadJson);
        Assert.Equal(check, ContractJson.DeserializeEnvelope<Command>(checkJson));
        Assert.Equal(download, ContractJson.DeserializeEnvelope<Command>(downloadJson));
    }

    [Fact]
    public void Update_events_and_the_install_update_intent_serialize_exactly_and_round_trip()
    {
        Event available = new UpdateAvailable("0.0.1");
        Event staged = new UpdateStaged("0.0.1", @"C:\i\0.0.1");
        Intent install = new InstallUpdate();

        var availableJson = ContractJson.SerializeEnvelope(available);
        var stagedJson = ContractJson.SerializeEnvelope(staged);
        var installJson = ContractJson.SerializeEnvelope(install);

        Assert.Equal("""{"v":1,"type":"updateAvailable","payload":{"version":"0.0.1"}}""", availableJson);
        Assert.Equal("""{"v":1,"type":"updateStaged","payload":{"version":"0.0.1","path":"C:\\i\\0.0.1"}}""", stagedJson);
        Assert.Equal("""{"v":1,"type":"installUpdate","payload":{}}""", installJson);
        Assert.Equal(available, ContractJson.DeserializeEnvelope<Event>(availableJson));
        Assert.Equal(staged, ContractJson.DeserializeEnvelope<Event>(stagedJson));
        Assert.Equal(install, ContractJson.DeserializeEnvelope<Intent>(installJson));
    }

    [Fact]
    public void Command_failed_carries_the_update_download_codes()
    {
        Assert.Equal(
            """{"v":1,"type":"commandFailed","payload":{"cmdId":4,"errorCode":"updateChecksumMismatch"}}""",
            ContractJson.SerializeEnvelope(new CommandFailed(4, ErrorCode.UpdateChecksumMismatch)));
        Assert.Equal(
            """{"v":1,"type":"commandFailed","payload":{"cmdId":4,"errorCode":"updateDownloadFailed"}}""",
            ContractJson.SerializeEnvelope(new CommandFailed(4, ErrorCode.UpdateDownloadFailed)));
    }

    [Fact]
    public void Command_failed_carries_the_update_apply_rejected_code()
    {
        var json = ContractJson.SerializeEnvelope(new CommandFailed(9, ErrorCode.UpdateApplyRejected));

        Assert.Equal("""{"v":1,"type":"commandFailed","payload":{"cmdId":9,"errorCode":"updateApplyRejected"}}""", json);
    }

    [Fact]
    public void Clear_stale_audio_mutes_command_envelope_serializes_exactly_and_round_trips()
    {
        Command clear = new ClearStaleAudioMutes(9);

        var json = ContractJson.SerializeEnvelope(clear);

        Assert.Equal("""{"v":1,"type":"clearStaleAudioMutes","payload":{"cmdId":9}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ClearStaleAudioMutes>(back);
        Assert.Equal(clear, back);
    }

    [Fact]
    public void Forget_process_tree_command_envelope_serializes_exactly_and_round_trips()
    {
        Command forget = new ForgetProcessTree(8, 4321);

        var json = ContractJson.SerializeEnvelope(forget);

        Assert.Equal("""{"v":1,"type":"forgetProcessTree","payload":{"cmdId":8,"rootPid":4321}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ForgetProcessTree>(back);
        Assert.Equal(forget, back);
    }

    [Fact]
    public void Unmute_process_tree_command_envelope_serializes_exactly_and_round_trips()
    {
        Command unmute = new UnmuteProcessTree(7, 4321);

        var json = ContractJson.SerializeEnvelope(unmute);

        Assert.Equal("""{"v":1,"type":"unmuteProcessTree","payload":{"cmdId":7,"rootPid":4321}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<UnmuteProcessTree>(back);
        Assert.Equal(unmute, back);
    }

    [Fact]
    public void Audio_unavailable_command_failed_serializes_as_camel_case()
    {
        Event failed = new CommandFailed(8, ErrorCode.AudioUnavailable);

        var json = ContractJson.SerializeEnvelope(failed);

        Assert.Equal("""{"v":1,"type":"commandFailed","payload":{"cmdId":8,"errorCode":"audioUnavailable"}}""", json);
        Assert.Equal(failed, ContractJson.DeserializeEnvelope<Event>(json));
    }

    [Fact]
    public void Client_not_found_command_failed_serializes_as_camel_case()
    {
        Event failed = new CommandFailed(9, ErrorCode.ClientNotFound);

        var json = ContractJson.SerializeEnvelope(failed);

        Assert.Equal("""{"v":1,"type":"commandFailed","payload":{"cmdId":9,"errorCode":"clientNotFound"}}""", json);
        Assert.Equal(failed, ContractJson.DeserializeEnvelope<Event>(json));
    }

    [Fact]
    public void Schedule_timer_command_envelope_serializes_with_cmd_id_first_and_round_trips()
    {
        var due = new DateTimeOffset(2026, 10, 22, 12, 0, 30, TimeSpan.Zero);
        Command schedule = new ScheduleTimer(3, 42, "netflix", due);

        var json = ContractJson.SerializeEnvelope(schedule);

        Assert.Equal(
            """{"v":1,"type":"scheduleTimer","payload":{"cmdId":3,"timerId":42,"owner":"netflix","due":"2026-10-22T12:00:30\u002B00:00"}}""",
            json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<ScheduleTimer>(back);
        Assert.Equal(schedule, back);
    }

    [Fact]
    public void Cancel_timer_command_envelope_serializes_with_cmd_id_first_and_round_trips()
    {
        Command cancel = new CancelTimer(4, 42);

        var json = ContractJson.SerializeEnvelope(cancel);

        Assert.Equal("""{"v":1,"type":"cancelTimer","payload":{"cmdId":4,"timerId":42}}""", json);
        var back = ContractJson.DeserializeEnvelope<Command>(json);
        Assert.IsType<CancelTimer>(back);
        Assert.Equal(cancel, back);
    }

    [Fact]
    public void Timer_elapsed_event_envelope_serializes_exactly_and_round_trips()
    {
        Event elapsed = new TimerElapsed(42);

        var json = ContractJson.SerializeEnvelope(elapsed);

        Assert.Equal("""{"v":1,"type":"timerElapsed","payload":{"timerId":42}}""", json);
        var back = ContractJson.DeserializeEnvelope<Event>(json);
        Assert.IsType<TimerElapsed>(back);
        Assert.Equal(elapsed, back);
    }

    [Fact]
    public void Orchestrator_messages_share_the_orchestrator_queue_base()
    {
        Assert.IsAssignableFrom<IOrchestratorMessage>(new OrchestratorStarted());
        Assert.IsAssignableFrom<IOrchestratorMessage>(new CommandCompleted(1));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new LaunchApp("netflix"));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new CloseApp("netflix"));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new RestartApp("netflix"));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new AppWindowAttached("netflix", 1, 2, Adopted: false));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new ProcessExited("netflix"));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new CdpLost("netflix"));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new TimerElapsed(1));
        Assert.IsAssignableFrom<IOrchestratorMessage>(new ForegroundChanged(1, 2));
    }

    [Fact]
    public void Serializing_unregistered_type_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            ContractJson.SerializeEnvelope<object>(new ShellSnapshot(1, ShellScreen.Placeholder, [], [], null, false, UpdateSnapshot.None, "", false, null)));
    }

    // ── Macierz I/O: odrzucane koperty ────────────────────────────────────────

    [Fact]
    public void Unknown_type_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Event>("""{"v":1,"type":"nope","payload":{}}"""));
    }

    [Fact]
    public void Type_outside_requested_base_is_rejected()
    {
        var json = ContractJson.SerializeEnvelope<Command>(new SetInputRouting(7, InputMode.Shell, null, PointerPolicy.Blocked, 3));

        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Event>(json));
    }

    [Fact]
    public void Other_major_version_is_rejected()
    {
        Assert.Throws<JsonException>(() =>
            ContractJson.DeserializeEnvelope<Event>("""{"v":2,"type":"commandCompleted","payload":{"cmdId":7}}"""));
    }

    [Fact]
    public void Integer_enum_in_payload_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Action>(
            """{"v":1,"type":"action","payload":{"kind":"ok","phase":0,"source":"remote","tsMono":1}}"""));
    }

    [Fact]
    public void Missing_payload_field_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Command>(
            """{"v":1,"type":"setInputRouting","payload":{"cmdId":7,"mode":"shell","appType":null,"pointer":"blocked"}}"""));
    }

    [Fact]
    public void Null_payload_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Event>("""{"v":1,"type":"commandCompleted","payload":null}"""));
    }

    [Fact]
    public void Missing_payload_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Event>("""{"v":1,"type":"commandCompleted"}"""));
    }

    [Fact]
    public void Additional_id_in_envelope_is_accepted()
    {
        var action = ContractJson.DeserializeEnvelope<Action>(
            """{"v":1,"type":"action","id":"x","payload":{"kind":"ok","phase":"press","source":"keyboard","tsMono":42}}""");

        Assert.Equal(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Keyboard, 42), action);
    }

    [Theory]
    [InlineData("""{"v":1,"type":"action","payload":{"kind":"up, down","phase":"press","source":"keyboard","tsMono":1}}""")]
    [InlineData("""{"v":1,"type":"action","payload":{"kind":"UP","phase":"press","source":"keyboard","tsMono":1}}""")]
    [InlineData("""{"v":1,"type":"action","payload":{"Kind":"ok","phase":"press","source":"keyboard","tsMono":1}}""")]
    [InlineData("""{"V":1,"type":"action","payload":{"kind":"ok","phase":"press","source":"keyboard","tsMono":1}}""")]
    [InlineData("""{"v":1,"Type":"action","payload":{"kind":"ok","phase":"press","source":"keyboard","tsMono":1}}""")]
    public void Strict_envelope_row_from_matrix_is_rejected(string json)
    {
        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Action>(json));
    }

    [Fact]
    public void Duplicate_envelope_key_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<Envelope<JsonElement?>>(
            """{"v":1,"type":"snapshot","type":"ready","payload":null}"""));
    }

    [Fact]
    public void Duplicate_payload_key_is_rejected()
    {
        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Action>(
            """{"v":1,"type":"action","payload":{"kind":"up","kind":"down","phase":"press","source":"keyboard","tsMono":1}}"""));
    }

    [Fact]
    public void Aliased_enum_names_are_read_deterministically()
    {
        Assert.Equal(AliasedEnum.First, ContractJson.Deserialize<AliasedEnum>("\"first\""));
        Assert.Equal(AliasedEnum.First, ContractJson.Deserialize<AliasedEnum>("\"second\""));
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<AliasedEnum>("\"third\""));
    }

    [Fact]
    public void Additional_payload_field_is_accepted()
    {
        var action = ContractJson.DeserializeEnvelope<Action>(
            """{"v":1,"type":"action","payload":{"kind":"ok","phase":"press","source":"keyboard","tsMono":42,"extra":true}}""");

        Assert.Equal(new Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Keyboard, 42), action);
    }

    // ── Rejestr ───────────────────────────────────────────────────────────────

    [Fact]
    public void Registry_names_are_unique_camel_case_and_do_not_collide_with_bridge_types()
    {
        var names = MessageTypes.All.Select(MessageTypes.NameOf).ToArray();

        Assert.Equal(["action", "launchApp", "closeApp", "restartApp", "installUpdate", "configRecovery", "changeSetting", "openTextField", "commitText", "cancelText", "textTyped", "requestPrograms", "viewChanged", "startLearning", "decideLearning", "setInputMap", "rawButtonObserved", "refreshHosts", "openMoonlight", "openLink", "launchGame", "endGame", "disconnectGame", "findMoonlightProgram", "inspectMoonlightProgram", "useMoonlightProgram", "moonlightProgramRead", "moonlightProgramInspected", "readPrograms", "programsRead", "setInputRouting", "setManagedWindows", "sendKey", "setAppRegistry", "startApp", "stopApp", "quitGame", "probeExisting", "renewSession", "sendPageAction", "sendPageBack", "navigateBack", "sendPagePause", "sendPagePrepareClose", "sendPageOsk", "showOsk", "hideOsk", "setOskTarget", "sendOskAction", "focusOskDone", "setLanguage", "readAutostart", "setAutostart", "checkAvailability", "readMoonlightStore", "askMoonlightComputers", "readMoonlightGames", "activateWindow", "minimizeWindow", "showShell", "reportForeground", "muteProcessTree", "unmuteProcessTree", "forgetProcessTree", "clearStaleAudioMutes", "applyUpdate", "checkForUpdate", "downloadUpdate", "applyPreferenceChange", "repairConfig", "requestRestart", "scheduleTimer", "cancelTimer", "commandCompleted", "commandFailed", "orchestratorStarted", "systemResumed", "applyVersionRequested", "updateAvailable", "updateStaged", "readinessReported", "preferencesChanged", "autostartRead", "clockFormatChanged", "availabilityRead", "moonlightStoreRead", "moonlightComputerRead", "moonlightGamesRead", "displayStateChanged", "appWindowAttached", "processExited", "streamWindowLost", "gameQuitEnded", "quitWindowShown", "cdpLost", "pageVersionRejected", "pageBackAnswered", "pagePauseAnswered", "pagePauseDropped", "pageCloseReady", "pagePrepareCloseDropped", "pageSessionReady", "pageHelloAccepted", "pagePlaybackReported", "pageTextFocusReported", "pageScreenReported", "pageMediaReported", "browserVersionConfirmed", "pageActionAnswered", "timerElapsed", "foregroundChanged", "oskCloseRequested"], names);
        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(Envelope.SnapshotType, names);
        Assert.DoesNotContain(Envelope.ReadyType, names);
    }

    [Fact]
    public void Inbound_envelope_has_all_fields_with_enum_payload_in_camel_case()
    {
        Assert.Equal(
            """{"v":1,"type":"action","id":"t-1","payload":{"key":"ok","repeat":false}}""",
            PageProtocol.InboundEnvelope(PageProtocol.ActionType, "t-1", new PageAction(PageActionKey.Ok, Repeat: false)));
    }

    [Theory]
    [InlineData("", "t-1")]
    [InlineData("action", "")]
    public void Inbound_envelope_refuses_empty_type_or_id(string type, string id)
    {
        Assert.Throws<ArgumentException>(() => PageProtocol.InboundEnvelope(type, id, new PageAction(PageActionKey.Up, Repeat: false)));
    }

    [Fact]
    public void Send_page_action_command_envelope_round_trips_with_key_in_camel_case()
    {
        var command = new SendPageAction(9, "netflix", PageActionKey.Left, Repeat: false, AdoptionPending: false);
        var pending = new SendPageAction(10, "netflix", PageActionKey.Left, Repeat: true, AdoptionPending: true);

        var json = ContractJson.SerializeEnvelope<Command>(command);
        var pendingJson = ContractJson.SerializeEnvelope<Command>(pending);

        Assert.Equal("""{"v":1,"type":"sendPageAction","payload":{"cmdId":9,"appId":"netflix","key":"left","repeat":false,"adoptionPending":false}}""", json);
        Assert.Equal("""{"v":1,"type":"sendPageAction","payload":{"cmdId":10,"appId":"netflix","key":"left","repeat":true,"adoptionPending":true}}""", pendingJson);
        Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(json));
        Assert.Equal(pending, ContractJson.DeserializeEnvelope<Command>(pendingJson));
    }

    /// <summary>Ticket 12.12 (F2.19): <c>adoptionPending</c> is required, so a sender cannot fall back to the warning by leaving it out.</summary>
    [Fact]
    public void Send_page_action_without_adoption_pending_is_rejected()
    {
        var json = """{"v":1,"type":"sendPageAction","payload":{"cmdId":9,"appId":"netflix","key":"left","repeat":false}}""";

        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Command>(json));
    }

    /// <summary>Ticket 13.6 (AD-7, "phase repeat"): <c>repeat</c> is required in <c>action</c> and in <c>sendPageAction</c>, so a sender cannot leave the phase out.</summary>
    [Fact]
    public void Send_page_action_without_repeat_is_rejected()
    {
        var json = """{"v":1,"type":"sendPageAction","payload":{"cmdId":9,"appId":"netflix","key":"left","adoptionPending":false}}""";

        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Command>(json));
    }

    [Fact]
    public void Page_action_payload_without_repeat_is_rejected_and_carries_the_phase_in_both_values()
    {
        Assert.Throws<JsonException>(() => ContractJson.Deserialize<PageAction>("""{"key":"left"}"""));
        Assert.Equal(
            """{"v":1,"type":"action","id":"t-2","payload":{"key":"right","repeat":true}}""",
            PageProtocol.InboundEnvelope(PageProtocol.ActionType, "t-2", new PageAction(PageActionKey.Right, Repeat: true)));
    }

    [Fact]
    public void Inbound_back_envelope_has_a_null_payload_and_every_field()
    {
        Assert.Equal(
            """{"v":1,"type":"back","id":"t-b1","payload":null}""",
            PageProtocol.InboundEnvelope<object?>(PageProtocol.BackType, "t-b1", null));
    }

    [Fact]
    public void Send_page_back_command_envelope_round_trips()
    {
        var command = new SendPageBack(9, "netflix", AdoptionPending: false);
        var pending = new SendPageBack(10, "netflix", AdoptionPending: true);

        var json = ContractJson.SerializeEnvelope<Command>(command);
        var pendingJson = ContractJson.SerializeEnvelope<Command>(pending);

        Assert.Equal("""{"v":1,"type":"sendPageBack","payload":{"cmdId":9,"appId":"netflix","adoptionPending":false}}""", json);
        Assert.Equal("""{"v":1,"type":"sendPageBack","payload":{"cmdId":10,"appId":"netflix","adoptionPending":true}}""", pendingJson);
        Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(json));
        Assert.Equal(pending, ContractJson.DeserializeEnvelope<Command>(pendingJson));
    }

    /// <summary>DW-189 (F2.19): <c>adoptionPending</c> of <c>back</c> and <c>pause</c> is required, like that of <c>action</c>.</summary>
    [Theory]
    [InlineData("sendPageBack")]
    [InlineData("sendPagePause")]
    public void Send_page_back_or_pause_without_adoption_pending_is_rejected(string type)
    {
        var json = $$$"""{"v":1,"type":"{{{type}}}","payload":{"cmdId":9,"appId":"netflix"}}""";

        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Command>(json));
    }

    /// <summary>
    /// F2.19 (tickets 12.12, DW-189): the bool fields of the page commands have no default in C#, so every sender sets them and the
    /// contract requires them; a default put back would let a new sender fall back to <c>warn</c> silently.
    /// </summary>
    [Theory]
    [InlineData(typeof(SendPageAction), "Repeat")]
    [InlineData(typeof(SendPageAction), "AdoptionPending")]
    [InlineData(typeof(SendPageBack), "AdoptionPending")]
    [InlineData(typeof(SendPagePause), "AdoptionPending")]
    [InlineData(typeof(SendPagePrepareClose), "AppFailed")]
    [InlineData(typeof(SendPagePrepareClose), "AdoptionPending")]
    [InlineData(typeof(SendPageOsk), "Active")]
    [InlineData(typeof(SendPageOsk), "AdoptionPending")]
    public void Page_command_flags_have_no_default_value(Type command, string name)
    {
        var parameter = Assert.Single(command.GetConstructors().Single().GetParameters(), p => p.Name == name);

        Assert.Equal(typeof(bool), parameter.ParameterType);
        Assert.False(parameter.HasDefaultValue);
    }

    /// <summary>
    /// Ticket 8.4 (DW-112, AD-16): every <c>SendPage*</c> record of the registry carries the required <c>adoptionPending</c> flag, with no default in C#,
    /// so a new sender cannot fall back to a level silently; a new <c>SendPage*</c> record that forgets it fails here.
    /// </summary>
    [Fact]
    public void Every_send_page_record_has_a_required_adoption_pending_flag_without_a_default()
    {
        var records = MessageTypes.All.Where(type => type.Name.StartsWith("SendPage", StringComparison.Ordinal)).ToArray();

        Assert.Equal(
            ["SendPageAction", "SendPageBack", "SendPageOsk", "SendPagePause", "SendPagePrepareClose"],
            records.Select(type => type.Name).Order(StringComparer.Ordinal));
        foreach (var record in records)
        {
            var parameter = Assert.Single(record.GetConstructors().Single().GetParameters(), p => p.Name == "AdoptionPending");
            Assert.Equal(typeof(bool), parameter.ParameterType);
            Assert.False(parameter.HasDefaultValue, record.Name);
            Assert.NotNull(record.GetProperty("AdoptionPending")!.GetCustomAttribute<System.Text.Json.Serialization.JsonRequiredAttribute>());
            Assert.Contains("adoptionPending", Strings(Schema(ContractJson.SchemaFileName(record))["required"]));

            // The contract rejects the envelope without the flag.
            var withoutFlag = $$$"""{"v":1,"type":"{{{MessageTypes.NameOf(record)}}}","payload":{"cmdId":1,"appId":"netflix","active":true,"key":"ok","appFailed":false}}""";
            Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Command>(withoutFlag));
        }
    }

    [Fact]
    public void Send_page_osk_command_envelope_round_trips()
    {
        var shown = new SendPageOsk(9, "netflix", Active: true, AdoptionPending: false);
        var hidden = new SendPageOsk(10, "netflix", Active: false, AdoptionPending: true);

        var shownJson = ContractJson.SerializeEnvelope<Command>(shown);
        var hiddenJson = ContractJson.SerializeEnvelope<Command>(hidden);

        Assert.Equal("""{"v":1,"type":"sendPageOsk","payload":{"cmdId":9,"appId":"netflix","active":true,"adoptionPending":false}}""", shownJson);
        Assert.Equal("""{"v":1,"type":"sendPageOsk","payload":{"cmdId":10,"appId":"netflix","active":false,"adoptionPending":true}}""", hiddenJson);
        Assert.Equal(shown, ContractJson.DeserializeEnvelope<Command>(shownJson));
        Assert.Equal(hidden, ContractJson.DeserializeEnvelope<Command>(hiddenJson));
    }

    [Fact]
    public void Page_back_answered_event_envelope_round_trips()
    {
        var answered = new PageBackAnswered("netflix", 9, false);

        var json = ContractJson.SerializeEnvelope<Event>(answered);

        Assert.Equal("""{"v":1,"type":"pageBackAnswered","payload":{"appId":"netflix","cmdId":9,"handled":false}}""", json);
        Assert.Equal(answered, ContractJson.DeserializeEnvelope<Event>(json));
    }

    [Fact]
    public void Send_page_pause_command_envelope_round_trips()
    {
        var command = new SendPagePause(9, "netflix", AdoptionPending: false);
        var pending = new SendPagePause(10, "netflix", AdoptionPending: true);

        var json = ContractJson.SerializeEnvelope<Command>(command);
        var pendingJson = ContractJson.SerializeEnvelope<Command>(pending);

        Assert.Equal("""{"v":1,"type":"sendPagePause","payload":{"cmdId":9,"appId":"netflix","adoptionPending":false}}""", json);
        Assert.Equal("""{"v":1,"type":"sendPagePause","payload":{"cmdId":10,"appId":"netflix","adoptionPending":true}}""", pendingJson);
        Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(json));
        Assert.Equal(pending, ContractJson.DeserializeEnvelope<Command>(pendingJson));
    }

    [Fact]
    public void Page_pause_events_round_trip_with_every_field_present()
    {
        var answered = new PagePauseAnswered("netflix", 9, true, null);
        var dropped = new PagePauseDropped("netflix", 9, "noChannel");
        var ready = new PageSessionReady("netflix");

        var answeredJson = ContractJson.SerializeEnvelope<Event>(answered);

        Assert.Equal("""{"v":1,"type":"pagePauseAnswered","payload":{"appId":"netflix","cmdId":9,"paused":true,"position":null}}""", answeredJson);
        Assert.Equal(answered, ContractJson.DeserializeEnvelope<Event>(answeredJson));
        Assert.Equal(dropped, ContractJson.DeserializeEnvelope<Event>(ContractJson.SerializeEnvelope<Event>(dropped)));
        Assert.Equal(ready, ContractJson.DeserializeEnvelope<Event>(ContractJson.SerializeEnvelope<Event>(ready)));
    }

    [Fact]
    public void Page_hello_accepted_event_round_trips_with_the_hello_data()
    {
        var accepted = new PageHelloAccepted("netflix", new PageHello("netflix", "0.0.0", false));

        var json = ContractJson.SerializeEnvelope<Event>(accepted);

        Assert.Equal("""{"v":1,"type":"pageHelloAccepted","payload":{"appId":"netflix","hello":{"service":"netflix","driverVersion":"0.0.0","webdriver":false}}}""", json);
        Assert.Equal(accepted, ContractJson.DeserializeEnvelope<Event>(json));
    }

    [Fact]
    public void Send_page_prepare_close_command_envelope_round_trips()
    {
        var command = new SendPagePrepareClose(9, "netflix", AppFailed: false, AdoptionPending: false);
        var fromFailed = new SendPagePrepareClose(10, "netflix", AppFailed: true, AdoptionPending: false);
        var pending = new SendPagePrepareClose(11, "netflix", AppFailed: false, AdoptionPending: true);

        var json = ContractJson.SerializeEnvelope<Command>(command);
        var failedJson = ContractJson.SerializeEnvelope<Command>(fromFailed);
        var pendingJson = ContractJson.SerializeEnvelope<Command>(pending);

        Assert.Equal("""{"v":1,"type":"sendPagePrepareClose","payload":{"cmdId":9,"appId":"netflix","appFailed":false,"adoptionPending":false}}""", json);
        Assert.Equal("""{"v":1,"type":"sendPagePrepareClose","payload":{"cmdId":10,"appId":"netflix","appFailed":true,"adoptionPending":false}}""", failedJson);
        Assert.Equal("""{"v":1,"type":"sendPagePrepareClose","payload":{"cmdId":11,"appId":"netflix","appFailed":false,"adoptionPending":true}}""", pendingJson);
        Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(json));
        Assert.Equal(fromFailed, ContractJson.DeserializeEnvelope<Command>(failedJson));
        Assert.Equal(pending, ContractJson.DeserializeEnvelope<Command>(pendingJson));
    }

    [Theory]
    [InlineData("""{"cmdId":9,"appId":"netflix","adoptionPending":false}""")]
    [InlineData("""{"cmdId":9,"appId":"netflix","appFailed":false}""")]
    [InlineData("""{"cmdId":9,"appId":"netflix"}""")]
    public void Send_page_prepare_close_without_app_failed_or_adoption_pending_is_rejected(string payload)
    {
        var json = $$"""{"v":1,"type":"sendPagePrepareClose","payload":{{payload}}}""";

        Assert.Throws<JsonException>(() => ContractJson.DeserializeEnvelope<Command>(json));
    }

    [Fact]
    public void Page_close_events_round_trip_with_every_field_present()
    {
        var ready = new PageCloseReady("netflix", 9);
        var dropped = new PagePrepareCloseDropped("netflix", 9, "noSession");

        var readyJson = ContractJson.SerializeEnvelope<Event>(ready);

        Assert.Equal("""{"v":1,"type":"pageCloseReady","payload":{"appId":"netflix","cmdId":9}}""", readyJson);
        Assert.Equal(ready, ContractJson.DeserializeEnvelope<Event>(readyJson));
        Assert.Equal(dropped, ContractJson.DeserializeEnvelope<Event>(ContractJson.SerializeEnvelope<Event>(dropped)));
    }

    [Fact]
    public void Page_pause_result_schema_requires_both_fields_and_position_may_be_null()
    {
        var schema = Schema("page-pause-result.schema.json");

        Assert.Equal("boolean", schema["properties"]!["paused"]!["type"]!.GetValue<string>());
        Assert.Contains("null", schema["properties"]!["position"]!["type"]!.AsArray().Select(type => type!.GetValue<string>()));
        Assert.Equal(["paused", "position"], schema["required"]!.AsArray().Select(name => name!.GetValue<string>()));
    }

    [Fact]
    public void Page_back_result_schema_has_a_boolean_handled()
    {
        var schema = Schema("page-back-result.schema.json");

        Assert.Equal("boolean", schema["properties"]!["handled"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void Page_playback_reported_event_envelope_round_trips_with_every_field_present()
    {
        var reported = new PagePlaybackReported("netflix", new PagePlayback(PagePlaybackState.Playing, 1.5, 0, null, PagePlaybackKind.Film, "1", null, null, null, null));

        var json = ContractJson.SerializeEnvelope<Event>(reported);

        Assert.Equal("""{"v":1,"type":"pagePlaybackReported","payload":{"appId":"netflix","playback":{"state":"playing","position":1.5,"duration":0,"title":null,"kind":"film","videoId":"1","seriesId":null,"season":null,"episode":null,"lastInSeason":null}}}""", json);
        Assert.Equal(reported, ContractJson.DeserializeEnvelope<Event>(json));
    }

    [Fact]
    public void Page_text_focus_reported_event_envelope_round_trips_with_only_the_fact()
    {
        var reported = new PageTextFocusReported("netflix", true);

        var json = ContractJson.SerializeEnvelope<Event>(reported);

        Assert.Equal("""{"v":1,"type":"pageTextFocusReported","payload":{"appId":"netflix","active":true}}""", json);
        Assert.Equal(reported, ContractJson.DeserializeEnvelope<Event>(json));
    }

    [Fact]
    public void Page_screen_and_media_reported_event_envelopes_round_trip_with_every_field_present()
    {
        var screen = new PageScreenReported("netflix", new PageScreen(PageScreenName.Watch, false));
        var media = new PageMediaReported("netflix", new PageMedia(1080, null, 1920));

        var screenJson = ContractJson.SerializeEnvelope<Event>(screen);
        var mediaJson = ContractJson.SerializeEnvelope<Event>(media);

        Assert.Equal("""{"v":1,"type":"pageScreenReported","payload":{"appId":"netflix","screen":{"name":"watch","root":false}}}""", screenJson);
        Assert.Equal("""{"v":1,"type":"pageMediaReported","payload":{"appId":"netflix","media":{"height":1080,"keySystem":null,"width":1920}}}""", mediaJson);
        Assert.Equal(screen, ContractJson.DeserializeEnvelope<Event>(screenJson));
        Assert.Equal(media, ContractJson.DeserializeEnvelope<Event>(mediaJson));
    }

    [Fact]
    public void Browser_version_confirmed_and_page_action_answered_event_envelopes_round_trip()
    {
        var version = new BrowserVersionConfirmed("netflix", "156.0.4314.42", null, Mismatch: false);
        var answered = new PageActionAnswered("netflix", 21, PageActionTarget.Card);

        var versionJson = ContractJson.SerializeEnvelope<Event>(version);
        var answeredJson = ContractJson.SerializeEnvelope<Event>(answered);

        Assert.Equal("""{"v":1,"type":"browserVersionConfirmed","payload":{"appId":"netflix","expected":"156.0.4314.42","actual":null,"mismatch":false}}""", versionJson);
        Assert.Equal("""{"v":1,"type":"pageActionAnswered","payload":{"appId":"netflix","cmdId":21,"target":"card"}}""", answeredJson);
        Assert.Equal(version, ContractJson.DeserializeEnvelope<Event>(versionJson));
        Assert.Equal(answered, ContractJson.DeserializeEnvelope<Event>(answeredJson));
    }

    [Fact]
    public void Page_media_without_width_reads_as_null_and_a_wrong_width_type_is_rejected()
    {
        var old = ContractJson.Deserialize<PageMedia>("""{"height":800,"keySystem":null}""");

        Assert.Equal(new PageMedia(800, null), old);
        Assert.Null(old!.Width);
        Assert.Equal(1920, ContractJson.Deserialize<PageMedia>("""{"height":800,"width":1920,"keySystem":null}""")!.Width);
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => ContractJson.Deserialize<PageMedia>("""{"height":800,"width":"1920","keySystem":null}"""));
    }

    [Fact]
    public void Page_media_schema_has_an_integer_height_a_nullable_key_system_and_an_optional_width()
    {
        var properties = Schema("page-media.schema.json")["properties"]!.AsObject();

        Assert.Equal(["height", "keySystem", "width"], properties.Select(property => property.Key));
        Assert.Equal(["height", "keySystem"], Strings(Schema("page-media.schema.json")["required"]));
        Assert.Equal("integer", properties["height"]!["type"]!.GetValue<string>());
        Assert.Equal(["string", "null"], Strings(properties["keySystem"]!["type"]));
        Assert.Equal(["integer", "null"], Strings(properties["width"]!["type"]));
    }

    [Theory]
    [InlineData("page-text-focus.schema.json")]
    [InlineData("page-osk.schema.json")]
    public void Page_text_focus_and_osk_schemas_carry_only_a_boolean(string file)
    {
        var properties = Schema(file)["properties"]!.AsObject();

        Assert.Equal(["active"], properties.Select(property => property.Key));
        Assert.Equal("boolean", properties["active"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void Page_osk_payload_is_serialized_like_the_host_will_send_it()
    {
        Assert.Equal("""{"v":1,"type":"osk","id":"m-1","payload":{"active":true}}""", PageProtocol.InboundEnvelope(PageProtocol.OskType, "m-1", new PageOsk(true)));
    }

    [Fact]
    public void Page_playback_schema_names_its_enums_and_allows_null_only_in_the_optional_fields()
    {
        var properties = Schema("page-playback.schema.json")["properties"]!;

        Assert.Equal("PagePlaybackState", properties["state"]!["title"]!.GetValue<string>());
        Assert.Equal(["playing", "paused", "ended", "error"], Strings(properties["state"]!["enum"]));
        Assert.Equal("PagePlaybackKind", properties["kind"]!["title"]!.GetValue<string>());
        Assert.Equal(["film", "episode"], Strings(properties["kind"]!["enum"]));
        Assert.Equal("number", properties["position"]!["type"]!.GetValue<string>());
        Assert.Equal("number", properties["duration"]!["type"]!.GetValue<string>());
        Assert.Equal("string", properties["videoId"]!["type"]!.GetValue<string>());
        Assert.Equal(["string", "null"], Strings(properties["title"]!["type"]));
        Assert.Equal(["string", "null"], Strings(properties["seriesId"]!["type"]));
        Assert.Equal(["integer", "null"], Strings(properties["season"]!["type"]));
        Assert.Equal(["integer", "null"], Strings(properties["episode"]!["type"]));
        Assert.Equal(["boolean", "null"], Strings(properties["lastInSeason"]!["type"]));
    }

    // String, a nie enum: klawisz spoza listy przechodzi Parse i dostaje własne odrzucenie w hoście.
    [Fact]
    public void Page_trusted_key_schema_has_a_string_key_without_an_enum()
    {
        var key = Schema("page-trusted-key.schema.json")["properties"]!["key"]!;

        Assert.Equal("string", key["type"]!.GetValue<string>());
        Assert.Null(key["enum"]);
    }

    [Fact]
    public void Page_action_schema_names_the_key_enum()
    {
        var key = Schema("page-action.schema.json")["properties"]!["key"]!;

        Assert.Equal("PageActionKey", key["title"]!.GetValue<string>());
        Assert.Equal(["up", "down", "left", "right", "ok"], Strings(key["enum"]));
    }

    [Fact]
    public void Registry_holds_only_concrete_records()
    {
        Assert.All(MessageTypes.All, t => Assert.True(t.IsSealed && !t.IsAbstract, t.Name));
    }

    // ── Settings messages (ticket 1.5, AD-26) ──────────────────────────────────

    [Fact]
    public void Change_setting_envelope_round_trips_with_the_kind_first_in_the_change()
    {
        var intent = new ChangeSetting("c1", new SetTileHidden("netflix", true));

        var json = ContractJson.SerializeEnvelope<Intent>(intent);

        Assert.Equal("""{"v":1,"type":"changeSetting","payload":{"changeId":"c1","change":{"kind":"setTileHidden","appId":"netflix","hidden":true}}}""", json);
        Assert.Equal(intent, ContractJson.DeserializeEnvelope<Intent>(json));
    }

    [Fact]
    public void Change_of_the_order_round_trips_with_the_tab_as_a_name()
    {
        var json = ContractJson.SerializeEnvelope<Intent>(new ChangeSetting("c1", new SetTileOrder(AppCategory.Video, ["plex", "netflix"])));

        Assert.Equal("""{"v":1,"type":"changeSetting","payload":{"changeId":"c1","change":{"kind":"setTileOrder","category":"video","appIds":["plex","netflix"]}}}""", json);
        var change = Assert.IsType<SetTileOrder>(Assert.IsType<ChangeSetting>(ContractJson.DeserializeEnvelope<Intent>(json)).Change);
        Assert.Equal(AppCategory.Video, change.Category);
        Assert.Equal(["plex", "netflix"], change.AppIds);
    }

    [Fact]
    public void Preference_order_round_trips_with_the_tab_as_the_key()
    {
        var preferences = Preferences.NewInstall with
        {
            Order = new Dictionary<AppCategory, IReadOnlyList<string>> { [AppCategory.Video] = ["plex", "netflix"] },
        };
        var command = new ApplyPreferenceChange(7, new InitializePreferences(preferences));

        var json = ContractJson.SerializeEnvelope<Command>(command);

        Assert.Contains("\"order\":{\"video\":[\"plex\",\"netflix\"]}", json, StringComparison.Ordinal);
        Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(json));
    }

    [Fact]
    public void Write_of_the_order_round_trips_as_a_preference_change()
    {
        var command = new ApplyPreferenceChange(7, new TileOrderPreference(AppCategory.Video, ["plex", "netflix"]));

        var json = ContractJson.SerializeEnvelope<Command>(command);

        Assert.Contains("\"change\":{\"kind\":\"setTileOrder\",\"category\":\"video\",\"appIds\":[\"plex\",\"netflix\"]}", json, StringComparison.Ordinal);
        var read = Assert.IsType<ApplyPreferenceChange>(ContractJson.DeserializeEnvelope<Command>(json));
        var change = Assert.IsType<TileOrderPreference>(read.Change);
        Assert.Equal(AppCategory.Video, change.Category);
        Assert.Equal(["plex", "netflix"], change.AppIds);
    }

    [Fact]
    public void Learning_has_its_own_envelope_type_and_names_the_note_and_the_result()
    {
        var note = new ShellLearning(4, 2, LearningStage.Step, ActionKind.Home, 9, new LearningNote(LearningNoteKind.OtherFunction, ActionKind.Back), null);
        var ended = new ShellLearning(5, 2, LearningStage.None, ActionKind.Home, null, null, LearningResult.SaveFailed);

        Assert.Equal(
            """{"v":1,"type":"learning","payload":{"rev":4,"learnId":2,"stage":"step","function":"home","secondsLeft":9,"note":{"kind":"otherFunction","function":"back"},"result":null}}""",
            ContractJson.Serialize(Envelope.Learning(note)));
        Assert.Equal(
            """{"v":1,"type":"learning","payload":{"rev":5,"learnId":2,"stage":"none","function":"home","secondsLeft":null,"note":null,"result":"saveFailed"}}""",
            ContractJson.Serialize(Envelope.Learning(ended)));
    }

    [Fact]
    public void Settings_and_setting_result_have_their_own_envelope_types()
    {
        var settings = new ShellSettings(
            3,
            SettingsLanguage.En,
            UiLanguage.Auto,
            SettingsLanguage.En,
            ClockFormat.H12,
            new AutostartSettings(false, AutostartProblem.TaskUnavailable),
            [new SettingsTile("netflix", AppCategory.Video, SettingsTileKind.Service, "Netflix", false, null, false, null, false)],
            "",
            [new RemoteButtonState(ActionKind.Home, true)]);
        var failed = new SettingResult("c1", false, SettingErrorCode.AppCloseFailed, new Dictionary<string, string> { ["name"] = "Netflix" });

        Assert.Equal(
            """{"v":1,"type":"settings","payload":{"rev":3,"language":"en","languageChoice":"auto","windowsLanguage":"en","clock":"h12","autostart":{"enabled":false,"problem":"taskUnavailable"},"tiles":[{"appId":"netflix","category":"video","kind":"service","title":"Netflix","hidden":false,"url":null,"own":false,"programName":null,"elevated":false}],"userName":"","remote":[{"function":"home","learned":true}]}}""",
            ContractJson.Serialize(Envelope.Settings(settings)));
        Assert.Equal(
            """{"v":1,"type":"settingResult","payload":{"changeId":"c1","ok":false,"errorCode":"appCloseFailed","args":{"name":"Netflix"}}}""",
            ContractJson.Serialize(Envelope.SettingResult(failed)));
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("auto")]
    public void Change_of_the_language_round_trips_with_the_choice_as_a_name(string name)
    {
        var json = $$$$"""{"v":1,"type":"changeSetting","payload":{"changeId":"c1","change":{"kind":"setLanguage","language":"{{{{name}}}}"}}}""";

        var intent = Assert.IsType<ChangeSetting>(ContractJson.DeserializeEnvelope<Intent>(json));

        Assert.IsType<SetLanguageChoice>(intent.Change);
        Assert.Equal(json, ContractJson.SerializeEnvelope<Intent>(intent));
    }

    [Fact]
    public void Change_of_the_start_with_Windows_round_trips()
    {
        var intent = new ChangeSetting("c1", new SetStartWithWindows(false));

        var json = ContractJson.SerializeEnvelope<Intent>(intent);

        Assert.Equal("""{"v":1,"type":"changeSetting","payload":{"changeId":"c1","change":{"kind":"setAutostart","enabled":false}}}""", json);
        Assert.Equal(intent, ContractJson.DeserializeEnvelope<Intent>(json));
    }

    [Fact]
    public void The_records_of_the_language_the_autostart_and_the_clock_have_their_envelopes()
    {
        Command[] commands = [new SetLanguage(1, SettingsLanguage.En), new ReadAutostart(2), new SetAutostart(3, true)];
        Event[] events = [new AutostartRead(4, null, AutostartProblem.Unreadable), new ClockFormatChanged(ClockFormat.H12)];

        Assert.Equal(
            [
                """{"v":1,"type":"setLanguage","payload":{"cmdId":1,"language":"en"}}""",
                """{"v":1,"type":"readAutostart","payload":{"cmdId":2}}""",
                """{"v":1,"type":"setAutostart","payload":{"cmdId":3,"enabled":true}}""",
            ],
            commands.Select(command => ContractJson.SerializeEnvelope<Command>(command)).ToArray());
        Assert.Equal(
            [
                """{"v":1,"type":"autostartRead","payload":{"cmdId":4,"enabled":null,"problem":"unreadable"}}""",
                """{"v":1,"type":"clockFormatChanged","payload":{"clock":"h12"}}""",
            ],
            events.Select(@event => ContractJson.SerializeEnvelope<Event>(@event)).ToArray());
        Assert.All(commands, command => Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(ContractJson.SerializeEnvelope<Command>(command))));
        Assert.All(events, @event => Assert.Equal(@event, ContractJson.DeserializeEnvelope<Event>(ContractJson.SerializeEnvelope<Event>(@event))));
    }

    // Ticket 2.5: the check of the Edge and of the programs of the tiles (AD-31).
    [Fact]
    public void The_records_of_the_availability_check_have_their_envelopes()
    {
        var check = ContractJson.SerializeEnvelope<Command>(new CheckAvailability(5));
        var read = ContractJson.SerializeEnvelope<Event>(new AvailabilityRead(5, true, ["app-1a2b3c4d"]));

        Assert.Equal("""{"v":1,"type":"checkAvailability","payload":{"cmdId":5}}""", check);
        Assert.Equal("""{"v":1,"type":"availabilityRead","payload":{"cmdId":5,"edgeMissing":true,"missingPrograms":["app-1a2b3c4d"]}}""", read);
        Assert.Equal(new CheckAvailability(5), ContractJson.DeserializeEnvelope<Command>(check));
        var back = Assert.IsType<AvailabilityRead>(ContractJson.DeserializeEnvelope<Event>(read));
        Assert.Equal(5, back.CmdId);
        Assert.True(back.EdgeMissing);
        Assert.Equal(["app-1a2b3c4d"], back.MissingPrograms);
    }

    [Fact]
    public void Write_of_the_language_round_trips_as_a_preference_change()
    {
        var command = new ApplyPreferenceChange(7, new LanguagePreference(UiLanguage.En));

        var json = ContractJson.SerializeEnvelope<Command>(command);

        Assert.Contains("\"change\":{\"kind\":\"setLanguage\",\"language\":\"en\"}", json, StringComparison.Ordinal);
        Assert.Equal(command, ContractJson.DeserializeEnvelope<Command>(json));
    }

    // Ticket 2.4: the move of an own tile to another tab and its removal (AD-26).
    [Fact]
    public void Change_of_the_tab_and_removal_of_a_tile_round_trip()
    {
        var move = ContractJson.SerializeEnvelope<Intent>(new ChangeSetting("c1", new SetTileCategory("site-0000abcd", AppCategory.Audio)));
        var remove = ContractJson.SerializeEnvelope<Intent>(new ChangeSetting("c2", new RemoveTile("site-0000abcd")));

        Assert.Equal("""{"v":1,"type":"changeSetting","payload":{"changeId":"c1","change":{"kind":"setTileCategory","appId":"site-0000abcd","category":"audio"}}}""", move);
        Assert.Equal("""{"v":1,"type":"changeSetting","payload":{"changeId":"c2","change":{"kind":"removeTile","appId":"site-0000abcd"}}}""", remove);
        Assert.Equal(new ChangeSetting("c1", new SetTileCategory("site-0000abcd", AppCategory.Audio)), ContractJson.DeserializeEnvelope<Intent>(move));
        Assert.Equal(new ChangeSetting("c2", new RemoveTile("site-0000abcd")), ContractJson.DeserializeEnvelope<Intent>(remove));
    }

    [Fact]
    public void Writes_of_the_tab_and_of_the_removal_round_trip_as_preference_changes()
    {
        var move = ContractJson.SerializeEnvelope<Command>(new ApplyPreferenceChange(7, new TileCategoryPreference("site-0000abcd", AppCategory.Audio, ["site-0000beef"])));
        var remove = new ApplyPreferenceChange(8, new TileRemovedPreference("site-0000abcd", WithProfile: true));
        var removeJson = ContractJson.SerializeEnvelope<Command>(remove);

        Assert.Contains("\"change\":{\"kind\":\"setTileCategory\",\"appId\":\"site-0000abcd\",\"category\":\"audio\",\"order\":[\"site-0000beef\"]}", move, StringComparison.Ordinal);
        var read = Assert.IsType<TileCategoryPreference>(Assert.IsType<ApplyPreferenceChange>(ContractJson.DeserializeEnvelope<Command>(move)).Change);
        Assert.Equal(["site-0000beef"], read.Order);
        Assert.Contains("\"change\":{\"kind\":\"removeTile\",\"appId\":\"site-0000abcd\",\"withProfile\":true}", removeJson, StringComparison.Ordinal);
        Assert.Equal(remove, ContractJson.DeserializeEnvelope<Command>(removeJson));
    }

    // Ticket 3.4: the screen of a computer (AD-26, AD-29).
    [Fact]
    public void The_messages_of_the_screen_of_a_computer_have_their_envelopes()
    {
        var moonlight = new ShellMoonlight(2, "moonlight", "moonlight-link",
            [new ShellComputer("host-a", "TEST-PC-1", ComputerState.On, ComputerListState.ListDenied, [new ShellGame(7, "TEST-GAME-7", new ImageRef(ImageHost.Images, "a.png")), new ShellGame(8, "", null)])],
            false, new ShellMoonlightProgram(MoonlightProgramState.Outdated, "6.1.0"), new ShellOpenFailure(3, OpenFailureReason.MoonlightMissing));

        Assert.Equal(
            """{"v":1,"type":"moonlight","payload":{"rev":2,"moonlightAppId":"moonlight","linkAppId":"moonlight-link","computers":[{"hostId":"host-a","name":"TEST-PC-1","state":"on","listState":"listDenied","games":[{"gameId":7,"title":"TEST-GAME-7","cover":{"host":"images","file":"a.png"},"pinnedAppId":null},{"gameId":8,"title":"","cover":null,"pinnedAppId":null}],"running":null}],"refreshing":false,"program":{"state":"outdated","version":"6.1.0"},"openFailure":{"seq":3,"reason":"moonlightMissing"},"startingGame":null,"session":null,"lastOutcome":null,"endingGame":null}}""",
            ContractJson.Serialize(Envelope.Moonlight(moonlight)));
        Assert.Equal("""{"v":1,"type":"refreshHosts","payload":{"hostId":"host-a"}}""", ContractJson.SerializeEnvelope<Intent>(new RefreshHosts("host-a")));
        Assert.Equal("""{"v":1,"type":"openMoonlight","payload":{}}""", ContractJson.SerializeEnvelope<Intent>(new OpenMoonlight()));

        // Ticket 3.9: the pin and the unpin of a game, and the launch from its tile.
        foreach (var intent in new Intent[] { new ChangeSetting("s1", new PinGame("host-a", 7)), new ChangeSetting("s2", new UnpinGame("game-0000000a")), new LaunchGame("r1", "host-a", 7, AppId: "game-0000000a") })
        {
            Assert.Equal(intent, ContractJson.DeserializeEnvelope<Intent>(ContractJson.SerializeEnvelope(intent)));
        }
        Assert.Equal(new ViewChanged(ShellView.Computer, HostId: "host-a"), ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"viewChanged","payload":{"view":"computer","hostId":"host-a"}}"""));
        Assert.Equal("""{"v":1,"type":"readMoonlightGames","payload":{"cmdId":3,"hostId":"host-a"}}""", ContractJson.SerializeEnvelope<Command>(new ReadMoonlightGames(3, "host-a")));
        var read = Assert.IsType<MoonlightGamesRead>(ContractJson.DeserializeEnvelope<Event>(
            ContractJson.SerializeEnvelope<Event>(new MoonlightGamesRead(3, "host-a", MoonlightGamesStatus.NoReader, [new MoonlightGame(7, "TEST-GAME-7", true, "a.png")]))));
        Assert.Equal((3L, "host-a", MoonlightGamesStatus.NoReader), (read.CmdId, read.HostId, read.Status));
        Assert.Equal([new MoonlightGame(7, "TEST-GAME-7", true, "a.png")], read.Games);
    }

    // Ticket 3.8: the Moonlight section and the Moonlight program (AD-26, AD-29). No path goes into a message.
    [Fact]
    public void The_messages_of_the_Moonlight_section_have_their_envelopes()
    {
        const string Exe = @"C:\Test\Moonlight.exe";

        Assert.Equal("""{"v":1,"type":"refreshHosts","payload":{"hostId":null}}""", ContractJson.SerializeEnvelope<Intent>(new RefreshHosts()));
        Assert.Equal(new RefreshHosts(), ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"refreshHosts","payload":{}}"""));
        Assert.Equal("""{"v":1,"type":"openLink","payload":{"link":"moonlightDownload"}}""", ContractJson.SerializeEnvelope<Intent>(new OpenLink(ShellLink.MoonlightDownload)));
        Assert.Equal(
            new ViewChanged(ShellView.MoonlightSection),
            ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"viewChanged","payload":{"view":"moonlightSection"}}"""));
        Assert.Equal(
            new ChangeSetting("c1", new SetMoonlightProgram("k")),
            ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"changeSetting","payload":{"changeId":"c1","change":{"kind":"setMoonlightProgram","programKey":"k"}}}"""));

        Assert.Equal("""{"v":1,"type":"findMoonlightProgram","payload":{"cmdId":4}}""", ContractJson.SerializeEnvelope<Command>(new FindMoonlightProgram(4) { Chosen = Exe }));
        Assert.Equal("""{"v":1,"type":"inspectMoonlightProgram","payload":{"cmdId":5}}""", ContractJson.SerializeEnvelope<Command>(new InspectMoonlightProgram(5) { Exe = Exe }));
        Assert.Equal("""{"v":1,"type":"useMoonlightProgram","payload":{"cmdId":6}}""", ContractJson.SerializeEnvelope<Command>(new UseMoonlightProgram(6) { Exe = Exe }));
        var read = new MoonlightProgramRead(4, MoonlightProgramState.Found, "6.2.0", MoonlightProgramSource.Apps) { Exe = Exe };
        Assert.Equal("""{"v":1,"type":"moonlightProgramRead","payload":{"cmdId":4,"state":"found","version":"6.2.0","source":"apps"}}""", ContractJson.SerializeEnvelope<Event>(read));
        Assert.Equal("""{"v":1,"type":"moonlightProgramInspected","payload":{"cmdId":5,"isMoonlight":false,"version":null}}""", ContractJson.SerializeEnvelope<Event>(new MoonlightProgramInspected(5, false, null)));
        string[] texts =
        [
            read.ToString(), new FindMoonlightProgram(4) { Chosen = Exe }.ToString(), new InspectMoonlightProgram(5) { Exe = Exe }.ToString(),
            new UseMoonlightProgram(6) { Exe = Exe }.ToString(), new MoonlightProgramPreference(Exe).ToString(),
        ];
        Assert.All(texts, text => Assert.DoesNotContain("Test", text, StringComparison.Ordinal));
    }

    // Ticket 3.6: a game from the screen of a computer and its session (AD-26, AD-30).
    [Fact]
    public void The_messages_of_a_game_have_their_envelopes_with_explicit_nulls()
    {
        var moonlight = new ShellMoonlight(5, "moonlight", null,
            [new ShellComputer("host-a", "TEST-PC-1", ComputerState.On, ComputerListState.Ready, [], new RunningGameInfo(7, null))], false, null, null,
            new StartingGame("host-a", 8), new GameSessionInfo("host-a", 7, null, true, false), new LastGameOutcome("host-a", 7, SessionOutcome.StartFailed, null));

        Assert.Equal(
            """{"v":1,"type":"moonlight","payload":{"rev":5,"moonlightAppId":"moonlight","linkAppId":null,"computers":[{"hostId":"host-a","name":"TEST-PC-1","state":"on","listState":"ready","games":[],"running":{"gameId":7,"title":null}}],"refreshing":false,"program":null,"openFailure":null,"startingGame":{"hostId":"host-a","gameId":8},"session":{"hostId":"host-a","gameId":7,"title":null,"background":true,"gameEnded":false},"lastOutcome":{"hostId":"host-a","gameId":7,"outcome":"startFailed","otherGameTitle":null},"endingGame":null}}""",
            ContractJson.Serialize(Envelope.Moonlight(moonlight)));
        Assert.Equal(
            """{"v":1,"type":"gameResult","payload":{"requestId":"g1","action":"launch","ok":true,"errorCode":null,"conflict":null}}""",
            ContractJson.Serialize(Envelope.GameResult(new GameResult("g1", GameAction.Launch, true, null, null))));
        Assert.Equal(
            """{"v":1,"type":"gameResult","payload":{"requestId":"g2","action":"launch","ok":false,"errorCode":null,"conflict":{"gameId":9,"title":null}}}""",
            ContractJson.Serialize(Envelope.GameResult(new GameResult("g2", GameAction.Launch, false, null, new GameConflict(9, null)))));
        Assert.Equal(new LaunchGame("g3", "host-a"), ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"launchGame","payload":{"requestId":"g3","hostId":"host-a"}}"""));
        Assert.Equal(new LaunchGame("g4", "host-a", 7), ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"launchGame","payload":{"requestId":"g4","hostId":"host-a","gameId":7}}"""));
    }

    // Ticket 3.7: the end of a game, the disconnect and the window of `quit` (AD-30).
    [Fact]
    public void The_messages_of_the_end_of_a_game_have_their_envelopes_with_explicit_nulls()
    {
        Assert.Contains("\"endingGame\":{\"hostId\":\"host-a\",\"gameId\":null}",
            ContractJson.Serialize(Envelope.Moonlight(new ShellMoonlight(1, null, null, [], false, null, null, EndingGame: new EndingGame("host-a", null)))), StringComparison.Ordinal);
        Assert.Equal(
            """{"v":1,"type":"gameResult","payload":{"requestId":"e1","action":"end","ok":false,"errorCode":"endFailed","conflict":null}}""",
            ContractJson.Serialize(Envelope.GameResult(new GameResult("e1", GameAction.End, false, GameErrorCode.EndFailed, null))));
        Assert.Equal(
            """{"v":1,"type":"gameResult","payload":{"requestId":"d1","action":"disconnect","ok":true,"errorCode":null,"conflict":null}}""",
            ContractJson.Serialize(Envelope.GameResult(new GameResult("d1", GameAction.Disconnect, true, null, null))));
        Assert.Equal(new EndGame("e2", "host-a"), ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"endGame","payload":{"requestId":"e2","hostId":"host-a"}}"""));
        Assert.Equal(new EndGame("e3", "host-a", 7), ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"endGame","payload":{"requestId":"e3","hostId":"host-a","gameId":7}}"""));
        Assert.Equal(new DisconnectGame("d2", "host-a"), ContractJson.DeserializeEnvelope<Intent>("""{"v":1,"type":"disconnectGame","payload":{"requestId":"d2","hostId":"host-a"}}"""));
        Assert.Equal("""{"v":1,"type":"quitGame","payload":{"cmdId":3,"appId":"s","host":"u"}}""", ContractJson.SerializeEnvelope<Command>(new QuitGame(3, "s", "u")));
        Assert.Equal("""{"v":1,"type":"gameQuitEnded","payload":{"cmdId":3,"exitCode":null}}""", ContractJson.SerializeEnvelope<Event>(new GameQuitEnded(3, null)));
    }

    // ── Schematy ──────────────────────────────────────────────────────────────

    [Fact]
    public void Export_schemas_covers_shell_snapshot_registered_records_and_config_files_only()
    {
        var files = ContractJson.ExportSchemas().Keys.Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(
            [
                "action.schema.json",
                "activate-window.schema.json",
                "app-window-attached.schema.json",
                "apply-preference-change.schema.json",
                "apply-update.schema.json",
                "apply-version-requested.schema.json",
                "apps-config.schema.json",
                "ask-moonlight-computers.schema.json",
                "autostart-read.schema.json",
                "availability-read.schema.json",
                "browser-version-confirmed.schema.json",
                "cancel-text.schema.json",
                "cancel-timer.schema.json",
                "cdp-lost.schema.json",
                "change-setting.schema.json",
                "check-availability.schema.json",
                "check-for-update.schema.json",
                "clear-stale-audio-mutes.schema.json",
                "clock-format-changed.schema.json",
                "close-app.schema.json",
                "command-completed.schema.json",
                "command-failed.schema.json",
                "commit-text.schema.json",
                "config-recovery.schema.json",
                "decide-learning.schema.json",
                "disconnect-game.schema.json",
                "display-state-changed.schema.json",
                "download-update.schema.json",
                "end-game.schema.json",
                "find-moonlight-program.schema.json",
                "focus-osk-done.schema.json",
                "foreground-changed.schema.json",
                "forget-process-tree.schema.json",
                "game-quit-ended.schema.json",
                "game-result.schema.json",
                "hide-osk.schema.json",
                "input-config.schema.json",
                "inspect-moonlight-program.schema.json",
                "install-update.schema.json",
                "launch-app.schema.json",
                "launch-game.schema.json",
                "minimize-window.schema.json",
                "moonlight-computer-read.schema.json",
                "moonlight-games-read.schema.json",
                "moonlight-program-inspected.schema.json",
                "moonlight-program-read.schema.json",
                "moonlight-store-read.schema.json",
                "mute-process-tree.schema.json",
                "navigate-back.schema.json",
                "open-link.schema.json",
                "open-moonlight.schema.json",
                "open-text-field.schema.json",
                "orchestrator-started.schema.json",
                "osk-close-requested.schema.json",
                "page-action-answered.schema.json",
                "page-action-result.schema.json",
                "page-action.schema.json",
                "page-back-answered.schema.json",
                "page-back-result.schema.json",
                "page-close-ready.schema.json",
                "page-hello-accepted.schema.json",
                "page-hello.schema.json",
                "page-media-reported.schema.json",
                "page-media.schema.json",
                "page-osk.schema.json",
                "page-pause-answered.schema.json",
                "page-pause-dropped.schema.json",
                "page-pause-result.schema.json",
                "page-playback-reported.schema.json",
                "page-playback.schema.json",
                "page-prepare-close-dropped.schema.json",
                "page-ring-recovered.schema.json",
                "page-screen-reported.schema.json",
                "page-screen.schema.json",
                "page-session-ready.schema.json",
                "page-text-focus-reported.schema.json",
                "page-text-focus.schema.json",
                "page-trusted-key.schema.json",
                "page-version-rejected.schema.json",
                "preferences-changed.schema.json",
                "probe-existing.schema.json",
                "process-exited.schema.json",
                "programs-read.schema.json",
                "quit-game.schema.json",
                "quit-window-shown.schema.json",
                "raw-button-observed.schema.json",
                "read-autostart.schema.json",
                "read-moonlight-games.schema.json",
                "read-moonlight-store.schema.json",
                "read-programs.schema.json",
                "readiness-reported.schema.json",
                "refresh-hosts.schema.json",
                "renew-session.schema.json",
                "repair-config.schema.json",
                "report-foreground.schema.json",
                "request-programs.schema.json",
                "request-restart.schema.json",
                "restart-app.schema.json",
                "schedule-timer.schema.json",
                "send-key.schema.json",
                "send-osk-action.schema.json",
                "send-page-action.schema.json",
                "send-page-back.schema.json",
                "send-page-osk.schema.json",
                "send-page-pause.schema.json",
                "send-page-prepare-close.schema.json",
                "set-app-registry.schema.json",
                "set-autostart.schema.json",
                "set-input-map.schema.json",
                "set-input-routing.schema.json",
                "set-language.schema.json",
                "set-managed-windows.schema.json",
                "set-osk-target.schema.json",
                "setting-result.schema.json",
                "settings.schema.json",
                "shell-learning.schema.json",
                "shell-moonlight.schema.json",
                "shell-programs.schema.json",
                "shell-settings.schema.json",
                "shell-snapshot.schema.json",
                "show-osk.schema.json",
                "show-shell.schema.json",
                "start-app.schema.json",
                "start-learning.schema.json",
                "stop-app.schema.json",
                "stream-window-lost.schema.json",
                "system-resumed.schema.json",
                "text-close.schema.json",
                "text-delete.schema.json",
                "text-finish.schema.json",
                "text-insert.schema.json",
                "text-open.schema.json",
                "text-result.schema.json",
                "text-typed.schema.json",
                "timer-elapsed.schema.json",
                "unmute-process-tree.schema.json",
                "update-available.schema.json",
                "update-staged.schema.json",
                "use-moonlight-program.schema.json",
                "view-changed.schema.json",
            ],
            files);
    }

    [Fact]
    public void Action_schema_has_title_required_and_enum_values()
    {
        var schema = Schema("action.schema.json");

        Assert.Equal("Action", schema["title"]!.GetValue<string>());
        Assert.Equal(["kind", "phase", "source", "tsMono"], Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());

        var properties = schema["properties"]!;
        AssertNamedEnum(properties["kind"], "ActionKind", ["up", "down", "left", "right", "ok", "back", "home", "keyboard"]);
        AssertNamedEnum(properties["phase"], "ActionPhase", ["press", "repeat", "long"]);
        AssertNamedEnum(properties["source"], "ActionSource", ["remote", "keyboard", "gamepad"]);
        Assert.Equal("integer", properties["tsMono"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void Set_input_routing_schema_has_title_required_and_enum_values()
    {
        var schema = Schema("set-input-routing.schema.json");

        Assert.Equal("SetInputRouting", schema["title"]!.GetValue<string>());
        Assert.Equal(["cmdId", "mode", "appType", "pointer", "epoch"], Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());

        var properties = schema["properties"]!;
        Assert.Equal("integer", properties["cmdId"]!["type"]!.GetValue<string>());
        AssertNamedEnum(properties["mode"], "InputMode", ["shell", "app", "osk", "learning"]);
        AssertNamedEnum(properties["pointer"], "PointerPolicy", ["blocked", "allowed"]);
        Assert.Equal("integer", properties["epoch"]!["type"]!.GetValue<string>());

        // appType: nazwany enum albo null.
        var anyOf = properties["appType"]!["anyOf"]!.AsArray();
        Assert.Equal(2, anyOf.Count);
        AssertNamedEnum(anyOf[0], "AppType", ["web", "moonlight", "native", "website"]);
        Assert.Equal("null", anyOf[1]!["type"]!.GetValue<string>());

        // clipHwnd: opcjonalny (poza `required`) i jawnie nullowalny, bo stary nadawca go nie wysyła.
        Assert.Equal(["integer", "null"], Strings(properties["clipHwnd"]!["type"]));
        Assert.Null(properties["clipHwnd"]!["default"]);
    }

    [Fact]
    public void Set_managed_windows_schema_has_title_required_and_app_items()
    {
        var schema = Schema("set-managed-windows.schema.json");

        Assert.Equal("SetManagedWindows", schema["title"]!.GetValue<string>());
        Assert.Equal(["cmdId", "oskHwnd", "apps", "epoch"], Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());

        var properties = schema["properties"]!;
        Assert.Equal(["integer", "null"], Strings(properties["oskHwnd"]!["type"]));
        var item = properties["apps"]!["items"]!;
        Assert.Equal("ManagedWindow", item["title"]!.GetValue<string>());
        Assert.Equal(["hwnd", "rootPid"], Strings(item["required"]));
    }

    [Fact]
    public void Send_key_schema_has_title_required_and_integer_fields()
    {
        var schema = Schema("send-key.schema.json");

        Assert.Equal("SendKey", schema["title"]!.GetValue<string>());
        Assert.Equal("object", schema["type"]!.GetValue<string>());
        Assert.Equal(["cmdId", "vk"], Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());

        var properties = schema["properties"]!;
        Assert.Equal("integer", properties["cmdId"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", properties["vk"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void Command_completed_schema_has_title_and_required_cmd_id()
    {
        var schema = Schema("command-completed.schema.json");

        Assert.Equal("CommandCompleted", schema["title"]!.GetValue<string>());
        Assert.Equal(["cmdId"], Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
    }

    [Fact]
    public void Command_failed_schema_has_title_required_and_error_codes()
    {
        var schema = Schema("command-failed.schema.json");

        Assert.Equal("CommandFailed", schema["title"]!.GetValue<string>());
        Assert.Equal(["cmdId", "errorCode"], Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        AssertNamedEnum(
            schema["properties"]!["errorCode"],
            "ErrorCode",
            ["unexpected", "portInUse", "profileInUse", "cdpUnavailable", "updateDownloadFailed", "updateChecksumMismatch", "windowNotFound", "foregroundDenied", "audioUnavailable", "clientNotFound", "updateApplyRejected", "preferencesWriteFailed", "autostartFailed", "appNotRegistered", "configRepairFailed"]);
    }

    [Fact]
    public void Orchestrator_started_schema_has_title()
    {
        var schema = Schema("orchestrator-started.schema.json");

        Assert.Equal("OrchestratorStarted", schema["title"]!.GetValue<string>());
        Assert.Equal("object", schema["type"]!.GetValue<string>());
    }

    [Fact]
    public void System_resumed_schema_has_title_required_and_string_source()
    {
        var schema = Schema("system-resumed.schema.json");

        Assert.Equal("SystemResumed", schema["title"]!.GetValue<string>());
        Assert.Equal("object", schema["type"]!.GetValue<string>());
        Assert.Equal(["source"], Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal("string", schema["properties"]!["source"]!["type"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("read-moonlight-store.schema.json", "ReadMoonlightStore", "cmdId")]
    [InlineData("ask-moonlight-computers.schema.json", "AskMoonlightComputers", "cmdId,hostIds")]
    [InlineData("moonlight-computer-read.schema.json", "MoonlightComputerRead", "cmdId,hostId,answered,game")]
    [InlineData("moonlight-store-read.schema.json", "MoonlightStoreRead", "cmdId,status,error,computers")]
    [InlineData("find-moonlight-program.schema.json", "FindMoonlightProgram", "cmdId")]
    [InlineData("inspect-moonlight-program.schema.json", "InspectMoonlightProgram", "cmdId")]
    [InlineData("use-moonlight-program.schema.json", "UseMoonlightProgram", "cmdId")]
    [InlineData("moonlight-program-read.schema.json", "MoonlightProgramRead", "cmdId,state,version,source")]
    [InlineData("moonlight-program-inspected.schema.json", "MoonlightProgramInspected", "cmdId,isMoonlight,version")]
    [InlineData("open-link.schema.json", "OpenLink", "link")]
    [InlineData("display-state-changed.schema.json", "DisplayStateChanged", "on")]
    [InlineData("launch-app.schema.json", "LaunchApp", "appId")]
    [InlineData("close-app.schema.json", "CloseApp", "appId")]
    [InlineData("restart-app.schema.json", "RestartApp", "appId")]
    [InlineData("start-app.schema.json", "StartApp", "cmdId,appId")]
    [InlineData("stop-app.schema.json", "StopApp", "cmdId,appId")]
    [InlineData("probe-existing.schema.json", "ProbeExisting", "cmdId,appId")]
    [InlineData("renew-session.schema.json", "RenewSession", "cmdId,appId")]
    [InlineData("navigate-back.schema.json", "NavigateBack", "cmdId,appId")]
    [InlineData("send-page-action.schema.json", "SendPageAction", "cmdId,appId,key,repeat,adoptionPending")]
    [InlineData("page-action.schema.json", "PageAction", "key,repeat")]
    [InlineData("send-page-back.schema.json", "SendPageBack", "cmdId,appId,adoptionPending")]
    [InlineData("page-back-answered.schema.json", "PageBackAnswered", "appId,cmdId,handled")]
    [InlineData("page-back-result.schema.json", "PageBackResult", "handled")]
    [InlineData("send-page-pause.schema.json", "SendPagePause", "cmdId,appId,adoptionPending")]
    [InlineData("send-page-osk.schema.json", "SendPageOsk", "cmdId,appId,active,adoptionPending")]
    [InlineData("send-page-prepare-close.schema.json", "SendPagePrepareClose", "cmdId,appId,appFailed,adoptionPending")]
    [InlineData("page-close-ready.schema.json", "PageCloseReady", "appId,cmdId")]
    [InlineData("page-prepare-close-dropped.schema.json", "PagePrepareCloseDropped", "appId,cmdId,reason")]
    [InlineData("page-pause-answered.schema.json", "PagePauseAnswered", "appId,cmdId,paused,position")]
    [InlineData("page-pause-dropped.schema.json", "PagePauseDropped", "appId,cmdId,reason")]
    [InlineData("page-session-ready.schema.json", "PageSessionReady", "appId")]
    [InlineData("page-hello-accepted.schema.json", "PageHelloAccepted", "appId,hello")]
    [InlineData("page-pause-result.schema.json", "PagePauseResult", "paused,position")]
    [InlineData("page-trusted-key.schema.json", "PageTrustedKey", "key")]
    [InlineData("page-playback.schema.json", "PagePlayback", "state,position,duration,title,kind,videoId,seriesId,season,episode,lastInSeason")]
    [InlineData("page-playback-reported.schema.json", "PagePlaybackReported", "appId,playback")]
    [InlineData("page-text-focus.schema.json", "PageTextFocus", "active")]
    [InlineData("page-osk.schema.json", "PageOsk", "active")]
    [InlineData("page-ring-recovered.schema.json", "PageRingRecovered", "during")]
    [InlineData("page-text-focus-reported.schema.json", "PageTextFocusReported", "appId,active")]
    [InlineData("page-media.schema.json", "PageMedia", "height,keySystem")]
    [InlineData("page-media-reported.schema.json", "PageMediaReported", "appId,media")]
    [InlineData("browser-version-confirmed.schema.json", "BrowserVersionConfirmed", "appId,expected,actual,mismatch")]
    [InlineData("page-action-answered.schema.json", "PageActionAnswered", "appId,cmdId,target")]
    [InlineData("page-screen-reported.schema.json", "PageScreenReported", "appId,screen")]
    [InlineData("schedule-timer.schema.json", "ScheduleTimer", "cmdId,timerId,owner,due")]
    [InlineData("cancel-timer.schema.json", "CancelTimer", "cmdId,timerId")]
    [InlineData("timer-elapsed.schema.json", "TimerElapsed", "timerId")]
    [InlineData("app-window-attached.schema.json", "AppWindowAttached", "appId,hwnd,rootPid,adopted")]
    [InlineData("process-exited.schema.json", "ProcessExited", "appId")]
    [InlineData("cdp-lost.schema.json", "CdpLost", "appId")]
    [InlineData("page-version-rejected.schema.json", "PageVersionRejected", "appId,version")]
    [InlineData("page-hello.schema.json", "PageHello", "service,driverVersion,webdriver")]
    [InlineData("page-screen.schema.json", "PageScreen", "name,root")]
    [InlineData("foreground-changed.schema.json", "ForegroundChanged", "hwnd,pid")]
    [InlineData("activate-window.schema.json", "ActivateWindow", "cmdId,hwnd")]
    [InlineData("minimize-window.schema.json", "MinimizeWindow", "cmdId,hwnd")]
    [InlineData("show-shell.schema.json", "ShowShell", "cmdId")]
    [InlineData("report-foreground.schema.json", "ReportForeground", "cmdId")]
    [InlineData("mute-process-tree.schema.json", "MuteProcessTree", "cmdId,rootPid")]
    [InlineData("unmute-process-tree.schema.json", "UnmuteProcessTree", "cmdId,rootPid")]
    [InlineData("forget-process-tree.schema.json", "ForgetProcessTree", "cmdId,rootPid")]
    [InlineData("clear-stale-audio-mutes.schema.json", "ClearStaleAudioMutes", "cmdId")]
    [InlineData("apply-update.schema.json", "ApplyUpdate", "cmdId,path")]
    [InlineData("apply-version-requested.schema.json", "ApplyVersionRequested", "path")]
    [InlineData("check-availability.schema.json", "CheckAvailability", "cmdId")]
    [InlineData("availability-read.schema.json", "AvailabilityRead", "cmdId,edgeMissing,missingPrograms")]
    [InlineData("check-for-update.schema.json", "CheckForUpdate", "cmdId")]
    [InlineData("download-update.schema.json", "DownloadUpdate", "cmdId,version")]
    [InlineData("update-available.schema.json", "UpdateAvailable", "version")]
    [InlineData("update-staged.schema.json", "UpdateStaged", "version,path")]
    public void Launch_path_schemas_have_title_required_fields_and_no_additional_properties(
        string file,
        string title,
        string required)
    {
        var schema = Schema(file);

        Assert.Equal(title, schema["title"]!.GetValue<string>());
        Assert.Equal("object", schema["type"]!.GetValue<string>());
        Assert.Equal(required.Split(','), Strings(schema["required"]));
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
    }

    [Fact]
    public void Launch_path_schemas_type_app_id_as_string_and_window_handles_as_integer()
    {
        Assert.Equal("string", Schema("launch-app.schema.json")["properties"]!["appId"]!["type"]!.GetValue<string>());
        Assert.Equal("string", Schema("start-app.schema.json")["properties"]!["appId"]!["type"]!.GetValue<string>());
        Assert.Equal("string", Schema("close-app.schema.json")["properties"]!["appId"]!["type"]!.GetValue<string>());
        Assert.Equal("string", Schema("restart-app.schema.json")["properties"]!["appId"]!["type"]!.GetValue<string>());
        Assert.Equal("string", Schema("stop-app.schema.json")["properties"]!["appId"]!["type"]!.GetValue<string>());
        Assert.Equal("string", Schema("process-exited.schema.json")["properties"]!["appId"]!["type"]!.GetValue<string>());
        Assert.Equal("string", Schema("cdp-lost.schema.json")["properties"]!["appId"]!["type"]!.GetValue<string>());

        var attached = Schema("app-window-attached.schema.json")["properties"]!;
        Assert.Equal("string", attached["appId"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", attached["hwnd"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", attached["rootPid"]!["type"]!.GetValue<string>());
        Assert.Equal("boolean", attached["adopted"]!["type"]!.GetValue<string>());

        Assert.Equal("integer", Schema("foreground-changed.schema.json")["properties"]!["hwnd"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", Schema("activate-window.schema.json")["properties"]!["hwnd"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", Schema("minimize-window.schema.json")["properties"]!["hwnd"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void Timer_schemas_type_ids_as_integer_and_due_as_date_time()
    {
        var schedule = Schema("schedule-timer.schema.json")["properties"]!;
        Assert.Equal("integer", schedule["cmdId"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", schedule["timerId"]!["type"]!.GetValue<string>());
        Assert.Equal("string", schedule["owner"]!["type"]!.GetValue<string>());
        Assert.Equal("string", schedule["due"]!["type"]!.GetValue<string>());
        Assert.Equal("date-time", schedule["due"]!["format"]!.GetValue<string>());

        Assert.Equal(
            "integer",
            Schema("cancel-timer.schema.json")["properties"]!["timerId"]!["type"]!.GetValue<string>());
        Assert.Equal(
            "integer",
            Schema("timer-elapsed.schema.json")["properties"]!["timerId"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void Shell_snapshot_schema_in_export_matches_single_export()
    {
        Assert.Equal(ContractJson.ExportSchema(), ContractJson.ExportSchemas()["shell-snapshot.schema.json"]);
    }

    private enum AliasedEnum
    {
        First = 1,
        Second = 1,
    }

    private static JsonNode Schema(string file) => JsonNode.Parse(ContractJson.ExportSchemas()[file])!;

    private static string[] Strings(JsonNode? array) => array!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    private static void AssertNamedEnum(JsonNode? node, string title, string[] values)
    {
        Assert.NotNull(node);
        Assert.Equal(title, node["title"]!.GetValue<string>());
        Assert.Equal(values, Strings(node["enum"]));
    }
}
