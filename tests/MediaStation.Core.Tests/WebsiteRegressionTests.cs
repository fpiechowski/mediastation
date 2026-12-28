using System.Text.Json;
using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.1, one check beyond the criteria (INV-8, high risk): with no website in <c>preferences.json</c> the registry, the Edge command line, the CDP
/// methods and the commands of a Netflix session are the ones of the code before the ticket. The literals were recorded on that code.
/// </summary>
public partial class BrowserHostTests
{
    [Theory]
    [InlineData("")]
    [InlineData(",\"ownApps\":[]")]
    public async Task Without_own_websites_the_netflix_session_is_the_one_from_before_ticket_2_1(string ownApps)
    {
        var folder = Directory.CreateTempSubdirectory("ms-website-regression-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "apps.json"), """
                {"apps":[
                  {"type":"web","id":"netflix","category":"video","title":"Netflix","icon":"netflix.png","service":"netflix","browser":"edge","cdpPort":9222},
                  {"type":"native","id":"plex","category":"game","title":"Plex","icon":"plex.png","exe":"C:\\Plex\\Plex.exe"}
                ]}
                """);
            File.WriteAllText(Path.Combine(folder, "preferences.json"), "{\"schemaVersion\":1,\"wizard\":{\"state\":\"done\"}" + ownApps + "}");

            var load = ConfigLoader.Load(folder, new RecordingLog());
            Assert.Empty(load.Result.Errors);
            var config = load.Result.Config!;

            // Ticket 3.2 adds the hidden tile of the whole Moonlight application to a home whose apps.json has none (AD-25).
            Assert.Equal("moonlight-app", config.InternalMoonlightAppId);
            var registry = config.Apps.Apps
                .Where(app => app.Id != config.InternalMoonlightAppId)
                .Select(app => JsonSerializer.Serialize(app, ContractJson.Options))
                .ToArray();

            using var h = new Harness(app: config.Apps.Apps.OfType<WebApp>().Single());
            var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(OrchestratorTestSupport.T0));
            orchestrator.Handle(new OrchestratorStarted());
            var commands = new List<string>();

            IReadOnlyList<Command> Step(IOrchestratorMessage message)
            {
                var result = orchestrator.Handle(message);
                commands.AddRange(result.Commands.Select(c => c.GetType().Name + " " + JsonSerializer.Serialize(c, c.GetType(), ContractJson.Options)));
                return result.Commands;
            }

            // Start
            h.Host.Start(Step(new LaunchApp(AppId)).OfType<StartApp>().Single());
            await h.WaitPosted(2);
            foreach (var fact in h.Posted.ToArray())
            {
                Step(fact);
            }

            // Back, answered by the page
            var back = Step(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 1)).OfType<SendPageBack>().Single();
            h.Host.SendBack(back);
            await h.WaitLog("pageBackDelivered");
            Step(new PageBackAnswered(AppId, back.CmdId, true));

            // Home, the pause answered by the page
            var pause = Step(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 2)).OfType<SendPagePause>().Single();
            h.Host.SendPause(pause);
            await h.WaitLog("pagePauseDelivered");
            Step(new PagePauseAnswered(AppId, pause.CmdId, true, 12.5));

            // Close
            var prepare = Step(new CloseApp(AppId)).OfType<SendPagePrepareClose>().Single();
            h.Host.SendPrepareClose(prepare);
            await h.WaitLog("pagePrepareCloseDelivered");
            h.Host.Stop(Step(new PageCloseReady(AppId, prepare.CmdId)).OfType<StopApp>().Single());
            await h.WaitPosted(4);

            Assert.Equal<IEnumerable<string>>(
                [
                    """{"type":"web","service":"netflix","browser":"edge","cdpPort":9222,"pointer":"blocked","id":"netflix","category":"video","title":"Netflix","icon":"netflix.png"}""",
                    """{"type":"native","exe":"C:\\Plex\\Plex.exe","args":[],"back":"home","pointer":"allowed","id":"plex","category":"game","title":"Plex","icon":"plex.png"}""",
                ],
                registry);
            Assert.Equal<IEnumerable<string>>(
                [
                    """--user-data-dir=C:\data\profiles\netflix""",
                    "--remote-debugging-port=9222",
                    "--no-first-run",
                    "--no-default-browser-check",
                    "--autoplay-policy=no-user-gesture-required",
                    "--kiosk",
                    "about:blank",
                ],
                h.Launcher.Starts.Single().Args);
            Assert.Equal<IEnumerable<string>>(
                [
                    "Runtime.addBinding",
                    "Page.enable",
                    "Page.addScriptToEvaluateOnNewDocument",
                    "Browser.getVersion",
                    "Page.navigate",
                    "Runtime.evaluate",
                    "Runtime.evaluate",
                    "Runtime.evaluate",
                ],
                h.Transport.Methods());
            Assert.Equal<IEnumerable<string>>(
                [
                    """StartApp {"cmdId":4,"appId":"netflix"}""",
                    """ScheduleTimer {"cmdId":5,"timerId":1,"owner":"netflix","due":"2026-10-22T12:00:30+00:00"}""",
                    """ActivateWindow {"cmdId":6,"hwnd":4660}""",
                    """UnmuteProcessTree {"cmdId":7,"rootPid":4242}""",
                    """SetInputRouting {"cmdId":8,"mode":"app","appType":"web","pointer":"blocked","epoch":2,"clipHwnd":null,"learnId":null}""",
                    """CancelTimer {"cmdId":9,"timerId":1}""",
                    """SetManagedWindows {"cmdId":10,"oskHwnd":null,"apps":[{"hwnd":4660,"rootPid":4242}],"epoch":1}""",
                    """SendPageBack {"cmdId":11,"appId":"netflix","adoptionPending":false}""",
                    """ScheduleTimer {"cmdId":12,"timerId":2,"owner":"back","due":"2026-10-22T12:00:00.5+00:00"}""",
                    """CancelTimer {"cmdId":13,"timerId":2}""",
                    """SendPagePause {"cmdId":14,"appId":"netflix","adoptionPending":false}""",
                    """ScheduleTimer {"cmdId":15,"timerId":3,"owner":"pause","due":"2026-10-22T12:00:00.5+00:00"}""",
                    """ShowShell {"cmdId":18}""",
                    """SetInputRouting {"cmdId":19,"mode":"shell","appType":null,"pointer":"blocked","epoch":3,"clipHwnd":null,"learnId":null}""",
                    """CancelTimer {"cmdId":20,"timerId":3}""",
                    """MuteProcessTree {"cmdId":16,"rootPid":4242}""",
                    """MinimizeWindow {"cmdId":17,"hwnd":4660}""",
                    """UnmuteProcessTree {"cmdId":21,"rootPid":4242}""",
                    """SendPagePrepareClose {"cmdId":23,"appId":"netflix","appFailed":false,"adoptionPending":false}""",
                    """ScheduleTimer {"cmdId":24,"timerId":4,"owner":"close","due":"2026-10-22T12:00:03+00:00"}""",
                    """ScheduleTimer {"cmdId":25,"timerId":5,"owner":"netflix","due":"2026-10-22T12:00:45+00:00"}""",
                    """StopApp {"cmdId":22,"appId":"netflix"}""",
                    """CancelTimer {"cmdId":26,"timerId":4}""",
                ],
                commands);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Ticket 2.4 (INV-5): the removal of a website tile leaves the start, Home and close of Netflix as they were.
    [Fact]
    public void A_removed_website_leaves_the_commands_of_netflix_as_they_were()
    {
        var site = new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", "https://kino.example");
        var own = new Preferences(UiLanguage.Pl, "Eliza", WizardPreference.Done) { OwnApps = [site] };

        string[] NetflixSession(bool removed)
        {
            var config = new LoadedConfig(
                new AppsConfig([new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222), site]),
                new InputConfig([], []),
                new Settings())
            {
                Preferences = own,
            };
            var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(OrchestratorTestSupport.T0));
            orchestrator.Handle(new OrchestratorStarted());
            if (removed)
            {
                var write = Assert.Single(orchestrator.Handle(new ChangeSetting("s1", new RemoveTile(site.Id))).Commands.OfType<ApplyPreferenceChange>());
                orchestrator.Handle(new PreferencesChanged(write.CmdId, own with { OwnApps = [], RemovedProfiles = [site.Id] }));
            }

            var commands = new List<string>();

            IReadOnlyList<Command> Step(IOrchestratorMessage message)
            {
                var result = orchestrator.Handle(message);
                foreach (var command in result.Commands)
                {
                    // The ids count every command of the run, so the run with the removal has higher ones.
                    var json = JsonSerializer.SerializeToNode(command, command.GetType(), ContractJson.Options)!.AsObject();
                    foreach (var id in (string[])["cmdId", "timerId"])
                    {
                        json.Remove(id);
                    }

                    commands.Add(command.GetType().Name + " " + json.ToJsonString());
                }

                return result.Commands;
            }

            // Start
            Step(new LaunchApp("netflix"));
            Step(new AppWindowAttached("netflix", 0x1234, 4242, Adopted: false));

            // Home, the pause answered by the page
            var pause = Step(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1)).OfType<SendPagePause>().Single();
            Step(new PagePauseAnswered("netflix", pause.CmdId, true, 12.5));

            // Close
            var prepare = Step(new CloseApp("netflix")).OfType<SendPagePrepareClose>().Single();
            Step(new PageCloseReady("netflix", prepare.CmdId));
            Step(new ProcessExited("netflix"));
            return [.. commands];
        }

        var before = NetflixSession(removed: false);

        Assert.Contains(before, command => command.StartsWith("StopApp ", StringComparison.Ordinal));
        Assert.Equal(before, NetflixSession(removed: true));
    }
}
