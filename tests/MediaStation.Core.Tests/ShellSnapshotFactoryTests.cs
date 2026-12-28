using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

public class ShellSnapshotFactoryTests
{
    private static LoadedConfig TwoApps() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new NativeApp("plex", AppCategory.Game, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
        ]),
        new InputConfig([], []),
        new Settings());

    [Fact]
    public void Config_without_errors_becomes_placeholder_with_not_running_apps()
    {
        var result = new ConfigResult(TwoApps(), []);

        var snapshot = ShellSnapshotFactory.FromConfig(result, rev: 7);

        Assert.Equal(7, snapshot.Rev);
        Assert.Equal(ShellScreen.Placeholder, snapshot.Screen);
        Assert.Empty(snapshot.ConfigErrors);
        Assert.Equal(
            [
                new AppSnapshot("netflix", AppCategory.Video, AppLifecycleState.NotRunning, "Netflix", new ImageRef(ImageHost.Icons, "netflix.png"), AppType.Web, null, null, null),
                new AppSnapshot("plex", AppCategory.Game, AppLifecycleState.NotRunning, "Plex", new ImageRef(ImageHost.Icons, "plex.png"), AppType.Native, null, null, null),
            ],
            snapshot.Apps);
        Assert.Null(snapshot.FocusRequest);
    }

    [Fact]
    public void Missing_icon_becomes_null_in_snapshot_and_others_keep_their_file()
    {
        var config = TwoApps() with { MissingIcons = new HashSet<string> { "plex" } };

        var snapshot = ShellSnapshotFactory.FromConfig(new ConfigResult(config, []), rev: 0);

        Assert.Equal(new ImageRef(ImageHost.Icons, "netflix.png"), snapshot.Apps[0].Icon);
        Assert.Null(snapshot.Apps[1].Icon);
        Assert.Equal(AppType.Native, snapshot.Apps[1].Type);
    }

    [Fact]
    public void The_recovery_part_goes_only_with_config_errors()
    {
        var recovery = new ConfigRecoverySnapshot(SettingsLanguage.En, "C:/data/config", ConfigRecoveryAction.Restore, false);

        Assert.Equal(recovery, ShellSnapshotFactory.FromConfig(new ConfigResult(null, [new("apps.json", null, "x")]), 0, recovery).ConfigRecovery);
        Assert.Null(ShellSnapshotFactory.FromConfig(new ConfigResult(TwoApps(), []), 0, recovery).ConfigRecovery);
    }

    [Fact]
    public void Bootstrap_config_error_has_no_apps_and_no_focus()
    {
        ConfigError[] errors = [new("apps.json", null, "brak pliku")];
        var result = new ConfigResult(null, errors);

        var snapshot = ShellSnapshotFactory.FromConfig(result, rev: 0);

        Assert.Equal(0, snapshot.Rev);
        Assert.Equal(ShellScreen.ConfigError, snapshot.Screen);
        Assert.Same(errors, snapshot.ConfigErrors);
        Assert.Empty(snapshot.Apps);
        Assert.Null(snapshot.FocusRequest);
    }

    [Fact]
    public void Config_with_errors_becomes_config_error_with_the_same_list_and_no_apps()
    {
        ConfigError[] errors = [new("apps.json", "$.apps[0].cdpPort", "port poza zakresem")];
        var result = new ConfigResult(null, errors);

        var snapshot = ShellSnapshotFactory.FromConfig(result, rev: 3);

        Assert.Equal(3, snapshot.Rev);
        Assert.Equal(ShellScreen.ConfigError, snapshot.Screen);
        Assert.Same(errors, snapshot.ConfigErrors);
        Assert.Empty(snapshot.Apps);
        Assert.Null(snapshot.FocusRequest);
    }

    // AD-29: a missing Moonlight gives the same first snapshot as the Orchestrator, so no tile shows as ready for a moment.
    [Theory]
    [InlineData(false, true, 0)]
    [InlineData(true, true, 2)]
    // An entry that a person wrote in apps.json stays, also when Moonlight was never here.
    [InlineData(false, false, 1)]
    public void The_first_snapshot_of_a_missing_Moonlight_is_the_one_of_the_Orchestrator(bool seen, bool builtIn, int missing)
    {
        var apps = new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("moonlight-app", AppCategory.Game, "Moonlight", "moonlight.png"),
        ]);
        var config = new LoadedConfig(apps, new InputConfig([], []), new Settings())
        {
            AppsBuiltIn = builtIn,
            MoonlightSeen = seen,
            Computers = seen ? [new MoonlightComputer("host-00000000-0000-4000-8000-000000000001", "TEST-PC-1", true, [])] : [],
            MoonlightProgram = new MoonlightProgramRead(0, MoonlightProgramState.Missing, null, null),
        };

        var first = ShellSnapshotFactory.FromConfig(new ConfigResult(config, []), rev: 0).Apps;
        var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(T0), moonlightCatalog: true, moonlightProgram: true);
        var next = orchestrator.Handle(new OrchestratorStarted()).Snapshot!.Apps;

        static (string, AppLifecycleState, UnavailableReason?)[] Rows(IReadOnlyList<AppSnapshot> rows) =>
            [.. rows.Select(app => (app.AppId, app.State, app.UnavailableReason))];
        Assert.Equal(Rows(next), Rows(first));
        Assert.Equal(missing, first.Count(app => app.UnavailableReason == UnavailableReason.MoonlightMissing));
    }

    [Theory]
    [InlineData(MoonlightProgramState.Found, UnavailableReason.HostMissing)]
    [InlineData(MoonlightProgramState.Missing, UnavailableReason.MoonlightMissing)]
    public void The_first_snapshot_has_each_pinned_game_in_its_place(MoonlightProgramState program, UnavailableReason ofTheLostOne)
    {
        const string host = "host-00000000-0000-4000-8000-000000000001";
        var apps = new AppsConfig([new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222)]);
        var preferences = Preferences.NewInstall with
        {
            PinnedGames =
            [
                new PinnedGame("game-0000000a", host, 1, "TEST-GAME-1"),
                new PinnedGame("game-0000000b", "host-00000000-0000-4000-8000-000000000002", 2, "TEST-GAME-2"),
            ],
            Order = new Dictionary<AppCategory, IReadOnlyList<string>> { [AppCategory.Game] = ["game-0000000b", host, "game-0000000a"] },
        };
        var config = new LoadedConfig(apps, new InputConfig([], []), new Settings())
        {
            Preferences = preferences,
            MoonlightSeen = true,
            Computers = [new MoonlightComputer(host, "TEST-PC-1", true, [new MoonlightGame(1, "TEST-GAME-1")])],
            MoonlightProgram = new MoonlightProgramRead(0, program, null, null),
        };

        var first = ShellSnapshotFactory.FromConfig(new ConfigResult(config, []), rev: 0).Apps;
        var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(T0), moonlightCatalog: true, moonlightProgram: true);
        var next = orchestrator.Handle(new OrchestratorStarted()).Snapshot!.Apps;

        static AppSnapshot[] Games(IReadOnlyList<AppSnapshot> rows) => [.. rows.Where(app => app.Category == AppCategory.Game)];
        Assert.Equal(["game-0000000b", host, "game-0000000a"], Games(first).Select(app => app.AppId));
        Assert.Equal(Games(next).Select(app => (app.AppId, app.State, app.UnavailableReason)), Games(first).Select(app => (app.AppId, app.State, app.UnavailableReason)));
        Assert.Equal(ofTheLostOne, Games(first)[0].UnavailableReason);
    }
}
