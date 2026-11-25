using MediaStation.Core.Config;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 12.3 (AD-6, AD-10, DW-160): the <c>matches</c> patterns of a driver manifest, the origin check of the main frame
/// URL at adoption (scheme and host, the path and the port do not count) and the origin written to the log.
/// </summary>
public class MatchPatternTests
{
    private static DriverManifest Netflix(params string[] matches) =>
        new("netflix", matches.Length == 0 ? ["https://www.netflix.com/*"] : matches, "https://www.netflix.com/browse", "0.0.0");

    // ── Syntax ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("https://www.netflix.com/*")]
    [InlineData("https://www.netflix.com/")]
    [InlineData("https://www.netflix.com/browse")]
    [InlineData("http://example.com/*")]
    [InlineData("*://example.com/*")]
    [InlineData("https://*.netflix.com/*")]
    [InlineData("https://*/*")]
    [InlineData("https://127.0.0.1/*")]
    public void Valid_patterns_have_no_reason(string pattern) => Assert.Null(MatchPattern.Validate(pattern));

    [Theory]
    [InlineData("", "pusty")]
    [InlineData("   ", "pusty")]
    [InlineData("<all_urls>", "<all_urls>")]
    [InlineData("www.netflix.com/*", "://")]
    [InlineData("ftp://www.netflix.com/*", "schemat")]
    [InlineData("edge://newtab/*", "schemat")]
    [InlineData("file:///C:/*", "schemat")]
    [InlineData("https://www.netflix.com", "ścieżki")]
    [InlineData("https:///*", "pusty host")]
    [InlineData("https://www.netflix.com:443/*", "port")]
    [InlineData("https://*:8080/*", "port")]
    [InlineData("https://www.*.com/*", "*")]
    [InlineData("https://*netflix.com/*", "*")]
    [InlineData("https://www.net flix.com/*", "biały")]
    [InlineData("https://www_netflix!.com/*", "nie jest nazwą hosta")]
    public void Invalid_patterns_are_named(string pattern, string reasonPart)
    {
        var reason = MatchPattern.Validate(pattern);

        Assert.NotNull(reason);
        Assert.Contains(reasonPart, reason, StringComparison.Ordinal);
    }

    // ── Matching: scheme and host only ────────────────────────────────────────

    [Theory]
    [InlineData("https://www.netflix.com/*", "https://www.netflix.com/browse", true)]
    [InlineData("https://www.netflix.com/*", "https://www.netflix.com/watch/81234567?trackId=1#t", true)]
    [InlineData("https://www.netflix.com/browse", "https://www.netflix.com/watch/1", true)]
    [InlineData("https://www.netflix.com/*", "https://WWW.Netflix.COM/browse", true)]
    [InlineData("https://www.netflix.com/*", "https://www.netflix.com:8443/browse", true)]
    [InlineData("https://www.netflix.com/*", "http://www.netflix.com/browse", false)]
    [InlineData("https://www.netflix.com/*", "https://netflix.com/browse", false)]
    [InlineData("https://www.netflix.com/*", "https://www.netflix.com.evil.example/browse", false)]
    [InlineData("https://*.netflix.com/*", "https://netflix.com/", true)]
    [InlineData("https://*.netflix.com/*", "https://www.netflix.com/", true)]
    [InlineData("https://*.netflix.com/*", "https://a.b.netflix.com/", true)]
    [InlineData("https://*.netflix.com/*", "https://evilnetflix.com/", false)]
    [InlineData("*://example.com/*", "http://example.com/", true)]
    [InlineData("*://example.com/*", "https://example.com/", true)]
    [InlineData("*://example.com/*", "ftp://example.com/", false)]
    [InlineData("https://*/*", "https://anything.example/", true)]
    [InlineData("https://*/*", "edge://newtab/", false)]
    [InlineData("*://*/*", "about:blank", false)]
    public void Only_the_scheme_and_the_host_count(string pattern, string url, bool expected) =>
        Assert.Equal(expected, MatchPattern.Matches(pattern, new Uri(url)));

    [Fact]
    public void An_invalid_pattern_matches_nothing() =>
        Assert.False(MatchPattern.Matches("https://www.netflix.com", new Uri("https://www.netflix.com/browse")));

    // ── Document of the app (DriverManifest.IsAppDocument) ────────────────────

    [Theory]
    [InlineData("https://www.netflix.com/browse")]
    [InlineData("https://www.netflix.com/watch/1")]
    [InlineData("https://www.netflix.com/pl/login")]
    public void Netflix_pages_are_documents_of_the_app(string url) => Assert.True(Netflix().IsAppDocument(url));

    [Theory]
    [InlineData("edge://newtab/")]
    [InlineData("about:blank")]
    [InlineData("https://ntp.msn.com/edge/ntp?locale=pl-PL&title=Nowa%20karta")]
    [InlineData("chrome-error://chromewebdata/")]
    [InlineData("chrome://newtab/")]
    [InlineData("http://www.netflix.com/browse")]
    [InlineData("https://help.netflix.com/")]
    public void Known_urls_outside_the_patterns_are_foreign(string url) => Assert.False(Netflix().IsAppDocument(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("/browse")]
    [InlineData("not a url")]
    public void Unknown_or_unparsable_urls_are_unknown(string? url) => Assert.Null(Netflix().IsAppDocument(url));

    [Fact]
    public void Any_pattern_of_the_manifest_is_enough() =>
        Assert.True(Netflix("https://www.netflix.com/*", "https://*.nflxext.com/*").IsAppDocument("https://assets.nflxext.com/x"));

    // ── Host: exact, with one trailing dot ignored (DW-206) ───────────────────

    [Theory]
    [InlineData("https://www.netflix.com./browse")]
    [InlineData("https://WWW.NETFLIX.COM./")]
    [InlineData("https://www.netflix.com.:443/watch/1")]
    public void One_trailing_dot_of_the_host_is_the_same_host(string url) => Assert.True(Netflix().IsAppDocument(url));

    [Theory]
    [InlineData("https://www.netflix.com.evil.example/")]
    [InlineData("https://netflix.com/")]
    [InlineData("https://netflix.com./")]
    [InlineData("https://xwww.netflix.com./")]
    public void Anything_but_one_trailing_dot_is_foreign_for_an_exact_host(string url) => Assert.False(Netflix().IsAppDocument(url));

    [Fact]
    public void The_trailing_dot_counts_for_subdomain_and_any_host_patterns_too()
    {
        Assert.True(MatchPattern.Matches("https://*.netflix.com/*", new Uri("https://help.netflix.com./")));
        Assert.True(MatchPattern.Matches("https://*.netflix.com/*", new Uri("https://netflix.com./")));
        Assert.True(MatchPattern.Matches("https://*/*", new Uri("https://www.netflix.com./")));
    }

    [Theory]
    [InlineData("https://www.netflix.com../browse")]
    [InlineData("https://./")]
    public void A_host_with_two_trailing_dots_or_only_a_dot_is_never_a_document_of_the_app(string url) => Assert.NotEqual(true, Netflix().IsAppDocument(url));

    [Fact]
    public void Shipped_netflix_manifest_takes_the_bare_host_but_not_other_subdomains()
    {
        var file = Path.Combine(RepoRoot(), "web", "page", "drivers", "netflix", "manifest.json");
        var manifest = DriverManifest.Parse(File.ReadAllText(file), "netflix").Manifest!;

        Assert.True(manifest.IsAppDocument("https://netflix.com/watch/1"));
        Assert.True(manifest.IsAppDocument("https://www.netflix.com./browse"));
        Assert.True(manifest.IsAppDocument("https://www.netflix.com/browse"));
        Assert.False(manifest.IsAppDocument("https://help.netflix.com/"));
        Assert.False(manifest.IsAppDocument("https://netflix.com.evil.example/"));
        Assert.False(manifest.IsAppDocument("http://netflix.com/"));
        Assert.Equal("https://www.netflix.com/browse", manifest.StartUrl);
    }

    // ── Frame classification (DW-204) ─────────────────────────────────────────

    private const string ErrorPage = "chrome-error://chromewebdata/";

    [Fact]
    public void An_app_document_is_classified_as_app_without_a_target()
    {
        var frame = Netflix().ClassifyFrame("https://www.netflix.com/watch/1?x=2", null);

        Assert.Equal(FrameKind.App, frame.Kind);
        Assert.Null(frame.NavigateUrl);
        Assert.Null(frame.TargetName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    public void An_unknown_url_is_classified_as_unknown_whatever_the_unreachable_url(string? url)
    {
        var frame = Netflix().ClassifyFrame(url, "https://www.netflix.com/watch/1");

        Assert.Equal(FrameKind.Unknown, frame.Kind);
        Assert.Null(frame.NavigateUrl);
        Assert.Null(frame.Origin);
    }

    [Fact]
    public void An_error_page_of_an_app_address_navigates_to_that_exact_address()
    {
        var frame = Netflix().ClassifyFrame(ErrorPage, "https://www.netflix.com/watch/1?x=2");

        Assert.Equal(FrameKind.Foreign, frame.Kind);
        Assert.Equal("https://www.netflix.com/watch/1?x=2", frame.NavigateUrl);
        Assert.Equal("unreachableUrl", frame.TargetName);
        Assert.Equal("chrome-error:", frame.Origin);
        Assert.Equal("https://www.netflix.com", frame.UnreachableOrigin);
    }

    [Theory]
    [InlineData("http://127.0.0.1:1/", "http://127.0.0.1:1")]
    [InlineData("https://help.netflix.com/x?y=1", "https://help.netflix.com")]
    public void An_error_page_of_a_foreign_address_navigates_to_the_start_url_and_keeps_its_origin(string unreachable, string origin)
    {
        var frame = Netflix().ClassifyFrame(ErrorPage, unreachable);

        Assert.Equal(FrameKind.Foreign, frame.Kind);
        Assert.Equal("https://www.netflix.com/browse", frame.NavigateUrl);
        Assert.Equal("startUrl", frame.TargetName);
        Assert.Equal(origin, frame.UnreachableOrigin);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    public void An_error_page_without_a_usable_address_navigates_to_the_start_url(string? unreachable)
    {
        var frame = Netflix().ClassifyFrame(ErrorPage, unreachable);

        Assert.Equal(FrameKind.Foreign, frame.Kind);
        Assert.Equal("startUrl", frame.TargetName);
        Assert.Null(frame.UnreachableOrigin);
    }

    [Theory]
    [InlineData("edge://newtab/")]
    [InlineData("about:blank")]
    [InlineData("https://ntp.msn.com/edge/ntp?x=1")]
    public void An_unreachable_url_next_to_any_other_scheme_means_nothing(string url)
    {
        var frame = Netflix().ClassifyFrame(url, "https://www.netflix.com/watch/1");

        Assert.Equal(FrameKind.Foreign, frame.Kind);
        Assert.Equal("https://www.netflix.com/browse", frame.NavigateUrl);
        Assert.Equal("startUrl", frame.TargetName);
        Assert.Null(frame.UnreachableOrigin);
    }

    [Fact]
    public void The_error_page_scheme_is_matched_without_regard_to_case()
    {
        var frame = Netflix().ClassifyFrame("CHROME-ERROR://chromewebdata/", "https://www.netflix.com/watch/1");

        Assert.Equal("unreachableUrl", frame.TargetName);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("MediaStation.slnx not found above " + AppContext.BaseDirectory);
    }

    // ── Origin for the log ────────────────────────────────────────────────────

    [Theory]
    [InlineData("https://ntp.msn.com/edge/ntp?locale=pl-PL&title=Nowa%20karta", "https://ntp.msn.com")]
    [InlineData("https://www.netflix.com/watch/1?trackId=2#x", "https://www.netflix.com")]
    [InlineData("https://user:secret@www.netflix.com/browse", "https://www.netflix.com")]
    [InlineData("https://WWW.NETFLIX.COM/", "https://www.netflix.com")]
    [InlineData("https://www.netflix.com:443/", "https://www.netflix.com")]
    [InlineData("http://localhost:8080/a/b", "http://localhost:8080")]
    [InlineData("edge://newtab/", "edge:")]
    [InlineData("about:blank", "about:")]
    [InlineData("chrome-error://chromewebdata/", "chrome-error:")]
    [InlineData("EDGE://newtab/", "edge:")]
    public void Log_origin_never_has_a_path_or_a_query(string url, string expected) =>
        Assert.Equal(expected, MatchPattern.LogOrigin(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    public void Log_origin_of_an_unknown_url_is_null(string? url) => Assert.Null(MatchPattern.LogOrigin(url));
}
