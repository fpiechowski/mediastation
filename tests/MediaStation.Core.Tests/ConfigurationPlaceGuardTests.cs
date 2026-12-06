using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 3.24 (AD-20, layer L0, "Konfiguracja"): the gate builds and tests in Debug, and the release publishes <c>Release</c>
/// (<c>tools/adr-release-tests-in-default-configuration.md</c>). A place that depends on the configuration changes the release
/// with no test and with no architecture decision. This guard reads the sources and the project files, finds the places of the seven
/// kinds of AD-20 and compares them with the closed list <see cref="ConfigurationPlaces"/>. A place outside the list is red: it
/// goes through the architecture first. A list entry with no place in the source is red too.
/// The guard has no <c>Desktop</c> trait: it runs in the <c>dotnet-test</c> step of the gate. The logic is a pure function of the
/// file texts (<see cref="Analyze"/>), so the in-memory tests prove that it catches a defect.
/// </summary>
public class ConfigurationPlaceGuardTests
{
    // The seven kinds of AD-20. The list of kinds is closed; a new kind is an architecture change.
    private const string KindIf = "#if";
    private const string KindConditional = "[Conditional]";
    private const string KindDebug = "Debug.*";
    private const string KindMsBuild = "MSBuild condition";
    private const string KindImportMetaEnv = "import.meta.env";
    private const string KindNodeEnv = "process.env.NODE_ENV";
    private const string KindViteMode = "Vite mode";

    /// <summary>The symbols of <c>#if</c> that depend on the configuration by name; project files add more (see <see cref="Derive"/>).</summary>
    private static readonly string[] ConstantSymbols = ["DEBUG", "RELEASE", "SHELL_DEV_SERVER"];

    /// <summary>The start set of the MSBuild properties that the SDK sets in a different way in Debug and in Release.</summary>
    private static readonly string[] StartProperties = ["Configuration", "Optimize", "DebugSymbols", "DebugType", "DefineConstants"];

    private static readonly string[] SkippedFolders = ["bin", "obj", "node_modules", "dist"];

    private static readonly string[] SkippedPrefixes = ["web/contracts/generated/", "web/contracts/schema/"];

    private static readonly string[] RootFolders = ["src", "tests", "tools", "web"];

    private static readonly string[] ProjectExtensions = [".csproj", ".props", ".targets"];

    private static readonly string[] ScriptExtensions = [".ts", ".tsx", ".mts", ".cts", ".js", ".jsx", ".mjs", ".cjs"];

    /// <summary>
    /// The closed list of the places of today, in one place. The key is (file, kind, text); <c>Count</c> is how many places of that key
    /// the file has. The key has no line number: an edit above a place does not change the key. A new place, or a change of this list,
    /// is an architecture change (AD-20, "Konfiguracja"), not a change of the test.
    /// </summary>
    private static readonly ConfigurationPlace[] ConfigurationPlaces =
    [
        new("src/MediaStation.App/Shell/ShellOrigin.cs", KindIf, "#if SHELL_DEV_SERVER", 2,
            "2026-12-05 (auto), the source of the shell: the Vite dev server (Debug, HMR) or the bundle through the virtual host; IsDevServer turns the Updater off in a dev-server build (AD-13, AD-17, ticket 11.13)"),
        new("src/MediaStation.App/Shell/ShellWindow.xaml.cs", KindIf, "#if !SHELL_DEV_SERVER", 1,
            "2026-12-05 (auto), a build with the bundle turns off DevTools and the browser shortcuts and maps the host of the shell to <exe>/shell (AD-13)"),
        new("src/MediaStation.App/MediaStation.App.csproj", KindMsBuild,
            MsBuild("MediaStationShellFromDevServer", "'$(Configuration)' == 'Debug'"), 1,
            "2026-12-05 (auto), the only switch of the source of the shell: Debug uses the dev server"),
        new("src/MediaStation.App/MediaStation.App.csproj", KindMsBuild,
            MsBuild("DefineConstants", "'$(MediaStationShellFromDevServer)' == 'true'"), 1,
            "2026-12-05 (auto), the symbol SHELL_DEV_SERVER for C#"),
        new("src/MediaStation.App/MediaStation.App.csproj", KindMsBuild,
            MsBuild("Exec", "'$(MediaStationShellFromDevServer)' == 'true'"), 1,
            "2026-12-05 (auto), a build with the dev server runs only npm run typecheck"),
        new("src/MediaStation.App/MediaStation.App.csproj", KindMsBuild,
            MsBuild("Exec", "'$(MediaStationShellFromDevServer)' != 'true'"), 1,
            "2026-12-05 (auto), a build with the bundle runs npm run build:shell; the gate builds the bundle in the step npm-build-shell (ticket 3.23)"),
        new("src/MediaStation.App/MediaStation.App.csproj", KindMsBuild,
            MsBuild("ItemGroup", "'$(MediaStationShellFromDevServer)' != 'true'"), 1,
            "2026-12-05 (auto), the bundle of the shell goes to <exe>/shell"),
        new("src/MediaStation.App/MediaStation.App.csproj", KindMsBuild,
            MsBuild("Error", "'$(MediaStationShellFromDevServer)' != 'true' and !Exists('$(MediaStationShellDist)index.html')"), 1,
            "2026-12-05 (auto), a build with the bundle but with no index.html fails"),
        new("web/shell/vite.config.ts", KindViteMode, "apply: 'serve',", 1,
            "2026-12-06 (auto), the source of the shell: the devCsp plugin runs only in the Vite dev server (Debug) and gives it a CSP with ws: for HMR and the inline React preamble; the release CSP is in the meta tag of index.html, and the gate does not start the dev server (AD-20, DW-447, ticket 4.19)"),
    ];

    // The reason of an entry starts with a date and `(auto)`, as in DesktopTraitGuardTests.
    private static readonly Regex ReasonMarker = new(@"^\d{4}-\d{2}-\d{2} \(auto\)", RegexOptions.CultureInvariant);

    // `#if` or `#elif` at the start of a line (spaces and tabs allowed around `#`), on the view with no comments and no literal text.
    private static readonly Regex IfDirective = new(@"^[ \t]*#[ \t]*(?:if|elif)\b(?<expression>[^\r\n]*)", RegexOptions.CultureInvariant | RegexOptions.Multiline);

    private static readonly Regex Identifier = new(@"[A-Za-z_]\w*", RegexOptions.CultureInvariant);

    // An attribute list opens with `[` (with an optional target such as `method:`) or goes on after `,`; the name may carry the namespace.
    private static readonly Regex ConditionalAttribute = new(
        @"(?<=\[[ \t\r\n]*(?:\w+[ \t\r\n]*:[ \t\r\n]*)?|,[ \t\r\n]*)(?:global::)?(?:(?:System\s*\.\s*)?Diagnostics\s*\.\s*)?Conditional(?:Attribute)?\b",
        RegexOptions.CultureInvariant);

    // The full name in any place: an alias of `using`, a full attribute name. `System.` may be left out under `using System;`.
    private static readonly Regex ConditionalFullName = new(
        @"\b(?:System\s*\.\s*)?Diagnostics\s*\.\s*ConditionalAttribute\b", RegexOptions.CultureInvariant);

    // `Debug.Name` with no `.` or letter before `Debug`: `LogLevel.Debug` and `Debugger.IsAttached` do not match.
    private static readonly Regex DebugMember = new(@"(?<![\w.])Debug\s*\.\s*[A-Za-z_]", RegexOptions.CultureInvariant);

    // The full name as a whole word: the full call, `using static`, an alias.
    private static readonly Regex DebugFullName = new(@"\b(?:System\s*\.\s*)?Diagnostics\s*\.\s*Debug\b", RegexOptions.CultureInvariant);

    private static readonly Regex ImportMetaEnv = new(@"\bimport\s*\.\s*meta\s*\.\s*env\b", RegexOptions.CultureInvariant);

    private static readonly Regex NodeEnv = new(@"\bprocess\s*\.\s*env\s*\.\s*NODE_ENV\b", RegexOptions.CultureInvariant);

    // The seventh kind (AD-20, "tryb Vite w pliku konfiguracji Vite"), read only in the Vite config files (see IsViteConfig).
    // `apply` as a key or a method (`apply: 'serve'`, `apply(config, env) {`); a call through a dot (`fn.apply(`, `Reflect.apply(`) is not a place.
    private static readonly Regex ViteApply = new(@"(?<![\w$.])apply\s*[:(]", RegexOptions.CultureInvariant);

    // The words `command` and `mode` of the config function. The regex does not know the scope of the function, so every such word in a
    // config file counts: the safe direction, as the read of JS comments is.
    private static readonly Regex ViteCommandOrMode = new(@"(?<![\w$])(?:command|mode)(?![\w$])", RegexOptions.CultureInvariant);

    private static readonly Regex ViteHot = new(@"\bimport\s*\.\s*meta\s*\.\s*hot(?![\w$])", RegexOptions.CultureInvariant);

    // The name of a Vite config file without its extension: `vite.config`, `vitest.config` or `vitest.<name>.config`.
    private static readonly Regex ViteConfigName = new(@"^(?:vite|vitest)(?:\.[A-Za-z0-9_-]+)*\.config$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // `$(Name` with any text after the name: `$(Configuration)` and `$(Configuration.ToLower())` both match.
    private static readonly Regex PropertyReference = new(@"\$\(\s*(?<name>[A-Za-z_]\w*)", RegexOptions.CultureInvariant);

    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    // -- The real files --

    [Fact]
    public void Every_configuration_dependent_place_of_the_repo_is_on_the_closed_list_and_every_entry_has_its_place()
    {
        var files = ReadScannedFiles(FindRepoRoot());

        // P2 of the retro: a guard that found nothing to check must fail, not pass.
        Assert.True(files.Any(f => IsCSharp(f.RelativePath)), "the guard found no .cs file in src; the reader is broken");
        Assert.True(files.Any(f => IsScript(f.RelativePath)), "the guard found no JS or TS file in src or web; the reader is broken");
        Assert.True(files.Any(f => IsProjectFile(f.RelativePath)), "the guard found no project file (.csproj, .props, .targets); the reader is broken");
        Assert.True(files.Any(f => IsViteConfig(f.RelativePath)), "the guard found no Vite config file in web; the reader is broken");

        var projects = ParseProjects(files, new List<string>());
        var derivation = Derive(projects.Select(p => p.Document));
        Assert.True(
            derivation.Properties.Contains("MediaStationShellFromDevServer"),
            "the derivation did not find MediaStationShellFromDevServer; the MSBuild reader is broken");
        Assert.True(
            derivation.Symbols.Contains("SHELL_DEV_SERVER"),
            "the derivation did not find the symbol SHELL_DEV_SERVER; the MSBuild reader is broken");

        var problems = Analyze(files, ConfigurationPlaces);
        Assert.True(
            problems.Count == 0,
            "A configuration-dependent place (AD-20, \"Konfiguracja\") is not on the closed list, or a list entry has no place:"
            + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_closed_list_has_the_nine_entries_of_today_with_unique_keys()
    {
        Assert.Equal(9, ConfigurationPlaces.Length);
        Assert.Equal(9, ConfigurationPlaces.Select(p => (p.File, p.Kind, p.Text)).Distinct().Count());
    }

    [Fact]
    public void The_entry_of_the_devCsp_plugin_is_a_Vite_mode_entry_of_the_shell_with_a_dated_reason()
    {
        var entry = Assert.Single(ConfigurationPlaces, p => p.Kind == KindViteMode);

        Assert.Equal("web/shell/vite.config.ts", entry.File);
        Assert.Equal("apply: 'serve',", entry.Text);
        Assert.StartsWith("2026-12-06 (auto)", entry.Reason);
        Assert.Contains("source of the shell", entry.Reason);
    }

    [Fact]
    public void Without_its_entry_the_devCsp_plugin_of_the_real_shell_config_is_a_problem()
    {
        // Verify (2) of ticket 4.19: the guard reads the real Vite config files and finds the place, so the list entry is what keeps it green.
        var files = ReadScannedFiles(FindRepoRoot());
        Assert.True(files.Any(f => IsViteConfig(f.RelativePath)), "the guard found no Vite config file in web; the reader is broken");

        var withoutEntry = ConfigurationPlaces.Where(p => p.Kind != KindViteMode).ToList();
        var message = Assert.Single(Analyze(files, withoutEntry));

        Assert.Contains("web/shell/vite.config.ts:11:", message);
        Assert.Contains("apply: 'serve',", message);
        Assert.Contains(KindViteMode, message);
        Assert.Contains("architecture", message);
    }

    // -- In memory: the matrix of the ticket --

    [Fact]
    public void A_new_if_DEBUG_is_a_problem_with_the_file_the_line_the_text_and_the_architecture()
    {
        var message = Assert.Single(Check("src/Foo/New.cs", "namespace Foo;\n#if DEBUG\npublic class A { }\n#endif\n"));

        Assert.Contains("src/Foo/New.cs:2:", message);
        Assert.Contains("#if DEBUG", message);
        Assert.Contains("architecture", message);
    }

    [Fact]
    public void The_same_place_on_the_list_is_not_a_problem()
    {
        var entry = Entry("src/Foo/New.cs", KindIf, "#if DEBUG");

        Assert.Empty(Check("src/Foo/New.cs", "namespace Foo;\n#if DEBUG\npublic class A { }\n#endif\n", entry));
    }

    [Fact]
    public void import_meta_env_is_a_problem()
    {
        var message = Assert.Single(Check("web/shell/src/x.ts", "export const mode = import.meta.env.MODE;\n"));

        Assert.Contains("web/shell/src/x.ts:1:", message);
        Assert.Contains("architecture", message);
    }

    [Fact]
    public void A_Conditional_attribute_is_a_problem()
    {
        var source = "using System.Diagnostics;\n\npublic class C\n{\n    [Conditional(\"DEBUG\")]\n    public void M() { }\n}\n";

        var message = Assert.Single(Check("src/Foo/C.cs", source));

        Assert.Contains("src/Foo/C.cs:5:", message);
    }

    [Theory]
    [InlineData("# if (DEBUG && X)\n#endif")]
    [InlineData("#if X\n#elif RELEASE\n#endif")]
    [InlineData("#if SHELL_DEV_SERVER\n#endif")]
    [InlineData("public void M() { System.Diagnostics.Debug.Assert(x); }")]
    [InlineData("public void M() { Debug.WriteLine(x); }")]
    [InlineData("public void M() { Debug . Assert(x); }")]
    [InlineData("using static System.Diagnostics.Debug;")]
    [InlineData("using D = System.Diagnostics.Debug;")]
    [InlineData("[Obsolete, Conditional(\"X\")]\n    public void M() { }")]
    [InlineData("[Conditional(\"X\"), Obsolete]\n    public void M() { }")]
    [InlineData("[System.Diagnostics.Conditional(\"X\")]\n    public void M() { }")]
    [InlineData("[ConditionalAttribute(\"X\")]\n    public void M() { }")]
    [InlineData("[method: Conditional(\"X\")]\n    public void M() { }")]
    [InlineData("using C = System.Diagnostics.ConditionalAttribute;")]
    public void Each_other_form_of_a_place_in_C_sharp_is_a_problem(string fragment)
    {
        var message = Assert.Single(Check("src/Foo/F.cs", CSharpClass(fragment)));

        Assert.Contains("src/Foo/F.cs:", message);
        Assert.Contains("architecture", message);
    }

    [Theory]
    [InlineData("web/scripts/x.mjs", "const mode = process.env.NODE_ENV;")]
    [InlineData("web/scripts/x.cjs", "const mode = process . env . NODE_ENV;")]
    [InlineData("web/shell/src/x.tsx", "const dev = import.meta.env.DEV;")]
    [InlineData("web/page/x.mts", "const dev = import . meta . env . DEV;")]
    [InlineData("src/x/y.js", "if (import.meta.env.PROD) { run(); }")]
    [InlineData("web/page/x.jsx", "const dev = import.meta.env.DEV;")]
    [InlineData("web/page/x.cts", "const dev = import.meta.env.DEV;")]
    public void Each_form_of_a_place_in_JS_and_TS_is_a_problem(string path, string text)
    {
        var message = Assert.Single(Check(path, text + "\n"));

        Assert.Contains(path + ":1:", message);
    }

    [Fact]
    public void A_comment_in_JS_is_read_as_text_so_the_guard_fails_closed()
    {
        // Design Notes of ticket 3.24: a simple scanner of JS comments is wrong on regex literals and templates, so JS is read as it is.
        Assert.Single(Check("web/shell/src/x.ts", "// import.meta.env.MODE\n"));
    }

    [Theory]
    [InlineData("#if NET10_0_OR_GREATER\n#endif")]
    [InlineData("public LogLevel L = LogLevel.Debug;")]
    [InlineData("public enum E\n    {\n        Info,\n        Debug,\n        Warn,\n    }")]
    [InlineData("public bool A = Debugger.IsAttached;")]
    [InlineData("// Debug.Assert(x); #if DEBUG")]
    [InlineData("/* #if DEBUG\n       Debug.Assert(x); */")]
    [InlineData("public string S = \"#if DEBUG\";")]
    [InlineData("public string S = \"Debug.Assert\";")]
    [InlineData("public string S = @\"\n#if DEBUG\n\";")]
    [InlineData("public string S = \"[Conditional(\\\"X\\\")]\";")]
    [InlineData("public string S = \"System.Diagnostics.ConditionalAttribute\";")]
    public void A_similar_text_a_comment_or_a_literal_in_C_sharp_is_not_a_place(string fragment)
    {
        Assert.Empty(Check("src/Foo/F.cs", CSharpClass(fragment)));
    }

    [Theory]
    [InlineData("web/shell/src/x.ts", "const here = import.meta.url;\nconst all = import.meta.glob('./*.ts');\n")]
    [InlineData("web/shell/src/x.ts", "const other = process.env.HOME;\n")]
    [InlineData("web/page/fixture.html", "<script>const m = import.meta.env.MODE;</script>\n")]
    public void A_similar_name_or_a_file_of_another_kind_in_JS_is_not_a_place(string path, string text)
    {
        // The reader dispatches by the extension, not by the folder: `.html` and `.md` are not read, and `import.meta.env` is the only form.
        Assert.Empty(Check(path, text));
    }

    // -- The seventh kind: the Vite mode in a Vite config file (ticket 4.19, DW-447) --

    [Fact]
    public void A_second_plugin_with_apply_build_in_the_shell_config_is_a_problem_with_the_file_the_line_the_form_and_the_architecture()
    {
        const string source = "export function other(): Plugin {\n  return {\n    name: 'other',\n    enforce: 'pre',\n    apply: 'build',\n  };\n}\n";

        var message = Assert.Single(Check("web/shell/vite.config.ts", source));

        Assert.Contains("web/shell/vite.config.ts:5:", message);
        Assert.Contains("Vite mode 'apply: 'build','", message);
        Assert.Contains("architecture", message);
    }

    [Fact]
    public void import_meta_hot_in_a_Vite_config_file_is_a_problem_with_the_file_and_the_kind()
    {
        var message = Assert.Single(Check("web/vite.config.mts", "if (import.meta.hot) {}\n"));

        Assert.Contains("web/vite.config.mts:1:", message);
        Assert.Contains("Vite mode", message);
    }

    [Theory]
    [InlineData("web/shell/vite.config.ts", "    apply(config, env) {")]
    [InlineData("web/shell/vite.config.ts", "    apply : \"serve\",")]
    [InlineData("web/vite.config.mts", "export default defineConfig(({ command, mode }) => ({}));")]
    [InlineData("web/vite.config.mts", "  mode: 'development',")]
    [InlineData("web/vite.config.mts", "if (import . meta . hot) { }")]
    [InlineData("web/vitest.edge.config.ts", "  mode: 'test',")]
    [InlineData("web/vitest.config.ts", "  apply: 'build',")]
    [InlineData("web/vitest.config.ts", "  const isBuild = command === 'build';")]
    public void Each_form_of_the_Vite_mode_in_a_Vite_config_file_is_one_problem_per_line(string path, string text)
    {
        var message = Assert.Single(Check(path, text + "\n"));

        Assert.Contains(path + ":1:", message);
        Assert.Contains("Vite mode", message);
    }

    [Fact]
    public void The_Vite_mode_in_a_comment_of_a_Vite_config_file_is_read_as_text_so_the_guard_fails_closed()
    {
        Assert.Single(Check("web/vite.config.ts", "// the mode of the build\n"));
    }

    [Theory]
    [InlineData("fn.apply(this, args);")]
    [InlineData("Reflect.apply(f, t, a);")]
    [InlineData("const modes = [];")]
    [InlineData("const submode = 1;")]
    [InlineData("const commandLine = '';")]
    [InlineData("const strictMode = true;")]
    [InlineData("const u = import.meta.url;")]
    [InlineData("const k = import.meta.hotkeys;")]
    public void A_similar_text_in_a_Vite_config_file_is_not_a_Vite_mode_place(string text)
    {
        Assert.Empty(Check("web/shell/vite.config.ts", text + "\n"));
    }

    [Theory]
    [InlineData("web/shell/src/x.ts", "const a = { apply: 'serve' };\nconst mode = 1;\nif (import.meta.hot) {}\n")]
    [InlineData("web/shell/src/config.ts", "const mode = 1;\n")]
    [InlineData("web/viteconfig.ts", "const mode = 1;\n")]
    [InlineData("web/my.vite.config.ts.bak", "const mode = 1;\n")]
    [InlineData("web/vite.config.json", "{ \"mode\": 1 }\n")]
    public void The_Vite_mode_outside_a_Vite_config_file_is_not_a_place_of_the_seventh_kind(string path, string text)
    {
        // import.meta.hot in the code of the app stays a gap of the contract (DW-447).
        Assert.Empty(Check(path, text));
    }

    [Fact]
    public void The_same_Vite_mode_place_on_the_list_is_not_a_problem()
    {
        var entry = Entry("web/shell/vite.config.ts", KindViteMode, "apply: 'serve',");

        Assert.Empty(Check("web/shell/vite.config.ts", "export function p(): Plugin {\n  return {\n    apply: 'serve',\n  };\n}\n", entry));
    }

    [Fact]
    public void A_Vite_mode_entry_with_no_place_in_the_config_file_is_a_problem()
    {
        var entry = Entry("web/shell/vite.config.ts", KindViteMode, "apply: 'serve',");

        var message = Assert.Single(Check("web/shell/vite.config.ts", "export function p(): Plugin {\n  return { name: 'p' };\n}\n", entry));

        Assert.Contains("web/shell/vite.config.ts", message);
        Assert.Contains("apply: 'serve',", message);
        Assert.Contains("correct or remove the entry", message);
    }

    [Fact]
    public void The_Vite_mode_with_CRLF_gives_the_same_result()
    {
        var lines = "export function p(): Plugin {\n  return {\n    apply: 'build',\n    mode: 'x',\n  };\n}\n";

        var lf = Check("web/shell/vite.config.ts", lines);
        var crlf = Check("web/shell/vite.config.ts", lines.Replace("\n", "\r\n"));

        Assert.Equal(2, lf.Count);
        Assert.Equal(lf, crlf);
    }

    [Theory]
    [InlineData("web/shell/vite.config.ts")]
    [InlineData("web/vite.config.mts")]
    [InlineData("web/vitest.config.ts")]
    [InlineData("web/vitest.edge.config.ts")]
    [InlineData("web\\vitest.edge.config.ts")]
    [InlineData("web/VITE.CONFIG.TS")]
    public void A_Vite_config_file_by_its_name(string path)
    {
        Assert.True(IsViteConfig(path), path);
    }

    [Theory]
    [InlineData("web/shell/src/config.ts")]
    [InlineData("web/viteconfig.ts")]
    [InlineData("web/my.vite.config.ts.bak")]
    [InlineData("web/vite.config.json")]
    [InlineData("web/vite.config.ts/readme.md")]
    public void A_file_that_is_not_a_Vite_config_file_by_its_name(string path)
    {
        Assert.False(IsViteConfig(path), path);
    }

    [Fact]
    public void A_condition_on_Configuration_or_on_a_property_that_depends_on_it_is_a_place_and_the_chain_ends_in_a_symbol()
    {
        const string project =
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
            + "  <PropertyGroup>\n"
            + "    <Foo Condition=\"'$(Configuration)' == 'Debug'\">true</Foo>\n"
            + "    <DefineConstants Condition=\"'$(Foo)' == 'true'\">$(DefineConstants);BAR</DefineConstants>\n"
            + "  </PropertyGroup>\n"
            + "  <Target Name=\"T\">\n"
            + "    <Exec Command=\"x\" Condition=\"'$(Foo)' != 'true'\" />\n"
            + "  </Target>\n"
            + "</Project>\n";
        var files = new[]
        {
            new SourceFile("src/Foo/Foo.csproj", project),
            new SourceFile("src/Foo/B.cs", "namespace Foo;\n#if BAR\npublic class B { }\n#endif\n"),
        };

        var problems = Analyze(files, []);

        Assert.Equal(4, problems.Count);
        Assert.Single(problems, p => p.Contains("src/Foo/Foo.csproj:3:") && p.Contains("Foo Condition=\"'$(Configuration)' == 'Debug'\""));
        Assert.Single(problems, p => p.Contains("src/Foo/Foo.csproj:4:") && p.Contains("DefineConstants Condition="));
        Assert.Single(problems, p => p.Contains("src/Foo/Foo.csproj:7:") && p.Contains("Exec Condition="));
        Assert.Single(problems, p => p.Contains("src/Foo/B.cs:2:") && p.Contains("#if BAR"));

        var derivation = Derive(ParseProjects(files, new List<string>()).Select(p => p.Document));
        Assert.Contains("Foo", derivation.Properties);
        Assert.Contains("BAR", derivation.Symbols);
    }

    [Theory]
    [InlineData("<Project><PropertyGroup Condition=\"'$(Configuration.ToLower())' == 'release'\" /></Project>", "PropertyGroup Condition=")]
    [InlineData("<Project><ItemGroup Condition=\"'$(Optimize)' == 'true'\" /></Project>", "ItemGroup Condition=")]
    [InlineData("<Project><ItemGroup Condition=\"'$(DebugSymbols)' == 'true'\" /></Project>", "ItemGroup Condition=")]
    [InlineData("<Project><ItemGroup Condition=\"'$(DebugType)' != 'none'\" /></Project>", "ItemGroup Condition=")]
    [InlineData("<Project><ItemGroup Condition=\"$(DefineConstants.Contains('X'))\" /></Project>", "ItemGroup Condition=")]
    [InlineData("<Project><PropertyGroup><Q>$(Configuration)-x</Q></PropertyGroup><Target Name=\"T\"><Exec Condition=\"'$(Q)' == 'a'\" /></Target></Project>", "Exec Condition=")]
    [InlineData("<Project><PropertyGroup Condition=\"'$(Configuration)' == 'Release'\"><Baz>1</Baz></PropertyGroup><ItemGroup Condition=\"'$(Baz)' == '1'\" /></Project>", "ItemGroup Condition=")]
    [InlineData("<Project><Choose><When Condition=\"'$(Configuration)' == 'Release'\"><PropertyGroup><Baz>1</Baz></PropertyGroup></When></Choose><ItemGroup Condition=\"'$(Baz)' == '1'\" /></Project>", "ItemGroup Condition=")]
    [InlineData("<Project><Choose><When Condition=\"'$(Configuration)' == 'Release'\"><PropertyGroup><A>1</A></PropertyGroup></When><Otherwise><PropertyGroup><Baz>1</Baz></PropertyGroup></Otherwise></Choose><ItemGroup Condition=\"'$(Baz)' == '1'\" /></Project>", "ItemGroup Condition=")]
    public void Each_kind_of_a_condition_that_depends_on_the_configuration_is_a_place(string project, string expected)
    {
        foreach (var path in new[] { "src/A/A.csproj", "Directory.Build.props", "tools/x/x.targets" })
        {
            var problems = Check(path, project);

            Assert.Contains(problems, p => p.Contains(path + ":") && p.Contains(expected));
        }
    }

    [Fact]
    public void A_condition_that_does_not_depend_on_the_configuration_a_comment_or_a_pass_of_the_configuration_is_not_a_place()
    {
        const string project =
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
            + "  <!-- <ItemGroup Condition=\"'$(Configuration)' == 'Debug'\" /> -->\n"
            + "  <PropertyGroup>\n"
            + "    <Dir>$([System.IO.Path]::GetFullPath('$(MSBuildThisFileDirectory)..'))</Dir>\n"
            + "  </PropertyGroup>\n"
            + "  <ItemGroup>\n"
            + "    <Content Include=\"a\" Condition=\"'$(SkipWebBuild)' == 'true' and Exists('$(Dir)a')\" />\n"
            + "  </ItemGroup>\n"
            + "  <Target Name=\"T\" Condition=\"'$(DesignTimeBuild)' != 'true'\">\n"
            + "    <MSBuild Projects=\"p\" Properties=\"Configuration=$(Configuration)\" />\n"
            + "    <Exec Command=\"dotnet test -c $(Configuration)\" />\n"
            + "  </Target>\n"
            + "</Project>\n";

        Assert.Empty(Check("src/A/A.csproj", project));
    }

    [Fact]
    public void A_project_file_that_the_XML_reader_cannot_read_is_a_problem_with_the_file_and_the_error()
    {
        var message = Assert.Single(Check("tools/x/x.csproj", "<Project><Unclosed></Project>"));

        Assert.Contains("tools/x/x.csproj", message);
        Assert.Contains("cannot read", message);
    }

    [Fact]
    public void A_second_place_with_the_same_key_over_the_count_is_a_problem()
    {
        var entry = Entry("src/Foo/New.cs", KindIf, "#if SHELL_DEV_SERVER");
        var source = "namespace Foo;\n#if SHELL_DEV_SERVER\n#endif\n#if SHELL_DEV_SERVER\n#endif\n";

        var message = Assert.Single(Check("src/Foo/New.cs", source, entry));

        Assert.Contains("src/Foo/New.cs:4:", message);
        Assert.Contains("closed list", message);
        Assert.Empty(Check("src/Foo/New.cs", source, entry with { Count = 2 }));
    }

    [Fact]
    public void An_entry_with_no_place_or_with_fewer_places_than_its_count_is_a_problem()
    {
        var entry = Entry("src/Foo/New.cs", KindIf, "#if DEBUG");

        var none = Assert.Single(Check("src/Foo/New.cs", "namespace Foo;\n", entry));
        Assert.Contains("src/Foo/New.cs", none);
        Assert.Contains("#if DEBUG", none);
        Assert.Contains("correct or remove the entry", none);

        var fewer = Assert.Single(Check("src/Foo/New.cs", "#if DEBUG\n#endif\n", entry with { Count = 3 }));
        Assert.Contains("3", fewer);
        Assert.Contains("1", fewer);
        Assert.Contains("correct or remove the entry", fewer);

        var missingFile = Assert.Single(Analyze([], [entry]));
        Assert.Contains("src/Foo/New.cs", missingFile);
    }

    [Fact]
    public void A_key_twice_on_the_list_is_a_problem()
    {
        var entry = Entry("src/Foo/New.cs", KindIf, "#if DEBUG");

        var problems = Check("src/Foo/New.cs", "#if DEBUG\n#endif\n", entry, entry);

        Assert.Contains(problems, p => p.Contains("twice"));
    }

    [Theory]
    [InlineData("no date and no marker")]
    [InlineData("2026-12-05, no marker")]
    [InlineData("(auto) no date")]
    [InlineData("")]
    public void An_entry_with_no_date_and_auto_in_its_reason_is_a_problem(string reason)
    {
        var entry = Entry("src/Foo/New.cs", KindIf, "#if DEBUG") with { Reason = reason };

        var message = Assert.Single(Check("src/Foo/New.cs", "#if DEBUG\n#endif\n", entry));

        Assert.Contains("reason", message);
        Assert.Contains("src/Foo/New.cs", message);
    }

    [Fact]
    public void The_same_file_with_CRLF_gives_the_same_result()
    {
        var lines = "namespace Foo;\n#if DEBUG\n#endif\n// Debug.Assert(x);\npublic class A { void M() { Debug.WriteLine(1); } }\n";

        var lf = Check("src/Foo/New.cs", lines);
        var crlf = Check("src/Foo/New.cs", lines.Replace("\n", "\r\n"));

        Assert.Equal(2, lf.Count);
        Assert.Equal(lf, crlf);

        const string project = "<Project>\n<PropertyGroup>\n<Foo Condition=\"'$(Configuration)' == 'Debug'\">true</Foo>\n</PropertyGroup>\n</Project>\n";
        Assert.Equal(Check("src/A/A.csproj", project), Check("src/A/A.csproj", project.Replace("\n", "\r\n")));
    }

    [Theory]
    [InlineData("public void M() { Diagnostics.Debug.Assert(x); }")]
    [InlineData("[Diagnostics.Conditional(\"X\")]\n    public void M() { }")]
    [InlineData("using C = Diagnostics.ConditionalAttribute;")]
    public void A_partial_namespace_of_Debug_or_Conditional_under_using_System_is_a_place(string fragment)
    {
        Assert.Single(Check("src/Foo/F.cs", CSharpClass(fragment)));
    }

    // The guard relies on the lexer of DesktopTraitGuardTests: the views must keep the length of the source, so the lines agree.
    [Theory]
    [InlineData("public string S = $\"{Debug.Foo()}\";", 1)]
    [InlineData("public string S = $\"#if DEBUG {x}\";", 0)]
    [InlineData("public string S = \"\"\"\n    #if DEBUG\n    Debug.Assert(x);\n    \"\"\";", 0)]
    [InlineData("public char Q = '\"'; public void M() { Debug.Assert(x); }", 1)]
    [InlineData("public string S = $@\"{{#if DEBUG}} Debug.Assert\";", 0)]
    public void The_lexer_views_keep_interpolation_holes_raw_strings_and_char_literals_right(string fragment, int expected)
    {
        var source = CSharpClass(fragment);
        var views = DesktopTraitGuardTests.Lex(source);

        Assert.Equal(source.Length, views.Code.Length);
        Assert.Equal(source.Length, views.Full.Length);
        Assert.Equal(expected, Check("src/Foo/F.cs", source).Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void An_entry_with_a_count_below_one_is_a_problem(int count)
    {
        var entry = Entry("src/Foo/New.cs", KindIf, "#if DEBUG") with { Count = count };

        var problems = Check("src/Foo/New.cs", "#if DEBUG\n#endif\n", entry);

        Assert.Contains(problems, p => p.Contains("at least 1"));
    }

    // -- The pure function of the path and the walk of the folders --

    [Theory]
    [InlineData("src/A/B.cs")]
    [InlineData("src/A/B/C.xaml.cs")]
    [InlineData("src/A/A.csproj")]
    [InlineData("tools/x/x.csproj")]
    [InlineData("tests/A.Tests/A.Tests.csproj")]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    [InlineData("x.csproj")]
    [InlineData("web/shell/src/main.tsx")]
    [InlineData("web/shell/vite.config.ts")]
    [InlineData("web/scripts/build-page.mjs")]
    [InlineData("web/page/runtime/a.cjs")]
    [InlineData("src/Host/ui/a.js")]
    public void A_file_that_the_guard_reads(string path)
    {
        Assert.True(IsScanned(path), path);
        Assert.True(IsScanned(path.Replace('/', '\\')), path);
    }

    [Theory]
    [InlineData("web/node_modules/x/i.js")]
    [InlineData("web/shell/dist/a.js")]
    [InlineData("src/A/obj/G.cs")]
    [InlineData("src/A/bin/Debug/G.cs")]
    [InlineData("web/contracts/generated/a.ts")]
    [InlineData("web/contracts/schema/a.ts")]
    [InlineData(".worktrees/x/src/A.cs")]
    [InlineData(".worktrees/x/x.csproj")]
    [InlineData("tests/A/B.cs")]
    [InlineData("tools/x/a.ps1")]
    [InlineData("tools/x/a.js")]
    [InlineData("web/page/a.html")]
    [InlineData("web/page/a.json")]
    [InlineData("docs/a.ts")]
    [InlineData("A.cs")]
    [InlineData("a.ts")]
    public void A_file_that_the_guard_does_not_read(string path)
    {
        Assert.False(IsScanned(path), path);
    }

    [Fact]
    public void The_walk_leaves_out_the_skipped_folders_and_the_folders_outside_the_four_roots()
    {
        var root = Path.Combine(Path.GetTempPath(), "ms-config-guard-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new[]
            {
                "Directory.Build.props", "README.md",
                "src/A/B.cs", "src/A/obj/G.cs", "src/A/bin/H.cs", "src/A/A.csproj",
                "tests/T/T.csproj", "tests/T/T.cs",
                "tools/x/x.csproj", "tools/x/node_modules/p/p.csproj",
                "web/shell/src/main.tsx", "web/node_modules/x/i.js", "web/shell/dist/a.js",
                "web/contracts/generated/a.ts", "web/contracts/schema/a.ts", "web/contracts/src/b.ts",
                ".worktrees/x/src/A.cs", "docs/a.ts",
            };
            foreach (var path in paths)
            {
                var full = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, "x");
            }

            var read = ReadScannedFiles(root).Select(f => f.RelativePath).ToArray();

            Assert.Equal(
                [
                    "Directory.Build.props",
                    "src/A/A.csproj",
                    "src/A/B.cs",
                    "tests/T/T.csproj",
                    "tools/x/x.csproj",
                    "web/contracts/src/b.ts",
                    "web/shell/src/main.tsx",
                ],
                read);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // -- The logic: a pure function of the file texts --

    private sealed record ConfigurationPlace(string File, string Kind, string Text, int Count, string Reason);

    private sealed record SourceFile(string RelativePath, string Text);

    private sealed record FoundPlace(string File, string Kind, string Text, int Line);

    private sealed record Derivation(HashSet<string> Properties, HashSet<string> Symbols);

    private static string MsBuild(string element, string condition) => $"{element} Condition=\"{condition}\"";

    /// <summary>
    /// Finds the places of the seven kinds in the files and compares them with the closed list. Returns one text per problem, empty when the
    /// places and the list agree. The files are given as they are: the filter of the paths is <see cref="IsScanned"/>.
    /// </summary>
    private static List<string> Analyze(IReadOnlyList<SourceFile> files, IReadOnlyList<ConfigurationPlace> closedList)
    {
        var problems = new List<string>();
        var projects = ParseProjects(files, problems);
        var derivation = Derive(projects.Select(p => p.Document));

        var found = new List<FoundPlace>();
        foreach (var project in projects)
        {
            found.AddRange(MsBuildPlaces(project.File.RelativePath, project.Document, derivation.Properties));
        }

        var symbols = new HashSet<string>(ConstantSymbols.Concat(derivation.Symbols), StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (IsCSharp(file.RelativePath))
            {
                found.AddRange(CSharpPlaces(file, symbols));
            }
            else if (IsScript(file.RelativePath))
            {
                found.AddRange(ScriptPlaces(file));
            }
        }

        problems.AddRange(Compare(found, closedList));
        return problems;
    }

    private static List<(SourceFile File, XDocument Document)> ParseProjects(IReadOnlyList<SourceFile> files, List<string> problems)
    {
        var projects = new List<(SourceFile, XDocument)>();
        foreach (var file in files.Where(f => IsProjectFile(f.RelativePath)))
        {
            try
            {
                projects.Add((file, XDocument.Parse(file.Text, LoadOptions.SetLineInfo)));
            }
            catch (XmlException ex)
            {
                problems.Add($"{file.RelativePath}: the guard cannot read this project file ({ex.Message}); a place in it would stay hidden.");
            }
        }

        return projects;
    }

    /// <summary>
    /// The MSBuild properties that depend on the configuration, and the symbols that they add to <c>DefineConstants</c>. It starts with
    /// <see cref="StartProperties"/> and goes on to a fixed point over all the project files: a property element depends on the
    /// configuration when its own condition, the condition of any ancestor (<c>PropertyGroup</c>, <c>When</c>, <c>Target</c>) or its value
    /// refers to a property that does.
    /// </summary>
    private static Derivation Derive(IEnumerable<XDocument> documents)
    {
        var docs = documents.ToList();
        var properties = new HashSet<string>(StartProperties, StringComparer.OrdinalIgnoreCase);
        var propertyElements = docs.SelectMany(d => d.Descendants()).Where(IsPropertyElement).ToList();

        bool changed;
        do
        {
            changed = false;
            foreach (var element in propertyElements)
            {
                if (IsDependent(element, properties) && properties.Add(element.Name.LocalName))
                {
                    changed = true;
                }
            }
        }
        while (changed);

        var symbols = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in propertyElements.Where(e => e.Name.LocalName.Equals("DefineConstants", StringComparison.OrdinalIgnoreCase)))
        {
            if (!IsDependent(element, properties))
            {
                continue;
            }

            foreach (var part in element.Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (!part.Contains("$(", StringComparison.Ordinal) && Identifier.Match(part) is { Success: true } m && m.Value == part)
                {
                    symbols.Add(part);
                }
            }
        }

        return new Derivation(properties, symbols);
    }

    private static bool IsPropertyElement(XElement element) =>
        element.Parent is { } parent && parent.Name.LocalName == "PropertyGroup";

    // `Otherwise` has no condition of its own: it holds when the `When` elements of its `Choose` do not, so their conditions count.
    private static bool IsDependent(XElement element, HashSet<string> properties) =>
        element.AncestorsAndSelf().Any(a => ReferencesDependentProperty(a.Attribute("Condition")?.Value, properties))
        || element.Ancestors().Any(a => a.Name.LocalName == "Otherwise" && a.Parent is { } choose
            && choose.Elements().Any(w => w.Name.LocalName == "When" && ReferencesDependentProperty(w.Attribute("Condition")?.Value, properties)))
        || ReferencesDependentProperty(element.Value, properties);

    private static bool ReferencesDependentProperty(string? text, HashSet<string> properties) =>
        !string.IsNullOrEmpty(text)
        && PropertyReference.Matches(text).Any(m => properties.Contains(m.Groups["name"].Value));

    private static IEnumerable<FoundPlace> MsBuildPlaces(string path, XDocument document, HashSet<string> properties)
    {
        foreach (var element in document.Descendants())
        {
            var condition = element.Attribute("Condition");
            if (condition is null || !ReferencesDependentProperty(condition.Value, properties))
            {
                continue;
            }

            var line = ((IXmlLineInfo)condition).HasLineInfo() ? ((IXmlLineInfo)condition).LineNumber : 0;
            yield return new FoundPlace(path, KindMsBuild, MsBuild(element.Name.LocalName, Collapse(condition.Value)), line);
        }
    }

    private static IEnumerable<FoundPlace> CSharpPlaces(SourceFile file, HashSet<string> symbols)
    {
        var views = DesktopTraitGuardTests.Lex(file.Text);
        var fullLines = views.Full.Split('\n');

        FoundPlace At(string kind, int index)
        {
            var line = LineOf(views.Code, index);
            return new FoundPlace(file.RelativePath, kind, Collapse(fullLines[line - 1]), line);
        }

        foreach (Match match in IfDirective.Matches(views.Code))
        {
            if (Identifier.Matches(match.Groups["expression"].Value).Any(id => symbols.Contains(id.Value)))
            {
                yield return At(KindIf, match.Index);
            }
        }

        foreach (var match in ConditionalAttribute.Matches(views.Code).Concat(ConditionalFullName.Matches(views.Code)))
        {
            yield return At(KindConditional, match.Index);
        }

        foreach (var match in DebugMember.Matches(views.Code).Concat(DebugFullName.Matches(views.Code)))
        {
            yield return At(KindDebug, match.Index);
        }
    }

    // JS and TS are read as text, with the comments: a scanner of JS comments is wrong on regex literals and templates, and a wrong
    // scanner would hide a place. A comment with the text gives a red that the author removes by changing the comment.
    private static IEnumerable<FoundPlace> ScriptPlaces(SourceFile file)
    {
        var lines = file.Text.Split('\n');

        FoundPlace At(string kind, int index)
        {
            var line = LineOf(file.Text, index);
            return new FoundPlace(file.RelativePath, kind, Collapse(lines[line - 1]), line);
        }

        foreach (Match match in ImportMetaEnv.Matches(file.Text))
        {
            yield return At(KindImportMetaEnv, match.Index);
        }

        foreach (Match match in NodeEnv.Matches(file.Text))
        {
            yield return At(KindNodeEnv, match.Index);
        }

        // The seventh kind lives only in a Vite config file; `Compare` keeps one place per line.
        if (IsViteConfig(file.RelativePath))
        {
            foreach (var match in ViteApply.Matches(file.Text).Concat(ViteCommandOrMode.Matches(file.Text)).Concat(ViteHot.Matches(file.Text)))
            {
                yield return At(KindViteMode, match.Index);
            }
        }
    }

    private static List<string> Compare(IReadOnlyList<FoundPlace> found, IReadOnlyList<ConfigurationPlace> closedList)
    {
        var problems = new List<string>();

        foreach (var duplicate in closedList.GroupBy(e => (e.File, e.Kind, e.Text)).Where(g => g.Count() > 1))
        {
            problems.Add($"{duplicate.Key.File}: the closed list has the entry {duplicate.Key.Kind} '{duplicate.Key.Text}' twice; keep one entry and set its count.");
        }

        var groups = found
            .DistinctBy(p => (p.File, p.Kind, p.Line, p.Text))
            .GroupBy(p => (p.File, p.Kind, p.Text))
            .OrderBy(g => g.Key.File, StringComparer.Ordinal)
            .ThenBy(g => g.Min(p => p.Line));

        var counts = new Dictionary<(string, string, string), int>();
        foreach (var group in groups)
        {
            var lines = group.Select(p => p.Line).Order().ToList();
            counts[group.Key] = lines.Count;
            var entry = closedList.FirstOrDefault(e => (e.File, e.Kind, e.Text) == group.Key);

            if (entry is null || lines.Count > entry.Count)
            {
                var line = lines[Math.Max(entry?.Count ?? 0, 0)];
                var detail = entry is null ? string.Empty : $" The list allows {entry.Count} of this place, the source has {lines.Count}.";
                problems.Add(
                    $"{group.Key.File}:{line}: {group.Key.Kind} '{group.Key.Text}' is a configuration-dependent place that is not on the closed list."
                    + " A new place goes through the architecture (AD-20, \"Konfiguracja\"): add it to ConfigurationPlaces only after that decision." + detail);
            }
        }

        foreach (var entry in closedList)
        {
            counts.TryGetValue((entry.File, entry.Kind, entry.Text), out var actual);
            if (entry.Count < 1)
            {
                problems.Add($"{entry.File}: the count of {entry.Kind} '{entry.Text}' must be at least 1; remove an entry that has no place.");
            }

            if (entry.Count > actual)
            {
                problems.Add(
                    $"{entry.File}: the closed list has {entry.Count} of {entry.Kind} '{entry.Text}', but the source has {actual}: correct or remove the entry.");
            }

            if (!ReasonMarker.IsMatch(entry.Reason))
            {
                problems.Add($"{entry.File}: the reason of the entry {entry.Kind} '{entry.Text}' must start with a date and (auto), as in 2026-12-05 (auto), ...");
            }
        }

        return problems;
    }

    private static string Collapse(string text) => Spaces.Replace(text.Trim(), " ");

    private static int LineOf(string text, int index)
    {
        var line = 1;
        for (var i = 0; i < index; i++)
        {
            if (text[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    // -- The paths --

    private static bool IsCSharp(string path) => Extension(path) == ".cs";

    private static bool IsProjectFile(string path) => ProjectExtensions.Contains(Extension(path));

    private static bool IsScript(string path) => ScriptExtensions.Contains(Extension(path));

    /// <summary>A Vite config file: a script named <c>vite.config.*</c>, <c>vitest.config.*</c> or <c>vitest.&lt;name&gt;.config.*</c> (Vitest extends the Vite config).</summary>
    private static bool IsViteConfig(string path) =>
        IsScript(path) && ViteConfigName.IsMatch(Path.GetFileNameWithoutExtension(path.Replace('\\', '/').Split('/')[^1]));

    private static string Extension(string path) => Path.GetExtension(path).ToLowerInvariant();

    /// <summary>
    /// Whether the guard reads a file: the path is relative to the root of the repo. C# only from <c>src</c>; the project files from
    /// <c>src</c>, <c>tests</c>, <c>tools</c> and the top level of the root; JS and TS from <c>src</c> and <c>web</c>. The folders
    /// <c>bin</c>, <c>obj</c>, <c>node_modules</c> and <c>dist</c> and the git-ignored folders of <c>web/contracts</c> are left out.
    /// </summary>
    private static bool IsScanned(string relativePath)
    {
        var path = relativePath.Replace('\\', '/');
        var segments = path.Split('/');
        if (segments[..^1].Any(s => SkippedFolders.Contains(s, StringComparer.Ordinal))
            || SkippedPrefixes.Any(p => path.StartsWith(p, StringComparison.Ordinal)))
        {
            return false;
        }

        var nested = segments.Length > 1;
        if (IsCSharp(path))
        {
            return nested && segments[0] == "src";
        }

        if (IsProjectFile(path))
        {
            return !nested || segments[0] is "src" or "tests" or "tools";
        }

        return IsScript(path) && nested && segments[0] is "src" or "web";
    }

    /// <summary>
    /// Reads the files of the guard. The walk leaves out the skipped folders instead of filtering the files after it
    /// (<c>node_modules</c> is large), and it does not go down from the root into any folder but the four roots
    /// (the main checkout has <c>.worktrees</c>).
    /// </summary>
    private static List<SourceFile> ReadScannedFiles(string root)
    {
        var files = new List<SourceFile>();
        Walk(root, string.Empty, files);
        return files.OrderBy(f => f.RelativePath, StringComparer.Ordinal).ToList();
    }

    private static void Walk(string root, string relativeDirectory, List<SourceFile> files)
    {
        var directory = relativeDirectory.Length == 0 ? root : Path.Combine(root, relativeDirectory);

        foreach (var file in Directory.EnumerateFiles(directory))
        {
            var relative = Join(relativeDirectory, Path.GetFileName(file));
            if (IsScanned(relative))
            {
                files.Add(new SourceFile(relative, File.ReadAllText(file)));
            }
        }

        foreach (var sub in Directory.EnumerateDirectories(directory))
        {
            var name = Path.GetFileName(sub);
            var relative = Join(relativeDirectory, name);
            if ((relativeDirectory.Length == 0 && !RootFolders.Contains(name, StringComparer.Ordinal))
                || SkippedFolders.Contains(name, StringComparer.Ordinal)
                || SkippedPrefixes.Any(p => (relative + "/").StartsWith(p, StringComparison.Ordinal)))
            {
                continue;
            }

            Walk(root, relative, files);
        }
    }

    private static string Join(string directory, string name) => directory.Length == 0 ? name : directory + "/" + name;

    // -- Helpers --

    private static ConfigurationPlace Entry(string file, string kind, string text, int count = 1) =>
        new(file, kind, text, count, "2026-12-05 (auto), test");

    private static List<string> Check(string path, string text, params ConfigurationPlace[] closedList) =>
        Analyze([new SourceFile(path, text)], closedList);

    private static string CSharpClass(string member) => "namespace Sample;\n\npublic class C\n{\n    " + member + "\n}\n";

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
}
