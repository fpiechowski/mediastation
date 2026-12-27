using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 4.4 (E04-REQ-13..15, E04-REQ-18): the plan of the repair on the config error screen, on every state of the four files.</summary>
public class ConfigRecoveryPlanTests
{
    private const string Apps = "apps.json";
    private const string Input = "input.json";
    private const string Settings = "settings.json";
    private const string Choices = "preferences.json";

    private static readonly ConfigFileCheck Good = new(ConfigFileCondition.Good);
    private static readonly ConfigFileCheck Broken = new(ConfigFileCondition.Broken);
    private static readonly ConfigFileCheck BrokenWithCopy = new(ConfigFileCondition.Broken, HasGoodCopy: true);
    private static readonly ConfigFileCheck Missing = new(ConfigFileCondition.Missing);

    private static ConfigRecoveryPlan Plan(params (string File, ConfigFileCheck Check)[] changed)
    {
        var files = ConfigRecoveryPlan.Files.ToDictionary(name => name, _ => Good);
        foreach (var (file, check) in changed)
        {
            files[file] = check;
        }

        return ConfigRecoveryPlan.For(files);
    }

    private static ConfigRepairStep Aside(string file) => new(file, ConfigRepairKind.SetAside);

    private static ConfigRepairStep Back(string file) => new(file, ConfigRepairKind.Restore);

    [Fact]
    public void The_plan_touches_the_three_technical_files_and_preferences() =>
        Assert.Equal([Apps, Input, Settings, Choices], ConfigRecoveryPlan.Files);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_broken_technical_file_with_good_preferences_is_restore_with_or_without_a_copy(bool copy)
    {
        var plan = Plan((Apps, copy ? BrokenWithCopy : Broken));

        Assert.Equal(ConfigRecoveryAction.Restore, plan.FirstAction);
        Assert.Equal([copy ? Back(Apps) : Aside(Apps)], plan.Restore);
    }

    [Fact]
    public void Two_broken_files_with_one_copy_restore_that_one_and_set_the_other_aside()
    {
        Assert.Equal([Back(Apps), Aside(Input)], Plan((Apps, BrokenWithCopy), (Input, Broken)).Restore);

        var preferencesCopy = Plan((Apps, Broken), (Choices, BrokenWithCopy));
        Assert.Equal(ConfigRecoveryAction.Restore, preferencesCopy.FirstAction);
        Assert.Equal([Aside(Apps), Back(Choices)], preferencesCopy.Restore);
    }

    [Fact]
    public void Broken_preferences_without_a_copy_is_start_over_also_when_apps_has_a_copy()
    {
        var plan = Plan((Apps, BrokenWithCopy), (Choices, Broken));

        Assert.Equal(ConfigRecoveryAction.StartOver, plan.FirstAction);
        Assert.Equal([Aside(Input), Aside(Settings), Aside(Apps), Aside(Choices)], plan.StartOver);
    }

    [Fact]
    public void Without_preferences_one_broken_technical_file_without_a_copy_is_start_over()
    {
        Assert.Equal(ConfigRecoveryAction.StartOver, Plan((Choices, Missing), (Apps, Broken)).FirstAction);
        Assert.Equal(ConfigRecoveryAction.Restore, Plan((Choices, Missing), (Apps, BrokenWithCopy)).FirstAction);
        Assert.Equal(ConfigRecoveryAction.StartOver, Plan((Choices, Missing), (Apps, BrokenWithCopy), (Input, Broken)).FirstAction);
    }

    [Fact]
    public void A_file_without_a_key_is_missing()
    {
        var plan = ConfigRecoveryPlan.For(new Dictionary<string, ConfigFileCheck> { [Apps] = Broken });

        Assert.Equal(ConfigRecoveryAction.StartOver, plan.FirstAction);
        Assert.Equal([Aside(Apps)], plan.Restore);
    }

    [Fact]
    public void Retry_has_no_step() => Assert.Empty(Plan((Apps, Broken)).Steps(ConfigRecoveryAction.Retry));

    [Fact]
    public void Every_state_of_the_four_files_gives_a_plan_that_keeps_the_rules()
    {
        ConfigFileCheck[] states = [Good, Broken, BrokenWithCopy, Missing];
        var combinations =
            from apps in states
            from input in states
            from settings in states
            from preferences in states
            select new[] { apps, input, settings, preferences };

        var count = 0;
        foreach (var combination in combinations)
        {
            count++;
            var files = ConfigRecoveryPlan.Files.Zip(combination).ToDictionary(pair => pair.First, pair => pair.Second);
            var broken = ConfigRecoveryPlan.Files.Where(name => files[name].Condition == ConfigFileCondition.Broken).ToArray();
            var technical = ConfigPreflight.RequiredFiles;

            var plan = ConfigRecoveryPlan.For(files);

            var startOver = files[Choices] == Broken
                || (files[Choices] == Missing && technical.Any(name => files[name] == Broken));
            Assert.Equal(startOver ? ConfigRecoveryAction.StartOver : ConfigRecoveryAction.Restore, plan.FirstAction);

            Assert.Equal(broken, plan.Restore.Select(step => step.File));
            Assert.All(plan.Restore, step => Assert.Equal(files[step.File].HasGoodCopy ? ConfigRepairKind.Restore : ConfigRepairKind.SetAside, step.Kind));

            Assert.Equal(ConfigRecoveryPlan.Files.Order(), plan.StartOver.Select(step => step.File).Order());
            Assert.All(plan.StartOver, step => Assert.Equal(ConfigRepairKind.SetAside, step.Kind));
            Assert.Equal(Choices, plan.StartOver[^1].File);
            // No broken technical file is set aside before one that is not broken.
            var order = plan.StartOver.Take(3).Select(step => files[step.File].Condition == ConfigFileCondition.Broken).ToArray();
            Assert.Equal(order.Order(), order);

            // A startOver that stops between two steps is offered again, until the last broken file is aside.
            for (var done = 1; startOver && done < plan.StartOver.Count; done++)
            {
                var rest = new Dictionary<string, ConfigFileCheck>(files);
                foreach (var step in plan.StartOver.Take(done))
                {
                    rest[step.File] = Missing;
                }

                if (rest.Values.Any(check => check.Condition == ConfigFileCondition.Broken))
                {
                    Assert.Equal(ConfigRecoveryAction.StartOver, ConfigRecoveryPlan.For(rest).FirstAction);
                }
            }
        }

        Assert.Equal(256, count);
    }
}
