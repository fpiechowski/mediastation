using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Wspólne konfiguracje i helpery testów Orchestratora, współdzielone przez <c>Orchestrator*Tests</c>.</summary>
internal static class OrchestratorTestSupport
{
    /// <summary>Punkt startowy zegara testowego; <c>startingTimeout</c> z domyślnych <see cref="Settings"/> to 30 s, a <c>stoppingTimeout</c> — 45 s.</summary>
    internal static readonly DateTimeOffset T0 = new(2026, 10, 22, 12, 0, 0, TimeSpan.Zero);

    internal static LoadedConfig TwoApps() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new NativeApp("plex", AppCategory.Game, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
        ]),
        new InputConfig([], []),
        new Settings());

    internal static CoreOrchestrator Create(TimeProvider? time = null) => new(TwoApps(), time ?? new FakeTimeProvider(T0));

    /// <summary>Config z aplikacją webową i Moonlightem: dwie różne ścieżki hostów dla tej samej adopcji.</summary>
    internal static LoadedConfig WebAndMoonlight() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("moonlight-pc", AppCategory.Game, "Moonlight", "moonlight.png", "192.168.1.10", "Desktop"),
        ]),
        new InputConfig([], []),
        new Settings());

    /// <summary>Config with one app per type: <c>web</c>, <c>moonlight</c> and <c>native</c> (ticket 8.17, tiles without a host).</summary>
    internal static LoadedConfig WebMoonlightAndNative() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("moonlight-pc", AppCategory.Game, "Moonlight", "moonlight.png", "192.168.1.10", "Desktop"),
            new NativeApp("plex", AppCategory.Game, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
        ]),
        new InputConfig([], []),
        new Settings());

    /// <summary>The orchestrator of <paramref name="config"/> with <paramref name="hostedTypes"/> as the set of types that have a host.</summary>
    internal static (CoreOrchestrator Orchestrator, ShellSnapshot Started) StartedWithHosts(LoadedConfig config, IReadOnlySet<AppType> hostedTypes)
    {
        var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(T0), hostedTypes: hostedTypes);
        var started = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        return (orchestrator, started);
    }

    /// <summary>Config z dwiema aplikacjami webowymi i Moonlightem: kolejność <c>apps.json</c> i filtr typu w jednym miejscu.</summary>
    internal static LoadedConfig TwoWebAndMoonlight() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new WebApp("plex-web", AppCategory.Video, "Plex", "plex-web.png", "plex-web", BrowserKind.Edge, 9223),
            new MoonlightApp("moonlight-pc", AppCategory.Game, "Moonlight", "moonlight.png", "192.168.1.10", "Desktop"),
        ]),
        new InputConfig([], []),
        new Settings());

    internal static (CoreOrchestrator Orchestrator, ShellSnapshot Started) StartedWith(LoadedConfig config)
    {
        var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(T0));
        var started = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        return (orchestrator, started);
    }

    internal static (CoreOrchestrator Orchestrator, ShellSnapshot Started) Started(TimeProvider? time = null)
    {
        var orchestrator = Create(time);
        var started = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        return (orchestrator, started);
    }

    /// <summary>
    /// <see cref="SetManagedWindows"/> z zadanym <c>cmdId</c>, własnym <c>epoch</c> i dokładnie podanymi oknami aplikacji
    /// (rekordy porównują tablice po referencji, więc pola sprawdzamy jawnie).
    /// </summary>
    internal static void AssertManaged(
        Command command,
        long cmdId,
        long epoch,
        params (long Hwnd, int RootPid)[] apps)
    {
        var managed = Assert.IsType<SetManagedWindows>(command);
        Assert.Equal(cmdId, managed.CmdId);
        Assert.Equal(epoch, managed.Epoch);
        Assert.Null(managed.OskHwnd);
        Assert.Equal(apps.Select(app => new ManagedWindow(app.Hwnd, app.RootPid)), managed.Apps);
    }

    /// <summary>
    /// A snapshot recorded before ticket 2.5 has no <c>unavailableReason</c>: a snapshot with no reason compares with it after each app loses the field,
    /// which has to be <c>null</c>.
    /// </summary>
    internal static void RemoveNullUnavailableReasons(JsonNode snapshot)
    {
        foreach (var app in snapshot["apps"]!.AsArray().Select(node => node!.AsObject()))
        {
            Assert.True(app.ContainsKey("unavailableReason"));
            Assert.Null(app["unavailableReason"]);
            app.Remove("unavailableReason");
        }
    }

    /// <summary>
    /// A snapshot recorded before ticket 3.2 has no computers: a snapshot of a home without them compares with it after it loses the two new members, which
    /// have to be empty. Without pinned games the members of ticket 3.9 are empty too.
    /// </summary>
    internal static void RemoveEmptyComputerMembers(JsonNode snapshot)
    {
        var root = snapshot.AsObject();
        Assert.False(root["computersUnreadable"]!.GetValue<bool>());
        root.Remove("computersUnreadable");
        foreach (var app in root["apps"]!.AsArray().Select(node => node!.AsObject()))
        {
            Assert.True(app.ContainsKey("computer"));
            Assert.Null(app["computer"]);
            app.Remove("computer");
            foreach (var member in (string[])["otherGameTitle", "pinnedGame"])
            {
                Assert.True(app.ContainsKey(member));
                Assert.Null(app[member]);
                app.Remove(member);
            }
        }
    }

    /// <summary>A snapshot recorded before ticket 4.4 has no recovery part: a home compares with it after it loses the new member, which has to be null.</summary>
    internal static void RemoveNullConfigRecovery(JsonNode snapshot)
    {
        var root = snapshot.AsObject();
        Assert.True(root.ContainsKey("configRecovery"));
        Assert.Null(root["configRecovery"]);
        root.Remove("configRecovery");
    }

    /// <summary>A snapshot recorded before ticket 2.6 has the file name of an icon; each one is now an image of the <c>icons</c> host (AD-26).</summary>
    internal static void IconsAsImageRefs(JsonNode snapshot)
    {
        foreach (var app in snapshot["apps"]!.AsArray().Select(node => node!.AsObject()))
        {
            if (app["icon"]?.GetValue<string>() is { } file)
            {
                app["icon"] = new JsonObject { ["host"] = "icons", ["file"] = file };
            }
        }
    }

    internal static AppLifecycleState StateOf(ShellSnapshot snapshot, string appId) =>
        Assert.Single(snapshot.Apps, app => app.AppId == appId).State;

    /// <summary>Aplikacja w <c>Foreground</c> z zapamiętanym <c>hwnd</c>: <c>LaunchApp</c> i <c>AppWindowAttached</c>.</summary>
    internal static ShellSnapshot Foreground(CoreOrchestrator orchestrator, string appId, long hwnd = 0x1A2B)
    {
        orchestrator.Handle(new LaunchApp(appId));
        return Assert.IsType<ShellSnapshot>(orchestrator.Handle(new AppWindowAttached(appId, hwnd, 4321, Adopted: false)).Snapshot);
    }

    /// <summary>Aplikacja w <c>Background</c>: <see cref="Foreground"/>, Home i, dla aplikacji <c>web</c>, wynik <c>pause</c> strony, więc nic już nie czeka.</summary>
    internal static ShellSnapshot Background(CoreOrchestrator orchestrator, string appId, long hwnd = 0x1A2B)
    {
        Foreground(orchestrator, appId, hwnd);
        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        ConfirmPause(orchestrator, home);
        return Assert.IsType<ShellSnapshot>(home.Snapshot);
    }

    /// <summary>Strona potwierdza <see cref="SendPagePause"/> z kroku, jeśli w nim był; zwraca krok z resztą opuszczenia.</summary>
    internal static OrchestratorResult ConfirmPause(CoreOrchestrator orchestrator, OrchestratorResult step) =>
        step.Commands.OfType<SendPagePause>().SingleOrDefault() is { } pause
            ? orchestrator.Handle(new PagePauseAnswered(pause.AppId, pause.CmdId, true, 1))
            : OrchestratorResult.None;

    /// <summary>Strona odpowiada <c>closeReady</c> na <see cref="SendPagePrepareClose"/> z kroku, jeśli w nim był; zwraca krok ze <see cref="StopApp"/>.</summary>
    internal static OrchestratorResult ConfirmClose(CoreOrchestrator orchestrator, OrchestratorResult step) =>
        step.Commands.OfType<SendPagePrepareClose>().SingleOrDefault() is { } prepare
            ? orchestrator.Handle(new PageCloseReady(prepare.AppId, prepare.CmdId))
            : OrchestratorResult.None;
}
