using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

// Eksport JSON Schema kontraktów Core do web/contracts/schema (AD-16).
// Uruchamia go target BuildWeb (dotnet test --filter Category=SchemaExport) oraz `npm run contracts:export`.
// Eksport w przebiegu testów zamiast osobnego exe: Application Control blokuje świeże niepodpisane pliki wykonywalne.
public class SchemaExportTests
{
    [Fact]
    [Trait("Category", "SchemaExport")]
    public void ExportSchemas_zapisuje_schematy_do_web_contracts_schema()
    {
        var outDir = Path.Combine(FindRepoRoot(), "web", "contracts", "schema");
        Directory.CreateDirectory(outDir);
        var schemas = ContractJson.ExportSchemas();

        foreach (var (fileName, json) in schemas)
        {
            var path = Path.Combine(outDir, fileName);
            var schema = json + "\n";

            // Zapis tylko przy zmianie, żeby nie psuć inkrementalności buildu web.
            if (!File.Exists(path) || File.ReadAllText(path) != schema)
            {
                File.WriteAllText(path, schema, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }

        // Schemat rekordu usuniętego z Core nie może dalej generować typu TS.
        foreach (var stale in Directory.EnumerateFiles(outDir, "*.schema.json"))
        {
            if (!schemas.ContainsKey(Path.GetFileName(stale)))
            {
                File.Delete(stale);
            }
        }

        Assert.NotEmpty(schemas);

        // The own tiles stay on the host (AD-9): no message of the contract carries them (ticket 2.1).
        Assert.All(schemas.Values, json => Assert.DoesNotContain("ownApps", json, StringComparison.OrdinalIgnoreCase));
        foreach (var fileName in schemas.Keys)
        {
            Assert.True(File.Exists(Path.Combine(outDir, fileName)), $"Brak schematu {fileName} w {outDir}.");
        }
    }

    // Ticket 2.4: the Shell gets the types of the new kinds from these two schemas.
    [Theory]
    [InlineData("change-setting.schema.json")]
    [InlineData("apply-preference-change.schema.json")]
    public void The_schemas_hold_the_kinds_of_the_tab_and_of_the_removal(string file)
    {
        var schema = ContractJson.ExportSchemas()[file];

        Assert.Contains("\"setTileCategory\"", schema, StringComparison.Ordinal);
        Assert.Contains("\"removeTile\"", schema, StringComparison.Ordinal);
    }

    // Ticket 2.8: the other windows of an app are an optional list of the window fact.
    [Fact]
    public void The_window_fact_has_an_optional_list_of_other_windows()
    {
        var schema = JsonNode.Parse(ContractJson.ExportSchemas()["app-window-attached.schema.json"])!.AsObject();

        Assert.True(schema["properties"]!.AsObject().ContainsKey("otherHwnds"));
        Assert.DoesNotContain("otherHwnds", schema["required"]!.AsArray().Select(name => name!.GetValue<string>()));
    }

    // Host literals for the L3 harness (AD-19): the deliver expression around the envelope, the page part of the trusted key list
    // and the CDP list and start page of a website tile.
    // The file is not in git (web/contracts/host/ is ignored, like the schemas); types for web/ are in web/contracts/host-literals.d.ts.
    // It is not a schema, so it stays out of ContractJson.ExportSchemas() and the stale-schema loop above never touches it.
    [Fact]
    [Trait("Category", "SchemaExport")]
    public void ExportHostLiterals_zapisuje_literaly_transportu_do_web_contracts_host()
    {
        var outDir = Path.Combine(FindRepoRoot(), "web", "contracts", "host");
        Directory.CreateDirectory(outDir);
        var path = Path.Combine(outDir, "host-literals.json");

        // Keys in Ordinal order and the key parameters from the functions the host sends with, so the file cannot drift from the host.
        var trusted = new JsonObject();
        foreach (var name in BrowserHost.TrustedKeys.Keys.Order(StringComparer.Ordinal))
        {
            var key = BrowserHost.TrustedKeys[name];
            trusted[name] = new JsonObject
            {
                ["keyDown"] = JsonSerializer.SerializeToNode(BrowserHost.KeyDownParameters(key)),
                ["keyUp"] = JsonSerializer.SerializeToNode(BrowserHost.KeyUpParameters(key)),
            };
        }

        var root = new JsonObject
        {
            ["deliver"] = new JsonObject
            {
                ["prefix"] = BrowserHost.DeliverPrefix,
                ["suffix"] = BrowserHost.DeliverSuffix,
            },
            ["trustedPageKeys"] = trusted,
            ["website"] = new JsonObject
            {
                ["methods"] = new JsonArray([.. CdpMethods.Website.Order(StringComparer.Ordinal).Select(method => (JsonNode)method)]),
                ["initialUrl"] = BrowserLaunch.InitialUrl,
                ["worldName"] = BrowserHost.WebsiteWorldName,
            },
        };

        var content = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, NewLine = "\n" }) + "\n";

        // Write only on a change, so the web build stays incremental (as for the schemas).
        if (!File.Exists(path) || File.ReadAllText(path) != content)
        {
            File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        var bytes = File.ReadAllBytes(path);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "The file has a BOM.");
        var onDisk = File.ReadAllText(path);
        Assert.EndsWith("\n", onDisk, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', onDisk);

        using var document = JsonDocument.Parse(onDisk);
        var exported = document.RootElement;
        Assert.Equal(["deliver", "trustedPageKeys", "website"], exported.EnumerateObject().Select(p => p.Name));

        // The CDP list and the start page of a website tile, for the L3 harness (AD-31).
        var website = exported.GetProperty("website");
        Assert.Equal(["methods", "initialUrl", "worldName"], website.EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            CdpMethods.Website.Order(StringComparer.Ordinal),
            website.GetProperty("methods").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(BrowserLaunch.InitialUrl, website.GetProperty("initialUrl").GetString());
        Assert.Equal(BrowserHost.WebsiteWorldName, website.GetProperty("worldName").GetString());

        var deliver = exported.GetProperty("deliver");
        Assert.Equal(["prefix", "suffix"], deliver.EnumerateObject().Select(p => p.Name));
        Assert.Equal(BrowserHost.DeliverPrefix, deliver.GetProperty("prefix").GetString());
        Assert.Equal(BrowserHost.DeliverSuffix, deliver.GetProperty("suffix").GetString());

        var keys = exported.GetProperty("trustedPageKeys").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(BrowserHost.TrustedKeys.Keys.Order(StringComparer.Ordinal), keys);
        Assert.Empty(keys.Intersect(BrowserHost.OskKeys.Keys, StringComparer.Ordinal));

        // keyDown and keyUp are what the host sends in Input.dispatchKeyEvent.
        foreach (var name in keys)
        {
            var entry = exported.GetProperty("trustedPageKeys").GetProperty(name);
            var key = BrowserHost.TrustedKeys[name];
            Assert.Equal(["keyDown", "keyUp"], entry.EnumerateObject().Select(p => p.Name));
            Assert.True(
                JsonNode.DeepEquals(JsonNode.Parse(entry.GetProperty("keyDown").GetRawText()), JsonSerializer.SerializeToNode(BrowserHost.KeyDownParameters(key))),
                $"keyDown of {name} differs from the host parameters.");
            Assert.True(
                JsonNode.DeepEquals(JsonNode.Parse(entry.GetProperty("keyUp").GetRawText()), JsonSerializer.SerializeToNode(BrowserHost.KeyUpParameters(key))),
                $"keyUp of {name} differs from the host parameters.");
        }
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono korzenia repo (MediaStation.slnx) powyżej " + AppContext.BaseDirectory);
    }
}
