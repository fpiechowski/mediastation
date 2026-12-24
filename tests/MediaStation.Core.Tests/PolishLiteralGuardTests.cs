using System.Text;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// E01-REQ-13 (ticket 1.5): a text of the Shell or of the on-screen keyboard window comes from the dictionaries, so no file there
/// gets a new literal with a Polish letter. The list of the old literals only gets shorter: a listed literal that is gone is an error too.
/// </summary>
public class PolishLiteralGuardTests
{
    private const string Shell = "web/shell/src";
    private const string Osk = "src/MediaStation.App/Shell";
    private const string PolishLetters = "ąćęłńóśźżĄĆĘŁŃÓŚŹŻ";

    // File (from the repository root) and the exact literal. epic-wersja-angielska moves them to the dictionaries.
    // The letter variants of OskPanelModel.cs stay: they are keys of the keyboard, not texts.
    private static readonly (string File, string Literal)[] Allowed =
    [
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ą"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ć"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ę"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ł"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ń"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ó"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ś"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ź"),
        ("src/MediaStation.App/Shell/OskPanelModel.cs", "ż"),
        ("src/MediaStation.App/Shell/OskWindow.xaml", "Tu nie ma pola do pisania. Gotowe zamyka klawiaturę."),
        ("src/MediaStation.App/Shell/OskWindow.xaml.cs", "Usuń"),
        ("web/shell/src/ConfigErrorScreen.tsx", "Coś nie gra w konfiguracji"),
        ("web/shell/src/bridge.ts", "bridge: brak window.chrome.webview — shell działa poza WebView2, snapshot nie przyjdzie."),
        ("web/shell/src/configErrors.ts", "błąd"),
        ("web/shell/src/configErrors.ts", "błędy"),
        ("web/shell/src/configErrors.ts", "błędów"),
        ("web/shell/src/headerInfo.ts", "Dzień dobry"),
        ("web/shell/src/headerInfo.ts", "Dobry wieczór"),
        ("web/shell/src/tileView.ts", "Coś się zacięło. Wciśnij OK"),
        ("web/shell/src/tileView.ts", "Niedostępne"),
        ("web/shell/src/updateButton.ts", "Pobieram aktualizację…"),
        ("web/shell/src/updateButton.ts", "Uruchamiam nową wersję…"),
        ("web/shell/src/updateButton.ts", "Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz."),
    ];

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
        {
            folder = folder.Parent;
        }

        return folder!.FullName;
    }

    private static IEnumerable<string> Files()
    {
        var root = RepoRoot();
        var shell = Directory.EnumerateFiles(Path.Combine(root, Shell), "*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".ts" or ".tsx" or ".css")
            .Where(file => !Path.GetFileName(file).Contains(".test.", StringComparison.Ordinal));
        var osk = Directory.EnumerateFiles(Path.Combine(root, Osk), "Osk*")
            .Where(file => Path.GetExtension(file) is ".cs" or ".xaml");
        return shell.Concat(osk).Select(file => Path.GetRelativePath(root, file).Replace('\\', '/')).Order(StringComparer.Ordinal);
    }

    /// <summary>The literals with a Polish letter in one source file: quoted strings, and the text between tags of TSX and XAML. Comments do not count.</summary>
    private static IEnumerable<string> Literals(string source, bool markup)
    {
        var code = new StringBuilder(source.Length);
        var literals = new List<string>();
        var i = 0;
        while (i < source.Length)
        {
            var current = source[i];
            if (markup && Starts(source, i, "<!--"))
            {
                i = After(source, i + 4, "-->");
            }
            else if (!markup && Starts(source, i, "/*"))
            {
                i = After(source, i + 2, "*/");
            }
            else if (!markup && Starts(source, i, "//"))
            {
                i = After(source, i + 2, "\n");
                code.Append('\n');
            }
            else if (current is '"' or '\'' or '`')
            {
                var end = End(source, i);
                if (end < 0)
                {
                    code.Append(current);
                    i++;
                }
                else
                {
                    literals.Add(source[(i + 1)..end]);
                    code.Append('{');
                    i = end + 1;
                }
            }
            else
            {
                code.Append(current);
                i++;
            }
        }

        // What is left with a Polish letter is text between tags.
        literals.AddRange(Regex.Split(code.ToString(), "[<>{}]").Select(text => Regex.Replace(text, @"\s+", " ").Trim()));
        return literals.Where(literal => literal.Any(PolishLetters.Contains));
    }

    private static bool Starts(string source, int at, string text) => string.CompareOrdinal(source, at, text, 0, text.Length) == 0;

    private static int After(string source, int from, string end)
    {
        var found = source.IndexOf(end, from, StringComparison.Ordinal);
        return found < 0 ? source.Length : found + end.Length;
    }

    // The closing quote, or -1 for a quote with no partner on its line (an apostrophe in the text between tags). A template literal can have many lines.
    private static int End(string source, int start)
    {
        var quote = source[start];
        for (var i = start + 1; i < source.Length; i++)
        {
            if (source[i] == '\\')
            {
                i++;
            }
            else if (source[i] == quote)
            {
                return i;
            }
            else if (source[i] == '\n' && quote != '`')
            {
                return -1;
            }
        }

        return -1;
    }

    private static List<(string File, string Literal)> Found() =>
    [
        .. Files()
            .SelectMany(file => Literals(File.ReadAllText(Path.Combine(RepoRoot(), file)).Replace("\r\n", "\n"), file.EndsWith(".xaml", StringComparison.Ordinal))
                .Select(literal => (File: file, Literal: literal)))
            .Distinct(),
    ];

    [Fact]
    public void No_file_of_the_Shell_or_of_the_keyboard_window_has_a_new_Polish_literal()
    {
        var found = Found();

        var added = found.Except(Allowed).Select(item => $"{item.File}: \"{item.Literal}\"");
        var gone = Allowed.Except(found).Select(item => $"{item.File}: \"{item.Literal}\"");

        Assert.True(!added.Any(), "A text must come from src/MediaStation.Core/Strings, not from a literal:\n" + string.Join('\n', added));
        Assert.True(!gone.Any(), "Remove the unused exceptions:\n" + string.Join('\n', gone));
    }

    [Fact]
    public void The_scan_reads_strings_templates_and_the_text_between_tags_but_not_comments()
    {
        const string source = """
            // Komentarz: zażółć
            /* też ą */
            const a = 'gęś'; const b = "http://x"; const c = `jaźń ${a}`;
            return <p title="łódź">Tu jeszcze cisza.
              Muzyka dojdzie wkrótce.</p>;
            """;

        Assert.Equal(["gęś", "jaźń ${a}", "łódź", "Tu jeszcze cisza. Muzyka dojdzie wkrótce."], Literals(source, markup: false));
        Assert.Equal(["Zamknij ją"], Literals("<!-- żółw --><Button Content=\"Zamknij ją\"/>", markup: true));
    }
}
