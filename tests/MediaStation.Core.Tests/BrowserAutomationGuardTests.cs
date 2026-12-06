using System.Diagnostics;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 4.13 (AD-19, layer L0, DW-404): two guards of the headless-test architecture, with no <c>Desktop</c> trait, so they run in the gate.
/// (a) No browser-automation framework (<see cref="ForbiddenWords"/>) in any <c>*.csproj</c>, in any <c>package.json</c> outside
/// <c>spike/</c>, or in the module specifiers of <c>tools/**/*.mjs</c> and <c>web/**/*.ts</c>. This replaces the old test
/// <c>No_playwright_package_in_any_project_or_web_package</c>, which looked for one word in two kinds of file.
/// (b) A file of <c>tools/</c> with its own <c>ClientWebSocket</c> is on the closed list of DW-404 (<see cref="Dw404Files"/>) or is the named
/// exception <see cref="SharedClientFile"/>. The list can only shrink: a file that moves to the shared client (<c>Connect-CdpPage</c> and
/// <c>Invoke-Cdp</c> of that module) is removed from it.
/// Both rules are pure functions of the file texts (<see cref="FindForbiddenFrameworks"/>, <see cref="FindNewWebSocketClients"/>), so the
/// in-memory tests prove that each rule catches a defect. The repo tests read the files of the repo from its root and check that the scan
/// saw what it must see, so an empty scan is never green.
/// </summary>
public class BrowserAutomationGuardTests
{
    /// <summary>The forbidden frameworks (AD-19), in one place. They are compared without case.</summary>
    private static readonly string[] ForbiddenWords = ["playwright", "puppeteer", "webdriverio", "selenium", "@vitest/browser"];

    /// <summary>
    /// The closed list of DW-404: the files of <c>tools/</c> that own a <c>ClientWebSocket</c> (2026-12-06 (auto), ticket 4.13). An entry can
    /// only disappear (when the file uses the shared client); never add one. A new check uses <c>Connect-CdpPage</c> and <c>Invoke-Cdp</c>.
    /// </summary>
    private static readonly string[] Dw404Files =
    [
        "tools/bug23-monitor.ps1",
        "tools/check-browserhost-action.ps1",
        "tools/check-browserhost-adopt.ps1",
        "tools/check-browserhost-cdp-reset.ps1",
        "tools/check-browserhost-reconnect.ps1",
        "tools/check-browserhost-reload.ps1",
        "tools/check-checks-module.ps1",
        "tools/check-netflix-dpad/helpers.ps1",
        "tools/check-netflix-pause.ps1",
        "tools/check-netflix-playback.ps1",
        "tools/check-netflix-screens.ps1",
        "tools/check-shell-long-title.ps1",
        "tools/check-supervise.ps1",
        "tools/check-update.ps1",
        "tools/pause-measure.ps1",
    ];

    /// <summary>The named exception to rule (b): the shared CDP client of the checks, which is the one place where the type is meant to live.</summary>
    private const string SharedClientFile = "tools/MediaStation.Checks.psm1";

    private const string SharedClientReason = "shared client";

    /// <summary>The kinds of file that can create a <c>System.Net.WebSockets.ClientWebSocket</c> (PowerShell and C#). A markdown note is not a client.</summary>
    private static readonly string[] WebSocketExtensions = [".ps1", ".psm1", ".psd1", ".cs"];

    private const string WebSocketType = "ClientWebSocket";

    private const int MaxDw404Files = 15;

    /// <summary>
    /// A module specifier: the text in quotes after <c>from</c>, after <c>import</c> (a bare import or <c>import(</c>) or in <c>require(</c>.
    /// A multi-line import is read too, because <c>from</c> stands next to its specifier. A word in a comment or in an ordinary literal is not
    /// a specifier; a comment that holds an import pattern is a hit (the guard fails towards red).
    /// </summary>
    private static readonly Regex ModuleSpecifier = new(
        @"(?:\bfrom\s*|\bimport\s*\(?\s*|\brequire\s*\(\s*)(?<q>['""])(?<spec>[^'""\r\n]+)\k<q>",
        RegexOptions.CultureInvariant);

    // -- Repo tests --

    [Fact]
    public void No_browser_automation_framework_in_any_project_package_or_import()
    {
        var files = ReadScannedFiles(FindRepoRoot());

        // Scan control: an empty or short scan must not be green.
        Assert.Contains(files, f => f.Path == "src/MediaStation.App/MediaStation.App.csproj");
        Assert.Contains(files, f => f.Path == "web/package.json");
        Assert.Contains(files, f => f.Path == "tools/cdp.mjs");
        Assert.Contains(files, f => f.Path.StartsWith("web/", StringComparison.Ordinal) && f.Path.EndsWith(".ts", StringComparison.OrdinalIgnoreCase));

        var problems = FindForbiddenFrameworks(files);

        Assert.True(problems.Count == 0, FormatForbidden(problems));
        Assert.DoesNotContain(problems, p => p.StartsWith("spike/", StringComparison.Ordinal));
    }

    [Fact]
    public void No_new_ClientWebSocket_file_in_tools_outside_the_DW_404_list()
    {
        var files = ReadScannedFiles(FindRepoRoot());

        // Scan control: the shared client must be seen, so a scan that reads nothing is not green.
        var shared = Assert.Single(files, f => f.Path == SharedClientFile);
        Assert.Contains(WebSocketType, shared.Text, StringComparison.OrdinalIgnoreCase);

        var problems = FindNewWebSocketClients(files, Dw404Files, SharedClientFile);

        Assert.True(problems.Count == 0, FormatNewWebSocketClients(problems));
    }

    [Fact]
    public void The_DW_404_list_has_at_most_15_entries_with_no_duplicates_and_without_the_exception()
    {
        Assert.True(Dw404Files.Length <= MaxDw404Files, $"The DW-404 list holds {Dw404Files.Length} entries; it can only shrink (at most {MaxDw404Files}).");
        Assert.Equal(Dw404Files.Length, Dw404Files.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(SharedClientFile, Dw404Files);
        Assert.NotEmpty(SharedClientReason);
        Assert.All(Dw404Files, path =>
        {
            Assert.StartsWith("tools/", path, StringComparison.Ordinal);
            Assert.DoesNotContain('\\', path);
            Assert.Contains(WebSocketExtensions, e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
        });
    }

    // -- Rule (a), in memory --

    [Fact]
    public void Csproj_with_a_forbidden_framework_is_reported()
    {
        var problems = FindForbiddenFrameworks(
            [new SourceFile("src/New/New.csproj", "<Project><ItemGroup><PackageReference Include=\"Microsoft.Playwright\" /></ItemGroup></Project>")]);

        Assert.Equal(["src/New/New.csproj: playwright"], problems);
    }

    [Fact]
    public void Package_json_with_a_forbidden_framework_is_reported()
    {
        var problems = FindForbiddenFrameworks([new SourceFile("tools/x/package.json", "{ \"dependencies\": { \"puppeteer\": \"1.0.0\" } }")]);

        Assert.Equal(["tools/x/package.json: puppeteer"], problems);
    }

    [Fact]
    public void Npm_script_that_runs_a_forbidden_framework_is_reported()
    {
        var problems = FindForbiddenFrameworks([new SourceFile("web/package.json", "{ \"scripts\": { \"e2e\": \"npx WebdriverIO run\" } }")]);

        Assert.Equal(["web/package.json: webdriverio"], problems);
    }

    [Fact]
    public void Mjs_import_of_a_forbidden_framework_is_reported()
    {
        var problems = FindForbiddenFrameworks([new SourceFile("tools/x.mjs", "import { Builder } from 'selenium-webdriver';\n")]);

        Assert.Equal(["tools/x.mjs: selenium"], problems);
    }

    [Fact]
    public void Ts_import_of_a_forbidden_framework_is_reported()
    {
        var problems = FindForbiddenFrameworks([new SourceFile("web/x.ts", "import { page } from '@vitest/browser/context';\n")]);

        Assert.Equal(["web/x.ts: @vitest/browser"], problems);
    }

    [Fact]
    public void Import_in_a_d_ts_file_is_reported()
    {
        var problems = FindForbiddenFrameworks([new SourceFile("web/src/types/x.d.ts", "import type { Page } from 'playwright-core';\n")]);

        Assert.Equal(["web/src/types/x.d.ts: playwright"], problems);
    }

    [Theory]
    [InlineData("import 'playwright';\n", "playwright")]
    [InlineData("const page = await import(\"puppeteer\");\n", "puppeteer")]
    [InlineData("const w = require('webdriverio');\n", "webdriverio")]
    [InlineData("export * from 'playwright-core';\n", "playwright")]
    [InlineData("import {\n  a,\n  b,\n} from\n  \"selenium-webdriver\";\n", "selenium")]
    [InlineData("// import x from 'playwright'\n", "playwright")]
    [InlineData("import { test } from '@playwright/test';\n", "playwright")]
    [InlineData("import 'vitest-browser-x'; import y from \"@vitest/browser-playwright\";\n", "@vitest/browser")]
    public void Every_import_form_of_a_forbidden_framework_is_reported(string text, string word)
    {
        Assert.Contains($"tools/x.mjs: {word}", FindForbiddenFrameworks([new SourceFile("tools/x.mjs", text)]));
        Assert.Contains($"web/x.ts: {word}", FindForbiddenFrameworks([new SourceFile("web/x.ts", text)]));
    }

    [Fact]
    public void Package_json_under_spike_is_not_reported()
    {
        var problems = FindForbiddenFrameworks([new SourceFile("spike/package.json", "{ \"dependencies\": { \"playwright-core\": \"1.0.0\" } }")]);

        Assert.Empty(problems);
    }

    [Fact]
    public void Forbidden_word_outside_a_module_specifier_is_not_reported()
    {
        const string text = "// no Playwright here\nconst s = 'selenium';\n/* puppeteer */\nconst t = \"webdriverio is not used\";\n";

        Assert.Empty(FindForbiddenFrameworks([new SourceFile("tools/x.mjs", text), new SourceFile("web/x.ts", text)]));
    }

    [Fact]
    public void Package_lock_json_is_not_read()
    {
        var problems = FindForbiddenFrameworks([new SourceFile("web/package-lock.json", "{ \"peerDependencies\": { \"@vitest/browser-playwright\": \"*\" } }")]);

        Assert.Empty(problems);
    }

    [Fact]
    public void A_clean_project_package_and_import_are_not_reported()
    {
        var problems = FindForbiddenFrameworks(
        [
            new SourceFile("src/A/A.csproj", "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>"),
            new SourceFile("web/package.json", "{ \"devDependencies\": { \"vitest\": \"4.0.0\" } }"),
            new SourceFile("tools/ok.mjs", "import { readFile } from 'node:fs/promises';\n"),
            new SourceFile("web/ok.ts", "import { x } from './x';\n"),
        ]);

        Assert.Empty(problems);
    }

    [Fact]
    public void One_line_per_hit_and_every_hit_is_in_one_message()
    {
        var problems = FindForbiddenFrameworks(
        [
            new SourceFile("src/New/New.csproj", "Playwright Selenium"),
            new SourceFile("web/x.ts", "import 'puppeteer';"),
        ]);

        Assert.Equal(["src/New/New.csproj: playwright", "src/New/New.csproj: selenium", "web/x.ts: puppeteer"], problems);

        var message = FormatForbidden(problems);
        Assert.Contains("AD-19", message, StringComparison.Ordinal);
        Assert.Contains("src/New/New.csproj: playwright", message, StringComparison.Ordinal);
        Assert.Contains("web/x.ts: puppeteer", message, StringComparison.Ordinal);
    }

    // -- Rule (b), in memory --

    [Fact]
    public void A_16th_file_with_ClientWebSocket_is_reported_with_its_name()
    {
        var files = Dw404WithClient();
        files.Add(new SourceFile(SharedClientFile, "[System.Net.WebSockets.ClientWebSocket]::new()"));
        files.Add(new SourceFile("tools/new-check.ps1", "$ws = [System.Net.WebSockets.ClientWebSocket]::new()"));

        var problems = FindNewWebSocketClients(files, Dw404Files, SharedClientFile);

        Assert.Equal(["tools/new-check.ps1"], problems);

        var message = FormatNewWebSocketClients(problems);
        Assert.Contains("tools/new-check.ps1", message, StringComparison.Ordinal);
        Assert.Contains("Connect-CdpPage", message, StringComparison.Ordinal);
        Assert.Contains("Invoke-Cdp", message, StringComparison.Ordinal);
        Assert.Contains("DW-404", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_left_the_list_is_not_an_error()
    {
        var files = Dw404WithClient().Skip(1).ToList();
        files.Add(new SourceFile(SharedClientFile, "ClientWebSocket"));

        Assert.Equal(Dw404Files.Length - 1, files.Count - 1);
        Assert.Empty(FindNewWebSocketClients(files, Dw404Files, SharedClientFile));
    }

    [Fact]
    public void A_listed_file_without_ClientWebSocket_is_not_an_error()
    {
        var files = new List<SourceFile> { new(Dw404Files[0], "Connect-CdpPage -Port 9222"), new(SharedClientFile, "ClientWebSocket") };

        Assert.Empty(FindNewWebSocketClients(files, Dw404Files, SharedClientFile));
    }

    [Fact]
    public void The_named_exception_is_not_reported()
    {
        var files = new List<SourceFile> { new(SharedClientFile, "[System.Net.WebSockets.ClientWebSocket]::new()") };

        Assert.Empty(FindNewWebSocketClients(files, Dw404Files, SharedClientFile));
    }

    [Fact]
    public void Another_extension_is_ignored_and_the_type_name_is_read_without_case()
    {
        var problems = FindNewWebSocketClients(
        [
            new SourceFile("tools/x.md", "The ClientWebSocket type is described here."),
            new SourceFile("tools/y.ps1", "$ws = [System.Net.WebSockets.clientwebsocket]::new()"),
            new SourceFile("tools/z.cs", "var ws = new ClientWebSocket();"),
            new SourceFile("tools/w.mjs", "const x = 'ClientWebSocket';"),
        ], Dw404Files, SharedClientFile);

        Assert.Equal(["tools/y.ps1", "tools/z.cs"], problems);
    }

    [Fact]
    public void A_file_outside_tools_is_not_in_the_scope_of_rule_b()
    {
        var problems = FindNewWebSocketClients([new SourceFile("src/MediaStation.App/CdpSession.cs", "new ClientWebSocket()")], Dw404Files, SharedClientFile);

        Assert.Empty(problems);
    }

    // -- The walk --

    [Fact]
    public void The_walk_reads_only_the_candidate_files_and_leaves_out_the_skipped_folders()
    {
        var root = Path.Combine(Path.GetTempPath(), "media-station-guard-" + Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(Path.GetTempPath(), "media-station-guard-out-" + Guid.NewGuid().ToString("N"));
        var link = Path.Combine(root, "web", "linked");
        try
        {
            string[] relatives =
            [
                "src/A/A.csproj",
                "src/A/bin/B.csproj",
                "src/A/obj/C.csproj",
                "src/node_modules/D.csproj",
                "web/dist/x.ts",
                "web/src/y.ts",
                "web/package.json",
                "web/package-lock.json",
                "web/readme.md",
                ".claude/E.csproj",
                "_bmad/F.csproj",
                "_bmad-output/G.csproj",
                "nimbalyst-local/H.csproj",
                "sub/.hidden/I.csproj",
                "tools/cdp.mjs",
                "tools/check-a/helpers.ps1",
                "tools/note.md",
                "spike/package.json",
            ];
            foreach (var relative in relatives)
            {
                var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, relative);
            }

            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "J.csproj"), "outside");
            CreateJunction(link, outside);

            var scanned = ReadScannedFiles(root).Select(f => f.Path).ToList();

            Assert.Equal(
                [
                    "spike/package.json",
                    "src/A/A.csproj",
                    "sub/.hidden/I.csproj",
                    "tools/cdp.mjs",
                    "tools/check-a/helpers.ps1",
                    "web/package.json",
                    "web/src/y.ts",
                ],
                scanned);
        }
        finally
        {
            if (Directory.Exists(link))
            {
                Directory.Delete(link, recursive: false);
            }

            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }

            if (Directory.Exists(outside))
            {
                Directory.Delete(outside, recursive: true);
            }
        }
    }

    // -- Rules --

    /// <summary>Rule (a): one line <c>path: word</c> per forbidden word in a file that the rule reads.</summary>
    private static List<string> FindForbiddenFrameworks(IEnumerable<SourceFile> files)
    {
        var problems = new List<string>();
        foreach (var file in files.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            string[] searched;
            if (file.Path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || (IsPackageJson(file.Path) && !file.Path.StartsWith("spike/", StringComparison.Ordinal)))
            {
                searched = [file.Text];
            }
            else if (IsImportScanned(file.Path))
            {
                searched = ModuleSpecifier.Matches(file.Text).Select(m => m.Groups["spec"].Value).ToArray();
            }
            else
            {
                continue;
            }

            foreach (var word in ForbiddenWords)
            {
                if (searched.Any(text => text.Contains(word, StringComparison.OrdinalIgnoreCase)))
                {
                    problems.Add($"{file.Path}: {word}");
                }
            }
        }

        return problems;
    }

    /// <summary>Rule (b): the path of each file of <c>tools/</c> that holds a <c>ClientWebSocket</c> and is neither on the list nor the exception.</summary>
    private static List<string> FindNewWebSocketClients(IEnumerable<SourceFile> files, IReadOnlyCollection<string> allowed, string exception) =>
        files
            .Where(f => f.Path.StartsWith("tools/", StringComparison.Ordinal)
                && WebSocketExtensions.Any(e => f.Path.EndsWith(e, StringComparison.OrdinalIgnoreCase))
                && f.Text.Contains(WebSocketType, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(f.Path, exception, StringComparison.Ordinal)
                && !allowed.Contains(f.Path, StringComparer.Ordinal))
            .Select(f => f.Path)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

    private static string FormatForbidden(List<string> problems) =>
        "A browser-automation framework is forbidden (AD-19, \"Strażnik zakazu\"): " + string.Join(" | ", ForbiddenWords)
        + ". The headless tests use Edge with --headless=new and the CDP clients of the repo.\n" + string.Join('\n', problems);

    private static string FormatNewWebSocketClients(List<string> problems) =>
        "These files of tools/ create their own ClientWebSocket, and they are not on the closed list of DW-404 (it can only shrink; the exception "
        + $"is {SharedClientFile}, {SharedClientReason}). Use Connect-CdpPage / Invoke-Cdp from {SharedClientFile} (AD-19, \"CDP w PowerShell\", DW-404):\n"
        + string.Join('\n', problems);

    private static bool IsPackageJson(string path) => path == "package.json" || path.EndsWith("/package.json", StringComparison.Ordinal);

    private static bool IsImportScanned(string path) =>
        (path.StartsWith("tools/", StringComparison.Ordinal) && path.EndsWith(".mjs", StringComparison.OrdinalIgnoreCase))
        || (path.StartsWith("web/", StringComparison.Ordinal) && path.EndsWith(".ts", StringComparison.OrdinalIgnoreCase));

    private static bool IsCandidate(string path) =>
        path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || IsPackageJson(path)
        || IsImportScanned(path)
        || (path.StartsWith("tools/", StringComparison.Ordinal) && WebSocketExtensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase)));

    // -- Reading the repo --

    /// <summary>
    /// Reads the candidate files of the repo from its root. The walk does not enter a folder named <c>bin</c>, <c>obj</c>, <c>node_modules</c> or
    /// <c>dist</c> (at any depth), a folder of the root whose name starts with <c>.</c> or <c>_</c> (<c>.git</c>, <c>.claude</c>, <c>.agents</c>,
    /// <c>_bmad</c>, <c>_bmad-output</c>), <c>nimbalyst-local</c>, or a folder that is a junction or a link. Paths are relative and use <c>/</c>.
    /// </summary>
    private static List<SourceFile> ReadScannedFiles(string root)
    {
        var files = new List<SourceFile>();
        Walk(root, string.Empty, files);
        return files.OrderBy(f => f.Path, StringComparer.Ordinal).ToList();
    }

    private static void Walk(string root, string relativeDirectory, List<SourceFile> files)
    {
        var directory = relativeDirectory.Length == 0 ? root : Path.Combine(root, relativeDirectory.Replace('/', Path.DirectorySeparatorChar));

        foreach (var file in Directory.EnumerateFiles(directory))
        {
            var relative = Join(relativeDirectory, Path.GetFileName(file));
            if (IsCandidate(relative))
            {
                files.Add(new SourceFile(relative, File.ReadAllText(file)));
            }
        }

        foreach (var sub in Directory.EnumerateDirectories(directory))
        {
            var name = Path.GetFileName(sub);
            if (IsSkippedFolder(name, atRoot: relativeDirectory.Length == 0) || File.GetAttributes(sub).HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            Walk(root, Join(relativeDirectory, name), files);
        }
    }

    private static bool IsSkippedFolder(string name, bool atRoot) =>
        name is "bin" or "obj" or "node_modules" or "dist"
        || (atRoot && (name.StartsWith('.') || name.StartsWith('_') || name == "nimbalyst-local"));

    private static string Join(string directory, string name) => directory.Length == 0 ? name : directory + "/" + name;

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }

    // -- Helpers --

    private static List<SourceFile> Dw404WithClient() =>
        Dw404Files.Select(path => new SourceFile(path, "$ws = [System.Net.WebSockets.ClientWebSocket]::new()")).ToList();

    private static void CreateJunction(string link, string target)
    {
        var start = new ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/c", "mklink", "/J", link, target },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, "mklink /J failed: " + output);
    }

    private sealed record SourceFile(string Path, string Text);
}
