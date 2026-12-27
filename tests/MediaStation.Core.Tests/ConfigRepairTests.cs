using System.Text;
using MediaStation.App.Config;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 4.4 (E04-REQ-14..16, E04-REQ-18): the file operation of the config error screen on a temporary data root, with the plan and the copies that
/// <see cref="ConfigRecoverySource"/> reads, and the real <see cref="ConfigLoader"/> as the next start.
/// </summary>
public sealed class ConfigRepairTests : IDisposable
{
    private const string Stamp = "20261226-080509";

    private readonly ConfigHome _home = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 26, 8, 5, 9, TimeSpan.Zero));

    public void Dispose() => _home.Dispose();

    private void Repair(ConfigRecoveryAction action, System.Action? atStep = null, TimeProvider? time = null)
    {
        var start = _home.Recovery();
        new ConfigRepair(_home.Config, time ?? _time, atStep).Run(start.Plan.Steps(action), start.Copies);
    }

    [Fact]
    public void Restore_keeps_the_broken_content_under_a_broken_name_and_puts_the_copy_under_the_name()
    {
        _home.Break("apps.json");
        var before = _home.Files();

        Repair(ConfigRecoveryAction.Restore);

        var after = _home.Files();
        Assert.Equal(before["config\\apps.json"], after["config\\apps.json.broken-" + Stamp]);
        Assert.Equal(before["config\\last-good\\apps.json"], after["config\\apps.json"]);
        before["config\\apps.json.broken-" + Stamp] = before["config\\apps.json"];
        before["config\\apps.json"] = before["config\\last-good\\apps.json"];
        Assert.Equal(before, after);
        Assert.Empty(_home.Load().Result.Errors);
    }

    [Fact]
    public void Restore_without_a_copy_only_sets_the_file_aside_and_the_next_start_takes_the_built_in_map()
    {
        _home.DeleteCopy("input.json");
        _home.Break("input.json");

        Repair(ConfigRecoveryAction.Restore);

        Assert.False(File.Exists(_home.Path("input.json")));
        Assert.Equal("{", File.ReadAllText(_home.Path("input.json.broken-" + Stamp)));
        var log = new RecordingLog();
        Assert.Empty(ConfigLoader.Load(_home.Config, log).Result.Errors);
        Assert.Contains(log.Entries, entry => entry.Msg == "configFileDefaulted" && (string)entry.Data!["file"]! == "input.json");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_broken_file_that_is_gone_before_ok_gets_its_copy_and_without_a_copy_the_step_does_nothing(bool copy)
    {
        if (!copy)
        {
            _home.DeleteCopy("apps.json");
        }

        _home.Break("apps.json");
        var start = _home.Recovery();
        File.Delete(_home.Path("apps.json"));

        new ConfigRepair(_home.Config, _time).Run(start.Plan.Restore, start.Copies);

        Assert.Equal(copy, File.Exists(_home.Path("apps.json")));
        Assert.Empty(Directory.GetFiles(_home.Config, "*.broken-*"));
        Assert.Empty(Directory.GetFiles(_home.Config, "*.tmp"));
    }

    [Fact]
    public void Start_over_sets_every_existing_file_aside_and_the_next_start_is_a_new_installation_with_the_other_folders_unchanged()
    {
        _home.Break("preferences.json");
        _home.DeleteCopy("preferences.json");
        File.Delete(_home.Path("settings.json"));
        var before = _home.Files();

        Repair(ConfigRecoveryAction.StartOver);

        var after = _home.Files();
        foreach (var name in new[] { "apps.json", "input.json", "preferences.json" })
        {
            Assert.Equal(before["config\\" + name], after[$"config\\{name}.broken-{Stamp}"]);
            Assert.False(File.Exists(_home.Path(name)));
        }

        Assert.False(File.Exists(_home.Path("settings.json.broken-" + Stamp)));
        Assert.Equal(Others(before), Others(after));
        var load = _home.Load();
        Assert.Empty(load.Result.Errors);
        Assert.True(load.Result.Config!.AppsBuiltIn);
        Assert.Equal(Preferences.NewInstall.UserName, load.Result.Config.Preferences.UserName);
        Assert.Equal(Preferences.NewInstall.Wizard, load.Result.Config.Preferences.Wizard);
        Assert.Equal(Preferences.NewInstall.Language, load.Result.Config.Preferences.Language);
    }

    [Fact]
    public void Retry_changes_nothing()
    {
        _home.Break("apps.json");
        var before = _home.Files();

        Repair(ConfigRecoveryAction.Retry);

        Assert.Equal(before, _home.Files());
    }

    [Theory]
    [InlineData(ConfigRecoveryAction.Restore)]
    [InlineData(ConfigRecoveryAction.StartOver)]
    public void Every_content_from_before_the_action_stays_under_its_name_under_a_broken_name_or_in_last_good(ConfigRecoveryAction action)
    {
        _home.Break("apps.json");
        _home.Break("preferences.json");
        var before = _home.Files();

        Repair(action);

        var after = _home.Files();
        foreach (var (name, content) in before)
        {
            var kept = after.Where(file => file.Value == content).Select(file => file.Key).ToArray();
            Assert.True(
                kept.Any(file => file == name || file.StartsWith(name + ".broken-", StringComparison.Ordinal) || file.Contains("\\last-good\\", StringComparison.Ordinal)),
                name);
        }
    }

    /// <summary>The rows of "when restore" (AD-24): the broken files, the files that are not there and the copies that are not there.</summary>
    public static TheoryData<string[], string[], string[], ConfigRecoveryAction> Rows() => new()
    {
        { ["apps.json"], [], [], ConfigRecoveryAction.Restore },
        { ["apps.json"], [], ["apps.json"], ConfigRecoveryAction.Restore },
        { ["apps.json", "input.json"], [], ["input.json"], ConfigRecoveryAction.Restore },
        { ["apps.json", "preferences.json"], [], ["apps.json"], ConfigRecoveryAction.Restore },
        { ["apps.json", "preferences.json"], [], ["preferences.json"], ConfigRecoveryAction.StartOver },
        { ["apps.json"], ["preferences.json"], [], ConfigRecoveryAction.Restore },
        { ["apps.json"], ["preferences.json"], ["apps.json"], ConfigRecoveryAction.StartOver },
        { ["apps.json", "input.json"], ["preferences.json"], ["apps.json"], ConfigRecoveryAction.StartOver },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void A_stop_before_any_step_leaves_a_config_error_or_the_repaired_home(string[] broken, string[] missing, string[] noCopy, ConfigRecoveryAction expected)
    {
        void Prepare(ConfigHome home)
        {
            foreach (var name in noCopy)
            {
                home.DeleteCopy(name);
            }

            foreach (var name in missing)
            {
                File.Delete(home.Path(name));
                home.DeleteCopy(name);
            }

            foreach (var name in broken)
            {
                home.Break(name);
            }
        }

        Prepare(_home);
        Assert.Equal(expected, _home.Recovery().Plan.FirstAction);
        var stops = new List<ConfigHome>();
        try
        {
            // Each call of atStep is a moment at which the process can end: the copy of the folder is what the next start finds.
            Repair(expected, () => stops.Add(_home.Clone()));
            var repaired = _home.Load();
            Assert.Empty(repaired.Result.Errors);
            var home = Choices(repaired);

            Assert.NotEmpty(stops);
            foreach (var stop in stops)
            {
                var next = stop.Load();
                if (next.Result.Errors.Count == 0)
                {
                    Assert.Equal(home, Choices(next));
                    continue;
                }

                // A rest of the stopped attempt, such as a .tmp file, does not stop the next one, and the next one ends in the same home.
                _time.Advance(TimeSpan.FromSeconds(1));
                var again = stop.Recovery();
                Assert.Equal(expected, again.Plan.FirstAction);
                new ConfigRepair(stop.Config, _time).Run(again.Plan.Steps(again.Plan.FirstAction), again.Copies);
                var second = stop.Load();
                Assert.Empty(second.Result.Errors);
                Assert.Equal(home, Choices(second));
            }
        }
        finally
        {
            stops.ForEach(stop => stop.Dispose());
        }
    }

    [Theory]
    [InlineData(ConfigRecoveryAction.Restore, "nameBroken")]
    [InlineData(ConfigRecoveryAction.StartOver, "setAside")]
    public void A_taken_broken_name_stops_the_repair_and_the_old_file_stays(ConfigRecoveryAction action, string step)
    {
        _home.Break("apps.json");
        if (action == ConfigRecoveryAction.StartOver)
        {
            _home.Break("preferences.json");
            _home.DeleteCopy("preferences.json");
        }

        var taken = action == ConfigRecoveryAction.Restore ? "apps.json" : "input.json";
        File.WriteAllText(_home.Path($"{taken}.broken-{Stamp}"), "older");
        var before = _home.Files();

        var failure = Assert.Throws<ConfigRepairException>(() => Repair(action));

        Assert.Equal((taken, step), (failure.File, failure.Step));
        Assert.DoesNotContain(_home.Root, failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, _home.Files());
    }

    [Fact]
    public void A_file_held_by_another_program_gets_three_tries_200_ms_apart_and_then_the_repair_fails()
    {
        _home.Break("apps.json");
        var time = new PauseCountingTime();
        using var held = new FileStream(_home.Path("apps.json"), FileMode.Open, FileAccess.Read, FileShare.Read);

        var failure = Assert.Throws<ConfigRepairException>(() => Repair(ConfigRecoveryAction.Restore, time: time));

        Assert.Equal(("apps.json", "replace"), (failure.File, failure.Step));
        Assert.Equal([TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(200)], time.Pauses);
        Assert.Equal("{", File.ReadAllText(_home.Path("apps.json")));
        Assert.Empty(Directory.GetFiles(_home.Config, "*.tmp"));
    }

    [Fact]
    public void A_file_that_is_free_again_before_the_last_try_is_repaired()
    {
        _home.Break("apps.json");
        var held = new FileStream(_home.Path("apps.json"), FileMode.Open, FileAccess.Read, FileShare.Read);
        var time = new PauseCountingTime { OnPause = held.Dispose };

        Repair(ConfigRecoveryAction.Restore, time: time);

        Assert.Single(time.Pauses);
        Assert.Empty(_home.Load().Result.Errors);
    }

    [Fact]
    public void A_read_only_broken_file_is_repaired()
    {
        _home.Break("apps.json");
        File.SetAttributes(_home.Path("apps.json"), FileAttributes.ReadOnly);

        Repair(ConfigRecoveryAction.Restore);

        Assert.Empty(_home.Load().Result.Errors);
        var aside = Assert.Single(Directory.GetFiles(_home.Config, "apps.json.broken-*"));
        Assert.Equal("{", File.ReadAllText(aside));
    }

    private static (UiLanguage, string, WizardPreference) Choices(ConfigLoad load) =>
        (load.Result.Config!.Preferences.Language, load.Result.Config.Preferences.UserName, load.Result.Config.Preferences.Wizard);

    private static Dictionary<string, string> Others(IReadOnlyDictionary<string, string> files) => files
        .Where(file => !file.Key.StartsWith("config\\", StringComparison.Ordinal) || file.Key.StartsWith("config\\last-good\\", StringComparison.Ordinal))
        .ToDictionary(file => file.Key, file => file.Value);

    /// <summary>The system clock with pauses that end at once and are counted.</summary>
    private sealed class PauseCountingTime : TimeProvider
    {
        public List<TimeSpan> Pauses { get; } = [];

        public System.Action? OnPause { get; init; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Pauses.Add(dueTime);
            OnPause?.Invoke();
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
