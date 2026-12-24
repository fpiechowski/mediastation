<#
.SYNOPSIS
    Story 7.7, 7.9, 7.10, 7.11, 7.12, 7.13, 7.14 and 7.20 check (AD-1, AD-6, AD-7, AD-8, AD-9): the ring stands on the remembered profile of the gate with no key and
    no click, arrows move the injected focus ring over the rows and cards of /browse on Netflix, scroll the carousel, stay inside
    an open modal, reach the header, the search field and the results of /search, raw keys do nothing, the idle cursor hides, the
    physical mouse still works, the ring stands on the main action of the error screens and of the login page, Back leaves each
    screen the way a TV remote does, on /watch OK pauses and resumes while the side arrows skip 10 s, down shows the control bar with a ring, right walks it to the audio and
    subtitle button, OK on it opens the panel and Back closes it and then the bar (tickets 12.9 and 13.6), and with -EpisodePrompts OK
    uses the skip and next-episode buttons of the player, live on this machine, on a copy of the Netflix profile.

.DESCRIPTION
    Windows PowerShell, no elevation. The published app is copied to %TEMP% and runs a throwaway web tile `netflix-dpad-check`
    (service netflix, Edge, cdpPort 9238) with its own profile `profiles\netflix-dpad-check`, a robocopy of `profiles\netflix`
    without caches. The copy and the install copy are deleted and the real `apps.json` is put back in `finally`. The harness
    stays off. While `foreground.lock` of the pause measurement names a live process the script waits.

    The check is strictly separate from the product: CDP connections with `Runtime.evaluate`, for the raw keys of steps 7
    and 8 only `Input.dispatchKeyEvent`, and for the probe only `Page.navigate` and, at the end of step 17,
    `Network.clearBrowserCookies` on the copy (once more after a profile gate); never `Runtime.enable`. Since ticket 8.4 the keyboard of the product opens on the field's focus, and every key of step 11 that is meant for the page waits until the remote's Back (or "Gotowe") has closed it; the letter is typed by the keyboard with the D-pad, not by the probe, and in step 11g2 the product delivers `osk`. In step 14 the probe also reads the `data-uia` of the player's buttons and stops a click on a skip or next-episode button, and in step 14g it calls `__msBridge` the way a foreign page can; in step 15 the probe alone
    uses `netflix...seek`, watches the player and clicks `watch-credits-seamless-button`. Keys of the remote are injected with `keybd_event`, using the
    codes of the user's `input.json`. The mouse is `SetCursorPos` and `mouse_event`. Outside step 2 a profile on the gate is picked
    by a click of this probe on the tile with the ring, or on the first one without a ring, in the copy only; the product never
    picks one, and only the remote's OK of step 2 picks a profile other than the first. The check starts no title except the one of a
    `progress-card`, which is already in the account's history, by address in steps 13d, 14 and 15, and in step 15 the episode of -IntroEpisodeId. It never clicks `add-to-my-list`, a rating or an item of the audio and subtitle panel (step 14 stops such a click); the
    detail modal plays its own preview while open. Titles, profile names, addresses, the typed
    letter and the identifier in the `data-uia` of a tile are not read into `measurements.jsonl`: the state strips that identifier
    and compares it on the page only, and the end of the run looks for a 26-character identifier in the evidence and in the app's
    log. The screenshots show the names, so they stay outside the repo.

    The steps live in tools/check-netflix-dpad/, one file per group, each with the description of its steps at its top and
    the functions that only those steps call. `helpers.ps1` holds the other functions and `page-expressions.ps1` the JS
    templates and expressions; this script dot-sources every file into its own scope, the steps inside its try, in order:

      steps-01-02-start-gate.ps1 (steps 1-2)
        1. start
        2. gate
      steps-03-07-browse.ps1 (steps 3-7)
        3. browse and recorder
        4. rows
        5. carousel
        6. held right
        7. modal
      steps-08-10-keys-cursor-mouse.ps1 (steps 8-10)
        8. raw keys
        9. cursor
       10. mouse
      steps-11-search.ps1 (step 11)
       11. header and search
      steps-12-13-errors-back.ps1 (steps 12-13)
       12. error screens
       13. back
      steps-14-watch-panel.ps1 (the bar and panel functions of step 14)
      steps-14-watch-levels.ps1 (the volume panel and timeline functions of step 14)
      steps-14-watch-keys.ps1 (step 14)
       14. watch keys
      steps-15-episode-prompts.ps1 (step 15)
       15. episode prompts
      steps-16-17-home-restart.ps1 (steps 16-17)
       16. Home
       17. restart

    Evidence (`measurements.jsonl`, screenshots) goes to `logs\netflix-dpad-evidence-<ts>`.

    Known red steps (story 7.26, DW-96; AD-22 since ticket 3.16): the steps whose problems are known and tracked elsewhere are the
    `excluded` fields of the items `check-netflix-dpad#<step>` of tools/coverage-map.json, the one owner of the list. The script reads them at
    the start (`Get-MapExclusions` of check-netflix-dpad/verdict.ps1): an entry is a whole numbered step (never `setup`, `cleanup` or `end`)
    with a `DW-<n>` entry, and the item's `id` is its name in the verdict. A wrong entry, or a map that cannot be read, prints a line
    `map: ...` and ends the run with 1 before it starts. The map, not this help, holds the list. On 2026-12-22 (backlog-40) one item
    has the field: `check-netflix-dpad#17` with DW-540 (after the cookies of the copy are cleared, the service shows the profile gate,
    DW-113). So a run counts every step but 17, and a problem of step 17 goes to the evidence but not into the exit code.
    To exclude a newly known red step, add `"excluded": "DW-<n>"` to its item and name the entry in the ticket's plan; remove it when the DW is done. Each step header is an
    `Enter-Step`, and every problem belongs to the step that was current when it was raised; problems before step 1 (setup),
    in `finally` (cleanup) and after it (end, the final identifier search) belong to no step. The pure `Find-StepExclusion` lets an
    exclusion `13` cover `13e` (`1` does not cover `13`), but the map holds whole numbered steps only (DW-439), and live a problem
    belongs only to an id passed to `Enter-Step` (today 1-17). A problem of an excluded step still goes to the evidence and the verdict, as
    `excluded <step> <name> (DW-n): <problem>`, but not into the exit code. An excluded step that ran with no problem is
    `excluded-passed <step> <name> (DW-n)`, one that never started is `excluded <step> <name> (DW-n): did not run`, and one in
    which the run stopped is `excluded ... : the run stopped in this step`. A `run aborted` always counts, also inside an
    excluded step. No verdict line claims an excluded step passed: the PASS line names them and leaves out their claims.
    The verdict is the pure `Get-DpadVerdict`, tested without Netflix by `tools/check-dpad-verdict.ps1`; the flow of step 14
    around the guard of the player's buttons is tested without Netflix by `tools/check-watch-keys-prompt.ps1`, and the ring
    wait, the title assertions of steps 5 and 6 and the key breakdown of a stray keydown, with the step, the foreground owner and the class
    (`product`, `device`, `text`) of each key (ticket 8.19), by `tools/check-dpad-title-steps.ps1`, and the paths of the login of step 17 by `tools/check-dpad-login-step.ps1`.
    Ticket 11.17: a stray keydown of steps 8, 14 and 16 has the same text and `page-keys` record as the one of `Assert-PageSilent`
    (Get-PageKeysProblem of helpers.ps1: the keys, the step and the foreground owner of each, and its class `product`, `device` or `text`;
    tools/check-osk-netflix.ps1 uses it too, DW-272, DW-302). A late autofocus of Netflix can open the keyboard of the product at any time, so before the arrows of a
    walk to the field (step 11), the probe of 11h, the arrows and the Back of 13c, Wait-OskSettled waits until `oskOpened` and `oskClosed` have not changed for 1 s,
    notes a keyboard that is open as `late autofocus` and closes it with Back (DW-238; the pure Get-OskSettleDecision has its cases in
    tools/check-dpad-title-steps.ps1). Every `Close-OskByBack` waits the budget of Get-ShellAfterBackBudgetMs of the module (1.5 s with the default
    `foregroundSettleMs` of 300 ms, DW-293) and counts a `foregroundChanged owner=shell` of the show as a problem (DW-291).
    `summary` in `measurements.jsonl` has `problems` (the counted ones, `[<step>] <problem>`) and `excluded` (`step`,
    `name`, `dw`, `result` excluded|excluded-passed|not-run, `problems`).

    Steps (AD-22): the run has 20 steps, `$Steps`: `setup` (before step 1), 1-17, `cleanup` (`finally`) and `end` (after it: the identifier search and a
    `-BreakStep` that was never entered). It prints one line `STEP <id> <result> [<reason>]` for each of them (Write-DpadSteps), before `Evidence:`,
    and before `VERDICT not applicable` of a run that could not start. A step is FAIL when it has a problem of its own (a sub-step such as `13e` is
    of step 13; a problem that is of no step makes every step FAIL). The step where the run stopped as not applicable takes the result and the reason of its text
    from `Get-StopReason` of the module (ticket 6.2): COULD-NOT-RUN with `limit`, `no-session` or `no-build`, NOT-APPLICABLE with `no-content` (a gate with one tile), FAIL for a text of the product
    or a text with no row. A step that the run did not get to has no result: `Write-UnfinishedSteps` of the module prints it with the result that goes with the reason of that text (or `lock`,
    `no-profile` or `busy` when the run could not start), and as FAIL when there is no reason. A step that ran in part has the result of `Get-PartialStepReason` (ticket 6.23, AD-22): NOT-APPLICABLE with
    `no-content` for 2 without a gate, 14 without a progress card or at the R5 button, and 15 with gaps of content; `not-selected` for 15 without -EpisodePrompts; FAIL for 15 with a gap that is a fact of the run
    and for 17 with the login gap; else PASS. The line does not know `excluded`: it stays PASS or FAIL.
    tools/coverage-map.json has an item for each step.
    A run that ends before it can print them has none, an exception outside the `try` (DW-431). A file of check-netflix-dpad/ that is missing or does not
    parse, and a map that is wrong or cannot be read (`map: ...`), print one `STEP <id> FAIL` line for each step before their message (Write-UnfinishedSteps; DW-451, backlog-42).

    Exit code: 0 = every step that is not excluded passed, and nothing outside the steps (setup, cleanup, end) failed.
    1 = FAIL: at least one counted problem. 2 = not applicable, with
    the reason: the run stopped as not applicable (login, `limit`, no page state), or else the start gave no gate, a part
    of step 15 could not run or the login of step 17 found the profile gate twice (`loginGap`), each reason on its own
    line. Code 1 wins over 2. Before the run, a held `foreground.lock` or a missing build also ends with 2. A file of
    tools/check-netflix-dpad/ that is missing or does not parse ends the run with 1 before anything starts, printing
    `missing <path>` or `parse errors in <path>`, after the 20 `STEP FAIL` lines, with no VERDICT line and no summary.

.PARAMETER BreakStep
    Test only: when the run enters this step id (for example 8), it raises the problem
    `deliberately broken assertion (-BreakStep <id>)` there, to prove that the exit code still turns 1. An id the run never
    enters (an abort before it, or a sub-step without its own `Enter-Step`) is a counted problem at the end, unless the run
    stopped as not applicable: then it is only a note and the run keeps its code 2. A step excluded in
    the map keeps its deliberate problem out of the exit code like any other of its problems.

.PARAMETER SelfTest
    Ticket 11.17: runs the test scripts of this check (tools/check-dpad-verdict.ps1, check-watch-keys-prompt.ps1, check-dpad-title-steps.ps1,
    check-dpad-login-step.ps1, check-run-entries.ps1) in child processes of the same host through tools/run-check-selftests.ps1 and exits 0 only when
    all of them do. It prints one line `CASE PASS|FAIL|SKIP <script>: <case>` for each case of them, and one `CASE PASS|FAIL <script>: exit` for each script (ticket 3.16).
    It starts no app, no Edge and no Netflix. The pure decisions of the check have a green and a red case there: the wait for the
    keyboard to settle (DW-238, `dw238-*`), the key breakdown of a stray keydown in steps 8, 14 and 16 (DW-272, `dw272-*`), the budget of the wait after
    a Back and the `foregroundChanged owner=shell` of the scan (DW-291, DW-293, `dw291-*`, `dw293-*`).

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -EpisodePrompts -IntroEpisodeId <number of an episode with an intro>

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -BreakStep 8
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = '',
    [switch]$EpisodePrompts,
    [ValidatePattern('^\d*$')][string]$IntroEpisodeId = '',
    [ValidatePattern('(?-i)^(\d+[a-z]?\d*)?$')][string]$BreakStep = '',
    [switch]$SelfTest,
    [switch]$Manual
)

# Ticket 11.17: -SelfTest runs the test scripts of this check (the verdict, the prompts of step 14, the title steps and key breakdown, the login of step 17,
# the log entries) in child processes and exits with their result. It starts no app, no Edge and no Netflix and imports nothing here, so it stands before
# everything else.
if ($SelfTest) {
    $global:LASTEXITCODE = $null
    & (Join-Path $PSScriptRoot 'run-check-selftests.ps1') -Check 'check-netflix-dpad' -Scripts @('check-dpad-verdict.ps1', 'check-watch-keys-prompt.ps1', 'check-dpad-title-steps.ps1', 'check-dpad-login-step.ps1', 'check-run-entries.ps1')
    # A runner that did not run (missing, or a throw before its exit) leaves no exit code, and `exit $null` would be 0.
    if ($null -eq $LASTEXITCODE) { Write-Host 'SELFTEST FAIL: check-netflix-dpad: tools/run-check-selftests.ps1 did not run to its end'; exit 1 }
    exit $LASTEXITCODE
}

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

$AppId = 'netflix-dpad-check'
$Service = 'netflix'
$Browser = 'edge'
$CdpPort = 9238
$GateClicks = 8
$GateClickSeconds = 8
# A click right after the gate appears did nothing when measured, so OK gets more than one try.
$GateOkTries = 3
$GateOkSeconds = 8
# Long enough for the 10 s deadline of an unrecognized page.
$ScreenSeconds = 25
$TileSelector = 'button[data-uia^="profile-selector+tile-"]'
$BareTileUia = 'profile-selector+tile-'
$LastProfileKey = 'ms-netflix-last-profile'
$UnknownPath = '/mediastation-check-unknown-address'
# The identifier in the data-uia of a tile, which must leave no trace outside the page.
$ProfileIdPattern = '(?<![A-Z0-9])[A-Z0-9]{26}(?![A-Z0-9])'
# Half of the step between cards with a margin, so a neighbouring row's nearest card can differ by this much in x.
$RowStepToleranceX = 150
# More than the 7 cards of a measured page, so the ring crosses the edge once. Steps 5 and 6 count it in titles (`href`), not in
# elements of the DOM (story 7.35, DW-128): `titleStep` and `titleWalk` of the state, see page-expressions.ps1.
$CarouselSteps = 8
# Time for the carousel's animation to end, on top of its measured ~810 ms.
$SettleMs = 1200
# A read with no ring in steps 5 and 6 is a problem only after this: the window of a page turn plus one tick of the product
# (PAGE_MS 1000 + TICK_MS 250 in web/page/runtime), in which it puts the ring back on a re-drawn row.
$RingGapMs = 1250
$CursorHiddenSeconds = 4
# Any letter gives results; it stays out of the evidence.
$ProbeLetter = 'a'
$IconUia = 'navigation+actions+search+icon'
$FieldUia = 'navigation+actions+search+input'
# Step 15. The product's own selectors, one group of its button each, so the probe can tell them apart and stop only the second one.
$SkipSelector = '[data-uia^="player-skip-"]'
$NextSelector = '[data-uia^="next-episode-seamless-button"]'
$IntroScanStepSeconds = 15
$IntroScanLastSeconds = 340
$PromptScanStepWaitSeconds = 2.2
$NextScanFromEndSeconds = 300
# The scan stops short of the end: playing past it would start the next episode.
$NextScanStopFromEndSeconds = 20
$ReturnPlaySeconds = 22
$ReturnToleranceSeconds = 30
$repoRoot = Split-Path -Parent $PSScriptRoot

# tools/pause-measure.ps1: the same caches stay out of a profile copy.
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('NetflixDpad.Native' -as [type])) {
    Add-Type -Namespace NetflixDpad -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
[StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public POINT ptScreenPos; }
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
[DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO info);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
'@
}

$native = [NetflixDpad.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$SW_RESTORE = 9
$MOUSEEVENTF_MOVE = 1
$MOUSEEVENTF_LEFTDOWN = 2
$MOUSEEVENTF_LEFTUP = 4
# The steps (AD-22): one STEP line each, from the facts of the run (Write-DpadSteps, Get-DpadStepResults of check-netflix-dpad/verdict.ps1).
# A known red step is not in this script: it is the `excluded` field of the item `check-netflix-dpad#<step>` of tools/coverage-map.json,
# read at the start (Get-MapExclusions). tools/coverage-map.json has an item for each step here (tools/test-coverage-map.ps1).
$Steps = @('setup', '1', '2', '3', '4', '5', '6', '7', '8', '9', '10', '11', '12', '13', '14', '15', '16', '17', 'cleanup', 'end')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
# Records { step, message, abort }: the step is the one current when the problem was raised (`Enter-Step`).
$problems = New-Object System.Collections.Generic.List[object]
$stepRecord = New-StepRecord -Problems $problems
$enteredSteps = $stepRecord.Begun
# { id, at } per Enter-Step (`at` ms since the epoch UTC, the clock of the page's `Date.now()`): which step a stray key of the page came in (ticket 8.19).
$stepStarts = New-Object System.Collections.Generic.List[object]
$script:currentStep = 'setup'
# Where the catch of the run found it, or '' when the run got to its end.
$script:stoppedIn = ''
$script:breakStepEntered = $false
$allowed = @('appIconMissing', 'backTimeout', 'trustedKeyRejected', 'pauseResolved')
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$sourceProfile = Join-Path $profilesRoot 'netflix'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('netflix-dpad-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$focusSource = Join-Path $repoRoot 'web\page\runtime\focus.ts'
$textFocusSource = Join-Path $repoRoot 'web\page\runtime\text-focus.ts'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-netflix-dpad-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$utf8 = New-Object System.Text.UTF8Encoding $false
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) Add-ProblemRecord -Message $Message } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses }
$script:notApplicable = ''
# The run goes on without a gate, so this reason gives code 2 only at the very end, and never hides a problem.
$script:noGate = ''
# Step 17 found the profile gate twice instead of the login page (story 7.39, DW-113): code 2 at the end, the same way.
$script:loginGap = ''
$runIds = New-Object System.Collections.Generic.List[int]
$injectPower = Join-Path $PSScriptRoot 'inject-power.ps1'

# Parts of step 15 that could not run: with -EpisodePrompts they give code 2 at the very end, and never hide a problem.
$promptGaps = New-Object System.Collections.Generic.List[string]

# Guard: this script only ever writes to its own copy of the profile.
if ((Split-Path -Leaf $profileDir) -ne 'netflix-dpad-check' -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }

function Write-DpadSteps {
    # AD-22: one STEP line for each step of $Steps, in its order, from the facts of the run (Get-DpadStepResults); it prints nothing else.
    # -Facts are the named parameters of Get-DpadStepResults after -Steps. A step with no result in the table is printed by Write-UnfinishedSteps of the
    # module (ticket 6.2): the result that goes with the reason of the stop text (with -CouldNotRun, of Facts.Reason), FAIL when there is none.
    param([hashtable]$Facts, [System.Collections.Generic.HashSet[string]]$Ledger = $null)
    if ($null -eq $Ledger) { $Ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal) }
    $r = Get-DpadStepResults -Steps $Steps @Facts
    $unfinishedReason = if ($Facts.ContainsKey('CouldNotRun') -and $Facts['CouldNotRun']) { [string]$Facts['Reason'] } else { (Get-StopReason -Text ([string]$Facts['NotApplicable'])).Reason }
    if ($r.ContainsKey('setup')) { Write-StepResult -Id 'setup' -Result $r['setup'].result -Reason $r['setup'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('setup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('1')) { Write-StepResult -Id '1' -Result $r['1'].result -Reason $r['1'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('1') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('2')) { Write-StepResult -Id '2' -Result $r['2'].result -Reason $r['2'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('2') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('3')) { Write-StepResult -Id '3' -Result $r['3'].result -Reason $r['3'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('3') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('4')) { Write-StepResult -Id '4' -Result $r['4'].result -Reason $r['4'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('4') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('5')) { Write-StepResult -Id '5' -Result $r['5'].result -Reason $r['5'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('5') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('6')) { Write-StepResult -Id '6' -Result $r['6'].result -Reason $r['6'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('6') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('7')) { Write-StepResult -Id '7' -Result $r['7'].result -Reason $r['7'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('7') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('8')) { Write-StepResult -Id '8' -Result $r['8'].result -Reason $r['8'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('8') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('9')) { Write-StepResult -Id '9' -Result $r['9'].result -Reason $r['9'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('9') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('10')) { Write-StepResult -Id '10' -Result $r['10'].result -Reason $r['10'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('10') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('11')) { Write-StepResult -Id '11' -Result $r['11'].result -Reason $r['11'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('11') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('12')) { Write-StepResult -Id '12' -Result $r['12'].result -Reason $r['12'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('12') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('13')) { Write-StepResult -Id '13' -Result $r['13'].result -Reason $r['13'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('13') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('14')) { Write-StepResult -Id '14' -Result $r['14'].result -Reason $r['14'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('14') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('15')) { Write-StepResult -Id '15' -Result $r['15'].result -Reason $r['15'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('15') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('16')) { Write-StepResult -Id '16' -Result $r['16'].result -Reason $r['16'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('16') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('17')) { Write-StepResult -Id '17' -Result $r['17'].result -Reason $r['17'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('17') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('cleanup')) { Write-StepResult -Id 'cleanup' -Result $r['cleanup'].result -Reason $r['cleanup'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('cleanup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('end')) { Write-StepResult -Id 'end' -Result $r['end'].result -Reason $r['end'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('end') -Ledger $Ledger -Reason $unfinishedReason }
}

function Stop-CouldNotRun {
    # Before the run starts anything: -StepReason ('lock', 'no-profile', 'busy' or 'no-build') is the reason of the STEP lines (AD-22), which come before the VERDICT line;
    # with none they are FAIL lines (Write-UnfinishedSteps, ticket 6.2).
    param([string]$Reason, [string]$StepReason = '')
    Write-DpadSteps -Facts @{ CouldNotRun = $true; Reason = $StepReason } -Ledger $stepLedger
    Write-Host "VERDICT not applicable: $Reason"
    exit 2
}

function Stop-NotApplicable {
    # Inside the run: `finally` still has to clean up, so this leaves through the catch.
    param([string]$Reason)
    $script:notApplicable = $Reason
    throw "not applicable: $Reason"
}

function Add-ProblemRecord {
    param([string]$Message, [switch]$Abort)
    $problems.Add([pscustomobject]@{ step = [string]$script:currentStep; message = $Message; abort = [bool]$Abort })
}

function Problem {
    param([string]$Message)
    Add-ProblemRecord -Message $Message
    $exclusion = Find-StepExclusion -Id $script:currentStep -Excluded $mapExcluded -Message $Message
    $line = if ($null -ne $exclusion) { '  PROBLEM (excluded {0}, {1}): {2}' -f $exclusion.step, $exclusion.dw, $Message } else { "  PROBLEM: $Message" }
    # The cleanup actions call it: a log that cannot be written must not skip the rest of an action.
    try { Note $line } catch { Write-Host $line }
}

function Enter-Step {
    # Every step header: the line it always printed, the step its problems belong to, and the record that it ran.
    param([string]$Id, [string]$Title)
    $script:currentStep = $Id
    Start-StepPart -Id $Id
    $stepStarts.Add([pscustomobject]@{ id = $Id; at = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() })
    Note "=== $Id. $Title ==="
    if ($BreakStep.Length -gt 0 -and $Id -ceq $BreakStep) {
        $script:breakStepEntered = $true
        Problem "deliberately broken assertion (-BreakStep $Id)"
    }
}

# Helpers, page expressions and steps: tools/check-netflix-dpad/, dot-sourced into this scope. A missing file, or one that
# does not parse, stops the run here, before the lock wait, the profile copy or apps.json; tools/check-dpad-verdict.ps1 checks the list against the lines below.
# AD-22 (DW-451, backlog-42): a stop here, and the one of the map below, prints one STEP FAIL line for each step first (Write-UnfinishedSteps), then its message; the exit code is 1.
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
$dpadFiles = @('helpers.ps1', 'page-expressions.ps1', 'verdict.ps1', 'steps-01-02-start-gate.ps1', 'steps-03-07-browse.ps1', 'steps-08-10-keys-cursor-mouse.ps1', 'steps-11-search.ps1', 'steps-12-13-errors-back.ps1', 'steps-14-watch-panel.ps1', 'steps-14-watch-levels.ps1', 'steps-14-watch-keys.ps1', 'steps-15-episode-prompts.ps1', 'steps-16-17-home-restart.ps1')
foreach ($dpadFile in $dpadFiles) {
    $dpadPath = Join-Path $dpadDir $dpadFile
    if (-not (Test-Path -LiteralPath $dpadPath)) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger; Write-Host "missing $dpadPath"; exit 1 }
    $dpadErrors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($dpadPath, [ref]$null, [ref]$dpadErrors)
    if ($dpadErrors.Count -gt 0) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger; Write-Host ("parse errors in {0}: {1} (line {2})" -f $dpadPath, $dpadErrors[0].Message, $dpadErrors[0].Extent.StartLineNumber); exit 1 }
}
. (Join-Path $dpadDir 'helpers.ps1')
. (Join-Path $dpadDir 'page-expressions.ps1')
. (Join-Path $dpadDir 'verdict.ps1')
# The known red steps are the `excluded` fields of the map (AD-22); a map that cannot be read, or an entry that is wrong, stops the run before it starts.
$mapCheck = try { Get-MapExclusions -MapText ([System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'coverage-map.json'))) -Steps $Steps } catch { New-Object PSObject -Property ([ordered]@{ entries = @(); problems = @('the map cannot be read: ' + $_.Exception.Message) }) }
if (@($mapCheck.problems).Count -gt 0) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger; Write-Host ('map: ' + (@($mapCheck.problems) -join '; ')); exit 1 }
$mapExcluded = @($mapCheck.entries)

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "page\drivers\$Service\manifest.json"))) { Stop-CouldNotRun "the publish has no manifest of the $Service driver" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
if (-not (Test-Path -LiteralPath $inputPath)) { Stop-CouldNotRun "$inputPath does not exist" }
if (-not (Test-Path -LiteralPath $focusSource)) { Stop-CouldNotRun "$focusSource does not exist" }
$ringMatch = [regex]::Match((Get-Content -LiteralPath $focusSource -Raw -Encoding UTF8), "FOCUS_RING = '([^']+)'")
if (-not $ringMatch.Success) { Stop-CouldNotRun "no FOCUS_RING in $focusSource" }
$insetMatch = [regex]::Match((Get-Content -LiteralPath $focusSource -Raw -Encoding UTF8), "FOCUS_RING_INSET = '([^']+)'")
if (-not $insetMatch.Success) { Stop-CouldNotRun "no FOCUS_RING_INSET in $focusSource" }
if (-not (Test-Path -LiteralPath $textFocusSource)) { Stop-CouldNotRun "$textFocusSource does not exist" }
$textFocusText = Get-Content -LiteralPath $textFocusSource -Raw -Encoding UTF8
$caretMatch = [regex]::Match($textFocusText, "INPUT_ACTIVE_CARET = '#([0-9A-F]{6})'")
$lineMatch = [regex]::Match($textFocusText, "INPUT_ACTIVE_UNDERLINE = 'inset 0 -2px 0 #([0-9A-F]{6})'")
if (-not $caretMatch.Success -or -not $lineMatch.Success) { Stop-CouldNotRun "no input-active token in $textFocusSource" }
# The computed form of the tokens, which is what the browser reports.
function ConvertTo-Rgb { param([string]$Hex) return 'rgb({0}, {1}, {2})' -f [Convert]::ToInt32($Hex.Substring(0, 2), 16), [Convert]::ToInt32($Hex.Substring(2, 2), 16), [Convert]::ToInt32($Hex.Substring(4, 2), 16) }
$InputActiveCaret = ConvertTo-Rgb -Hex $caretMatch.Groups[1].Value
$InputActiveShadow = '{0} 0px -2px 0px 0px inset' -f (ConvertTo-Rgb -Hex $lineMatch.Groups[1].Value)
$StateExpression = $StateTemplate.Replace('__RING__', $ringMatch.Groups[1].Value).Replace('__KEY__', $LastProfileKey)
$RingedJbvExpression = $RingedJbvTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
$MarkExpression = $MarkTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
$MouseTargetExpression = $MouseTargetTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
$WatchProbeExpression = $WatchProbeTemplate.Replace('__RING_INSET__', $insetMatch.Groups[1].Value).Replace('__RING__', $ringMatch.Groups[1].Value)
$WatchDomExpression = $WatchDomTemplate.Replace('__RING_INSET__', $insetMatch.Groups[1].Value).Replace('__RING__', $ringMatch.Groups[1].Value)
# The guard reads no ring, so it takes no token.
$WatchPromptGuardExpression = $WatchPromptGuardTemplate
$PromptWatchExpression = $PromptWatchTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
# The wait can be long, so the checks of what it may overwrite come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
if (-not (Test-Path -LiteralPath $sourceProfile)) { Stop-CouldNotRun "no profile to copy: $sourceProfile" -StepReason 'no-profile' }
if (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Stop-CouldNotRun "$sourceProfile is in use; close its browser and retry" -StepReason 'busy' }
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" -StepReason 'busy' }

$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$vks = @{}
foreach ($kind in 'left', 'right', 'up', 'down', 'ok', 'home', 'back') {
    $vks[$kind] = Get-KeyCode -Kind $kind
    if ($null -eq $vks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
}

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; browser = $Browser }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Netflix D-pad check'; icon = 'netflix.png'; service = $Service; browser = $Browser; cdpPort = $CdpPort }
$app = $null
$summary = $null
try {
    Note "install copy $installApp"
    [void](New-Item -ItemType Directory -Path $installRoot -Force)
    Copy-Item -LiteralPath $publishDir -Destination $installApp -Recurse -Force

    Remove-TestProfile
    Note 'copying profiles\netflix'
    Copy-Profile

    Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue

    . (Join-Path $dpadDir 'steps-01-02-start-gate.ps1')
    . (Join-Path $dpadDir 'steps-03-07-browse.ps1')
    . (Join-Path $dpadDir 'steps-08-10-keys-cursor-mouse.ps1')
    . (Join-Path $dpadDir 'steps-11-search.ps1')
    . (Join-Path $dpadDir 'steps-12-13-errors-back.ps1')
    . (Join-Path $dpadDir 'steps-14-watch-panel.ps1')
    . (Join-Path $dpadDir 'steps-14-watch-levels.ps1')
    . (Join-Path $dpadDir 'steps-14-watch-keys.ps1')
    . (Join-Path $dpadDir 'steps-15-episode-prompts.ps1')
    . (Join-Path $dpadDir 'steps-16-17-home-restart.ps1')
}
catch {
    $script:stoppedIn = $script:currentStep
    if ($script:notApplicable.Length -eq 0) { Add-ProblemRecord -Abort -Message ('run aborted: ' + $_.Exception.Message) }
}
finally {
    # Problems of the cleanup belong to no step, so they always count.
    $script:currentStep = 'cleanup'
    Invoke-RunCleanup -Actions @(
        {
            try {
                # Its own catch: after a failed close the loop below still stops the app, and the profile copy still goes.
                try {
                    if ($null -ne $app -and -not $app.HasExited) {
                        [void]$app.CloseMainWindow()
                        if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
                    }
                }
                catch { Problem ('cleanup: ' + $_.Exception.Message) }
                foreach ($process in @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue)) {
                    $path = try { $process.Path } catch { $null }
                    if ($null -ne $path -and $path.StartsWith($installApp, [StringComparison]::OrdinalIgnoreCase)) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
                }
                Remove-TestProfile
            }
            catch { Problem ('cleanup: ' + $_.Exception.Message) }
        },
        {
            if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
        },
        {
            if (Test-Path -LiteralPath $installRoot) {
                [void](Wait-For -Seconds 15 -Condition { Remove-Item -LiteralPath $installRoot -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $installRoot) })
                if (Test-Path -LiteralPath $installRoot) { Note "install copy left behind: $installRoot" }
            }
        }
    ) -OnProblem { param($Message) Problem $Message }
}

# After the run: these problems belong to no step, so they always count.
$script:currentStep = 'end'
if ($BreakStep.Length -gt 0 -and -not $script:breakStepEntered) {
    # A run that stopped as not applicable before that step proves nothing about the gate, so it keeps its code 2.
    if ($script:notApplicable.Length -eq 0) { Problem "-BreakStep ${BreakStep}: the run never entered that step" }
    else { Note "-BreakStep ${BreakStep}: the run never entered that step, because it stopped as not applicable" }
}
foreach ($runId in $runIds) { Assert-NoProfileId -Text (@(Get-RunEntries -ProcessId $runId) | ConvertTo-Json -Compress -Depth 8) -Where "the app log of pid $runId" }
Assert-NoProfileId -Text ([System.IO.File]::ReadAllText($evidenceJsonl)) -Where 'measurements.jsonl'

# ToArray: Windows PowerShell 5.1 throws "argument types do not match" on `@($list)` of a List[object] as an argument.
$verdict = Get-DpadVerdict -Problems $problems.ToArray() -Excluded $mapExcluded -Entered @($enteredSteps) -StoppedIn $script:stoppedIn -NotApplicable $script:notApplicable -NoGate $script:noGate -PromptGaps $promptGaps.ToArray() -LoginGap $script:loginGap
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; code = $verdict.code; notApplicable = $script:notApplicable; noGate = $script:noGate; loginGap = $script:loginGap; problems = @($verdict.counted); excluded = @($verdict.excluded); results = $summary })
Write-DpadSteps -Facts @{ Problems = $problems.ToArray(); Entered = @($enteredSteps); StoppedIn = $script:stoppedIn; NotApplicable = $script:notApplicable; NoGate = $script:noGate; WatchKeysNotApplicable = [string]$watchKeysNotApplicable; EpisodePrompts = [bool]$EpisodePrompts; PromptGaps = $promptGaps.ToArray(); LoginGap = $script:loginGap } -Ledger $stepLedger

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
$color = @{ 'FAIL' = 'Red'; 'not applicable' = 'Yellow'; 'PASS' = 'Green' }[$verdict.status]
if ($verdict.code -ne 0) { Write-Host $verdict.headline -ForegroundColor $color }
else {
    $promptWords = if ($episodePromptsRan) { 'the ring stood on the skip and next-episode buttons with no key, OK used each one with no trusted key and paused again once they were gone, the click on the next episode stopped at the probe, and the account went back to its episode and position' } else { 'the episode prompts did not run (no -EpisodePrompts)' }
    $restartWords = if ($startScreen -ceq 'gate') { 'a restart' } else { 'a restart that drew no gate of its own, so on /profiles of the probe' }
    $watchWords = if ($watchKeysRan) { 'on /watch OK paused and resumed, the side arrows skipped 10 s, a held arrow sent one key per action and skipped at least 3 times, up did nothing, down showed the control bar with the ring on play/pause, right walked the ring along the row, OK on the audio and subtitle button opened the panel with one inset ring on the subtitle selection, Back closed it and a second Back hid the bar, and the page got no key outside the list' } elseif ($null -ne $watchKeysStopped) { "the keys on /watch stopped at the panel ($watchKeysStopped)" } else { "the keys on /watch did not run ($watchKeysNotApplicable)" }
    $backWords = if ($backWatchRan) { 'the modal, the title, the search and the player' } else { 'the modal, the title and the search (no progress-card, so the player did not run)' }
    if ($mapExcluded.Count -eq 0) {
        $passWords = "the ring stood on the remembered profile with no key and no click, through a new document, a synthetic wake and $restartWords, and on the main action of the error screens and the login page; the ring moved over rows and cards with the carousel, a held arrow matched its deliveries, OK opened the card, the ring stayed in the modal and came back to the clicked card, raw keys did nothing, the idle cursor hid, the mouse worked, the ring reached the header, the search field and the results with no focusin under the ring on the walks checked and one on each OK into the field, Back left $backWords and went out to the shell from the root screens and from a busy page, $watchWords, $promptWords, and the page saw no [MediaStation] entry and no keydown outside the player on any of its documents up to each navigation."
    }
    else {
        # One claim per step, so a claim of an excluded step (or of a step with an excluded sub-step) is left out.
        $claims = @(
            @{ step = '2'; text = 'the ring stood on the remembered profile with no key and no click, through a new document and a synthetic wake' },
            @{ step = '4'; text = 'the ring moved over rows' },
            @{ step = '5'; text = 'the ring moved over cards with the carousel' },
            @{ step = '6'; text = 'a held arrow matched its deliveries' },
            @{ step = '7'; text = 'OK opened the card, the ring stayed in the modal and came back to the clicked card' },
            @{ step = '8'; text = 'raw keys did nothing' },
            @{ step = '9'; text = 'the idle cursor hid' },
            @{ step = '10'; text = 'the mouse worked' },
            @{ step = '11'; text = 'the ring reached the header, the search field and the results with no focusin under the ring on the walks checked and one on each OK into the field' },
            @{ step = '12'; text = 'the ring stood on the main action of the error screens' },
            @{ step = '13'; text = "Back left $backWords and went out to the shell from the root screens and from a busy page" },
            @{ step = '14'; text = $watchWords },
            @{ step = '15'; text = $promptWords },
            @{ step = '16'; text = 'the page saw no [MediaStation] entry and no keydown outside the player on any of its documents up to each navigation' },
            @{ step = '17'; text = "the ring stood on the remembered profile after $restartWords and on the main action of the login page" }
        )
        $kept = @(Get-PassClaims -Claims $claims -Excluded $mapExcluded)
        $passWords = 'on the steps that are not excluded, {0}. Excluded, so not claimed here: {1}' -f ($kept -join '; '), $verdict.excludedNames
    }
    Write-Host ('{0}: {1}' -f $verdict.headline, $passWords) -ForegroundColor $color
}
$verdict.counted | ForEach-Object { Write-Host ('  - ' + $_) }
$verdict.reasons | ForEach-Object { Write-Host ('  not applicable: ' + $_) }
$verdict.excludedLines | ForEach-Object { Write-Host ('  ' + $_) -ForegroundColor DarkYellow }
exit $verdict.code
