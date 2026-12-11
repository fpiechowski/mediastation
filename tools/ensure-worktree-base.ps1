<#
.SYNOPSIS
    Moves a new ticket worktree onto its base commit (local `master` by default) before any build stage starts in it.

.DESCRIPTION
    Nimbalyst makes the worktree of `spawn_session` with `useWorktree: true` from the project's "Default base branch" setting
    (Project settings, Worktrees). Its default, "Remote default branch", fetches `origin master` and branches from `origin/master`.
    Local `master` here is ahead of GitHub (it is not pushed after each merge), so the worktrees of epic-netflix-player started
    on the old commit 37c4012 (2026-11-28/29). `spawn_session` takes no base. This script is the project's guard against it.

    It reads the worktree's HEAD and the base, then:
    - HEAD is the base, or the base is an ancestor of HEAD (the branch already has its own commits on the base): no change.
    - HEAD is an ancestor of the base, and the tree has no uncommitted or untracked files: `git reset --keep <base>` moves the
      branch (the branch keeps its name), then it checks that HEAD is the base.
    - Anything else (own commits that are not on the base, uncommitted or untracked files, the main checkout): no change, refused.
    The Epic Lead and the Ticket Lead both run it; a second run is a no-op. A run that meets a concurrent one (a git lock) reads
    the state again, up to 3 times.

    When the worktree is on the base, the script also copies the git-ignored `_bmad/custom/config.user.toml` (the active
    initiative of BMad) from the main checkout when the worktree has none. Without it `tickets.py find` in the worktree stops with
    "no active initiative" (retro of epic-kontrakt-strony-headless, P2). It never replaces a file that is there, and it copies
    nothing on a refusal or an error. A failed copy gives a `CONFIG WARN` line and does not change the exit code.

    Output: `HEAD before: <sha> <subject>`, `HEAD now: <sha> <subject>`, on exit 0 one `CONFIG ...` line (`CONFIG copied`,
    `CONFIG present`, `CONFIG none in the main checkout` or `CONFIG WARN: <reason>`), and a last line `BASE OK <sha>` or
    `BASE REFUSED: <reason>` or `BASE ERROR: <reason>`.
    Exit codes: 0 = the worktree is on the base; 1 = refused, nothing changed; 2 = usage error (no such worktree or base, git failed).
    Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Worktree
    The path of the ticket's worktree (not the main checkout).

.PARAMETER Base
    The base commit: a SHA or a ref, resolved in the worktree (worktrees share refs with the main checkout). Default `master`.
    The Epic Lead passes the SHA of `master` it wrote into the Ticket Lead's brief.

.PARAMETER SelfTest
    Runs the cases against a scratch repository under %TEMP% and exits 0 only when each case passes. Touches no project repository.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/ensure-worktree-base.ps1 -Worktree C:\Users\me\mediastation_worktrees\windy-arch -Base 1994aa27

.EXAMPLE
    pwsh -NoProfile -File tools/ensure-worktree-base.ps1 -SelfTest
#>
param(
    [string]$Worktree,
    [string]$Base = 'master',
    [switch]$SelfTest
)

# Windows PowerShell 5.1 turns a native stderr line into a terminating error under 'Stop'.
$ErrorActionPreference = 'Continue'

function Invoke-Git {
    # Runs git in a folder; returns @{ Code; Out (string[]) }. stderr is folded into Out as text.
    param([string]$Dir, [string[]]$GitArgs)
    $lines = & git -C $Dir @GitArgs 2>&1 | ForEach-Object { "$_" }
    return @{ Code = $LASTEXITCODE; Out = @($lines) }
}

function Get-CommitLine {
    param([string]$Dir, [string]$Rev)
    $r = Invoke-Git $Dir @('log', '-1', '--format=%H %s', $Rev, '--')
    if ($r.Code -ne 0) { return $Rev }
    return ($r.Out -join ' ')
}

function Sync-UserConfig {
    # Copies _bmad/custom/config.user.toml from the main checkout into the worktree when the worktree has none. Prints one CONFIG line.
    param([string]$Path, [string]$CommonDir)
    $rel = '_bmad\custom\config.user.toml'
    $target = Join-Path $Path $rel
    if (Test-Path -LiteralPath $target -PathType Leaf) { Write-Host "CONFIG present $target"; return }
    if ((Split-Path -Leaf $CommonDir) -ne '.git') { Write-Host "CONFIG WARN: no main checkout for git dir '$CommonDir'"; return }
    $source = Join-Path (Split-Path -Parent $CommonDir) $rel
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { Write-Host "CONFIG none in the main checkout ($source)"; return }
    try {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) -ErrorAction Stop | Out-Null
        Copy-Item -LiteralPath $source -Destination $target -ErrorAction Stop
        Write-Host "CONFIG copied $target from $source"
    }
    catch { Write-Host "CONFIG WARN: could not copy $source to ${target}: $_" }
}

function Invoke-EnsureWorktreeBase {
    # The script's work; returns the exit code. Prints its lines with Write-Host.
    param([string]$Path, [string]$BaseRef)

    if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path -LiteralPath $Path -PathType Container)) {
        Write-Host "BASE ERROR: no worktree folder at '$Path'"
        return 2
    }
    $top = Invoke-Git $Path @('rev-parse', '--path-format=absolute', '--git-dir', '--git-common-dir')
    if ($top.Code -ne 0 -or $top.Out.Count -lt 2) {
        Write-Host "BASE ERROR: '$Path' is not a git worktree: $($top.Out -join ' ')"
        return 2
    }
    if ($top.Out[0] -eq $top.Out[1]) {
        Write-Host "BASE REFUSED: '$Path' is the main checkout, not a linked worktree"
        return 1
    }
    $commonDir = $top.Out[1].Trim()
    $baseRes = Invoke-Git $Path @('rev-parse', '--verify', '--quiet', "$BaseRef^{commit}")
    if ($baseRes.Code -ne 0 -or $baseRes.Out.Count -lt 1) {
        Write-Host "BASE ERROR: base '$BaseRef' is not a commit"
        return 2
    }
    $baseSha = $baseRes.Out[0].Trim()

    $before = $null
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        $headRes = Invoke-Git $Path @('rev-parse', '--verify', 'HEAD^{commit}')
        if ($headRes.Code -ne 0) {
            Write-Host "BASE ERROR: the worktree has no HEAD commit: $($headRes.Out -join ' ')"
            return 2
        }
        $head = $headRes.Out[0].Trim()
        if ($null -eq $before) {
            $before = $head
            Write-Host "HEAD before: $(Get-CommitLine $Path $head)"
        }

        if ($head -eq $baseSha) {
            Write-Host "HEAD now: $(Get-CommitLine $Path $head)"
            Sync-UserConfig $Path $commonDir
            Write-Host "BASE OK $baseSha"
            return 0
        }
        $baseInHead = (Invoke-Git $Path @('merge-base', '--is-ancestor', $baseSha, $head)).Code
        if ($baseInHead -eq 0) {
            $own = (Invoke-Git $Path @('rev-list', '--count', "$baseSha..$head")).Out -join ''
            Write-Host "HEAD now: $(Get-CommitLine $Path $head)"
            Sync-UserConfig $Path $commonDir
            Write-Host "BASE OK $baseSha (the branch has $own own commit(s) on the base; not moved)"
            return 0
        }
        $headInBase = (Invoke-Git $Path @('merge-base', '--is-ancestor', $head, $baseSha)).Code
        if ($headInBase -ne 0) {
            $own = (Invoke-Git $Path @('rev-list', '--count', "$baseSha..$head")).Out -join ''
            Write-Host "BASE REFUSED: the branch has $own own commit(s) that are not on base $baseSha; move it by hand or re-drive"
            return 1
        }
        $status = Invoke-Git $Path @('status', '--porcelain', '--untracked-files=all')
        if ($status.Code -ne 0) {
            Write-Host "BASE ERROR: git status failed: $($status.Out -join ' ')"
            return 2
        }
        $dirty = @($status.Out | Where-Object { $_.Trim() -ne '' })
        if ($dirty.Count -gt 0) {
            Write-Host "BASE REFUSED: the worktree has $($dirty.Count) uncommitted or untracked file(s), first: $($dirty[0])"
            return 1
        }

        $reset = Invoke-Git $Path @('reset', '--keep', '--quiet', $baseSha)
        if ($reset.Code -eq 0) {
            $now = (Invoke-Git $Path @('rev-parse', 'HEAD')).Out -join ''
            if ($now.Trim() -eq $baseSha) {
                Write-Host "HEAD now: $(Get-CommitLine $Path $baseSha)"
                Sync-UserConfig $Path $commonDir
                Write-Host "BASE OK $baseSha (moved from $before)"
                return 0
            }
        }
        # A concurrent run (the Epic Lead and the Ticket Lead) can hold the index lock: read the state again.
        Start-Sleep -Milliseconds 1000
    }
    Write-Host "BASE ERROR: could not move the branch to $baseSha after 3 attempts: $($reset.Out -join ' ')"
    return 2
}

function Invoke-SelfTest {
    $root = Join-Path ([System.IO.Path]::GetTempPath()) ("ensure-worktree-base-selftest-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $repo = Join-Path $root 'repo'
    New-Item -ItemType Directory -Force -Path $repo | Out-Null
    $id = @('-c', 'user.name=selftest', '-c', 'user.email=selftest@example.invalid', '-c', 'commit.gpgsign=false')

    function Step { param([string[]]$GitArgs) $r = Invoke-Git $repo $GitArgs; if ($r.Code -ne 0) { throw "setup failed: git $($GitArgs -join ' '): $($r.Out -join ' ')" } ; return $r.Out }
    function Commit-File { param([string]$Dir, [string]$Name, [string]$Text, [string]$Message)
        Set-Content -LiteralPath (Join-Path $Dir $Name) -Value $Text -Encoding ASCII
        $null = Invoke-Git $Dir @('add', '--', $Name)
        $r = Invoke-Git $Dir ($id + @('commit', '--quiet', '--no-verify', '-m', $Message))
        if ($r.Code -ne 0) { throw "setup failed: commit in ${Dir}: $($r.Out -join ' ')" }
    }
    function Head-Of { param([string]$Dir) return ((Invoke-Git $Dir @('rev-parse', 'HEAD')).Out -join '').Trim() }
    function New-Wt { param([string]$Name, [string]$At)
        $p = Join-Path $root $Name
        $r = Invoke-Git $repo @('worktree', 'add', '--quiet', '-b', "worktree/$Name", $p, $At)
        if ($r.Code -ne 0) { throw "setup failed: worktree add ${Name}: $($r.Out -join ' ')" }
        return $p
    }
    function Check { param([string]$Case, [int]$Expected, [int]$Got, [bool]$HeadOk)
        if ($Got -eq $Expected -and $HeadOk) { Write-Host "PASS $Case" }
        else { Write-Host "FAIL $Case (exit $Got, expected $Expected; HEAD as expected: $HeadOk)"; $script:failures++ }
    }

    try {
        $null = Step @('init', '--quiet', '-b', 'master')
        Commit-File $repo 'a.txt' 'one' 'c1'
        $c1 = Head-Of $repo
        Commit-File $repo 'a.txt' 'two' 'c2'
        $c2 = Head-Of $repo

        $old = New-Wt 'old' $c1
        $code = Invoke-EnsureWorktreeBase $old 'master'
        Check 'old worktree moves to master' 0 $code ((Head-Of $old) -eq $c2)
        $branch = ((Invoke-Git $old @('branch', '--show-current')).Out -join '').Trim()
        Check 'branch keeps its name' 0 0 ($branch -eq 'worktree/old')
        $code = Invoke-EnsureWorktreeBase $old $c2
        Check 'second run is a no-op' 0 $code ((Head-Of $old) -eq $c2)

        $dirty = New-Wt 'dirty' $c1
        Set-Content -LiteralPath (Join-Path $dirty 'a.txt') -Value 'local edit' -Encoding ASCII
        $code = Invoke-EnsureWorktreeBase $dirty 'master'
        Check 'uncommitted change is refused' 1 $code ((Head-Of $dirty) -eq $c1)

        $untracked = New-Wt 'untracked' $c1
        Set-Content -LiteralPath (Join-Path $untracked 'new.txt') -Value 'x' -Encoding ASCII
        $code = Invoke-EnsureWorktreeBase $untracked 'master'
        Check 'untracked file is refused' 1 $code ((Head-Of $untracked) -eq $c1)

        $own = New-Wt 'own' $c1
        Commit-File $own 'b.txt' 'mine' 'own work'
        $ownHead = Head-Of $own
        $code = Invoke-EnsureWorktreeBase $own 'master'
        Check 'own commits off the base are refused' 1 $code ((Head-Of $own) -eq $ownHead)

        $ahead = New-Wt 'ahead' $c2
        Commit-File $ahead 'b.txt' 'mine' 'own work on base'
        $aheadHead = Head-Of $ahead
        $code = Invoke-EnsureWorktreeBase $ahead $c2
        Check 'own commits on the base are kept' 0 $code ((Head-Of $ahead) -eq $aheadHead)

        $code = Invoke-EnsureWorktreeBase $repo 'master'
        Check 'main checkout is refused' 1 $code ((Head-Of $repo) -eq $c2)

        $code = Invoke-EnsureWorktreeBase $old 'no-such-ref'
        Check 'unknown base is an error' 2 $code ((Head-Of $old) -eq $c2)

        $code = Invoke-EnsureWorktreeBase (Join-Path $root 'missing') 'master'
        Check 'missing worktree is an error' 2 $code $true

        # The git-ignored config.user.toml of the main checkout (retro of epic-kontrakt-strony-headless, P2).
        $cfgRel = '_bmad\custom\config.user.toml'
        Check 'no config in the main checkout copies nothing' 0 0 (-not (Test-Path -LiteralPath (Join-Path $old $cfgRel)))
        Add-Content -LiteralPath (Join-Path $repo '.git\info\exclude') -Value '_bmad/custom/config.user.toml' -Encoding ASCII
        New-Item -ItemType Directory -Force -Path (Join-Path $repo '_bmad\custom') | Out-Null
        Set-Content -LiteralPath (Join-Path $repo $cfgRel) -Value 'main config' -Encoding ASCII
        $cfg = New-Wt 'cfg' $c1
        $code = Invoke-EnsureWorktreeBase $cfg 'master'
        $copied = Join-Path $cfg $cfgRel
        Check 'missing config is copied from the main checkout' 0 $code (((Head-Of $cfg) -eq $c2) -and (Test-Path -LiteralPath $copied) -and ((Get-Content -LiteralPath $copied -Raw).Trim() -eq 'main config'))
        Set-Content -LiteralPath $copied -Value 'own config' -Encoding ASCII
        $code = Invoke-EnsureWorktreeBase $cfg 'master'
        Check 'config of the worktree is kept' 0 $code ((Get-Content -LiteralPath $copied -Raw).Trim() -eq 'own config')
        $cfgDirty = New-Wt 'cfgdirty' $c1
        Set-Content -LiteralPath (Join-Path $cfgDirty 'new.txt') -Value 'x' -Encoding ASCII
        $code = Invoke-EnsureWorktreeBase $cfgDirty 'master'
        Check 'refused worktree gets no config' 1 $code (-not (Test-Path -LiteralPath (Join-Path $cfgDirty $cfgRel)))
    }
    catch {
        Write-Host "FAIL setup: $_"
        $script:failures++
    }
    finally {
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
if ([string]::IsNullOrWhiteSpace($Worktree)) {
    Write-Host 'BASE ERROR: -Worktree is required (or -SelfTest)'
    exit 2
}
exit (Invoke-EnsureWorktreeBase $Worktree $Base)
