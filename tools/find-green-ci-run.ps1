#Requires -Version 7.0
<#
.SYNOPSIS
    Ticket 5.2 (AD-33): looks for a green run of ci.yml for the checked-out commit. release.yml skips its gate when there is one.

.DESCRIPTION
    Environment:
      GITHUB_REPOSITORY  the code repository, `owner/name`.
      GITHUB_OUTPUT      the output file of the workflow step.
      GH_TOKEN           the token for `gh`, with "Actions: read". The script does not print it.

    The commit is `git rev-parse HEAD`, the commit that the package is built from. The script asks GitHub for the runs of
    ci.yml of that commit with the event push, and checks each run of the answer itself. A run is green when its
    head_sha is that commit, its event is push, its workflow file is .github/workflows/ci.yml, its status is completed,
    its conclusion is success and its id is a number. A run of a pull request tests the merge commit, so it does not count.

    With a green run, the script writes `run=<id>` to GITHUB_OUTPUT and prints the id, the run number and the address of
    the run. In all other results, also an error of git or of gh, it prints the reason, writes no output and the gate
    runs. The exit code is 0 in both cases. PowerShell 7.

.EXAMPLE
    ./tools/find-green-ci-run.ps1
#>
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$repoRoot = Split-Path -Parent $PSScriptRoot
$workflow = 'ci.yml'
# GitHub gives the path of the workflow file of a run, sometimes with `@<ref>` after it.
$workflowPathPattern = '^\.github/workflows/ci\.yml(@|\z)'

function Get-Field {
    # The value of a property of an answer of the API, or $null when the property is not there.
    param($Object, [string]$Name)
    if ($null -eq $Object) { return $null }
    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

try {
    $repository = $env:GITHUB_REPOSITORY
    if (-not $repository) { throw 'the variable GITHUB_REPOSITORY is not set' }
    if (-not $env:GITHUB_OUTPUT) { throw 'the variable GITHUB_OUTPUT is not set' }

    $head = @(& git -C $repoRoot rev-parse HEAD)
    if ($LASTEXITCODE -ne 0) { throw "git rev-parse HEAD failed with exit code $LASTEXITCODE" }
    $sha = "$($head -join '')".Trim()
    if ($sha -cnotmatch '^[0-9a-f]{40,64}\z') { throw "git rev-parse HEAD gave no commit: '$sha'" }

    $answer = @(& gh api "repos/$repository/actions/workflows/$workflow/runs?head_sha=$sha&event=push&per_page=100")
    if ($LASTEXITCODE -ne 0) { throw "gh api failed with exit code $LASTEXITCODE" }
    $data = ($answer -join "`n") | ConvertFrom-Json
    if ($null -eq $data -or $null -eq $data.PSObject.Properties['workflow_runs']) { throw 'the answer of GitHub has no workflow_runs' }

    $runs = @($data.workflow_runs)
    foreach ($run in $runs) {
        $id = Get-Field -Object $run -Name 'id'
        if (($id -is [int] -or $id -is [long]) -and
            (Get-Field -Object $run -Name 'head_sha') -ceq $sha -and
            (Get-Field -Object $run -Name 'event') -ceq 'push' -and
            "$(Get-Field -Object $run -Name 'path')" -cmatch $workflowPathPattern -and
            (Get-Field -Object $run -Name 'status') -ceq 'completed' -and
            (Get-Field -Object $run -Name 'conclusion') -ceq 'success') {
            "run=$id" | Out-File -FilePath $env:GITHUB_OUTPUT -Encoding utf8 -Append
            Write-Host "find-green-ci-run: the run $id (number $(Get-Field -Object $run -Name 'run_number')) of $workflow is green for $sha."
            Write-Host "find-green-ci-run: $(Get-Field -Object $run -Name 'html_url')"
            Write-Host 'find-green-ci-run: the gate does not run again.'
            exit 0
        }
    }

    $seen = @($runs | ForEach-Object { "$(Get-Field -Object $_ -Name 'id'): $(Get-Field -Object $_ -Name 'event') $(Get-Field -Object $_ -Name 'status') $(Get-Field -Object $_ -Name 'conclusion')" }) -join '; '
    Write-Host "find-green-ci-run: no green run of $workflow for $sha ($($runs.Count) run(s)$(if ($seen) { ": $seen" }))."
}
catch {
    Write-Host "find-green-ci-run: $($_.Exception.Message)."
}

Write-Host 'find-green-ci-run: the gate runs.'
exit 0
