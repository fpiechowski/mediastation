using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MediaStation.Core.Config;

namespace MediaStation.Core.Tests;

/// <summary>
/// Each case of <see cref="PublishReleaseScriptTests"/> starts pwsh and git. Beside the other tests, that load can make a test
/// with a time limit fail, so the class runs alone.
/// </summary>
[CollectionDefinition(PublishScriptCollection.Name, DisableParallelization = true)]
public sealed class PublishScriptCollection
{
    public const string Name = "PublishScript";
}

/// <summary>
/// Ticket 5.1 (AD-33, E05-REQ-01 to 06): runs the <c>run</c> of the publish step of the real <c>release.yml</c>, which calls the real
/// <c>tools/publish-release.ps1</c> (a copy in a temporary folder), with <c>pwsh</c>. A stub <c>gh.ps1</c> first on PATH records each call
/// with its token and body, and answers from the scenario; a call that the scenario does not know fails it. Nothing reaches GitHub. Each run
/// also checks the tokens: only a call for the releases repository has RELEASES_TOKEN, no call sees the variable RELEASES_TOKEN, and neither
/// token is in the output, in an argument or in a request body. The names of the repositories are placeholders, not product values.
/// </summary>
[Collection(PublishScriptCollection.Name)]
public class PublishReleaseScriptTests
{
    private const string Code = "octo-org/media-app";
    private const string Releases = "octo-org/media-app-releases";
    private const string CodeToken = "code-token-7f3a";
    private const string ReleasesToken = "releases-token-91bc";
    private const string Tag = "v1.2.3";
    private const string Zip = "MediaStation-1.2.3-win-x64.zip";

    private const string Stub = """
        $scenario = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'scenario.json') -Raw | ConvertFrom-Json -AsHashtable
        $all = [string[]]$args
        if ($all[0] -eq 'api') {
            $at = [array]::IndexOf($all, '--method')
            $method = if ($at -ge 0) { $all[$at + 1] } else { 'GET' }
            $key = "$method $($all | Where-Object { $_.StartsWith('repos/') } | Select-Object -First 1)"
        }
        else { $key = "$($all[0]) $($all[1]) $($all[[array]::IndexOf($all, '--repo') + 1])" }
        $body = $null
        $in = [array]::IndexOf($all, '--input')
        if ($in -ge 0) { $body = Get-Content -LiteralPath $all[$in + 1] -Raw }
        $record = [ordered]@{ key = $key; args = $all; token = [string]$env:GH_TOKEN; releasesToken = [string]$env:RELEASES_TOKEN; body = $body }
        Add-Content -LiteralPath (Join-Path $PSScriptRoot 'calls.jsonl') -Value (ConvertTo-Json -InputObject $record -Compress -Depth 5) -Encoding utf8
        if ($scenario.fail -ccontains $key) { [Console]::Error.WriteLine("stub: failed $key"); exit 1 }
        # A blob answers with its own content as the sha, so the tree of the next call shows which content each path got.
        if ($key.EndsWith('/git/blobs')) { ConvertTo-Json -InputObject @{ sha = "b64:$((ConvertFrom-Json $body).content)" } -Compress; exit 0 }
        if ($scenario.answers.Contains($key)) { $scenario.answers[$key]; exit 0 }
        [Console]::Error.WriteLine("stub: unexpected call $key")
        exit 9
        """;

    // ---- E05-REQ-01: the target repositories and the flags. ----

    [Fact]
    public void Two_repositories_get_drafts_with_all_files_before_any_release_is_visible()
    {
        using var scene = new Scene();

        var run = scene.Publish();

        run.Passed();
        Assert.Equal(
            [
                $"GET repos/{Code}",
                $"GET repos/{Releases}",
                List(Code),
                List(Releases),
                Commits,
                $"release create {Code}",
                $"release create {Releases}",
                $"release edit {Code}",
                $"release edit {Releases}",
            ],
            run.Keys);
        Assert.Equal(["api", "--paginate", "--slurp", $"repos/{Code}/releases?per_page=100"], run.Calls[2].Args);
        Assert.Equal(scene.CreateArguments(Code, "--verify-tag"), run.Call($"release create {Code}").Args);
        Assert.Equal(scene.CreateArguments(Releases), run.Call($"release create {Releases}").Args);
        Assert.Equal(["release", "edit", Tag, "--repo", Code, "--draft=false", "--latest"], run.Call($"release edit {Code}").Args);
        Assert.Equal(["release", "edit", Tag, "--repo", Releases, "--draft=false", "--latest"], run.Call($"release edit {Releases}").Args);
    }

    [Fact]
    public void A_private_code_repository_gets_no_release()
    {
        using var scene = new Scene(defaultRepo: Releases);
        scene.Answers[$"GET repos/{Code}"] = """{"private":true}""";

        var run = scene.Publish();

        run.Passed();
        Assert.Equal([$"GET repos/{Code}", $"GET repos/{Releases}", List(Releases), Commits, $"release create {Releases}", $"release edit {Releases}"], run.Keys);
    }

    [Theory]
    [InlineData("""{"private":true,"default_branch":"trunk"}""")]
    [InlineData("""{"default_branch":"trunk"}""")]
    public void A_releases_repository_that_is_not_public_publishes_nothing(string answer)
    {
        using var scene = new Scene();
        scene.Answers[$"GET repos/{Releases}"] = answer;

        var run = scene.Publish();

        run.Stopped($"{Releases} is not a public repository");
        run.ChangedNothing();
    }

    [Fact]
    public void A_releases_variable_with_an_old_name_of_the_code_repository_publishes_nothing()
    {
        using var scene = new Scene();
        scene.Answers[$"GET repos/{Releases}"] = """{"id":1,"private":false,"default_branch":"trunk"}""";

        var run = scene.Publish();

        run.Stopped($"the variable RELEASES_REPO ({Releases}) leads to the code repository {Code}");
        run.ChangedNothing();
    }

    [Fact]
    public void A_prerelease_is_a_prerelease_in_both_repositories_never_latest_and_copies_no_documentation()
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));
        scene.WriteAssets("1.2.3-rc.1");

        var run = scene.Publish("1.2.3-rc.1");

        run.Passed();
        Assert.Equal(
            [$"GET repos/{Code}", $"GET repos/{Releases}", List(Code), List(Releases), Commits, $"release create {Code}", $"release create {Releases}", $"release edit {Code}", $"release edit {Releases}"],
            run.Keys);
        foreach (var call in run.Calls.Where(call => call.Args[0] == "release"))
        {
            Assert.Contains("--prerelease", call.Args);
            Assert.DoesNotContain("--latest", call.Args);
        }
    }

    // ---- E05-REQ-02: the settings. ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Without_the_variable_and_the_secret_only_the_code_repository_gets_the_release_as_before(string? setting)
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));

        var run = scene.Publish(releasesRepo: setting, releasesToken: setting);

        run.Passed();
        Assert.Equal([List(Code), $"release create {Code}", $"release edit {Code}"], run.Keys);
        Assert.Equal(scene.CreateArguments(Code, "--verify-tag"), run.Call($"release create {Code}").Args);
        Assert.Equal(["release", "edit", Tag, "--repo", Code, "--draft=false", "--latest"], run.Call($"release edit {Code}").Args);
    }

    [Theory]
    [InlineData(Releases, null, "RELEASES_TOKEN is missing")]
    [InlineData(null, ReleasesToken, "RELEASES_REPO is missing")]
    [InlineData("", ReleasesToken, "RELEASES_REPO is missing")]
    public void Half_of_the_settings_stops_before_any_call(string? repo, string? token, string expected)
    {
        using var scene = new Scene();

        var run = scene.Publish(releasesRepo: repo, releasesToken: token);

        run.Stopped(expected);
        Assert.Empty(run.Calls);
    }

    [Theory]
    [InlineData("noslash")]
    [InlineData("octo-org/media/app")]
    [InlineData("octo-org/..")]
    [InlineData("octo-org/media-app-releases ")]
    [InlineData("Octo-Org/MEDIA-APP")]
    public void A_bad_releases_variable_stops_before_any_call(string repo)
    {
        using var scene = new Scene();

        var run = scene.Publish(releasesRepo: repo);

        run.Stopped("the variable RELEASES_REPO");
        Assert.Empty(run.Calls);
    }

    // ---- E05-REQ-03: the default address of the app. ----

    [Theory]
    [InlineData(ReleasesToken, Releases, "octo-org/other", $"{Code}, {Releases}")]
    [InlineData(null, null, Releases, Code)]
    public void A_default_address_outside_the_targets_publishes_nothing(string? token, string? repo, string address, string targets)
    {
        using var scene = new Scene(defaultRepo: address);

        var run = scene.Publish(releasesRepo: repo, releasesToken: token);

        run.Stopped($"the default update.repo '{address}' is not among the target repositories: {targets}");
        run.ChangedNothing();
    }

    [Fact]
    public void A_private_code_repository_as_the_default_address_publishes_nothing()
    {
        using var scene = new Scene();
        scene.Answers[$"GET repos/{Code}"] = """{"private":true}""";

        var run = scene.Publish();

        run.Stopped($"the default update.repo '{Code}' is not among the target repositories: {Releases}");
        run.ChangedNothing();
    }

    [Theory]
    [InlineData("")]
    [InlineData("    public string Repo { get; init; } = \"octo-org/media-app\";\n    public string Repo { get; init; } = \"octo-org/media-app\";")]
    public void A_default_address_that_cannot_be_read_publishes_nothing(string lines)
    {
        using var scene = new Scene();
        scene.ReplaceDefaultLine(lines);

        var run = scene.Publish();

        run.Stopped("exactly one line with the default update.repo");
        Assert.Empty(run.Calls);
    }

    [Fact]
    public void The_address_that_the_script_reads_is_the_default_of_the_app()
    {
        var address = new UpdateSettings().Repo;
        using var scene = new Scene(defaultRepo: null);

        scene.Publish(releasesRepo: null, releasesToken: null).Stopped($"the default update.repo '{address}' is not among");

        // With that repository as the code repository, the real description of the release passes too: it does not name it.
        scene.Publish(releasesRepo: null, releasesToken: null, code: address).Passed();
    }

    // ---- E05-REQ-04: drafts first, nothing overwritten. ----

    [Fact]
    public void A_failed_draft_in_the_releases_repository_shows_no_release()
    {
        using var scene = new Scene();
        scene.Fail.Add($"release create {Releases}");

        var run = scene.Publish();

        run.Stopped($"gh release create failed for {Releases}");
        Assert.DoesNotContain(run.Keys, key => key.StartsWith("release edit", StringComparison.Ordinal));
        Assert.Contains($"a draft of {Tag} (maybe without all its files) can be in: {Code}, {Releases}", run.Output, StringComparison.Ordinal);
        Assert.Contains("docs/release.md", run.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("is visible in", run.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Code, """[[{"tag_name":"v1.2.3","draft":false}]]""")]
    [InlineData(Releases, """[[{"tag_name":"v1.2.2","draft":false}],[{"tag_name":"v1.2.3","draft":false}]]""")]
    [InlineData(Releases, """[[{"tag_name":"v1.2.3","draft":true}]]""")]
    public void A_release_of_the_tag_that_exists_stops_before_any_change(string repo, string pages)
    {
        using var scene = new Scene();
        scene.Answers[List(repo)] = pages;

        var run = scene.Publish();

        run.Stopped($"{repo} already has a release or a draft of {Tag}");
        Assert.Contains("'Clean up after an interrupted publication' in docs/release.md", run.Output, StringComparison.Ordinal);
        run.ChangedNothing();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_releases_repository_without_a_commit_publishes_nothing(bool ghFails)
    {
        using var scene = new Scene();
        if (ghFails)
        {
            scene.Fail.Add(Commits);
        }
        else
        {
            scene.Answers[Commits] = "[]";
        }

        var run = scene.Publish();

        run.Stopped("at least one commit");
        run.ChangedNothing();
    }

    [Fact]
    public void A_failed_publication_of_the_second_repository_says_what_is_visible_and_what_is_a_draft()
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));
        scene.Fail.Add($"release edit {Releases}");

        var run = scene.Publish();

        run.Stopped($"gh release edit failed for {Releases}");
        Assert.Contains($"the release can be visible there all the same, check it: gh release view {Tag} --repo {Releases}", run.Output, StringComparison.Ordinal);
        Assert.DoesNotContain($"PATCH repos/{Releases}/git/refs/heads/trunk", run.Keys);
        Assert.Contains($"the release {Tag} is visible in: {Code}", run.Output, StringComparison.Ordinal);
        Assert.Contains($"can be in: {Releases}", run.Output, StringComparison.Ordinal);
        Assert.Contains($"its commit commit-new is not on a branch of {Releases}", run.Output, StringComparison.Ordinal);
    }

    // ---- E05-REQ-05: the closed list. ----

    [Fact]
    public void Only_the_zip_the_sum_and_the_installer_are_uploaded()
    {
        using var scene = new Scene();
        scene.WriteRepoFile("artifacts/publish-1.2.3/MediaStation.exe", "exe");
        scene.WriteRepoFile("artifacts/notes.pdb", "symbols");
        scene.WriteRepoFile("artifacts/other.zip", "zip");
        scene.WriteRepoFile("artifacts/MediaStation-Setup.exe", "setup");

        var run = scene.Publish();

        run.Passed();
        foreach (var repo in new[] { Code, Releases })
        {
            var args = run.Call($"release create {repo}").Args;
            var files = args.Skip(3).TakeWhile(arg => arg != "--repo").Select(Path.GetFileName);
            Assert.Equal([Zip, Zip + ".sha256", "MediaStation-Setup.exe"], files);
        }
    }

    [Theory]
    [InlineData(Zip)]
    [InlineData(Zip + ".sha256")]
    public void A_missing_asset_publishes_nothing(string name)
    {
        using var scene = new Scene();
        File.Delete(Path.Combine(scene.Repo, "artifacts", name));

        var run = scene.Publish();

        run.Stopped($"no file {name} in");
        Assert.Empty(run.Calls);
    }

    [Theory]
    [InlineData(null, "no file docs/release-notes.md")]
    [InlineData("", "is empty")]
    [InlineData(" \n\n", "is empty")]
    [InlineData("See https://github.com/octo-org/media-app/pull/1", "names the code repository")]
    [InlineData("The code is in octo-org/media-app.", "names the code repository")]
    [InlineData("git clone https://github.com/Octo-Org/Media-App.git", "names the code repository")]
    public void A_bad_description_publishes_nothing(string? notes, string expected)
    {
        using var scene = new Scene();
        var path = Path.Combine(scene.Repo, "docs", "release-notes.md");
        if (notes is null)
        {
            File.Delete(path);
        }
        else
        {
            File.WriteAllText(path, notes);
        }

        var run = scene.Publish();

        run.Stopped(expected);
        Assert.Empty(run.Calls);
    }

    [Fact]
    public void A_description_that_names_only_the_releases_repository_is_published()
    {
        using var scene = new Scene();
        File.WriteAllText(Path.Combine(scene.Repo, "docs", "release-notes.md"), $"Downloads: https://github.com/{Releases}. Also {Code}.wiki.\n");

        scene.Publish().Passed();
    }

    // ---- E05-REQ-06: the user documentation. ----

    [Fact]
    public void A_stable_release_copies_the_user_documentation_that_git_holds_to_the_releases_repository()
    {
        using var scene = new Scene();
        var index = "# Start\n\nLine two.\n"u8.ToArray();
        byte[] picture = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0xFF];
        const string polish = "docs/user/za\u017c\u00f3\u0142\u0107.md";
        var polishText = "pl"u8.ToArray();
        scene.WriteUserDocs(("docs/user/index.md", index), ("docs/user/obrazy/ekran.png", picture), (polish, polishText), ("docs/user/same.md", index));

        // The releases repository has a changed page, a page with the same content, a page that is gone, and a folder (a `tree` entry).
        var same = ReleaseWorkflowTests.Git(scene.Repo, "rev-parse", "HEAD:docs/user/same.md").Trim();
        scene.Answers[$"GET repos/{Releases}/git/trees/tree-old?recursive=1"] = Tree(
            ("README.md", "blob", "readme"),
            ("docs", "tree", "d"),
            ("docs/user", "tree", "u"),
            ("docs/user/index.md", "blob", "old-index"),
            ("docs/user/obrazy", "tree", "o"),
            ("docs/user/obrazy/ekran.png", "blob", "old-picture"),
            ("docs/user/old.md", "blob", "old"),
            ("docs/user/same.md", "blob", same));

        // Neither a change that is not committed (staged or only on disk) nor a stray file leaves the repository.
        scene.WriteRepoFile("docs/user/index.md", "staged");
        scene.WriteRepoFile("docs/user/staged.md", "staged");
        ReleaseWorkflowTests.Git(scene.Repo, "add", "docs");
        scene.WriteRepoFile("docs/user/index.md", "changed on disk");
        scene.WriteRepoFile("docs/user/stray.md", "stray");

        var run = scene.Publish();

        run.Passed();
        var blobs = $"POST repos/{Releases}/git/blobs";
        Assert.Equal(
            [
                $"GET repos/{Code}",
                $"GET repos/{Releases}",
                List(Code),
                List(Releases),
                Commits,
                $"GET repos/{Releases}/git/trees/tree-old?recursive=1",
                $"release create {Code}",
                $"release create {Releases}",
                blobs,
                blobs,
                blobs,
                $"POST repos/{Releases}/git/trees",
                $"POST repos/{Releases}/git/commits",
                $"release edit {Code}",
                $"release edit {Releases}",
                $"PATCH repos/{Releases}/git/refs/heads/trunk",
            ],
            run.Keys);
        Assert.All(run.Calls.Where(call => call.Key == blobs), call => Assert.Equal("base64", call.Json.GetProperty("encoding").GetString()));

        var tree = run.Call($"POST repos/{Releases}/git/trees").Json;
        Assert.Equal("tree-old", tree.GetProperty("base_tree").GetString());
        var entries = tree.GetProperty("tree").EnumerateArray()
            .Select(e => $"{e.GetProperty("path").GetString()} {e.GetProperty("mode").GetString()} {e.GetProperty("type").GetString()} {e.GetProperty("sha").GetString() ?? "null"}");
        Assert.Equal(
            [
                $"docs/user/index.md 100644 blob b64:{Convert.ToBase64String(index)}",
                $"docs/user/obrazy/ekran.png 100644 blob b64:{Convert.ToBase64String(picture)}",
                $"{polish} 100644 blob b64:{Convert.ToBase64String(polishText)}",
                "docs/user/old.md 100644 blob null",
            ],
            entries);

        var commit = run.Call($"POST repos/{Releases}/git/commits").Json;
        Assert.Equal("tree-new", commit.GetProperty("tree").GetString());
        Assert.Equal(["head-sha"], commit.GetProperty("parents").EnumerateArray().Select(p => p.GetString()));
        var move = run.Call($"PATCH repos/{Releases}/git/refs/heads/trunk").Json;
        Assert.Equal("commit-new", move.GetProperty("sha").GetString());
        Assert.False(move.GetProperty("force").GetBoolean());
    }

    [Fact]
    public void Documentation_that_is_the_same_moves_no_branch()
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));
        scene.Answers[$"POST repos/{Releases}/git/trees"] = """{"sha":"tree-old"}""";

        var run = scene.Publish();

        run.Passed();
        Assert.DoesNotContain($"POST repos/{Releases}/git/commits", run.Keys);
        Assert.DoesNotContain($"PATCH repos/{Releases}/git/refs/heads/trunk", run.Keys);
        Assert.Equal($"release edit {Releases}", run.Keys[^1]);
    }

    [Fact]
    public void Documentation_with_the_same_files_uploads_nothing()
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));
        var same = ReleaseWorkflowTests.Git(scene.Repo, "rev-parse", "HEAD:docs/user/index.md").Trim();
        scene.Answers[$"GET repos/{Releases}/git/trees/tree-old?recursive=1"] = Tree(("docs/user/index.md", "blob", same));

        var run = scene.Publish();

        run.Passed();
        Assert.DoesNotContain(run.Keys, key => key.StartsWith("POST ", StringComparison.Ordinal) || key.StartsWith("PATCH ", StringComparison.Ordinal));
        Assert.Equal($"release edit {Releases}", run.Keys[^1]);
    }

    [Fact]
    public void A_truncated_file_list_of_the_releases_repository_publishes_nothing()
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));
        scene.Answers[$"GET repos/{Releases}/git/trees/tree-old?recursive=1"] = """{"truncated":true,"tree":[]}""";

        var run = scene.Publish();

        run.Stopped($"the file list of {Releases} is truncated");
        run.ChangedNothing();
    }

    [Fact]
    public void A_docs_user_folder_with_no_file_of_git_copies_nothing()
    {
        using var scene = new Scene();
        scene.WriteUserDocs();
        scene.WriteRepoFile("docs/user/stray.md", "stray");

        var run = scene.Publish();

        run.Passed();
        Assert.Equal($"release edit {Releases}", run.Keys[^1]);
        Assert.DoesNotContain(run.Keys, key => key.Contains("/git/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData($"POST repos/{Releases}/git/blobs")]
    [InlineData($"POST repos/{Releases}/git/trees")]
    [InlineData($"POST repos/{Releases}/git/commits")]
    public void A_failed_documentation_copy_shows_no_release(string failing)
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));
        scene.Fail.Add(failing);

        var run = scene.Publish();

        run.Stopped("publish-release.ps1: ");
        Assert.DoesNotContain(run.Keys, key => key.StartsWith("release edit", StringComparison.Ordinal));
        Assert.Contains($"can be in: {Code}, {Releases}", run.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failed_move_of_the_branch_keeps_the_releases_and_names_the_commit()
    {
        using var scene = new Scene();
        scene.WriteUserDocs(("docs/user/index.md", "text"u8.ToArray()));
        scene.Fail.Add($"PATCH repos/{Releases}/git/refs/heads/trunk");

        var run = scene.Publish();

        run.Stopped($"move the branch trunk of {Releases}");
        Assert.Contains($"release edit {Releases}", run.Keys);
        Assert.Contains($"the release {Tag} is visible in: {Code}, {Releases}", run.Output, StringComparison.Ordinal);
        Assert.Contains("the documentation is not published; its commit commit-new", run.Output, StringComparison.Ordinal);
    }

    private static string List(string repo) => $"GET repos/{repo}/releases?per_page=100";

    // A complete recursive file list, as the trees API gives it: also with an entry for each folder.
    private static string Tree(params (string Path, string Type, string Sha)[] entries) => JsonSerializer.Serialize(new
    {
        truncated = false,
        tree = entries.Select(e => new { path = e.Path, mode = e.Type == "tree" ? "040000" : "100644", type = e.Type, sha = e.Sha }),
    });

    private const string Commits = $"GET repos/{Releases}/commits?per_page=1";

    // ReleasesToken is the variable RELEASES_TOKEN that the call saw.
    private sealed record Call(string Key, string[] Args, string Token, string ReleasesToken, string? Body)
    {
        public JsonElement Json => JsonDocument.Parse(Body!).RootElement;
    }

    private sealed record Result(int ExitCode, string Output, Call[] Calls)
    {
        public string[] Keys => Calls.Select(c => c.Key).ToArray();

        public Call Call(string key) => Assert.Single(Calls, c => c.Key == key);

        public void Passed() => Assert.True(ExitCode == 0, $"the step must pass, it exited {ExitCode}: {Output}");

        public void Stopped(string expected)
        {
            Assert.True(ExitCode == 1, $"the step must stop with exit 1, it exited {ExitCode}: {Output}");
            Assert.Contains(expected, Output, StringComparison.Ordinal);
            Assert.DoesNotContain("stub: unexpected call", Output, StringComparison.Ordinal);
        }

        // Only reads: no release call and no api call with a method that writes.
        public void ChangedNothing() => Assert.All(Keys, key => Assert.StartsWith("GET ", key, StringComparison.Ordinal));
    }

    // A temporary checkout with the real publish script, the real Settings.cs and the real description, and the stub gh.
    private sealed class Scene : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mediastation-release-" + Guid.NewGuid().ToString("N"));

        // A defaultRepo of null keeps the line of the real Settings.cs.
        public Scene(string? defaultRepo = Code)
        {
            var source = ReleaseWorkflowTests.FindRepoRoot();
            Repo = Path.Combine(_root, "repo");
            Directory.CreateDirectory(Path.Combine(_root, "bin"));
            Directory.CreateDirectory(Temp);
            foreach (var file in new[] { "tools/publish-release.ps1", "src/MediaStation.Core/Config/Settings.cs", "docs/release-notes.md" })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Repo, file))!);
                File.Copy(Path.Combine(source, file), Path.Combine(Repo, file));
            }

            if (defaultRepo is not null)
            {
                ReplaceDefaultLine($"    public string Repo {{ get; init; }} = \"{defaultRepo}\";");
            }

            WriteAssets("1.2.3");
            File.WriteAllText(Path.Combine(_root, "bin", "gh.ps1"), Stub);
        }

        public string Repo { get; }

        // The temporary folder of the run: the script writes the request bodies there.
        private string Temp => Path.Combine(_root, "temp");

        public Dictionary<string, string> Answers { get; } = new(StringComparer.Ordinal);

        public List<string> Fail { get; } = [];

        public void ReplaceDefaultLine(string lines)
        {
            var path = Path.Combine(Repo, "src", "MediaStation.Core", "Config", "Settings.cs");
            var text = File.ReadAllText(path);
            var pattern = new Regex(@"^[ \t]*public string Repo \{ get; init; \} = ""[^""]*"";", RegexOptions.Multiline);
            Assert.Single(pattern.Matches(text));
            File.WriteAllText(path, pattern.Replace(text, _ => lines));
        }

        public void WriteRepoFile(string name, string content) => WriteRepoFile(name, Encoding.UTF8.GetBytes(content));

        public void WriteRepoFile(string name, byte[] content)
        {
            var path = Path.Combine(Repo, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, content);
        }

        public void WriteAssets(string version)
        {
            WriteRepoFile($"artifacts/MediaStation-{version}-win-x64.zip", "zip");
            WriteRepoFile($"artifacts/MediaStation-{version}-win-x64.zip.sha256", "sum");
        }

        // The files of docs/user/ in a commit of a new repository, byte for byte (no line end conversion).
        public void WriteUserDocs(params (string Name, byte[] Content)[] files)
        {
            foreach (var (name, content) in files)
            {
                WriteRepoFile(name, content);
            }

            Directory.CreateDirectory(Path.Combine(Repo, "docs", "user"));
            ReleaseWorkflowTests.Git(Repo, "init", "-q");
            ReleaseWorkflowTests.Git(Repo, "config", "core.autocrlf", "false");
            ReleaseWorkflowTests.Git(Repo, "add", "tools", "src", "docs");
            ReleaseWorkflowTests.Git(Repo, "commit", "-q", "-m", "the release");
        }

        // The arguments of `gh release create` for one repository, with the two assets of version 1.2.3.
        public string[] CreateArguments(string repo, params string[] last)
        {
            var assets = Path.Combine(Repo, "artifacts");
            return
            [
                "release", "create", Tag, Path.Combine(assets, Zip), Path.Combine(assets, Zip + ".sha256"),
                "--repo", repo, "--draft", "--title", "MediaStation 1.2.3", "--notes-file", Path.Combine(Repo, "docs", "release-notes.md"),
                .. last,
            ];
        }

        public Result Publish(string version = "1.2.3", string? releasesRepo = Releases, string? releasesToken = ReleasesToken, string code = Code)
        {
            var answers = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [$"GET repos/{code}"] = """{"id":1,"private":false}""",
                [List(code)] = "[[]]",
                [List(Releases)] = "[[]]",
                [Commits] = """[{"sha":"head-sha","commit":{"tree":{"sha":"tree-old"}}}]""",
                [$"GET repos/{Releases}"] = """{"id":2,"private":false,"default_branch":"trunk"}""",
                [$"GET repos/{Releases}/git/trees/tree-old?recursive=1"] =
                    """{"truncated":false,"tree":[{"path":"README.md","mode":"100644","type":"blob","sha":"readme"},{"path":"docs","mode":"040000","type":"tree","sha":"d"},{"path":"docs/user","mode":"040000","type":"tree","sha":"u"},{"path":"docs/user/old.md","mode":"100644","type":"blob","sha":"old"}]}""",
                [$"POST repos/{Releases}/git/trees"] = """{"sha":"tree-new"}""",
                [$"POST repos/{Releases}/git/commits"] = """{"sha":"commit-new"}""",
                [$"PATCH repos/{Releases}/git/refs/heads/trunk"] = "{}",
                [$"release create {code}"] = "https://stub.invalid/draft",
                [$"release create {Releases}"] = "https://stub.invalid/draft",
                [$"release edit {code}"] = "https://stub.invalid/release",
                [$"release edit {Releases}"] = "https://stub.invalid/release",
            };
            foreach (var (key, answer) in Answers)
            {
                answers[key] = answer;
            }

            var bin = Path.Combine(_root, "bin");
            var calls = Path.Combine(bin, "calls.jsonl");
            File.Delete(calls);
            File.WriteAllText(Path.Combine(bin, "scenario.json"), JsonSerializer.Serialize(new { answers, fail = Fail }));

            var publishes = ReleaseWorkflowTests.StepsOf(ReleaseWorkflowTests.WorkflowText())
                .Where(step => ReleaseWorkflowTests.RunOf(step).Contains("publish-release.ps1", StringComparison.Ordinal))
                .ToArray();
            Assert.Single(publishes);
            var script = ReleaseWorkflowTests.WriteStepScript(_root, ReleaseWorkflowTests.RunOf(publishes[0]));

            var (exitCode, standardOutput, standardError) = ReleaseWorkflowTests.RunProcess(
                "pwsh",
                ReleaseWorkflowTests.RunnerArguments(script),
                Repo,
                new Dictionary<string, string?>
                {
                    ["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                    ["VERSION"] = version,
                    ["GITHUB_REPOSITORY"] = code,
                    ["RELEASES_REPO"] = releasesRepo,
                    ["RELEASES_TOKEN"] = releasesToken,
                    ["GH_TOKEN"] = CodeToken,
                    ["TEMP"] = Temp,
                    ["TMP"] = Temp,

                    // If the real gh ran in place of the stub, it must not reach a real repository with a real token.
                    ["GH_HOST"] = "stub.invalid",
                    ["GH_REPO"] = "stub.invalid/none/none",
                    ["GITHUB_TOKEN"] = "not-a-token",
                    ["GH_ENTERPRISE_TOKEN"] = "not-a-token",
                    ["GIT_CEILING_DIRECTORIES"] = _root,
                });
            var output = standardOutput + standardError;

            var recorded = File.Exists(calls)
                ? File.ReadAllLines(calls).Select(line => JsonSerializer.Deserialize<Call>(line, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!).ToArray()
                : [];
            CheckTokens(recorded, output);
            CheckFiles(calls);
            return new Result(exitCode, output, recorded);
        }

        // The run leaves no request body behind, and no file of the checkout or the temporary folder holds a token. Only the record of the stub does.
        private void CheckFiles(string calls)
        {
            Assert.Empty(Directory.EnumerateFiles(Temp, "*.tmp", SearchOption.AllDirectories));
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Where(file => file != calls))
            {
                var text = Encoding.Latin1.GetString(File.ReadAllBytes(file));
                Assert.False(text.Contains(CodeToken, StringComparison.Ordinal) || text.Contains(ReleasesToken, StringComparison.Ordinal), $"the file {file} holds a token");
            }
        }

        private static void CheckTokens(Call[] calls, string output)
        {
            Assert.DoesNotContain(CodeToken, output, StringComparison.Ordinal);
            Assert.DoesNotContain(ReleasesToken, output, StringComparison.Ordinal);
            foreach (var call in calls)
            {
                // "<kind> <name> <repo>" for a release call, "<method> repos/<owner>/<name>..." for an api call.
                var repo = call.Args[0] == "release"
                    ? call.Key.Split(' ')[2]
                    : string.Join('/', call.Key.Split(' ')[1].Split('/', '?').Skip(1).Take(2));
                Assert.True(call.Token == (repo == Releases ? ReleasesToken : CodeToken), $"the call '{call.Key}' got the wrong token");
                Assert.True(call.ReleasesToken.Length == 0, $"the call '{call.Key}' saw the variable RELEASES_TOKEN");
                var sent = string.Join(' ', call.Args) + call.Body;
                Assert.DoesNotContain(CodeToken, sent, StringComparison.Ordinal);
                Assert.DoesNotContain(ReleasesToken, sent, StringComparison.Ordinal);
            }
        }

        public void Dispose() => ReleaseWorkflowTests.DeleteDirectory(_root);
    }
}
