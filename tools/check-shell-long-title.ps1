<#
.SYNOPSIS
    Story 7.21 check (R14, DESIGN.md, Stany kafelka): a 120-character content title stays in one line of the tile, cut by an ellipsis, with `, wstrzymane` visible and the same
    height as the tile with no title. The built Shell in Edge headless with a faked bridge. No app, no Netflix, a synthetic title.

.DESCRIPTION
    Windows PowerShell, no elevation. `web/shell/dist` goes out through a local HttpListener on `localhost`, because a module script does not load from file://. Edge runs headless with a
    temporary profile, deleted at the end. Over CDP the fake `window.chrome.webview` goes in before the page's scripts (so `index.html` and its CSP stay as built), the bridge answers `ready` with one
    snapshot, and `Runtime.evaluate` reads the layout. `Tile.test.tsx` only reads the rules in tokens.css; this one measures what they do. `tile__meta` of the two tiles must be the same height, `scrollWidth` of the
    title greater than its `clientWidth`, and the lead and tail spans inside `tile__line`.

    Evidence goes to `logs\shell-long-title-evidence-<ts>`: `long-title.png` and `measurements.jsonl`.
    Exit code: 0 = PASS, 1 = FAIL, including a Shell that was not built (`cd web; npm run build:shell`).

    Steps (AD-22): `$Steps` is `all`: the check has one measurement and no step of its own. The run prints one `STEP all PASS|FAIL` line (FAIL when the run has
    a problem, PASS when it has none), after the cleanup and before the empty line, the `Evidence:` line and the `VERDICT` line. The check has no exit code 2, so it
    has no COULD-NOT-RUN line. tools/coverage-map.json has an item for the step.

.PARAMETER SelfTest
    Scores recorded layouts with the same function as the live run, passing and failing ones, with no browser. Each case prints one `CASE PASS|FAIL <case>` line
    (Write-CaseResult). A last pair of cases runs this script as a child on a Shell folder that does not exist: the exit code 1 and the `VERDICT` line, and the
    `steps:` case, the one `STEP all FAIL` line before the `VERDICT` line (AD-22). The child starts no Edge.

.PARAMETER ShellDir
    The built Shell. Another folder proves the check can fail, on a copy with the rules taken out.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-shell-long-title.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-shell-long-title.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [string]$ShellDir = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$Edge = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe',
    [ValidateRange(5, 120)][int]$RenderSeconds = 20,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps of the live run (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('all')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

# Layout pixels at scale 1: a difference below this is rounding.
$ToleranceP = 0.5

function Get-LayoutProblems {
    # Pure, so -SelfTest runs it with no browser. The titled and the untitled tile as read from the DOM.
    param([object]$Layout)
    $found = New-Object System.Collections.Generic.List[string]
    if ($Layout.tiles -ne 2) { $found.Add("tiles: $($Layout.tiles), expected 2"); return $found.ToArray() }
    $titled = $Layout.titled
    $plain = $Layout.untitled
    if ([math]::Abs($titled.metaHeight - $plain.metaHeight) -gt $ToleranceP) { $found.Add("tile__meta height: $($titled.metaHeight) with the title, $($plain.metaHeight) without") }
    if ([math]::Abs($titled.lineHeight - $plain.lineHeight) -gt $ToleranceP) { $found.Add("tile__line height: $($titled.lineHeight) with the title, $($plain.lineHeight) without") }
    if ($plain.spans -ne 0) { $found.Add('the untitled line has title spans') }
    if (-not ([string]$plain.text).EndsWith('wstrzymane') -or ([string]$plain.text).Contains(',')) { $found.Add("the untitled line: $($plain.text)") }
    if ($titled.spans -ne 3) { $found.Add("the titled line has $($titled.spans) spans, expected 3"); return $found.ToArray() }
    if ($titled.titleLength -ne 120) { $found.Add("the title has $($titled.titleLength) characters, expected 120") }
    if ($titled.scrollWidth -le $titled.clientWidth) { $found.Add("the title is not cut: scrollWidth $($titled.scrollWidth), clientWidth $($titled.clientWidth)") }
    if ($titled.clientWidth -le 0) { $found.Add('the title has no width') }
    if ($titled.overflow -cne 'ellipsis') { $found.Add("text-overflow of the title: $($titled.overflow)") }
    if ([string]$titled.tailText -cne ', wstrzymane') { $found.Add("the tail: $($titled.tailText)") }
    foreach ($name in @('lead', 'tail')) {
        $box = $titled.$name
        $line = $titled.line
        if ($box.width -le 0) { $found.Add("the $name has no width") }
        if ($box.left -lt ($line.left - $ToleranceP) -or $box.right -gt ($line.right + $ToleranceP) -or $box.top -lt ($line.top - $ToleranceP) -or $box.bottom -gt ($line.bottom + $ToleranceP)) { $found.Add("the $name is outside tile__line") }
    }
    return $found.ToArray()
}

function Invoke-SelfTest {
    $line = @{ left = 100.0; right = 600.0; top = 700.0; bottom = 734.0 }
    $good = {
        @{
            tiles = 2
            untitled = @{ metaHeight = 74.0; lineHeight = 34.0; spans = 0; text = 'W tle wstrzymane' }
            titled = @{
                metaHeight = 74.0; lineHeight = 34.0; spans = 3; titleLength = 120; scrollWidth = 1400; clientWidth = 270; overflow = 'ellipsis'; tailText = ', wstrzymane'; line = $line
                lead = @{ left = 122.0; right = 200.0; top = 700.0; bottom = 734.0; width = 78.0 }
                tail = @{ left = 470.0; right = 600.0; top = 700.0; bottom = 734.0; width = 130.0 }
            }
        }
    }
    $with = { param([scriptblock]$Change) $layout = & $good; & $Change $layout; $layout }
    $cases = @(
        @{ name = 'layout passes'; expect = 0; run = { Get-LayoutProblems -Layout (& $good) } },
        @{ name = 'rounding in the height'; expect = 0; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.metaHeight = 74.4 }) } },
        @{ name = 'a second line'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.metaHeight = 108.0 }) } },
        @{ name = 'a taller line alone'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.lineHeight = 68.0 }) } },
        @{ name = 'the title not cut'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.scrollWidth = 270 }) } },
        @{ name = 'cut with no ellipsis'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.overflow = 'clip' }) } },
        @{ name = 'a shorter title'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.titleLength = 40 }) } },
        @{ name = 'the tail past the line'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.tail.right = 900.0 }) } },
        @{ name = 'the tail below the line'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.tail.bottom = 768.0 }) } },
        @{ name = 'the tail squeezed to nothing'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.tail.width = 0.0 }) } },
        @{ name = 'the lead past the line'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.lead.left = 40.0 }) } },
        @{ name = 'other tail text'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.tailText = 'wstrzymane' }) } },
        @{ name = 'no title spans'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.titled.spans = 0 }) } },
        @{ name = 'title spans with no title'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.untitled.spans = 3 }) } },
        @{ name = 'a comma with no title'; expect = 1; run = { Get-LayoutProblems -Layout (& $with { param($l) $l.untitled.text = 'W tle , wstrzymane' }) } },
        @{ name = 'tiles missing'; expect = 1; run = { Get-LayoutProblems -Layout @{ tiles = 0 } } }
    )

    # Every case prints one CASE line (Write-CaseResult); one ledger for the run, so a case name cannot be printed twice.
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $failed = 0
    $total = 0
    foreach ($case in $cases) {
        $total++
        $problems = @(& $case.run)
        $ok = if ($case.expect -eq 0) { $problems.Count -eq 0 } else { $problems.Count -ge 1 }
        if (-not $ok) { $failed++; Write-CaseResult -Name $case.name -Result FAIL -Detail "[$($problems -join '; ')]" -Ledger $caseLedger }
        else { Write-CaseResult -Name $case.name -Result PASS -Ledger $caseLedger }
    }

    # AD-22: this script runs as a child of this edition on a Shell folder that does not exist. The child stops in its try, before the port and Edge,
    # so no browser starts. One run gives two cases: the exit code and the VERDICT line, and `steps:`, the one STEP line before the VERDICT line.
    $ErrorActionPreference = 'Continue'
    $edition = (Get-Process -Id $PID).Path
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-shell-long-title-selftest-' + [Guid]::NewGuid().ToString('N'))
    try {
        $name = 'no built Shell'
        $out = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -ShellDir (Join-Path $temp 'missing') -LogsDir (Join-Path $temp 'logs') -Edge (Join-Path $temp 'missing-edge.exe') 2>&1 | ForEach-Object { [string]$_ })
        $code = $LASTEXITCODE
        $verdicts = @($out | Where-Object { $_ -ceq 'VERDICT FAIL (1 problems)' })
        $problemLines = @($out | Where-Object { $_.StartsWith('  - no built Shell in ', [StringComparison]::Ordinal) })
        $total++
        if ($code -eq 1 -and $verdicts.Count -eq 1 -and $problemLines.Count -eq 1) { Write-CaseResult -Name $name -Result PASS -Ledger $caseLedger }
        else { $failed++; Write-CaseResult -Name $name -Result FAIL -Detail "exit $code, output [$($out -join ' | ')]" -Ledger $caseLedger }
        $stepLines = @($out | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $stepProblems = @(Get-StepLineProblems -Lines $out -Steps $Steps)
        $seenVerdict = $false
        $late = $false
        foreach ($line in $out) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $late = $true }
        }
        $total++
        if (($stepLines -join "`n") -ceq 'STEP all FAIL' -and $stepProblems.Count -eq 0 -and $seenVerdict -and -not $late) { Write-CaseResult -Name "steps: $name" -Result PASS -Ledger $caseLedger }
        else {
            $failed++
            Write-CaseResult -Name "steps: $name" -Result FAIL -Detail "STEP lines [$($stepLines -join ' | ')], expected [STEP all FAIL], line problems [$($stepProblems -join '; ')], VERDICT seen $seenVerdict, a STEP line after it $late" -Ledger $caseLedger
        }
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }

    if ($failed -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1}" -f $failed, $total) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $total) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

$script:cdpSocket = $null
$script:cdpId = 0

function Invoke-Cdp {
    # One command on the open socket. Events in between are skipped by their missing id.
    param([string]$Method, [hashtable]$Parameters = @{})
    $script:cdpId++
    $id = $script:cdpId
    $bytes = [System.Text.Encoding]::UTF8.GetBytes((@{ id = $id; method = $Method; params = $Parameters } | ConvertTo-Json -Compress -Depth 6))
    $none = [System.Threading.CancellationToken]::None
    [void]$script:cdpSocket.SendAsync([System.ArraySegment[byte]]::new($bytes), 'Text', $true, $none).GetAwaiter().GetResult()
    $buffer = New-Object byte[] 65536
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds(15)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $stream = New-Object System.IO.MemoryStream
        do {
            $part = $script:cdpSocket.ReceiveAsync([System.ArraySegment[byte]]::new($buffer), $none).GetAwaiter().GetResult()
            $stream.Write($buffer, 0, $part.Count)
        } while (-not $part.EndOfMessage)
        $message = [System.Text.Encoding]::UTF8.GetString($stream.ToArray()) | ConvertFrom-Json
        if ($message.id -eq $id) {
            if ($null -ne $message.error) { throw "$Method failed: $($message.error.message)" }
            return $message.result
        }
    }
    throw "$Method had no answer within 15 s"
}

function Invoke-Evaluate {
    param([string]$Expression)
    $reply = Invoke-Cdp -Method 'Runtime.evaluate' -Parameters @{ expression = $Expression; returnByValue = $true }
    if ($null -ne $reply.exceptionDetails) { throw 'Runtime.evaluate threw in the page' }
    return $reply.result.value
}

# The synthetic title: 120 ASCII characters, so the script needs no encoding of its own. The bridge rejects a snapshot with a wrong field, and then no tile appears.
$longTitle = ('Long synthetic title ' + ('x' * 120)).Substring(0, 120)
$snapshotJson = @{
    rev = 1; screen = 'placeholder'; configErrors = @(); focusRequest = @{ target = 'default'; seq = 1 }; shellOsk = $false; update = @{ available = $false; version = $null; phase = 'idle' }; userName = 'Ola'
    apps = @(
        @{ appId = 'titled'; category = 'video'; state = 'background'; title = 'Titled'; icon = $null; type = 'web'; contentTitle = $longTitle },
        @{ appId = 'untitled'; category = 'video'; state = 'background'; title = 'Untitled'; icon = $null; type = 'web'; contentTitle = $null }
    )
} | ConvertTo-Json -Compress -Depth 6
$fakeBridge = @"
(() => {
  const listeners = [];
  window.chrome = { webview: {
    addEventListener: (_, listener) => listeners.push(listener),
    removeEventListener: () => {},
    postMessage: (message) => {
      if (message.type !== 'ready') return;
      setTimeout(() => listeners.forEach((listener) => listener({ data: { v: 1, type: 'snapshot', payload: $snapshotJson } })), 0);
    },
  } };
})();
"@
$measure = @'
(() => {
  const box = (e) => { const r = e.getBoundingClientRect(); return { left: r.left, right: r.right, top: r.top, bottom: r.bottom, width: r.width }; };
  const tile = (t) => {
    const line = t.querySelector('.tile__line');
    const title = t.querySelector('.tile__title');
    const edges = t.querySelectorAll('.tile__titled-edge');
    const read = { metaHeight: t.querySelector('.tile__meta').getBoundingClientRect().height, lineHeight: line.getBoundingClientRect().height, line: box(line), text: line.textContent, spans: (title ? 1 : 0) + edges.length };
    if (title) Object.assign(read, { titleLength: title.textContent.length, scrollWidth: title.scrollWidth, clientWidth: title.clientWidth, overflow: getComputedStyle(title).textOverflow });
    if (edges.length === 2) Object.assign(read, { lead: box(edges[0]), tail: box(edges[1]), tailText: edges[1].textContent });
    return read;
  };
  const tiles = [...document.querySelectorAll('.tile')];
  const named = (name) => tiles.find((t) => t.querySelector('.tile__name').textContent === name);
  return JSON.stringify(tiles.length === 2 && named('Titled') && named('Untitled') ? { tiles: 2, titled: tile(named('Titled')), untitled: tile(named('Untitled')) } : { tiles: tiles.length });
})()
'@

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($ShellDir)) { $ShellDir = Join-Path $repoRoot 'web\shell\dist' }
$evidenceDir = Join-Path $LogsDir ('shell-long-title-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$profileDir = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-long-title-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$listener = $null
$server = $null
$browser = $null

Start-StepPart -Id 'all'
try {
    if (-not (Test-Path -LiteralPath (Join-Path $ShellDir 'index.html'))) { throw "no built Shell in $ShellDir - run: cd web; npm run build:shell" }
    if (-not (Test-Path -LiteralPath $Edge)) { throw "no Edge at $Edge" }
    [void](New-Item -ItemType Directory -Force -Path $evidenceDir)

    $httpPort = Get-FreePort
    $listener = New-Object System.Net.HttpListener
    $listener.Prefixes.Add("http://localhost:$httpPort/")
    $listener.Start()
    # Its own runspace, so the CDP calls here never wait on it.
    $server = [powershell]::Create().AddScript({
        param($Listener, $Root)
        $types = @{ '.html' = 'text/html'; '.js' = 'text/javascript'; '.css' = 'text/css'; '.woff2' = 'font/woff2'; '.woff' = 'font/woff'; '.svg' = 'image/svg+xml' }
        $rootFull = [System.IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
        while ($Listener.IsListening) {
            try { $context = $Listener.GetContext() } catch { return }
            try {
                $relative = [Uri]::UnescapeDataString($context.Request.Url.AbsolutePath).TrimStart('/')
                if ($relative.Length -eq 0) { $relative = 'index.html' }
                $file = [System.IO.Path]::GetFullPath((Join-Path $rootFull $relative))
                if ($file.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase) -and [System.IO.File]::Exists($file)) {
                    $bytes = [System.IO.File]::ReadAllBytes($file)
                    $type = $types[[System.IO.Path]::GetExtension($file)]
                    if ($null -ne $type) { $context.Response.ContentType = $type }
                    $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
                } else { $context.Response.StatusCode = 404 }
            } catch { $context.Response.StatusCode = 500 }
            finally { try { $context.Response.Close() } catch { } }
        }
    }).AddArgument($listener).AddArgument($ShellDir)
    [void]$server.BeginInvoke()

    $cdpPort = Get-FreePort
    $browser = Start-CheckChildProcess -FilePath $Edge -WindowStyle Hidden -ArgumentList @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run', "--user-data-dir=`"$profileDir`"", "--remote-debugging-port=$cdpPort", 'about:blank')
    $target = $null
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds(20)
    while ($null -eq $target -and [DateTimeOffset]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 250
        # Windows PowerShell hands a JSON array down the pipe as one object, so ForEach-Object unrolls it.
        try { $target = Invoke-RestMethod -Uri "http://127.0.0.1:$cdpPort/json" -TimeoutSec 2 | ForEach-Object { $_ } | Where-Object { $_.type -eq 'page' } | Select-Object -First 1 } catch { $target = $null }
    }
    if ($null -eq $target) { throw 'Edge gave no page target within 20 s' }

    $script:cdpSocket = New-Object System.Net.WebSockets.ClientWebSocket
    [void]$script:cdpSocket.ConnectAsync([Uri]$target.webSocketDebuggerUrl, [System.Threading.CancellationToken]::None).GetAwaiter().GetResult()
    [void](Invoke-Cdp -Method 'Page.enable')
    # 1920x1080 at scale 1, the Shell's own surface, so `.stage` does not scale what is measured.
    [void](Invoke-Cdp -Method 'Emulation.setDeviceMetricsOverride' -Parameters @{ width = 1920; height = 1080; deviceScaleFactor = 1; mobile = $false })
    [void](Invoke-Cdp -Method 'Page.addScriptToEvaluateOnNewDocument' -Parameters @{ source = $fakeBridge })
    [void](Invoke-Cdp -Method 'Page.navigate' -Parameters @{ url = "http://localhost:$httpPort/" })
    Note 'the Shell is loading'

    # The tiles and the fonts: a line measured in the fallback font says nothing about the real one.
    $ready = $false
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($RenderSeconds)
    while (-not $ready -and [DateTimeOffset]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 250
        try { $ready = (Invoke-Evaluate -Expression "document.querySelectorAll('.tile').length === 2 && document.fonts.status === 'loaded'") -eq $true } catch { $ready = $false }
    }
    if (-not $ready) { $problems.Add("no two tiles with loaded fonts within $RenderSeconds s") }
    # Past the focus transition (150 ms).
    Start-Sleep -Milliseconds 500

    $json = Invoke-Evaluate -Expression $measure
    $layout = $json | ConvertFrom-Json
    $line = ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'layout'; layout = $layout } | ConvertTo-Json -Compress -Depth 6) + "`n"
    [System.IO.File]::AppendAllText((Join-Path $evidenceDir 'measurements.jsonl'), $line, (New-Object System.Text.UTF8Encoding $false))
    if ($null -ne $layout.titled) { Note ("meta {0} and {1}, title {2} of {3}" -f $layout.titled.metaHeight, $layout.untitled.metaHeight, $layout.titled.clientWidth, $layout.titled.scrollWidth) }
    foreach ($problem in @(Get-LayoutProblems -Layout $layout)) { $problems.Add($problem) }

    $shot = Invoke-Cdp -Method 'Page.captureScreenshot' -Parameters @{ format = 'png' }
    [System.IO.File]::WriteAllBytes((Join-Path $evidenceDir 'long-title.png'), [Convert]::FromBase64String($shot.data))
}
catch { $problems.Add($_.Exception.Message) }
finally {
    Invoke-RunCleanup -Actions @(
        {
            try { if ($null -ne $script:cdpSocket) { $script:cdpSocket.Dispose() } } catch { }
        },
        {
            if ($null -ne $browser) {
                # The child processes of the temporary profile too, and nothing else.
                $mine = @(Get-CimInstance Win32_Process -Filter "Name = 'msedge.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($profileDir) })
                foreach ($process in $mine) { Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue }
            }
        },
        {
            if ($null -ne $listener) { try { $listener.Stop(); $listener.Close() } catch { } }
        },
        {
            if ($null -ne $server) { try { $server.Dispose() } catch { } }
        },
        {
            foreach ($attempt in 1..10) {
                if (-not (Test-Path -LiteralPath $profileDir)) { break }
                try { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Milliseconds 500 }
            }
        }
    )
}

# The one STEP line (AD-22), from the whole run: a problem of the cleanup above counts too. The check has no could-not-run path.
Write-StepResult -Id 'all' -Result (Get-StepPartResult -Id 'all') -Ledger $stepLedger

Write-Host ''
if (Test-Path -LiteralPath $evidenceDir) { Write-Host "Evidence: $evidenceDir" }
if ($problems.Count -gt 0) {
    Write-Host ("VERDICT FAIL ({0} problems)" -f $problems.Count) -ForegroundColor Red
    foreach ($problem in $problems) { Write-Host "  - $problem" }
    exit 1
}
Write-Host 'VERDICT PASS: the 120-character title stays in one line, cut by an ellipsis, with the tile as high as the one with no title and the lead and tail inside the line.' -ForegroundColor Green
exit 0
