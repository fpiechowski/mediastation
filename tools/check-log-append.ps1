$ErrorActionPreference = 'Stop'

# Ticket 3.4: the program has no case names (its OK: lines are detail), so the whole run is one case, `log-append`, printed through Write-CaseResult.
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Function Write-CaseResult -DisableNameChecking
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'tools\MediaStation.LogAppendCheck\MediaStation.LogAppendCheck.csproj'

dotnet build $project -c Release
$buildExit = $LASTEXITCODE
if ($buildExit -ne 0) {
    Write-CaseResult -Name 'log-append' -Result FAIL -Detail "dotnet build exited $buildExit" -Ledger $caseLedger
    exit $buildExit
}

dotnet run --project $project -c Release --no-build
$runExit = $LASTEXITCODE
if ($runExit -ne 0) {
    Write-CaseResult -Name 'log-append' -Result FAIL -Detail "dotnet run exited $runExit" -Ledger $caseLedger
    exit $runExit
}
Write-CaseResult -Name 'log-append' -Result PASS -Ledger $caseLedger
exit 0
