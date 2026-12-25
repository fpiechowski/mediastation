using MediaStation.Core.Config;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.1: the one rule for the address of an own website tile (AD-24, AD-31).</summary>
public sealed class WebsiteAddressTests
{
    [Theory]
    [InlineData("https://a.example", "https://a.example/")]
    [InlineData("http://a.example/path?q=1#top", "http://a.example/path?q=1#top")]
    [InlineData("HTTPS://A.Example/Path", "https://a.example/Path")]
    [InlineData("http://127.0.0.1:8080/", "http://127.0.0.1:8080/")]
    [InlineData("https://a.example/@user", "https://a.example/@user")]
    [InlineData("https://a.example?mail=a@b.example", "https://a.example/?mail=a@b.example")]
    public void An_http_address_with_a_host_is_accepted_in_its_canonical_form(string text, string expected)
    {
        Assert.True(WebsiteAddress.TryParse(text, out var url));
        Assert.Equal(expected, url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a.example")]
    [InlineData("//a.example")]
    [InlineData("/path")]
    [InlineData("ftp://a.example")]
    [InlineData("file:///c:/x")]
    [InlineData("javascript:1")]
    [InlineData("about:blank")]
    [InlineData("https://")]
    [InlineData("https:///path")]
    [InlineData("https://?q")]
    [InlineData("https://u:p@a.example")]
    [InlineData("https://u@a.example")]
    [InlineData("https://@a.example")]
    [InlineData("https://a.example/a b")]
    [InlineData(" https://a.example")]
    [InlineData("https://a.example\n")]
    [InlineData("https://a.example/\u0001")]
    public void Another_text_is_refused(string? text)
    {
        Assert.False(WebsiteAddress.TryParse(text, out var url));
        Assert.Equal(string.Empty, url);
    }

    [Theory]
    [InlineData(WebsiteAddress.MaxLength, true)]
    [InlineData(WebsiteAddress.MaxLength + 1, false)]
    public void The_address_has_at_most_2048_characters(int length, bool accepted)
    {
        const string Start = "https://a.example/";
        var text = Start + new string('a', length - Start.Length);

        Assert.Equal(accepted, WebsiteAddress.TryParse(text, out _));
    }
}
