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
      3. the ref in the merge subject (`Merge ticket <ref>: ...`, `Merge ticket/<ref>: ...`, `Merge ticket/<ref>`), looked up with
         `tickets.py find <ref>` (`find backlog <n>` for `backlog-<n>`). This finds the ticket of the active initiative only, so
         the row's source is `subject` and a ref of an earlier initiative can resolve to the wrong ticket.
      Other merges (`Merge doc/...`) have no ticket.
    - verdict: from the `## Werdykty` tables of the acceptance plans (rule P2) committed at -To: any `.md` file under
      `_bmad-output/` with that heading. A table row with a `MED-n` cell and an `accepted`, `rejected` or `not-tested` cell gives
      that MED-n its verdict. When several plans name one MED-n, the plan with the newest commit wins. A product row with no
      verdict (no table, no row, or no MED-n) is `not-tested`; an infrastructure row with none is `not-required`.

    Commits made straight on the first-parent line (not merges) that change product files are rows of kind `direct`, class
    `product`, with no ticket: they need a look before a release.

    The ticket lookup reads the working tree of -Repo, not -To. The verdicts and the diffs read -To.

    Output: a table, then `MANIFEST <from>..<to>: <n> merge(s), <p> product, <k> product not accepted`. With -Json, one JSON
    object: `from`, `to`, `rows`, `summary`, `problems`. The stages that build a row are separate functions, so the next
    requests (dependencies between rows, the closure of rule P4) add a stage that reads `rows` and adds fields.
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
    param([string]$Subject)
    if ($Subject -match '^Merge ticket[ /]([A-Za-z0-9][A-Za-z0-9.\-]*?)(:|\s|$)') { return $Matches[1] }
    return ''
}

function ConvertTo-RefKey {
    # One form for comparing refs: `backlog-31` and a backlog row's `31` both become `backlog-31`.
    param([string]$Ref, [string]$Epic)
    if ($Epic -eq 'backlog' -and $Ref -match '^\d+$') { return "backlog-$Ref" }
    return $Ref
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
        if (-not $Row.med -and $Lookup -and $Row.ticket) {
            $hit = Find-Ticket $Dir '' $Row.ticket
            if ($hit) { $Row.med = "$($hit.tracker_id)" }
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
    $Row.ticketPath = "$($pick.epic)/$($pick.ref)"
    $Row.med = "$($pick.tracker_id)"
    $Row.title = "$($pick.title)"
}

function Get-AcceptanceVerdicts {
    # Stage 3 input: MED-n -> @{ verdict; source; time } from the `## Werdykty` tables committed at the revision.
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
        foreach ($line in $show.Out) {
            if ($line -match '^##\s+Werdykty\s*$') { $inTable = $true; continue }
            if (-not $inTable) { continue }
            if ($line -match '^#{1,2}\s') { break }
            if ($line -notmatch '^\s*\|') { continue }
            $cells = @($line.Trim().Trim('|') -split '\|' | ForEach-Object { $_.Trim().Trim('`', '*').Trim() })
            $med = @($cells | Where-Object { $_ -match '^MED-\d+$' })[0]
            $verdict = @($cells | Where-Object { $script:Verdicts -contains $_.ToLowerInvariant() })[0]
            if (-not $med -or -not $verdict) { continue }
            $old = $map[$med]
            if (-not $old -or $time -gt $old.time) {
                $map[$med] = @{ verdict = $verdict.ToLowerInvariant(); source = $path; time = $time }
            }
        }
    }
    return $map
}

function Set-RowVerdict {
    # Stage 3: the verdict of one row. A product row with none is `not-tested`; an infrastructure row with none is `not-required`.
    param($Row, [hashtable]$VerdictMap)
    $v = $null
    if ($Row.med) { $v = $VerdictMap[$Row.med] }
    if ($v) { $Row.verdict = $v.verdict; $Row.verdictSource = $v.source; return }
    if ($Row.class -eq 'product') {
        $Row.verdict = 'not-tested'
        if ($Row.med) { $Row.problems += "no row for $($Row.med) in a '## Werdykty' table" }
        else { $Row.problems += 'product merge with no MED-n, so no verdict' }
    }
    else { $Row.verdict = 'not-required' }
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
    foreach ($c in $commits) {
        $productFiles = @($c.Files | Where-Object { Test-ProductPath $_ })
        if (-not $c.IsMerge -and $productFiles.Count -eq 0) { continue }
        $row = [pscustomobject]@{
            sha = $c.Sha.Substring(0, 7); kind = $(if ($c.IsMerge) { 'merge' } else { 'direct' })
            class = $(if ($productFiles.Count -gt 0) { 'product' } else { 'infrastructure' })
            productFiles = $productFiles; subject = $c.Subject
            ticket = ''; ticketPath = ''; med = ''; title = ''; ticketSource = ''
            verdict = ''; verdictSource = ''; problems = @()
        }
        if ($c.IsMerge) { Resolve-RowTicket $Dir $row $c $Lookup }
        else { $row.problems += 'product change committed straight on the line, not through a ticket merge' }
        Set-RowVerdict $row $verdictMap
        $rows += $row
    }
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
        }
    }
}

function Write-Manifest {
    param($Manifest, [bool]$AsJson)
    if ($AsJson) { $Manifest | ConvertTo-Json -Depth 6; return }
    $Manifest.rows | Format-Table -AutoSize -Wrap @(
        'sha', 'kind', 'class', 'ticket', 'med', 'verdict', @{ Label = 'subject'; Expression = { $_.subject } }
    ) | Out-String -Width 220 | Write-Host
    foreach ($r in $Manifest.rows) { foreach ($p in $r.problems) { Write-Host "NOTE $($r.sha): $p" } }
    $s = $Manifest.summary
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
        $t = @{
            '_bmad-output/backlog|story-a.md' = @{ epic = 'backlog'; ref = '1'; tracker_id = 'MED-1'; title = 'Feature A' }
            '_bmad-output/i/tickets/epic-y/tickets|story-other.md' = @{ epic = 'epic-y'; ref = '9'; tracker_id = 'MED-9'; title = 'Other' }
            '_bmad-output/i/tickets/epic-y/tickets|story-e.md' = @{ epic = 'epic-y'; ref = '3.5'; tracker_id = 'MED-5'; title = 'Feature E' }
            '|3.2' = @{ epic = 'epic-y'; ref = '3.2'; tracker_id = 'MED-2'; title = 'Tests B' }
            '|3.3' = @{ epic = 'epic-y'; ref = '3.3'; tracker_id = 'MED-33'; title = 'Feature C' }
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
        Put '_bmad-output/backlog/old-acceptance.md' "# Old`n`n## Werdykty`n`n| MED | Werdykt |`n|---|---|`n| MED-1 | rejected |`n| MED-3 | rejected |"
        Commit 'old acceptance'
        Put '_bmad-output/backlog/new-acceptance.md' "# New`n`n## Werdykty`n`n| Ticket | MED | Werdykt |`n|---|---|---|`n| backlog-1 | ``MED-1`` | accepted |`n| 3.2 | MED-2 | **accepted** |`n`n## Next`n`n| MED-5 | accepted |"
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
