using System.Globalization;
using MediaStation.App.Hosts;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>
/// Choice of the host per <see cref="AppType"/>: <c>web</c> always the BrowserHost, <c>moonlight</c> always MoonlightHost (ticket 10.3), <c>native</c> always
/// NativeAppHost; no environment variable changes it (the dev harness is gone). DW-282: the Orchestrator's hosted set and the host map come from one function.
/// </summary>
public class HostSelectionTests
{
    [Fact]
    public void Web_gets_the_browser_host() =>
        Assert.Equal(HostChoice.Browser, HostSelection.For(AppType.Web));

    [Fact]
    public void A_website_gets_the_browser_host() =>
        Assert.Equal(HostChoice.Browser, HostSelection.For(AppType.Website));

    [Fact]
    public void The_browser_host_gets_the_web_apps_and_the_website_tiles()
    {
        var config = new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("pc", AppCategory.Game, "PC", "pc.png"),
            new NativeApp("plex", AppCategory.Game, "Plex", "plex.png", "C:/Plex/Plex.exe"),
            new WebsiteApp("site-0a1b2c3d", AppCategory.Video, "Kino", "https://kino.example/"),
        ]);

        Assert.Equal(["netflix", "site-0a1b2c3d"], HostSelection.BrowserApps(config).Select(app => app.Id));
    }

    // Ticket 2.2: the manifests of the built-in services, for the question about a built-in tile; a bad one is a warn and no question.
    [Theory]
    [InlineData(null, "missing")]
    [InlineData("{", null)]
    public void A_service_without_a_good_manifest_is_a_warn_and_gives_no_manifest(string? manifest, string? reason)
    {
        var log = new RecordingLog();
        var config = new AppsConfig([new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222)]);
        var asked = new List<string>();

        var manifests = HostSelection.ReadServiceManifests(
            config,
            "page",
            file =>
            {
                asked.Add(file);
                return manifest;
            },
            log);

        Assert.Empty(manifests);
        Assert.Equal([Path.Combine("page", "drivers", "netflix", "manifest.json")], asked);
        var warn = Assert.Single(log.Entries);
        Assert.Equal(("driverManifestUnreadable", "netflix"), (warn.Msg, warn.Data!["service"]));
        if (reason is not null)
        {
            Assert.Equal(reason, warn.Data["reason"]);
        }
    }

    [Fact]
    public void Moonlight_gets_its_production_host() =>
        Assert.Equal(HostChoice.Moonlight, HostSelection.For(AppType.Moonlight));

    [Fact]
    public void Native_gets_the_native_host() =>
        Assert.Equal(HostChoice.Native, HostSelection.For(AppType.Native));

    [Fact]
    public void Every_app_type_has_a_host() =>
        Assert.DoesNotContain(Enum.GetValues<AppType>(), type => HostSelection.For(type) == HostChoice.Missing);

    [Fact]
    public void Hosted_types_are_the_types_with_a_host_by_the_same_function()
    {
        var expected = Enum.GetValues<AppType>().Where(type => HostSelection.For(type) != HostChoice.Missing).Order();

        Assert.Equal(expected, HostSelection.HostedTypes().Order());
        Assert.Equal([AppType.Web, AppType.Moonlight, AppType.Native, AppType.Website], HostSelection.HostedTypes().Order());
    }

    [Fact]
    public void Hosted_types_match_the_types_the_host_map_gives_a_real_host()
    {
        var map = new FactoryCalls().Build();

        Assert.Equal(
            map.Where(pair => pair.Value != "missing").Select(pair => pair.Key).Order(),
            HostSelection.HostedTypes().Order());
    }

    [Fact]
    public void Build_maps_every_type_to_its_factory_and_calls_each_factory_once()
    {
        var calls = new FactoryCalls();

        var hosts = calls.Build();

        Assert.Equal(Enum.GetValues<AppType>().Order(), hosts.Keys.Order());
        Assert.Equal("browser", hosts[AppType.Web]);
        Assert.Equal("moonlight", hosts[AppType.Moonlight]);
        Assert.Equal("native", hosts[AppType.Native]);
        // One browser host for web and website (AD-31), so the factory runs once.
        Assert.Equal("browser", hosts[AppType.Website]);
        Assert.Equal((1, 1, 1, 0), (calls.Browser, calls.Moonlight, calls.Native, calls.Missing));
    }

    /// <summary>DW-282, behaviour and not source text: the Orchestrator of the production factory starts a tile of every type with a host.</summary>
    [Theory]
    [InlineData("netflix")]
    [InlineData("moonlight-pc")]
    [InlineData("plex")]
    public void The_production_orchestrator_starts_a_tile_of_every_hosted_type(string appId)
    {
        var orchestrator = HostSelection.CreateOrchestrator(WebMoonlightAndNative(), new FakeTimeProvider(T0), foregroundLookup: null);
        Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);

        var result = orchestrator.Handle(new LaunchApp(appId));

        Assert.Contains(result.Commands, command => command is StartApp start && start.AppId == appId);
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), appId));
    }

    /// <summary>Ticket 11.13 review: the production factory hands <c>updateChecks</c> to the Orchestrator, so the start check and the daily timer exist only when it is on.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_production_orchestrator_passes_the_update_checks_flag_on(bool updateChecks)
    {
        var orchestrator = HostSelection.CreateOrchestrator(WebMoonlightAndNative(), new FakeTimeProvider(T0), foregroundLookup: null, updateChecks);

        var started = orchestrator.Handle(new OrchestratorStarted());

        Assert.Equal(updateChecks, started.Commands.Contains(new CheckForUpdate(0)));
        Assert.Equal(updateChecks, started.Commands.OfType<ScheduleTimer>().Any(timer => timer.TimerId == UpdateCheckPolicy.TimerId));
    }

    /// <summary>Ticket 2.5 (AD-31): the production factory always turns the availability checks on.</summary>
    [Fact]
    public void The_production_orchestrator_checks_availability_at_the_start()
    {
        var orchestrator = HostSelection.CreateOrchestrator(WebMoonlightAndNative(), new FakeTimeProvider(T0), foregroundLookup: null);

        var started = orchestrator.Handle(new OrchestratorStarted());

        Assert.Contains(new CheckAvailability(0), started.Commands);
        Assert.Contains(started.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId == AvailabilityPolicy.TimerId);
    }

    /// <summary>AD-29: the production factory always turns the catalog of the Moonlight computers on.</summary>
    [Fact]
    public void The_production_orchestrator_reads_the_store_of_Moonlight_at_the_start()
    {
        var orchestrator = HostSelection.CreateOrchestrator(WebMoonlightAndNative(), new FakeTimeProvider(T0), foregroundLookup: null);

        var started = orchestrator.Handle(new OrchestratorStarted());

        Assert.Single(started.Commands.OfType<ReadMoonlightStore>());
    }

    /// <summary>E01-REQ-13 (ticket 1.8): the production factory hands the hour format of Windows to the Orchestrator.</summary>
    [Fact]
    public void The_production_orchestrator_passes_the_hour_format_of_Windows_on()
    {
        var orchestrator = HostSelection.CreateOrchestrator(WebMoonlightAndNative(), new FakeTimeProvider(T0), foregroundLookup: null, clock: ClockFormat.H12);

        Assert.Equal(ClockFormat.H12, orchestrator.Handle(new OrchestratorStarted()).Settings!.Clock);
    }

    /// <summary>AD-26: with the choice <c>auto</c>, the language of the settings comes from the display language of Windows.</summary>
    [Theory]
    [InlineData("pl-PL", SettingsLanguage.Pl)]
    [InlineData("en-US", SettingsLanguage.En)]
    public void The_production_orchestrator_passes_the_language_of_Windows_on(string windows, SettingsLanguage expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(windows);
        try
        {
            var config = WebMoonlightAndNative() with { Preferences = new Preferences(UiLanguage.Auto, "Ola", WizardPreference.Done) };
            var orchestrator = HostSelection.CreateOrchestrator(config, new FakeTimeProvider(T0), foregroundLookup: null);

            Assert.Equal(expected, orchestrator.Handle(new OrchestratorStarted()).Settings!.Language);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>Ticket 11.13 review: the release build is not a dev-server build, so the gate of the Updater can open (a swapped <c>#if</c> would switch it off for good).</summary>
    [Fact]
    public void The_test_build_is_not_a_dev_server_build()
    {
        Assert.False(MediaStation.App.Shell.ShellOrigin.IsDevServer);
        Assert.Equal("https", MediaStation.App.Shell.ShellOrigin.Uri.Scheme);
    }

    /// <summary>The dev harness variable is no longer read by the product, so the host choice is the same with it set and without it.</summary>
    [Fact]
    public void No_source_file_of_the_app_reads_the_dev_harness_variable()
    {
        var root = FindRepositoryRoot();
        var offenders = Directory.EnumerateFiles(Path.Combine(root, "src", "MediaStation.App"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => File.ReadAllText(path).Contains("MEDIASTATION_DEV_HARNESS", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(offenders);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MediaStation.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("MediaStation.slnx not found above the test output");
    }

    private sealed class FactoryCalls
    {
        public int Browser { get; private set; }

        public int Moonlight { get; private set; }

        public int Native { get; private set; }

        public int Missing { get; private set; }

        public IReadOnlyDictionary<AppType, string> Build() =>
            HostSelection.BuildHosts(
                () =>
                {
                    Browser++;
                    return "browser";
                },
                () =>
                {
                    Moonlight++;
                    return "moonlight";
                },
                () =>
                {
                    Native++;
                    return "native";
                },
                () =>
                {
                    Missing++;
                    return "missing";
                });
    }

    // AD-29: the production Orchestrator searches the Moonlight program at its start.
    [Fact]
    public void The_production_orchestrator_searches_the_moonlight_program()
    {
        var orchestrator = HostSelection.CreateOrchestrator(WebMoonlightAndNative(), new FakeTimeProvider(T0), foregroundLookup: null);

        Assert.Single(orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<FindMoonlightProgram>());
    }
}
