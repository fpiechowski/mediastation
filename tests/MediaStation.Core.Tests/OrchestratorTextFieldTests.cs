using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>The text field of the Shell in the Orchestrator (ticket 1.7; AD-27): one test or more for each row of the matrix that the Orchestrator decides.</summary>
public class OrchestratorTextFieldTests
{
    private const long OskHandle = 0x7777;
    private const string Marker = "Zosia-42";

    private static readonly Preferences Named = new(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null));

    private sealed class Lookup : IForegroundLookup
    {
        public long ShellHwnd => 0x1111;

        public long OskHwnd => OskHandle;
    }

    private static LoadedConfig Config(Preferences? preferences = null, string plexTitle = "Plex") => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new NativeApp("plex", AppCategory.Video, plexTitle, "plex.png", "C:\\Plex\\Plex.exe"),
        ]),
        new InputConfig([], []),
        new Settings())
    {
        Preferences = preferences ?? Named,
    };

    private static CoreOrchestrator Start(LoadedConfig? config = null)
    {
        var orchestrator = new CoreOrchestrator(config ?? Config(), new FakeTimeProvider(T0), new Lookup(), windowsLanguage: "pl-PL");
        orchestrator.Handle(new OrchestratorStarted());
        return orchestrator;
    }

    private static (CoreOrchestrator Orchestrator, long ShowId) Opened(OskTextField field = OskTextField.UserName, string? appId = null, LoadedConfig? config = null)
    {
        var orchestrator = Start(config);
        var opened = orchestrator.Handle(new OpenTextField(field, appId));
        return (orchestrator, Assert.Single(opened.Commands.OfType<ShowOsk>()).ShowId);
    }

    private static OrchestratorResult Done(CoreOrchestrator orchestrator, long showId) =>
        orchestrator.Handle(new OskCloseRequested(showId, OskCloseKey.Done));

    private static Action Press(ActionKind kind) => new(kind, ActionPhase.Press, ActionSource.Remote, 1);

    private static OrchestratorResult Commit(CoreOrchestrator orchestrator, long showId, string value, OskTextField field = OskTextField.UserName, string? appId = null, string changeId = "s1") =>
        orchestrator.Handle(new CommitText(showId, changeId, field, value, appId));

    /// <summary>"Gotowe" and the value of the Shell.</summary>
    private static OrchestratorResult Finish(CoreOrchestrator orchestrator, long showId, string value, OskTextField field = OskTextField.UserName, string? appId = null, string changeId = "s1")
    {
        Done(orchestrator, showId);
        return Commit(orchestrator, showId, value, field, appId, changeId);
    }

    private static OrchestratorResult Written(CoreOrchestrator orchestrator, OrchestratorResult step, Preferences preferences)
    {
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        return orchestrator.Handle(new PreferencesChanged(write.CmdId, preferences));
    }

    private static OrchestratorResult WriteFailed(CoreOrchestrator orchestrator, OrchestratorResult step)
    {
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        return orchestrator.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));
    }

    private static TextClose AssertClosed(OrchestratorResult result, long showId, TextCloseReason reason)
    {
        Assert.Single(result.Commands.OfType<HideOsk>(), hide => hide.ShowId == showId);
        var close = Assert.IsType<TextClose>(result.TextMessages[^1]);
        Assert.Equal((showId, reason), (close.ShowId, close.Reason));
        return close;
    }

    // ── Opening ───────────────────────────────────────────────────────────────

    [Fact]
    public void OK_on_the_name_shows_the_keyboard_over_the_field_without_a_clip_and_sends_textOpen()
    {
        var orchestrator = Start();

        var opened = orchestrator.Handle(new OpenTextField(OskTextField.UserName));

        var show = Assert.Single(opened.Commands.OfType<ShowOsk>());
        Assert.Equal(OskTarget.Shell(OskTextField.UserName, 5), show.Target);
        var routing = Assert.Single(opened.Commands.OfType<SetInputRouting>());
        Assert.Equal(InputMode.Osk, routing.Mode);
        Assert.Null(routing.ClipHwnd);
        Assert.Equal([new TextOpen(show.ShowId, OskTextField.UserName)], opened.TextMessages);
        Assert.True(opened.Snapshot!.ShellOsk);
        Assert.Equal((OskTraceKind.Opened, OskReasons.TextField, OskTextField.UserName), (opened.Osk!.Kind, opened.Osk.Reason, opened.Osk.TextField!.Value));
    }

    [Fact]
    public void The_target_of_a_tile_name_carries_the_length_of_the_name_that_the_tile_shows()
    {
        var orchestrator = Start();

        var opened = orchestrator.Handle(new OpenTextField(OskTextField.TileTitle, "plex"));

        Assert.Equal(OskTarget.Shell(OskTextField.TileTitle, 4), Assert.Single(opened.Commands.OfType<ShowOsk>()).Target);
    }

    [Theory]
    [InlineData(OskTextField.TileTitle, "gone", "unknownApp")]
    [InlineData(OskTextField.SiteAddress, "netflix", "unknownApp")]
    [InlineData(OskTextField.UserName, "plex", "unexpectedApp")]
    public void A_field_that_names_no_tile_is_ignored(OskTextField field, string? appId, string reason)
    {
        var result = Start().Handle(new OpenTextField(field, appId));

        Assert.Empty(result.Commands);
        Assert.Empty(result.TextMessages);
        Assert.Equal(("openTextField", reason), (result.IgnoredIntent!.Intent, result.IgnoredIntent.Reason));
    }

    [Fact]
    public void A_field_outside_the_shell_mode_or_under_a_config_error_is_ignored()
    {
        var (open, _) = Opened();
        var second = open.Handle(new OpenTextField(OskTextField.UserName));

        var inApp = Start();
        Foreground(inApp, "netflix");
        var fromApp = inApp.Handle(new OpenTextField(OskTextField.UserName));

        var broken = new CoreOrchestrator(Config(), new FakeTimeProvider(T0), configErrors: [new ConfigError("apps.json", "$", "broken")]);
        broken.Handle(new OrchestratorStarted());
        var underError = broken.Handle(new OpenTextField(OskTextField.UserName));

        Assert.All([second, fromApp], result => Assert.Equal("notOnShell", result.IgnoredIntent!.Reason));
        Assert.Equal("configError", underError.IgnoredIntent!.Reason);
        Assert.All([second, fromApp, underError], result => Assert.Empty(result.Commands));
    }

    // ── "Gotowe" and the value ────────────────────────────────────────────────

    [Fact]
    public void Done_asks_for_the_value_with_a_term_of_1_s_and_a_second_Done_is_ignored()
    {
        var (orchestrator, showId) = Opened();

        var finishing = Done(orchestrator, showId);
        var again = Done(orchestrator, showId);

        Assert.Equal([new TextFinish(showId)], finishing.TextMessages);
        var timer = Assert.IsType<ScheduleTimer>(Assert.Single(finishing.Commands));
        Assert.Equal(T0 + TimeSpan.FromSeconds(1), timer.Due);
        Assert.Empty(again.Commands);
        Assert.Empty(again.TextMessages);
        Assert.Equal((OskTraceKind.Ignored, OskReasons.TextPending), (again.Osk!.Kind, again.Osk.Reason));
    }

    [Fact]
    public void The_value_gives_one_write_and_neither_HideOsk_nor_textClose_until_its_result()
    {
        var (orchestrator, showId) = Opened();

        var saving = Finish(orchestrator, showId, "  " + Marker + " ");

        var write = Assert.Single(saving.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(new UserNamePreference(Marker), write.Change);
        Assert.Single(saving.Commands.OfType<CancelTimer>());
        Assert.Empty(saving.Commands.OfType<HideOsk>());
        Assert.Empty(saving.TextMessages);
        Assert.Equal(new TextCommitTrace(OskTextField.UserName, Marker.Length, TextCommitOutcome.Writing), saving.TextCommit);
        Assert.Empty(Done(orchestrator, showId).TextMessages);
    }

    [Fact]
    public void A_successful_write_sends_the_new_values_then_textResult_and_textClose_accepted()
    {
        var (orchestrator, showId) = Opened();
        var saving = Finish(orchestrator, showId, Marker);

        var written = Written(orchestrator, saving, Named with { UserName = Marker });

        Assert.Equal(Marker, written.Snapshot!.UserName);
        Assert.False(written.Snapshot.ShellOsk);
        Assert.Equal(Marker, written.Settings!.UserName);
        Assert.Empty(written.SettingResults);
        Assert.Equal([new TextResult(showId, true, null), new TextClose(showId, TextCloseReason.Accepted)], written.TextMessages);
        Assert.Single(written.Commands.OfType<HideOsk>());
        Assert.Equal(InputMode.Shell, Assert.Single(written.Commands.OfType<SetInputRouting>()).Mode);
        Assert.Equal(new TextResultTrace(OskTextField.UserName, showId, true, null), written.TextResultTrace);
    }

    [Fact]
    public void A_name_of_a_tile_reaches_the_snapshot_and_the_settings()
    {
        var (orchestrator, showId) = Opened(OskTextField.TileTitle, "plex");
        var saving = Finish(orchestrator, showId, "Kino", OskTextField.TileTitle, "plex");
        var titled = Named with { Tiles = new Dictionary<string, TilePreference> { ["plex"] = new(false, "Kino") } };

        var written = Written(orchestrator, saving, titled);

        Assert.Equal(new TileTitlePreference("plex", "Kino"), Assert.Single(saving.Commands.OfType<ApplyPreferenceChange>()).Change);
        Assert.Equal("Kino", written.Snapshot!.Apps.Single(app => app.AppId == "plex").Title);
        Assert.Equal("Kino", written.Settings!.Tiles.Single(tile => tile.AppId == "plex").Title);
        AssertClosed(written, showId, TextCloseReason.Accepted);
    }

    [Theory]
    [InlineData(OskTextField.UserName, null, "Eliza")]
    [InlineData(OskTextField.UserName, null, " Eliza ")]
    [InlineData(OskTextField.TileTitle, "plex", "Plex")]
    [InlineData(OskTextField.TileTitle, "plex", "")]
    public void The_value_that_is_already_there_is_accepted_without_a_write(OskTextField field, string? appId, string value)
    {
        var (orchestrator, showId) = Opened(field, appId);

        var result = Finish(orchestrator, showId, value, field, appId);

        Assert.Empty(result.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal([new TextResult(showId, true, null), new TextClose(showId, TextCloseReason.Accepted)], result.TextMessages);
        Assert.Equal(TextCommitOutcome.Unchanged, result.TextCommit!.Outcome);
        AssertClosed(result, showId, TextCloseReason.Accepted);
    }

    [Theory]
    [InlineData(" Plex ")]
    [InlineData("A name of the registry that is past the limit")]
    public void A_name_of_the_registry_that_is_not_changed_is_accepted_as_it_is(string title)
    {
        var (orchestrator, showId) = Opened(OskTextField.TileTitle, "plex", Config(plexTitle: title));

        var result = Finish(orchestrator, showId, title, OskTextField.TileTitle, "plex");

        Assert.Empty(result.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(TextCommitOutcome.Unchanged, result.TextCommit!.Outcome);
        AssertClosed(result, showId, TextCloseReason.Accepted);
    }

    [Theory]
    [InlineData(OskTextField.UserName, null, "")]
    [InlineData(OskTextField.UserName, null, "   ")]
    public void A_name_of_spaces_writes_an_empty_name(OskTextField field, string? appId, string value)
    {
        var (orchestrator, showId) = Opened(field, appId);

        var saving = Finish(orchestrator, showId, value, field, appId);

        Assert.Equal(new UserNamePreference(""), Assert.Single(saving.Commands.OfType<ApplyPreferenceChange>()).Change);
    }

    [Fact]
    public void An_empty_name_of_a_tile_with_its_own_name_writes_its_removal()
    {
        var titled = Named with { Tiles = new Dictionary<string, TilePreference> { ["plex"] = new(false, "Kino") } };
        var (orchestrator, showId) = Opened(OskTextField.TileTitle, "plex", Config(titled));

        var saving = Finish(orchestrator, showId, "", OskTextField.TileTitle, "plex");

        Assert.Equal(new TileTitlePreference("plex", ""), Assert.Single(saving.Commands.OfType<ApplyPreferenceChange>()).Change);
    }

    [Theory]
    [InlineData(OskTextField.UserName, null, 21)]
    [InlineData(OskTextField.TileTitle, "plex", 41)]
    public void A_value_past_the_limit_gives_textTooLong_without_a_write_and_Done_works_again(OskTextField field, string? appId, int length)
    {
        var (orchestrator, showId) = Opened(field, appId);

        var refused = Finish(orchestrator, showId, new string('a', length), field, appId);
        var again = Finish(orchestrator, showId, new string('a', length - 1), field, appId, "s2");

        Assert.Empty(refused.Commands.OfType<ApplyPreferenceChange>());
        Assert.Empty(refused.Commands.OfType<HideOsk>());
        Assert.Equal([new TextResult(showId, false, SettingErrorCode.TextTooLong)], refused.TextMessages);
        Assert.Equal(TextCommitOutcome.TextTooLong, refused.TextCommit!.Outcome);
        Assert.Single(again.Commands.OfType<ApplyPreferenceChange>());
    }

    [Fact]
    public void A_failed_write_keeps_the_keyboard_says_so_and_the_next_Done_writes_again()
    {
        var (orchestrator, showId) = Opened();
        var saving = Finish(orchestrator, showId, Marker);

        var failed = WriteFailed(orchestrator, saving);
        var again = Finish(orchestrator, showId, Marker, changeId: "s2");

        Assert.Empty(failed.Commands.OfType<HideOsk>());
        Assert.Empty(failed.SettingResults);
        Assert.Equal([new TextResult(showId, false, SettingErrorCode.PreferencesWriteFailed)], failed.TextMessages);
        Assert.Single(again.Commands.OfType<ApplyPreferenceChange>());
    }

    [Theory]
    [InlineData("stale")]
    [InlineData("unexpected")]
    public void A_value_that_nobody_waits_for_is_dropped(string outcome)
    {
        var (orchestrator, showId) = Opened();
        if (outcome == "stale")
        {
            Done(orchestrator, showId);
        }

        var result = Commit(orchestrator, outcome == "stale" ? showId - 1 : showId, Marker);

        Assert.Empty(result.Commands);
        Assert.Empty(result.TextMessages);
        Assert.Empty(result.SettingResults);
        Assert.Equal(outcome, result.TextCommit!.Outcome.ToString().ToLowerInvariant());
    }

    [Theory]
    [InlineData(OskTextField.TileTitle, "plex")]
    [InlineData(OskTextField.UserName, "plex")]
    public void A_value_of_another_field_is_dropped(OskTextField field, string? appId)
    {
        var (orchestrator, showId) = Opened();

        var result = Finish(orchestrator, showId, Marker, field, appId);

        Assert.Empty(result.Commands);
        Assert.Equal(TextCommitOutcome.Unexpected, result.TextCommit!.Outcome);
    }

    // ── Cancelling ────────────────────────────────────────────────────────────

    public static TheoryData<IOrchestratorMessage> Cancellations => new()
    {
        new OskCloseRequested(1, OskCloseKey.Back),
        Press(ActionKind.Keyboard),
        new CancelText(1),
        new SystemResumed("test"),
    };

    [Theory]
    [MemberData(nameof(Cancellations))]
    public void Back_the_keyboard_key_cancelText_and_a_resume_close_as_cancelled(IOrchestratorMessage message)
    {
        var (orchestrator, showId) = Opened();

        var result = orchestrator.Handle(message);

        Assert.Equal(1, showId);
        AssertClosed(result, showId, TextCloseReason.Cancelled);
        Assert.Single(result.TextMessages);
        Assert.Equal(InputMode.Shell, Assert.Single(result.Commands.OfType<SetInputRouting>()).Mode);
        Assert.False(result.Snapshot!.ShellOsk);
    }

    [Fact]
    public void Home_closes_as_cancelled_and_the_shell_gets_the_action()
    {
        var (orchestrator, showId) = Opened();

        var result = orchestrator.Handle(Press(ActionKind.Home));

        AssertClosed(result, showId, TextCloseReason.Cancelled);
        Assert.Equal([Press(ActionKind.Home)], result.Actions);
    }

    [Fact]
    public void An_app_on_top_closes_the_field_as_cancelled()
    {
        var (orchestrator, showId) = Opened();

        var launched = orchestrator.Handle(new LaunchApp("netflix"));
        var attached = orchestrator.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        var closes = launched.TextMessages.Concat(attached.TextMessages).ToArray();
        Assert.Equal([new TextClose(showId, TextCloseReason.Cancelled)], closes);
    }

    [Fact]
    public void Without_a_value_in_1_s_the_keyboard_closes_and_a_late_value_is_dropped()
    {
        var (orchestrator, showId) = Opened();
        var timer = Assert.Single(Done(orchestrator, showId).Commands.OfType<ScheduleTimer>());

        var elapsed = orchestrator.Handle(new TimerElapsed(timer.TimerId));
        var late = Commit(orchestrator, showId, Marker);

        AssertClosed(elapsed, showId, TextCloseReason.Cancelled);
        Assert.Equal(OskReasons.FinishTimeout, elapsed.Osk!.Reason);
        Assert.Empty(late.Commands);
        Assert.Equal(TextCommitOutcome.Stale, late.TextCommit!.Outcome);
    }

    private static IOrchestratorMessage Leave(bool home, long showId) =>
        home ? Press(ActionKind.Home) : new OskCloseRequested(showId, OskCloseKey.Back);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Back_or_Home_while_the_write_runs_leaves_one_settingResult_and_no_textResult(bool home)
    {
        var (orchestrator, showId) = Opened();
        var saving = Finish(orchestrator, showId, Marker);

        var left = orchestrator.Handle(Leave(home, showId));
        var written = Written(orchestrator, saving, Named with { UserName = Marker });

        AssertClosed(left, showId, TextCloseReason.Cancelled);
        Assert.Equal([new SettingResult("s1", true, null, null)], written.SettingResults);
        Assert.Equal(Marker, written.Settings!.UserName);
        Assert.Equal(Marker, written.Snapshot!.UserName);
        Assert.Empty(written.TextMessages);
    }

    [Fact]
    public void A_name_of_a_tile_written_after_Back_reaches_the_snapshot_and_a_write_that_runs_is_not_taken_for_the_value()
    {
        var (orchestrator, first) = Opened(OskTextField.TileTitle, "plex");
        var saving = Finish(orchestrator, first, "Kino", OskTextField.TileTitle, "plex");
        orchestrator.Handle(new OskCloseRequested(first, OskCloseKey.Back));
        var second = Assert.Single(orchestrator.Handle(new OpenTextField(OskTextField.TileTitle, "plex")).Commands.OfType<ShowOsk>()).ShowId;

        var again = Finish(orchestrator, second, "Plex", OskTextField.TileTitle, "plex", "s2");
        var written = Written(orchestrator, saving, Named with { Tiles = new Dictionary<string, TilePreference> { ["plex"] = new(false, "Kino") } });

        Assert.Single(again.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal("Kino", written.Snapshot!.Apps.Single(app => app.AppId == "plex").Title);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Back_or_Home_while_a_write_that_fails_runs_leaves_one_failed_settingResult(bool home)
    {
        var (orchestrator, showId) = Opened();
        var saving = Finish(orchestrator, showId, Marker);
        orchestrator.Handle(Leave(home, showId));

        var failed = WriteFailed(orchestrator, saving);

        var answer = Assert.Single(failed.SettingResults);
        Assert.Equal(("s1", false, SettingErrorCode.PreferencesWriteFailed), (answer.ChangeId, answer.Ok, answer.ErrorCode!.Value));
        Assert.Empty(failed.TextMessages);
    }

    [Fact]
    public void A_second_show_of_the_field_while_the_first_write_runs_gives_two_writes_and_two_results()
    {
        var (orchestrator, first) = Opened();
        var firstSaving = Finish(orchestrator, first, Marker);
        orchestrator.Handle(new OskCloseRequested(first, OskCloseKey.Back));
        var second = Assert.Single(orchestrator.Handle(new OpenTextField(OskTextField.UserName)).Commands.OfType<ShowOsk>()).ShowId;

        // The value of the first show is the value of now, but a write of the field runs, so it is written again.
        var secondSaving = Finish(orchestrator, second, "Eliza", changeId: "s2");
        var firstWritten = Written(orchestrator, firstSaving, Named with { UserName = Marker });
        var secondWritten = Written(orchestrator, secondSaving, Named);

        Assert.Equal([new SettingResult("s1", true, null, null)], firstWritten.SettingResults);
        Assert.Empty(firstWritten.TextMessages);
        Assert.Empty(secondWritten.SettingResults);
        Assert.Equal([new TextResult(second, true, null), new TextClose(second, TextCloseReason.Accepted)], secondWritten.TextMessages);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void A_cancel_of_another_show_leaves_the_keyboard(long offset)
    {
        var (orchestrator, showId) = Opened();

        var result = orchestrator.Handle(new CancelText(showId + offset));

        Assert.Empty(result.Commands);
        Assert.Empty(result.TextMessages);
        Assert.Equal([new TextFinish(showId)], Done(orchestrator, showId).TextMessages);
    }

    [Fact]
    public void A_physical_keyboard_moves_the_focus_of_the_panel_once_for_the_open_show()
    {
        var (orchestrator, showId) = Opened();

        var typed = orchestrator.Handle(new TextTyped(showId));
        var stale = orchestrator.Handle(new TextTyped(showId + 1));

        Assert.Equal(showId, Assert.IsType<FocusOskDone>(Assert.Single(typed.Commands)).ShowId);
        Assert.Empty(stale.Commands);
    }

    [Fact]
    public void No_record_of_the_field_names_the_value_in_its_text()
    {
        object[] records =
        [
            new CommitText(1, "s1", OskTextField.UserName, Marker),
            new TextInsert(1, Marker),
            new UserNamePreference(Marker),
            new TileTitlePreference("plex", Marker),
            new ApplyPreferenceChange(1, new UserNamePreference(Marker), null),
        ];

        // The values of the app as a whole: the preferences, the settings and the snapshot, and their parts.
        var config = Config(Named with { UserName = Marker }, plexTitle: Marker);
        var started = new CoreOrchestrator(config, new FakeTimeProvider(T0), new Lookup(), windowsLanguage: "pl-PL").Handle(new OrchestratorStarted());
        records =
        [
            .. records,
            config.Preferences,
            new TilePreference(false, Marker),
            started.Settings!,
            started.Settings!.Tiles.Single(tile => tile.AppId == "plex"),
            started.Snapshot!,
            started.Snapshot!.Apps.Single(app => app.AppId == "plex"),
        ];

        Assert.All(records, record => Assert.DoesNotContain(Marker, record.ToString(), StringComparison.Ordinal));
    }
}
