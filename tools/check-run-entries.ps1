<#
.SYNOPSIS
    Self-test of the two-file Get-RunEntries (DW-92) in the 8 check scripts that share it.

.DESCRIPTION
    Takes Get-RunEntries out of each script's AST, runs it on synthetic logs in a temp LogsDir and prints PASS/FAIL
    per case. The cases cover one day, a run across UTC midnight (start in the older file), a start not logged yet,
    another process starting later (same file and next file), a single file, three files and pid reuse. The copies
    must also be identical, so drift between them fails too. Nothing is started and no real log is read.

    Exit code 0 only when every case passes.

.PARAMETER Baseline
    Optional git revision (for example 0fab374). The same cases then also run against that revision's scripts,
    for information only: the result does not change the exit code.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1 -Baseline 0fab374
#>
param([string]$Baseline = '')

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$scripts = 'check-netflix-dpad', 'check-browserhost-action', 'check-browserhost-reload', 'check-browserhost-restart',
    'check-foreground-report', 'check-netflix-pause', 'check-netflix-playback', 'check-netflix-screens'

function L([string]$msg, [int]$procId = 0) {
    if ($msg -eq 'start') { return '{"ts":"2026-11-05T10:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"1.0.0","pid":' + $procId + ',"args":[]}}' }
    return '{"ts":"2026-11-05T10:00:00.000Z","level":"info","src":"browser","msg":"' + $msg + '","data":{"appId":"netflix"}}'
}

# files: oldest first, each an array of lines (a single file needs the leading comma).
$cases = @(
    @{ name = 'one-day'; files = @(@((L 'start' 50), (L 'old1')), @((L 'start' 100), (L 'a1'), (L 'a2'))); msg = ''; expect = 'start,a1,a2' },
    @{ name = 'midnight'; files = @(@((L 'start' 50), (L 'x'), (L 'start' 100), (L 'a1'), (L 'a2')), @((L 'cdpReconnected'), (L 'b2'))); msg = ''; expect = 'start,a1,a2,cdpReconnected,b2' },
    @{ name = 'midnight-msg'; files = @(@((L 'start' 100), (L 'a1')), @((L 'cdpReconnected'), (L 'b2'))); msg = 'cdpReconnected'; expect = 'cdpReconnected' },
    @{ name = 'not-logged'; files = @(@((L 'start' 50), (L 'x')), @((L 'start' 60), (L 'y'))); msg = ''; expect = '' },
    @{ name = 'other-later-same-file'; files = @(, @((L 'start' 100), (L 'a1'), (L 'start' 200), (L 'z'))); msg = ''; expect = 'start,a1' },
    @{ name = 'other-later-next-file'; files = @(@((L 'start' 100), (L 'a1')), @((L 'b1'), (L 'start' 200), (L 'z'))); msg = ''; expect = 'start,a1,b1' },
    @{ name = 'only-one-file'; files = @(, @((L 'start' 100), (L 'a1'))); msg = ''; expect = 'start,a1' },
    @{ name = 'only-one-file-no-start'; files = @(, @((L 'start' 7), (L 'a1'))); msg = ''; expect = '' },
    @{ name = 'three-files-start-in-oldest'; files = @(@((L 'start' 100), (L 'a1')), @(, (L 'b1')), @(, (L 'c1'))); msg = ''; expect = '' },
    @{ name = 'pid-in-both-newest-wins'; files = @(@((L 'start' 100), (L 'old')), @((L 'start' 100), (L 'new'))); msg = ''; expect = 'start,new' }
)

function Get-FunctionText([string]$Source) {
    $ast = [System.Management.Automation.Language.Parser]::ParseInput($Source, [ref]$null, [ref]$null)
    $fn = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Get-RunEntries' }, $true))
    if ($fn.Count -ne 1) { return $null }
    return $fn[0].Extent.Text.Replace("`r`n", "`n")
}

function Invoke-Cases([string]$Variant, [string]$Script, [string]$FunctionText) {
    $failed = 0
    . ([scriptblock]::Create($FunctionText))
    foreach ($c in $cases) {
        $LogsDir = Join-Path ([IO.Path]::GetTempPath()) ('check-run-entries-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $LogsDir | Out-Null
        try {
            for ($k = 0; $k -lt $c.files.Count; $k++) {
                $name = 'mediastation-{0:yyyy-MM-dd}.jsonl' -f ([datetime]'2026-10-30').AddDays($k)
                [IO.File]::WriteAllText((Join-Path $LogsDir $name), ((@($c.files[$k]) -join "`n") + "`n"), (New-Object Text.UTF8Encoding $false))
            }
            try { $got = (@(Get-RunEntries -ProcessId 100 -Msg $c.msg) | ForEach-Object { $_.msg }) -join ',' }
            catch { $got = 'THROW: ' + $_.Exception.Message }
            $verdict = if ($got -eq $c.expect) { 'PASS' } else { $failed++; 'FAIL' }
            Write-Host ('{0} {1,-8} {2,-26} {3,-28} got=[{4}] expect=[{5}]' -f $verdict, $Variant, $Script, $c.name, $got, $c.expect)
        }
        finally { Remove-Item -LiteralPath $LogsDir -Recurse -Force }
    }
    return $failed
}

$failures = 0
$texts = @{}
foreach ($s in $scripts) {
    $text = Get-FunctionText ([IO.File]::ReadAllText((Join-Path $repoRoot "tools\$s.ps1")))
    if ($null -eq $text) { Write-Host "FAIL ${s}: no single Get-RunEntries"; $failures++; continue }
    $texts[$s] = $text
    $failures += Invoke-Cases -Variant 'tree' -Script $s -FunctionText $text
}

$distinct = @($texts.Values | Sort-Object -Unique)
if ($distinct.Count -gt 1) { Write-Host "FAIL copies: $($distinct.Count) different Get-RunEntries texts across the 8 scripts"; $failures++ }
else { Write-Host 'PASS copies: the 8 Get-RunEntries are identical' }

if ($Baseline.Length -gt 0) {
    foreach ($s in $scripts) {
        $source = (git -C $repoRoot show "${Baseline}:tools/$s.ps1") -join "`n"
        $text = Get-FunctionText $source
        if ($null -ne $text) { [void](Invoke-Cases -Variant $Baseline -Script $s -FunctionText $text) }
    }
    Write-Host "Baseline $Baseline is informational; it does not change the exit code."
}

if ($failures -gt 0) { Write-Host "FAILED: $failures problem(s)"; exit 1 }
Write-Host 'All Get-RunEntries cases passed.'
exit 0
