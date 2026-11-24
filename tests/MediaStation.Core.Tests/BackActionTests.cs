using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>The one parser of the <c>back</c> policy (AD-8, AD-11) used by the config validation and the Orchestrator.</summary>
public class BackActionTests
{
    [Fact]
    public void Home_parses_to_the_home_policy()
    {
        Assert.True(BackAction.TryParse("home", out var action));
        Assert.True(action.IsHome);
        Assert.Null(action.Vk);
    }

    [Theory]
    [InlineData("key:Escape", 0x1B)]
    [InlineData("key:Backspace", 0x08)]
    [InlineData("key:BrowserBack", 0xA6)]
    public void A_known_key_name_parses_to_its_virtual_key(string value, int vk)
    {
        Assert.True(BackAction.TryParse(value, out var action));
        Assert.False(action.IsHome);
        Assert.Equal(vk, action.Vk);
        Assert.Equal(vk, BackAction.Parse(value).Vk);
    }

    [Theory]
    [InlineData("key:Foo")]
    [InlineData("key:escape")]
    [InlineData("key:")]
    [InlineData("Home")]
    [InlineData("escape")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_is_rejected(string? value)
    {
        Assert.False(BackAction.TryParse(value, out var action));
        Assert.Null(action);
        Assert.Throws<InvalidOperationException>(() => BackAction.Parse(value));
    }

    [Fact]
    public void The_defaults_of_the_entries_parse()
    {
        Assert.Equal(0x1B, BackAction.Parse(new MoonlightApp("m", AppCategory.Game, "M", "m.png", "h", "a").Back).Vk);
        Assert.True(BackAction.Parse(new NativeApp("n", AppCategory.Game, "N", "n.png", "C:\\n.exe").Back).IsHome);
    }
}
