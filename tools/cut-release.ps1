<#
.SYNOPSIS
    Cuts the release line `release/x.y` from a commit of `master` and reverts the product merges that the release manifest
    does not let in.

.DESCRIPTION
    Step 3 of the release day (`_bmad-output/research-release-strategy/research-release-strategy.md`, 6.1; rules P4, P5, P6,
    P8 in 6.2). It reads `tools/release-manifest.ps1 -Json` for -At, then, in a temporary worktree under %TEMP%:
    1. starts at -At (detached);
    2. reverts each product merge whose manifest row `waits` (no verdict `accepted`, or a conflict with a merge that waits),
       newest first, with `git revert -m 1 --no-commit`. The process files (`_bmad*/`, `.agents/`, `AGENTS.md`, `docs/`) are
       restored from the line before the commit, also when the revert conflicts only in them, so they stay as on `master`.
       One commit per merge, with the trailers `Release-Line: release/x.y`, `Release-At: <sha of -At>` and `Reverts: <sha>`.
       Infrastructure merges are never reverted (rule P3), also when the manifest says they wait: a revert conflict or a red
       gate then shows the coupling;
    3. runs the gate command in the temporary worktree and stops when it is red;
    4. creates the branch `release/x.y` on the result (not with -DryRun). The branch is only a ref: no checkout.
    The temporary worktree is then removed. On any stop, `master`, the main working tree and the refs stay as they were.

    The cut stops (exit 1, nothing changed) when:
    - -At is not on -Master (first-parent or not: `git merge-base --is-ancestor`);
    - the manifest has a `needs-decision` row (the user decides: the merge waits, or the user accepts both), or a product
      commit made straight on the line (no ticket merge) that does not enter;
    - a revert conflicts in a file that is not a process file;
    - the gate is red;
    - P5: -Master names a `release/*` branch, or -Master holds a commit from a release line: a commit with a `Release-Line:`
      trailer or a merge of a `release/*` branch. `release/*` never merges into `master`; a fix starts on `master` and is
      cherry-picked (`git cherry-pick -m 1`) onto the line. This script has no option that merges a line into `master`;
    - P6: another release line is open. A release line is a branch `release/<a>.<b>`, local or on -Remote (the
      remote-tracking ref, as of the last fetch). It is open when no stable tag `v<a>.<b>.<n>` (no prerelease part such as
      `-rc.1`) is on a commit reachable from its tip. A line with a stable tag is closed: it takes patches, but it does not
      block a new line;
    - a stable tag `v<x>.<y>.<n>` exists already (that version was released, from `master` or from a line);
    - `release/x.y` exists on -Remote but not locally, or it exists locally and was not cut from -At by this script.
    When `release/x.y` exists locally and holds only this script's commits on -At (or is -At itself), a run again is a no-op:
    `CUT OK ... (exists)`, exit 0.

    P8: the line and its tags must be on -Remote (`gh release create --verify-tag` needs the tag there). The script checks with
    `git ls-remote` and reports `REMOTE` lines. It never pushes: push the branch and the tags by hand.

    Output: `PLAN`, `REVERT`, `GATE`, `REMOTE` and `NOTE` lines, the P5 line, and a last line `CUT OK release/x.y <sha>`,
    `CUT DRY-RUN OK release/x.y <sha> (not created)`, `CUT REFUSED: <reason>` or `CUT ERROR: <reason>`. With -CheckRemote the
    last line is `REMOTE OK release/x.y`, `REMOTE MISSING: <what>` or `REMOTE ERROR: <reason>`.
    Exit codes: 0 = the line is cut (or exists, or the dry run passed; -CheckRemote: all on the remote); 1 = refused, nothing
    changed (-CheckRemote: something is missing or differs); 2 = usage error (bad argument, no repo, git or the manifest failed).
    Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Version
    The line `x.y` (two numbers): the branch is `release/x.y`, the tags `vx.y.<n>`.

.PARAMETER At
    The commit of -Master to cut from: a SHA or a ref. Required, except with -CheckRemote.

.PARAMETER Master
    The trunk. Default `master`. A `release/*` name is refused (P5).

.PARAMETER From
    Passed to the manifest: the start of its range. Default: the last `v*` tag reachable from -At.

.PARAMETER GateCommand
    The gate, a PowerShell command run in the temporary worktree after the reverts; exit 0 is green. Default:
    `pwsh -NoProfile -File tools/run-gates.ps1 -Ref release-<x.y>` (the gate of `workflow.merge_checks`, about 16 min on ALDER).

.PARAMETER SkipGate
    Runs no gate. The output says so; run the gate before the push.

.PARAMETER DryRun
    Does everything (manifest, reverts and gate in the temporary worktree) but create the branch.

.PARAMETER CheckRemote
    Only the P8 report for `release/x.y` and its tags `vx.y.*` on -Remote. Changes nothing.

.PARAMETER Remote
    The remote of P6 and P8. Default `origin`.

.PARAMETER Repo
    A folder of the repository. Default: the current folder.

.PARAMETER NoTicketLookup
    Passed to the manifest: no `tickets.py` lookup (ticket and MED-n from the merge trailers and the subject only).

.PARAMETER SelfTest
    Runs the cases against a scratch repository with a fake origin under %TEMP% and exits 0 only when each case passes.
    Touches no project repository, runs no gate (stand-in commands) and runs the real `tools/release-manifest.ps1`.

.EXAMPLE
    pwsh -NoProfile -File tools/cut-release.ps1 -Version 0.4 -At 61d8fc1 -DryRun

.EXAMPLE
    pwsh -NoProfile -File tools/cut-release.ps1 -Version 0.4 -At 61d8fc1

.EXAMPLE
    pwsh -NoProfile -File tools/cut-release.ps1 -Version 0.4 -CheckRemote

.EXAMPLE
    pwsh -NoProfile -File tools/cut-release.ps1 -SelfTest
#>
param(
    [string]$Version,
    [string]$At,
    [string]$Master = 'master',
    [string]$From,
    [string]$GateCommand,
    [switch]$SkipGate,
    [switch]$DryRun,
    [switch]$CheckRemote,
    [string]$Remote = 'origin',
    [string]$Repo = '.',
    [switch]$NoTicketLookup,
    [switch]$SelfTest
)

# Windows PowerShell 5.1 turns a native stderr line into a terminating error under 'Stop'.
$ErrorActionPreference = 'Continue'

$script:Lines = New-Object System.Collections.Generic.List[string]
$script:ManifestScript = Join-Path $PSScriptRoot 'release-manifest.ps1'
$script:P5Line = 'P5: release/* never merges into master; a fix starts on master and is cherry-picked (git cherry-pick -m 1) onto the line. This script never merges a line into master and never pushes.'

function Out-Line {
    # Prints a line and keeps it for the self-test.
    param([string]$Text)
    $script:Lines.Add($Text)
    Write-Host $Text
}

function Invoke-Git {
    # Runs git in a folder; returns @{ Code; Out (string[]) }. stderr is folded into Out as text.
    param([string]$Dir, [string[]]$GitArgs)
    $lines = & git -C $Dir @GitArgs 2>&1 | ForEach-Object { "$_" }
    return @{ Code = $LASTEXITCODE; Out = @($lines) }
}

function Get-HostExe {
    # The executable of the running PowerShell (powershell.exe or pwsh.exe), for the child runs.
    return (Get-Process -Id $PID).Path
}

function Get-HostArgs {
    # The leading arguments of a child PowerShell run.
    $a = @('-NoProfile', '-NonInteractive')
    if ($PSVersionTable.PSEdition -ne 'Core') { $a += @('-ExecutionPolicy', 'Bypass') }
    return $a
}

function Test-ProcessPath {
    # Files that the release keeps as on master: the revert does not change them.
    param([string]$Path)
    return ($Path.Replace('\', '/') -match '^(_bmad[^/]*|\.agents|docs)/|^AGENTS\.md$')
}

function Get-OpenLines {
    # Rule P6. The open release lines other than -Version: @{ Name; Ref; Tip }. A line is open when no stable tag
    # v<a>.<b>.<n> is on a commit reachable from its tip.
    param([string]$Dir, [string]$RemoteName, [string]$Except)
    $refs = Invoke-Git $Dir @('for-each-ref', '--format=%(refname) %(objectname)', 'refs/heads/release/', "refs/remotes/$RemoteName/release/")
    if ($refs.Code -ne 0) { throw "git for-each-ref failed: $($refs.Out -join ' ')" }
    $open = @()
    foreach ($line in $refs.Out) {
        if (-not $line) { continue }
        $parts = $line -split ' '
        $ref = $parts[0]
        if ($ref -notmatch '/release/(\d+)\.(\d+)$') { continue }
        $name = "release/$($Matches[1]).$($Matches[2])"
        if ($name -eq "release/$Except") { continue }
        $pattern = '^v' + $Matches[1] + '\.' + $Matches[2] + '\.\d+$'
        $tags = Invoke-Git $Dir @('tag', '--list', '--merged', $parts[1], "v$($Matches[1]).$($Matches[2]).*")
        $stable = @($tags.Out | Where-Object { $_ -match $pattern })
        if ($stable.Count -eq 0) { $open += @{ Name = $name; Ref = $ref; Tip = $parts[1] } }
    }
    return $open
}

function Get-ReleaseIntoMaster {
    # Rule P5. Commits on the trunk that come from a release line: a `Release-Line:` trailer, or a merge of a release/* branch.
    param([string]$Dir, [string]$Rev)
    $r = Invoke-Git $Dir @('log', '--format=%h %s', '-E', '--grep=^Release-Line: release/', '--grep=^Merge (remote-tracking )?branch .*release/[0-9]', $Rev, '--')
    if ($r.Code -ne 0) { throw "git log $Rev failed: $($r.Out -join ' ')" }
    return @($r.Out | Where-Object { $_ })
}

# The checks as replaceable blocks, so the self-test can switch one off and show that its case catches it (mutation).
$script:P5Check = { param([string]$Dir, [string]$Rev) Get-ReleaseIntoMaster $Dir $Rev }
$script:P6Check = { param([string]$Dir, [string]$RemoteName, [string]$Except) Get-OpenLines $Dir $RemoteName $Except }

function Get-RemoteReport {
    # Rule P8. Compares release/<v> and the local tags v<v>.* with the remote. Returns @{ Code (0 ok, 1 missing, 2 error) }.
    param([string]$Dir, [string]$RemoteName, [string]$V)
    $url = Invoke-Git $Dir @('remote', 'get-url', $RemoteName)
    if ($url.Code -ne 0) { Out-Line "REMOTE ERROR: no remote '$RemoteName'"; return 2 }
    $ls = Invoke-Git $Dir @('ls-remote', '--heads', '--tags', $RemoteName)
    if ($ls.Code -ne 0) { Out-Line "REMOTE ERROR: git ls-remote $RemoteName failed: $($ls.Out -join ' ')"; return 2 }
    $onRemote = @{}
    foreach ($l in $ls.Out) {
        if ($l -match '^([0-9a-f]{40})\s+(\S+)$' -and $Matches[2] -notmatch '\^\{\}$') { $onRemote[$Matches[2]] = $Matches[1] }
    }
    $code = 0
    $branch = "release/$V"
    $local = Invoke-Git $Dir @('rev-parse', '--verify', '--quiet', "refs/heads/$branch")
    $remoteSha = $onRemote["refs/heads/$branch"]
    if ($local.Code -ne 0) {
        if ($remoteSha) { Out-Line "REMOTE $RemoteName ${branch}: on the remote at $($remoteSha.Substring(0, 7)), not local" }
        else { Out-Line "REMOTE $RemoteName ${branch}: no such branch, local or on the remote" }
        $code = 1
    }
    else {
        $sha = $local.Out[0].Trim()
        if (-not $remoteSha) { Out-Line "REMOTE $RemoteName ${branch}: missing; push it by hand: git push $RemoteName $branch"; $code = 1 }
        elseif ($remoteSha -ne $sha) { Out-Line "REMOTE $RemoteName ${branch}: the remote is at $($remoteSha.Substring(0, 7)), local at $($sha.Substring(0, 7))"; $code = 1 }
        else { Out-Line "REMOTE $RemoteName ${branch}: on the remote at $($sha.Substring(0, 7))" }
    }
    $tags = Invoke-Git $Dir @('for-each-ref', '--format=%(refname) %(objectname)', "refs/tags/v$V.*")
    foreach ($t in $tags.Out) {
        if (-not $t) { continue }
        $p = $t -split ' '
        $name = $p[0] -replace '^refs/tags/', ''
        $there = $onRemote[$p[0]]
        if (-not $there) { Out-Line "REMOTE $RemoteName tag ${name}: missing; push it by hand: git push $RemoteName $name"; $code = 1 }
        elseif ($there -ne $p[1]) { Out-Line "REMOTE $RemoteName tag ${name}: differs from the local tag"; $code = 1 }
        else { Out-Line "REMOTE $RemoteName tag ${name}: on the remote" }
    }
    return $code
}

function Get-Manifest {
    # Runs tools/release-manifest.ps1 -Json for the revision. Returns the object; throws on an error.
    param([string]$Dir, [string]$ToSha, [string]$FromRef, [bool]$NoLookup)
    $a = (Get-HostArgs) + @('-File', $script:ManifestScript, '-Repo', $Dir, '-To', $ToSha, '-Json')
    if ($FromRef) { $a += @('-From', $FromRef) }
    if ($NoLookup) { $a += '-NoTicketLookup' }
    $out = & (Get-HostExe) @a 2>&1 | ForEach-Object { "$_" }
    $text = ($out -join "`n")
    if ($LASTEXITCODE -ne 0) { throw "release-manifest.ps1 exit $LASTEXITCODE`: $text" }
    $start = $text.IndexOf('{')
    if ($start -lt 0) { throw "release-manifest.ps1 gave no JSON: $text" }
    try { return ($text.Substring($start) | ConvertFrom-Json) } catch { throw "release-manifest.ps1 gave bad JSON: $_" }
}

function Invoke-Gate {
    # Runs the gate command in the folder with a child PowerShell; returns its exit code.
    param([string]$Dir, [string]$Command)
    $body = "$Command`n`$gateOk = `$?`nif (`$LASTEXITCODE) { exit `$LASTEXITCODE }`nif (-not `$gateOk) { exit 1 }`nexit 0"
    $enc = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($body))
    Push-Location -LiteralPath $Dir
    try {
        & (Get-HostExe) @((Get-HostArgs) + @('-EncodedCommand', $enc)) 2>&1 | ForEach-Object { Write-Host "  gate> $_" }
        return $LASTEXITCODE
    }
    finally { Pop-Location }
}

function Test-ExistingLine {
    # The branch release/<v> exists locally: 0 when it is -At or holds only this script's commits on -At, else 1.
    param([string]$Dir, [string]$Tip, [string]$AtSha, [string]$Branch)
    if ($Tip -eq $AtSha) { return 0 }
    if ((Invoke-Git $Dir @('merge-base', '--is-ancestor', $AtSha, $Tip)).Code -ne 0) { return 1 }
    $own = Invoke-Git $Dir @('log', '--format=%H%x1f%(trailers:key=Release-Line,valueonly)%x1f%(trailers:key=Release-At,valueonly)%x1e', "$AtSha..$Tip", '--')
    foreach ($chunk in (($own.Out -join "`n") -split [char]0x1e)) {
        if ($chunk.Trim() -eq '') { continue }
        $f = $chunk -split [char]0x1f
        if ($f[1].Trim() -ne $Branch -or $f[2].Trim() -ne $AtSha) { return 1 }
    }
    return 0
}

function Invoke-Revert {
    # Reverts one product merge in the temporary worktree and commits it. Returns '' or the reason it stopped.
    param([string]$Wt, $Row, [string]$Sha, [string]$Branch, [string]$AtSha, [string]$V)
    $isMerge = (Invoke-Git $Wt @('rev-parse', '--verify', '--quiet', "$Sha^2")).Code -eq 0
    $revArgs = @('revert', '--no-commit')
    if ($isMerge) { $revArgs += @('-m', '1') }
    $rev = Invoke-Git $Wt ($revArgs + @($Sha))
    $unmerged = @((Invoke-Git $Wt @('-c', 'core.quotepath=off', 'diff', '--name-only', '--diff-filter=U')).Out | Where-Object { $_ } | Sort-Object -Unique)
    if ($rev.Code -ne 0 -and $unmerged.Count -eq 0) { return "git revert $($Row.sha) failed: $($rev.Out -join ' ')" }
    $hard = @($unmerged | Where-Object { -not (Test-ProcessPath $_) })
    if ($hard.Count -gt 0) {
        return "the revert of $($Row.sha) ($(@($Row.ticket, $Row.med | Where-Object { $_ }) -join ' ')) conflicts in $($hard -join ', '); resolve the coupling on master or decide by hand"
    }
    # Process files stay as on the line before this commit (also the ones in conflict).
    $staged = @((Invoke-Git $Wt @('-c', 'core.quotepath=off', 'diff', '--cached', '--name-only', 'HEAD')).Out | Where-Object { $_ })
    $keep = @(@($staged) + @($unmerged) | Where-Object { Test-ProcessPath $_ } | Sort-Object -Unique)
    foreach ($p in $keep) {
        $inHead = (Invoke-Git $Wt @('cat-file', '-e', "HEAD:$p")).Code -eq 0
        if ($inHead) { $r = Invoke-Git $Wt @('checkout', 'HEAD', '--', $p) }
        else { $r = Invoke-Git $Wt @('rm', '-f', '--quiet', '--', $p) }
        if ($r.Code -ne 0) { return "could not keep the process file $p as on master: $($r.Out -join ' ')" }
    }
    if ((Invoke-Git $Wt @('diff', '--cached', '--quiet', 'HEAD')).Code -eq 0) {
        $null = Invoke-Git $Wt @('reset', '--quiet', '--hard', 'HEAD')
        $null = Invoke-Git $Wt @('revert', '--quit')
        Out-Line "NOTE $($Row.sha): the revert changes only process files; no commit"
        return ''
    }
    $name = @($Row.ticket, $Row.med | Where-Object { $_ }) -join ' '
    if (-not $name) { $name = $Row.sha }
    $msg = "revert: $name not in release $V`n`nThis reverts $(if ($isMerge) { 'merge ' })$Sha on $Branch`n(`"$($Row.subject)`"): $($Row.releaseReason).`nProcess files (_bmad*/, .agents/, AGENTS.md, docs/) stay as on master.`n`nRelease-Line: $Branch`nRelease-At: $AtSha`nReverts: $Sha`n"
    $file = Join-Path ([System.IO.Path]::GetTempPath()) ("cut-release-msg-" + [guid]::NewGuid().ToString('N').Substring(0, 8) + '.txt')
    [System.IO.File]::WriteAllText($file, $msg, (New-Object System.Text.UTF8Encoding $false))
    try { $c = Invoke-Git $Wt @('commit', '--quiet', '--cleanup=verbatim', '-F', $file) }
    finally { Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue }
    if ($c.Code -ne 0) { return "git commit of the revert of $($Row.sha) failed: $($c.Out -join ' ')" }
    $new = ((Invoke-Git $Wt @('rev-parse', '--short', 'HEAD')).Out -join '').Trim()
    Out-Line "REVERT $($Row.sha) -> $new  $name ($($Row.releaseReason))"
    return ''
}

function Invoke-CutRelease {
    # The script's work; returns the exit code.
    param([hashtable]$O)
    $V = "$($O.Version)"
    if ($V -notmatch '^\d+\.\d+$') { Out-Line "CUT ERROR: -Version must be x.y (two numbers), not '$V'"; return 2 }
    $branch = "release/$V"
    $top = Invoke-Git $O.Repo @('rev-parse', '--show-toplevel')
    if ($top.Code -ne 0) { Out-Line "CUT ERROR: '$($O.Repo)' is not a git repository"; return 2 }
    $dir = $top.Out[0].Trim()

    if ($O.CheckRemote) {
        $code = Get-RemoteReport $dir $O.Remote $V
        if ($code -eq 0) { Out-Line "REMOTE OK $branch" }
        elseif ($code -eq 1) { Out-Line "REMOTE MISSING: $branch or one of its tags is not on '$($O.Remote)' as local; push by hand" }
        return $code
    }

    Out-Line $script:P5Line
    if ($O.Master -match '(^|/)release/') { Out-Line "CUT REFUSED: P5: -Master '$($O.Master)' is a release line; a line is cut from master only"; return 1 }
    if (-not $O.At) { Out-Line 'CUT ERROR: -At is required (a commit of master)'; return 2 }
    $atRes = Invoke-Git $dir @('rev-parse', '--verify', '--quiet', "$($O.At)^{commit}")
    if ($atRes.Code -ne 0) { Out-Line "CUT ERROR: -At '$($O.At)' is not a commit"; return 2 }
    $atSha = $atRes.Out[0].Trim()
    $mRes = Invoke-Git $dir @('rev-parse', '--verify', '--quiet', "refs/heads/$($O.Master)")
    if ($mRes.Code -ne 0) { Out-Line "CUT ERROR: no local branch '$($O.Master)'"; return 2 }
    $masterSha = $mRes.Out[0].Trim()
    if ((Invoke-Git $dir @('merge-base', '--is-ancestor', $atSha, $masterSha)).Code -ne 0) {
        Out-Line "CUT REFUSED: -At $($atSha.Substring(0, 7)) is not on $($O.Master)"; return 1
    }
    Out-Line "PLAN $branch from $($O.Master) at $($atSha.Substring(0, 7))$(if ($O.DryRun) { ' (dry run)' })"

    try { $p5 = @(& $script:P5Check $dir $masterSha) } catch { Out-Line "CUT ERROR: $_"; return 2 }
    if ($p5.Count -gt 0) {
        Out-Line "CUT REFUSED: P5: $($O.Master) holds commit(s) from a release line: $($p5 -join '; '). Revert that merge on $($O.Master) first"
        return 1
    }

    $exists = Invoke-Git $dir @('rev-parse', '--verify', '--quiet', "refs/heads/$branch")
    if ($exists.Code -eq 0) {
        $tip = $exists.Out[0].Trim()
        if ((Test-ExistingLine $dir $tip $atSha $branch) -eq 0) {
            $null = Get-RemoteReport $dir $O.Remote $V
            Out-Line "CUT OK $branch $($tip.Substring(0, 7)) (exists, cut from $($atSha.Substring(0, 7)); nothing changed)"
            return 0
        }
        Out-Line "CUT REFUSED: $branch exists at $($tip.Substring(0, 7)) and was not cut from $($atSha.Substring(0, 7)) by this script"
        return 1
    }
    $remoteLine = Invoke-Git $dir @('rev-parse', '--verify', '--quiet', "refs/remotes/$($O.Remote)/$branch")
    if ($remoteLine.Code -eq 0) { Out-Line "CUT REFUSED: $branch exists on '$($O.Remote)' but not locally; create the local branch from it"; return 1 }
    $released = @((Invoke-Git $dir @('tag', '--list', "v$V.*")).Out | Where-Object { $_ -match ('^v' + [regex]::Escape($V) + '\.\d+$') })
    if ($released.Count -gt 0) { Out-Line "CUT REFUSED: version $V is released already (tag $($released -join ', '))"; return 1 }

    try { $open = @(& $script:P6Check $dir $O.Remote $V) } catch { Out-Line "CUT ERROR: $_"; return 2 }
    if ($open.Count -gt 0) {
        $names = @($open | ForEach-Object { "$($_.Name) ($($_.Ref) at $($_.Tip.Substring(0, 7)))" }) -join ', '
        Out-Line "CUT REFUSED: P6: another release line is open (no stable tag v<a>.<b>.<n> on it): $names. Release or close it first"
        return 1
    }

    try { $m = Get-Manifest $dir $atSha $O.From $O.NoTicketLookup } catch { Out-Line "CUT ERROR: $_"; return 2 }
    $rows = @($m.rows)
    Out-Line "PLAN manifest $($m.from)..$($atSha.Substring(0, 7)): $($rows.Count) row(s), $($m.summary.enters) enter, $($m.summary.waits) wait, $($m.summary.needsDecision) need a decision"
    $decide = @($rows | Where-Object { $_.release -eq 'needs-decision' })
    $direct = @($rows | Where-Object { $_.kind -eq 'direct' -and $_.release -ne 'enters' })
    if ($decide.Count -gt 0 -or $direct.Count -gt 0) {
        foreach ($r in $decide) { Out-Line "NOTE $($r.sha) needs-decision: $($r.releaseReason)" }
        foreach ($r in $direct) { Out-Line "NOTE $($r.sha) direct product commit with no ticket merge: $($r.subject)" }
        Out-Line "CUT REFUSED: $($decide.Count) row(s) need a decision and $($direct.Count) direct product commit(s) wait; the user decides (wait, or accept both), then run the manifest again"
        return 1
    }
    foreach ($r in @($rows | Where-Object { $_.class -ne 'product' -and $_.release -ne 'enters' })) {
        Out-Line "NOTE $($r.sha) infrastructure $($r.release), not reverted (rule P3): $($r.releaseReason)"
    }
    $revert = @($rows | Where-Object { $_.class -eq 'product' -and $_.release -eq 'waits' })
    if ($revert.Count -eq 0) { Out-Line 'PLAN no product merge to revert: every product merge enters (a tag on master would do, research 6.1 step 2)' }

    $wt = Join-Path ([System.IO.Path]::GetTempPath()) ("cut-release-$V-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $add = Invoke-Git $dir @('worktree', 'add', '--quiet', '--detach', $wt, $atSha)
    if ($add.Code -ne 0) { Out-Line "CUT ERROR: git worktree add failed: $($add.Out -join ' ')"; return 2 }
    try {
        foreach ($r in $revert) {
            $full = Invoke-Git $dir @('rev-parse', '--verify', '--quiet', "$($r.sha)^{commit}")
            if ($full.Code -ne 0) { Out-Line "CUT ERROR: manifest row $($r.sha) is not a commit"; return 2 }
            $why = Invoke-Revert $wt $r $full.Out[0].Trim() $branch $atSha $V
            if ($why) { Out-Line "CUT REFUSED: $why"; return 1 }
        }
        $result = ((Invoke-Git $wt @('rev-parse', 'HEAD')).Out -join '').Trim()

        if ($O.SkipGate) { Out-Line 'GATE SKIPPED (-SkipGate): run the gate on the line before the push' }
        else {
            $cmd = $O.GateCommand
            if (-not $cmd) { $cmd = "pwsh -NoProfile -File tools/run-gates.ps1 -Ref release-$V" }
            Out-Line "GATE $cmd"
            $g = Invoke-Gate $wt $cmd
            if ($g -ne 0) { Out-Line "GATE RED (exit $g)"; Out-Line "CUT REFUSED: the gate is red on the cut (exit $g); a reverted merge can be a dependency of one that enters"; return 1 }
            Out-Line 'GATE GREEN'
        }

        if ($O.DryRun) {
            Out-Line "CUT DRY-RUN OK $branch $($result.Substring(0, 7)) (not created; $($revert.Count) revert(s))"
            return 0
        }
        $b = Invoke-Git $dir @('branch', $branch, $result)
        if ($b.Code -ne 0) { Out-Line "CUT ERROR: git branch $branch failed: $($b.Out -join ' ')"; return 2 }
        $null = Get-RemoteReport $dir $O.Remote $V
        Out-Line "CUT OK $branch $($result.Substring(0, 7)) ($($revert.Count) revert(s); not pushed)"
        return 0
    }
    finally {
        $null = Invoke-Git $dir @('worktree', 'remove', '--force', $wt)
        if (Test-Path -LiteralPath $wt) { Remove-Item -LiteralPath $wt -Recurse -Force -ErrorAction SilentlyContinue }
        $null = Invoke-Git $dir @('worktree', 'prune')
    }
}

function Invoke-SelfTest {
    $root = Join-Path ([System.IO.Path]::GetTempPath()) ("cut-release-selftest-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $repo = Join-Path $root 'repo'
    $origin = Join-Path $root 'origin.git'
    New-Item -ItemType Directory -Force -Path $repo | Out-Null
    $script:clock = 1700000000
    $env:GIT_AUTHOR_NAME = 'selftest'; $env:GIT_AUTHOR_EMAIL = 'selftest@example.invalid'
    $env:GIT_COMMITTER_NAME = 'selftest'; $env:GIT_COMMITTER_EMAIL = 'selftest@example.invalid'
    $realP5 = $script:P5Check
    $realP6 = $script:P6Check

    function Step { param([string[]]$GitArgs)
        $env:GIT_COMMITTER_DATE = "$script:clock +0000"; $env:GIT_AUTHOR_DATE = $env:GIT_COMMITTER_DATE; $script:clock += 60
        $r = Invoke-Git $repo (@('-c', 'commit.gpgsign=false', '-c', 'tag.gpgsign=false') + $GitArgs)
        if ($r.Code -ne 0) { throw "setup failed: git $($GitArgs -join ' '): $($r.Out -join ' ')" }
        return $r.Out
    }
    function Put { param([string]$Name, [string]$Text)
        $p = Join-Path $repo $Name
        New-Item -ItemType Directory -Force -Path (Split-Path $p) | Out-Null
        Set-Content -LiteralPath $p -Value $Text -Encoding UTF8
        $null = Step @('add', '--', $Name)
    }
    function Commit { param([string]$Message) $null = Step @('commit', '--quiet', '--no-verify', '-m', $Message) }
    function Branch { param([string]$Name, [string]$From = 'master') $null = Step @('checkout', '--quiet', '-b', $Name, $From) }
    function MergeIn { param([string]$Name, [string]$Message, [string]$Into = 'master')
        $null = Step @('checkout', '--quiet', $Into)
        $null = Step @('merge', '--no-ff', '--quiet', '-m', $Message, $Name)
    }
    function Sha { param([string]$Rev) return ((Invoke-Git $repo @('rev-parse', $Rev)).Out -join '').Trim() }
    function RefSha { param([string]$Ref) $r = Invoke-Git $repo @('rev-parse', '--verify', '--quiet', $Ref); if ($r.Code -ne 0) { return '' } ; return ($r.Out -join '').Trim() }
    function Show { param([string]$Spec) $r = Invoke-Git $repo @('show', $Spec); if ($r.Code -ne 0) { return $null } ; return ($r.Out -join "`n") }
    function Check { param([string]$Case, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-Host "PASS $Case" } else { Write-Host "FAIL $Case $Detail"; $script:failures++ }
    }
    function Cut { param([hashtable]$Extra)
        $o = @{ Version = ''; At = ''; Master = 'master'; From = ''; GateCommand = 'exit 0'; SkipGate = $false; DryRun = $false
            CheckRemote = $false; Remote = 'origin'; Repo = $repo; NoTicketLookup = $true }
        foreach ($k in $Extra.Keys) { $o[$k] = $Extra[$k] }
        $script:Lines.Clear()
        $code = Invoke-CutRelease $o
        $script:LastText = ($script:Lines -join "`n")
        return $code
    }
    function Clean {
        # The main checkout: same HEAD branch, nothing changed, no temporary worktree left.
        $status = (Invoke-Git $repo @('status', '--porcelain')).Out -join ''
        $head = ((Invoke-Git $repo @('symbolic-ref', '--short', 'HEAD')).Out -join '').Trim()
        $wts = @((Invoke-Git $repo @('worktree', 'list', '--porcelain')).Out | Where-Object { $_ -like 'worktree *' })
        return ($status -eq '' -and $head -eq 'master' -and $wts.Count -eq 1)
    }
    $trail = { param([int]$N) "`n`nTicket: backlog/backlog-$N`nTracker: MED-$N" }
    $lines = { param([string]$P, [int]$N, [hashtable]$Set) (1..$N | ForEach-Object { if ($Set.ContainsKey($_)) { $Set[$_] } else { "$P$_" } }) -join "`n" }

    try {
        # Base: the verdicts (MED-1, MED-3 accepted; MED-2 has no row, so not-tested), a big file, a test, process files.
        $null = Step @('init', '--quiet', '-b', 'master')
        $null = Step @('config', 'core.autocrlf', 'false')
        $head = "| Tracker | Ticket | Werdykt | Podstawa |`n|---|---|---|---|"
        Put '_bmad-output/backlog/acceptance.md' "# A`n`n## Werdykty`n`n$head`n| MED-1 | backlog/backlog-1 | accepted | Q1 |`n| MED-3 | backlog/backlog-3 | accepted | Q3 |`n| MED-4 | backlog/backlog-4 | accepted | Q4 |"
        Put 'src/Big.cs' (& $lines 'B' 30 @{}); Put 'tests/T.cs' (& $lines 'T' 10 @{}); Put 'AGENTS.md' 'agents v1'
        Put '_bmad-output/backlog/metrics.jsonl' 'm0'; Put 'docs/release.md' 'doc v1'
        Commit 'base'
        $null = Step @('tag', '-a', '-m', 'v1.0.0', 'v1.0.0')
        # M1: accepted product.
        Branch 'ticket/1'; Put 'src/One.cs' 'one'; Commit 'one'
        MergeIn 'ticket/1' ("Merge ticket/backlog-1: one" + (& $trail 1))
        # M2: product with no verdict (waits): a new file, Big line 2, a test line, and process files.
        Branch 'ticket/2'; Put 'src/Two.cs' 'two'; Put 'src/Big.cs' (& $lines 'B' 30 @{ 2 = 'm2' }); Put 'tests/T.cs' (& $lines 'T' 10 @{ 3 = 'm2' })
        Put '_bmad-output/backlog/story-2-plan.md' 'plan 2'; Put 'docs/two.md' 'doc 2'; Put '.agents/skills/x.md' 'skill'; Put 'AGENTS.md' 'agents v2'
        Put '_bmad-output/backlog/metrics.jsonl' "m0`nm2"; Commit 'two'
        MergeIn 'ticket/2' ("Merge ticket/backlog-2: two" + (& $trail 2))
        # M3: infrastructure: a tool, a doc, and a process line after M2's (its revert conflicts there, a process file only).
        Branch 'doc/3'; Put 'tools/x.ps1' 'tool'; Put 'docs/infra.md' 'infra'; Put '_bmad-output/backlog/metrics.jsonl' "m0`nm2`nm3"; Commit 'three'
        MergeIn 'doc/3' 'Merge doc/backlog-tools: infra'
        $at1 = Sha 'master'
        $agentsAtMaster = Show "${at1}:AGENTS.md"
        $metricsAtMaster = Show "${at1}:_bmad-output/backlog/metrics.jsonl"

        # Side lines (each its own -Master): a needs-decision row, a revert conflict, a direct commit, a release merge.
        Branch 'line-nd' $at1; Branch 'nd' 'line-nd'; Put 'src/Big.cs' (& $lines 'B' 30 @{ 2 = 'm2'; 25 = 'm3' }); Commit 'nd'
        MergeIn 'nd' ("Merge ticket/backlog-3: shares Big.cs" + (& $trail 3)) 'line-nd'
        Branch 'line-conf' $at1; Branch 'i1' 'line-conf'; Put 'tests/T.cs' (& $lines 'T' 10 @{ 3 = 'i1' }); Commit 'i1'
        MergeIn 'i1' 'Merge doc/i1: test change' 'line-conf'
        Branch 'line-direct' $at1; Put 'src/Direct.cs' 'x'; Commit 'direct product'
        Branch 'line-p5' $at1; Branch 'fake-release' 'line-p5'; Put 'src/Patch.cs' 'p'
        Commit "revert: something not in release 0.5`n`nRelease-Line: release/0.5`nRelease-At: $at1"
        MergeIn 'fake-release' "Merge branch 'release/0.5' into line-p5" 'line-p5'
        Branch 'side' $at1; Put 'side.txt' 's'; Commit 'side'
        $null = Step @('checkout', '--quiet', 'master')
        $null = Step @('init', '--quiet', '--bare', $origin)
        $null = Step @('remote', 'add', 'origin', $origin)
        $null = Step @('push', '--quiet', 'origin', 'master', 'v1.0.0')
        $masterBefore = Sha 'master'

        # Usage and plain refusals.
        Check 'bad version is a usage error' ((Cut @{ Version = '1'; At = $at1 }) -eq 2) $script:LastText
        Check 'missing -At is a usage error' ((Cut @{ Version = '1.1' }) -eq 2) $script:LastText
        Check 'commit not on master is refused' ((Cut @{ Version = '1.1'; At = (Sha 'side') }) -eq 1 -and $script:LastText -match 'is not on master') $script:LastText
        Check 'P5: a release line as -Master is refused' ((Cut @{ Version = '1.1'; At = $at1; Master = 'release/1.0' }) -eq 1 -and $script:LastText -match 'CUT REFUSED: P5') $script:LastText
        Check 'P5 line is in the output' ($script:LastText -match 'P5: release/\* never merges into master')

        # P5: a trunk that holds a release line, and its mutation.
        $code = Cut @{ Version = '1.1'; At = (Sha 'line-p5'); Master = 'line-p5'; DryRun = $true }
        Check 'P5: a trunk with a merged release line is refused' ($code -eq 1 -and $script:LastText -match 'CUT REFUSED: P5: line-p5 holds') $script:LastText
        $script:P5Check = { param([string]$Dir, [string]$Rev) @() }
        $code = Cut @{ Version = '1.1'; At = (Sha 'line-p5'); Master = 'line-p5'; DryRun = $true }
        $script:P5Check = $realP5
        Check 'P5 mutation: with the check off the same cut passes (the case catches it)' ($code -eq 0) $script:LastText

        # Manifest refusals.
        Check 'needs-decision row stops the cut' ((Cut @{ Version = '1.1'; At = (Sha 'line-nd'); Master = 'line-nd' }) -eq 1 -and $script:LastText -match 'needs-decision' -and $script:LastText -match 'the user decides') $script:LastText
        Check 'direct product commit stops the cut' ((Cut @{ Version = '1.1'; At = (Sha 'line-direct'); Master = 'line-direct' }) -eq 1 -and $script:LastText -match 'direct product commit') $script:LastText
        $code = Cut @{ Version = '1.1'; At = (Sha 'line-conf'); Master = 'line-conf' }
        Check 'revert conflict outside process files stops the cut, infrastructure not reverted' ($code -eq 1 -and $script:LastText -match 'conflicts in tests/T.cs' -and $script:LastText -match 'infrastructure waits, not reverted') $script:LastText
        Check 'a stop leaves no branch and a clean checkout' ((RefSha 'refs/heads/release/1.1') -eq '' -and (Clean)) $script:LastText

        # Red gate, dry run, then the cut.
        Check 'red gate stops the cut' ((Cut @{ Version = '1.1'; At = $at1; GateCommand = 'exit 3' }) -eq 1 -and $script:LastText -match 'GATE RED \(exit 3\)') $script:LastText
        Check 'red gate leaves no branch and a clean checkout' ((RefSha 'refs/heads/release/1.1') -eq '' -and (Clean))
        $probe = "if ((Test-Path src/Two.cs) -or -not (Test-Path src/One.cs) -or -not (Test-Path docs/two.md) -or -not (Test-Path tools/x.ps1)) { exit 9 }"
        $code = Cut @{ Version = '1.1'; At = $at1; DryRun = $true; GateCommand = $probe }
        Check 'dry run: reverts and gate in the temporary worktree, no branch' ($code -eq 0 -and $script:LastText -match 'CUT DRY-RUN OK release/1.1' -and (RefSha 'refs/heads/release/1.1') -eq '' -and (Clean)) $script:LastText
        $m2 = Sha "$at1^1"
        $trial = Invoke-Git $repo @('merge-tree', '--write-tree', '--name-only', '--no-messages', "--merge-base=$m2", $at1, (Sha "$m2^1"))
        Check 'a revert that conflicts only in a process file goes on' ($trial.Code -eq 1 -and ($trial.Out -contains '_bmad-output/backlog/metrics.jsonl') -and $script:LastText -match 'REVERT [0-9a-f]+ -> ') "$($trial.Out -join ' ')"
        $code = Cut @{ Version = '1.1'; At = $at1; GateCommand = $probe }
        $rel = RefSha 'refs/heads/release/1.1'
        Check 'cut creates release/1.1' ($code -eq 0 -and $rel -ne '' -and $script:LastText -match "CUT OK release/1.1 $($rel.Substring(0, 7))") $script:LastText
        Check 'cut: master and the checkout are untouched' ((Sha 'master') -eq $masterBefore -and (Clean))
        Check 'cut: unaccepted product file is gone, accepted stays' ($null -eq (Show "release/1.1:src/Two.cs") -and $null -ne (Show "release/1.1:src/One.cs"))
        Check 'cut: reverted product lines restored' ((Show "release/1.1:src/Big.cs") -eq (& $lines 'B' 30 @{}) -and (Show "release/1.1:tests/T.cs") -eq (& $lines 'T' 10 @{}))
        Check 'cut: process files of the reverted merge stay as on master' ((Show "release/1.1:docs/two.md") -eq 'doc 2' -and (Show "release/1.1:_bmad-output/backlog/story-2-plan.md") -eq 'plan 2' -and (Show "release/1.1:.agents/skills/x.md") -eq 'skill' -and (Show "release/1.1:AGENTS.md") -eq $agentsAtMaster -and (Show "release/1.1:_bmad-output/backlog/metrics.jsonl") -eq $metricsAtMaster)
        Check 'cut: infrastructure merge is not reverted' ((Show "release/1.1:tools/x.ps1") -eq 'tool' -and (Show "release/1.1:docs/infra.md") -eq 'infra')
        $msg = (Invoke-Git $repo @('log', '-1', '--format=%B', 'release/1.1')).Out -join "`n"
        Check 'cut: one revert commit with the trailers' ((Invoke-Git $repo @('rev-list', '--count', "$at1..release/1.1")).Out[0] -eq '1' -and $msg -match '(?m)^revert: backlog-2 MED-2 not in release 1.1$' -and $msg -match "(?m)^Release-Line: release/1.1$" -and $msg -match "(?m)^Release-At: $at1$") $msg
        Check 'P8: the cut reports the line missing on origin and never pushes' ($script:LastText -match 'REMOTE origin release/1.1: missing; push it by hand' -and ((Invoke-Git $origin @('for-each-ref', 'refs/heads/release/')).Out -join '') -eq '') $script:LastText

        # Idempotence.
        Check 'second run is a no-op' ((Cut @{ Version = '1.1'; At = $at1; GateCommand = 'exit 3' }) -eq 0 -and $script:LastText -match '\(exists' -and (RefSha 'refs/heads/release/1.1') -eq $rel) $script:LastText
        Check 'existing line from another commit is refused' ((Cut @{ Version = '1.1'; At = (Sha "$at1^1") }) -eq 1 -and $script:LastText -match 'was not cut from' -and (RefSha 'refs/heads/release/1.1') -eq $rel) $script:LastText

        # P6: release/1.1 is open.
        Check 'P6: a new line while release/1.1 is open is refused' ((Cut @{ Version = '1.2'; At = $at1; DryRun = $true }) -eq 1 -and $script:LastText -match 'CUT REFUSED: P6: .*release/1.1') $script:LastText
        $script:P6Check = { param([string]$Dir, [string]$RemoteName, [string]$Except) @() }
        $code = Cut @{ Version = '1.2'; At = $at1; DryRun = $true }
        $script:P6Check = $realP6
        Check 'P6 mutation: with the check off the same cut passes (the case catches it)' ($code -eq 0) $script:LastText
        $null = Step @('tag', '-a', '-m', 'rc', 'v1.1.0-rc.1', 'release/1.1')
        Check 'P6: a prerelease tag does not close the line' ((Cut @{ Version = '1.2'; At = $at1; DryRun = $true }) -eq 1 -and $script:LastText -match 'P6') $script:LastText
        $null = Step @('tag', '-a', '-m', 'stable', 'v1.1.0', 'release/1.1')
        Check 'P6: a stable tag closes the line' ((Cut @{ Version = '1.2'; At = $at1; DryRun = $true }) -eq 0) $script:LastText
        Check 'a run again on a released line is still a no-op' ((Cut @{ Version = '1.1'; At = $at1; DryRun = $true }) -eq 0 -and $script:LastText -match '\(exists') $script:LastText
        $null = Step @('tag', 'v1.3.0', 'side')
        Check 'a version with a stable tag is refused' ((Cut @{ Version = '1.3'; At = $at1; DryRun = $true }) -eq 1 -and $script:LastText -match 'released already') $script:LastText
        $null = Step @('push', '--quiet', 'origin', "${at1}:refs/heads/release/0.8")
        $null = Step @('fetch', '--quiet', 'origin')
        Check 'P6: an open line on origin is refused' ((Cut @{ Version = '1.2'; At = $at1; DryRun = $true }) -eq 1 -and $script:LastText -match 'release/0.8 \(refs/remotes/origin/release/0.8') $script:LastText
        $null = Step @('push', '--quiet', 'origin', '--delete', 'release/0.8')
        $null = Step @('fetch', '--quiet', '--prune', 'origin')

        # P8 report.
        Check 'P8: line not on origin' ((Cut @{ Version = '1.1'; CheckRemote = $true }) -eq 1 -and $script:LastText -match 'REMOTE MISSING') $script:LastText
        $null = Step @('push', '--quiet', 'origin', 'release/1.1')
        Check 'P8: line on origin, tags not' ((Cut @{ Version = '1.1'; CheckRemote = $true }) -eq 1 -and $script:LastText -match 'tag v1.1.0: missing' -and $script:LastText -match 'release/1.1: on the remote') $script:LastText
        $null = Step @('push', '--quiet', 'origin', 'v1.1.0', 'v1.1.0-rc.1')
        Check 'P8: line and tags on origin' ((Cut @{ Version = '1.1'; CheckRemote = $true }) -eq 0 -and $script:LastText -match 'REMOTE OK release/1.1') $script:LastText
        $null = Step @('remote', 'set-url', 'origin', (Join-Path $root 'no-such.git'))
        Check 'P8: unreachable remote is an error' ((Cut @{ Version = '1.1'; CheckRemote = $true }) -eq 2 -and $script:LastText -match 'REMOTE ERROR') $script:LastText
        Check 'end: master untouched, checkout clean' ((Sha 'master') -eq $masterBefore -and (Clean))
    }
    catch {
        Write-Host "FAIL setup: $_"
        $script:failures++
    }
    finally {
        $script:P5Check = $realP5
        $script:P6Check = $realP6
        Remove-Item Env:GIT_COMMITTER_DATE, Env:GIT_AUTHOR_DATE, Env:GIT_AUTHOR_NAME, Env:GIT_AUTHOR_EMAIL, Env:GIT_COMMITTER_NAME, Env:GIT_COMMITTER_EMAIL -ErrorAction SilentlyContinue
        $null = Invoke-Git $repo @('worktree', 'prune')
        Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    }

    if ($script:failures -eq 0) { Write-Host 'SELFTEST PASS'; return 0 }
    Write-Host "SELFTEST FAIL: $script:failures case(s)"
    return 1
}

if ($SelfTest) {
    $script:failures = 0
    exit (Invoke-SelfTest)
}
exit (Invoke-CutRelease @{
        Version = $Version; At = $At; Master = $Master; From = $From; GateCommand = $GateCommand; SkipGate = $SkipGate.IsPresent
        DryRun = $DryRun.IsPresent; CheckRemote = $CheckRemote.IsPresent; Remote = $Remote; Repo = $Repo; NoTicketLookup = $NoTicketLookup.IsPresent
    })
