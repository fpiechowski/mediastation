using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>The one rule of a typed value (ticket 1.7; AD-27, step 5).</summary>
public class TextFieldRulesTests
{
    // One text element of several UTF-16 units: a family of four code points joined.
    private const string Family = "\U0001F468‍\U0001F469‍\U0001F467‍\U0001F466";

    [Theory]
    [InlineData(OskTextField.UserName, 20)]
    [InlineData(OskTextField.TileTitle, 40)]
    public void A_value_at_the_limit_in_text_elements_is_accepted_and_one_more_is_not(OskTextField field, int limit)
    {
        Assert.Equal(limit, TextFieldRules.Limit(field));
        var full = string.Concat(Enumerable.Repeat(Family, limit));

        Assert.Equal(full, TextFieldRules.Accept(field, full));
        Assert.Null(TextFieldRules.Accept(field, full + "a"));
        Assert.Equal(limit, TextFieldRules.Length(full));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_value_of_spaces_only_is_empty(string value) => Assert.Equal(string.Empty, TextFieldRules.Accept(OskTextField.UserName, value));

    [Fact]
    public void A_value_keeps_its_spaces_around_a_text() => Assert.Equal(" Ala ", TextFieldRules.Accept(OskTextField.UserName, " Ala "));
}
