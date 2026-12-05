<#
.SYNOPSIS
    Lists the merges into a branch since the last `v*` tag: product or infrastructure, ticket, MED-n and acceptance verdict.

.DESCRIPTION
    The first step of the release day (`_bmad-output/research-release-strategy/research-release-strategy.md`, 6.1). It reads the
    first-parent history of -To (by default HEAD, run on `master`) back to -From (by default the last `v*` tag reachable from -To)
    and gives one row for each merge on that line. Merges inside a ticket branch (`Merge branch 'master' into ticket/...`) are
    not on the first-parent line, so they are not rows.

    Each row:
    - class (rule P3): `product` when the merge changes a file under `src/` or `web/` that is not a test, else `infrastructure`.
      A test file is one under a `tests/`, `test/`, `__tests__/` or `fixtures/` folder, or a `*.test.*` or `*.spec.*` file.
      The diff is against the merge's first parent. Only a `product` row needs a verdict.
    - ticket and MED-n, first found of:
      1. the merge trailers `Ticket: <initiative>/<epic>/<ref>` and `Tracker: MED-n` (rule P1);
      2. the ticket plans (`*-plan.md` under `_bmad-output/`) that the merge changes, each looked up by its leaf file with
         `tickets.py find <folder> <leaf>` through `tools/tickets-sync.py`; with more than one, the one whose ref matches the subject;
      3. the ref in the merge subject (`Merge ticket <ref>: ...`, `Merge ticket/<ref>: ...`, `Merge ticket/<ref>`, and the
         branch form `Merge ticket/backlog-<n>-<slug>: ...`), looked up with `tickets.py find <ref>` (`find backlog <n>` for
         `backlog-<n>`). This finds the ticket of the active initiative only, so the row's source is `subject` and a ref of an
         earlier initiative can resolve to the wrong ticket.
      Other merges (`Merge doc/...`) have no ticket. The row's `ticketPath` has the form of the trailer:
      `<initiative folder>/<epic folder>/<ref>`, or `backlog/backlog-<n>` for a backlog ticket.
    - verdict: from the `## Werdykty` tables of the acceptance plans (rule P2) committed at -To: any `.md` file under
      `_bmad-output/` with that heading. The columns are read by position: `| Tracker | Ticket | Werdykt | Podstawa |`
      (`fp-acceptance`, "Verdicts per ticket"). Tracker is `MED-n` or `-`, Ticket is the trailer form, Werdykt is `accepted`,
      `rejected` or `not-tested`. A row joins by MED-n, else by the ticket path. When a file has more than one `## Werdykty`, only
      the last one counts. When several plans name one ticket, the plan with the newest commit wins. A product row with no
      verdict (no table, no row, or no key) is `not-tested`; an infrastructure row with none is `not-required`.

    Commits made straight on the first-parent line (not merges) that change product files are rows of kind `direct`, class
    `product`, with no ticket: they need a look before a release.

    Dependencies (rule P4, research 6.2 and 6.3). A row depends on an earlier product row (the one a release may revert) when:
    - `after`: the row's ticket names the other ticket in its `after` in the ticket tree. This is a
      semantic dependency. It needs the ticket lookup.
    - `conflict`: a trial revert of the product row on -To (`git merge-tree --merge-base`, nothing written to the working tree)
      conflicts in a file that the later row changed.
    - `shared-file`: the later row changes a file that the product row changed, and the trial revert does not conflict there.
      The coupling can be semantic; the script cannot tell.
    Process files (`_bmad*/`, `.agents/`, `AGENTS.md`, `docs/`) are not counted: the release revert restores them
    (`tools/cut-release.ps1`). Like `tools/`, `docs/` is infrastructure under rule P3 and needs no verdict.

    Closure: each row gets `release`, `releaseReason` and `dependsOn` (sha, ticket, MED-n, kinds, files). A row can enter when
    it is infrastructure (rule P3) or a product row with verdict `accepted`; else it `waits`. A row that can enter `enters`
    only when every row it depends on enters too (transitive). When one does not:
    - a `conflict` dependency on a row that waits: the row `waits` (the revert does not apply; if the coupling is only textual,
      the agent that cuts the release can resolve it and run the manifest again);
    - an `after` or `shared-file` dependency, or any dependency on a row that needs a decision: the row is `needs-decision`.
      The row waits or the user accepts both. The script never decides it.
    `waits` wins over `needs-decision`.

    The ticket lookup reads the working tree of -Repo, not -To. The verdicts, the diffs and the trial reverts read -To.

    Output: a table, `NOTE` and `RELEASE` lines, `RELEASE: <e> enter, <w> wait, <d> need a decision`, then
    `MANIFEST <from>..<to>: <n> merge(s), <p> product, <k> product not accepted` as the last line. With -Json, one JSON
    object: `from`, `to`, `rows`, `summary`.
    Exit codes: 0 = the manifest is printed (also when rows are not accepted); 2 = usage error (no repo, bad ref, no tag, git failed).
    Windows PowerShell 5.1 and PowerShell 7. It changes nothing in the repository.

.PARAMETER From
    The start of the range (excluded): a tag, a SHA or a ref. Default: the last `v*` tag reachable from -To (`git describe`).

.PARAMETER To
    The end of the range (included). Default `HEAD`.

.PARAMETER Repo
    A folder of the repository. Default: the current folder.

.PARAMETER Json
    Prints one JSON object in place of the table.

.PARAMETER NoTicketLookup
    Does not run `tickets.py`: ticket and MED-n come from the trailers and the subject only (MED-n then only from `Tracker:`).

.PARAMETER SelfTest
    Runs the cases against a scratch repository under %TEMP% and exits 0 only when each case passes. Touches no project
    repository and runs no `tickets.py` (a stub lookup takes its place).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/release-manifest.ps1

.EXAMPLE
    pwsh -NoProfile -File tools/release-manifest.ps1 -From v0.2.0 -To master -Json

.EXAMPLE
    pwsh -NoProfile -File tools/release-manifest.ps1 -SelfTest
#>
param(
    [string]$From,
    [string]$To = 'HEAD',
    [string]$Repo = '.',
    [switch]$Json,
    [switch]$NoTicketLookup,
    [switch]$SelfTest
)

# Windows PowerShell 5.1 turns a native stderr line into a terminating error under 'Stop'.
$ErrorActionPreference = 'Continue'

$script:Verdicts = @('accepted', 'rejected', 'not-tested')

function Invoke-Git {
    # Runs git in a folder; returns @{ Code; Out (string[]) }. stderr is folded into Out as text.
    param([string]$Dir, [string[]]$GitArgs)
    $lines = & git -C $Dir @GitArgs 2>&1 | ForEach-Object { "$_" }
    return @{ Code = $LASTEXITCODE; Out = @($lines) }
}

function Test-ProductPath {
    # Rule P3: a file under src/ or web/ that is not a test.
    param([string]$Path)
    $p = $Path.Replace('\', '/')
    if ($p -notmatch '^(src|web)/') { return $false }
    if ($p -match '(^|/)(tests?|__tests__|fixtures)/') { return $false }
    $leaf = ($p -split '/')[-1]
    if ($leaf -match '\.(test|spec)\.[^/]+$') { return $false }
    return $true
}

function Get-SubjectRef {
    # The ticket ref of a merge subject, or ''. Forms: `Merge ticket 3.10: ...`, `Merge ticket/backlog-30: ...`, `Merge ticket/2.1`.
    # The branch form `Merge ticket/backlog-32-<slug>: ...` (or `ticket/3.12-<slug>`) gives the ref without the slug.
    param([string]$Subject)
    if ($Subject -notmatch '^Merge ticket[ /]([A-Za-z0-9][A-Za-z0-9.\-]*?)(:|\s|$)') { return '' }
    $ref = $Matches[1]
    if ($ref -match '^(backlog-\d+)-') { return $Matches[1] }
    if ($ref -match '^(\d+\.\d+)-') { return $Matches[1] }
    return $ref
}

function ConvertTo-RefKey {
    # One form for comparing refs: `backlog-31` and a backlog row's `31` both become `backlog-31`.
    param([string]$Ref, [string]$Epic)
    if ($Epic -eq 'backlog' -and $Ref -match '^\d+$') { return "backlog-$Ref" }
    return $Ref
}

function Get-TicketPath {
    # The trailer form of a lookup hit: `<initiative folder>/<epic folder>/<ref>`, or `backlog/backlog-<n>`.
    param($Hit)
    $epic = "$($Hit.epic)"
    $ref = "$($Hit.ref)"
    if ($epic -eq 'backlog') { return "backlog/$(ConvertTo-RefKey $ref 'backlog')" }
    $file = "$($Hit.story_file)".Replace('\', '/')
    if ($file -match '/_bmad-output/([^/]+)/tickets/') { return "$($Matches[1])/$epic/$ref" }
    return "$epic/$ref"
}

function Get-TrailerLookup {
    # The (folder, ref) for `tickets.py find` of a `Ticket:` trailer value, or $null.
    param([string]$Path)
    $parts = @($Path -split '/' | Where-Object { $_ })
    if ($parts.Count -eq 2 -and $parts[0] -eq 'backlog' -and $parts[1] -match '^backlog-(\d+)$') { return @('backlog', $Matches[1]) }
    if ($parts.Count -eq 3) { return @($parts[0], $parts[2]) }
    return $null
}

function Set-RowTicketHit {
    # Copies what the release needs from a lookup hit: MED-n (unless a trailer gave it), title and `after`.
    param($Row, $Hit)
    if (-not $Row.med) { $Row.med = "$($Hit.tracker_id)" }
    $Row.title = "$($Hit.title)"
    $Row.after = @(@($Hit.after) | Where-Object { $null -ne $_ -and "$_" -ne '' } | ForEach-Object { "$_" })
}

function Get-RangeCommits {
    # Stage 1: the first-parent commits of From..To with subject, trailers and changed files (diff against the first parent).
    param([string]$Dir, [string]$Range)
    $fmt = '%x1e%H%x1f%P%x1f%s%x1f%(trailers:key=Ticket,valueonly,separator=%x2C)%x1f%(trailers:key=Tracker,valueonly,separator=%x2C)%x1f'
    $r = Invoke-Git $Dir @('-c', 'core.quotepath=off', 'log', '--first-parent', '--diff-merges=first-parent', '--name-only', "--format=$fmt", $Range, '--')
    if ($r.Code -ne 0) { throw "git log $Range failed: $($r.Out -join ' ')" }
    $text = $r.Out -join "`n"
    $commits = @()
    foreach ($chunk in ($text -split [char]0x1e)) {
        if ($chunk.Trim() -eq '') { continue }
        $f = $chunk -split [char]0x1f
        $parents = @($f[1].Trim() -split ' ' | Where-Object { $_ })
        $files = @($f[5] -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        $commits += [pscustomobject]@{
            Sha     = $f[0].Trim()
            IsMerge = ($parents.Count -gt 1)
            Subject = $f[2]
            Ticket  = $f[3].Trim()
            Tracker = $f[4].Trim()
            Files   = $files
        }
    }
    return $commits
}

function Invoke-TicketFind {
    # The default ticket lookup: `tickets.py find [dir] ref` through the project's wrapper. Returns the row or $null.
    param([string]$Dir, [string]$Folder, [string]$Ref)
    $wrapper = Join-Path $Dir 'tools/tickets-sync.py'
    $a = @('run', '--quiet', $wrapper, '--project-root', $Dir, 'find')
    if ($Folder) { $a += $Folder }
    $a += $Ref
    $out = & uv @a 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $out) { return $null }
    try { $row = ($out -join "`n") | ConvertFrom-Json } catch { return $null }
    if ($row.PSObject.Properties.Name -contains 'error') { return $null }
    return $row
}

function Find-Ticket {
    # Cached call of the lookup scriptblock ($script:TicketFinder).
    param([string]$Dir, [string]$Folder, [string]$Ref)
    $key = "$Folder|$Ref"
    if (-not $script:FindCache.ContainsKey($key)) { $script:FindCache[$key] = & $script:TicketFinder $Dir $Folder $Ref }
    return $script:FindCache[$key]
}

function Resolve-RowTicket {
    # Stage 2: ticket, MED-n, title and their source for one row (trailers, then changed plans, then the subject ref).
    param([string]$Dir, $Row, $Commit, [bool]$Lookup)
    $subjectRef = Get-SubjectRef $Commit.Subject
    if ($Commit.Ticket -or $Commit.Tracker) {
        $Row.ticketPath = $Commit.Ticket
        if ($Commit.Ticket) { $Row.ticket = ($Commit.Ticket -split '/')[-1] } else { $Row.ticket = $subjectRef }
        $Row.med = $Commit.Tracker
        $Row.ticketSource = 'trailer'
        if ($Lookup -and $Row.ticket) {
            $at = $null
            if ($Commit.Ticket) { $at = Get-TrailerLookup $Commit.Ticket }
            if ($at) { $hit = Find-Ticket $Dir $at[0] $at[1] } else { $hit = Find-Ticket $Dir '' $Row.ticket }
            if ($hit) { Set-RowTicketHit $Row $hit }
        }
        return
    }
    if (-not $subjectRef) { return }
    $Row.ticket = $subjectRef
    $Row.ticketSource = 'subject'
    if (-not $Lookup) { $Row.problems += 'no trailers; ticket from the subject only, no MED-n'; return }

    $plans = @($Commit.Files | Where-Object { $_ -match '^_bmad-output/.+-plan\.md$' })
    $hits = @()
    foreach ($plan in $plans) {
        $folder = $plan.Substring(0, $plan.LastIndexOf('/'))
        $leaf = ($plan.Substring($plan.LastIndexOf('/') + 1)) -replace '-plan\.md$', '.md'
        $hit = Find-Ticket $Dir $folder $leaf
        if ($hit) { $hits += $hit }
    }
    $pick = $null
    if ($hits.Count -eq 1) { $pick = $hits[0] }
    elseif ($hits.Count -gt 1) {
        $pick = @($hits | Where-Object { (ConvertTo-RefKey "$($_.ref)" "$($_.epic)") -eq $subjectRef })[0]
    }
    if ($pick) { $Row.ticketSource = 'plan' }
    else {
        if ($subjectRef -match '^backlog-(\d+)$') { $pick = Find-Ticket $Dir 'backlog' $Matches[1] }
        else { $pick = Find-Ticket $Dir '' $subjectRef }
        if ($pick) {
            $Row.problems += "ticket found by the subject ref in the active initiative only; check it is the merged ticket"
        }
    }
    if (-not $pick) { $Row.problems += "no ticket found for ref '$subjectRef'"; return }
    $Row.ticket = ConvertTo-RefKey "$($pick.ref)" "$($pick.epic)"
    $Row.ticketPath = Get-TicketPath $pick
    Set-RowTicketHit $Row $pick
}

function Get-AcceptanceVerdicts {
    # Stage 3 input: key -> @{ verdict; source; time } from the `## Werdykty` tables committed at the revision. The keys are
    # `MED-n` and `ticket:<ticket path>`. Columns by position: Tracker | Ticket | Werdykt | Podstawa. In one file only the last
    # `## Werdykty` section counts; across files the newest commit wins.
    param([string]$Dir, [string]$Rev)
    $map = @{}
    $g = Invoke-Git $Dir @('-c', 'core.quotepath=off', 'grep', '-l', '-E', '^## Werdykty[[:space:]]*$', $Rev, '--', '_bmad-output')
    if ($g.Code -gt 1) { throw "git grep at $Rev failed: $($g.Out -join ' ')" }
    foreach ($hitLine in $g.Out) {
        if (-not $hitLine) { continue }
        $path = $hitLine.Substring($hitLine.IndexOf(':') + 1)
        if ($path -notmatch '\.md$') { continue }
        $time = [long]((Invoke-Git $Dir @('log', '-1', '--format=%ct', $Rev, '--', $path)).Out -join '')
        $show = Invoke-Git $Dir @('show', "${Rev}:$path")
        if ($show.Code -ne 0) { continue }
        $inTable = $false
        $fileRows = @{}
        foreach ($line in $show.Out) {
            if ($line -match '^##\s+Werdykty\s*$') { $inTable = $true; $fileRows = @{}; continue }
            if (-not $inTable) { continue }
            if ($line -match '^#{1,2}\s') { $inTable = $false; continue }
            if ($line -notmatch '^\s*\|') { continue }
            $cells = @($line.Trim().Trim('|') -split '\|' | ForEach-Object { $_.Trim().Trim('`', '*').Trim() })
            if ($cells.Count -lt 3) { continue }
            $verdict = $cells[2].ToLowerInvariant()
            if ($script:Verdicts -notcontains $verdict) { continue }
            if ($cells[0] -match '^MED-\d+$') { $fileRows[$cells[0]] = $verdict }
            if ($cells[1] -and $cells[1] -ne '-') { $fileRows["ticket:$($cells[1])"] = $verdict }
        }
        foreach ($key in $fileRows.Keys) {
            $old = $map[$key]
            if (-not $old -or $time -gt $old.time) { $map[$key] = @{ verdict = $fileRows[$key]; source = $path; time = $time } }
        }
    }
    return $map
}

function Set-RowVerdict {
    # Stage 3: the verdict of one row. A product row with none is `not-tested`; an infrastructure row with none is `not-required`.
    param($Row, [hashtable]$VerdictMap)
    $v = $null
    if ($Row.med) { $v = $VerdictMap[$Row.med] }
    if (-not $v -and $Row.ticketPath) { $v = $VerdictMap["ticket:$($Row.ticketPath)"] }
    if ($v) { $Row.verdict = $v.verdict; $Row.verdictSource = $v.source; return }
    if ($Row.class -eq 'product') {
        $Row.verdict = 'not-tested'
        if ($Row.med -or $Row.ticketPath) { $Row.problems += "no row for $(@($Row.med, $Row.ticketPath | Where-Object { $_ }) -join ' or ') in a '## Werdykty' table" }
        else { $Row.problems += 'product merge with no MED-n or ticket path, so no verdict' }
    }
    else { $Row.verdict = 'not-required' }
}

function Test-ProcessPath {
    # Files the release revert restores (research 6.1): they make no dependency. Same set as Test-ProcessPath in
    # tools/cut-release.ps1, which keeps them as on master.
    param([string]$Path)
    return ($Path.Replace('\', '/') -match '^(_bmad[^/]*|\.agents|docs)/|^AGENTS\.md$')
}

function Resolve-AfterTargets {
    # The rows that the `after` values of a row name. Values: a sibling id (`4`), `<epic id>.<entry id>`,
    # `epic-<slug>`, and in the backlog `<n>` or `backlog-<n>`. A value with no row in the range (released earlier) is skipped.
    param($Row, $Rows)
    $hits = @()
    if (-not $Row.ticketPath) { return $hits }
    $parts = @($Row.ticketPath -split '/')
    foreach ($a in $Row.after) {
        $s = "$a".Trim()
        $match = @()
        if ($parts[0] -eq 'backlog') {
            if ($s -match '^(?:backlog-)?(\d+)$') { $key = "backlog/backlog-$($Matches[1])"; $match = @($Rows | Where-Object { $_.ticketPath -eq $key }) }
        }
        elseif ($parts.Count -eq 3) {
            $init = $parts[0]
            $epicId = ($parts[2] -split '\.')[0]
            if ($s -match '^\d+$') { $key = "$init/$($parts[1])/$epicId.$s"; $match = @($Rows | Where-Object { $_.ticketPath -eq $key }) }
            elseif ($s -match '^\d+\.\d+$') { $match = @($Rows | Where-Object { $p = @($_.ticketPath -split '/'); $p.Count -eq 3 -and $p[0] -eq $init -and $p[2] -eq $s }) }
            elseif ($s -match '^epic-') { $match = @($Rows | Where-Object { $p = @($_.ticketPath -split '/'); $p.Count -eq 3 -and $p[0] -eq $init -and $p[1] -eq $s }) }
        }
        $hits += @($match | Where-Object { -not [object]::ReferenceEquals($_, $Row) })
    }
    return $hits
}

function Get-TrialRevertConflicts {
    # The non-process files where a revert of the commit on top of the revision conflicts. Nothing is written to the working
    # tree or the refs (`git merge-tree --write-tree` only writes objects). $null when the commit has no parent.
    param([string]$Dir, [string]$Sha, [string]$Rev)
    $parent = Invoke-Git $Dir @('rev-parse', '--verify', '--quiet', "$Sha^1")
    if ($parent.Code -ne 0) { return $null }
    $r = Invoke-Git $Dir @('-c', 'core.quotepath=off', 'merge-tree', '--write-tree', '--name-only', '--no-messages', "--merge-base=$Sha", $Rev, $parent.Out[0].Trim())
    if ($r.Code -eq 0) { return @() }
    if ($r.Code -ne 1) { throw "git merge-tree (trial revert of $Sha) failed: $($r.Out -join ' ')" }
    return @($r.Out | Select-Object -Skip 1 | Where-Object { $_ -and -not (Test-ProcessPath $_) } | Sort-Object -Unique)
}

function Add-RowDependencies {
    # Stage 4: `dependsOn` of each row: earlier product rows it needs (`after`, `conflict`, `shared-file`). $Entries is
    # oldest first, each @{ Row; Sha (full); Files }.
    param([string]$Dir, $Entries, [string]$Rev)
    $rows = @($Entries | ForEach-Object { $_.Row })
    $deps = @{}
    function AddDep { param($Entry, $On, [string]$Kind, [string[]]$Files)
        $k = "$($Entry.Sha)|$($On.Sha)"
        if (-not $deps.ContainsKey($k)) { $deps[$k] = @{ Entry = $Entry; On = $On; Kinds = @(); Files = @() } }
        if ($deps[$k].Kinds -notcontains $Kind) { $deps[$k].Kinds += $Kind }
        $deps[$k].Files = @(@($deps[$k].Files) + @($Files) | Where-Object { $_ } | Sort-Object -Unique)
    }
    $byRowSha = @{}
    foreach ($e in $Entries) { $byRowSha[$e.Row.sha] = $e }

    foreach ($e in $Entries) {
        foreach ($t in (Resolve-AfterTargets $e.Row $rows)) {
            $on = $byRowSha[$t.sha]
            if ($on.Row.class -eq 'product') { AddDep $e $on 'after' @() }
        }
    }
    for ($i = 0; $i -lt $Entries.Count; $i++) {
        $x = $Entries[$i]
        if ($x.Row.class -ne 'product') { continue }
        $own = @($x.Files | Where-Object { -not (Test-ProcessPath $_) })
        if ($own.Count -eq 0) { continue }
        $conflicts = Get-TrialRevertConflicts $Dir $x.Sha $Rev
        if ($null -eq $conflicts) { $conflicts = @() }
        $claimed = @()
        for ($j = $i + 1; $j -lt $Entries.Count; $j++) {
            $y = $Entries[$j]
            $shared = @($y.Files | Where-Object { $own -contains $_ })
            if ($shared.Count -eq 0) { continue }
            $hard = @($shared | Where-Object { $conflicts -contains $_ })
            if ($hard.Count -gt 0) { AddDep $y $x 'conflict' $hard; $claimed += $hard }
            $soft = @($shared | Where-Object { $conflicts -notcontains $_ })
            if ($soft.Count -gt 0) { AddDep $y $x 'shared-file' $soft }
        }
        $orphan = @($conflicts | Where-Object { $claimed -notcontains $_ })
        if ($orphan.Count -gt 0) {
            $x.Row.problems += "trial revert conflicts in $($orphan -join ', '), changed by no later row of the range (a direct commit?)"
        }
    }
    foreach ($d in $deps.Values) {
        $on = $d.On.Row
        $d.Entry.Row.dependsOn += [pscustomobject]@{
            sha = $on.sha; ticket = $on.ticket; med = $on.med; kinds = @($d.Kinds); files = @($d.Files)
        }
    }
    foreach ($e in $Entries) { $e.Row.dependsOn = @($e.Row.dependsOn | Sort-Object sha) }
}

function Set-RowRelease {
    # Stage 5: the closure of rule P4. `release` of each row: enters | waits | needs-decision, with `releaseReason`.
    param($Rows)
    $rank = @{ 'enters' = 0; 'needs-decision' = 1; 'waits' = 2 }
    $bySha = @{}
    foreach ($r in $Rows) { $bySha[$r.sha] = $r }
    foreach ($r in $Rows) {
        if ($r.class -ne 'product') { $r.release = 'enters'; $r.releaseReason = 'infrastructure (rule P3)' }
        elseif ($r.verdict -eq 'accepted') { $r.release = 'enters'; $r.releaseReason = 'accepted' }
        else { $r.release = 'waits'; $r.releaseReason = "verdict $($r.verdict)" }
    }
    $changed = $true
    while ($changed) {
        $changed = $false
        foreach ($r in $Rows) {
            if ($r.release -eq 'waits') { continue }
            $worst = 'enters'
            $why = @()
            foreach ($d in $r.dependsOn) {
                $on = $bySha[$d.sha]
                if (-not $on -or $on.release -eq 'enters') { continue }
                $name = @($on.ticket, $on.med, $on.sha | Where-Object { $_ })[0]
                if ($d.kinds -contains 'conflict' -and $on.release -eq 'waits') {
                    $s = 'waits'; $why += "the revert of $name ($($on.release)) conflicts in $(@($d.files | Where-Object { $_ }) -join ', ')"
                }
                elseif ($d.kinds -contains 'after') {
                    $s = 'needs-decision'; $why += "after $name ($($on.release)): wait, or the user accepts both"
                }
                elseif ($d.kinds -contains 'conflict') {
                    $s = 'needs-decision'; $why += "conflict with $name, which needs a decision"
                }
                else {
                    $s = 'needs-decision'; $why += "shares $($d.files -join ', ') with $name ($($on.release)): possible semantic dependency, wait or the user accepts both"
                }
                if ($rank[$s] -gt $rank[$worst]) { $worst = $s }
            }
            if ($rank[$worst] -gt $rank[$r.release]) {
                $base = $(if ($r.class -eq 'product') { 'accepted' } else { 'infrastructure (rule P3)' })
                $r.release = $worst
                $r.releaseReason = "$base, but " + ($why -join '; ')
                $changed = $true
            }
            elseif ($r.release -ne 'enters' -and $rank[$worst] -eq $rank[$r.release]) {
                $base = $(if ($r.class -eq 'product') { 'accepted' } else { 'infrastructure (rule P3)' })
                $r.releaseReason = "$base, but " + ($why -join '; ')
            }
        }
    }
}

function Get-ReleaseManifest {
    # The script's work. Returns the manifest object; throws on a usage error.
    param([string]$Dir, [string]$FromRef, [string]$ToRef, [bool]$Lookup)
    $top = Invoke-Git $Dir @('rev-parse', '--show-toplevel')
    if ($top.Code -ne 0) { throw "'$Dir' is not a git repository" }
    $Dir = $top.Out[0].Trim()
    $toRes = Invoke-Git $Dir @('rev-parse', '--verify', '--quiet', "$ToRef^{commit}")
    if ($toRes.Code -ne 0) { throw "-To '$ToRef' is not a commit" }
    $toSha = $toRes.Out[0].Trim()
    if (-not $FromRef) {
        $d = Invoke-Git $Dir @('describe', '--tags', '--abbrev=0', '--match', 'v*', $toSha)
        if ($d.Code -ne 0) { throw "no 'v*' tag is reachable from '$ToRef'; give -From" }
        $FromRef = $d.Out[0].Trim()
    }
    $fromRes = Invoke-Git $Dir @('rev-parse', '--verify', '--quiet', "$FromRef^{commit}")
    if ($fromRes.Code -ne 0) { throw "-From '$FromRef' is not a commit" }
    $fromSha = $fromRes.Out[0].Trim()

    $commits = Get-RangeCommits $Dir "$fromSha..$toSha"
    $verdictMap = Get-AcceptanceVerdicts $Dir $toSha
    $rows = @()
    $entries = @()
    foreach ($c in $commits) {
        $productFiles = @($c.Files | Where-Object { Test-ProductPath $_ })
        if (-not $c.IsMerge -and $productFiles.Count -eq 0) { continue }
        $row = [pscustomobject]@{
            sha = $c.Sha.Substring(0, 7); kind = $(if ($c.IsMerge) { 'merge' } else { 'direct' })
            class = $(if ($productFiles.Count -gt 0) { 'product' } else { 'infrastructure' })
            productFiles = $productFiles; subject = $c.Subject
            ticket = ''; ticketPath = ''; med = ''; title = ''; ticketSource = ''
            verdict = ''; verdictSource = ''; problems = @()
            after = @(); dependsOn = @(); release = ''; releaseReason = ''
        }
        if ($c.IsMerge) { Resolve-RowTicket $Dir $row $c $Lookup }
        else { $row.problems += 'product change committed straight on the line, not through a ticket merge' }
        Set-RowVerdict $row $verdictMap
        $rows += $row
        $entries += @{ Row = $row; Sha = $c.Sha; Files = @($c.Files) }
    }
    [array]::Reverse($entries)
    Add-RowDependencies $Dir $entries $toSha
    Set-RowRelease $rows
    $product = @($rows | Where-Object { $_.class -eq 'product' })
    $notAccepted = @($product | Where-Object { $_.verdict -ne 'accepted' })
    return [pscustomobject]@{
        from = $FromRef; fromSha = $fromSha; to = $ToRef; toSha = $toSha
        rows = $rows
        summary = [pscustomobject]@{
            merges = @($rows | Where-Object { $_.kind -eq 'merge' }).Count
            product = $product.Count
            productNotAccepted = $notAccepted.Count
            allProductAccepted = ($notAccepted.Count -eq 0)
            enters = @($rows | Where-Object { $_.release -eq 'enters' }).Count
            waits = @($rows | Where-Object { $_.release -eq 'waits' }).Count
            needsDecision = @($rows | Where-Object { $_.release -eq 'needs-decision' }).Count
        }
    }
}

function Write-Manifest {
    param($Manifest, [bool]$AsJson)
    if ($AsJson) { $Manifest | ConvertTo-Json -Depth 6; return }
    $Manifest.rows | Format-Table -AutoSize -Wrap @(
        'sha', 'kind', 'class', 'ticket', 'med', 'verdict', 'release',
        @{ Label = 'depends on'; Expression = { @($_.dependsOn | ForEach-Object { "$(@($_.ticket, $_.sha | Where-Object { $_ })[0]) ($($_.kinds -join '+'))" }) -join ', ' } },
        @{ Label = 'subject'; Expression = { $_.subject } }
    ) | Out-String -Width 260 | Write-Host
    foreach ($r in $Manifest.rows) { foreach ($p in $r.problems) { Write-Host "NOTE $($r.sha): $p" } }
    foreach ($r in $Manifest.rows) { if ($r.release -ne 'enters') { Write-Host "RELEASE $($r.sha) $($r.release): $($r.releaseReason)" } }
    $s = $Manifest.summary
    Write-Host "RELEASE: $($s.enters) enter, $($s.waits) wait, $($s.needsDecision) need a decision"
    Write-Host "MANIFEST $($Manifest.from)..$($Manifest.to): $($s.merges) merge(s), $($s.product) product, $($s.productNotAccepted) product not accepted"
}

function Invoke-SelfTest {
    $root = Join-Path ([System.IO.Path]::GetTempPath()) ("release-manifest-selftest-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $repo = Join-Path $root 'repo'
    New-Item -ItemType Directory -Force -Path $repo | Out-Null
    $id = @('-c', 'user.name=selftest', '-c', 'user.email=selftest@example.invalid', '-c', 'commit.gpgsign=false')
    $script:clock = 1700000000

    function Step { param([string[]]$GitArgs)
        $env:GIT_COMMITTER_DATE = "$script:clock +0000"; $env:GIT_AUTHOR_DATE = $env:GIT_COMMITTER_DATE; $script:clock += 60
        $r = Invoke-Git $repo ($id + $GitArgs)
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
    function Branch { param([string]$Name) $null = Step @('checkout', '--quiet', '-b', $Name, 'master') }
    function MergeIn { param([string]$Name, [string]$Message)
        $null = Step @('checkout', '--quiet', 'master')
        $null = Step @('merge', '--no-ff', '--quiet', '-m', $Message, $Name)
    }
    function Check { param([string]$Case, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-Host "PASS $Case" } else { Write-Host "FAIL $Case $Detail"; $script:failures++ }
    }
    function RowOf { param($M, [string]$Subject) return @($M.rows | Where-Object { $_.subject -eq $Subject })[0] }

    # Stub lookup: the rows tickets.py would give for this scratch tree.
    $script:TicketFinder = {
        param([string]$Dir, [string]$Folder, [string]$Ref)
        $sf = 'C:\scratch\_bmad-output\i\tickets\epic-y\tickets\story.md'
        $t = @{
            '_bmad-output/backlog|story-a.md' = @{ epic = 'backlog'; ref = '1'; tracker_id = 'MED-1'; title = 'Feature A' }
            '_bmad-output/i/tickets/epic-y/tickets|story-other.md' = @{ epic = 'epic-y'; ref = '9'; tracker_id = 'MED-9'; title = 'Other'; story_file = $sf }
            '_bmad-output/i/tickets/epic-y/tickets|story-e.md' = @{ epic = 'epic-y'; ref = '3.5'; tracker_id = 'MED-5'; title = 'Feature E'; story_file = $sf }
            '|3.2' = @{ epic = 'epic-y'; ref = '3.2'; tracker_id = 'MED-2'; title = 'Tests B'; story_file = $sf }
            '|3.3' = @{ epic = 'epic-y'; ref = '3.3'; tracker_id = 'MED-33'; title = 'Feature C'; story_file = $sf }
            'initiative-x|3.3' = @{ epic = 'epic-y'; ref = '3.3'; tracker_id = 'MED-33'; title = 'Feature C'; after = @(1) }
            # The dependency repository: backlog tickets 11-18.
            'backlog|11' = @{ epic = 'backlog'; ref = '11'; tracker_id = 'MED-11'; title = 'P1' }
            'backlog|12' = @{ epic = 'backlog'; ref = '12'; tracker_id = 'MED-12'; title = 'P2' }
            'backlog|13' = @{ epic = 'backlog'; ref = '13'; tracker_id = 'MED-13'; title = 'P3' }
            'backlog|14' = @{ epic = 'backlog'; ref = '14'; tracker_id = 'MED-14'; title = 'P4'; after = @(11) }
            'backlog|15' = @{ epic = 'backlog'; ref = '15'; tracker_id = 'MED-15'; title = 'P5' }
            'backlog|16' = @{ epic = 'backlog'; ref = '16'; tracker_id = ''; title = 'P6' }
            'backlog|17' = @{ epic = 'backlog'; ref = '17'; tracker_id = 'MED-99'; title = 'P7'; after = @('backlog-16') }
            'backlog|18' = @{ epic = 'backlog'; ref = '18'; tracker_id = 'MED-18'; title = 'P8'; after = @(14) }
        }
        $v = $t["$Folder|$Ref"]
        if ($v) { return [pscustomobject]$v }
        return $null
    }

    try {
        $null = Step @('init', '--quiet', '-b', 'master')
        Put 'README.md' 'r'; Commit 'c0'
        $null = Step @('tag', 'v0.9.0')
        Branch 'ticket/old'; Put 'src/Old.cs' 'old'; Commit 'old'
        MergeIn 'ticket/old' 'Merge ticket/backlog-0: before the tag'
        $null = Step @('tag', 'v1.0.0')

        # A: product, no trailers, its plan in the diff, subject form `ticket/backlog-<n>: title`.
        Branch 'ticket/a'; Put 'src/A.cs' 'a'; Put '_bmad-output/backlog/story-a-plan.md' 'plan'; Commit 'a'
        Put 'README.md' 'r2'; $null = Step @('checkout', '--quiet', 'master'); Commit 'direct infra on master'
        $null = Step @('checkout', '--quiet', 'ticket/a')
        $null = Step @('merge', '--no-ff', '--quiet', '-m', "Merge branch 'master' into ticket/a", 'master')
        MergeIn 'ticket/a' 'Merge ticket/backlog-1: feature A'
        # B: tests only, subject form `ticket <ref>: title`, no plan, found by the subject ref.
        Branch 'ticket/b'; Put 'tests/BTests.cs' 'b'; Put 'web/page/b.test.ts' 'b'; Put 'web/page/fixtures/b.html' 'b'; Put 'src/X/tests/T.cs' 't'; Commit 'b'
        MergeIn 'ticket/b' 'Merge ticket 3.2: tests for B'
        # C: product with trailers.
        Branch 'ticket/c'; Put 'web/page/c.ts' 'c'; Commit 'c'
        $null = Step @('checkout', '--quiet', 'master')
        $null = Step @('merge', '--no-ff', '--quiet', '-m', "Merge ticket 3.3: feature C`n`nTicket: initiative-x/epic-y/3.3`nTracker: MED-3", 'ticket/c')
        # D: product, subject with no title, nothing found.
        Branch 'ticket/d'; Put 'src/D.cs' 'd'; Commit 'd'
        MergeIn 'ticket/d' 'Merge ticket/2.1'
        # E: product, two plans in the diff, the subject ref picks one; MED-5 has no verdict row.
        Branch 'ticket/e'; Put 'src/E.cs' 'e'
        Put '_bmad-output/i/tickets/epic-y/tickets/story-e-plan.md' 'p'; Put '_bmad-output/i/tickets/epic-y/tickets/story-other-plan.md' 'p'; Commit 'e'
        MergeIn 'ticket/e' 'Merge ticket 3.5: feature E'
        # Doc merge: infrastructure, no ticket.
        Branch 'doc/x'; Put '_bmad-output/notes.md' 'n'; Commit 'doc'
        MergeIn 'doc/x' 'Merge doc/x: notes'
        # Direct product commit on the line.
        Put 'src/Direct.cs' 'x'; Commit 'direct product'
        $beforeVerdicts = ((Invoke-Git $repo @('rev-parse', 'HEAD')).Out -join '').Trim()
        # Verdicts: an older plan rejects MED-1, a newer one accepts it; MED-3 rejected; MED-2 accepted.
        $head = "| Tracker | Ticket | Werdykt | Podstawa |`n|---|---|---|---|"
        Put '_bmad-output/backlog/old-acceptance.md' "# Old`n`n## Werdykty`n`n$head`n| MED-1 | backlog/backlog-1 | rejected | Q1 |`n| MED-3 | initiative-x/epic-y/3.3 | rejected | S2 |"
        Commit 'old acceptance'
        Put '_bmad-output/backlog/new-acceptance.md' "# New`n`n## Werdykty`n`n$head`n| ``MED-1`` | backlog/backlog-1 | accepted | Q1 |`n| MED-2 | i/epic-y/3.2 | **accepted** | S1 |`n`n## Next`n`n| MED-5 | i/epic-y/3.5 | accepted | S9 |"
        Commit 'new acceptance'

        $script:FindCache = @{}
        $m = Get-ReleaseManifest $repo '' 'HEAD' $true
        Check 'default -From is the last v* tag' ($m.from -eq 'v1.0.0') "from=$($m.from)"
        Check 'merge before the tag is not a row' ($null -eq (RowOf $m 'Merge ticket/backlog-0: before the tag'))
        Check 'inner merge of master is not a row' ($null -eq (RowOf $m "Merge branch 'master' into ticket/a"))
        Check 'direct commit without product files is not a row' ($null -eq (RowOf $m 'direct infra on master'))
        $a = RowOf $m 'Merge ticket/backlog-1: feature A'
        Check 'A is product' ($a.class -eq 'product')
        Check 'A ticket from its plan' ($a.ticketSource -eq 'plan' -and $a.ticket -eq 'backlog-1' -and $a.med -eq 'MED-1') "$($a.ticketSource) $($a.ticket) $($a.med)"
        Check 'A newest verdict wins' ($a.verdict -eq 'accepted' -and $a.verdictSource -like '*new-acceptance.md') "$($a.verdict) $($a.verdictSource)"
        $b = RowOf $m 'Merge ticket 3.2: tests for B'
        Check 'B tests and fixtures are infrastructure' ($b.class -eq 'infrastructure') "$($b.class) $($b.productFiles -join ',')"
        Check 'B ticket from the subject ref' ($b.ticket -eq '3.2' -and $b.med -eq 'MED-2') "$($b.ticket) $($b.med)"
        Check 'B infrastructure keeps a found verdict' ($b.verdict -eq 'accepted')
        $c = RowOf $m 'Merge ticket 3.3: feature C'
        Check 'C trailers win' ($c.ticketSource -eq 'trailer' -and $c.ticketPath -eq 'initiative-x/epic-y/3.3' -and $c.med -eq 'MED-3') "$($c.ticketSource) $($c.ticketPath) $($c.med)"
        Check 'C rejected' ($c.verdict -eq 'rejected')
        $d = RowOf $m 'Merge ticket/2.1'
        Check 'D ref from a subject with no title' ($d.ticket -eq '2.1' -and $d.class -eq 'product')
        Check 'D no ticket found is not-tested with a problem' ($d.verdict -eq 'not-tested' -and $d.med -eq '' -and $d.problems.Count -gt 0)
        $e = RowOf $m 'Merge ticket 3.5: feature E'
        Check 'E subject ref picks one of two plans' ($e.med -eq 'MED-5' -and $e.ticketSource -eq 'plan') "$($e.med) $($e.ticketSource)"
        Check 'E row outside the Werdykty section is ignored' ($e.verdict -eq 'not-tested')
        $x = RowOf $m 'Merge doc/x: notes'
        Check 'doc merge is infrastructure with no ticket' ($x.class -eq 'infrastructure' -and $x.ticket -eq '' -and $x.verdict -eq 'not-required')
        $direct = RowOf $m 'direct product'
        Check 'direct product commit is a row' ($direct.kind -eq 'direct' -and $direct.class -eq 'product' -and $direct.verdict -eq 'not-tested')
        Check 'summary counts' ($m.summary.merges -eq 6 -and $m.summary.product -eq 5 -and $m.summary.productNotAccepted -eq 4 -and -not $m.summary.allProductAccepted) ($m.summary | ConvertTo-Json -Compress)
        $round = (Write-Manifest $m $true | Out-String) | ConvertFrom-Json
        Check 'JSON round trip' ($round.rows.Count -eq $m.rows.Count -and $round.summary.product -eq 5)

        $script:FindCache = @{}
        $m2 = Get-ReleaseManifest $repo 'v1.0.0' $beforeVerdicts $true
        Check 'no Werdykty table: product is not-tested' (@($m2.rows | Where-Object { $_.class -eq 'product' -and $_.verdict -ne 'not-tested' }).Count -eq 0)

        $script:FindCache = @{}
        $m3 = Get-ReleaseManifest $repo '' 'HEAD' $false
        $a3 = RowOf $m3 'Merge ticket/backlog-1: feature A'
        Check 'no lookup: subject ref only, no MED-n' ($a3.ticket -eq 'backlog-1' -and $a3.med -eq '' -and $a3.verdict -eq 'not-tested')
        Check 'no lookup: trailer MED-n still read' ((RowOf $m3 'Merge ticket 3.3: feature C').med -eq 'MED-3')

        $bad = $false; try { $null = Get-ReleaseManifest $repo 'no-such-tag' 'HEAD' $false } catch { $bad = $true }
        Check 'unknown -From is an error' $bad
        $m4 = Get-ReleaseManifest $repo '' 'v1.0.0' $false
        Check 'tagged -To gives an empty manifest' ($m4.from -eq 'v1.0.0' -and @($m4.rows).Count -eq 0)
        $null = Step @('checkout', '--quiet', '--orphan', 'lonely'); Commit 'no tag here'
        $bad = $false; try { $null = Get-ReleaseManifest $repo '' 'lonely' $false } catch { $bad = "$_" -match 'no .v\*. tag' }
        Check 'no reachable tag is an error' $bad
        Check 'release: accepted product enters, rejected waits, doc enters' ($a.release -eq 'enters' -and $c.release -eq 'waits' -and $d.release -eq 'waits' -and $x.release -eq 'enters') "$($a.release) $($c.release) $($d.release) $($x.release)"
        Check 'subject ref of a branch name drops the slug' ((Get-SubjectRef 'Merge ticket/backlog-32-moonlight-host: title') -eq 'backlog-32' -and (Get-SubjectRef 'Merge ticket/3.12-kroki-i-mapa') -eq '3.12' -and (Get-SubjectRef 'Merge ticket 3.10: x') -eq '3.10')
        Check 'docs/ is a process path and not product, like cut-release' ((Test-ProcessPath 'docs/release.md') -and (Test-ProcessPath '_bmad-output/x.md') -and -not (Test-ProcessPath 'tools/x.ps1') -and -not (Test-ProcessPath 'src/docs/x.cs') -and -not (Test-ProductPath 'docs/release.md'))
        Check 'ticket path from a lookup hit has the trailer form' ($e.ticketPath -eq 'i/epic-y/3.5' -and $a.ticketPath -eq 'backlog/backlog-1') "$($e.ticketPath) $($a.ticketPath)"

        # Dependencies and closure (rule P4), in a second scratch repository.
        $repo = Join-Path $root 'deps'
        New-Item -ItemType Directory -Force -Path $repo | Out-Null
        $lines = { param([string]$P, [int]$N, [hashtable]$Set) (1..$N | ForEach-Object { if ($Set.ContainsKey($_)) { $Set[$_] } else { "$P$_" } }) -join "`n" }
        $null = Step @('init', '--quiet', '-b', 'master')
        Put 'src/Shared.cs' (& $lines 'L' 20 @{}); Put 'src/Big.cs' (& $lines 'B' 30 @{}); Put 'tests/SharedTests.cs' (& $lines 'T' 10 @{})
        Put '_bmad-output/backlog/build-metrics.jsonl' 'm0'; Put 'docs/notes.md' 'd0'; Commit 'base'
        $null = Step @('tag', 'v1.0.0')
        # P1 (not accepted): Shared line 5, Big line 2, a test line, process files (one under docs/).
        Branch 'ticket/p1'; Put 'src/Shared.cs' (& $lines 'L' 20 @{ 5 = 'p1' }); Put 'src/Big.cs' (& $lines 'B' 30 @{ 2 = 'p1' })
        Put 'tests/SharedTests.cs' (& $lines 'T' 10 @{ 3 = 'p1' }); Put '_bmad-output/backlog/build-metrics.jsonl' "m0`np1"; Put 'docs/notes.md' 'p1'; Commit 'p1'
        MergeIn 'ticket/p1' 'Merge ticket/backlog-11-p-one-slug: P1'
        # P2 (accepted): the same line of Shared (conflict with P1), and a new file.
        Branch 'ticket/p2'; Put 'src/Shared.cs' (& $lines 'L' 20 @{ 5 = 'p2' }); Put 'src/Two.cs' (& $lines 'W' 5 @{}); Commit 'p2'
        MergeIn 'ticket/p2' 'Merge ticket/backlog-12: P2'
        # P3 (accepted): Big far from P1's line (shared file, the revert applies).
        Branch 'ticket/p3'; Put 'src/Big.cs' (& $lines 'B' 30 @{ 2 = 'p1'; 25 = 'p3' }); Commit 'p3'
        MergeIn 'ticket/p3' 'Merge ticket/backlog-13: P3'
        # P4 (accepted): after 11 in the tree; shares only process files with P1 (its docs/ line conflicts).
        Branch 'ticket/p4'; Put 'src/Four.cs' 'four'; Put '_bmad-output/backlog/build-metrics.jsonl' "m0`np1`np4"; Put 'docs/notes.md' 'p4'; Commit 'p4'
        MergeIn 'ticket/p4' 'Merge ticket/backlog-14: P4'
        # P5 (accepted): changes P2's new file (conflict with P2, which waits).
        Branch 'ticket/p5'; Put 'src/Two.cs' (& $lines 'W' 5 @{ 1 = 'p5' }); Commit 'p5'
        MergeIn 'ticket/p5' 'Merge ticket/backlog-15: P5'
        # P6 (accepted, no MED-n: the verdict joins by the ticket path); no dependency.
        Branch 'ticket/p6'; Put 'src/Six.cs' 'six'; Commit 'p6'
        MergeIn 'ticket/p6' 'Merge ticket/backlog-16: P6'
        # P7 (accepted): backlog trailers, after backlog-16 (which enters).
        Branch 'ticket/p7'; Put 'src/Seven.cs' 'seven'; Commit 'p7'
        $null = Step @('checkout', '--quiet', 'master')
        $null = Step @('merge', '--no-ff', '--quiet', '-m', "Merge ticket/backlog-17-p-seven: P7`n`nTicket: backlog/backlog-17`nTracker: MED-17", 'ticket/p7')
        # P8 (accepted): after 14 (which needs a decision).
        Branch 'ticket/p8'; Put 'src/Eight.cs' 'eight'; Commit 'p8'
        MergeIn 'ticket/p8' 'Merge ticket/backlog-18: P8'
        # I1 (infrastructure): P1's test line (conflict with P1, which waits).
        Branch 'doc/i1'; Put 'tests/SharedTests.cs' (& $lines 'T' 10 @{ 3 = 'i1' }); Commit 'i1'
        MergeIn 'doc/i1' 'Merge doc/i1: test change'
        $first = "## Werdykty`n`n$head`n| MED-12 | backlog/backlog-12 | rejected | first pass |`n| MED-19 | backlog/backlog-19 | accepted | first pass |"
        $last = "## Werdykty`n`n$head`n| MED-11 | backlog/backlog-11 | not-tested | - |`n| MED-12 | backlog/backlog-12 | accepted | Q2 |`n| MED-13 | backlog/backlog-13 | accepted | Q3 |`n| MED-14 | backlog/backlog-14 | accepted | Q4 |`n| MED-15 | backlog/backlog-15 | accepted | Q5 |`n| - | backlog/backlog-16 | accepted | Q6 |`n| MED-17 | backlog/backlog-17 | accepted | Q7 |`n| MED-18 | backlog/backlog-18 | accepted | Q8 |"
        Put '_bmad-output/backlog/acceptance.md' "# Acceptance`n`n$first`n`n## Results`n`n| # | Result |`n|---|---|`n`n$last"
        Commit 'acceptance'

        $script:FindCache = @{}
        $vm = Get-AcceptanceVerdicts $repo 'HEAD'
        Check 'verdicts: only the last Werdykty section of a file counts' ($vm['MED-12'].verdict -eq 'accepted' -and -not $vm.ContainsKey('MED-19')) "$($vm['MED-12'].verdict) $($vm.ContainsKey('MED-19'))"
        $md = Get-ReleaseManifest $repo '' 'HEAD' $true
        $p = @{}
        foreach ($n in 1..8) { $p[$n] = @($md.rows | Where-Object { $_.subject -like "*: P$n" })[0] }
        $i1 = RowOf $md 'Merge doc/i1: test change'
        function DepOn { param($Row, $On) return @($Row.dependsOn | Where-Object { $_.sha -eq $On.sha })[0] }
        Check 'deps: subject ref with a slug finds the backlog ticket' ($p[1].ticket -eq 'backlog-11' -and $p[1].med -eq 'MED-11' -and $p[1].ticketPath -eq 'backlog/backlog-11') "$($p[1].ticket) $($p[1].med) $($p[1].ticketPath)"
        Check 'deps: backlog trailer gives the ticket path and keeps its MED-n' ($p[7].ticketPath -eq 'backlog/backlog-17' -and $p[7].ticket -eq 'backlog-17' -and $p[7].med -eq 'MED-17' -and $p[7].verdict -eq 'accepted') "$($p[7].ticketPath) $($p[7].med) $($p[7].verdict)"
        Check 'deps: verdict joins by the ticket path when there is no MED-n' ($p[6].med -eq '' -and $p[6].verdict -eq 'accepted') "$($p[6].med) $($p[6].verdict)"
        Check 'deps: not accepted waits' ($p[1].release -eq 'waits' -and $p[1].releaseReason -eq 'verdict not-tested') "$($p[1].release) $($p[1].releaseReason)"
        $d2 = DepOn $p[2] $p[1]
        Check 'deps: trial revert conflict is a dependency' ($d2 -and $d2.kinds -contains 'conflict' -and $d2.files -contains 'src/Shared.cs') ($d2 | ConvertTo-Json -Compress)
        Check 'deps: conflict on a waiting row waits' ($p[2].release -eq 'waits' -and $p[2].releaseReason -like '*conflicts in src/Shared.cs*') "$($p[2].release) $($p[2].releaseReason)"
        $d3 = DepOn $p[3] $p[1]
        Check 'deps: shared file with a clean revert' ($d3 -and @($d3.kinds) -join ',' -eq 'shared-file' -and $d3.files -contains 'src/Big.cs') ($d3 | ConvertTo-Json -Compress)
        Check 'deps: shared file on a waiting row needs a decision' ($p[3].release -eq 'needs-decision') "$($p[3].release) $($p[3].releaseReason)"
        $d4 = DepOn $p[4] $p[1]
        Check 'deps: after from the tree, process files (also docs/) ignored' ($d4 -and @($d4.kinds) -join ',' -eq 'after' -and @($d4.files).Count -eq 0 -and @($p[4].dependsOn).Count -eq 1) ($p[4].dependsOn | ConvertTo-Json -Compress -Depth 4)
        Check 'deps: after on a waiting row needs a decision' ($p[4].release -eq 'needs-decision' -and $p[4].releaseReason -like '*after backlog-11*') "$($p[4].release) $($p[4].releaseReason)"
        $d5 = DepOn $p[5] $p[2]
        Check 'deps: closure is transitive (P5 conflicts with P2, which waits on P1)' ($d5 -and $d5.kinds -contains 'conflict' -and $p[5].release -eq 'waits') "$($p[5].release) $($p[5].releaseReason)"
        Check 'deps: no dependency enters' ($p[6].release -eq 'enters' -and @($p[6].dependsOn).Count -eq 0)
        Check 'deps: after on a row that enters enters' ($p[7].release -eq 'enters' -and (DepOn $p[7] $p[6]).kinds -contains 'after') "$($p[7].release)"
        Check 'deps: after on a row that needs a decision needs a decision' ($p[8].release -eq 'needs-decision' -and $p[8].releaseReason -like '*backlog-14 (needs-decision)*') "$($p[8].release) $($p[8].releaseReason)"
        Check 'deps: infrastructure that conflicts with a waiting row waits' ($i1.class -eq 'infrastructure' -and $i1.release -eq 'waits' -and (DepOn $i1 $p[1]).kinds -contains 'conflict') "$($i1.class) $($i1.release)"
        Check 'deps: summary counts' ($md.summary.enters -eq 2 -and $md.summary.waits -eq 4 -and $md.summary.needsDecision -eq 3) ($md.summary | ConvertTo-Json -Compress)
        $status = (Invoke-Git $repo @('status', '--porcelain')).Out -join ''
        Check 'deps: the trial revert leaves the working tree clean' ($status -eq '') $status
        $jr = (Write-Manifest $md $true | Out-String) | ConvertFrom-Json
        Check 'deps: JSON has release fields and dependency lists' (@($jr.rows | Where-Object { $_.release -eq 'needs-decision' }).Count -eq 3 -and @(@($jr.rows | Where-Object { $_.subject -like '*: P2' })[0].dependsOn).Count -ge 1)
        $text = (Write-Manifest $md $false 6>&1 | Out-String)
        Check 'deps: table output ends with the MANIFEST line' ($text.Trim() -match 'RELEASE: 2 enter, 4 wait, 3 need a decision\s+MANIFEST v1\.0\.0\.\.HEAD: 9 merge\(s\), 8 product, 1 product not accepted$') $text
    }
    catch {
        Write-Host "FAIL setup: $_"
        $script:failures++
    }
    finally {
        Remove-Item Env:GIT_COMMITTER_DATE, Env:GIT_AUTHOR_DATE -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    }

    if ($script:failures -eq 0) { Write-Host 'SELFTEST PASS'; return 0 }
    Write-Host "SELFTEST FAIL: $script:failures case(s)"
    return 1
}

$oldEncoding = [Console]::OutputEncoding
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
try {
    if ($SelfTest) {
        $script:failures = 0
        exit (Invoke-SelfTest)
    }
    $script:FindCache = @{}
    $script:TicketFinder = ${function:Invoke-TicketFind}
    try { $manifest = Get-ReleaseManifest $Repo $From $To (-not $NoTicketLookup) }
    catch { Write-Host "MANIFEST ERROR: $_"; exit 2 }
    Write-Manifest $manifest $Json.IsPresent
    exit 0
}
finally {
    [Console]::OutputEncoding = $oldEncoding
}
