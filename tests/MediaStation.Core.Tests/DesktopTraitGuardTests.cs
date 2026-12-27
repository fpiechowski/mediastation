using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.2 (AD-20, layer L0): a test class of <c>MediaStation.App.Tests</c> that touches the desktop must carry
/// <c>[Trait("Category", "Desktop")]</c>, so the gate (<c>Category!=Desktop</c>) never opens a window, types into Notepad or takes the
/// foreground (DW-344), and <c>Assert.Skip*</c> stays out of the gate, which does not see skips (DW-347). The guard reads the source
/// files of <c>tests/MediaStation.App.Tests</c> as text. It has no <c>Desktop</c> trait itself: it runs in the gate.
/// The logic is a pure function of the source text (<see cref="Analyze"/>), so the in-memory tests prove that it catches a defect.
/// Ticket 2.16 (DW-411): since ticket 2.9 <c>release.yml</c> also calls the gate, so the list knows three Win32 APIs more (<c>SystemEvents</c>,
/// <c>RegisterPowerSettingNotification</c>, the message-only window). A class that uses them has the trait or an entry of
/// <see cref="DesktopTraitExceptions"/> with a reason; the entry never frees it from the APIs of ticket 2.2.
/// </summary>
public class DesktopTraitGuardTests
{
    private const string AppTestsFolder = "tests/MediaStation.App.Tests";

    /// <summary>
    /// The closed list of desktop APIs of AD-20, in one place. An identifier is searched in the code without comments and without the
    /// text of literals; <c>notepad</c> is searched in the code and in the text of literals (<c>"notepad.exe"</c>), never in comments.
    /// </summary>
    private static readonly DesktopApi[] DesktopApis =
    [
        new("SendInput", @"\bSendInput\b", SearchLiterals: false, IgnoreCase: false),
        new("keybd_event", @"\bkeybd_event\b", SearchLiterals: false, IgnoreCase: false),
        new("SetForegroundWindow", @"\bSetForegroundWindow\b", SearchLiterals: false, IgnoreCase: false),
        new("SetWindowsHookEx", @"\bSetWindowsHookEx\w*", SearchLiterals: false, IgnoreCase: false),
        new("ShowWindow", @"\bShowWindow\b", SearchLiterals: false, IgnoreCase: false),
        new("ShowWindowAsync", @"\bShowWindowAsync\b", SearchLiterals: false, IgnoreCase: false),
        new(".Show()", @"\.\s*Show\s*\(\s*\)", SearchLiterals: false, IgnoreCase: false),
        new(".ShowDialog(", @"\.\s*ShowDialog\s*\(", SearchLiterals: false, IgnoreCase: false),
        new("notepad", "notepad", SearchLiterals: true, IgnoreCase: true),

        // Ticket 2.16 (DW-411): the Win32 objects that the gate also runs since ticket 2.9 (`release.yml` calls `tools/run-gates.ps1`). A class
        // that uses them needs the trait or an entry of DesktopTraitExceptions; the old APIs above always need the trait.
        new("SystemEvents", @"\bSystemEvents\b", SearchLiterals: false, IgnoreCase: false, Exemptable: true),
        new("RegisterPowerSettingNotification", @"\bRegisterPowerSettingNotification\b", SearchLiterals: false, IgnoreCase: false, Exemptable: true),
        // `HwndSource` and `MessageOnlyWindow` are how the repo makes the window (`MessageOnlyWindow.cs`); `HwndSourceHook` and `HwndMessage` do not match.
        new("message-only window", @"\b(?:CreateWindowEx\w*|HWND_MESSAGE|HwndSource|MessageOnlyWindow)\b", SearchLiterals: false, IgnoreCase: false, Exemptable: true),
    ];

    /// <summary>
    /// The explicit list of test classes that use an <c>Exemptable</c> API without the <c>Desktop</c> trait, each with its reason (2026-12-03
    /// (auto), ticket 2.16). The key is the file path relative to <c>tests/MediaStation.App.Tests</c> and the top-level class name. An entry
    /// frees the class from the exemptable APIs only; <see cref="Every_exception_entry_names_an_existing_test_class_without_the_trait"/> checks the list.
    /// </summary>
    private static readonly DesktopTraitException[] DesktopTraitExceptions =
    [
        new("PowerNotificationsHarnessTests.cs", "PowerNotificationsHarnessTests",
            "2026-12-03 (auto), Plan 2.16, DW-411: a message-only window (HWND_MESSAGE, never visible), RegisterPowerSettingNotification on it and SystemEvents; messages come from SendMessage and reflection, no input, no foreground, so no interactive session is needed"),
        new("StoreAppWindowTests.cs", "StoreAppWindowTests",
            "2026-12-27 (auto), ticket 2.7: a hidden window (HwndSource, never shown, no focus) that gets an AppUserModel.ID and a DWM cloak and is read back; no input, no foreground, so no interactive session is needed"),
        new("SessionEndSignalSourceTests.cs", "SessionEndSignalSourceTests",
            "2026-12-03 (auto), Plan 2.16, DW-411: SetProcessShutdownParameters of the test process and SystemEvents driven by reflection; no window of its own, no input, no foreground, so no interactive session is needed"),
        new("SystemEventsDisplayChangeSourceTests.cs", "SystemEventsDisplayChangeSourceTests",
            "2026-12-03 (auto), Plan 2.16, DW-411: SystemEvents driven by reflection; the screen is not touched, no window, no input, no foreground, so no interactive session is needed"),
        new("SystemEventsRegionSourceTests.cs", "SystemEventsRegionSourceTests",
            "2026-12-25 (auto), ticket 1.8: SystemEvents driven by reflection, as SystemEventsDisplayChangeSourceTests; no setting changes, no window, no input, no foreground, so no interactive session is needed"),
        new("Win32MonitorLookupTests.cs", "Win32MonitorLookupTests",
            "2026-12-03 (auto), Plan 2.16, DW-411: reads system metrics and the primary monitor only; null without a display; the guard does not catch it today, the entry records the review of DW-411"),
    ];

    private static readonly Regex TypeDeclaration = new(
        @"\b(?:record\s+(?:class|struct)|record|class|struct|interface|enum)\s+(?<name>@?[A-Za-z_]\w*)",
        RegexOptions.CultureInvariant);

    // A test attribute stands in an attribute list that opens a line or follows `]`, `{`, `}` or `;`. It is the first item of the list or
    // follows another item (`[Trait(...), Fact]`); `[SkippableFact]` and `[FactAttribute]` count too. An indexer or an argument such as
    // `map[keyTheory]` or `f(a, lastFact)` in the middle of a line does not count. The regex runs on the view without literal text.
    private static readonly Regex TestAttribute = new(
        @"(?<=^[ \t]*|[\]{};][ \t]*)\[(?:[^\[\]]*,)?\s*(?:Xunit\.)?\w*(?:Fact|Theory)(?:Attribute)?\s*[\](,]",
        RegexOptions.CultureInvariant | RegexOptions.Multiline);

    private static readonly Regex DesktopTrait = new(
        @"\bTrait(?:Attribute)?\s*\(\s*""Category""\s*,\s*""Desktop""\s*\)", RegexOptions.CultureInvariant);

    private static readonly Regex SkipCall = new(@"\bAssert\s*\.\s*(?<method>Skip(?:When|Unless)?)\s*\(", RegexOptions.CultureInvariant);

    // The reason of an exception entry starts with a date and `(auto)` (ticket 2.16).
    private static readonly Regex ReasonMarker = new(@"^\d{4}-\d{2}-\d{2} \(auto\)", RegexOptions.CultureInvariant);

    private const string TraitHint ="[Trait(\"Category\", \"Desktop\")]";

    // ── The real files ───────────────────────────────────────────────────────

    [Fact]
    public void Every_app_test_class_whose_file_uses_a_desktop_api_has_the_Desktop_trait()
    {
        var analyses = AnalyzeAppTests();

        // P2 of the retro: a guard that found nothing to check must fail, not pass.
        Assert.True(analyses.Count > 0, $"the guard found no .cs file in {AppTestsFolder}");
        Assert.True(analyses.Any(a => a.Apis.Count > 0), "the guard found no file that uses an API of the closed list; the list or the reader is broken");
        Assert.True(
            analyses.Sum(a => a.Types.Count(t => t.IsTest && t.HasTrait)) > 0,
            "the guard found no test class with the Desktop trait; the reader is broken");

        var violations = analyses.SelectMany(a => a.ApiViolations).ToArray();
        Assert.True(
            violations.Length == 0,
            "A test class of a file that uses a desktop API must have " + TraitHint + ":" + Environment.NewLine
            + string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Assert_Skip_is_called_only_in_a_class_with_the_Desktop_trait()
    {
        var analyses = AnalyzeAppTests();

        // No count of Assert.Skip calls here: zero calls is the state DW-347 aims at, so it must pass. The in-memory tests prove the reader.
        Assert.True(analyses.Count > 0, $"the guard found no .cs file in {AppTestsFolder}");

        var violations = analyses.SelectMany(a => a.SkipViolations).ToArray();
        Assert.True(
            violations.Length == 0,
            "Assert.Skip* (the gate does not see skips, DW-347) is allowed only in a class with " + TraitHint + ":" + Environment.NewLine
            + string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void The_DW301_measurement_is_explicit()
    {
        var path = Path.Combine(AppTestsRoot(), "ForegroundTextSinkNotepadTests.cs");
        Assert.True(File.Exists(path), $"no {path}");

        Assert.True(
            IsExplicit(File.ReadAllText(path), "Dw301_burst_measurement_opt_in"),
            "Dw301_burst_measurement_opt_in must be [Fact(Explicit = true)]: the measurement does not run in L5 (AD-20)");
    }

    // ── In memory: the matrix of the ticket ──────────────────────────────────

    [Fact]
    public void A_class_that_calls_SendInput_without_the_trait_is_a_violation()
    {
        var violations = Check("Foo.cs", TestClass("PInvoke.SendInput(1, inputs, 40);", name: "Foo"));

        var message = Assert.Single(violations);
        Assert.Contains("Foo.cs", message);
        Assert.Contains("class Foo ", message);
    }

    [Fact]
    public void The_same_class_with_the_trait_is_not_a_violation()
    {
        Assert.Empty(Check("Foo.cs", TestClass("PInvoke.SendInput(1, inputs, 40);", TraitHint + "\n", "Foo")));
    }

    [Theory]
    [InlineData("keybd_event(0, 0, 0, 0);")]
    [InlineData("PInvoke.SetForegroundWindow(h);")]
    [InlineData("PInvoke.SetWindowsHookEx(a, b, c, d);")]
    [InlineData("PInvoke.SetWindowsHookExW(a, b, c, d);")]
    [InlineData("PInvoke.ShowWindow(h, 5);")]
    [InlineData("PInvoke.ShowWindowAsync(h, 5);")]
    [InlineData("window.Show();")]
    [InlineData("window.ShowDialog();")]
    [InlineData("Process.Start(\"notepad.exe\");")]
    [InlineData("Process.Start(\"NOTEPAD.EXE\");")]
    public void Each_API_of_the_closed_list_is_a_violation_in_a_class_without_the_trait(string fragment)
    {
        var message = Assert.Single(Check("FooTests.cs", TestClass(fragment)));

        Assert.Contains("FooTests.cs", message);
        Assert.Contains("class FooTests ", message);
        Assert.Empty(Check("FooTests.cs", TestClass(fragment, TraitHint + "\n")));
    }

    // ── In memory: the Win32 APIs of ticket 2.16 and the exception list ──────

    private static readonly DesktopTraitException[] FooException =
        [new("FooTests.cs", "FooTests", "2026-12-03 (auto), test: no interactive session needed")];

    [Theory]
    [InlineData("SystemEvents.DisplaySettingsChanged += handler;", "SystemEvents")]
    [InlineData("PInvoke.RegisterPowerSettingNotification(h, g, 0);", "RegisterPowerSettingNotification")]
    [InlineData("PInvoke.CreateWindowEx(0, c, n, 0, 0, 0, 0, 0, p, m, i, IntPtr.Zero);", "message-only window")]
    [InlineData("PInvoke.CreateWindowExW(0, c, n, 0, 0, 0, 0, 0, p, m, i, IntPtr.Zero);", "message-only window")]
    [InlineData("var parent = HWND_MESSAGE;", "message-only window")]
    [InlineData("using var source = new HwndSource(parameters);", "message-only window")]
    [InlineData("using var window = new MessageOnlyWindow();", "message-only window")]
    public void Each_Win32_API_of_ticket_2_16_is_a_violation_without_the_trait_or_an_exception(string fragment, string label)
    {
        var message = Assert.Single(Check("FooTests.cs", TestClass(fragment)));

        Assert.Contains("FooTests.cs", message);
        Assert.Contains("class FooTests ", message);
        Assert.Contains("uses " + label + " but", message);
        Assert.Contains(nameof(DesktopTraitExceptions), message);
        Assert.Empty(Check("FooTests.cs", TestClass(fragment, TraitHint + "\n")));
        Assert.Empty(Check("FooTests.cs", TestClass(fragment), FooException));
    }

    [Fact]
    public void An_exception_does_not_free_the_class_from_an_API_of_the_old_list()
    {
        var message = Assert.Single(Check(
            "FooTests.cs", TestClass("PInvoke.SendInput(1, inputs, 40);\n        SystemEvents.PowerModeChanged += handler;"), FooException));

        Assert.Contains("uses SendInput but has no", message);
        Assert.DoesNotContain("SystemEvents", message);
        Assert.DoesNotContain(nameof(DesktopTraitExceptions), message);
    }

    [Theory]
    [InlineData("FooTests.cs", "OtherTests")]
    [InlineData("Other.cs", "FooTests")]
    public void An_exception_of_another_class_or_file_leaves_the_violation(string file, string className)
    {
        var exceptions = new DesktopTraitException[] { new(file, className, "2026-12-03 (auto), test") };

        var message = Assert.Single(Check("FooTests.cs", TestClass("SystemEvents.PowerModeChanged += handler;"), exceptions));
        Assert.Contains("class FooTests uses SystemEvents", message);
    }

    [Theory]
    [InlineData("var source = new SystemEventsDisplayChangeSource();")]
    [InlineData("var hook = new HwndSourceHook(OnMessage);")]
    [InlineData("var parameters = new HwndSourceParameters();")]
    [InlineData("var id = HwndMessage;")]
    [InlineData("// SystemEvents.PowerModeChanged += handler; new HwndSource(p); HWND_MESSAGE")]
    [InlineData("var text = \"SystemEvents, RegisterPowerSettingNotification, HwndSource, MessageOnlyWindow\";")]
    public void A_similar_name_a_comment_or_a_literal_is_not_a_Win32_API_of_ticket_2_16(string fragment)
    {
        Assert.Empty(Check("FooTests.cs", TestClass(fragment)));
    }

    [Fact]
    public void The_exception_list_of_the_repo_has_the_classes_of_DW_411_and_of_ticket_1_8()
    {
        Assert.Equal(
            ["PowerNotificationsHarnessTests", "SessionEndSignalSourceTests", "StoreAppWindowTests", "SystemEventsDisplayChangeSourceTests", "SystemEventsRegionSourceTests", "Win32MonitorLookupTests"],
            DesktopTraitExceptions.Select(e => e.Class).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Every_exception_entry_names_an_existing_test_class_without_the_trait()
    {
        var root = AppTestsRoot();
        var problems = ExceptionProblems(
            DesktopTraitExceptions,
            file => File.Exists(Path.Combine(root, file)) ? File.ReadAllText(Path.Combine(root, file)) : null);

        Assert.True(problems.Count == 0, "Invalid entries in DesktopTraitExceptions:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void An_exception_entry_with_a_missing_file_a_non_test_class_a_trait_or_no_auto_reason_is_a_problem()
    {
        const string good = "public class FooTests\n{\n    [Fact]\n    public void T() { }\n}\n";
        const string withTrait = "[Trait(\"Category\", \"Desktop\")]\npublic class FooTests\n{\n    [Fact]\n    public void T() { }\n}\n";
        const string helper = "public class FooTests\n{\n    public void T() { }\n}\n";

        List<string> Problems(string? source, string className, string reason) =>
            ExceptionProblems([new("FooTests.cs", className, reason)], _ => source);

        Assert.Empty(Problems(good, "FooTests", "2026-12-03 (auto), ok"));

        Assert.Contains("FooTests.cs", Assert.Single(Problems(null, "FooTests", "2026-12-03 (auto), ok")));
        Assert.Contains("FooTests", Assert.Single(Problems(good, "BarTests", "2026-12-03 (auto), ok")));
        Assert.Contains("FooTests", Assert.Single(Problems(helper, "FooTests", "2026-12-03 (auto), ok")));
        Assert.Contains("FooTests", Assert.Single(Problems(withTrait, "FooTests", "2026-12-03 (auto), ok")));
        Assert.Contains("FooTests", Assert.Single(Problems(good, "FooTests", "2026-12-03, no marker")));
        Assert.Contains("FooTests", Assert.Single(Problems(good, "FooTests", "no date (auto), marker only")));
        Assert.Contains("FooTests", Assert.Single(Problems(good, "FooTests", "")));
    }

    [Theory]
    [InlineData("Assert.Skip(\"x\");", "Assert.Skip ")]
    [InlineData("Assert.SkipWhen(true, \"x\");", "Assert.SkipWhen ")]
    [InlineData("Assert.SkipUnless(false, \"x\");", "Assert.SkipUnless ")]
    public void Assert_Skip_in_a_class_without_the_trait_is_a_violation_with_the_line(string statement, string callText)
    {
        var source = TestClass(statement);
        var line = Array.FindIndex(source.Split('\n'), l => l.Contains("Assert.Skip", StringComparison.Ordinal)) + 1;

        var message = Assert.Single(Check("FooTests.cs", source));

        Assert.Contains("FooTests.cs", message);
        Assert.Contains("class FooTests ", message);
        Assert.Contains(callText + "at line " + line + " ", message);
        Assert.Empty(Check("FooTests.cs", TestClass(statement, TraitHint + "\n")));
    }

    [Fact]
    public void Assert_Skip_in_a_nested_type_of_a_class_with_the_trait_is_not_a_violation()
    {
        const string source = """
            namespace Sample;

            [Collection("X")]
            [Trait("Category", "Desktop")]
            public class SinkTests
            {
                [Fact]
                public void T() { }

                private sealed class Helper
                {
                    public void Open() { Assert.Skip("no desktop"); }
                }
            }
            """;

        Assert.Empty(Check("SinkTests.cs", source));
    }

    [Fact]
    public void A_desktop_api_in_a_helper_class_makes_the_test_class_next_to_it_a_violation()
    {
        const string source = """
            namespace Sample;

            public class Helper
            {
                public static void Press() { PInvoke.SendInput(1, null, 40); }
            }

            public class FooTests
            {
                [Fact]
                public void T() { Helper.Press(); }
            }
            """;

        var message = Assert.Single(Check("FooTests.cs", source));
        Assert.Contains("class FooTests ", message);
    }

    [Fact]
    public void A_desktop_api_only_in_a_comment_is_not_a_violation()
    {
        const string source = """
            namespace Sample;

            /// <summary>It does no <c>SendInput</c>; it does not call notepad.</summary>
            public class FooTests
            {
                // SetForegroundWindow is not called here.
                /* ShowWindow(h, 5); notepad */
                [Fact]
                public void T() { }
            }
            """;

        Assert.Empty(Check("FooTests.cs", source));
    }

    [Fact]
    public void A_name_that_only_looks_like_an_API_is_not_a_violation()
    {
        const string source = """
            namespace Sample;

            public class FooTests
            {
                private const uint Flags = SWP_SHOWWINDOW;

                [Fact]
                public void T()
                {
                    var start = Start(showDialog: _ => Task.CompletedTask);
                    var text = "SendInput failed";
                    var file = new ShowDialogStub();
                }
            }
            """;

        Assert.Empty(Check("FooTests.cs", source));
    }

    [Fact]
    public void The_trait_on_a_method_does_not_count_for_the_class()
    {
        const string source = """
            namespace Sample;

            public class FooTests
            {
                [Fact, Trait("Category", "Desktop")]
                public void T() { PInvoke.SendInput(1, null, 40); }
            }
            """;

        var message = Assert.Single(Check("FooTests.cs", source));
        Assert.Contains("class FooTests ", message);
    }

    [Theory]
    [InlineData("[Collection(\"ForegroundHarness\"), Trait(\"Category\", \"Desktop\")]\n")]
    [InlineData("[Collection(\"ForegroundHarness\")]\n[Trait(\"Category\", \"Desktop\")]\n")]
    [InlineData("[Xunit.Trait(\"Category\", \"Desktop\")]\n")]
    public void The_trait_counts_in_each_form_of_a_class_attribute(string attributes)
    {
        Assert.Empty(Check("FooTests.cs", TestClass("PInvoke.SendInput(1, null, 40);", attributes)));
    }

    [Fact]
    public void A_literal_that_looks_like_code_does_not_confuse_the_class_boundaries()
    {
        const string source = """"
            namespace Sample;

            public static class Literals
            {
                public const char Open = '{';
                public const char Quote = '"';
                public const string Verbatim = @"a}b";
                public const string Raw = """{ // """;
                public const string Slashes = "http://x/{";
                public static string Hole(int x) => $"{x}}}";
                public static string Nested(int x) => $"{(x > 0 ? "a}" : "b{")}";
                public static string RawHole(int x) => $$"""{ {{x}} }""";
            }

            public class FooTests
            {
                [Fact]
                public void T() { PInvoke.SendInput(1, null, 40); }
            }
            """";

        var analysis = Analyze("FooTests.cs", source);

        Assert.Equal(["Literals", "FooTests"], analysis.Types.Select(t => t.Name).ToArray());
        Assert.Equal([false, true], analysis.Types.Select(t => t.IsTest).ToArray());
        var message = Assert.Single(analysis.ApiViolations);
        Assert.Contains("class FooTests ", message);
    }

    [Fact]
    public void A_type_nested_in_a_class_belongs_to_that_class_and_a_record_without_a_body_ends_at_the_semicolon()
    {
        const string source = """
            namespace Sample;

            public record Pair(int A, bool B);

            public class FooTests
            {
                private sealed record HookEvent(int Key, bool Down);

                private sealed class Probe(bool managed) : IProbe
                {
                    public void Open() { PInvoke.SendInput(1, null, 40); }
                }

                [Fact]
                public void T() { }
            }
            """;

        var analysis = Analyze("FooTests.cs", source);

        Assert.Equal(["Pair", "FooTests"], analysis.Types.Select(t => t.Name).ToArray());
        Assert.Single(analysis.ApiViolations);
    }

    [Theory]
    [InlineData("[Collection(\"X\"), Fact]")]
    [InlineData("[Trait(\"Area\", \"x\"), Theory]")]
    [InlineData("[Xunit.Fact]")]
    [InlineData("[FactAttribute]")]
    [InlineData("[SkippableFact]")]
    public void A_test_attribute_in_any_position_of_the_list_makes_a_test_class(string attribute)
    {
        var source = "namespace Sample;\n\npublic class FooTests\n{\n    " + attribute + "\n    public void T() { PInvoke.SendInput(1, null, 40); }\n}\n";

        var analysis = Analyze("FooTests.cs", source);

        Assert.True(Assert.Single(analysis.Types).IsTest);
        Assert.Single(analysis.ApiViolations);
    }

    [Theory]
    [InlineData("var x = map[keyTheory];")]
    [InlineData("Use(a, lastFact);")]
    [InlineData("int[] all = [first, LastFact];")]
    public void A_name_that_ends_in_Fact_or_Theory_inside_code_does_not_make_a_test_class(string statement)
    {
        var source = "namespace Sample;\n\npublic class Helper\n{\n    public void Run()\n    {\n        " + statement
            + "\n        PInvoke.SendInput(1, null, 40);\n    }\n}\n";

        var analysis = Analyze("Helper.cs", source);

        Assert.False(Assert.Single(analysis.Types).IsTest);
        Assert.Empty(analysis.ApiViolations);
    }

    [Fact]
    public void A_test_attribute_after_a_brace_on_the_same_line_makes_a_test_class()
    {
        var analysis = Analyze("FooTests.cs", "namespace Sample;\npublic class FooTests { [Fact] public void T() { PInvoke.SendInput(1, null, 40); } }\n");

        Assert.True(Assert.Single(analysis.Types).IsTest);
        Assert.Single(analysis.ApiViolations);
    }

    [Fact]
    public void Only_the_test_class_without_the_trait_is_a_violation_when_a_file_has_two()
    {
        const string source = """
            namespace Sample;

            [Trait("Category", "Desktop")]
            public class DesktopTests
            {
                [Fact]
                public void T() { PInvoke.SendInput(1, null, 40); }
            }

            public class PlainTests
            {
                [Fact]
                public void T() { }
            }
            """;

        var message = Assert.Single(Check("Both.cs", source));
        Assert.Contains("class PlainTests ", message);
    }

    [Theory]
    [InlineData("var a = $@\"{{ SendInput }} {x}\";")]
    [InlineData("var a = @$\"{{ SendInput }} {x}\";")]
    [InlineData("var a = $\"SendInput {x}\" + \"// not a comment\";")]
    public void A_desktop_api_inside_an_interpolated_or_verbatim_string_is_not_a_violation(string statement)
    {
        Assert.Empty(Check("FooTests.cs", TestClass(statement)));
    }

    [Fact]
    public void A_desktop_api_in_a_hole_of_an_interpolated_string_is_a_violation()
    {
        Assert.Single(Check("FooTests.cs", TestClass("var a = $\"{PInvoke.SendInput(1, null, 40)}\";")));
    }

    [Fact]
    public void A_source_with_CRLF_line_ends_gives_the_same_result_and_the_right_line()
    {
        var source = TestClass("// SendInput in a comment\nAssert.Skip(\"x\");").Replace("\n", "\r\n", StringComparison.Ordinal);
        var line = Array.FindIndex(source.Split("\r\n"), l => l.Contains("Assert.Skip", StringComparison.Ordinal)) + 1;

        var message = Assert.Single(Check("FooTests.cs", source));

        Assert.Contains("Assert.Skip at line " + line + " ", message);
    }

    [Fact]
    public void Assert_Skip_outside_every_class_is_a_violation_named_none()
    {
        var message = Assert.Single(Check("Top.cs", "Assert.Skip(\"x\");\n"));

        Assert.Contains("Top.cs: class (none) calls Assert.Skip at line 1 ", message);
    }

    [Fact]
    public void The_DW301_check_tells_an_explicit_method_from_one_that_is_not()
    {
        const string ordinary = """
            public class FooTests
            {
                /// <summary>[Fact(Explicit = true)] in a comment does not count.</summary>
                [Fact]
                public void Dw301_burst_measurement_opt_in() { }
            }
            """;
        const string explicitOnly = """
            public class FooTests
            {
                [Fact]
                public void Other() { }

                [Fact(Explicit = true)]
                public void Dw301_burst_measurement_opt_in() { }
            }
            """;
        const string otherMethodExplicit = """
            public class FooTests
            {
                [Fact(Explicit = true)]
                public void Other() { }

                [Fact]
                public void Dw301_burst_measurement_opt_in() { }
            }
            """;

        Assert.False(IsExplicit(ordinary, "Dw301_burst_measurement_opt_in"));
        Assert.True(IsExplicit(explicitOnly, "Dw301_burst_measurement_opt_in"));
        Assert.False(IsExplicit(otherMethodExplicit, "Dw301_burst_measurement_opt_in"));
        Assert.False(IsExplicit(explicitOnly, "Missing_method"));
    }

    // ── The pure function ────────────────────────────────────────────────────

    private sealed record DesktopApi(string Label, string Pattern, bool SearchLiterals, bool IgnoreCase, bool Exemptable = false)
    {
        public Regex Regex { get; } = new(Pattern, RegexOptions.CultureInvariant | (IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));
    }

    private sealed record DesktopTraitException(string File, string Class, string Reason);

    private sealed record TypeInfo(string Name, bool IsTest, bool HasTrait, int BodyStart, int BodyEnd);

    private sealed record FileAnalysis(
        IReadOnlyList<string> Apis,
        IReadOnlyList<TypeInfo> Types,
        int SkipCalls,
        IReadOnlyList<string> ApiViolations,
        IReadOnlyList<string> SkipViolations);

    /// <summary>The problems of an exception list: each entry needs an existing file, a top-level test class without the trait and an <c>(auto)</c> reason.</summary>
    private static List<string> ExceptionProblems(IEnumerable<DesktopTraitException> entries, Func<string, string?> readSource)
    {
        var problems = new List<string>();
        foreach (var entry in entries)
        {
            var name = $"{entry.File} / {entry.Class}";
            var source = readSource(entry.File);
            if (source is null)
            {
                problems.Add($"{name}: no file {entry.File} in {AppTestsFolder}");
            }
            else
            {
                var type = Analyze(entry.File, source).Types.FirstOrDefault(t => t.Name == entry.Class);
                if (type is not { IsTest: true })
                {
                    problems.Add($"{name}: {entry.Class} is not a top-level test class of the file");
                }
                else if (type.HasTrait)
                {
                    problems.Add($"{name}: {entry.Class} has the Desktop trait, so it needs no entry");
                }
            }

            if (!ReasonMarker.IsMatch(entry.Reason))
            {
                problems.Add($"{name}: the reason must start with a date and (auto), as in `2026-12-03 (auto), ...`");
            }
        }

        return problems;
    }

    /// <summary>The violations of one source file: a message per test class and per <c>Assert.Skip*</c> call.</summary>
    private static IReadOnlyList<string> Check(string relativePath, string source, IReadOnlyList<DesktopTraitException>? exceptions = null)
    {
        var analysis = Analyze(relativePath, source, exceptions);
        return analysis.ApiViolations.Concat(analysis.SkipViolations).ToArray();
    }

    private static FileAnalysis Analyze(string relativePath, string source, IReadOnlyList<DesktopTraitException>? exceptions = null)
    {
        exceptions ??= [];
        var views = Lex(source);
        var code = views.Code;
        var full = views.Full;

        var declarations = FindTypes(code);
        var types = new List<TypeInfo>();
        foreach (var declaration in declarations.Where(d => !declarations.Any(o => o != d && o.BodyStart >= 0 && o.BodyStart < d.Start && d.Start < o.BodyEnd)))
        {
            var header = HeaderBefore(code, full, declaration.Start);
            var isTest = declaration.BodyStart >= 0
                && TestAttribute.IsMatch(code.Substring(declaration.BodyStart, declaration.BodyEnd - declaration.BodyStart));
            types.Add(new TypeInfo(declaration.Name, isTest, DesktopTrait.IsMatch(header), declaration.BodyStart, declaration.BodyEnd));
        }

        var found = DesktopApis.Where(api => api.Regex.IsMatch(api.SearchLiterals ? full : code)).ToArray();
        var apis = found.Select(api => api.Label).ToArray();

        var apiViolations = new List<string>();
        if (found.Length > 0)
        {
            foreach (var type in types.Where(t => t.IsTest && !t.HasTrait))
            {
                // An entry of the exception list frees the class from the Exemptable APIs only (ticket 2.16).
                var exempt = exceptions.Any(e => e.File == relativePath && e.Class == type.Name);
                var blocking = found.Where(api => !(exempt && api.Exemptable)).ToArray();
                if (blocking.Length == 0)
                {
                    continue;
                }

                var way = blocking.Any(api => api.Exemptable)
                    ? $"{TraitHint} or an entry in {nameof(DesktopTraitExceptions)}"
                    : TraitHint;
                apiViolations.Add($"{relativePath}: class {type.Name} uses {string.Join('/', blocking.Select(api => api.Label))} but has no {way}");
            }
        }

        var skipCalls = SkipCall.Matches(code);
        var skipViolations = new List<string>();
        foreach (Match call in skipCalls)
        {
            var owner = types.FirstOrDefault(t => t.BodyStart >= 0 && t.BodyStart < call.Index && call.Index < t.BodyEnd);
            if (owner is { HasTrait: true })
            {
                continue;
            }

            var line = 1 + code.AsSpan(0, call.Index).Count('\n');
            skipViolations.Add($"{relativePath}: class {owner?.Name ?? "(none)"} calls Assert.{call.Groups["method"].Value} at line {line} but has no {TraitHint}");
        }

        return new FileAnalysis(apis, types, skipCalls.Count, apiViolations, skipViolations);
    }

    private sealed record TypeDeclarationSpan(string Name, int Start, int BodyStart, int BodyEnd);

    private static List<TypeDeclarationSpan> FindTypes(string code)
    {
        var spans = new List<TypeDeclarationSpan>();
        foreach (Match match in TypeDeclaration.Matches(code))
        {
            var name = match.Groups["name"].Value;
            if (name is "where" or "new")
            {
                continue;
            }

            // The body starts at the first '{' outside the parentheses of a primary constructor; `;` before it means no body (`record Pair(int A);`).
            var bodyStart = -1;
            var parentheses = 0;
            for (var i = match.Index + match.Length; i < code.Length; i++)
            {
                var c = code[i];
                if (c == '(')
                {
                    parentheses++;
                }
                else if (c == ')')
                {
                    parentheses--;
                }
                else if (parentheses == 0 && c == ';')
                {
                    break;
                }
                else if (parentheses == 0 && c == '{')
                {
                    bodyStart = i;
                    break;
                }
            }

            if (bodyStart < 0)
            {
                spans.Add(new TypeDeclarationSpan(name, match.Index, -1, -1));
                continue;
            }

            var depth = 0;
            var end = code.Length - 1;
            for (var i = bodyStart; i < code.Length; i++)
            {
                if (code[i] == '{')
                {
                    depth++;
                }
                else if (code[i] == '}' && --depth == 0)
                {
                    end = i;
                    break;
                }
            }

            spans.Add(new TypeDeclarationSpan(name, match.Index, bodyStart, end));
        }

        return spans;
    }

    /// <summary>The text between the end of the previous member and <paramref name="index"/>: attribute lists and modifiers.</summary>
    private static string HeaderBefore(string code, string full, int index)
    {
        var boundary = index == 0 ? -1 : code.LastIndexOfAny([';', '{', '}'], index - 1);
        return full[(boundary + 1)..index];
    }

    private static bool IsExplicit(string source, string method)
    {
        var views = Lex(source);
        var declaration = Regex.Match(views.Code, @"\bvoid\s+" + Regex.Escape(method) + @"\s*\(");
        if (!declaration.Success)
        {
            return false;
        }

        var header = HeaderBefore(views.Code, views.Full, declaration.Index);
        return Regex.IsMatch(header, @"\[\s*(?:Xunit\.)?(?:Fact|Theory)(?:Attribute)?\s*\([^\]]*\bExplicit\s*=\s*true\b");
    }

    // ── The reader of C# source ──────────────────────────────────────────────

    internal sealed record SourceViews(string Code, string Full);

    /// <summary>
    /// Two views of a source of the same length (new lines stay, so offsets and line numbers agree). <c>Code</c>: comments and the text of
    /// literals replaced by spaces; <c>Full</c>: only comments replaced by spaces.
    /// </summary>
    internal static SourceViews Lex(string source)
    {
        var lexer = new Lexer(source);
        lexer.ScanCode(inHole: false);
        return new SourceViews(new string(lexer.Code), new string(lexer.Full));
    }

    private sealed class Lexer(string s)
    {
        private int _i;

        public char[] Code { get; } = s.ToCharArray();

        public char[] Full { get; } = s.ToCharArray();

        /// <summary>Scans code. In an interpolation hole, it stops at the closing brace and leaves the position on it.</summary>
        public void ScanCode(bool inHole)
        {
            var depth = 0;
            while (_i < s.Length)
            {
                var c = s[_i];
                var next = Peek(1);

                if (c == '/' && next == '/')
                {
                    var end = _i;
                    while (end < s.Length && s[end] != '\n')
                    {
                        end++;
                    }

                    Blank(Code, _i, end);
                    Blank(Full, _i, end);
                    _i = end;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    var close = s.IndexOf("*/", _i + 2, StringComparison.Ordinal);
                    var end = close < 0 ? s.Length : close + 2;
                    Blank(Code, _i, end);
                    Blank(Full, _i, end);
                    _i = end;
                    continue;
                }

                if (c == '\'')
                {
                    ScanChar();
                    continue;
                }

                if ((c == '"' || c == '$' || c == '@') && TryScanString())
                {
                    continue;
                }

                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    if (depth == 0 && inHole)
                    {
                        return;
                    }

                    depth = Math.Max(depth - 1, 0);
                }

                _i++;
            }
        }

        private void ScanChar()
        {
            var start = _i++;
            while (_i < s.Length && s[_i] != '\'' && s[_i] != '\n')
            {
                _i += s[_i] == '\\' ? 2 : 1;
            }

            _i = Math.Min(_i, s.Length);
            Blank(Code, start + 1, _i);
            if (_i < s.Length && s[_i] == '\'')
            {
                _i++;
            }
        }

        private bool TryScanString()
        {
            var p = _i;
            var dollars = 0;
            var verbatim = false;
            while (p < s.Length && (s[p] == '$' || s[p] == '@'))
            {
                if (s[p] == '$')
                {
                    dollars++;
                }
                else
                {
                    verbatim = true;
                }

                p++;
            }

            if (p >= s.Length || s[p] != '"')
            {
                return false;
            }

            var quotes = 0;
            while (p + quotes < s.Length && s[p + quotes] == '"')
            {
                quotes++;
            }

            var rawQuotes = 0;
            if (!verbatim && quotes >= 3)
            {
                rawQuotes = quotes;
                p += quotes;
            }
            else if (!verbatim && quotes == 2)
            {
                _i = p + 2;
                return true;
            }
            else
            {
                p++;
            }

            _i = p;
            ScanStringBody(dollars, verbatim, rawQuotes);
            return true;
        }

        private void ScanStringBody(int dollars, bool verbatim, int rawQuotes)
        {
            var segment = _i;
            while (_i < s.Length)
            {
                var c = s[_i];
                if (rawQuotes > 0)
                {
                    if (c == '"')
                    {
                        var run = RunLength('"');
                        if (run >= rawQuotes)
                        {
                            Blank(Code, segment, _i);
                            _i += run;
                            return;
                        }

                        _i += run;
                        continue;
                    }
                }
                else if (verbatim)
                {
                    if (c == '"')
                    {
                        if (Peek(1) == '"')
                        {
                            _i += 2;
                            continue;
                        }

                        Blank(Code, segment, _i);
                        _i++;
                        return;
                    }
                }
                else
                {
                    if (c == '\\')
                    {
                        _i += 2;
                        continue;
                    }

                    if (c == '"')
                    {
                        Blank(Code, segment, _i);
                        _i++;
                        return;
                    }

                    if (c == '\n')
                    {
                        // An unterminated string: stop at the end of the line instead of eating the file.
                        Blank(Code, segment, _i);
                        return;
                    }
                }

                if (dollars > 0 && c == '{')
                {
                    var run = RunLength('{');
                    if (dollars == 1 && run >= 2)
                    {
                        _i += 2;
                        continue;
                    }

                    if (run < dollars)
                    {
                        _i += run;
                        continue;
                    }

                    // The hole opens with the last `dollars` braces of the run; braces before them are text.
                    var open = _i + run - dollars;
                    Blank(Code, segment, open + dollars);
                    _i = open + dollars;
                    ScanCode(inHole: true);
                    var close = Math.Min(_i + dollars, s.Length);
                    Blank(Code, _i, close);
                    _i = close;
                    segment = _i;
                    continue;
                }

                if (dollars == 1 && c == '}' && Peek(1) == '}')
                {
                    _i += 2;
                    continue;
                }

                _i++;
            }

            Blank(Code, segment, s.Length);
        }

        private char Peek(int offset) => _i + offset < s.Length ? s[_i + offset] : '\0';

        private int RunLength(char c)
        {
            var length = 0;
            while (_i + length < s.Length && s[_i + length] == c)
            {
                length++;
            }

            return length;
        }

        private static void Blank(char[] target, int from, int to)
        {
            for (var i = Math.Max(from, 0); i < to && i < target.Length; i++)
            {
                if (target[i] != '\n' && target[i] != '\r')
                {
                    target[i] = ' ';
                }
            }
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static string TestClass(string statement, string attributes = "", string name = "FooTests") =>
        "namespace Sample;\n\n" + attributes + "public class " + name + "\n{\n    [Fact]\n    public void T()\n    {\n        " + statement + "\n    }\n}\n";

    private static List<FileAnalysis> AnalyzeAppTests()
    {
        var root = AppTestsRoot();
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Relative: Path.GetRelativePath(root, path).Replace('\\', '/')))
            .Where(file => !file.Relative.StartsWith("obj/", StringComparison.Ordinal) && !file.Relative.StartsWith("bin/", StringComparison.Ordinal))
            .OrderBy(file => file.Relative, StringComparer.Ordinal);

        return files.Select(file => Analyze(file.Relative, File.ReadAllText(file.Path), DesktopTraitExceptions)).ToList();
    }

    private static string AppTestsRoot()
    {
        var path = Path.Combine(FindRepoRoot(), AppTestsFolder);
        Assert.True(Directory.Exists(path), $"no {path}");
        return path;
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

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }
}
