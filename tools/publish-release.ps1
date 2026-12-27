#Requires -Version 7.0
<#
.SYNOPSIS
    Publishes the release v<Version> of MediaStation to the code repository and, when it is set, to the public releases
    repository (AD-33). The release workflow (`.github/workflows/release.yml`) calls it.

.DESCRIPTION
    Environment:
      GH_TOKEN        the token of the code repository (in the workflow `github.token`); without it `gh` uses its own login.
      RELEASES_REPO   the releases repository, `owner/name` (a variable of the code repository).
      RELEASES_TOKEN  a token with "Contents: Read and write" on the releases repository only (a secret).
    Without both RELEASES_REPO and RELEASES_TOKEN the release goes to the code repository only. With only one of them the
    script stops. With both, the release goes to the releases repository and, while the code repository is public, also to
    the code repository. Only the `gh` calls for the releases repository get RELEASES_TOKEN (as GH_TOKEN). The script does
    not print a token, does not write it to a file and does not pass it in an argument.

    The closed list of what leaves the repository:
      - <AssetsDir>\MediaStation-<Version>-win-x64.zip and the same name with `.sha256` (both required);
      - <AssetsDir>\MediaStation-Setup.exe, when it is there;
      - the description from docs\release-notes.md, which must not name the code repository;
      - for a stable version with a releases repository, the files of docs/user/ in the checked-out commit (HEAD).
        The releases repository gets an exact copy of docs/user/: a file that is gone from the code repository is removed.

    Order: all the checks come before the first change on GitHub. The releases repository must be public. The default
    `update.repo` of the code must be one of the target repositories. No target may hold a release or a draft of the tag
    yet. Then a draft with all the files in each repository, the documentation commit (not on a branch yet), the releases
    made visible (a stable version as the latest one, a version with a suffix as a prerelease), and last the branch of the
    releases repository moved to the documentation commit. The script changes no setting of a repository and deletes
    nothing. After a failure, its message says which repository holds what; docs/release.md describes the cleanup.

    Exit code 0 = published, 1 = stopped. PowerShell 7.

.PARAMETER Version
    `<major>.<minor>.<patch>` with an optional `-<prerelease>`. The tag is v<Version> and must be on the remote.

.PARAMETER CodeRepo
    The code repository, `owner/name`.

.PARAMETER AssetsDir
    The folder of the package (the -OutDir of tools/package.ps1).

.EXAMPLE
    ./tools/publish-release.ps1 -Version 1.2.3 -CodeRepo owner/name -AssetsDir artifacts
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$CodeRepo,
    [Parameter(Mandatory = $true)][string]$AssetsDir
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$repoRoot = Split-Path -Parent $PSScriptRoot
$tag = "v$Version"
$prerelease = $Version.Contains('-')
$repoPattern = '^[A-Za-z0-9-]+/(?!\.{1,2}\z)[A-Za-z0-9._-]+\z'

# What is on GitHub at this moment; a failure reports it.
$drafts = [System.Collections.Generic.List[string]]::new()
$visible = [System.Collections.Generic.List[string]]::new()
$docCommit = ''

function Stop-Publish {
    param([string]$Reason)
    [Console]::Error.WriteLine("publish-release.ps1: $Reason")
    if ($visible.Count -gt 0) { [Console]::Error.WriteLine("publish-release.ps1: the release $tag is visible in: $($visible -join ', ')") }
    if ($drafts.Count -gt 0) { [Console]::Error.WriteLine("publish-release.ps1: a draft of $tag (maybe without all its files) can be in: $($drafts -join ', ')") }
    if ($docCommit) { [Console]::Error.WriteLine("publish-release.ps1: the documentation is not published; its commit $docCommit is not on a branch of $releasesRepo") }
    if ($visible.Count + $drafts.Count -gt 0) { [Console]::Error.WriteLine("publish-release.ps1: before the next run, see 'Clean up after an interrupted publication' in docs/release.md") }
    exit 1
}

# One `gh` call with the token of its repository. Only the releases repository gets RELEASES_TOKEN.
function Invoke-Gh {
    param([string]$Repo, [string[]]$Arguments)
    $env:GH_TOKEN = if ($releasesRepo -and $Repo -eq $releasesRepo) { $releasesToken } else { $codeToken }
    try {
        $output = & gh @Arguments
        $code = $LASTEXITCODE
    }
    finally { $env:GH_TOKEN = $codeToken }
    return [pscustomobject]@{ ExitCode = $code; Text = (@($output) -join "`n") }
}

function Invoke-GhJson {
    # `gh api` with a JSON answer. $What names the step in the message of a failure.
    param([string]$Repo, [string[]]$Arguments, [string]$What)
    $result = Invoke-Gh -Repo $Repo -Arguments (@('api') + $Arguments)
    if ($result.ExitCode -ne 0) { Stop-Publish "gh failed (exit $($result.ExitCode)): $What" }
    try { $json = ConvertFrom-Json -InputObject $result.Text -Depth 100 -NoEnumerate }
    catch { Stop-Publish "gh gave no JSON answer: $What" }
    return , $json
}

function Send-GhJson {
    # `gh api --method` with a JSON body from a temporary file. The file holds no token.
    param([string]$Repo, [string]$Method, [string]$Path, [hashtable]$Body, [string]$What)
    $file = [System.IO.Path]::GetTempFileName()
    try {
        [System.IO.File]::WriteAllText($file, (ConvertTo-Json -InputObject $Body -Depth 10 -Compress), [System.Text.UTF8Encoding]::new($false))
        return , (Invoke-GhJson -Repo $Repo -Arguments @('--method', $Method, $Path, '--input', $file) -What $What)
    }
    finally { Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue }
}

function Read-GitBlob {
    # The committed bytes of a file. PowerShell would decode the output of git as text, so the stream is read directly.
    param([string]$Oid)
    $info = [System.Diagnostics.ProcessStartInfo]::new('git')
    foreach ($argument in @('-C', $repoRoot, 'cat-file', 'blob', $Oid)) { $info.ArgumentList.Add($argument) }
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $process = [System.Diagnostics.Process]::Start($info)
    try {
        $bytes = [System.IO.MemoryStream]::new()
        $process.StandardOutput.BaseStream.CopyTo($bytes)
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { Stop-Publish "git cat-file of $Oid failed (exit $($process.ExitCode))" }
        return , $bytes.ToArray()
    }
    finally { $process.Dispose() }
}

function Get-UserDocs {
    # The files of docs/user/ in the checked-out commit: a stray file, or a change that is not committed, does not leave the repository.
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot 'docs/user') -PathType Container)) { return @() }
    $listing = & git -C $repoRoot ls-tree -r -z HEAD -- docs/user
    if ($LASTEXITCODE -ne 0) { Stop-Publish "git ls-tree of docs/user failed (exit $LASTEXITCODE)" }
    $files = [System.Collections.Generic.List[object]]::new()
    foreach ($entry in (@($listing) -join "`n").Split([char]0, [System.StringSplitOptions]::RemoveEmptyEntries)) {
        if ($entry -cnotmatch '(?s)^(?<mode>\d{6}) [a-z]+ (?<oid>[0-9a-f]+)\t(?<path>.+)$') { Stop-Publish "git ls-tree of docs/user gave an entry that it cannot read: $entry" }
        $mode = $Matches.mode
        $oid = $Matches.oid
        $path = $Matches.path
        if ($mode -notin @('100644', '100755')) { Stop-Publish "$path is not a regular file (mode $mode)" }
        $files.Add([pscustomobject]@{ Path = $path; Mode = $mode; Oid = $oid; Bytes = (Read-GitBlob -Oid $oid) })
    }
    return $files.ToArray()
}

function New-DocumentationCommit {
    # A commit on the releases repository with the copy of docs/user/, on no branch yet. $null when nothing differs.
    # $OldEntries is the recursive file list of the tree $TreeSha.
    param([object[]]$Files, [string]$HeadSha, [string]$TreeSha, [object[]]$OldEntries)
    $published = [System.Collections.Generic.Dictionary[string, string]]::new([System.StringComparer]::Ordinal)
    foreach ($old in $OldEntries) { $published[$old.path] = "$($old.mode) $($old.sha)" }

    $entries = [System.Collections.Generic.List[object]]::new()
    foreach ($file in $Files) {
        # The id of a blob is made from its content, so a page that did not change needs no upload (GitHub limits the uploads per minute).
        if ($published[$file.Path] -ceq "$($file.Mode) $($file.Oid)") { continue }
        $blob = Send-GhJson -Repo $releasesRepo -Method 'POST' -Path "repos/$releasesRepo/git/blobs" -What "upload $($file.Path)" -Body @{
            content = [System.Convert]::ToBase64String($file.Bytes); encoding = 'base64'
        }
        $entries.Add(@{ path = $file.Path; mode = $file.Mode; type = 'blob'; sha = $blob.sha })
    }
    $kept = [System.Collections.Generic.HashSet[string]]::new([string[]]@($Files | ForEach-Object Path), [System.StringComparer]::Ordinal)
    foreach ($old in $OldEntries) {
        if ($old.type -cne 'tree' -and $old.path.StartsWith('docs/user/', [System.StringComparison]::Ordinal) -and -not $kept.Contains($old.path)) {
            $entries.Add(@{ path = $old.path; mode = $old.mode; type = $old.type; sha = $null })
        }
    }

    if ($entries.Count -eq 0) { return $null }
    $newTree = Send-GhJson -Repo $releasesRepo -Method 'POST' -Path "repos/$releasesRepo/git/trees" -What "make the documentation tree in $releasesRepo" -Body @{
        base_tree = $TreeSha; tree = $entries.ToArray()
    }
    if ($newTree.sha -ceq $TreeSha) { return $null }
    $commit = Send-GhJson -Repo $releasesRepo -Method 'POST' -Path "repos/$releasesRepo/git/commits" -What "make the documentation commit in $releasesRepo" -Body @{
        message = "docs: user documentation of MediaStation $Version"; tree = $newTree.sha; parents = @($HeadSha)
    }
    return $commit.sha
}

# The tokens stay in variables. RELEASES_TOKEN leaves the environment, so no child process inherits it; both come back at the end.
$codeToken = $env:GH_TOKEN
$releasesToken = $env:RELEASES_TOKEN
$releasesRepo = $env:RELEASES_REPO
$encoding = [Console]::OutputEncoding
try {
    Remove-Item -LiteralPath Env:RELEASES_TOKEN -ErrorAction SilentlyContinue
    [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

    # --- 1. Local checks ---
    if ($Version -cnotmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?\z') { Stop-Publish "version '$Version' is not <major>.<minor>.<patch>[-<prerelease>]" }
    if ($CodeRepo -cnotmatch $repoPattern) { Stop-Publish "-CodeRepo '$CodeRepo' is not owner/name" }

    $hasRepo = -not [string]::IsNullOrWhiteSpace($releasesRepo)
    $hasToken = -not [string]::IsNullOrWhiteSpace($releasesToken)
    if ($hasRepo -and -not $hasToken) { Stop-Publish 'RELEASES_REPO is set, but the secret RELEASES_TOKEN is missing' }
    if ($hasToken -and -not $hasRepo) { Stop-Publish 'RELEASES_TOKEN is set, but the variable RELEASES_REPO is missing' }
    if (-not $hasRepo) { $releasesRepo = '' }
    elseif ($releasesRepo -cnotmatch $repoPattern) { Stop-Publish "the variable RELEASES_REPO is not owner/name: '$releasesRepo'" }
    elseif ($releasesRepo -eq $CodeRepo) { Stop-Publish "the variable RELEASES_REPO names the code repository $CodeRepo" }

    $assetsRoot = [System.IO.Path]::GetFullPath($AssetsDir, (Get-Location).ProviderPath)
    $zipName = "MediaStation-$Version-win-x64.zip"
    $assets = [System.Collections.Generic.List[string]]::new()
    foreach ($name in @($zipName, "$zipName.sha256")) {
        $path = Join-Path $assetsRoot $name
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { Stop-Publish "no file $name in $assetsRoot" }
        $assets.Add($path)
    }
    $setup = Join-Path $assetsRoot 'MediaStation-Setup.exe'
    if (Test-Path -LiteralPath $setup -PathType Leaf) { $assets.Add($setup) }

    $notes = Join-Path $repoRoot 'docs/release-notes.md'
    if (-not (Test-Path -LiteralPath $notes -PathType Leaf)) { Stop-Publish 'no file docs/release-notes.md (the description of the release)' }
    $text = [System.IO.File]::ReadAllText($notes)
    if ([string]::IsNullOrWhiteSpace($text)) { Stop-Publish 'docs/release-notes.md is empty' }
    # The full name of the code repository as a name of its own, in any case: also before `.git` or the end of a sentence, not inside `<name>-releases`.
    if ($text -match "(?<![A-Za-z0-9_-])$([regex]::Escape($CodeRepo))(?![A-Za-z0-9_-]|\.(?!git\b)[A-Za-z0-9_-])") {
        Stop-Publish "docs/release-notes.md names the code repository $CodeRepo; the description must not link to the code"
    }

    # The app asks this repository for updates (E05-REQ-03): a release that it does not get is not published.
    $settings = Join-Path $repoRoot 'src/MediaStation.Core/Config/Settings.cs'
    $defaults = @([regex]::Matches([System.IO.File]::ReadAllText($settings), '(?m)^[ \t]*public string Repo \{ get; init; \} = "(?<address>[^"\r\n]*)";[ \t]*\r?$'))
    if ($defaults.Count -ne 1) { Stop-Publish "Settings.cs must hold exactly one line with the default update.repo (public string Repo ... = `"owner/name`";), found $($defaults.Count)" }
    $defaultRepo = $defaults[0].Groups['address'].Value

    $documents = @()
    if (-not $prerelease -and $releasesRepo) { $documents = @(Get-UserDocs) }

    # --- 2. Target repositories ---
    $targets = @($CodeRepo)
    if ($releasesRepo) {
        $code = Invoke-GhJson -Repo $CodeRepo -Arguments @("repos/$CodeRepo") -What "read the visibility of $CodeRepo"
        if ($code.private -isnot [bool]) { Stop-Publish "the answer for $CodeRepo does not say whether it is private" }
        $targets = @(if ($code.private) { $releasesRepo } else { $CodeRepo; $releasesRepo })
        # The app sends no token, so it sees no release of a repository that is not public.
        $releases = Invoke-GhJson -Repo $releasesRepo -Arguments @("repos/$releasesRepo") -What "read the visibility of $releasesRepo"
        if ($releases.private -isnot [bool] -or $releases.private) { Stop-Publish "$releasesRepo is not a public repository; the app could not see a release there" }
        # GitHub redirects the old name of a renamed repository, so two names can be one repository.
        if ($releases.id -eq $code.id) { Stop-Publish "the variable RELEASES_REPO ($releasesRepo) leads to the code repository $CodeRepo" }
    }
    if ($targets -notcontains $defaultRepo) {
        Stop-Publish "the default update.repo '$defaultRepo' is not among the target repositories: $($targets -join ', ')"
    }

    # --- 3. What the targets hold ---
    foreach ($repo in $targets) {
        $pages = Invoke-GhJson -Repo $repo -Arguments @('--paginate', '--slurp', "repos/$repo/releases?per_page=100") -What "list the releases of $repo"
        foreach ($page in $pages) {
            foreach ($release in $page) {
                if ($release.tag_name -ceq $tag) { Stop-Publish "$repo already has a release or a draft of $tag; nothing is overwritten. After an interrupted publication, see 'Clean up after an interrupted publication' in docs/release.md" }
            }
        }
    }
    $head = $null
    if ($releasesRepo) {
        # The tag of the releases repository is made on its default branch, so it needs a commit.
        $commits = Invoke-GhJson -Repo $releasesRepo -Arguments @("repos/$releasesRepo/commits?per_page=1") -What "read the last commit of $releasesRepo (it needs at least one commit)"
        if (@($commits).Count -lt 1) { Stop-Publish "$releasesRepo needs at least one commit" }
        $head = $commits[0]
    }
    $branch = ''
    if ($documents.Count -gt 0) {
        $branch = $releases.default_branch
        if ([string]::IsNullOrWhiteSpace($branch)) { Stop-Publish "the answer for $releasesRepo names no default branch" }
        $tree = Invoke-GhJson -Repo $releasesRepo -Arguments @("repos/$releasesRepo/git/trees/$($head.commit.tree.sha)?recursive=1") -What "read the files of $releasesRepo"
        if ($tree.truncated) { Stop-Publish "the file list of $releasesRepo is truncated, so old files under docs/user/ cannot be found" }
    }

    # --- 4. Drafts with all the files, in every target ---
    foreach ($repo in $targets) {
        $create = @('release', 'create', $tag) + $assets.ToArray() + @('--repo', $repo, '--draft', '--title', "MediaStation $Version", '--notes-file', $notes)
        if ($prerelease) { $create += '--prerelease' }
        # The tag of the code repository is the one that was pushed; the releases repository has no tag yet.
        if ($repo -eq $CodeRepo) { $create += '--verify-tag' }
        $drafts.Add($repo)
        $result = Invoke-Gh -Repo $repo -Arguments $create
        if ($result.ExitCode -ne 0) { Stop-Publish "gh release create failed for $repo (exit $($result.ExitCode))" }
        Write-Host "publish-release: draft of $tag in $repo"
    }

    # --- 5. The documentation commit, on no branch yet ---
    if ($documents.Count -gt 0) {
        $docCommit = [string](New-DocumentationCommit -Files $documents -HeadSha $head.sha -TreeSha $head.commit.tree.sha -OldEntries @($tree.tree))
        if ($docCommit) { Write-Host "publish-release: documentation commit $docCommit in $releasesRepo, on no branch yet" }
    }

    # --- 6. Visible. `latest` is set only here, because the API takes it for no draft. ---
    foreach ($repo in $targets) {
        $edit = @('release', 'edit', $tag, '--repo', $repo, '--draft=false', $(if ($prerelease) { '--prerelease' } else { '--latest' }))
        $result = Invoke-Gh -Repo $repo -Arguments $edit
        if ($result.ExitCode -ne 0) { Stop-Publish "gh release edit failed for $repo (exit $($result.ExitCode)); the release can be visible there all the same, check it: gh release view $tag --repo $repo" }
        [void]$drafts.Remove($repo)
        $visible.Add($repo)
        Write-Host "publish-release: $tag is visible in $repo"
    }

    # --- 7. The documentation on the default branch ---
    if ($docCommit) {
        $null = Send-GhJson -Repo $releasesRepo -Method 'PATCH' -Path "repos/$releasesRepo/git/refs/heads/$branch" -What "move the branch $branch of $releasesRepo" -Body @{
            sha = $docCommit; force = $false
        }
        Write-Host "publish-release: the user documentation is on $branch of $releasesRepo (commit $docCommit)"
        $docCommit = ''
    }
}
catch {
    Stop-Publish $_.Exception.Message
}
finally {
    $env:GH_TOKEN = $codeToken
    $env:RELEASES_TOKEN = $releasesToken
    [Console]::OutputEncoding = $encoding
}
