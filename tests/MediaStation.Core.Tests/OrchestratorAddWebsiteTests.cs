using System.Text.Json;
using MediaStation.App.Hosts;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.2: a website tile added and changed in the settings, without a restart (E02-REQ-01..03, E02-REQ-12; AD-25..AD-27, AD-31).</summary>
public sealed class OrchestratorAddWebsiteTests
{
    private const string Url = "https://kino.example/start";

    private static readonly Preferences Named = new(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null));

    private sealed class Lookup : IForegroundLookup
    {
        public long ShellHwnd => 0x1111;

        public long OskHwnd => 0x7777;
    }

    private static LoadedConfig Config(Preferences? preferences = null) => new(
        // The own tiles of the file, as ConfigLoader adds them to apps.json.
        AppRegistry.Compose(new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new NativeApp("plex", AppCategory.Video, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
        ]), preferences?.OwnApps ?? []).Registry,
        new InputConfig([], []),
        new Settings())
    {
        Preferences = preferences ?? Named,
    };

    private static CoreOrchestrator Start(
        Preferences? preferences = null,
        IReadOnlyDictionary<string, DriverManifest>? manifests = null,
        params string[] ids)
    {
        var next = new Queue<string>(ids.Length > 0 ? ids : ["site-00000001", "site-00000002"]);
        var orchestrator = new CoreOrchestrator(
            Config(preferences), new FakeTimeProvider(T0), new Lookup(), windowsLanguage: "pl-PL", manifests: manifests, newSiteId: next.Dequeue);
        orchestrator.Handle(new OrchestratorStarted());
        return orchestrator;
    }

    private static OrchestratorResult Change(CoreOrchestrator orchestrator, SettingChange change, string changeId = "s1") =>
        orchestrator.Handle(new ChangeSetting(changeId, change));

    /// <summary>The answer of <c>PreferencesStore</c> to the write of <paramref name="step"/>: the file as it is after the change.</summary>
    private static OrchestratorResult Stored(CoreOrchestrator orchestrator, OrchestratorResult step, Preferences previous)
    {
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        var changed = write.Change switch
        {
            OwnWebsitePreference site => previous with { OwnApps = [.. previous.OwnApps, new WebsiteApp(site.AppId, site.Category, site.Title, site.Url)] },
            WebsiteUrlPreference site => previous with { OwnApps = [.. previous.OwnApps.Select(app => app is WebsiteApp own && own.Id == site.AppId ? own with { Url = site.Url } : app)] },
            var other => throw new InvalidOperationException(other.GetType().Name),
        };
        return orchestrator.Handle(new PreferencesChanged(write.CmdId, changed));
    }

    [Fact]
    public void The_start_gives_the_hosts_the_registry_before_the_first_command_for_an_app()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Audio, "Radio", "https://radio.example")] };
        var orchestrator = new CoreOrchestrator(Config(own), new FakeTimeProvider(T0), windowsLanguage: "pl-PL");

        var commands = orchestrator.Handle(new OrchestratorStarted()).Commands;

        var registry = Assert.Single(commands.OfType<SetAppRegistry>());
        Assert.Equal(["netflix", "plex", "site-0000abcd"], registry.Entries.Select(entry => entry.Id));
        Assert.True(commands.ToList().IndexOf(registry) < commands.ToList().FindIndex(command => command is ProbeExisting));
    }

    [Fact]
    public void A_config_error_screen_gets_no_registry()
    {
        var orchestrator = new CoreOrchestrator(Config(), new FakeTimeProvider(T0), configErrors: [new ConfigError("apps.json", "$", "bad")]);

        Assert.Empty(orchestrator.Handle(new OrchestratorStarted()).Commands.OfType<SetAppRegistry>());
    }

    [Fact]
    public void A_new_page_is_written_and_then_known_to_the_hosts_and_the_screens()
    {
        var orchestrator = Start();

        var step = Change(orchestrator, new AddWebsite(" kino.example/start ", "", AppCategory.Audio));

        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        var change = Assert.IsType<OwnWebsitePreference>(write.Change);
        Assert.Equal(new OwnWebsitePreference("site-00000001", AppCategory.Audio, "kino.example", Url) { Order = change.Order }, change);

        // Ticket 3.9 (DW-619): the write names the tiles of the tab, so the new one stands after them.
        Assert.NotNull(change.Order);
        Assert.DoesNotContain("site-00000001", change.Order);
        Assert.Empty(step.SettingResults);
        Assert.Null(step.Snapshot);

        var stored = Stored(orchestrator, step, Named);

        var registry = Assert.IsType<SetAppRegistry>(stored.Commands[0]);
        Assert.Equal(new WebsiteApp("site-00000001", AppCategory.Audio, "kino.example", Url), registry.Entries[^1]);
        Assert.Equal([.. change.Order, "site-00000001"], stored.Snapshot!.Apps.Where(app => app.Category == AppCategory.Audio).Select(app => app.AppId));
        var app = stored.Snapshot!.Apps.Single(app => app.AppId == "site-00000001");
        Assert.Equal((AppType.Website, AppCategory.Audio, "kino.example", AppLifecycleState.NotRunning), (app.Type, app.Category, app.Title, app.State));
        var tile = stored.Settings!.Tiles.Single(tile => tile.AppId == "site-00000001");
        Assert.Equal((SettingsTileKind.Website, Url, false), (tile.Kind, tile.Url, tile.Hidden));
        Assert.All(stored.Settings.Tiles.Where(tile => tile.AppId != "site-00000001"), tile => Assert.Null(tile.Url));
        var answer = Assert.Single(stored.SettingResults);
        Assert.Equal(("s1", true), (answer.ChangeId, answer.Ok));
        Assert.Equal("site-00000001", answer.Args!["appId"]);
        // The new tile starts without a restart of MediaStation.
        Assert.Contains(orchestrator.Handle(new LaunchApp("site-00000001")).Commands, command => command is StartApp { AppId: "site-00000001" });
    }

    [Fact]
    public void A_new_page_goes_to_the_end_of_a_tab_with_an_order_of_the_user()
    {
        var ordered = Named with { Order = new Dictionary<AppCategory, IReadOnlyList<string>> { [AppCategory.Video] = ["plex", "netflix"] } };
        var orchestrator = Start(ordered);

        var stored = Stored(orchestrator, Change(orchestrator, new AddWebsite("kino.example", "Kino", AppCategory.Video)), ordered);

        Assert.Equal(["plex", "netflix", "site-00000001"], stored.Snapshot!.Apps.Select(app => app.AppId));
        Assert.Equal(["plex", "netflix", "site-00000001"], stored.Settings!.Tiles.Select(tile => tile.AppId));
    }

    // While a write of the address runs, the value on disk is not yet known, so the old address is written too.
    [Fact]
    public void The_old_address_during_a_write_is_written_again()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);
        Change(orchestrator, new SetWebsiteUrl("site-0000abcd", "nowe.example"));

        var back = Change(orchestrator, new SetWebsiteUrl("site-0000abcd", Url), "s2");

        Assert.Equal(new WebsiteUrlPreference("site-0000abcd", Url), Assert.Single(back.Commands.OfType<ApplyPreferenceChange>()).Change);
        Assert.Empty(back.SettingResults);
    }

    // The app builds its Orchestrator here; without the manifests no address would name a built-in tile (E02-REQ-03).
    [Fact]
    public void The_orchestrator_of_the_app_gets_the_manifests_of_the_services()
    {
        var orchestrator = HostSelection.CreateOrchestrator(Config(), new FakeTimeProvider(T0), new Lookup(), manifests: RepositoryManifests());
        orchestrator.Handle(new OrchestratorStarted());
        var show = Assert.Single(orchestrator.Handle(new OpenTextField(OskTextField.SiteAddress)).Commands.OfType<ShowOsk>());

        var accepted = Commit(orchestrator, show.ShowId, "netflix.com", "s1");

        Assert.Equal("netflix", Assert.Single(accepted.TextMessages.OfType<TextResult>()).KnownService);
    }

    [Fact]
    public void A_name_field_takes_its_length_from_Core_and_not_from_the_intent()
    {
        var opened = Start().Handle(new OpenTextField(OskTextField.UserName, null, 12));

        Assert.Equal(OskTarget.Shell(OskTextField.UserName, "Eliza".Length), Assert.Single(opened.Commands.OfType<ShowOsk>()).Target);
    }

    [Fact]
    public void The_name_of_the_user_is_kept_and_a_taken_id_is_drawn_again()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Radio", "https://radio.example")] };
        var orchestrator = Start(own, null, "site-0000abcd", "netflix", "site-00000009");

        var step = Change(orchestrator, new AddWebsite("http://kino.example", "  Kino  ", AppCategory.Game));

        var change = Assert.IsType<OwnWebsitePreference>(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()).Change);
        Assert.Equal(new OwnWebsitePreference("site-00000009", AppCategory.Game, "Kino", "http://kino.example") { Order = change.Order }, change);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_name_gives_the_name_from_the_address(string title)
    {
        var step = Change(Start(), new AddWebsite("kino.example", title, AppCategory.Video));

        Assert.Equal("kino.example", Assert.IsType<OwnWebsitePreference>(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()).Change).Title);
    }

    [Theory]
    [InlineData("kino example", "", SettingErrorCode.InvalidAddress)]
    [InlineData("ftp://kino.example", "", SettingErrorCode.InvalidAddress)]
    [InlineData("kino.example", "01234567890123456789012345678901234567890", SettingErrorCode.TextTooLong)]
    public void A_page_that_cannot_be_written_gives_an_error_and_no_command(string url, string title, SettingErrorCode error)
    {
        var result = Change(Start(), new AddWebsite(url, title, AppCategory.Video));

        Assert.Empty(result.Commands);
        var answer = Assert.Single(result.SettingResults);
        Assert.Equal((false, error), (answer.Ok, answer.ErrorCode));
    }

    [Fact]
    public void A_failed_write_adds_no_tile()
    {
        var orchestrator = Start();
        var step = Change(orchestrator, new AddWebsite("kino.example", "Kino", AppCategory.Video));
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());

        var failed = orchestrator.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        Assert.Equal(SettingErrorCode.PreferencesWriteFailed, Assert.Single(failed.SettingResults).ErrorCode);
        Assert.Null(Assert.Single(failed.SettingResults).Args);
        Assert.Empty(failed.Commands.OfType<SetAppRegistry>());
    }

    [Fact]
    public void The_address_of_an_own_page_changes_without_a_restart()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);

        var step = Change(orchestrator, new SetWebsiteUrl("site-0000abcd", "nowe.example"));

        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(new WebsiteUrlPreference("site-0000abcd", "https://nowe.example"), write.Change);

        var stored = Stored(orchestrator, step, own);

        var registry = Assert.IsType<SetAppRegistry>(stored.Commands[0]);
        Assert.Equal("https://nowe.example", Assert.IsType<WebsiteApp>(registry.Entries.Single(entry => entry.Id == "site-0000abcd")).Url);
        Assert.Equal("https://nowe.example", stored.Settings!.Tiles.Single(tile => tile.AppId == "site-0000abcd").Url);
        var answer = Assert.Single(stored.SettingResults);
        Assert.True(answer.Ok);
        Assert.Null(answer.Args);
    }

    [Theory]
    [InlineData("netflix", "kino.example", SettingErrorCode.UnknownTile)]
    [InlineData("site-ffffffff", "kino.example", SettingErrorCode.UnknownTile)]
    [InlineData("site-0000abcd", "kino example", SettingErrorCode.InvalidAddress)]
    [InlineData("site-0000abcd", Url, null)]
    public void An_address_change_that_writes_nothing_answers_at_once(string appId, string url, SettingErrorCode? error)
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };

        var result = Change(Start(own), new SetWebsiteUrl(appId, url));

        Assert.Empty(result.Commands);
        var answer = Assert.Single(result.SettingResults);
        Assert.Equal((error is null, error), (answer.Ok, answer.ErrorCode));
    }

    // INV-5: a page of the user does not change what the built-in service does.
    [Fact]
    public void Netflix_gets_the_same_commands_before_and_after_a_new_page()
    {
        static List<string> Run(CoreOrchestrator orchestrator)
        {
            List<OrchestratorResult> steps =
            [
                orchestrator.Handle(new LaunchApp("netflix")),
                orchestrator.Handle(new AppWindowAttached("netflix", 0x2222, 100, Adopted: false)),
                orchestrator.Handle(new ForegroundChanged(0x2222, 100)),
                orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1)),
                orchestrator.Handle(new ForegroundChanged(0x1111, 1)),
                orchestrator.Handle(new CloseApp("netflix")),
                orchestrator.Handle(new ProcessExited("netflix")),
            ];
            // The command ids move with the write of the page; nothing else may move.
            return [.. steps.SelectMany(step => step.Commands).Select(command => command.GetType().Name + " " + JsonSerializer.Serialize(command with { CmdId = 0 }, command.GetType()))];
        }

        var before = Run(Start());
        var orchestrator = Start();
        Stored(orchestrator, Change(orchestrator, new AddWebsite("kino.example", "Kino", AppCategory.Video)), Named);

        var after = Run(orchestrator);

        Assert.Contains(before, command => command.StartsWith("StartApp ", StringComparison.Ordinal));
        Assert.Contains(before, command => command.StartsWith("SendPagePrepareClose ", StringComparison.Ordinal));
        Assert.Equal(before, after);
    }

    [Fact]
    public void The_address_field_only_checks_the_address_and_gives_the_name_of_the_page()
    {
        var orchestrator = Start(manifests: RepositoryManifests());

        var opened = orchestrator.Handle(new OpenTextField(OskTextField.SiteAddress, null, Length: 11));
        var show = Assert.Single(opened.Commands.OfType<ShowOsk>());
        Assert.Equal(OskTarget.Shell(OskTextField.SiteAddress, 11), show.Target);

        var refused = Commit(orchestrator, show.ShowId, "kino example", "s1");
        Assert.Equal(new TextResult(show.ShowId, false, SettingErrorCode.InvalidAddress), Assert.Single(refused.TextMessages.OfType<TextResult>()));
        Assert.Empty(refused.TextMessages.OfType<TextClose>());

        var accepted = Commit(orchestrator, show.ShowId, "www.netflix.com/browse", "s2");
        Assert.Equal(
            new TextResult(show.ShowId, true, null, "https://www.netflix.com/browse", "www.netflix.com", "netflix"),
            Assert.Single(accepted.TextMessages.OfType<TextResult>()));
        Assert.Equal(TextCloseReason.Accepted, Assert.Single(accepted.TextMessages.OfType<TextClose>()).Reason);
        Assert.Empty(accepted.Commands.OfType<ApplyPreferenceChange>());
    }

    [Fact]
    public void The_name_of_a_new_page_is_checked_and_not_written()
    {
        var orchestrator = Start();
        var show = Assert.Single(orchestrator.Handle(new OpenTextField(OskTextField.TileTitle, null, Length: 4)).Commands.OfType<ShowOsk>());

        var accepted = Commit(orchestrator, show.ShowId, "Kino", "s1", OskTextField.TileTitle);

        Assert.True(Assert.Single(accepted.TextMessages.OfType<TextResult>()).Ok);
        Assert.Empty(accepted.Commands.OfType<ApplyPreferenceChange>());
    }

    private static OrchestratorResult Commit(CoreOrchestrator orchestrator, long showId, string value, string changeId, OskTextField field = OskTextField.SiteAddress)
    {
        var finishing = orchestrator.Handle(new OskCloseRequested(showId, OskCloseKey.Done));
        Assert.Contains(finishing.TextMessages, message => message is TextFinish);
        return orchestrator.Handle(new CommitText(showId, changeId, field, value));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(40, true)]
    [InlineData(41, false)]
    public void The_name_of_a_new_page_has_at_most_40_elements(int length, bool accepted)
    {
        var orchestrator = Start();
        var show = Assert.Single(orchestrator.Handle(new OpenTextField(OskTextField.TileTitle)).Commands.OfType<ShowOsk>());

        var committed = Commit(orchestrator, show.ShowId, new string('a', length), "s1", OskTextField.TileTitle);

        var answer = Assert.Single(committed.TextMessages.OfType<TextResult>());
        Assert.Equal((accepted, accepted ? (SettingErrorCode?)null : SettingErrorCode.TextTooLong), (answer.Ok, answer.ErrorCode));
        Assert.Equal(accepted ? 1 : 0, committed.TextMessages.OfType<TextClose>().Count());
        Assert.Empty(committed.Commands.OfType<ApplyPreferenceChange>());
    }

    [Theory]
    [InlineData(12, 12)]
    [InlineData(null, 0)]
    [InlineData(-1, 0)]
    public void A_field_of_a_new_page_takes_its_length_from_the_intent(int? sent, int length)
    {
        var opened = Start().Handle(new OpenTextField(OskTextField.SiteAddress, null, sent));

        Assert.Equal(OskTarget.Shell(OskTextField.SiteAddress, length), Assert.Single(opened.Commands.OfType<ShowOsk>()).Target);
    }

    [Fact]
    public void The_address_of_an_own_page_takes_its_length_from_Core_and_its_answer_goes_back_without_a_write()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);

        var show = Assert.Single(orchestrator.Handle(new OpenTextField(OskTextField.SiteAddress, "site-0000abcd", 3)).Commands.OfType<ShowOsk>());
        Assert.Equal(OskTarget.Shell(OskTextField.SiteAddress, Url.Length), show.Target);

        var finishing = orchestrator.Handle(new OskCloseRequested(show.ShowId, OskCloseKey.Done));
        Assert.Contains(finishing.TextMessages, message => message is TextFinish);
        var accepted = orchestrator.Handle(new CommitText(show.ShowId, "s1", OskTextField.SiteAddress, "nowe.example", "site-0000abcd"));

        Assert.Equal("https://nowe.example", Assert.Single(accepted.TextMessages.OfType<TextResult>()).Url);
        Assert.Empty(accepted.Commands.OfType<ApplyPreferenceChange>());
    }

    [Theory]
    [InlineData(OskTextField.SiteAddress, "site-ffffffff")]
    [InlineData(OskTextField.TileTitle, "site-ffffffff")]
    public void A_field_of_a_tile_that_is_not_there_is_ignored(OskTextField field, string appId)
    {
        var result = Start().Handle(new OpenTextField(field, appId));

        Assert.Empty(result.Commands);
        Assert.Equal("unknownApp", result.IgnoredIntent!.Reason);
    }

    // A running page keeps its window; the new address is for its next start (E02-REQ-12).
    [Fact]
    public void A_new_address_leaves_a_running_page_running()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);
        orchestrator.Handle(new LaunchApp("site-0000abcd"));
        orchestrator.Handle(new AppWindowAttached("site-0000abcd", 0x2222, 100, Adopted: false));

        var stored = Stored(orchestrator, Change(orchestrator, new SetWebsiteUrl("site-0000abcd", "nowe.example")), own);

        Assert.DoesNotContain(stored.Commands, command => command is StopApp or StartApp);
        Assert.Equal(AppLifecycleState.Foreground, stored.Snapshot!.Apps.Single(app => app.AppId == "site-0000abcd").State);
    }

    [Fact]
    public void A_failed_write_of_an_address_keeps_the_old_one()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);
        var write = Assert.Single(Change(orchestrator, new SetWebsiteUrl("site-0000abcd", "nowe.example")).Commands.OfType<ApplyPreferenceChange>());

        var failed = orchestrator.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        Assert.Equal(SettingErrorCode.PreferencesWriteFailed, Assert.Single(failed.SettingResults).ErrorCode);
        Assert.Empty(failed.Commands.OfType<SetAppRegistry>());
        // The old address is still the value: the same one answers with no write.
        Assert.Empty(Change(orchestrator, new SetWebsiteUrl("site-0000abcd", Url), "s2").Commands);
    }

    // A person can edit preferences.json while the app runs, and each write reads the file again (AD-24, AD-25).
    [Fact]
    public void An_entry_removed_by_hand_keeps_its_tile_until_the_next_start_also_in_the_next_registry()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);
        var step = Change(orchestrator, new SetTileHidden("plex", true));

        var stored = orchestrator.Handle(new PreferencesChanged(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()).CmdId, Named));

        Assert.Empty(stored.Commands.OfType<SetAppRegistry>());
        Assert.Contains(orchestrator.Handle(new LaunchApp("site-0000abcd")).Commands, command => command is StartApp { AppId: "site-0000abcd" });

        var added = Stored(orchestrator, Change(orchestrator, new AddWebsite("nowe.example", "", AppCategory.Video), "s2"), Named);

        Assert.Equal(["netflix", "plex", "site-0000abcd", "site-00000001"], Assert.IsType<SetAppRegistry>(added.Commands[0]).Entries.Select(entry => entry.Id));
    }

    [Fact]
    public void A_name_and_a_tab_changed_by_hand_reach_the_hosts_and_the_screens_with_the_next_write()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);
        var step = Change(orchestrator, new SetTileHidden("plex", true));
        var edited = new WebsiteApp("site-0000abcd", AppCategory.Audio, "Radio", Url);

        var stored = orchestrator.Handle(new PreferencesChanged(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()).CmdId, Named with { OwnApps = [edited] }));

        Assert.Equal(edited, Assert.IsType<SetAppRegistry>(stored.Commands[0]).Entries[^1]);
        var app = stored.Snapshot!.Apps.Single(app => app.AppId == "site-0000abcd");
        Assert.Equal((AppCategory.Audio, "Radio"), (app.Category, app.Title));
        var tile = stored.Settings!.Tiles.Single(tile => tile.AppId == "site-0000abcd");
        Assert.Equal((AppCategory.Audio, "Radio"), (tile.Category, tile.Title));
    }

    // The write went through, but the file has no entry to hold the change, so "saved" would not be true.
    [Fact]
    public void A_change_that_the_file_does_not_hold_after_the_write_is_no_success()
    {
        var own = Named with { OwnApps = [new WebsiteApp("site-0000abcd", AppCategory.Video, "Kino", Url)] };
        var orchestrator = Start(own);
        var address = Assert.Single(Change(orchestrator, new SetWebsiteUrl("site-0000abcd", "nowe.example")).Commands.OfType<ApplyPreferenceChange>());
        var page = Assert.Single(Change(orchestrator, new AddWebsite("nowe.example", "", AppCategory.Video), "s2").Commands.OfType<ApplyPreferenceChange>());

        var moved = Assert.Single(orchestrator.Handle(new PreferencesChanged(address.CmdId, Named)).SettingResults);
        var added = Assert.Single(orchestrator.Handle(new PreferencesChanged(page.CmdId, Named)).SettingResults);

        Assert.Equal(new SettingResult("s1", false, SettingErrorCode.UnknownTile, null), moved);
        Assert.Equal(new SettingResult("s2", false, SettingErrorCode.PreferencesWriteFailed, null), added);
    }

    [Theory]
    [InlineData("https://netflix.com", "netflix")]
    [InlineData("https://www.netflix.com/title/1", "netflix")]
    [InlineData("http://netflix.com", "netflix")]
    [InlineData("HTTP://www.netflix.com/browse", "netflix")]
    [InlineData("http://kino.example", null)]
    [InlineData("https://kino.example", null)]
    [InlineData("https://netflix.com.kino.example", null)]
    public void An_address_of_a_built_in_service_names_its_tile(string url, string? expected)
    {
        Assert.Equal(expected, KnownServices.Find(url, Config().Apps.Apps, RepositoryManifests()));
    }

    [Fact]
    public void A_service_without_a_tile_is_not_known()
    {
        Assert.Null(KnownServices.Find("https://netflix.com", [Config().Apps.Apps[1]], RepositoryManifests()));
    }

    private static IReadOnlyDictionary<string, DriverManifest> RepositoryManifests()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "MediaStation.slnx")))
        {
            root = Path.GetDirectoryName(root);
        }

        var manifests = HostSelection.ReadServiceManifests(
            Config().Apps, Path.Combine(root!, "web", "page"), file => File.Exists(file) ? File.ReadAllText(file) : null, new RecordingLog());
        Assert.Contains("netflix", manifests.Keys);
        return manifests;
    }
}
