using MediaStation.Core.Config;

namespace MediaStation.Core.Tests;

/// <summary>Tickets 2.1 and 2.2: the one rule for the address of an own website tile (AD-24, AD-31, E02-REQ-02).</summary>
public sealed class WebsiteAddressTests
{
    [Theory]
    [InlineData("https://a.example")]
    [InlineData("http://a.example/path?q=1#top")]
    [InlineData("HTTPS://A.Example/Path")]
    [InlineData("http://127.0.0.1:8080/")]
    [InlineData("https://a.example/@user")]
    [InlineData("https://a.example?mail=a@b.example")]
    public void An_http_address_with_a_host_is_accepted_as_it_is(string text)
    {
        Assert.True(WebsiteAddress.TryParse(text, out var url));
        Assert.Equal(text, url);
    }

    [Theory]
    [InlineData("a.example", "https://a.example")]
    [InlineData("  a.example/path  ", "https://a.example/path")]
    [InlineData("HTTP://a.example", "HTTP://a.example")]
    [InlineData("https://a.example", "https://a.example")]
    [InlineData("nas.local:8080", "https://nas.local:8080")]
    [InlineData("nas.local:8080/films?q=1", "https://nas.local:8080/films?q=1")]
    [InlineData("192.168.1.2:80", "https://192.168.1.2:80")]
    [InlineData("httpserver:8080", "https://httpserver:8080")]
    public void A_typed_address_gets_https_when_it_has_no_scheme(string typed, string expected)
    {
        Assert.Equal(expected, WebsiteAddress.Accept(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("example com")]
    [InlineData("ftp://a.example")]
    [InlineData("file:///c:/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:a@b.example")]
    [InlineData("edge:settings")]
    [InlineData("a.example:123456")]
    [InlineData("user@a.example")]
    [InlineData("https://")]
    [InlineData("http:/a")]
    [InlineData("https:przyklad.pl")]
    [InlineData("https:8443")]
    [InlineData("HTTP:80/x")]
    [InlineData("u:p@a.example")]
    [InlineData("https://u:p@a.example")]
    public void A_typed_text_that_is_no_address_is_refused(string? typed)
    {
        Assert.Null(WebsiteAddress.Accept(typed));
    }

    // The limit counts the added "https://", and an accepted address passes a second check as it is.
    [Theory]
    [InlineData(WebsiteAddress.MaxLength, true)]
    [InlineData(WebsiteAddress.MaxLength + 1, false)]
    public void A_typed_address_has_at_most_2048_characters_with_its_scheme(int length, bool accepted)
    {
        const string Start = "a.example/";
        var typed = Start + new string('a', length - "https://".Length - Start.Length);

        var url = WebsiteAddress.Accept(typed);

        Assert.Equal(accepted ? "https://" + typed : null, url);
        Assert.Equal(url, WebsiteAddress.Accept(url));
        Assert.Equal(accepted, WebsiteAddress.TryParse(url, out _));
    }

    [Theory]
    [InlineData("https://a.example/path", "a.example")]
    [InlineData("http://A.EXAMPLE:8080/", "a.example")]
    [InlineData("https://abcdefghij.abcdefghij.abcdefghij.abcdefghij.example/", "abcdefghij.abcdefghij.abcdefghij.abcdefg")]
    public void The_name_of_a_tile_is_the_host_cut_to_40_characters(string url, string expected)
    {
        Assert.Equal(expected, WebsiteAddress.TitleOf(url));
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
