using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>The one rule for "older version" (AD-17, ticket 11.12): the precedence of SemVer 2.0 for the names of version folders.</summary>
public class VersionOrderTests
{
    // The chain of the SemVer 2.0 specification, item 11, each older than the next.
    [Theory]
    [InlineData("1.0.0-alpha", "1.0.0-alpha.1")]
    [InlineData("1.0.0-alpha.1", "1.0.0-alpha.beta")]
    [InlineData("1.0.0-alpha.beta", "1.0.0-beta")]
    [InlineData("1.0.0-beta", "1.0.0-beta.2")]
    [InlineData("1.0.0-beta.2", "1.0.0-beta.11")]
    [InlineData("1.0.0-beta.11", "1.0.0-rc.1")]
    [InlineData("1.0.0-rc.1", "1.0.0")]
    [InlineData("1.0.0", "1.0.1")]
    [InlineData("1.0.9", "1.0.10")]
    [InlineData("1.9.0", "1.10.0")]
    [InlineData("1.99.0", "2.0.0")]
    [InlineData("0.9.0", "1.0.0")]
    [InlineData("0.0.0-check.1", "0.0.0-check.20261126120000")]
    [InlineData("0.0.0-check.20261126120000", "0.0.1-check.20261126120000")]
    [InlineData("0.0.1-check.20261126120000", "0.0.2-check.20261126120000")]
    public void The_first_is_older_than_the_second_and_the_second_is_newer_than_the_first(string older, string newer)
    {
        Assert.True(VersionOrder.Compare(older, newer) < 0);
        Assert.True(VersionOrder.Compare(newer, older) > 0);
    }

    [Theory]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("1.2.3-rc.1", "1.2.3-rc.1")]
    [InlineData("01.2.3", "1.2.3")]
    [InlineData("1.0.0-rc.01", "1.0.0-rc.1")]
    public void Equal_precedence_compares_to_zero(string a, string b)
    {
        Assert.Equal(0, VersionOrder.Compare(a, b));
    }

    [Fact]
    public void A_number_longer_than_any_integer_type_still_compares_without_overflow()
    {
        Assert.True(VersionOrder.Compare("1.0.99999999999999999999", "1.0.100000000000000000000") < 0);
    }

    [Fact]
    public void The_letters_of_an_identifier_compare_by_ordinal_value_so_the_capital_comes_first()
    {
        Assert.True(VersionOrder.Compare("1.0.0-B", "1.0.0-a") < 0);
    }

    [Theory]
    [InlineData("x", "1.0.0")]
    [InlineData("1.0.0", "1.0")]
    [InlineData("1.0.0", "..")]
    public void A_name_that_is_not_a_version_folder_name_is_refused(string a, string b)
    {
        Assert.Throws<ArgumentException>(() => VersionOrder.Compare(a, b));
    }
}
