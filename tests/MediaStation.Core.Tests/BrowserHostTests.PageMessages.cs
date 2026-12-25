using System.Text.Json;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    // ── Page protocol i manifest (Core) ───────────────────────────────────────

    [Fact]
    public void Hello_envelope_v1_is_parsed()
    {
        var parsed = PageProtocol.Parse("""{ "v": 1, "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": null, "webdriver": false } }""");

        Assert.Equal(new PageHello("netflix", null, false), parsed.Hello);
        Assert.Null(parsed.Reason);
    }

    [Theory]
    [InlineData("profiles", PageScreenName.Profiles, true)]
    [InlineData("browse", PageScreenName.Browse, true)]
    [InlineData("modal", PageScreenName.Modal, false)]
    [InlineData("title", PageScreenName.Title, false)]
    [InlineData("search", PageScreenName.Search, false)]
    [InlineData("watch", PageScreenName.Watch, false)]
    [InlineData("limit", PageScreenName.Limit, true)]
    [InlineData("error", PageScreenName.Error, true)]
    public void Screen_envelope_v1_is_parsed(string name, PageScreenName expected, bool root)
    {
        var parsed = PageProtocol.Parse($$"""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "{{name}}", "root": {{(root ? "true" : "false")}} } }""");

        Assert.Equal(new PageScreen(expected, root), parsed.Screen);
        Assert.Null(parsed.Hello);
        Assert.Null(parsed.Reason);
    }

    // Dodatkowe pola payloadu są wstecznie zgodne (AD-7), jak w innych kontraktach.
    [Fact]
    public void Screen_payload_ignores_extra_fields()
    {
        var parsed = PageProtocol.Parse("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "watch", "root": false, "x": 1 } }""");

        Assert.Equal(new PageScreen(PageScreenName.Watch, false), parsed.Screen);
    }

    [Fact]
    public void Hello_result_has_no_screen()
    {
        Assert.Null(PageProtocol.Parse("""{ "v": 1, "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": null, "webdriver": false } }""").Screen);
    }

    [Theory]
    [InlineData("""{ "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", "envelope")]
    [InlineData("""{ "v": "1", "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", "envelope")]
    [InlineData("""{ "v": 1.5, "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", "envelope")]
    [InlineData("""{ "v": null, "type": "hello", "id": null, "payload": null }""", "envelope")]
    [InlineData("""{ "v": 1, "id": null, "payload": null }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "", "id": null, "payload": null }""", "envelope")]
    [InlineData("""{ "v": 1, "type": 3, "id": null, "payload": null }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "hello", "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "hello", "id": "", "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "hello", "id": 7, "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "hello", "id": null }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "bogus", "id": null, "payload": {} }""", "type")]
    [InlineData("""{ "v": 1, "type": "Screen", "id": null, "payload": { "name": "browse", "root": true } }""", "type")]
    [InlineData("""{ "v": 1, "type": "screen", "id": "x" }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b", "payload": { "handled": "x" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b", "payload": { "handled": 1 } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b", "payload": { "handled": null } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b", "payload": { "Handled": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b", "payload": {} }""", "payload")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b", "payload": null }""", "payload")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b", "payload": true }""", "payload")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": null, "payload": { "handled": true } }""", "id")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": null, "payload": "x" }""", "id")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "", "payload": { "handled": true } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": 7, "payload": { "handled": true } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "backResult", "payload": { "handled": true } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "backResult", "id": "b" }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "BackResult", "id": "b", "payload": { "handled": true } }""", "type")]
    [InlineData("""{ "v": 1, "type": "back", "id": "b", "payload": null }""", "type")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": "7", "payload": { "key": "Space" } }""", "id")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": "7", "payload": "x" }""", "id")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": "", "payload": { "key": "Space" } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "payload": { "key": "Space" } }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null }""", "envelope")]
    [InlineData("""{ "v": 1, "type": "TrustedKey", "id": null, "payload": { "key": "Space" } }""", "type")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null, "payload": {} }""", "payload")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null, "payload": { "Key": "Space" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null, "payload": { "key": 5 } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null, "payload": { "key": null } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null, "payload": { "key": ["Space"] } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null, "payload": null }""", "payload")]
    [InlineData("""{ "v": 1, "type": "trustedKey", "id": null, "payload": "Space" }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": "7", "payload": { "name": "browse", "root": true } }""", "id")]
    [InlineData("""{ "v": 1, "type": "screen", "id": "7", "payload": "x" }""", "id")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": {} }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": null }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": "browse" }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": [] }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "other", "root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "Browse", "root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "browse,error", "root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": 1, "root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": null, "root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "browse" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "browse", "root": "x" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "browse", "root": 1 } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "browse", "root": null } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "Name": "browse", "Root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "browse", "name": "error", "root": true } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "hello", "id": "7", "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", "id")]
    [InlineData("""{ "v": 1, "type": "hello", "id": "7", "payload": "x" }""", "id")]
    [InlineData("""{ "v": 1, "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": "0" } }""", "payload")]
    [InlineData("""{ "v": 1, "type": "hello", "id": null, "payload": "x" }""", "payload")]
    [InlineData("""{ "v": 1, "type": "hello", "id": null, "payload": null }""", "payload")]
    [InlineData("junk", "unparsable")]
    [InlineData("[1]", "unparsable")]
    [InlineData("", "unparsable")]
    [InlineData("   ", "unparsable")]
    public void Bad_page_messages_are_rejected_with_a_reason(string json, string reason)
    {
        var parsed = PageProtocol.Parse(json);

        Assert.Null(parsed.Hello);
        Assert.Null(parsed.Screen);
        Assert.Null(parsed.BackResult);
        Assert.Null(parsed.TrustedKey);
        Assert.Null(parsed.Id);
        Assert.Equal(reason, parsed.Reason);
        Assert.Null(parsed.Version);
    }

    // `key` to dowolny string: listę trzyma host, a dodatkowe pola payloadu są wstecznie zgodne (AD-7).
    [Theory]
    [InlineData("Space")]
    [InlineData("Escape")]
    [InlineData("")]
    public void Trusted_key_envelope_v1_is_parsed_with_any_string_key(string key)
    {
        var parsed = PageProtocol.Parse($$"""{ "v": 1, "type": "trustedKey", "id": null, "payload": { "key": "{{key}}", "extra": 1 } }""");

        Assert.Equal(new PageTrustedKey(key), parsed.TrustedKey);
        Assert.Null(parsed.Hello);
        Assert.Null(parsed.Screen);
        Assert.Null(parsed.BackResult);
        Assert.Null(parsed.Id);
        Assert.Null(parsed.Reason);
    }

    [Fact]
    public void Trusted_key_of_another_major_version_is_rejected_as_version()
    {
        var parsed = PageProtocol.Parse("""{ "v": 2, "type": "trustedKey", "id": null, "payload": { "key": "Space" } }""");

        Assert.Equal("version", parsed.Reason);
        Assert.Equal(2, parsed.Version);
        Assert.Null(parsed.TrustedKey);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Back_result_envelope_v1_is_parsed_with_its_id(bool handled)
    {
        var parsed = PageProtocol.Parse($$"""{ "v": 1, "type": "backResult", "id": "x-b7", "payload": { "handled": {{(handled ? "true" : "false")}}, "extra": 1 } }""");

        Assert.Equal(new PageBackResult(handled), parsed.BackResult);
        Assert.Equal("x-b7", parsed.Id);
        Assert.Null(parsed.Hello);
        Assert.Null(parsed.Screen);
        Assert.Null(parsed.Reason);
    }

    [Theory]
    [InlineData("""{ "v": 1, "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": null, "webdriver": false } }""")]
    [InlineData("""{ "v": 1, "type": "screen", "id": null, "payload": { "name": "browse", "root": true } }""")]
    public void Hello_and_screen_have_no_id_and_no_back_result(string json)
    {
        var parsed = PageProtocol.Parse(json);

        Assert.Null(parsed.Id);
        Assert.Null(parsed.BackResult);
        Assert.Null(parsed.Reason);
    }

    [Fact]
    public void Back_result_of_another_major_version_is_rejected_as_version()
    {
        var parsed = PageProtocol.Parse("""{ "v": 2, "type": "backResult", "id": "x", "payload": { "handled": true } }""");

        Assert.Equal("version", parsed.Reason);
        Assert.Equal(2, parsed.Version);
        Assert.Null(parsed.BackResult);
    }

    // `version` wygrywa z każdą inną wadą koperty, bo strona innej wersji może mieć inny kształt.
    [Theory]
    [InlineData("""{ "v": 2, "type": "hello", "id": null, "payload": { "service": "netflix", "driverVersion": "0", "webdriver": false } }""", 2)]
    [InlineData("""{ "v": 2 }""", 2)]
    [InlineData("""{ "v": 0, "type": "", "id": 5 }""", 0)]
    [InlineData("""{ "v": -3, "type": "hello", "id": null, "payload": null }""", -3)]
    public void Other_integer_major_version_is_rejected_as_version_with_the_value(string json, int version)
    {
        var parsed = PageProtocol.Parse(json);

        Assert.Null(parsed.Hello);
        Assert.Equal("version", parsed.Reason);
        Assert.Equal(version, parsed.Version);
    }

    [Fact]
    public void Page_envelope_record_carries_every_field()
    {
        using var document = JsonDocument.Parse("""{ "handled": true }""");
        var envelope = new PageEnvelope(1, "backResult", "7", document.RootElement.Clone());

        Assert.Equal(1, envelope.V);
        Assert.Equal("backResult", envelope.Type);
        Assert.Equal("7", envelope.Id);
        Assert.True(envelope.Payload.GetProperty("handled").GetBoolean());
    }

    [Fact]
    public void Manifest_is_parsed()
    {
        var parsed = DriverManifest.Parse(ManifestJson, "netflix");

        Assert.Null(parsed.Reason);
        Assert.Equal("netflix", parsed.Manifest!.Service);
        Assert.Equal(["https://www.netflix.com/*"], parsed.Manifest.Matches);
        Assert.Equal(StartUrl, parsed.Manifest.StartUrl);
        Assert.Equal("0.0.0", parsed.Manifest.DriverVersion);
    }

    [Theory]
    [InlineData("""{ "service": "prime", "matches": ["https://a.example/*"], "startUrl": "https://a.example/", "driverVersion": "1" }""", "różni się")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example/*"], "startUrl": "http://a.example/", "driverVersion": "1" }""", "https")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example/*"], "startUrl": "/browse", "driverVersion": "1" }""", "https")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example/*"], "startUrl": "https://a.example/" }""", "driverVersion")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example/*"], "startUrl": "https://a.example/", "driverVersion": "1", "x": 1 }""", "nieznane pole")]
    [InlineData("""{ "service": "netflix", "matches": [], "startUrl": "https://a.example/", "driverVersion": "1" }""", "nie może być puste")]
    [InlineData("""{ "service": "netflix", "startUrl": "https://a.example/", "driverVersion": "1" }""", "matches")]
    [InlineData("junk", "JSON")]
    // Ticket 12.3 (AD-6): every pattern in the Chromium syntax and the start URL inside one of them.
    [InlineData("""{ "service": "netflix", "matches": ["a.example/*"], "startUrl": "https://a.example/", "driverVersion": "1" }""", "wzorzec „a.example/*”")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example:443/*"], "startUrl": "https://a.example/", "driverVersion": "1" }""", "port")]
    [InlineData("""{ "service": "netflix", "matches": ["<all_urls>"], "startUrl": "https://a.example/", "driverVersion": "1" }""", "<all_urls>")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example"], "startUrl": "https://a.example/", "driverVersion": "1" }""", "ścieżki")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example/*", "edge://newtab/*"], "startUrl": "https://a.example/", "driverVersion": "1" }""", "schemat")]
    [InlineData("""{ "service": "netflix", "matches": ["https://a.example/*"], "startUrl": "https://b.example/", "driverVersion": "1" }""", "nie pasuje do żadnego wzorca")]
    [InlineData("""{ "service": "netflix", "matches": ["http://a.example/*"], "startUrl": "https://a.example/", "driverVersion": "1" }""", "nie pasuje do żadnego wzorca")]
    public void Bad_manifest_is_rejected(string json, string reasonPart)
    {
        var parsed = DriverManifest.Parse(json, "netflix");

        Assert.Null(parsed.Manifest);
        Assert.Contains(reasonPart, parsed.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Manifest_start_url_inside_a_subdomain_pattern_is_accepted()
    {
        var parsed = DriverManifest.Parse("""{ "service": "netflix", "matches": ["https://*.a.example/*", "*://login.b.example/*"], "startUrl": "https://www.a.example/start?x=1", "driverVersion": "1" }""", "netflix");

        Assert.Null(parsed.Reason);
        Assert.Equal(["https://*.a.example/*", "*://login.b.example/*"], parsed.Manifest!.Matches);
    }

    // Manifesty kopiowane do page\drivers\<service>\ muszą przejść ten sam ścisły odczyt co przy starcie; the e2e sample driver of the live checks too.
    [Fact]
    public void Shipped_driver_manifests_parse_under_their_folder_name()
    {
        var manifests = new[] { Path.Combine("web", "page", "drivers"), Path.Combine("tools", "samples", "page", "drivers") }
            .SelectMany(dir => Directory.EnumerateFiles(Path.Combine(RepoRoot(), dir), "manifest.json", SearchOption.AllDirectories))
            .ToList();

        Assert.Contains(manifests, f => Path.GetFileName(Path.GetDirectoryName(f)) == "netflix");
        Assert.Contains(manifests, f => Path.GetFileName(Path.GetDirectoryName(f)) == "browserhost-sample");
        foreach (var file in manifests)
        {
            var service = Path.GetFileName(Path.GetDirectoryName(file))!;
            var parsed = DriverManifest.Parse(File.ReadAllText(file), service);
            Assert.True(parsed.Manifest is not null, $"{file}: {parsed.Reason}");
        }
    }

    // Ticket 11.5 (AD-6, AD-13 "Manifest kontroli"): the slow start page of the live checks is `https://<service>.mediastation.invalid/`, so the real
    // parser accepts the manifest Write-SlowPageDriver writes (tools/MediaStation.Checks.psm1; check-checks-module.ps1 compares its output with this
    // file). DriverManifest.Parse stays https-only: Bad_manifest_is_rejected above still refuses an http start URL.
    [Fact]
    public void Check_slow_page_driver_fixture_parses()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "tools", "fixtures", "slow-page-driver.manifest.json"));

        var parsed = DriverManifest.Parse(text, "slow-check");

        Assert.Null(parsed.Reason);
        Assert.Equal("slow-check", parsed.Manifest!.Service);
        Assert.Equal("https://slow-check.mediastation.invalid/", parsed.Manifest.StartUrl);
        Assert.Equal(["https://slow-check.mediastation.invalid/*"], parsed.Manifest.Matches);
        Assert.Equal("0.0.0", parsed.Manifest.DriverVersion);
    }

    [Fact]
    public async Task Hello_from_the_page_is_logged_with_webdriver()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0.0.0","webdriver":false}}""");
        var hello = await h.WaitLog("pageHello");

        Assert.Equal(LogLevel.Info, hello.Level);
        Assert.Equal("browser", hello.Src);
        Assert.Equal(AppId, hello.Data!["appId"]);
        Assert.Equal("netflix", hello.Data["service"]);
        Assert.Equal("0.0.0", hello.Data["driverVersion"]);
        Assert.False((bool)hello.Data["webdriver"]!);
    }

    [Theory]
    [InlineData("browse", true)]
    [InlineData("watch", false)]
    public async Task Screen_from_the_page_is_logged_with_the_protocol_name_and_root(string name, bool root)
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", $$$"""{"v":1,"type":"screen","id":null,"payload":{"name":"{{{name}}}","root":{{{(root ? "true" : "false")}}}}}""");
        var screen = await h.WaitLog("pageScreen");

        Assert.Equal(LogLevel.Info, screen.Level);
        Assert.Equal("browser", screen.Src);
        Assert.Equal(AppId, screen.Data!["appId"]);
        Assert.Equal(name, screen.Data["name"]);
        Assert.Equal(root, screen.Data["root"]);
        Assert.Equal(3, screen.Data.Count);

        // Po wpisie fakt dla trybu `--smoke` (story 7.23); fakty cyklu życia się nie zmieniają, a Orchestrator go ignoruje.
        await Eventually(() => h.PostedAll.Any(message => message is PageScreenReported));
        Assert.Equal(new PageScreenReported(AppId, new PageScreen(Enum.Parse<PageScreenName>(name, ignoreCase: true), root)), h.PostedAll[^1]);
        Assert.Equal(2, h.Posted.Count);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    [Fact]
    public async Task Bad_screen_posts_no_screen_fact()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", """{"v":1,"type":"screen","id":null,"payload":{"name":"other","root":true}}""");
        await h.WaitLog("pageMessageRejected");
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");

        Assert.DoesNotContain(h.PostedAll, message => message is PageScreenReported);
    }

    [Theory]
    [InlineData("__msBridge", """{"v":1,"type":"screen","id":null,"payload":{"name":"other","root":true}}""", "payload")]
    [InlineData("__msBridge", """{"v":1,"type":"screen","id":null,"payload":{"name":"Browse","root":true}}""", "payload")]
    [InlineData("__msBridge", """{"v":1,"type":"screen","id":null,"payload":{"name":"browse"}}""", "payload")]
    [InlineData("__msBridge", """{"v":1,"type":"screen","id":null,"payload":{"name":"browse","root":"x"}}""", "payload")]
    [InlineData("__msBridge", """{"v":1,"type":"screen","id":null,"payload":null}""", "payload")]
    [InlineData("__msBridge", """{"v":1,"type":"screen","id":"7","payload":{"name":"browse","root":true}}""", "id")]
    [InlineData("__msBridge", """{"v":1,"type":"bogus","id":null,"payload":{}}""", "type")]
    [InlineData("__msBridge", """{"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""", "envelope")]
    [InlineData("__msBridge", """{"v":1,"type":"hello","id":"7","payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""", "id")]
    [InlineData("__msBridge", "junk", "unparsable")]
    [InlineData("__other", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""", "binding")]
    public async Task Bad_page_message_is_logged_as_rejected_and_the_session_continues(string binding, string payload, string reason)
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding(binding, payload);
        var rejected = await h.WaitLog("pageMessageRejected");
        h.Transport.PushBinding("__msBridge", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""");
        await h.WaitLog("pageHello");

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(AppId, rejected.Data!["appId"]);
        Assert.Equal(reason, rejected.Data["reason"]);
        Assert.Equal(2, h.Posted.Count);
    }

    // AD-7, DW-54: każda koperta z innym major `v` to wpis w logu, a fakt dla Orchestratora idzie raz na sesję.
    [Fact]
    public async Task Other_major_version_twice_logs_twice_and_posts_page_version_rejected_once()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", HelloV2);
        h.Transport.PushBinding("__msBridge", """{"v":2,"type":"screen","id":null,"payload":null}""");
        await Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageMessageRejected") == 2);
        h.Transport.PushBinding("__msBridge", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0","webdriver":false}}""");
        await h.WaitLog("pageHello");

        var rejected = h.Log.Entries.Where(e => e.Msg == "pageMessageRejected").ToArray();
        Assert.All(rejected, entry =>
        {
            Assert.Equal(LogLevel.Warn, entry.Level);
            Assert.Equal("browser", entry.Src);
            Assert.Equal(AppId, entry.Data!["appId"]);
            Assert.Equal("version", entry.Data["reason"]);
            Assert.Equal(2, entry.Data["v"]);
        });
        Assert.Equal(
            [new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), new CommandCompleted(7), new PageVersionRejected(AppId, 2)],
            h.Posted);
    }

    [Fact]
    public async Task Page_version_rejected_while_foreground_fails_the_tile_and_home_still_shows_the_shell()
    {
        var (orchestrator, _) = OrchestratorTestSupport.Started();
        OrchestratorTestSupport.Foreground(orchestrator, AppId);
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", HelloV2);
        await h.WaitPosted(3);
        var failed = orchestrator.Handle(Assert.IsType<PageVersionRejected>(h.Posted[2]));

        Assert.Equal(AppLifecycleState.Failed, OrchestratorTestSupport.StateOf(failed.Snapshot!, AppId));
        Assert.Contains(failed.Commands, command => command is ShowShell);
        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.Contains(home.Commands, command => command is ShowShell);
        Assert.Equal(AppLifecycleState.Failed, OrchestratorTestSupport.StateOf(home.Snapshot!, AppId));
    }

    [Fact]
    public async Task Binding_is_re_added_only_after_main_frame_navigation()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"child","parentId":"main","url":"https://x/"},"type":"Navigation"}}""");
        h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://www.netflix.com/browse"},"type":"Navigation"}}""");
        await Eventually(() => h.Transport.Methods().Length == 6);
        await Task.Delay(100, Ct);

        Assert.Equal([.. StartSetup, "Runtime.addBinding"], h.Transport.Methods());
        Assert.DoesNotContain("Runtime.enable", h.Transport.Methods());
    }

    [Fact]
    public async Task Failed_binding_refresh_is_only_a_warning()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.FailMethod = "Runtime.addBinding";
        h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://x/"}}}""");
        var warn = await h.WaitLog("bindingRefreshFailed");

        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(["appId", "reason"], warn.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(2, h.Posted.Count);
    }

    [Fact]
    public async Task Each_main_frame_navigation_re_adds_only_the_binding_and_never_the_script()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://www.netflix.com/browse"}}}""");
        h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://www.netflix.com/title/1"}}}""");
        await Eventually(() => h.Transport.Methods().Length == 7);
        await Task.Delay(100, Ct);

        Assert.Equal([.. StartSetup, "Runtime.addBinding", "Runtime.addBinding"], h.Transport.Methods());
    }

    [Fact]
    public async Task Binding_refresh_cut_by_a_closing_socket_is_silent()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.HoldMethod = "Runtime.addBinding";
        h.Transport.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://x/"}}}""");
        await Eventually(() => h.Transport.Methods().Length == 6);
        h.Transport.Close();
        await h.WaitLog("cdpClosed");
        await Task.Delay(100, Ct);

        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "bindingRefreshFailed");
    }

    // ── media [story 7.23] ────────────────────────────────────────────────────

    private static string MediaEnvelope(string payload, string id = "null") => $$"""{"v":1,"type":"media","id":{{id}},"payload":{{payload}}}""";

    [Theory]
    [InlineData("""{"height":1080,"keySystem":"com.microsoft.playready.recommendation"}""", 1080, "com.microsoft.playready.recommendation")]
    [InlineData("""{"height":0,"keySystem":null}""", 0, null)]
    [InlineData("""{"height":2160,"keySystem":"com.widevine.alpha","extra":1}""", 2160, "com.widevine.alpha")]
    public void Media_is_parsed(string payload, int height, string? keySystem)
    {
        var parsed = PageProtocol.Parse(MediaEnvelope(payload));

        Assert.Equal(new PageMedia(height, keySystem), parsed.Media);
        Assert.Null(parsed.Reason);
        Assert.Null(parsed.Hello);
        Assert.Null(parsed.Screen);
        Assert.Null(parsed.Playback);
        Assert.Null(parsed.TextFocus);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"x\"")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"height":1080}""")]
    [InlineData("""{"keySystem":null}""")]
    [InlineData("""{"height":null,"keySystem":null}""")]
    [InlineData("""{"height":-1,"keySystem":null}""")]
    [InlineData("""{"height":1080.5,"keySystem":null}""")]
    [InlineData("""{"height":720.0,"keySystem":null}""")]
    [InlineData("""{"height":"1080","keySystem":null}""")]
    [InlineData("""{"height":1e999,"keySystem":null}""")]
    [InlineData("""{"height":1080,"keySystem":""}""")]
    [InlineData("""{"height":1080,"keySystem":"  "}""")]
    [InlineData("""{"height":1080,"keySystem":5}""")]
    [InlineData("""{"Height":1080,"keySystem":null}""")]
    [InlineData("""{"height":1080,"height":720,"keySystem":null}""")]
    public void Media_payload_that_is_not_the_record_is_rejected(string payload)
    {
        var parsed = PageProtocol.Parse(MediaEnvelope(payload));

        Assert.Equal("payload", parsed.Reason);
        Assert.Null(parsed.Media);
    }

    [Fact]
    public void Media_with_an_id_is_rejected_as_id()
    {
        Assert.Equal("id", PageProtocol.Parse(MediaEnvelope("""{"height":1080,"keySystem":null}""", "\"7\"")).Reason);
        Assert.Equal("id", PageProtocol.Parse(MediaEnvelope("\"x\"", "\"7\"")).Reason);
        Assert.Equal("envelope", PageProtocol.Parse(MediaEnvelope("""{"height":1080,"keySystem":null}""", "\"\"")).Reason);
        Assert.Equal("type", PageProtocol.Parse("""{"v":1,"type":"Media","id":null,"payload":{"height":1080,"keySystem":null}}""").Reason);
    }

    [Fact]
    public async Task Media_fact_is_logged_and_posted_without_ending_anything()
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", MediaEnvelope("""{"height":1080,"width":1920,"keySystem":"com.microsoft.playready.recommendation","x":"tajne"}"""));
        var entry = await h.WaitLog("pageMedia");
        await Eventually(() => h.PostedAll.Any(message => message is PageMediaReported));

        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("browser", entry.Src);
        Assert.Equal(["appId", "height", "width", "keySystem"], entry.Data!.Keys);
        Assert.Equal(AppId, entry.Data["appId"]);
        Assert.Equal(1080, entry.Data["height"]);
        Assert.Equal(1920, entry.Data["width"]);
        Assert.Equal("com.microsoft.playready.recommendation", entry.Data["keySystem"]);
        Assert.Equal(new PageMediaReported(AppId, new PageMedia(1080, "com.microsoft.playready.recommendation", 1920)), h.PostedAll[^1]);
        Assert.Equal(2, h.Posted.Count);
        Assert.Equal(0, h.SessionReadyCount);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    // Ticket 11.8: `width` is optional and backward compatible, so an old PageRuntime (no field) and an explicit `null` are accepted with a null width.
    [Theory]
    [InlineData("""{"height":800,"keySystem":null}""")]
    [InlineData("""{"height":800,"width":null,"keySystem":null}""")]
    public async Task Media_without_a_width_is_accepted_with_a_null_width(string payload)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", MediaEnvelope(payload));
        var entry = await h.WaitLog("pageMedia");
        await Eventually(() => h.PostedAll.Any(message => message is PageMediaReported));

        Assert.Null(entry.Data!["width"]);
        Assert.Equal(new PageMediaReported(AppId, new PageMedia(800, null)), h.PostedAll[^1]);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMessageRejected");
    }

    [Theory]
    [InlineData("""{"height":-1,"keySystem":null}""", "null", "payload")]
    [InlineData("""{"height":1080,"keySystem":""}""", "null", "payload")]
    [InlineData("""{"height":1080,"width":-1,"keySystem":null}""", "null", "payload")]
    [InlineData("""{"height":1080,"width":1920.5,"keySystem":null}""", "null", "payload")]
    [InlineData("""{"height":1080,"width":"1920","keySystem":null}""", "null", "payload")]
    [InlineData("""{"height":1080,"keySystem":null}""", "\"7\"", "id")]
    public async Task Bad_media_is_rejected_without_an_event(string payload, string id, string reason)
    {
        using var h = new Harness();
        await Started(h);

        h.Transport.PushBinding("__msBridge", MediaEnvelope(payload, id));
        var rejected = await h.WaitLog("pageMessageRejected");
        await LoopIsAlive(h);

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal(reason, rejected.Data!["reason"]);
        Assert.DoesNotContain(h.PostedAll, message => message is PageMediaReported);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageMedia");
    }

    // Fakty `screen` i `media` mogą przyjść ze starego dokumentu, więc czekanie po reloadzie kończy dopiero `hello` nowego.
    [Theory]
    [InlineData("""{"v":1,"type":"screen","id":null,"payload":{"name":"browse","root":true}}""", "pageScreen")]
    [InlineData("""{"v":1,"type":"media","id":null,"payload":{"height":1080,"keySystem":null}}""", "pageMedia")]
    public async Task Screen_and_media_during_the_wait_after_a_reload_do_not_end_it(string payload, string msg)
    {
        using var h = new Harness();
        var next = new FakeTransport { FrameLoaderId = "L2" };
        h.Reconnects.Enqueue(next);
        await StartOnDocument(h);
        var reloadAt = await ReconnectAndReload(h, h.Transport, next);
        await h.WaitLog("pageReloaded");

        next.PushBinding("__msBridge", payload);
        await h.WaitLog(msg);

        var lost = await AssertLostExactlyAtTheDeadline(h, reloadAt, posted: h.Posted.Count);
        Assert.Equal("helloTimeout", lost.Data!["reason"]);
    }
}
