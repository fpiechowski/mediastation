if ($MyInvocation.InvocationName -ne '.') { throw 'lock.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The foreground.lock part of tools/live-run.ps1 (ticket 6.12, AD-21 "foreground.lock"): the seam `-Lock @{ Acquire; Release }` of Invoke-LiveRunPipeline with a real file.
# The script of the run is the only writer of foreground.lock (AGENTS.md, AD-21); tools/pause-measure.ps1 only reads it. The script that dot-sources this file has already
# imported tools/MediaStation.Checks.psm1: Get-ForegroundLockState and Get-ForegroundLockEnvOwner have their one home there, and this file keeps no copy of them.
#
# The rules:
#   - The record is the one every reader knows: JSON { pid, variant, phase, startedAt }, UTF-8 with no BOM, written with CreateNew. `pid` is the pid of the script, `variant` is `live-run`,
#     `phase` is `run`. The path is a parameter (a temp folder in the self-test; the path of the machine, `Context.LockPath` of the module, is given by the real run, ticket 6.17).
#   - Acquire: `$false` when MS_FOREGROUND_LOCK_OWNER already holds a valid pid (a run under a run: the lock is not ours to take), when a live process holds the lock (a live pid, or a young file
#     with no JSON), or when the file names this process. A lock of a dead pid (or an old file with no JSON) is replaced. At most 5 tries; an IOException (another writer in the same moment) waits
#     200 ms. Access denied on each try is thrown (a real denial, not `busy`). After the write, MS_FOREGROUND_LOCK_OWNER is set to the pid of the script, so each check the script starts (a child process inherits the environment) sees its lock as `own`.
#   - Release: removes the file only when its record names this process (read straight from the file, never through the variable), with a retry on an IOException (a reader holds the file
#     for a moment). It always puts the variable back to the value before Acquire (no value is no variable). A run that fails still runs it: Invoke-LiveRunPipeline calls it in a `finally`.
#   - Test only (-SelfTest with -BreakRule): `lock-owner-env` makes Acquire leave the variable alone; `lock-release` makes Release leave the file in place.
# The state of each seam is in $script:LiveRunLockStates under its id: the blocks of the seam are plain calls of the two functions, so they need no closure (a closure would not see the
# functions of this script).

$script:LiveRunLockStates = @{}
$script:LiveRunLockUtf8 = New-Object System.Text.UTF8Encoding $false

function Read-LiveRunLockPid {
    # The pid of the record of the lock file, read straight from the file; 0 when the file is not there, is not JSON or has no pid.
    param([string]$Path)
    try {
        $record = [System.IO.File]::ReadAllText($Path) | ConvertFrom-Json -ErrorAction Stop
        if ($null -eq $record -or $null -eq $record.pid) { return 0 }
        return [int]$record.pid
    }
    catch { return 0 }
}

function Invoke-LiveRunLockAcquire {
    param([string]$Id)
    $state = $script:LiveRunLockStates[$Id]
    $path = $state.Path
    if ((Get-ForegroundLockEnvOwner) -ne 0) { return $false }
    $json = [ordered]@{ pid = $PID; variant = 'live-run'; phase = 'run'; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress
    $folder = Split-Path -Parent $path
    if ($folder.Length -gt 0) { [void][System.IO.Directory]::CreateDirectory($folder) }
    $lastDenied = $null
    for ($attempt = 0; $attempt -lt 5; $attempt++) {
        $lockState = Get-ForegroundLockState -Path $path -OwnerPid $PID
        if ($lockState -eq 'held' -or $lockState -eq 'own') { return $false }
        if ($lockState -eq 'dead') { Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue }
        try {
            $stream = [System.IO.File]::Open($path, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::Read)
            try {
                $bytes = $script:LiveRunLockUtf8.GetBytes($json)
                $stream.Write($bytes, 0, $bytes.Length)
            }
            finally { $stream.Dispose() }
        }
        # Defensive: on a file system without POSIX delete semantics, a file that a reader (Node opens it with FILE_SHARE_DELETE) still holds while it is deleted is pending delete, and
        # CreateNew fails with access denied. On ALDER (NTFS, Windows 11) the name goes at once and CreateNew succeeds. Access denied that stays to the last try is a real denial
        # (an ACL, a read-only folder): it is thrown, so the pipeline records it as the `error` of the `lock` event and not as a silent `busy`.
        catch [System.IO.IOException], [System.UnauthorizedAccessException] {
            $lastDenied = $(if ($_.Exception -is [System.UnauthorizedAccessException] -or $_.Exception.InnerException -is [System.UnauthorizedAccessException]) { $_ } else { $null })
            Start-Sleep -Milliseconds 200
            continue
        }
        $state.Before = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
        $state.Taken = $true
        # -BreakRule lock-owner-env: the variable is not set, so a check under the script waits for the lock of its own script.
        if ($script:LiveRunBrokenRule -cne 'lock-owner-env') { Set-ForegroundLockEnvOwner -Value $PID }
        return $true
    }
    if ($null -ne $lastDenied) { throw $lastDenied }
    return $false
}

function Invoke-LiveRunLockRelease {
    param([string]$Id)
    $state = $script:LiveRunLockStates[$Id]
    if (-not $state.Taken) { return }
    try {
        # -BreakRule lock-release: the file stays.
        if ($script:LiveRunBrokenRule -cne 'lock-release' -and (Read-LiveRunLockPid -Path $state.Path) -eq $PID) {
            for ($attempt = 1; ; $attempt++) {
                try { [System.IO.File]::Delete($state.Path); break }
                catch [System.IO.IOException], [System.UnauthorizedAccessException] {
                    if ($attempt -ge 50) { throw }
                    Start-Sleep -Milliseconds 200
                }
            }
        }
    }
    finally {
        Set-ForegroundLockEnvOwner -Value $state.Before
        $state.Taken = $false
    }
}

function New-LiveRunLockSeam {
    # The seam of Invoke-LiveRunPipeline (-Lock): @{ Acquire; Release; Path }. Each seam has its own state; the blocks call the functions above.
    param([Parameter(Mandatory)][string]$Path)
    $id = [Guid]::NewGuid().ToString('N')
    $script:LiveRunLockStates[$id] = @{ Path = $Path; Before = $null; Taken = $false }
    return @{
        Acquire = [scriptblock]::Create("Invoke-LiveRunLockAcquire -Id '$id'")
        Release = [scriptblock]::Create("Invoke-LiveRunLockRelease -Id '$id'")
        Path = $Path
    }
}
