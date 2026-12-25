using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Reguła Back (AD-7) bez stanu i czasu: wysłanie, odpowiedź i termin.</summary>
public class BackPolicyTests
{
    [Fact]
    public void Page_answer_timeout_is_500_ms()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(500), BackPolicy.PageAnswerTimeout);
    }

    [Theory]
    [InlineData(AppType.Web, null, BackDecision.SendToPage)]
    [InlineData(AppType.Web, 7L, BackDecision.Ignore)]
    [InlineData(AppType.Website, null, BackDecision.SendToPage)]
    [InlineData(AppType.Website, 7L, BackDecision.Ignore)]
    public void On_press_in_web_sends_to_the_page_with_nothing_waiting(AppType type, long? waiting, BackDecision expected)
    {
        Assert.Equal(expected, BackPolicy.OnPress(type, null, waiting));
    }

    [Theory]
    [InlineData(AppType.Native, "home", BackDecision.ExitToHome)]
    [InlineData(AppType.Moonlight, "home", BackDecision.ExitToHome)]
    [InlineData(AppType.Native, "key:Escape", BackDecision.SendKey)]
    [InlineData(AppType.Moonlight, "key:Backspace", BackDecision.SendKey)]
    public void On_press_in_moonlight_and_native_follows_the_back_policy(AppType type, string policy, BackDecision expected)
    {
        Assert.Equal(expected, BackPolicy.OnPress(type, BackAction.Parse(policy), null));
    }

    [Theory]
    [InlineData(AppType.Native)]
    [InlineData(AppType.Moonlight)]
    public void On_press_without_a_policy_does_nothing_in_moonlight_and_native(AppType type)
    {
        Assert.Equal(BackDecision.Ignore, BackPolicy.OnPress(type, null, null));
    }

    [Theory]
    [InlineData(7L, 7L, true, BackDecision.Stay)]
    [InlineData(7L, 7L, false, BackDecision.ExitToHome)]
    [InlineData(7L, 6L, true, BackDecision.Ignore)]
    [InlineData(7L, 6L, false, BackDecision.Ignore)]
    [InlineData(null, 7L, true, BackDecision.Ignore)]
    [InlineData(null, 7L, false, BackDecision.Ignore)]
    public void On_answer_only_the_waiting_cmd_id_decides(long? waiting, long answer, bool handled, BackDecision expected)
    {
        Assert.Equal(expected, BackPolicy.OnAnswer(waiting, answer, handled));
    }

    [Theory]
    [InlineData(true, BackDecision.ExitToHome)]
    [InlineData(false, BackDecision.Ignore)]
    public void On_deadline_only_a_live_one_exits(bool live, BackDecision expected)
    {
        Assert.Equal(expected, BackPolicy.OnDeadline(live));
    }
}
