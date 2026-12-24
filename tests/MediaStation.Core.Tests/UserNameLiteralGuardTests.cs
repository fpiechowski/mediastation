namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 1.1 (AD-24): the name of the author is only in the constant of the migration. The guard reads the text files of <c>src</c> and
/// <c>web/shell/src</c>.
/// </summary>
public class UserNameLiteralGuardTests
{
    private const string Literal = "Eliza";
    private const string AllowedFile = "src/MediaStation.Core/Config/StartupPreferences.cs";

    private static readonly string[] Roots = ["src", "web/shell/src"];
    private static readonly string[] Skipped = ["bin", "obj", "node_modules", "dist"];
    private static readonly string[] Extensions = [".cs", ".xaml", ".csproj", ".json", ".txt", ".md", ".xml", ".manifest", ".ts", ".tsx", ".js", ".css", ".html"];

    private static List<string> Violations(IEnumerable<(string Path, string Text)> files)
    {
        var violations = new List<string>();
        var allowed = 0;
        foreach (var (path, text) in files)
        {
            var count = text.Split(Literal).Length - 1;
            if (path == AllowedFile)
            {
                allowed = count;
            }
            else if (count > 0)
            {
                violations.Add($"{path}: {count}");
            }
        }

        if (allowed != 1)
        {
            violations.Add($"{AllowedFile}: expected 1, found {allowed}");
        }

        return violations;
    }

    private static IEnumerable<(string Path, string Text)> Sources()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "MediaStation.slnx")))
        {
            root = root.Parent!;
        }

        foreach (var folder in Roots)
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root.FullName, folder), "*", SearchOption.AllDirectories))
            {
                var path = Path.GetRelativePath(root.FullName, file).Replace('\\', '/');
                if (!path.Split('/').Intersect(Skipped, StringComparer.OrdinalIgnoreCase).Any()
                    && Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                {
                    yield return (path, File.ReadAllText(file));
                }
            }
        }
    }

    [Fact]
    public void The_name_is_only_in_the_constant_of_the_migration()
    {
        var sources = Sources().ToList();

        Assert.Contains(sources, file => file.Path == "web/shell/src/headerInfo.ts");
        Assert.Empty(Violations(sources));
    }

    [Fact]
    public void The_guard_reports_a_second_use_and_a_missing_constant()
    {
        var constant = (AllowedFile, $"const string N = \"{Literal}\";");

        Assert.Empty(Violations([constant]));
        Assert.Equal(["web/shell/src/x.ts: 1"], Violations([constant, ("web/shell/src/x.ts", $"'{Literal}'")]));
        Assert.Equal([$"{AllowedFile}: expected 1, found 2"], Violations([(AllowedFile, Literal + Literal)]));
        Assert.Equal([$"{AllowedFile}: expected 1, found 0"], Violations([]));
    }
}
