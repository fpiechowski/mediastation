using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>The General section of the settings (ticket 1.8; E01-REQ-11, E01-REQ-13, AD-25): the language, the start with Windows and the hour format.</summary>
public class OrchestratorGeneralSettingsTests
{
    private static readonly Preferences Stored = new(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null));

    private static LoadedConfig Config(UiLanguage language) => TwoApps() with { Preferences = Stored with { Language = language } };

    private static (CoreOrchestrator Orchestrator, OrchestratorResult Started) Start(
        UiLanguage language = UiLanguage.Pl, string? windowsLanguage = "pl-PL", ClockFormat clock = ClockFormat.H24)
    {
        var orchestrator = new CoreOrchestrator(Config(language), new FakeTimeProvider(T0), windowsLanguage: windowsLanguage, clock: clock);
        return (orchestrator, orchestrator.Handle(new OrchestratorStarted()));
    }

    private static OrchestratorResult Language(CoreOrchestrator orchestrator, UiLanguage language, string changeId = "c1") =>
        orchestrator.Handle(new ChangeSetting(changeId, new SetLanguageChoice(language)));

    private static OrchestratorResult Autostart(CoreOrchestrator orchestrator, bool enabled, string changeId = "c1") =>
        orchestrator.Handle(new ChangeSetting(changeId, new SetStartWithWindows(enabled)));

    private static OrchestratorResult Written(CoreOrchestrator orchestrator, OrchestratorResult step, UiLanguage language)
    {
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(new LanguagePreference(language), write.Change);
        return orchestrator.Handle(new PreferencesChanged(write.CmdId, Stored with { Language = language }));
    }

    private static void AssertOk(OrchestratorResult result, string changeId) =>
        Assert.Equal(new SettingResult(changeId, true, null, null), Assert.Single(result.SettingResults));

    private static void AssertError(OrchestratorResult result, string changeId, SettingErrorCode error)
    {
        var answer = Assert.Single(result.SettingResults);
        Assert.Equal((changeId, false, (SettingErrorCode?)error), (answer.ChangeId, answer.Ok, answer.ErrorCode));
    }

    [Theory]
    [InlineData(UiLanguage.Auto, "pl-PL", SettingsLanguage.Pl, SettingsLanguage.Pl)]
    [InlineData(UiLanguage.Auto, "en-US", SettingsLanguage.En, SettingsLanguage.En)]
    [InlineData(UiLanguage.Auto, "de-DE", SettingsLanguage.En, SettingsLanguage.En)]
    [InlineData(UiLanguage.Auto, null, SettingsLanguage.En, SettingsLanguage.En)]
    [InlineData(UiLanguage.En, "pl-PL", SettingsLanguage.En, SettingsLanguage.Pl)]
    [InlineData(UiLanguage.Pl, "en-US", SettingsLanguage.Pl, SettingsLanguage.En)]
    public void The_start_sends_the_language_to_the_keyboard_and_to_the_Shell_and_reads_the_task_once(
        UiLanguage choice, string? windows, SettingsLanguage language, SettingsLanguage windowsLanguage)
    {
        var (_, started) = Start(choice, windows);

        Assert.Equal(language, Assert.Single(started.Commands.OfType<SetLanguage>()).Language);
        Assert.Single(started.Commands.OfType<ReadAutostart>());
        var settings = started.Settings!;
        Assert.Equal((language, choice, windowsLanguage, ClockFormat.H24), (settings.Language, settings.LanguageChoice, settings.WindowsLanguage, settings.Clock));
        // Not read yet: no value and no reason.
        Assert.Equal(new AutostartSettings(null, null), settings.Autostart);
    }

    [Fact]
    public void On_the_config_error_screen_nothing_goes_to_the_keyboard_or_to_the_task_and_a_change_fails()
    {
        var orchestrator = new CoreOrchestrator(Config(UiLanguage.En), new FakeTimeProvider(T0), configErrors: [new ConfigError("apps.json", "$", "bad")]);

        var started = orchestrator.Handle(new OrchestratorStarted());
        var language = Language(orchestrator, UiLanguage.Pl);
        var autostart = Autostart(orchestrator, true, "c2");

        Assert.Empty(started.Commands.OfType<SetLanguage>());
        Assert.Empty(started.Commands.OfType<ReadAutostart>());
        Assert.Empty(language.Commands);
        Assert.Empty(autostart.Commands);
        AssertError(language, "c1", SettingErrorCode.PreferencesWriteFailed);
        AssertError(autostart, "c2", SettingErrorCode.PreferencesWriteFailed);
        Assert.Null(orchestrator.Handle(new ClockFormatChanged(ClockFormat.H12)).Settings);
    }

    [Fact]
    public void A_new_language_is_written_once_and_reaches_the_keyboard_and_the_Shell_after_the_write()
    {
        var (orchestrator, _) = Start();

        var step = Language(orchestrator, UiLanguage.En);
        var written = Written(orchestrator, step, UiLanguage.En);

        Assert.Single(step.Commands);
        Assert.Null(step.Settings);
        Assert.Empty(step.SettingResults);
        // INV-1: the change ends no process and moves no window; the keyboard gets its texts and nothing else runs.
        Assert.Equal(SettingsLanguage.En, Assert.IsType<SetLanguage>(Assert.Single(written.Commands)).Language);
        Assert.Equal((SettingsLanguage.En, UiLanguage.En), (written.Settings!.Language, written.Settings.LanguageChoice));
        AssertOk(written, "c1");
        Assert.Null(written.Snapshot);
    }

    [Fact]
    public void The_same_choice_is_answered_without_a_write()
    {
        var (orchestrator, _) = Start();

        var same = Language(orchestrator, UiLanguage.Pl);

        Assert.Empty(same.Commands);
        AssertOk(same, "c1");
    }

    [Fact]
    public void A_choice_that_gives_the_same_texts_is_written_and_sends_no_language_to_the_keyboard()
    {
        var (orchestrator, _) = Start(UiLanguage.Auto);

        var written = Written(orchestrator, Language(orchestrator, UiLanguage.Pl), UiLanguage.Pl);

        Assert.Empty(written.Commands);
        Assert.Equal((SettingsLanguage.Pl, UiLanguage.Pl), (written.Settings!.Language, written.Settings.LanguageChoice));
        AssertOk(written, "c1");
    }

    [Fact]
    public void A_failed_write_keeps_the_old_language_and_the_next_choice_writes_again()
    {
        var (orchestrator, _) = Start();
        var write = Assert.Single(Language(orchestrator, UiLanguage.En).Commands.OfType<ApplyPreferenceChange>());

        var failed = orchestrator.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        AssertError(failed, "c1", SettingErrorCode.PreferencesWriteFailed);
        Assert.Empty(failed.Commands.OfType<SetLanguage>());
        var again = Written(orchestrator, Language(orchestrator, UiLanguage.En, "c2"), UiLanguage.En);
        AssertOk(again, "c2");
        Assert.Equal(SettingsLanguage.En, again.Settings!.Language);
    }

    [Fact]
    public void A_choice_while_a_write_of_the_language_runs_is_written_too()
    {
        var (orchestrator, _) = Start();
        var first = Assert.Single(Language(orchestrator, UiLanguage.En).Commands.OfType<ApplyPreferenceChange>());

        // The stored value is still Polish, but the running write changes it.
        var second = Language(orchestrator, UiLanguage.Pl, "c2");

        Assert.Empty(second.SettingResults);
        var write = Assert.Single(second.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(new LanguagePreference(UiLanguage.Pl), write.Change);
        AssertOk(orchestrator.Handle(new PreferencesChanged(first.CmdId, Stored with { Language = UiLanguage.En })), "c1");
        var last = orchestrator.Handle(new PreferencesChanged(write.CmdId, Stored));
        AssertOk(last, "c2");
        Assert.Equal(SettingsLanguage.Pl, last.Settings!.Language);
    }

    [Fact]
    public void A_change_of_the_start_with_Windows_answers_after_the_task_was_read()
    {
        var (orchestrator, started) = Start();
        var read = Assert.Single(started.Commands.OfType<ReadAutostart>());
        var first = orchestrator.Handle(new AutostartRead(read.CmdId, true, null));
        Assert.Equal(new AutostartSettings(true, null), first.Settings!.Autostart);
        Assert.Empty(first.SettingResults);

        var step = Autostart(orchestrator, false);
        var command = Assert.IsType<SetAutostart>(Assert.Single(step.Commands));
        Assert.False(command.Enabled);
        Assert.Null(step.Settings);
        var changed = orchestrator.Handle(new AutostartRead(command.CmdId, false, null));
        var completed = orchestrator.Handle(new CommandCompleted(command.CmdId));

        Assert.Equal(new AutostartSettings(false, null), changed.Settings!.Autostart);
        Assert.Empty(changed.SettingResults);
        AssertOk(completed, "c1");
        Assert.Empty(changed.Commands);
        Assert.Empty(completed.Commands);
        // One answer: a second completion of the same command gives none.
        Assert.Empty(orchestrator.Handle(new CommandCompleted(command.CmdId)).SettingResults);
    }

    [Theory]
    [InlineData(false, AutostartProblem.TaskUnavailable)]
    [InlineData(null, AutostartProblem.Unreadable)]
    [InlineData(true, AutostartProblem.ChangeRefused)]
    public void A_change_that_fails_keeps_what_the_task_says_with_the_reason(bool? enabled, AutostartProblem problem)
    {
        var (orchestrator, _) = Start();
        var command = Assert.IsType<SetAutostart>(Assert.Single(Autostart(orchestrator, false).Commands));

        var read = orchestrator.Handle(new AutostartRead(command.CmdId, enabled, problem));
        var failed = orchestrator.Handle(new CommandFailed(command.CmdId, ErrorCode.AutostartFailed));

        Assert.Equal(new AutostartSettings(enabled, problem), read.Settings!.Autostart);
        AssertError(failed, "c1", SettingErrorCode.AutostartFailed);

        // The next try that succeeds removes the reason.
        var again = Assert.IsType<SetAutostart>(Assert.Single(Autostart(orchestrator, false, "c2").Commands));
        var done = orchestrator.Handle(new AutostartRead(again.CmdId, false, null));
        AssertOk(orchestrator.Handle(new CommandCompleted(again.CmdId)), "c2");
        Assert.Equal(new AutostartSettings(false, null), done.Settings!.Autostart);
    }

    [Fact]
    public void A_new_hour_format_sends_the_settings_and_the_same_one_sends_nothing()
    {
        var (orchestrator, started) = Start(clock: ClockFormat.H12);
        Assert.Equal(ClockFormat.H12, started.Settings!.Clock);

        var same = orchestrator.Handle(new ClockFormatChanged(ClockFormat.H12));
        var changed = orchestrator.Handle(new ClockFormatChanged(ClockFormat.H24));

        Assert.Null(same.Settings);
        Assert.Equal(ClockFormat.H24, changed.Settings!.Clock);
        Assert.True(changed.Settings.Rev > started.Settings.Rev);
        Assert.Empty(changed.Commands);
    }
}
