<#
.SYNOPSIS
    Story 6.5 check: after a MediaStation crash BrowserHost adopts the live Edge (ProbeExisting) and a synthetic wake
    renews its CDP session (RenewSession), live on this machine. Story 7.32 (DW-72): the adoption asks the page, and a
    document loaded while MediaStation was down gets one silent reload. Ticket 12.3 (AD-10, DW-160): a kiosk that Home on
    the remote took to a page outside the app while MediaStation was down gets one navigation back to `startUrl`.
    Ticket 11.6 (AD-10, DW-203, DW-204, DW-205): the new tab page, network error pages, a Renew after the hello on a page outside
    the app and a navigation that gets no reply end as `pageNavigated` or `pageNavigateFailed`, never as `helloTimeout`.

.DESCRIPTION
    Runs in a data root of its own (ticket 11.5, AD-17): a copy of the published app under `<tmp>\app\current` with an
    `install.json` beside it that names `<tmp>\data`, so the `config\`, the profiles and the log are the check's, never the
    user's (the user's `config\` is hashed before and after, and the user's log must hold no `start` of the check's
    processes). Throwaway web tile `browserhost-check` (service `-Service`, default netflix; cdpPort 9237) with its own profile
    `<tmp>\data\profiles\browserhost-check`, deleted before and after the run. The published MediaStation runs with the
    harness off. While `foreground.lock` of the pause measurement names a live process the script waits (at most
    -LockWaitMinutes), because a live browser check needs the foreground.

      1. Start MediaStation, OK on the tile, wait for `pageHello`; Home.
      2. Kill MediaStation (`Stop-Process -Force`); Edge stays alive (no job object). Record the profile's root PIDs.
      3. Start MediaStation again and assert:
         - the profile's browser root set is unchanged (one root, same PID);
         - the new run logs `probeExisting {adopted}`, `appAdopted`, `cdpConnected {adopted: true}` and
           `audioRuleApplied {rootPid, muted: true}` for that root, and no `appLaunch`;
         - the adoption's question to the page (story 7.32) gives `adoptionProbed {result: unhandled, action: ready}` (so
           not `foreign`), and the run has no `pageReloaded` and no `pageNavigated {trigger: adoption}` (the document from
           step 1 has PageRuntime and is on the app's origin);
         - the Edge window IsIconic and IsWindowVisible;
         - the shell is foreground within 5 s.
         Screenshot `after-adoption.png`.
      4. PostMessage a synthetic WM_POWERBROADCAST/PBT_APMRESUMEAUTOMATIC to the MediaStation window and assert
         `systemResumed`, `renewSession {renewing}`, `cdpReconnected {trigger: renewSession}`, still one root with the
         same PID, and the shell still foreground. Screenshot `after-renew.png`.
      5. OK on the tile: the Edge window is foreground; F5 (fallback Ctrl+R) in it gives a new `pageHello` from the
         renewed session.
      6. Adoption of a document without PageRuntime (story 7.32, DW-72): Home, kill MediaStation again, then the tool's
         own short CDP connection runs `location.reload()` in the main frame and waits for a new document (another
         `performance.timeOrigin`); with no MediaStation session attached, that document has no PageRuntime, which the
         tool records by delivering an empty envelope (`null` result). Start MediaStation and assert in that run's log:
         `probeExisting {adopted}`, one `adoptionProbed {result: noRuntime, action: reload}`, one
         `pageReloaded {trigger: adoption}`, no `pageNavigated {trigger: adoption}`, after the decision `pageHello`, then
         `pageSessionReady` and a `pauseResolved` with a `cmdId`, no `pageSessionReady` before the reload and no
         `cdpLost`. Screenshot `after-adoption-reload.png` (the shell on top, Edge minimized). Then OK on the tile brings
         the Edge window to the foreground and a Right arrow gives a new `pageActionDelivered`; screenshot
         `after-adoption-reload-action.png`.
      7. Adoption of a document outside the app (ticket 12.3, AD-10 "Dokument spoza aplikacji"): with the Edge window on
         top, kill MediaStation again and send VK_BROWSER_HOME (0xAC) to the Edge window, as the remote's Home does
         while the LL hook is gone; wait at most 10 s until `/json/list` shows a page outside the origin of the
         manifest's `startUrl`. When Home leaves the page on the app's origin, the tool's own CDP connection sets
         `location.href = 'about:blank'` and the evidence records which way was taken. For Edge's new tab page
         `/json/list` says `edge://newtab/` while the main frame's document is `https://ntp.msn.com/...`, so the tool then
         reads both origins (the document's through its own CDP connection, `location.href`) until they hold for 2 s, at
         most 10 s, and records every foreign origin it saw. Start MediaStation and assert in that run's log:
         `probeExisting {adopted}`, one `adoptionProbed {result: foreign, action: navigate, origin}` with one of those
         origins and no path or query, one `pageNavigated {trigger: adoption}`, no `pageReloaded`, after the decision
         `pageHello`, then `pageSessionReady` and a `pauseResolved` with a `cmdId`, no `pageSessionReady` before the
         decision and no `cdpLost`. Screenshot `after-foreign-adoption.png` (the shell on top, Edge minimized). Then OK on
         the tile brings the Edge window to the foreground, `/json/list` shows a page on the origin of `startUrl`, and a
         Right arrow gives a new `pageActionDelivered`; screenshot `after-foreign-adoption-ok.png`.
      8. The adoption window (ticket 11.5, AD-14 "Okno adopcji", AD-13 "Wlasne CDP kontroli", DW-191, DW-192, DW-216): the
         tile `browserhost-check-slow` (service `browserhost-slow`) has a manifest written into the copy whose start page is
         `https://browserhost-slow.mediastation.invalid/` (the product's validation is unchanged). The check closes the browser
         of step 7 and starts a browser of its own with the argument list of `BrowserLaunch.BuildArguments` (the profile of the
         tile under `<tmp>\data\profiles`, port 9237, `--kiosk`, `about:blank`), then a process of its own with a CDP Fetch
         interceptor that holds the document request of that origin for 8 s; only then MediaStation starts and adopts that
         browser, finds `about:blank` and navigates it to the start page, which the interceptor answers after 8 s. At once
         after the shell is up the check sends OK, 500 ms later Right, 500 ms later Back, so they land in the wait for the slow
         page's `hello`. The run must log `adoptionProbed {foreign, navigate, origin: about:}` and `appAdopted` with the root of
         the check's browser, one `pageNavigated {trigger: adoption}` at least 7 s after the probe, exactly one `backTimeout` on
         info with `reason: adoptionPending`, no warning from `pauseResolved`, `closeResolved` or any `page*Dropped` entry (each
         with `result`; the counts and results are in the evidence), no `adoptionWindowExpired`, `appLaunch`,
         `browserStartFailed` or `pageNavigateFailed`, then `pageHello` and `pageSessionReady`. The interceptor's file
         `fetch-holds.jsonl` in the evidence must hold exactly one held and answered document of that origin, held at least
         8 s. The branch of OK (`starting`: OK came before the probe's fact, `resumed`: after it) is recorded; both give the
         same assertions. Then OK shows the page and Right reaches it.
      9. Documents outside the app (ticket 11.6, AD-10 "Dokument spoza aplikacji", DW-203, DW-204, DW-205), on the browser and the manifest of step 8:
         MediaStation is killed (`Stop-Process -Force`, the browser stays), the check's own CDP (`Page.navigate`, one short connection) takes the page
         to the case's document, and the next run adopts it; the interceptor of the case (`-DelayMs 1000`, its file `fetch-holds-<case>.jsonl`) answers
         the one navigation of the adoption. Every adopting run logs `probeExisting {adopted}` and `appAdopted` with the root of the check's browser, one
         `adoptionProbed {foreign, navigate, origin, target}`, no `appLaunch`, `pageReloaded` and no `cdpLost {reason: helloTimeout}`, and `pageHello` and
         `pageSessionReady` only after the decision; the log never carries the path of an address (nothing of `dw-204` in `mediastation.jsonl`).
           9a  the new tab page (`edge://newtab/`; the origins it shows are recorded as in step 7): `target: startUrl`, one `pageNavigated {trigger: adoption}`.
               Its interceptor starts on that page (`-IncludeNewTab`).
           9b  a network error page of `http://127.0.0.1:49151/` (a port without a listener, not on Chromium's blocked list; port 1 gives
               `net::ERR_UNSAFE_PORT` and no error page): `origin: chrome-error:`, `target: startUrl`, `unreachableOrigin: http://127.0.0.1:49151`.
           9c  a network error page of `<origin>/watch/dw-204?case=9c` (the name does not resolve without the interceptor): `target: unreachableUrl`,
               `unreachableOrigin: <origin>`; the one held document is exactly that address, so the navigation went to the whole `unreachableUrl`.
           9d  the same run after its `hello`: the page is taken to `about:blank`, a synthetic resume (as in step 4) renews the session, and the reconnect
               logs `cdpReconnected {renewSession}`, `cdpDocumentForeign {trigger: renewSession, origin: about:, target: startUrl}`, one `pageNavigated
               {trigger: renewSession}`, then `pageHello` and `pageSessionReady` (never before the navigation); the second held document is `<origin>/`.
           9e  `about:blank` and a document held for cdpReconnectTimeout + 15 s: one `pageNavigateFailed {trigger: adoption, reason: navigateTimeout}`
               between cdpReconnectTimeout - 1 s and + 5 s after `adoptionProbed`, one `cdpLost {reason: navigateFailed}`, the tile `failed`, no
               `pageNavigated`; the only warnings are those three and `appIconMissing`. The check waits for the interceptor's answer.
         The check waits for the error pages of 9b and 9c through its own CDP, `Page.getFrameTree` (the source the product reads): the main frame's url
         starts with `chrome-error://` and its `unreachableUrl` has the origin of the address it navigated to. `/json/list` and `location.href` show the address
         that failed on such a page, never `chrome-error://`, so they are not used there (E2E 2). Before the adoption of 9c the frame is read once more: Chromium
         reloads an error page by itself after a while, and a reload once the interceptor runs would load the held document, so the case would score the
         wrong run (the run aborts with that reason).
         If Edge refuses `Page.navigate` to a page of a case (for example `edge://newtab/`) the run aborts with that reason; the E2E stage then records the case
         as not covered (AD-13 "Odrzucone"), the product is not worked around.
     10. Close MediaStation, the interceptor (by its pid) and the profile's browser tree. The certificate stores and the Edge
         policy keys are read before step 1 and after the cleanup: a changed policy or an added certificate with a name of the
         check is a problem; other added certificates are notes in the evidence (Windows updates its root store by itself).
    Warnings and errors fail the run in every adopting run (steps 3-5, step 6, step 7, step 8 and the runs of step 9; 9e allows its three).
    Evidence (`measurements.jsonl`, screenshots, `mediastation.jsonl` = the log of the check's own data root) goes to
    `logs\browserhost-adopt-evidence-<ts>` of the user's data root unless -EvidenceDir says otherwise.
    Branches that cannot occur live (they have unit tests only): the window running out (DW-190: the host always ends the
    wait with a verdict), a Renew or a drop while the adoption question is open (DW-137: 1-2 ms), `closeResolved {timeout}`
    in the window (a close comes only from the tile's AppMenu), a `*Dropped` entry in the window (it depends on whether
    Chromium runs `evaluate` in the old document or waits for the navigation; it is written when it happens, not required).
    Ticket 11.6 branches that have unit tests only: a `Page.reload` that gets no reply (`pageReloadFailed {reloadTimeout}`; the reload of the adoption
    needs a document without PageRuntime during a hold, which the check does not keep at the reload), a drop of the channel (`cdpClosed`) after the
    `hello` on a foreign document (the check only renews), a foreign document without a target (a `Reload`, not reachable from the code), and DW-206
    (`netflix.com`, `www.netflix.com.` on the shipped manifest), because the evidence cannot be a visit to the real Netflix outside steps 1-7.
    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (the pause measurement holds `foreground.lock`, no Edge, port 9237
    busy, something listens on 127.0.0.1:49151, no publish, a MediaStation of the user already runs or holds the instance mutex).

    Steps (AD-22): `$Steps` is `1` to `10` (the steps above; the sub-steps 9a to 9e belong to step 9). Step 10 is the cleanup in the `finally`
    block: it runs also after `run aborted`, so it has its own result. The run prints one `STEP <id> PASS|FAIL|COULD-NOT-RUN <reason>` line for each step,
    before the `Evidence:` line and the `FAIL (<n> problems)` or `PASS:` line. Steps 1 to 9 are FAIL when `$problems` grew during the step, step 10
    when it grew in the `finally` block. A run that ends early prints the lines it lacks: the step at work gets FAIL (after `run aborted`), each
    other step before 10 gets FAIL too (no reason is known); the line of step 10 comes last. A run that could not run prints a line for each step before the `VERDICT could not run` line (COULD-NOT-RUN with the reason `lock` while foreground.lock is held, `busy` when MediaStation or a port is in use, else FAIL). tools/coverage-map.json has an item for each step.

.PARAMETER Service
    The `service` of the generated tile (default `netflix`); the published `page\drivers\<service>\manifest.json` must
    exist. The e2e suite (`check-browserhost-e2e.ps1`) passes its test-only sample driver here.

.PARAMETER EvidenceDir
    The evidence folder (default `logs\browserhost-adopt-evidence-<ts>`).

.PARAMETER LockWaitMinutes
    How long to wait for a `foreground.lock` held by the pause measurement before stopping as could-not-run (default 240).

.PARAMETER SelfTest
    Runs the rules of the module and the scoring of steps 8 and 9 on artificial log entries and holds, with no application, no
    browser and no interceptor; each case prints one `CASE PASS|FAIL <case>` line (Write-CaseResult). It runs this script once as a child
    of this edition with no MediaStation.exe (exit 2, one `VERDICT could not run` line) and checks the `STEP <id> FAIL` lines of that run in the case `steps: no MediaStation.exe` (AD-22). The case
    `step 9: only the interceptor of 9a takes the new tab page` runs the calls of the interceptor of step 9 with a stand-in. Exit code 0 only when every case passes.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-adopt.ps1
#>
param(
    [string]$MediaStation = '',
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [string]$Service = 'netflix',
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps of the live run, in order (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('1', '2', '3', '4', '5', '6', '7', '8', '9', '10')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'

$AppId = 'browserhost-check'
$SlowAppId = 'browserhost-check-slow'
$SlowService = 'browserhost-slow'
$CdpPort = 9237
# Step 9b: a port without a listener that Chromium does not block. Port 1 is on its restricted list (net::ERR_UNSAFE_PORT: no connection, no error page); 49151 is
# not on it and lies below the Windows dynamic range (49152+), so nothing of this machine takes it by itself.
$ErrorPort = 49151
$ErrorOrigin = "http://127.0.0.1:$ErrorPort"
$WM_POWERBROADCAST = 0x0218
$PBT_APMRESUMEAUTOMATIC = 0x0012

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('BrowserAdopt.Native' -as [type])) {
    Add-Type -Namespace BrowserAdopt -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll", SetLastError = true)] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
'@
}

$native = [BrowserAdopt.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
$allowed = @('appIconMissing')
# The check's own data root (AD-17): the copy of the app, its install.json, the config, the profiles and the log all live under $tmp.
$userDataRoot = Join-Path $env:LOCALAPPDATA 'MediaStation'
$userLogsDir = Join-Path $userDataRoot 'logs'
$stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("ms-check-adopt-{0}-{1}" -f $stamp, $PID)
$dataRoot = Join-Path $tmp 'data'
$appDir = Join-Path $tmp 'app\current'
$checkLogsDir = Join-Path $dataRoot 'logs'
$profilesRoot = Join-Path $dataRoot 'profiles'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $userLogsDir ('browserhost-adopt-evidence-' + $stamp) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$userConfigDir = Join-Path $userDataRoot 'config'
$lockPath = Join-Path $userDataRoot 'pause-measure\foreground.lock'
$MutexName = 'Local\MediaStation.SingleInstance'
Set-CheckContext -LogsDir $checkLogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses -ProfileDir $profileDir }
$utf8 = New-Object System.Text.UTF8Encoding $false

# Guard: this script only ever touches its own throwaway profile.
if ($AppId -eq 'netflix' -or (Split-Path -Leaf $profileDir) -ne 'browserhost-check') { throw "Refusing to use profile $profileDir." }

$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]'

function Write-MissingSteps {
    # A run that ends early still gives every declared step its line (AD-22), by the rule of Write-UnfinishedSteps in the module: -InProgress (the step at work,
    # '' for none) FAIL, each other step without a line COULD-NOT-RUN with -Reason ('lock' or 'busy'), or FAIL when there is no -Reason.
    # -Except is a step that has its own line later (step 10, the finally block). After a full run it writes nothing.
    param([string]$InProgress = '', [string]$Reason = '', [string]$Except = '')
    Write-UnfinishedSteps -Steps @($Steps | Where-Object { $_ -cne $Except }) -Ledger $stepLedger -InProgress $InProgress -Reason $Reason
}

function Stop-CouldNotRun {
    # Every "could not run" of this script ends here: the missing STEP lines, then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-MissingSteps -InProgress '' -Reason $StepReason
    Write-Host "VERDICT could not run: $Reason"
    exit 2
}

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }

function Send-Chord {
    param([byte]$Modifier, [byte]$Vk)
    $native::keybd_event($Modifier, 0, 0, [UIntPtr]::Zero)
    Send-Key -Vk $Vk
    $native::keybd_event($Modifier, 0, 2, [UIntPtr]::Zero)
}

function Get-Ts {
    param([object]$Entry)
    if ($Entry.ts -is [DateTime]) { return [DateTimeOffset]::new([DateTime]::SpecifyKind($Entry.ts, 'Utc')) }
    return [DateTimeOffset]::Parse([string]$Entry.ts, [Globalization.CultureInfo]::InvariantCulture)
}

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Get-ProfileRoots {
    return @(Get-ProfileProcesses -ProfileDir $profileDir | Where-Object { $_.CommandLine -notmatch ' --type=' } | ForEach-Object { [int]$_.ProcessId } | Sort-Object)
}

function Remove-TestProfile {
    Stop-Profile
    if (Test-Path -LiteralPath $profileDir) {
        [void](Wait-For -Seconds 10 -Condition { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $profileDir) })
        if (Test-Path -LiteralPath $profileDir) { throw "Could not delete $profileDir." }
    }
}

function Start-Run {
    $app = Start-Process -FilePath $appExe -PassThru
    Note ("MediaStation pid {0}" -f $app.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $app.Id })
    if (-not (Wait-For -Seconds 30 -Condition { $app.Refresh(); $app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'browserHostEnabled').Count -ne 1) { throw 'No browserHostEnabled entry: BrowserHost is not wired.' }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'devHarnessEnabled').Count -ne 0) { throw 'The dev harness is enabled.' }
    return $app
}

function Send-Ok {
    param($App)
    Start-Sleep -Seconds 2
    Set-Front -Handle (Get-ManagedShellHandle -App $App)
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk 0x0D
}

function Wait-Log {
    param($App, [string]$Msg, [double]$Seconds, [scriptblock]$Where = { $true })
    return Wait-For -Seconds $Seconds -Condition { @(Get-RunEntries -ProcessId $App.Id -Msg $Msg | Where-Object $Where).Count -ge 1 }
}

function Assert-Levels {
    param([string]$Stage, [object[]]$Entries)
    foreach ($entry in @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("{0}: unexpected log {1}: {2} {3}" -f $Stage, $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
}

function Test-ShellForeground {
    param($App, [double]$Seconds)
    $started = [DateTimeOffset]::UtcNow
    $ok = Wait-For -Seconds $Seconds -Condition { (Get-Foreground).pid -eq $App.Id }
    return [ordered]@{ ok = $ok; waitedMs = [int]([DateTimeOffset]::UtcNow - $started).TotalMilliseconds }
}

function Get-PageTarget {
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { $json = $client.DownloadString("http://127.0.0.1:$CdpPort/json/list") } finally { $client.Dispose() }
    # Not Select-SinglePageTarget: step 7 and case 9a wait for the new tab page, which is edge://newtab/ in /json/list.
    $pages = @(Select-PageTargets -Targets ($json | ConvertFrom-Json) -IncludeNewTab)
    if ($pages.Count -ne 1) { throw "expected one page target on port $CdpPort, found $($pages.Count)" }
    return $pages[0]
}

function Get-PageWebSocket { return [string](Get-PageTarget).webSocketDebuggerUrl }

function Get-PageUrl { return [string](Get-PageTarget).url }

function Get-UrlOrigin {
    # The product's log origin (MatchPattern.LogOrigin): scheme://host[:port] for http(s), the scheme with its colon for
    # any other scheme, $null for an unknown URL. Never a path or a query, so it is safe in the evidence.
    param([string]$Url)
    $uri = $null
    if ([string]::IsNullOrWhiteSpace($Url) -or -not [Uri]::TryCreate($Url, [UriKind]::Absolute, [ref]$uri)) { return $null }
    $scheme = $uri.Scheme.ToLowerInvariant()
    if ($scheme -ne 'http' -and $scheme -ne 'https') { return $scheme + ':' }
    if ($uri.IsDefaultPort) { return '{0}://{1}' -f $scheme, $uri.Host }
    return '{0}://{1}:{2}' -f $scheme, $uri.Host, $uri.Port
}

function Invoke-PageCdp {
    # The tool's own short-lived CDP connection and one command on the browser of the check (the one page target of the port); the reply with id 1 is the
    # only message without any domain enabled. Returns the reply's `result` object. The product's only Runtime.evaluate is the AD-7 transport in
    # BrowserHost.Transport.cs; the product's Page.navigate calls are the ones of AD-1.
    param([string]$Method, [hashtable]$Params, [int]$TimeoutMs = 10000)
    $cts = New-Object System.Threading.CancellationTokenSource $TimeoutMs
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    try {
        # GetResult on these tasks writes a VoidTaskResult to the pipeline, which would become part of the return value.
        [void]$socket.ConnectAsync([Uri](Get-PageWebSocket), $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = $Method; params = $Params } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $text = New-Object System.Text.StringBuilder
        do {
            $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
            [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
        } while (-not $received.EndOfMessage)
        $reply = $text.ToString() | ConvertFrom-Json
        if ($null -eq $reply.result) { throw ("$Method failed: " + $text.ToString()) }
        return $reply.result
    }
    finally {
        $socket.Abort(); $socket.Dispose()
        $cts.Dispose()
    }
}

function Invoke-PageEvaluate {
    # One Runtime.evaluate through Invoke-PageCdp: the value of the expression.
    param([string]$Expression)
    $result = Invoke-PageCdp -Method 'Runtime.evaluate' -Params @{ expression = $Expression; returnByValue = $true }
    if ($null -ne $result.exceptionDetails) { throw ('Runtime.evaluate failed: ' + ($result | ConvertTo-Json -Compress -Depth 5)) }
    return $result.result.value
}

function Set-PageUrl {
    # One Page.navigate through Invoke-PageCdp: the page of the check's browser goes to -Url. Returns the reply's `errorText` ('' when there is none): a refused
    # connection or an unresolved name is the error page's own cause, not a failure of the check. -TimeoutMs bounds the wait for the reply, which comes
    # when the document commits.
    param([string]$Url, [int]$TimeoutMs = 10000)
    $result = Invoke-PageCdp -Method 'Page.navigate' -Params @{ url = $Url } -TimeoutMs $TimeoutMs
    return [string]$result.errorText
}

function Get-DocumentOrigin {
    # timeOrigin as a string: a double through ConvertFrom-Json must not lose digits in the comparison.
    return [string](Invoke-PageEvaluate -Expression 'String(performance.timeOrigin)')
}

function Test-DocumentHasRuntime {
    # The AD-7 transport with an empty envelope: PageRuntime answers (`invalid`), a document without it leaves `null`.
    $value = Invoke-PageEvaluate -Expression "(()=>{const d={json:'{}',result:null};window.dispatchEvent(new CustomEvent('__msDeliver',{detail:d}));return d.result===null?'none':'runtime';})()"
    return $value -eq 'runtime'
}

function Get-EntryIndex {
    # Position of the first entry named $Msg at or after $From that passes $Where; -1 when there is none.
    param([object[]]$Entries, [string]$Msg, [int]$From = 0, [scriptblock]$Where = { $true })
    if ($From -lt 0) { return -1 }
    for ($i = $From; $i -lt $Entries.Count; $i++) {
        if ($Entries[$i].msg -ceq $Msg -and (& $Where $Entries[$i])) { return $i }
    }
    return -1
}

function Get-SlowAdoptionProblems {
    # Scores the adopting run of step 8 on its log entries (ticket 11.5, DW-191, DW-192, DW-216): MediaStation adopts the browser of the check, which stands on
    # `about:blank`, so the adoption navigates it to the start page and the wait for `hello` lasts as long as the interceptor holds the document (8 s). OK, the
    # arrow and Back in that wait must leave only `info` entries with `reason: adoptionPending`, and exactly one `backTimeout`. The navigation must have waited
    # for the held document (`pageNavigated` at least $MinNavigateMs after `adoptionProbed`); -Holds are the lines of the interceptor's file, scored with
    # Get-FetchHoldProblems for -HoldsOrigin (one held and answered document of at least 8 s) when they are given. Pure: the entries and holds are the only
    # input, which is what the -SelfTest feeds it. Returns @{ Problems; Branch; BackTimeouts; Dropped }.
    param([object[]]$Entries, [int]$RootPid, [string]$TileId, [object[]]$Holds = $null, [string]$HoldsOrigin = '', [int]$MinNavigateMs = 7000)
    $found = New-Object System.Collections.Generic.List[string]
    $entries = @($Entries | Where-Object { $null -ne $_ })
    $probe = @($entries | Where-Object { $_.msg -ceq 'probeExisting' })
    $adoptedEntry = @($entries | Where-Object { $_.msg -ceq 'appAdopted' })
    $probed = @($entries | Where-Object { $_.msg -ceq 'adoptionProbed' })
    $navigated = @($entries | Where-Object { $_.msg -ceq 'pageNavigated' -and $_.data.trigger -ceq 'adoption' })
    if ($probe.Count -ne 1 -or $probe[0].data.outcome -cne 'adopted' -or [int]$probe[0].data.rootPid -ne $RootPid) { $found.Add("probeExisting is not {adopted, rootPid: $RootPid}") }
    if ($adoptedEntry.Count -ne 1 -or [int]$adoptedEntry[0].data.rootPid -ne $RootPid) { $found.Add("appAdopted is not for root $RootPid") }
    if ($probed.Count -ne 1 -or $probed[0].data.result -cne 'foreign' -or $probed[0].data.action -cne 'navigate' -or [string]$probed[0].data.origin -cne 'about:') { $found.Add('expected one adoptionProbed {foreign, navigate, origin: about:}, got: ' + (@($probed | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    if ($navigated.Count -ne 1) { $found.Add("expected one pageNavigated {trigger: adoption}, got $($navigated.Count)") }
    elseif ($probed.Count -eq 1 -and ($null -eq $probed[0].ts -or $null -eq $navigated[0].ts)) { $found.Add('adoptionProbed or pageNavigated has no ts: the wait for the held document cannot be measured') }
    elseif ($probed.Count -eq 1) {
        # The host logs `pageNavigated` after the reply of Page.navigate, which comes with the held document.
        $waitedMs = [int]((Get-Ts -Entry $navigated[0]) - (Get-Ts -Entry $probed[0])).TotalMilliseconds
        if ($waitedMs -lt $MinNavigateMs) { $found.Add("pageNavigated came $waitedMs ms after adoptionProbed, expected at least $MinNavigateMs ms (the document was not held)") }
    }
    if ($PSBoundParameters.ContainsKey('Holds')) { foreach ($problem in @(Get-FetchHoldProblems -Holds $Holds -Origin $HoldsOrigin -Expected 1 -MinHeldMs 8000)) { $found.Add($problem) } }
    foreach ($name in @('pageReloaded', 'appLaunch', 'cdpLost', 'adoptionWindowExpired', 'browserStartFailed', 'pageNavigateFailed')) {
        $count = @($entries | Where-Object { $_.msg -ceq $name }).Count
        if ($count -ne 0) { $found.Add("$name x$count") }
    }
    $window = Get-AdoptionWindowProblems -Entries $entries -AppId $TileId
    foreach ($problem in @($window.Problems)) { $found.Add($problem) }
    if ($window.Branch -ceq 'none') { $found.Add('the tile never took OK (no appStateChanged to foreground)') }
    if ($window.BackTimeouts -ne 1) { $found.Add("expected exactly one backTimeout, got $($window.BackTimeouts)") }
    foreach ($problem in @(Get-DropEntryProblems -Entries $entries)) { $found.Add($problem) }
    foreach ($entry in @($entries | Where-Object { $_.level -cin @('warn', 'error') -and $allowed -cnotcontains [string]$_.msg })) {
        $found.Add(('unexpected log {0}: {1} {2}' -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4)))
    }
    $probedAt = Get-EntryIndex -Entries $entries -Msg 'adoptionProbed'
    $helloAt = if ($probedAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageHello' -From ($probedAt + 1) } else { -1 }
    $readyAt = if ($helloAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageSessionReady' -From ($helloAt + 1) } else { -1 }
    $readyBefore = if ($probedAt -ge 0) { @($entries[0..$probedAt] | Where-Object { $_.msg -ceq 'pageSessionReady' }).Count } else { 0 }
    if ($helloAt -lt 0) { $found.Add('no pageHello after adoptionProbed') }
    if ($readyAt -lt 0) { $found.Add('no pageSessionReady after that pageHello') }
    if ($readyBefore -ne 0) { $found.Add("pageSessionReady x$readyBefore before the adoption's navigation") }
    return [pscustomobject]@{ Problems = $found.ToArray(); Branch = $window.Branch; BackTimeouts = $window.BackTimeouts; Dropped = $window.Dropped }
}

function Stop-RunKeepingBrowser {
    # Step 9: the run of MediaStation dies as in step 2 (`Stop-Process -Force`) and the check's own browser stays, on its one root.
    param($App, [int]$RootPid)
    Stop-Process -Id $App.Id -Force
    [void]$App.WaitForExit(10000)
    Start-Sleep -Seconds 2
    $roots = Get-ProfileRoots
    if ($roots.Count -ne 1 -or $roots[0] -ne $RootPid) { throw "after the kill the profile roots are [$($roots -join ',')], expected [$RootPid]" }
}

function Wait-PageUrl {
    # Waits until the one page target of the check's browser shows a URL that matches -Pattern (a regex); the last URL read is in $script:lastPageUrl.
    param([string]$Pattern, [double]$Seconds = 10)
    $script:lastPageUrl = $null
    return Wait-For -Seconds $Seconds -Condition {
        try { $script:lastPageUrl = Get-PageUrl } catch { $script:lastPageUrl = $null }
        $null -ne $script:lastPageUrl -and $script:lastPageUrl -match $Pattern
    }
}

function Set-ForeignPage {
    # Takes the check's browser to -Url with its own CDP and waits for the page target to match -Pattern (the address `/json/list` shows). A page that does not
    # get there is a setup failure (the run aborts with the reason), never a result of the product. Not for a network error page: `/json/list` and
    # `location.href` show the address that failed there, never `chrome-error://` (see Set-ErrorPage).
    param([string]$Case, [string]$Url, [string]$Pattern)
    $errorText = ''
    try { $errorText = Set-PageUrl -Url $Url } catch { throw "${Case}: Page.navigate of the check's browser failed: $($_.Exception.Message)" }
    Note ("{0}: Page.navigate errorText '{1}'" -f $Case, $errorText)
    if (-not (Wait-PageUrl -Pattern $Pattern)) { throw "${Case}: the page did not reach $Pattern within 10 s (it shows '$script:lastPageUrl', errorText '$errorText')" }
    return $errorText
}

function ConvertTo-MainFrame {
    # The main frame of the `result` of a Page.getFrameTree reply: Url is the frame's own document (`chrome-error://chromewebdata/` on a network error page) and
    # UnreachableUrl the address that failed (set only on an error page). Pure; $null when the reply has no main frame.
    param($Result)
    $frame = $Result.frameTree.frame
    if ($null -eq $frame) { return $null }
    return [pscustomobject]@{ Url = [string]$frame.url; UnreachableUrl = [string]$frame.unreachableUrl }
}

function Get-MainFrame {
    # The main frame of the check's browser from its own CDP (Page.getFrameTree, the source the product reads), not from `/json/list` or `location.href`.
    return ConvertTo-MainFrame -Result (Invoke-PageCdp -Method 'Page.getFrameTree' -Params @{})
}

function Get-ErrorPageProblem {
    # Whether -Frame is the network error page of -ExpectedUrl: the frame's url starts with chrome-error:// and its unreachableUrl has the origin of -ExpectedUrl.
    # '' when it is, else the reason. Pure: the frame is the only input, which is what the -SelfTest feeds it.
    param($Frame, [string]$ExpectedUrl)
    if ($null -eq $Frame) { return 'Page.getFrameTree has no main frame' }
    if ($Frame.Url -notmatch '^chrome-error://') { return "the main frame shows '$($Frame.Url)', not chrome-error://" }
    if ([string]::IsNullOrEmpty($Frame.UnreachableUrl)) { return 'the error page has no unreachableUrl' }
    $got = Get-UrlOrigin -Url $Frame.UnreachableUrl
    $want = Get-UrlOrigin -Url $ExpectedUrl
    if ($got -cne $want) { return "the unreachableUrl of the error page has origin '$got', expected '$want'" }
    return ''
}

function Wait-ErrorPage {
    # Waits until the main frame of the check's browser is a network error page (its Page.getFrameTree url starts with chrome-error://); the last frame read is in
    # $script:lastFrame.
    param([double]$Seconds = 10)
    $script:lastFrame = $null
    return Wait-For -Seconds $Seconds -Condition {
        try { $script:lastFrame = Get-MainFrame } catch { $script:lastFrame = $null }
        $null -ne $script:lastFrame -and $script:lastFrame.Url -match '^chrome-error://'
    }
}

function Set-ErrorPage {
    # Takes the check's browser to -Url, an address that fails to load, and waits for the network error page through the check's own CDP (Page.getFrameTree:
    # the frame's url is chrome-error://..., its unreachableUrl the failed address). Chromium's `/json/list` and `location.href` show the failed address on that
    # page (E2E 2 of ticket 11.6), so Wait-PageUrl never sees it. A page that does not get there, or whose unreachableUrl has another origin, is a setup
    # failure (the run aborts with the reason), never a result of the product.
    param([string]$Case, [string]$Url)
    $errorText = ''
    try { $errorText = Set-PageUrl -Url $Url } catch { throw "${Case}: Page.navigate of the check's browser failed: $($_.Exception.Message)" }
    Note ("{0}: Page.navigate errorText '{1}'" -f $Case, $errorText)
    $reached = Wait-ErrorPage
    $shown = if ($null -eq $script:lastFrame) { 'no main frame' } else { "frame url '$($script:lastFrame.Url)', unreachableUrl '$($script:lastFrame.UnreachableUrl)'" }
    if (-not $reached) { throw "${Case}: the main frame did not reach chrome-error:// within 10 s (Page.getFrameTree shows $shown, errorText '$errorText')" }
    $problem = Get-ErrorPageProblem -Frame $script:lastFrame -ExpectedUrl $Url
    if ($problem) { throw "${Case}: $problem ($shown, errorText '$errorText')" }
    Note ("{0}: error page, {1}" -f $Case, $shown)
}

function Assert-ErrorPage {
    # The page is still the network error page of -Url: Chromium reloads an error page by itself after a while (an error page of a name that does not resolve
    # among them), and once the interceptor of the case runs such a reload would load the held document before the adoption, so the case would score the wrong run.
    param([string]$Case, [string]$Url)
    $problem = Get-ErrorPageProblem -Frame (Get-MainFrame) -ExpectedUrl $Url
    if ($problem) { throw "${Case}: before the adoption the page is no longer the error page: $problem" }
}

function Start-HoldingInterceptor {
    # The check's own interceptor (AD-13 "Wlasne CDP kontroli") for one case: its holds file `fetch-holds-<name>.jsonl` goes to the evidence. -IncludeNewTab: the case starts it on the new tab page (9a).
    param([string]$Name, [int]$DelayMs, [switch]$IncludeNewTab)
    $file = Join-Path $evidenceDir "fetch-holds-$Name.jsonl"
    $script:interceptor = Start-FetchInterceptor -Port $CdpPort -Origin $slowOrigin -DelayMs $DelayMs -ScriptDir (Join-Path $tmp "fetch-$Name") -HoldsFile $file -ModulePath (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -IncludeNewTab:$IncludeNewTab
    Note ("{0}: interceptor pid {1}, origin {2}, delay {3} ms, holds {4}" -f $Name, $script:interceptor.pid, $slowOrigin, $DelayMs, $file)
    return $file
}

function Stop-HoldingInterceptor {
    if ($null -ne $script:interceptor) {
        Stop-FetchInterceptor -InterceptorPid $script:interceptor.pid
        $script:interceptor = $null
        Start-Sleep -Seconds 1
    }
}

function Wait-ForeignOrigins {
    # Edge's new tab page: `/json/list` names it edge://newtab/ while the main frame's document may be https://ntp.msn.com/... and the page can move on by itself, so
    # both origins are read until they hold for 2 s (at most 10 s) and every origin outside -AppOrigin that was seen is kept (as in step 7). Returns the list.
    param([string]$AppOrigin)
    $seen = New-Object System.Collections.Generic.List[string]
    $read = {
        $listOrigin = $null; $documentOrigin = $null
        try { $listOrigin = Get-UrlOrigin -Url (Get-PageUrl) } catch { $listOrigin = $null }
        try { $documentOrigin = Get-UrlOrigin -Url ([string](Invoke-PageEvaluate -Expression 'location.href')) } catch { $documentOrigin = $null }
        foreach ($origin in @($listOrigin, $documentOrigin)) { if ($null -ne $origin -and $origin -ne $AppOrigin -and -not $seen.Contains($origin)) { $seen.Add($origin) } }
        return '{0}|{1}' -f $listOrigin, $documentOrigin
    }
    $script:lastSeenOrigins = & $read
    $script:stableOriginsSince = [DateTimeOffset]::UtcNow
    [void](Wait-For -Seconds 10 -Condition {
        $now = & $read
        if ($now -ne $script:lastSeenOrigins) { $script:lastSeenOrigins = $now; $script:stableOriginsSince = [DateTimeOffset]::UtcNow }
        ([DateTimeOffset]::UtcNow - $script:stableOriginsSince).TotalSeconds -ge 2
    })
    return $seen.ToArray()
}

function Complete-ForeignRun {
    # Waits for what the adopting run of one case of step 9 must log, scores it with Get-ForeignAdoptionProblems, keeps the evidence and returns the scored entries.
    # -Outcome navigated waits for the navigation, the page's `hello` and the readiness; -Outcome timeout for the failure entry, `cdpLost` and the answer of the
    # interceptor that held the document longer than cdpReconnectTimeout.
    param([string]$Case, $App, [string[]]$Origins, [string]$Target, [string]$UnreachableOrigin = '', [string]$Forbidden = '', [string]$HoldsFile, [string[]]$HoldUrls, [string]$Outcome = 'navigated', [int]$MinHeldMs = 1000)
    if (-not (Wait-Log -App $App -Msg 'probeExisting' -Seconds 30)) { Problem "${Case}: no probeExisting within 30s" }
    if ($Outcome -ceq 'navigated') {
        if (-not (Wait-Log -App $App -Msg 'pageNavigated' -Seconds 30 -Where { $_.data.trigger -ceq 'adoption' })) { Problem "${Case}: no pageNavigated {trigger: adoption} within 30s" }
        if (-not (Wait-Log -App $App -Msg 'pageHello' -Seconds $HelloSeconds)) { Problem "${Case}: no pageHello within ${HelloSeconds}s" }
        if (-not (Wait-Log -App $App -Msg 'pageSessionReady' -Seconds 15)) { Problem "${Case}: no pageSessionReady within 15s" }
    }
    else {
        if (-not (Wait-Log -App $App -Msg 'cdpLost' -Seconds ($reconnectTimeout + 40))) { Problem "${Case}: no cdpLost within $($reconnectTimeout + 40)s" }
        if (-not (Wait-For -Seconds ($reconnectTimeout + 40) -Condition { @(Read-FetchHolds -HoldsFile $HoldsFile | Where-Object { $_.result -cne '' }).Count -ge 1 })) { Problem "${Case}: the interceptor did not answer the held document" }
    }
    Start-Sleep -Seconds 2
    $entries = @(Get-RunEntries -ProcessId $App.Id)
    $holds = @(Read-FetchHolds -HoldsFile $HoldsFile)
    $rootPid = [int](@(Get-RunEntries -ProcessId $App.Id -Msg 'appAdopted' | Select-Object -First 1).data.rootPid)
    $found = @(Get-ForeignAdoptionProblems -Entries $entries -RootPid $slowRoot -TileId $SlowAppId -Origins $Origins -Target $Target -UnreachableOrigin $UnreachableOrigin -Outcome $Outcome -ReconnectTimeoutSeconds $reconnectTimeout -Forbidden $Forbidden -Holds $holds -HoldsOrigin $slowOrigin -HoldUrls $HoldUrls -MinHeldMs $MinHeldMs)
    foreach ($problem in $found) { Problem "${Case}: $problem" }
    foreach ($e in @($entries | Where-Object { $_.msg -cin @('adoptionProbed', 'pageNavigated', 'pageNavigateFailed', 'cdpLost', 'cdpDocumentForeign', 'pageSessionReady') })) { Note ("{0} {1} {2}" -f $Case, $e.msg, ($e.data | ConvertTo-Json -Compress)) }
    $window = [IntPtr]([int64](@(Get-RunEntries -ProcessId $App.Id -Msg 'appAdopted' | Select-Object -First 1).data.hwnd))
    [void](Save-Evidence -Stage "after-$Case" -Window $window -Extra @{ case = $Case; rootPid = $rootPid; outcome = $Outcome; origins = $Origins; target = $Target; unreachableOrigin = $UnreachableOrigin; problems = $found; holds = $holds; adoptionProbed = @($entries | Where-Object { $_.msg -ceq 'adoptionProbed' } | ForEach-Object { $_.data }) })
    return $entries
}

function Test-HoldUrls {
    # The held requests of an interceptor file against the exact URLs the case expects, in order. Pure: -Holds are the lines of the holds file.
    param([object[]]$Holds, [string[]]$Urls)
    $found = New-Object System.Collections.Generic.List[string]
    $actual = @($Holds | Where-Object { $null -ne $_ } | ForEach-Object { [string]$_.url })
    if ($actual.Count -ne @($Urls).Count) { $found.Add(('fetch: the held documents are [{0}], expected [{1}]' -f ($actual -join ', '), (@($Urls) -join ', '))); return $found.ToArray() }
    for ($i = 0; $i -lt $actual.Count; $i++) {
        if ($actual[$i] -cne $Urls[$i]) { $found.Add("fetch: held document $($i + 1) is $($actual[$i]), expected $($Urls[$i])") }
    }
    return $found.ToArray()
}

function Get-ForeignAdoptionProblems {
    # Scores one adopting run of step 9 on its log entries (ticket 11.6, DW-203, DW-204; AD-10 "Dokument spoza aplikacji"): MediaStation adopts the check's browser, which
    # stands on a page outside the app (`-Origins`: every origin that page showed), and navigates it once to `-Target` (startUrl, or the unreachableUrl of an error page).
    #   -Outcome navigated: one `adoptionProbed {foreign, navigate, origin, target[, unreachableOrigin]}`, one `pageNavigated {trigger: adoption}`, then `pageHello` and
    #     `pageSessionReady`; no `pageNavigateFailed`, `cdpLost`, `pageReloaded`, `appLaunch`, and no `pageSessionReady` before the decision.
    #   -Outcome timeout (the document is held longer than cdpReconnectTimeout): one `pageNavigateFailed {trigger: adoption, reason: navigateTimeout}` between
    #     cdpReconnectTimeout - 1 s and + 5 s after `adoptionProbed`, one `cdpLost {reason: navigateFailed}` (never `helloTimeout`), the tile `failed`, no `pageNavigated`.
    # No entry of the run carries -Forbidden (the path of an address that must stay out of the log). -Holds, when given, are scored with Get-FetchHoldProblems for
    # -HoldsOrigin and Test-HoldUrls for -HoldUrls. Pure: the entries and holds are the only input, which is what the -SelfTest feeds it. Returns the problems.
    param(
        [object[]]$Entries, [int]$RootPid, [string]$TileId, [string[]]$Origins, [string]$Target, [string]$UnreachableOrigin = '',
        [string]$Outcome = 'navigated', [int]$ReconnectTimeoutSeconds = 30, [string]$Forbidden = '',
        [object[]]$Holds = $null, [string]$HoldsOrigin = '', [string[]]$HoldUrls = @(), [int]$MinHeldMs = 1000)
    $found = New-Object System.Collections.Generic.List[string]
    $entries = @($Entries | Where-Object { $null -ne $_ })
    $probe = @($entries | Where-Object { $_.msg -ceq 'probeExisting' })
    $adoptedEntry = @($entries | Where-Object { $_.msg -ceq 'appAdopted' })
    $probed = @($entries | Where-Object { $_.msg -ceq 'adoptionProbed' })
    $navigated = @($entries | Where-Object { $_.msg -ceq 'pageNavigated' })
    $failedNav = @($entries | Where-Object { $_.msg -ceq 'pageNavigateFailed' })
    $lostEntries = @($entries | Where-Object { $_.msg -ceq 'cdpLost' })
    if ($probe.Count -ne 1 -or $probe[0].data.outcome -cne 'adopted' -or [int]$probe[0].data.rootPid -ne $RootPid) { $found.Add("probeExisting is not {adopted, rootPid: $RootPid}") }
    if ($adoptedEntry.Count -ne 1 -or [int]$adoptedEntry[0].data.rootPid -ne $RootPid) { $found.Add("appAdopted is not for root $RootPid") }
    if ($probed.Count -ne 1 -or $probed[0].data.result -cne 'foreign' -or $probed[0].data.action -cne 'navigate') {
        $found.Add('expected one adoptionProbed {foreign, navigate}, got: ' + (@($probed | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; '))
    }
    else {
        $data = $probed[0].data
        if (@($Origins) -cnotcontains [string]$data.origin) { $found.Add("adoptionProbed.origin '$($data.origin)' is not one of [$(@($Origins) -join ', ')]") }
        if ([string]$data.origin -notmatch '^[a-z][a-z0-9+.-]*:(//[^/?#]+)?$') { $found.Add("adoptionProbed.origin '$($data.origin)' is not an origin") }
        if ([string]$data.target -cne $Target) { $found.Add("adoptionProbed.target is '$($data.target)', expected '$Target'") }
        $hasUnreachable = $null -ne $data.PSObject.Properties['unreachableOrigin']
        if ($UnreachableOrigin.Length -gt 0) {
            if (-not $hasUnreachable -or [string]$data.unreachableOrigin -cne $UnreachableOrigin) { $found.Add("adoptionProbed.unreachableOrigin is '$($data.unreachableOrigin)', expected '$UnreachableOrigin'") }
        }
        elseif ($hasUnreachable) { $found.Add("adoptionProbed has unreachableOrigin '$($data.unreachableOrigin)' for a page that is no error page") }
    }
    foreach ($name in @('pageReloaded', 'appLaunch', 'browserStartFailed', 'adoptionWindowExpired')) {
        $count = @($entries | Where-Object { $_.msg -ceq $name }).Count
        if ($count -ne 0) { $found.Add("$name x$count") }
    }
    if (@($lostEntries | Where-Object { [string]$_.data.reason -ceq 'helloTimeout' }).Count -ne 0) { $found.Add('cdpLost {reason: helloTimeout}: the hung or slow navigation was not reported as a navigation failure') }
    $probedAt = Get-EntryIndex -Entries $entries -Msg 'adoptionProbed'
    $readyBefore = if ($probedAt -ge 0) { @($entries[0..$probedAt] | Where-Object { $_.msg -ceq 'pageSessionReady' }).Count } else { 0 }
    if ($readyBefore -ne 0) { $found.Add("pageSessionReady x$readyBefore before the adoption's navigation") }
    $warnAllowed = @($allowed)
    if ($Outcome -ceq 'navigated') {
        if ($navigated.Count -ne 1 -or $navigated[0].data.trigger -cne 'adoption') { $found.Add('expected one pageNavigated {trigger: adoption}, got: ' + (@($navigated | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
        if ($failedNav.Count -ne 0) { $found.Add("pageNavigateFailed x$($failedNav.Count)") }
        if ($lostEntries.Count -ne 0) { $found.Add("cdpLost x$($lostEntries.Count)") }
        $helloAt = if ($probedAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageHello' -From ($probedAt + 1) } else { -1 }
        $readyAt = if ($helloAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageSessionReady' -From ($helloAt + 1) } else { -1 }
        if ($helloAt -lt 0) { $found.Add('no pageHello after adoptionProbed') }
        if ($readyAt -lt 0) { $found.Add('no pageSessionReady after that pageHello') }
    }
    else {
        $warnAllowed += @('pageNavigateFailed', 'cdpLost')
        if ($navigated.Count -ne 0) { $found.Add("pageNavigated x$($navigated.Count) for a navigation that got no reply") }
        if ($failedNav.Count -ne 1 -or $failedNav[0].data.trigger -cne 'adoption' -or $failedNav[0].data.reason -cne 'navigateTimeout' -or $failedNav[0].level -cne 'warn') {
            $found.Add('expected one warn pageNavigateFailed {trigger: adoption, reason: navigateTimeout}, got: ' + (@($failedNav | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; '))
        }
        elseif ($probed.Count -eq 1) {
            if ($null -eq $probed[0].ts -or $null -eq $failedNav[0].ts) { $found.Add('adoptionProbed or pageNavigateFailed has no ts: the deadline cannot be measured') }
            else {
                $afterMs = [int]((Get-Ts -Entry $failedNav[0]) - (Get-Ts -Entry $probed[0])).TotalMilliseconds
                $minMs = ($ReconnectTimeoutSeconds - 1) * 1000
                $maxMs = ($ReconnectTimeoutSeconds + 5) * 1000
                if ($afterMs -lt $minMs -or $afterMs -gt $maxMs) { $found.Add("pageNavigateFailed came $afterMs ms after adoptionProbed, expected $minMs..$maxMs ms") }
            }
        }
        if ($lostEntries.Count -ne 1 -or [string]$lostEntries[0].data.reason -cne 'navigateFailed') { $found.Add('expected one cdpLost {reason: navigateFailed}, got: ' + (@($lostEntries | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
        $failedState = @($entries | Where-Object { $_.msg -ceq 'appStateChanged' -and [string]$_.data.appId -ceq $TileId -and [string]$_.data.to -ceq 'failed' })
        if ($failedState.Count -ne 1) { $found.Add("expected one appStateChanged to failed, got $($failedState.Count)") }
        $warnAllowed += @('appStateChanged')
    }
    foreach ($entry in @($entries | Where-Object { $_.level -cin @('warn', 'error') -and $warnAllowed -cnotcontains [string]$_.msg })) {
        $found.Add(('unexpected log {0}: {1} {2}' -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4)))
    }
    if ($Forbidden.Length -gt 0) {
        $leaks = @($entries | Where-Object { ($_ | ConvertTo-Json -Compress -Depth 6) -clike "*$Forbidden*" })
        if ($leaks.Count -ne 0) { $found.Add("the log carries '$Forbidden' in $($leaks.Count) entr$(if ($leaks.Count -eq 1) { 'y' } else { 'ies' }): the path of an address must stay out of it") }
    }
    if ($PSBoundParameters.ContainsKey('Holds') -and $null -ne $Holds) {
        foreach ($problem in @(Get-FetchHoldProblems -Holds $Holds -Origin $HoldsOrigin -Expected @($HoldUrls).Count -MinHeldMs $MinHeldMs)) { $found.Add($problem) }
        foreach ($problem in @(Test-HoldUrls -Holds $Holds -Urls $HoldUrls)) { $found.Add($problem) }
    }
    return $found.ToArray()
}

function Get-RenewForeignProblems {
    # Scores the Renew of step 9d (ticket 11.6, DW-205) on the entries logged after the marker: the page was taken to `about:blank` by the check's own CDP, the
    # session already got its `hello`, so the reconnect of the synthetic resume finds a document outside the app, logs `cdpDocumentForeign {trigger: renewSession,
    # origin, target: startUrl}`, navigates once (`pageNavigated {trigger: renewSession}`, not `adoption`) and the session is ready only with the new `hello`.
    # No `pageNavigateFailed`, `cdpLost`, `pageReloaded`, `cdpDocumentReplaced`, and no `pageSessionReady` before the navigation. Pure. Returns the problems.
    param([object[]]$Entries, [string]$Origin = 'about:', [object[]]$Holds = $null, [string]$HoldsOrigin = '', [string[]]$HoldUrls = @(), [int]$MinHeldMs = 1000)
    $found = New-Object System.Collections.Generic.List[string]
    $entries = @($Entries | Where-Object { $null -ne $_ })
    $reconnected = @($entries | Where-Object { $_.msg -ceq 'cdpReconnected' -and $_.data.trigger -ceq 'renewSession' })
    $foreignEntries = @($entries | Where-Object { $_.msg -ceq 'cdpDocumentForeign' })
    $navigated = @($entries | Where-Object { $_.msg -ceq 'pageNavigated' })
    if ($reconnected.Count -ne 1) { $found.Add("expected one cdpReconnected {trigger: renewSession}, got $($reconnected.Count)") }
    if ($foreignEntries.Count -ne 1 -or $foreignEntries[0].data.trigger -cne 'renewSession' -or [string]$foreignEntries[0].data.origin -cne $Origin -or $foreignEntries[0].data.target -cne 'startUrl') {
        $found.Add('expected one cdpDocumentForeign {trigger: renewSession, origin: ' + $Origin + ', target: startUrl}, got: ' + (@($foreignEntries | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; '))
    }
    if ($navigated.Count -ne 1 -or $navigated[0].data.trigger -cne 'renewSession') { $found.Add('expected one pageNavigated {trigger: renewSession}, got: ' + (@($navigated | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    foreach ($name in @('pageNavigateFailed', 'cdpLost', 'pageReloaded', 'cdpDocumentReplaced', 'appLaunch')) {
        $count = @($entries | Where-Object { $_.msg -ceq $name }).Count
        if ($count -ne 0) { $found.Add("$name x$count") }
    }
    $foreignAt = Get-EntryIndex -Entries $entries -Msg 'cdpDocumentForeign'
    $readyBefore = if ($foreignAt -ge 0) { @($entries[0..$foreignAt] | Where-Object { $_.msg -ceq 'pageSessionReady' }).Count } else { 0 }
    if ($readyBefore -ne 0) { $found.Add("pageSessionReady x$readyBefore before the navigation of the Renew") }
    $helloAt = if ($foreignAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageHello' -From ($foreignAt + 1) } else { -1 }
    $readyAt = if ($helloAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageSessionReady' -From ($helloAt + 1) } else { -1 }
    if ($helloAt -lt 0) { $found.Add('no pageHello after cdpDocumentForeign') }
    if ($readyAt -lt 0) { $found.Add('no pageSessionReady after that pageHello') }
    foreach ($entry in @($entries | Where-Object { $_.level -cin @('warn', 'error') -and $allowed -cnotcontains [string]$_.msg })) {
        $found.Add(('unexpected log {0}: {1} {2}' -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4)))
    }
    if ($PSBoundParameters.ContainsKey('Holds') -and $null -ne $Holds) {
        foreach ($problem in @(Get-FetchHoldProblems -Holds $Holds -Origin $HoldsOrigin -Expected @($HoldUrls).Count -MinHeldMs $MinHeldMs)) { $found.Add($problem) }
        foreach ($problem in @(Test-HoldUrls -Holds $Holds -Urls $HoldUrls)) { $found.Add($problem) }
    }
    return $found.ToArray()
}

function Invoke-SelfTest {
    # No application, no browser and no interceptor: the rules of the module on artificial entries, and the scoring of steps 8 and 9 on logs and holds written here.
    # Each case prints one CASE line (Write-CaseResult); one ledger for the run, so a case name cannot be printed twice.
    $script:failed = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { $script:failed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
    }
    $tile = 'browserhost-check-slow'
    $lines = @(
        '{"msg":"probeExisting","level":"info","data":{"appId":"browserhost-check-slow","outcome":"adopted","rootPid":4100}}',
        '{"msg":"appAdopted","level":"info","data":{"appId":"browserhost-check-slow","rootPid":4100}}',
        '{"ts":"2026-11-25T10:00:01.000Z","msg":"adoptionProbed","level":"info","data":{"appId":"browserhost-check-slow","result":"foreign","action":"navigate","origin":"about:"}}',
        '{"msg":"appStateChanged","level":"info","data":{"appId":"browserhost-check-slow","from":"background","to":"foreground","cause":"LaunchApp"}}',
        '{"ts":"2026-11-25T10:00:09.100Z","msg":"pageNavigated","level":"info","data":{"appId":"browserhost-check-slow","trigger":"adoption"}}',
        '{"msg":"pageActionDropped","level":"info","data":{"appId":"browserhost-check-slow","cmdId":9,"key":"right","result":"noRuntime","reason":"adoptionPending"}}',
        '{"msg":"backTimeout","level":"info","data":{"appId":"browserhost-check-slow","cmdId":10,"reason":"adoptionPending"}}',
        '{"msg":"pageHello","level":"info","data":{"appId":"browserhost-check-slow"}}',
        '{"msg":"pageSessionReady","level":"info","data":{"appId":"browserhost-check-slow"}}'
    )
    $entriesOf = { param([string[]]$Text) @($Text | ForEach-Object { $_ | ConvertFrom-Json }) }
    $good = Get-SlowAdoptionProblems -Entries (& $entriesOf $lines) -RootPid 4100 -TileId $tile
    Assert-Case 'step 8: a clean run' (@($good.Problems).Count -eq 0 -and $good.Branch -ceq 'resumed' -and $good.BackTimeouts -eq 1 -and $good.Dropped -eq 1) ("problems [{0}] branch {1}" -f (@($good.Problems) -join '; '), $good.Branch)
    $mutations = [ordered]@{
        'a warn backTimeout' = { param($l) $l -replace '"backTimeout","level":"info","data":\{"appId":"browserhost-check-slow","cmdId":10,"reason":"adoptionPending"\}', '"backTimeout","level":"warn","data":{"appId":"browserhost-check-slow","cmdId":10}' }
        'no backTimeout' = { param($l) @($l | Where-Object { $_ -notlike '*backTimeout*' }) }
        'two backTimeouts' = { param($l) @($l) + @($l | Where-Object { $_ -like '*backTimeout*' }) }
        'a drop without result' = { param($l) $l -replace ',"result":"noRuntime"', '' }
        'a drop with a wrong reason' = { param($l) @($l | ForEach-Object { if ($_ -like '*pageActionDropped*') { $_ -replace '"reason":"adoptionPending"\}\}$', '"reason":"version"}}' } else { $_ } }) }
        'no navigation' = { param($l) @($l | Where-Object { $_ -notlike '*pageNavigated*' }) }
        'a reload' = { param($l) @($l) + '{"msg":"pageReloaded","level":"info","data":{"appId":"browserhost-check-slow","trigger":"adoption"}}' }
        'an expired window' = { param($l) @($l) + '{"msg":"adoptionWindowExpired","level":"warn","data":{"appId":"browserhost-check-slow"}}' }
        'a launch' = { param($l) @($l) + '{"msg":"appLaunch","level":"info","data":{"appId":"browserhost-check-slow"}}' }
        'a browser start failure' = { param($l) @($l) + '{"msg":"browserStartFailed","level":"warn","data":{"appId":"browserhost-check-slow","reason":"pageAssetInvalid"}}' }
        'a navigation error' = { param($l) @($l) + '{"msg":"pageNavigateFailed","level":"warn","data":{"appId":"browserhost-check-slow","trigger":"adoption","reason":"net::ERR_NAME_NOT_RESOLVED"}}' }
        'a navigation that did not wait for the document' = { param($l) $l -replace '2026-11-25T10:00:09.100Z', '2026-11-25T10:00:02.000Z' }
        'a navigation entry without ts' = { param($l) $l -replace '"ts":"2026-11-25T10:00:09.100Z",', '' }
        'a ready session before the decision' = { param($l) @('{"msg":"pageSessionReady","level":"info","data":{"appId":"browserhost-check-slow"}}') + @($l) }
        'no hello' = { param($l) @($l | Where-Object { $_ -notlike '*pageHello*' }) }
        'no OK' = { param($l) @($l | Where-Object { $_ -notlike '*appStateChanged*' }) }
        'another origin' = { param($l) $l -replace '"origin":"about:"', '"origin":"https://ntp.msn.com"' }
        'another root' = { param($l) $l -replace '"rootPid":4100\}\}$', '"rootPid":4101}}' }
    }
    foreach ($name in $mutations.Keys) {
        $mutated = @(& $mutations[$name] $lines)
        $score = Get-SlowAdoptionProblems -Entries (& $entriesOf $mutated) -RootPid 4100 -TileId $tile
        Assert-Case "step 8: $name" (@($score.Problems).Count -ge 1) 'the scoring let the run through'
    }
    # The holds of the interceptor: one held and answered document of the origin, at least 8 s.
    $holdsOrigin = 'https://browserhost-slow.mediastation.invalid'
    $goodHold = [pscustomobject]@{ url = 'https://browserhost-slow.mediastation.invalid/'; resourceType = 'Document'; action = 'hold'; result = 'fulfilled'; heldMs = 8120; error = '' }
    $withHolds = Get-SlowAdoptionProblems -Entries (& $entriesOf $lines) -RootPid 4100 -TileId $tile -Holds @($goodHold) -HoldsOrigin $holdsOrigin
    Assert-Case 'step 8: a clean run with its hold' (@($withHolds.Problems).Count -eq 0) ("problems [{0}]" -f (@($withHolds.Problems) -join '; '))
    $holdMutations = [ordered]@{
        'no hold' = @()
        'a hold that was too short' = @([pscustomobject]@{ url = 'https://browserhost-slow.mediastation.invalid/'; resourceType = 'Document'; action = 'hold'; result = 'fulfilled'; heldMs = 3000; error = '' })
        'a hold that ended in an error' = @([pscustomobject]@{ url = 'https://browserhost-slow.mediastation.invalid/'; resourceType = 'Document'; action = 'hold'; result = 'error'; heldMs = 8100; error = 'x' })
        'a request that was let through' = @($goodHold, [pscustomobject]@{ url = 'https://browserhost-slow.mediastation.invalid/x'; resourceType = 'Document'; action = 'continue'; result = 'continued'; heldMs = 4; error = '' })
        'two holds' = @($goodHold, $goodHold)
    }
    foreach ($name in $holdMutations.Keys) {
        $score = Get-SlowAdoptionProblems -Entries (& $entriesOf $lines) -RootPid 4100 -TileId $tile -Holds $holdMutations[$name] -HoldsOrigin $holdsOrigin
        Assert-Case "step 8: $name" (@($score.Problems).Count -ge 1) 'the scoring let the holds through'
    }
    $starting = @($lines | ForEach-Object { $_ -replace '"from":"background","to":"foreground"', '"from":"starting","to":"foreground"' })
    Assert-Case 'step 8: the starting branch is recorded' ((Get-SlowAdoptionProblems -Entries (& $entriesOf $starting) -RootPid 4100 -TileId $tile).Branch -ceq 'starting') ''
    $dropEntries = & $entriesOf @(
        '{"msg":"pageBackDropped","level":"warn","data":{"result":"noRuntime","reason":"noRuntime"}}',
        '{"msg":"pagePauseDropped","level":"info","data":{"result":"noChannel","reason":"adoptionPending"}}')
    Assert-Case 'drop entries: the rule accepts a warn without the flag and an info with it' (@(Get-DropEntryProblems -Entries $dropEntries).Count -eq 0) ''
    Assert-Case 'drop entries: a missing result is a problem' (@(Get-DropEntryProblems -Entries (& $entriesOf @('{"msg":"pageOskDropped","level":"info","data":{"reason":"adoptionPending"}}'))).Count -eq 1) ''
    $windowEntries = & $entriesOf @('{"msg":"closeResolved","level":"warn","data":{"appId":"x","outcome":"timeout"}}')
    Assert-Case 'adoption window: a warn closeResolved is a problem' (@((Get-AdoptionWindowProblems -Entries $windowEntries -AppId 'x').Problems).Count -eq 1) ''

    # Step 9 (ticket 11.6): five cases of a document outside the app, each scored on a clean log and on one mutation of it per rule.
    $app = 'browserhost-check-slow'
    $origin = 'https://browserhost-slow.mediastation.invalid'
    $probeLines = {
        param([string]$Origin, [string]$Target, [string]$Unreachable)
        $extra = if ($Unreachable.Length -gt 0) { ',"unreachableOrigin":"' + $Unreachable + '"' } else { '' }
        $probedLine = '{"ts":"2026-11-25T10:00:01.000Z","msg":"adoptionProbed","level":"info","data":{"appId":"browserhost-check-slow","result":"foreign","action":"navigate","origin":"' + $Origin + '","target":"' + $Target + '"' + $extra + '}}'
        @('{"msg":"probeExisting","level":"info","data":{"appId":"browserhost-check-slow","outcome":"adopted","rootPid":4100}}',
            '{"msg":"appAdopted","level":"info","data":{"appId":"browserhost-check-slow","rootPid":4100}}',
            $probedLine)
    }
    $navigatedTail = @(
        '{"ts":"2026-11-25T10:00:02.100Z","msg":"pageNavigated","level":"info","data":{"appId":"browserhost-check-slow","trigger":"adoption"}}',
        '{"msg":"pageHello","level":"info","data":{"appId":"browserhost-check-slow"}}',
        '{"msg":"pageSessionReady","level":"info","data":{"appId":"browserhost-check-slow"}}')
    $score = {
        param([string[]]$Lines, [hashtable]$Case)
        $arguments = @{ Entries = (& $entriesOf $Lines); RootPid = 4100; TileId = $app; Origins = $Case.Origins; Target = $Case.Target; UnreachableOrigin = [string]$Case.Unreachable; Outcome = [string]$Case.Outcome; Forbidden = [string]$Case.Forbidden }
        if ($Case.ContainsKey('Holds')) { $arguments.Holds = $Case.Holds; $arguments.HoldsOrigin = $origin; $arguments.HoldUrls = $Case.HoldUrls }
        return @(Get-ForeignAdoptionProblems @arguments)
    }
    $hold = { param([string]$Url, [int]$HeldMs = 1050) [pscustomobject]@{ url = $Url; resourceType = 'Document'; action = 'hold'; result = 'fulfilled'; heldMs = $HeldMs; error = '' } }
    $caseA = @{ Origins = @('edge:', 'https://ntp.msn.com'); Target = 'startUrl'; Outcome = 'navigated'; Holds = @(& $hold "$origin/"); HoldUrls = @("$origin/") }
    $caseB = @{ Origins = @('chrome-error:'); Target = 'startUrl'; Unreachable = $ErrorOrigin; Outcome = 'navigated'; Holds = @(& $hold "$origin/"); HoldUrls = @("$origin/") }
    $caseC = @{ Origins = @('chrome-error:'); Target = 'unreachableUrl'; Unreachable = $origin; Outcome = 'navigated'; Forbidden = 'dw-204'; Holds = @(& $hold "$origin/watch/dw-204?case=9c"); HoldUrls = @("$origin/watch/dw-204?case=9c") }
    $linesA = @(& $probeLines 'edge:' 'startUrl' '') + $navigatedTail
    $linesB = @(& $probeLines 'chrome-error:' 'startUrl' $ErrorOrigin) + $navigatedTail
    $linesC = @(& $probeLines 'chrome-error:' 'unreachableUrl' $origin) + $navigatedTail
    foreach ($name in @('A', 'B', 'C')) {
        $clean = & $score (Get-Variable "lines$name" -ValueOnly) (Get-Variable "case$name" -ValueOnly)
        Assert-Case "step 9: case 9$($name.ToLowerInvariant()) is clean" ($clean.Count -eq 0) ("problems [{0}]" -f ($clean -join '; '))
    }
    $mutations9 = [ordered]@{
        'a cdpLost helloTimeout' = @{ Lines = { param($l) @($l) + '{"msg":"cdpLost","level":"warn","data":{"appId":"browserhost-check-slow","reason":"helloTimeout","trigger":"adoption"}}' }; Case = $caseA }
        'no pageNavigated' = @{ Lines = { param($l) @($l | Where-Object { $_ -notlike '*pageNavigated*' }) }; Case = $caseA }
        'a navigation error' = @{ Lines = { param($l) @($l) + '{"msg":"pageNavigateFailed","level":"warn","data":{"appId":"browserhost-check-slow","trigger":"adoption","reason":"net::ERR_FAILED"}}' }; Case = $caseA }
        'a wrong target' = @{ Lines = { param($l) $l -replace '"target":"startUrl"', '"target":"unreachableUrl"' }; Case = $caseA }
        'a wrong origin' = @{ Lines = { param($l) $l -replace '"origin":"edge:"', '"origin":"https://elsewhere.example"' }; Case = $caseA }
        'a path in the origin' = @{ Lines = { param($l) $l -replace '"origin":"edge:"', '"origin":"https://ntp.msn.com/edge/ntp"' }; Case = $caseA }
        'an unreachableOrigin on a page without an address' = @{ Lines = { param($l) $l -replace '"target":"startUrl"', ('"target":"startUrl","unreachableOrigin":"' + $ErrorOrigin + '"') }; Case = $caseA }
        'a missing unreachableOrigin' = @{ Lines = { param($l) $l -replace (',"unreachableOrigin":"' + [regex]::Escape($ErrorOrigin) + '"'), '' }; Case = $caseB }
        'a wrong unreachableOrigin' = @{ Lines = { param($l) $l -replace ([regex]::Escape($ErrorOrigin) + '"'), 'http://127.0.0.1:2"' }; Case = $caseB }
        'a reload' = @{ Lines = { param($l) @($l) + '{"msg":"pageReloaded","level":"info","data":{"appId":"browserhost-check-slow","trigger":"adoption"}}' }; Case = $caseA }
        'a launch' = @{ Lines = { param($l) @($l) + '{"msg":"appLaunch","level":"info","data":{"appId":"browserhost-check-slow"}}' }; Case = $caseA }
        'a ready session before the navigation' = @{ Lines = { param($l) @('{"msg":"pageSessionReady","level":"info","data":{"appId":"browserhost-check-slow"}}') + @($l) }; Case = $caseA }
        'no hello' = @{ Lines = { param($l) @($l | Where-Object { $_ -notlike '*pageHello*' }) }; Case = $caseA }
        'an unexpected warn' = @{ Lines = { param($l) @($l) + '{"msg":"audioRuleFailed","level":"warn","data":{"appId":"browserhost-check-slow"}}' }; Case = $caseA }
        'a path in the log' = @{ Lines = { param($l) @($l) + '{"msg":"pageActionDelivered","level":"info","data":{"appId":"browserhost-check-slow","url":"https://x.invalid/watch/dw-204?case=9c"}}' }; Case = $caseC }
        'a wrong target for an error page of the app' = @{ Lines = { param($l) $l -replace '"target":"unreachableUrl"', '"target":"startUrl"' }; Case = $caseC }
        'no hold' = @{ Lines = { param($l) $l }; Case = @{ Origins = $caseA.Origins; Target = 'startUrl'; Outcome = 'navigated'; Holds = @(); HoldUrls = @("$origin/") } }
        'a hold that was too short' = @{ Lines = { param($l) $l }; Case = @{ Origins = $caseA.Origins; Target = 'startUrl'; Outcome = 'navigated'; Holds = @(& $hold "$origin/" 200); HoldUrls = @("$origin/") } }
        'a hold of a wrong path' = @{ Lines = { param($l) $l }; Case = @{ Origins = $caseC.Origins; Target = 'unreachableUrl'; Unreachable = $origin; Outcome = 'navigated'; Holds = @(& $hold "$origin/watch/other?case=9c"); HoldUrls = @("$origin/watch/dw-204?case=9c") } }
        'a second hold' = @{ Lines = { param($l) $l }; Case = @{ Origins = $caseA.Origins; Target = 'startUrl'; Outcome = 'navigated'; Holds = @((& $hold "$origin/"), (& $hold "$origin/")); HoldUrls = @("$origin/") } }
    }
    foreach ($name in $mutations9.Keys) {
        $mutation = $mutations9[$name]
        $base = if ($mutation.Case.Target -ceq 'unreachableUrl') { $linesC } elseif ($mutation.Case.Unreachable) { $linesB } else { $linesA }
        $result = & $score @(& $mutation.Lines $base) $mutation.Case
        Assert-Case "step 9: $name" ($result.Count -ge 1) 'the scoring let the run through'
    }

    # 9e: the hung navigation (the document is held longer than cdpReconnectTimeout, 30 s here).
    $linesE = @(& $probeLines 'about:' 'startUrl' '') + @(
        '{"ts":"2026-11-25T10:00:31.000Z","msg":"pageNavigateFailed","level":"warn","data":{"appId":"browserhost-check-slow","trigger":"adoption","reason":"navigateTimeout"}}',
        '{"ts":"2026-11-25T10:00:31.001Z","msg":"cdpLost","level":"warn","data":{"appId":"browserhost-check-slow","timeoutSeconds":30,"reason":"navigateFailed","trigger":"adoption"}}',
        '{"msg":"appStateChanged","level":"warn","data":{"appId":"browserhost-check-slow","from":"background","to":"failed","cause":"CdpLost"}}')
    $caseE = @{ Origins = @('about:'); Target = 'startUrl'; Outcome = 'timeout'; Holds = @(& $hold "$origin/" 45100); HoldUrls = @("$origin/") }
    $cleanE = & $score $linesE $caseE
    Assert-Case 'step 9: case 9e is clean' ($cleanE.Count -eq 0) ("problems [{0}]" -f ($cleanE -join '; '))
    $mutationsE = [ordered]@{
        'a cdpLost helloTimeout' = { param($l) $l -replace '"reason":"navigateFailed"', '"reason":"helloTimeout"' }
        'no failure entry' = { param($l) @($l | Where-Object { $_ -notlike '*pageNavigateFailed*' }) }
        'a failure entry before the deadline' = { param($l) $l -replace '2026-11-25T10:00:31.000Z', '2026-11-25T10:00:12.000Z' }
        'a failure entry after the deadline' = { param($l) $l -replace '2026-11-25T10:00:31.000Z', '2026-11-25T10:00:40.000Z' }
        'a failure entry with another reason' = { param($l) $l -replace '"reason":"navigateTimeout"', '"reason":"net::ERR_FAILED"' }
        'a failure entry without ts' = { param($l) $l -replace '"ts":"2026-11-25T10:00:31.000Z",', '' }
        'a navigation that was reported' = { param($l) @($l) + '{"msg":"pageNavigated","level":"info","data":{"appId":"browserhost-check-slow","trigger":"adoption"}}' }
        'no cdpLost' = { param($l) @($l | Where-Object { $_ -notlike '*"msg":"cdpLost"*' }) }
        'a tile that did not fail' = { param($l) @($l | Where-Object { $_ -notlike '*appStateChanged*' }) }
    }
    foreach ($name in $mutationsE.Keys) {
        $result = & $score @(& $mutationsE[$name] $linesE) $caseE
        Assert-Case "step 9: 9e $name" ($result.Count -ge 1) 'the scoring let the run through'
    }

    # 9d: the Renew after the hello, scored on the entries after the marker.
    $linesD = @(
        '{"msg":"renewSession","level":"info","data":{"appId":"browserhost-check-slow","outcome":"renewing"}}',
        '{"msg":"cdpReconnected","level":"info","data":{"appId":"browserhost-check-slow","attempts":1,"trigger":"renewSession"}}',
        '{"msg":"cdpDocumentForeign","level":"info","data":{"appId":"browserhost-check-slow","trigger":"renewSession","origin":"about:","target":"startUrl"}}',
        '{"msg":"pageNavigated","level":"info","data":{"appId":"browserhost-check-slow","trigger":"renewSession"}}',
        '{"msg":"pageHello","level":"info","data":{"appId":"browserhost-check-slow"}}',
        '{"msg":"pageSessionReady","level":"info","data":{"appId":"browserhost-check-slow"}}')
    $holdsD = @((& $hold "$origin/watch/dw-204?case=9c"), (& $hold "$origin/"))
    $urlsD = @("$origin/watch/dw-204?case=9c", "$origin/")
    $cleanD = @(Get-RenewForeignProblems -Entries (& $entriesOf $linesD) -Holds $holdsD -HoldsOrigin $origin -HoldUrls $urlsD)
    Assert-Case 'step 9: case 9d is clean' ($cleanD.Count -eq 0) ("problems [{0}]" -f ($cleanD -join '; '))
    $mutationsD = [ordered]@{
        'an adoption trigger' = { param($l) $l -replace '"trigger":"renewSession"\}\}$', '"trigger":"adoption"}}' }
        'no foreign document' = { param($l) @($l | Where-Object { $_ -notlike '*cdpDocumentForeign*' }) }
        'no navigation' = { param($l) @($l | Where-Object { $_ -notlike '*pageNavigated*' }) }
        'a wrong target' = { param($l) $l -replace '"target":"startUrl"', '"target":"unreachableUrl"' }
        'a cdpLost' = { param($l) @($l) + '{"msg":"cdpLost","level":"warn","data":{"appId":"browserhost-check-slow","reason":"helloTimeout"}}' }
        'a ready session before the navigation' = { param($l) @($l[0..1]) + '{"msg":"pageSessionReady","level":"info","data":{"appId":"browserhost-check-slow"}}' + @($l[2..5]) }
        'no hello' = { param($l) @($l | Where-Object { $_ -notlike '*pageHello*' }) }
        'a reload instead' = { param($l) @($l) + '{"msg":"pageReloaded","level":"info","data":{"appId":"browserhost-check-slow","trigger":"renewSession"}}' }
    }
    foreach ($name in $mutationsD.Keys) {
        $result = @(Get-RenewForeignProblems -Entries (& $entriesOf @(& $mutationsD[$name] $linesD)) -Holds $holdsD -HoldsOrigin $origin -HoldUrls $urlsD)
        Assert-Case "step 9: 9d $name" ($result.Count -ge 1) 'the scoring let the run through'
    }
    # The wait for a network error page (E2E 2 of 11.6): the page is read from Page.getFrameTree, where the frame's url is chrome-error://chromewebdata/ and the failed
    # address is the unreachableUrl. The replies are the JSON Chromium sends, through the same ConvertFrom-Json as Invoke-PageCdp.
    $frameReply = {
        param([string]$FrameUrl, [string]$Unreachable)
        $extra = if ($Unreachable.Length -gt 0) { ',"unreachableUrl":"' + $Unreachable + '"' } else { '' }
        '{"frameTree":{"frame":{"id":"F1","loaderId":"L1","url":"' + $FrameUrl + '","domainAndRegistry":"","securityOrigin":"://","mimeType":"text/html"' + $extra + '}}}' | ConvertFrom-Json
    }
    $errorUrl = "$ErrorOrigin/"
    $errorFrame = ConvertTo-MainFrame -Result (& $frameReply 'chrome-error://chromewebdata/' $errorUrl)
    Assert-Case 'error page: the frame of a network error page is read from Page.getFrameTree' ($errorFrame.Url -ceq 'chrome-error://chromewebdata/' -and $errorFrame.UnreachableUrl -ceq $errorUrl) ($errorFrame | ConvertTo-Json -Compress)
    Assert-Case 'error page: a network error page of the expected address is clean' ((Get-ErrorPageProblem -Frame $errorFrame -ExpectedUrl $errorUrl) -ceq '') (Get-ErrorPageProblem -Frame $errorFrame -ExpectedUrl $errorUrl)
    $pathUrl = "$origin/watch/dw-204?case=9c"
    $pathFrame = ConvertTo-MainFrame -Result (& $frameReply 'chrome-error://chromewebdata/' $pathUrl)
    Assert-Case 'error page: the error page of an address with a path and a query is clean' ((Get-ErrorPageProblem -Frame $pathFrame -ExpectedUrl $pathUrl) -ceq '') (Get-ErrorPageProblem -Frame $pathFrame -ExpectedUrl $pathUrl)
    $frameMutations = [ordered]@{
        'the failed address as the frame url (what /json/list shows)' = @{ Frame = ConvertTo-MainFrame -Result (& $frameReply $errorUrl ''); Url = $errorUrl }
        'the app page' = @{ Frame = ConvertTo-MainFrame -Result (& $frameReply "$origin/" ''); Url = $errorUrl }
        'about:blank' = @{ Frame = ConvertTo-MainFrame -Result (& $frameReply 'about:blank' ''); Url = $errorUrl }
        'an error page without unreachableUrl' = @{ Frame = ConvertTo-MainFrame -Result (& $frameReply 'chrome-error://chromewebdata/' ''); Url = $errorUrl }
        'an error page of another origin' = @{ Frame = ConvertTo-MainFrame -Result (& $frameReply 'chrome-error://chromewebdata/' 'http://127.0.0.1:2/'); Url = $errorUrl }
        'an error page of another host of the app' = @{ Frame = ConvertTo-MainFrame -Result (& $frameReply 'chrome-error://chromewebdata/' 'https://elsewhere.mediastation.invalid/'); Url = $pathUrl }
        'a reply without a main frame' = @{ Frame = ConvertTo-MainFrame -Result ('{"frameTree":{}}' | ConvertFrom-Json); Url = $errorUrl }
    }
    foreach ($name in $frameMutations.Keys) {
        $mutation = $frameMutations[$name]
        Assert-Case "error page: $name is a problem" ((Get-ErrorPageProblem -Frame $mutation.Frame -ExpectedUrl $mutation.Url).Length -gt 0) 'the check let the page through'
    }
    $wrongHoldsD = @(Get-RenewForeignProblems -Entries (& $entriesOf $linesD) -Holds @((& $hold "$origin/watch/dw-204?case=9c")) -HoldsOrigin $origin -HoldUrls $urlsD)
    Assert-Case 'step 9: 9d a hold of the Renew is missing' ($wrongHoldsD.Count -ge 1) 'the scoring let the holds through'
    # Ticket backlog-62 (DW-595): every call of Start-HoldingInterceptor in this file (from its AST) runs here with a stand-in Start-FetchInterceptor; only 9a, on the new tab page, gives -IncludeNewTab.
    $syntax = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$null)
    $holdingCalls = @($syntax.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] -and $node.GetCommandName() -ceq 'Start-HoldingInterceptor' }, $true))
    $newTabTaken = @(& {
            $seen = New-Object System.Collections.Generic.List[string]
            function Start-FetchInterceptor {
                param([int]$Port, [string]$Origin, [int]$DelayMs, [string]$ScriptDir, [string]$HoldsFile, [string]$ModulePath, [switch]$IncludeNewTab)
                $seen.Add(('{0}={1}' -f ((Split-Path -Leaf $ScriptDir) -replace '^fetch-', ''), [bool]$IncludeNewTab))
                return @{ pid = 0 }
            }
            $evidenceDir = $tmp = [System.IO.Path]::GetTempPath()
            $slowOrigin = 'https://browserhost-slow.mediastation.invalid'
            $CdpPort = 9
            $delay9e = 1000
            # 6>$null drops the Note line of each call.
            foreach ($call in $holdingCalls) { [void](& ([scriptblock]::Create($call.Extent.Text)) 6>$null) }
            $seen
        })
    $script:interceptor = $null
    Assert-Case 'step 9: only the interceptor of 9a takes the new tab page' (($newTabTaken -join ' ') -ceq '9a=True 9b=False 9c=False 9e=False') "got [$($newTabTaken -join ' ')]"
    # AD-22: this script as a child of this edition, with no MediaStation.exe, ends with exit 2 and one VERDICT line; the same run gives a second case,
    # `steps: no MediaStation.exe`: one STEP COULD-NOT-RUN no-build line for each step, in order, before the VERDICT line. LOCALAPPDATA and -EvidenceDir are in a
    # temp folder, and the child stops at the first preflight check, so no app, no browser and no config of the user is touched.
    $ErrorActionPreference = 'Continue'
    $childTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-browserhost-adopt-selftest-' + [Guid]::NewGuid().ToString('N'))
    $savedLocalAppData = $env:LOCALAPPDATA
    try {
        [void](New-Item -ItemType Directory -Path $childTemp -Force)
        $env:LOCALAPPDATA = $childTemp
        $edition = (Get-Process -Id $PID).Path
        $out = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -MediaStation (Join-Path $childTemp 'missing.exe') -EvidenceDir (Join-Path $childTemp 'evidence') 2>&1 | ForEach-Object { [string]$_ })
        $code = $LASTEXITCODE
        $verdicts = @($out | Where-Object { $_ -like 'VERDICT could not run: MediaStation.exe not found*' })
        Assert-Case 'no MediaStation.exe' ($code -eq 2 -and $verdicts.Count -eq 1) "exit $code, output [$($out -join ' | ')]"
        $stepLines = @($out | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $expected = @($Steps | ForEach-Object { "STEP $_ COULD-NOT-RUN no-build" })
        $lineProblems = @(Get-StepLineProblems -Lines $out -Steps $Steps)
        $seenVerdict = $false
        $late = $false
        foreach ($line in $out) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $late = $true }
        }
        Assert-Case 'steps: no MediaStation.exe' (($stepLines -join "`n") -ceq ($expected -join "`n") -and $seenVerdict -and -not $late -and $lineProblems.Count -eq 0) "STEP lines [$($stepLines -join ' | ')], expected [$($expected -join ' | ')], VERDICT seen $seenVerdict, a STEP line after it $late, STEP line problems [$($lineProblems -join '; ')]"
    }
    finally {
        $env:LOCALAPPDATA = $savedLocalAppData
        Remove-Item -LiteralPath $childTemp -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($script:failed -gt 0) { Write-Host "FAILED: $($script:failed) case(s)"; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

if ($SelfTest) { Invoke-SelfTest }

# --- Preflight: a missing prerequisite is "could not run" (exit 2), not a FAIL. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first" -StepReason 'no-build' }
foreach ($asset in @('page\runtime.js', "page\drivers\$Service\manifest.json")) {
    if (-not (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $MediaStation) $asset))) { Stop-CouldNotRun "the publish has no $asset next to MediaStation.exe" }
}
$edgeExe = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'),
    (Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe'),
    (Join-Path $env:LOCALAPPDATA 'Microsoft\Edge\Application\msedge.exe')
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if ($null -eq $edgeExe) { Stop-CouldNotRun 'msedge.exe not found' -StepReason 'no-hardware:edge' }
# The wait can be long, so the checks of what the run may disturb come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun -Reason $lockReason -StepReason 'lock' }
# A MediaStation of the user's (or any instance holding the mutex) is never touched: it ends the run before anything starts.
$mutexProbe = $null
$mutexExists = [System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)
if ($mutexExists) { $mutexProbe.Dispose() }
$preflight = Get-PreflightReason -MutexExists $mutexExists -Processes @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'") -TempRoot $tmp
if ($preflight) { Stop-CouldNotRun $preflight -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" -StepReason 'busy' }
# Step 9b takes the browser to `$ErrorOrigin/`, which must refuse the connection: a listener on that port would make it a server (AD-13: the check starts none).
if (@([System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object { $_.Port -eq $ErrorPort }).Count -gt 0) { Stop-CouldNotRun "something listens on port $ErrorPort (step 9b needs 127.0.0.1:$ErrorPort to refuse the connection); stop it and retry" -StepReason 'busy' }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'BrowserHost check'; icon = 'netflix.png'; service = $Service; browser = 'edge'; cdpPort = $CdpPort }
$first = $null
$second = $null
$third = $null
$fourth = $null
$fifth = $null
$sixth = $null
$seventh = $null
$eighth = $null
$ninth = $null
$slowBrowser = $null
$interceptor = $null
$trustBefore = Get-TrustSnapshot
$notBefore = [DateTimeOffset]::UtcNow
$userConfigHashBefore = Get-FolderHash -Folder $userConfigDir
$appExe = Join-Path $appDir (Split-Path -Leaf $MediaStation)
try {
    Start-StepPart -Id '1'
    # The copy of the published app and its install.json (AD-17: beside the version folder), then the check's own config.
    [void](New-Item -ItemType Directory -Path (Split-Path -Parent $appDir) -Force)
    Copy-Item -LiteralPath (Split-Path -Parent $MediaStation) -Destination $appDir -Recurse -Force
    [System.IO.File]::WriteAllText((Join-Path $tmp 'app\install.json'), (([ordered]@{ schemaVersion = 1; dataRoot = $dataRoot } | ConvertTo-Json -Compress)), $utf8)
    Write-CheckConfig -DataRoot $dataRoot -Apps @($tile)
    Note "data root $dataRoot, app copy $appDir"
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue
    Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue
    Remove-TestProfile

    # 1. A normal start up to the page's hello, then Home.
    Note '=== 1. start ==='
    $first = Start-Run
    Send-Ok -App $first
    if (-not (Wait-Log -App $first -Msg 'appWindowAttached' -Seconds 30)) { throw 'no appWindowAttached within 30s' }
    if (-not (Wait-Log -App $first -Msg 'pageHello' -Seconds $HelloSeconds)) { throw "no pageHello within ${HelloSeconds}s" }
    $launched = Get-RunEntries -ProcessId $first.Id -Msg 'appWindowAttached' | Select-Object -First 1
    $rootPid = [int]$launched.data.rootPid
    $window = [IntPtr]([int64]$launched.data.hwnd)
    Note ("started: rootPid {0} hwnd {1}" -f $rootPid, $window)
    Start-Sleep -Seconds 1
    Note 'injected Home'
    Send-Key -Vk 0x24 -Extended $true
    if (-not (Wait-For -Seconds 5 -Condition { $native::IsIconic($window) })) { Problem 'Edge window not minimized after Home in the first run' }

    Write-StepResult -Id '1' -Result (Get-StepPartResult -Id '1') -Ledger $stepLedger
    Start-StepPart -Id '2'
    # 2. Crash: MediaStation dies, Edge stays.
    Note '=== 2. kill MediaStation ==='
    $rootsBefore = Get-ProfileRoots
    Stop-Process -Id $first.Id -Force
    [void]$first.WaitForExit(10000)
    $first = $null
    Start-Sleep -Seconds 2
    $rootsAfterKill = Get-ProfileRoots
    Note ("roots before kill [{0}], after kill [{1}]" -f ($rootsBefore -join ','), ($rootsAfterKill -join ','))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'killed'; rootPid = $rootPid; rootsBefore = $rootsBefore; rootsAfterKill = $rootsAfterKill })
    if ($rootsAfterKill.Count -ne 1 -or $rootsAfterKill[0] -ne $rootPid) { throw "after the kill the profile roots are [$($rootsAfterKill -join ',')], expected [$rootPid]" }

    Write-StepResult -Id '2' -Result (Get-StepPartResult -Id '2') -Ledger $stepLedger
    Start-StepPart -Id '3'
    # 3. Restart: adoption without a second launch.
    Note '=== 3. restart and adoption ==='
    $second = Start-Run
    if (-not (Wait-Log -App $second -Msg 'appAdopted' -Seconds 30)) { Problem 'no appAdopted within 30s' }
    $shellAfterAdopt = Test-ShellForeground -App $second -Seconds 5
    if (-not (Wait-Log -App $second -Msg 'probeExisting' -Seconds 30)) { Problem 'no probeExisting within 30s' }
    [void](Wait-Log -App $second -Msg 'audioRuleApplied' -Seconds 5 -Where { [int]$_.data.rootPid -eq $rootPid -and $_.data.muted -eq $true })
    $entries = @(Get-RunEntries -ProcessId $second.Id)
    $probe = $entries | Where-Object { $_.msg -eq 'probeExisting' } | Select-Object -First 1
    $adopted = $entries | Where-Object { $_.msg -eq 'appAdopted' } | Select-Object -First 1
    $connected = @($entries | Where-Object { $_.msg -eq 'cdpConnected' })
    $mutes = @($entries | Where-Object { $_.msg -eq 'audioRuleApplied' -and [int]$_.data.rootPid -eq $rootPid -and $_.data.muted -eq $true })
    $launches = @($entries | Where-Object { $_.msg -eq 'appLaunch' })
    # Story 7.32: the question to the page runs beside the probe, so its entry may come a moment later.
    [void](Wait-Log -App $second -Msg 'adoptionProbed' -Seconds 15)
    $probed = @(Get-RunEntries -ProcessId $second.Id -Msg 'adoptionProbed')
    $reloadsOnAdopt = @(Get-RunEntries -ProcessId $second.Id -Msg 'pageReloaded')
    # Ticket 12.3: counted apart from the reloads, because a document outside the app gets a navigation, not a reload.
    $navigationsOnAdopt = @(Get-RunEntries -ProcessId $second.Id -Msg 'pageNavigated' | Where-Object { $_.data.trigger -eq 'adoption' })
    $rootsAfterAdopt = Get-ProfileRoots
    foreach ($e in @($probe, $adopted) + $connected + $probed) { if ($null -ne $e) { Note ("{0} {1}" -f $e.msg, ($e.data | ConvertTo-Json -Compress)) } }
    if ($null -eq $probe -or $probe.data.outcome -ne 'adopted' -or [int]$probe.data.rootPid -ne $rootPid) { Problem "probeExisting is not {adopted, rootPid: $rootPid}" }
    if ($null -eq $adopted -or [int]$adopted.data.rootPid -ne $rootPid) { Problem "appAdopted is not for root $rootPid" }
    if ($connected.Count -ne 1 -or $connected[0].data.adopted -ne $true) { Problem 'expected one cdpConnected {adopted: true}' }
    if ($mutes.Count -lt 1) { Problem "no audioRuleApplied {rootPid: $rootPid, muted: true}" }
    if ($launches.Count -ne 0) { Problem "appLaunch x$($launches.Count) in the adopting run" }
    if ($probed.Count -ne 1 -or $probed[0].data.result -ne 'unhandled' -or $probed[0].data.action -ne 'ready') { Problem ('expected one adoptionProbed {result: unhandled, action: ready}, got: ' + (@($probed | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    if (@($probed | Where-Object { $_.data.result -eq 'foreign' }).Count -ne 0) { Problem 'adoptionProbed {result: foreign} for a document on the app origin' }
    if ($reloadsOnAdopt.Count -ne 0) { Problem "pageReloaded x$($reloadsOnAdopt.Count) after adopting a document with PageRuntime" }
    if ($navigationsOnAdopt.Count -ne 0) { Problem "pageNavigated {trigger: adoption} x$($navigationsOnAdopt.Count) after adopting a document on the app origin" }
    if ($rootsAfterAdopt.Count -ne 1 -or $rootsAfterAdopt[0] -ne $rootPid) { Problem "profile roots after adoption [$($rootsAfterAdopt -join ',')], expected [$rootPid]" }
    $adoptedWindow = if ($null -ne $adopted) { [IntPtr]([int64]$adopted.data.hwnd) } else { $window }
    [void](Wait-For -Seconds 5 -Condition { $native::IsIconic($adoptedWindow) })
    $shot = Save-Evidence -PassThru -Stage 'after-adoption' -Window $adoptedWindow -Extra @{ rootPid = $rootPid; rootsAfterAdopt = $rootsAfterAdopt; shellForeground = $shellAfterAdopt; probe = $probe.data; adopted = $adopted.data; mutes = @($mutes | ForEach-Object { $_.data }); adoptionProbed = @($probed | ForEach-Object { $_.data }); pageReloaded = $reloadsOnAdopt.Count; pageNavigatedAdoption = $navigationsOnAdopt.Count }
    Note ("after adoption: shell foreground {0} (waited {1} ms), iconic={2} visible={3}, roots [{4}]" -f $shellAfterAdopt.ok, $shellAfterAdopt.waitedMs, $shot.iconic, $shot.visible, ($rootsAfterAdopt -join ','))
    if (-not $shellAfterAdopt.ok) { Problem 'the shell is not foreground within 5 s of the adoption' }
    if (-not ($shot.iconic -and $shot.visible)) { Problem 'adopted Edge window is not IsIconic and IsWindowVisible' }

    Write-StepResult -Id '3' -Result (Get-StepPartResult -Id '3') -Ledger $stepLedger
    Start-StepPart -Id '4'
    # 4. Synthetic wake: RenewSession on the adopted session.
    Note '=== 4. synthetic resume ==='
    $second.Refresh()
    $msWindow = [IntPtr]$second.MainWindowHandle
    if (-not $native::PostMessage($msWindow, $WM_POWERBROADCAST, [IntPtr]$PBT_APMRESUMEAUTOMATIC, [IntPtr]::Zero)) { throw "PostMessage(WM_POWERBROADCAST) failed (Win32: $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error()))." }
    $resumedAt = [DateTimeOffset]::UtcNow
    Add-Jsonl -Record ([ordered]@{ utc = $resumedAt.ToString('o'); stage = 'synthetic-resume'; hwnd = $msWindow.ToInt64(); source = 'PBT_APMRESUMEAUTOMATIC'; synthetic = $true })
    if (-not (Wait-Log -App $second -Msg 'systemResumed' -Seconds 10)) { Problem 'no systemResumed within 10s' }
    if (-not (Wait-Log -App $second -Msg 'renewSession' -Seconds 10 -Where { $_.data.outcome -eq 'renewing' })) { Problem 'no renewSession {renewing} within 10s' }
    if (-not (Wait-Log -App $second -Msg 'cdpReconnected' -Seconds 35 -Where { $_.data.trigger -eq 'renewSession' })) { Problem 'no cdpReconnected {trigger: renewSession} within 35s' }
    $entries = @(Get-RunEntries -ProcessId $second.Id)
    foreach ($msg in @('systemResumed', 'renewSession', 'cdpReconnected')) {
        foreach ($e in @($entries | Where-Object { $_.msg -eq $msg })) { Note ("{0} {1}" -f $e.msg, ($e.data | ConvertTo-Json -Compress)) }
    }
    $shellAfterRenew = Test-ShellForeground -App $second -Seconds 2
    $rootsAfterRenew = Get-ProfileRoots
    $lost = @($entries | Where-Object { $_.msg -in @('cdpLost', 'cdpClosed', 'processExited') })
    $shot = Save-Evidence -PassThru -Stage 'after-renew' -Window $adoptedWindow -Extra @{ rootsAfterRenew = $rootsAfterRenew; shellForeground = $shellAfterRenew; renew = @($entries | Where-Object { $_.msg -eq 'renewSession' } | ForEach-Object { $_.data }); reconnected = @($entries | Where-Object { $_.msg -eq 'cdpReconnected' } | ForEach-Object { $_.data }) }
    Note ("after renew: shell foreground {0}, roots [{1}], iconic={2}" -f $shellAfterRenew.ok, ($rootsAfterRenew -join ','), $shot.iconic)
    if ($rootsAfterRenew.Count -ne 1 -or $rootsAfterRenew[0] -ne $rootPid) { Problem "profile roots after renew [$($rootsAfterRenew -join ',')], expected [$rootPid]" }
    if (-not $shellAfterRenew.ok) { Problem 'the shell is not foreground after the synthetic resume' }
    if ($lost.Count -ne 0) { Problem ('unexpected ' + (($lost | ForEach-Object { $_.msg }) -join ', ')) }

    Write-StepResult -Id '4' -Result (Get-StepPartResult -Id '4') -Ledger $stepLedger
    Start-StepPart -Id '5'
    # 5. The bridge after renew: OK brings Edge back, a reload gives a hello on the renewed session.
    Note '=== 5. OK and reload ==='
    $hellosBefore = @(Get-RunEntries -ProcessId $second.Id -Msg 'pageHello').Count
    Send-Ok -App $second
    $edgeFront = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $adoptedWindow.ToInt64() }
    Note ("Edge foreground after OK: {0} ({1})" -f $edgeFront, ((Get-Foreground) | ConvertTo-Json -Compress))
    if (-not $edgeFront) { Problem 'Edge window is not foreground after OK on the tile' }
    Start-Sleep -Seconds 1
    Note 'injected F5'
    Send-Key -Vk 0x74
    $reloaded = Wait-For -Seconds $HelloSeconds -Condition { @(Get-RunEntries -ProcessId $second.Id -Msg 'pageHello').Count -gt $hellosBefore }
    $key = 'F5'
    if (-not $reloaded) {
        Note 'no pageHello after F5; injected Ctrl+R'
        $key = 'Ctrl+R'
        Set-Front -Handle $adoptedWindow
        Start-Sleep -Milliseconds 500
        Send-Chord -Modifier 0x11 -Vk 0x52
        $reloaded = Wait-For -Seconds $HelloSeconds -Condition { @(Get-RunEntries -ProcessId $second.Id -Msg 'pageHello').Count -gt $hellosBefore }
    }
    $hellos = @(Get-RunEntries -ProcessId $second.Id -Msg 'pageHello')
    Note ("pageHello x{0} (before reload {1}) after {2}" -f $hellos.Count, $hellosBefore, $key)
    if (-not $reloaded) { Problem 'no new pageHello after the reload' }
    $shot = Save-Evidence -PassThru -Stage 'after-reload' -Window $adoptedWindow -Extra @{ reloadKey = $key; pageHello = @($hellos | ForEach-Object { $_.data }) }
    if ($shot.foreground.hwnd -ne $adoptedWindow.ToInt64()) { Problem 'Edge window is not foreground after the reload' }

    $entries = @(Get-RunEntries -ProcessId $second.Id)
    Assert-Levels -Stage 'adopting run' -Entries $entries
    $launchesInAdoptingRun = @($entries | Where-Object { $_.msg -eq 'appLaunch' }).Count
    $reloadsInAdoptingRun = @($entries | Where-Object { $_.msg -eq 'pageReloaded' }).Count
    $navigationsInAdoptingRun = @($entries | Where-Object { $_.msg -eq 'pageNavigated' -and $_.data.trigger -eq 'adoption' }).Count
    if ($reloadsInAdoptingRun -ne 0) { Problem "pageReloaded x$reloadsInAdoptingRun in the adopting run (F5 is the page's own reload, not the host's)" }
    if ($navigationsInAdoptingRun -ne 0) { Problem "pageNavigated {trigger: adoption} x$navigationsInAdoptingRun in the adopting run" }

    Write-StepResult -Id '5' -Result (Get-StepPartResult -Id '5') -Ledger $stepLedger
    Start-StepPart -Id '6'
    # 6. Story 7.32 (DW-72): a document loaded while MediaStation is down has no PageRuntime, and the adoption reloads it.
    Note '=== 6. adoption of a document without PageRuntime ==='
    Start-Sleep -Seconds 1
    Note 'injected Home'
    Send-Key -Vk 0x24 -Extended $true
    if (-not (Wait-For -Seconds 5 -Condition { $native::IsIconic($adoptedWindow) })) { Problem 'Edge window not minimized after Home in the adopting run' }
    Start-Sleep -Seconds 1
    Stop-Process -Id $second.Id -Force
    [void]$second.WaitForExit(10000)
    $second = $null
    Start-Sleep -Seconds 2
    $rootsAfterSecondKill = Get-ProfileRoots
    if ($rootsAfterSecondKill.Count -ne 1 -or $rootsAfterSecondKill[0] -ne $rootPid) { throw "after the second kill the profile roots are [$($rootsAfterSecondKill -join ',')], expected [$rootPid]" }
    $originBefore = Get-DocumentOrigin
    Note 'tool CDP: location.reload() in the main frame'
    # Deferred, so the reply leaves before the navigation starts.
    [void](Invoke-PageEvaluate -Expression "setTimeout(()=>location.reload(),0); 'sent'")
    $originAfter = $null
    $newDocument = Wait-For -Seconds 30 -Condition {
        try { $script:originAfter = Get-DocumentOrigin } catch { $script:originAfter = $null }
        $null -ne $script:originAfter -and $script:originAfter -ne $originBefore
    }
    if (-not $newDocument) { throw "no new document within 30s after location.reload() (timeOrigin $originBefore -> $originAfter)" }
    Start-Sleep -Seconds 2
    $hasRuntime = Test-DocumentHasRuntime
    Note ("tool reload: timeOrigin {0} -> {1}, PageRuntime in the new document: {2}" -f $originBefore, $originAfter, $hasRuntime)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'tool-reload'; rootPid = $rootPid; timeOriginBefore = $originBefore; timeOriginAfter = $originAfter; documentHasRuntime = $hasRuntime })
    if ($hasRuntime) { Problem 'the document reloaded by the tool already has PageRuntime, so the adoption has nothing to reload' }

    $third = Start-Run
    if (-not (Wait-Log -App $third -Msg 'probeExisting' -Seconds 30)) { Problem 'third run: no probeExisting within 30s' }
    if (-not (Wait-Log -App $third -Msg 'pageReloaded' -Seconds 30)) { Problem 'third run: no pageReloaded within 30s' }
    if (-not (Wait-Log -App $third -Msg 'pageHello' -Seconds $HelloSeconds)) { Problem "third run: no pageHello within ${HelloSeconds}s" }
    if (-not (Wait-Log -App $third -Msg 'pauseResolved' -Seconds 30 -Where { $null -ne $_.data.cmdId })) { Problem 'third run: no pauseResolved with a cmdId within 30s' }
    $shellAfterReload = Test-ShellForeground -App $third -Seconds 5
    [void](Wait-For -Seconds 5 -Condition { $native::IsIconic($adoptedWindow) })
    $entries = @(Get-RunEntries -ProcessId $third.Id)
    $probe3 = @($entries | Where-Object { $_.msg -eq 'probeExisting' })
    $probed3 = @($entries | Where-Object { $_.msg -eq 'adoptionProbed' })
    $reloaded3 = @($entries | Where-Object { $_.msg -eq 'pageReloaded' })
    $navigated3 = @($entries | Where-Object { $_.msg -eq 'pageNavigated' -and $_.data.trigger -eq 'adoption' })
    $lost3 = @($entries | Where-Object { $_.msg -eq 'cdpLost' })
    $launches3 = @($entries | Where-Object { $_.msg -eq 'appLaunch' })
    $reloadAt = Get-EntryIndex -Entries $entries -Msg 'pageReloaded' -Where { param($e) $e.data.trigger -eq 'adoption' }
    # Anchor: the hello wait is armed before Page.reload, so `hello` may be logged before `pageReloaded`; the decision
    # entry `adoptionProbed {noRuntime, reload}` precedes both.
    $probedAt = Get-EntryIndex -Entries $entries -Msg 'adoptionProbed' -Where { param($e) $e.data.result -eq 'noRuntime' -and $e.data.action -eq 'reload' }
    $helloAt = if ($probedAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageHello' -From ($probedAt + 1) } else { -1 }
    $readyAt = if ($helloAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageSessionReady' -From ($helloAt + 1) } else { -1 }
    $pauseAt = if ($readyAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pauseResolved' -From ($readyAt + 1) -Where { param($e) $null -ne $e.data.cmdId } } else { -1 }
    $readyBeforeReload = if ($probedAt -ge 0) { @($entries[0..$probedAt] | Where-Object { $_.msg -eq 'pageSessionReady' }).Count } else { -1 }
    foreach ($e in @($probe3 + $probed3 + $reloaded3 + @($entries | Where-Object { $_.msg -in @('pageHello', 'pageSessionReady', 'pauseResolved') }))) { Note ("{0} {1}" -f $e.msg, ($e.data | ConvertTo-Json -Compress)) }
    if ($probe3.Count -ne 1 -or $probe3[0].data.outcome -ne 'adopted' -or [int]$probe3[0].data.rootPid -ne $rootPid) { Problem "third run: probeExisting is not {adopted, rootPid: $rootPid}" }
    if ($probed3.Count -ne 1 -or $probed3[0].data.result -ne 'noRuntime' -or $probed3[0].data.action -ne 'reload') { Problem ('third run: expected one adoptionProbed {result: noRuntime, action: reload}, got: ' + (@($probed3 | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    if ($reloaded3.Count -ne 1 -or $reloadAt -lt 0) { Problem ('third run: expected one pageReloaded {trigger: adoption}, got: ' + (@($reloaded3 | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    if ($navigated3.Count -ne 0) { Problem "third run: pageNavigated {trigger: adoption} x$($navigated3.Count) for a document on the app origin" }
    if ($helloAt -lt 0) { Problem 'third run: no pageHello after adoptionProbed {noRuntime, reload}' }
    if ($readyAt -lt 0) { Problem 'third run: no pageSessionReady after that pageHello' }
    if ($readyBeforeReload -ne 0) { Problem "third run: pageSessionReady x$readyBeforeReload before the adoption's reload" }
    if ($pauseAt -lt 0) { Problem 'third run: no pauseResolved with a cmdId after that pageSessionReady' }
    if ($lost3.Count -ne 0) { Problem "third run: cdpLost x$($lost3.Count)" }
    if ($launches3.Count -ne 0) { Problem "third run: appLaunch x$($launches3.Count)" }
    $pauseData = if ($pauseAt -ge 0) { $entries[$pauseAt].data } else { $null }
    $shot = Save-Evidence -PassThru -Stage 'after-adoption-reload' -Window $adoptedWindow -Extra @{ rootPid = $rootPid; shellForeground = $shellAfterReload; probe = @($probe3 | ForEach-Object { $_.data }); adoptionProbed = @($probed3 | ForEach-Object { $_.data }); pageReloaded = @($reloaded3 | ForEach-Object { $_.data }); pageNavigatedAdoption = $navigated3.Count; pageHelloAfterReload = ($helloAt -ge 0); pageSessionReadyAfterHello = ($readyAt -ge 0); pageSessionReadyBeforeReload = $readyBeforeReload; pauseResolved = $pauseData; cdpLost = $lost3.Count }
    Note ("after the adoption's reload: shell foreground {0} (waited {1} ms), iconic={2} visible={3}" -f $shellAfterReload.ok, $shellAfterReload.waitedMs, $shot.iconic, $shot.visible)
    if (-not $shellAfterReload.ok) { Problem 'third run: the shell is not foreground after the adoption' }
    if (-not ($shot.iconic -and $shot.visible)) { Problem 'third run: the adopted Edge window is not IsIconic and IsWindowVisible' }

    # The bridge on the reloaded document: OK brings Edge back and a Right arrow reaches the page.
    $deliveredBefore = @(Get-RunEntries -ProcessId $third.Id -Msg 'pageActionDelivered').Count
    Send-Ok -App $third
    $edgeFront3 = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $adoptedWindow.ToInt64() }
    Note ("Edge foreground after OK (third run): {0} ({1})" -f $edgeFront3, ((Get-Foreground) | ConvertTo-Json -Compress))
    if (-not $edgeFront3) { Problem 'third run: Edge window is not foreground after OK on the tile' }
    Start-Sleep -Seconds 1
    Note 'injected Right'
    Send-Key -Vk 0x27 -Extended $true
    $actionDelivered = Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $third.Id -Msg 'pageActionDelivered').Count -gt $deliveredBefore }
    $delivered3 = @(Get-RunEntries -ProcessId $third.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
    Note ('pageActionDelivered after Right: ' + (@($delivered3 | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; '))
    if (-not $actionDelivered) { Problem 'third run: no new pageActionDelivered within 5 s of the Right arrow' }
    [void](Save-Evidence -Stage 'after-adoption-reload-action' -Window $adoptedWindow -Extra @{ edgeForeground = $edgeFront3; pageActionDelivered = @($delivered3 | ForEach-Object { $_.data }) })

    $entries = @(Get-RunEntries -ProcessId $third.Id)
    Assert-Levels -Stage 'reloading adoption run' -Entries $entries

    Write-StepResult -Id '6' -Result (Get-StepPartResult -Id '6') -Ledger $stepLedger
    Start-StepPart -Id '7'
    # 7. Ticket 12.3 (AD-10, DW-160): Home on the remote while MediaStation is down takes the kiosk to the browser's own
    # page, and the adoption navigates it back to startUrl instead of asking it or reloading it.
    Note '=== 7. adoption of a document outside the app ==='
    $manifestPath = Join-Path (Split-Path -Parent $MediaStation) "page\drivers\$Service\manifest.json"
    $startUrl = [string]((Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json).startUrl)
    $startOrigin = Get-UrlOrigin -Url $startUrl
    if ($null -eq $startOrigin) { throw "the published manifest $manifestPath has no absolute startUrl" }
    Set-Front -Handle $adoptedWindow
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $adoptedWindow.ToInt64() })) { Problem 'Edge window is not foreground before the third kill' }
    Stop-Process -Id $third.Id -Force
    [void]$third.WaitForExit(10000)
    $third = $null
    Start-Sleep -Seconds 2
    $rootsAfterThirdKill = Get-ProfileRoots
    if ($rootsAfterThirdKill.Count -ne 1 -or $rootsAfterThirdKill[0] -ne $rootPid) { throw "after the third kill the profile roots are [$($rootsAfterThirdKill -join ',')], expected [$rootPid]" }
    $originBeforeHome = Get-UrlOrigin -Url (Get-PageUrl)
    Set-Front -Handle $adoptedWindow
    Start-Sleep -Milliseconds 500
    $edgeFrontForHome = (Get-Foreground).hwnd -eq $adoptedWindow.ToInt64()
    Note ("injected VK_BROWSER_HOME (Edge foreground: {0}, page origin {1})" -f $edgeFrontForHome, $originBeforeHome)
    Send-Key -Vk 0xAC -Extended $true
    $foreignUrl = $null
    $leftTheApp = { try { $script:foreignUrl = Get-PageUrl } catch { $script:foreignUrl = $null }; $null -ne $script:foreignUrl -and (Get-UrlOrigin -Url $script:foreignUrl) -ne $startOrigin }
    $foreignBy = 'browserHome'
    if (-not (Wait-For -Seconds 10 -Condition $leftTheApp)) {
        Note ("Browser Home left the page on {0}; tool CDP: location.href = 'about:blank'" -f (Get-UrlOrigin -Url $foreignUrl))
        $foreignBy = 'toolAboutBlank'
        [void](Invoke-PageEvaluate -Expression "setTimeout(()=>{location.href='about:blank'},0); 'sent'")
        if (-not (Wait-For -Seconds 10 -Condition $leftTheApp)) { throw "the page did not leave $startOrigin within 10 s of location.href = 'about:blank'" }
    }
    # Edge's new tab page: `/json/list` names it edge://newtab/, while the main frame's document (what Page.getFrameTree
    # gives the adoption) is https://ntp.msn.com/... (seen on UM760), and the page can move on by itself. So the tool
    # reads both origins until they hold for 2 s (at most 10 s) and keeps every foreign origin it saw.
    $foreignOrigins = New-Object System.Collections.Generic.List[string]
    $seenOrigins = {
        $listOrigin = $null; $documentOrigin = $null
        try { $listOrigin = Get-UrlOrigin -Url (Get-PageUrl) } catch { $listOrigin = $null }
        try { $documentOrigin = Get-UrlOrigin -Url ([string](Invoke-PageEvaluate -Expression 'location.href')) } catch { $documentOrigin = $null }
        foreach ($origin in @($listOrigin, $documentOrigin)) { if ($null -ne $origin -and $origin -ne $startOrigin -and -not $foreignOrigins.Contains($origin)) { $foreignOrigins.Add($origin) } }
        return '{0}|{1}' -f $listOrigin, $documentOrigin
    }
    $foreignOrigins.Add((Get-UrlOrigin -Url $foreignUrl))
    $lastSeen = & $seenOrigins
    $stableSince = [DateTimeOffset]::UtcNow
    [void](Wait-For -Seconds 10 -Condition {
        $seen = & $seenOrigins
        if ($seen -ne $script:lastSeen) { $script:lastSeen = $seen; $script:stableSince = [DateTimeOffset]::UtcNow }
        ([DateTimeOffset]::UtcNow - $script:stableSince).TotalSeconds -ge 2
    })
    $foreignOrigin = $foreignOrigins[$foreignOrigins.Count - 1]
    Note ("foreign page before the start: /json/list|document origins {0}" -f $lastSeen)
    Note ("foreign document by {0}: origins seen [{1}], before the start {2}" -f $foreignBy, ($foreignOrigins -join ', '), $foreignOrigin)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'foreign-document'; rootPid = $rootPid; by = $foreignBy; edgeForegroundForHome = $edgeFrontForHome; originBefore = $originBeforeHome; foreignOrigins = @($foreignOrigins); foreignOrigin = $foreignOrigin; startOrigin = $startOrigin })
    if (@($lastSeen.Split('|')) -ccontains $startOrigin) { throw "the page went back to $startOrigin before the start ($lastSeen)" }

    $fourth = Start-Run
    if (-not (Wait-Log -App $fourth -Msg 'probeExisting' -Seconds 30)) { Problem 'fourth run: no probeExisting within 30s' }
    if (-not (Wait-Log -App $fourth -Msg 'pageNavigated' -Seconds 30 -Where { $_.data.trigger -eq 'adoption' })) { Problem 'fourth run: no pageNavigated {trigger: adoption} within 30s' }
    if (-not (Wait-Log -App $fourth -Msg 'pageHello' -Seconds $HelloSeconds)) { Problem "fourth run: no pageHello within ${HelloSeconds}s" }
    if (-not (Wait-Log -App $fourth -Msg 'pauseResolved' -Seconds 30 -Where { $null -ne $_.data.cmdId })) { Problem 'fourth run: no pauseResolved with a cmdId within 30s' }
    $shellAfterForeign = Test-ShellForeground -App $fourth -Seconds 5
    [void](Wait-For -Seconds 5 -Condition { $native::IsIconic($adoptedWindow) })
    $entries = @(Get-RunEntries -ProcessId $fourth.Id)
    $probe4 = @($entries | Where-Object { $_.msg -eq 'probeExisting' })
    $probed4 = @($entries | Where-Object { $_.msg -eq 'adoptionProbed' })
    $navigated4 = @($entries | Where-Object { $_.msg -eq 'pageNavigated' -and $_.data.trigger -eq 'adoption' })
    $navigateFailed4 = @($entries | Where-Object { $_.msg -eq 'pageNavigateFailed' })
    $reloaded4 = @($entries | Where-Object { $_.msg -eq 'pageReloaded' })
    $lost4 = @($entries | Where-Object { $_.msg -eq 'cdpLost' })
    $launches4 = @($entries | Where-Object { $_.msg -eq 'appLaunch' })
    # Anchor: the hello wait is armed before Page.navigate, so `hello` may be logged before `pageNavigated`; the decision
    # entry `adoptionProbed {foreign, navigate}` precedes both.
    $probedAt = Get-EntryIndex -Entries $entries -Msg 'adoptionProbed' -Where { param($e) $e.data.result -eq 'foreign' -and $e.data.action -eq 'navigate' }
    $helloAt = if ($probedAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageHello' -From ($probedAt + 1) } else { -1 }
    $readyAt = if ($helloAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pageSessionReady' -From ($helloAt + 1) } else { -1 }
    $pauseAt = if ($readyAt -ge 0) { Get-EntryIndex -Entries $entries -Msg 'pauseResolved' -From ($readyAt + 1) -Where { param($e) $null -ne $e.data.cmdId } } else { -1 }
    $readyBeforeNavigate = if ($probedAt -ge 0) { @($entries[0..$probedAt] | Where-Object { $_.msg -eq 'pageSessionReady' }).Count } else { -1 }
    foreach ($e in @($probe4 + $probed4 + $navigated4 + $navigateFailed4 + $reloaded4 + @($entries | Where-Object { $_.msg -in @('pageHello', 'pageSessionReady', 'pauseResolved') }))) { Note ("{0} {1}" -f $e.msg, ($e.data | ConvertTo-Json -Compress)) }
    if ($probe4.Count -ne 1 -or $probe4[0].data.outcome -ne 'adopted' -or [int]$probe4[0].data.rootPid -ne $rootPid) { Problem "fourth run: probeExisting is not {adopted, rootPid: $rootPid}" }
    if ($probed4.Count -ne 1 -or $probed4[0].data.result -ne 'foreign' -or $probed4[0].data.action -ne 'navigate' -or $foreignOrigins -notcontains [string]$probed4[0].data.origin) { Problem ("fourth run: expected one adoptionProbed {result: foreign, action: navigate, origin: one of [$($foreignOrigins -join ', ')]}, got: " + (@($probed4 | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    # The origin only (AD-10): the scheme and the authority, never a path or a query.
    if ($probed4.Count -eq 1 -and [string]$probed4[0].data.origin -notmatch '^[a-z][a-z0-9+.-]*:(//[^/?#]+)?$') { Problem "fourth run: adoptionProbed.origin '$($probed4[0].data.origin)' is not an origin" }
    if ($navigated4.Count -ne 1) { Problem ('fourth run: expected one pageNavigated {trigger: adoption}, got: ' + (@($navigated4 | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    if ($navigateFailed4.Count -ne 0) { Problem "fourth run: pageNavigateFailed x$($navigateFailed4.Count)" }
    if ($reloaded4.Count -ne 0) { Problem "fourth run: pageReloaded x$($reloaded4.Count) for a document outside the app" }
    if ($helloAt -lt 0) { Problem 'fourth run: no pageHello after adoptionProbed {foreign, navigate}' }
    if ($readyAt -lt 0) { Problem 'fourth run: no pageSessionReady after that pageHello' }
    if ($readyBeforeNavigate -ne 0) { Problem "fourth run: pageSessionReady x$readyBeforeNavigate before the adoption's navigation" }
    if ($pauseAt -lt 0) { Problem 'fourth run: no pauseResolved with a cmdId after that pageSessionReady' }
    if ($lost4.Count -ne 0) { Problem "fourth run: cdpLost x$($lost4.Count)" }
    if ($launches4.Count -ne 0) { Problem "fourth run: appLaunch x$($launches4.Count)" }
    $pauseData4 = if ($pauseAt -ge 0) { $entries[$pauseAt].data } else { $null }
    $shot = Save-Evidence -PassThru -Stage 'after-foreign-adoption' -Window $adoptedWindow -Extra @{ rootPid = $rootPid; foreignBy = $foreignBy; foreignOrigin = $foreignOrigin; startOrigin = $startOrigin; shellForeground = $shellAfterForeign; probe = @($probe4 | ForEach-Object { $_.data }); adoptionProbed = @($probed4 | ForEach-Object { $_.data }); pageNavigated = @($navigated4 | ForEach-Object { $_.data }); pageReloaded = $reloaded4.Count; pageHelloAfterNavigate = ($helloAt -ge 0); pageSessionReadyAfterHello = ($readyAt -ge 0); pageSessionReadyBeforeNavigate = $readyBeforeNavigate; pauseResolved = $pauseData4; cdpLost = $lost4.Count }
    Note ("after the adoption's navigation: shell foreground {0} (waited {1} ms), iconic={2} visible={3}" -f $shellAfterForeign.ok, $shellAfterForeign.waitedMs, $shot.iconic, $shot.visible)
    if (-not $shellAfterForeign.ok) { Problem 'fourth run: the shell is not foreground after the adoption' }
    if (-not ($shot.iconic -and $shot.visible)) { Problem 'fourth run: the adopted Edge window is not IsIconic and IsWindowVisible' }

    # OK on the tile shows the service's page, never the browser's: the window on top and the page on the startUrl origin.
    $deliveredBefore = @(Get-RunEntries -ProcessId $fourth.Id -Msg 'pageActionDelivered').Count
    Send-Ok -App $fourth
    $edgeFront4 = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $adoptedWindow.ToInt64() }
    Note ("Edge foreground after OK (fourth run): {0} ({1})" -f $edgeFront4, ((Get-Foreground) | ConvertTo-Json -Compress))
    if (-not $edgeFront4) { Problem 'fourth run: Edge window is not foreground after OK on the tile' }
    $pageOriginAfterOk = Get-UrlOrigin -Url (Get-PageUrl)
    Note ("page origin after OK: {0} (startUrl origin {1})" -f $pageOriginAfterOk, $startOrigin)
    if ($pageOriginAfterOk -ne $startOrigin) { Problem "fourth run: after OK /json/list shows a page on $pageOriginAfterOk, not on the startUrl origin $startOrigin" }
    Start-Sleep -Seconds 1
    Note 'injected Right'
    Send-Key -Vk 0x27 -Extended $true
    $actionDelivered4 = Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $fourth.Id -Msg 'pageActionDelivered').Count -gt $deliveredBefore }
    $delivered4 = @(Get-RunEntries -ProcessId $fourth.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
    Note ('pageActionDelivered after Right: ' + (@($delivered4 | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; '))
    if (-not $actionDelivered4) { Problem 'fourth run: no new pageActionDelivered within 5 s of the Right arrow' }
    [void](Save-Evidence -Stage 'after-foreign-adoption-ok' -Window $adoptedWindow -Extra @{ edgeForeground = $edgeFront4; pageOrigin = $pageOriginAfterOk; startOrigin = $startOrigin; pageActionDelivered = @($delivered4 | ForEach-Object { $_.data }) })

    $entries = @(Get-RunEntries -ProcessId $fourth.Id)
    Assert-Levels -Stage 'foreign adoption run' -Entries $entries
    Write-StepResult -Id '7' -Result (Get-StepPartResult -Id '7') -Ledger $stepLedger
    Start-StepPart -Id '8'
    # 8. Ticket 11.5 (AD-14 "Okno adopcji", AD-13 "Wlasne CDP kontroli", DW-191, DW-192, DW-216): the wait for `hello` after an adoption lasts as long as the page
    # is slow, so OK, an arrow and Back after the shell is up land in it deterministically. The check starts a browser of its own (the argument list of
    # BrowserLaunch.BuildArguments, the tile's profile and port, `about:blank`) and an interceptor of its own that holds the document request of the start page
    # for 8 s; MediaStation then adopts that browser, navigates it to the start page and waits for the page's `hello`. Those keys must leave info entries only.
    Note '=== 8. adoption window with a slow start page ==='
    if ($null -ne $fourth -and -not $fourth.HasExited) {
        [void]$fourth.CloseMainWindow()
        if (-not $fourth.WaitForExit(8000)) { Stop-Process -Id $fourth.Id -Force -ErrorAction SilentlyContinue }
    }
    $fourth = $null
    Remove-TestProfile
    if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { throw "port $CdpPort is still listening after the step 7 browser was closed" }
    [void](Write-SlowPageDriver -AppDir $appDir -Service $SlowService)
    $slowOrigin = Get-SlowPageOrigin -Service $SlowService
    $profileDir = Join-Path $dataRoot "profiles\$SlowAppId"
    $slowTile = [ordered]@{ type = 'web'; id = $SlowAppId; category = 'video'; title = 'BrowserHost slow check'; icon = 'netflix.png'; service = $SlowService; browser = 'edge'; cdpPort = $CdpPort }
    Write-CheckConfig -DataRoot $dataRoot -Apps @($slowTile)
    $slowBrowser = Start-CheckBrowser -EdgeExe $edgeExe -ProfileDir $profileDir -Port $CdpPort -CheckFolder $tmp -UserConfigDir $userConfigDir
    $holdsFile = Join-Path $evidenceDir 'fetch-holds.jsonl'
    $interceptor = Start-FetchInterceptor -Port $CdpPort -Origin $slowOrigin -DelayMs 8000 -ScriptDir (Join-Path $tmp 'fetch') -HoldsFile $holdsFile -ModulePath (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1')
    $slowRoot = [int]$slowBrowser.rootPid
    Note ("check browser pid {0}, root {1}, port {2}, profile {3}; interceptor pid {4}, origin {5}, delay 8000 ms" -f $slowBrowser.pid, $slowRoot, $CdpPort, $profileDir, $interceptor.pid, $slowOrigin)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'check-browser'; pid = $slowBrowser.pid; rootPid = $slowRoot; port = $CdpPort; profile = $profileDir; arguments = @(Get-CheckBrowserArguments -ProfileDir $profileDir -Port $CdpPort); interceptorPid = $interceptor.pid; origin = $slowOrigin; delayMs = 8000 })

    $fifth = Start-Run
    $keysAt = [ordered]@{}
    Send-ShellTileKey -App $fifth -Vk 0x0D -Name 'OK (no lead-in)' -NoLeadIn
    $keysAt['ok'] = [DateTimeOffset]::UtcNow.ToString('o')
    Start-Sleep -Milliseconds 500
    Note 'injected Right'
    Send-Key -Vk 0x27 -Extended $true
    $keysAt['right'] = [DateTimeOffset]::UtcNow.ToString('o')
    Start-Sleep -Milliseconds 500
    Note 'injected Back'
    Send-Key -Vk 0x1B
    $keysAt['back'] = [DateTimeOffset]::UtcNow.ToString('o')
    if (-not (Wait-Log -App $fifth -Msg 'probeExisting' -Seconds 30)) { Problem 'fifth run: no probeExisting within 30s' }
    if (-not (Wait-Log -App $fifth -Msg 'backTimeout' -Seconds 15)) { Problem 'fifth run: no backTimeout within 15s' }
    if (-not (Wait-Log -App $fifth -Msg 'pageSessionReady' -Seconds 30)) { Problem 'fifth run: no pageSessionReady within 30s' }
    Start-Sleep -Seconds 2
    $entries = @(Get-RunEntries -ProcessId $fifth.Id)
    $holds = @(Read-FetchHolds -HoldsFile $holdsFile)
    $scored = Get-SlowAdoptionProblems -Entries $entries -RootPid $slowRoot -TileId $SlowAppId -Holds $holds -HoldsOrigin $slowOrigin
    foreach ($problem in @($scored.Problems)) { Problem "fifth run: $problem" }
    $dropResults = @($entries | Where-Object { $_.msg -in @('pageActionDropped', 'pageBackDropped', 'pagePauseDropped', 'pagePrepareCloseDropped', 'pageOskDropped') } | ForEach-Object { [ordered]@{ msg = $_.msg; level = $_.level; result = $_.data.result; reason = $_.data.reason } })
    Note ("OK branch {0}, backTimeout x{1}, *Dropped with adoptionPending x{2}, held documents x{3}" -f $scored.Branch, $scored.BackTimeouts, $scored.Dropped, $holds.Count)
    $slowWindow = [IntPtr]([int64](Get-RunEntries -ProcessId $fifth.Id -Msg 'appAdopted' | Select-Object -First 1).data.hwnd)
    [void](Save-Evidence -Stage 'after-slow-adoption' -Window $slowWindow -Extra @{ rootPid = $slowRoot; keysAt = $keysAt; okBranch = $scored.Branch; backTimeouts = $scored.BackTimeouts; droppedWithAdoptionPending = $scored.Dropped; dropped = $dropResults; holds = $holds })

    # After the readiness: OK puts the page on top and an arrow reaches it.
    $deliveredBefore = @(Get-RunEntries -ProcessId $fifth.Id -Msg 'pageActionDelivered').Count
    Send-Ok -App $fifth
    if (-not (Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $slowWindow.ToInt64() })) { Problem 'fifth run: the page window is not foreground after OK on the ready session' }
    Start-Sleep -Seconds 1
    Note 'injected Right'
    Send-Key -Vk 0x27 -Extended $true
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $fifth.Id -Msg 'pageActionDelivered').Count -gt $deliveredBefore })) { Problem 'fifth run: no new pageActionDelivered within 5 s of the Right arrow' }
    Start-Sleep -Seconds 1
    Send-Key -Vk 0x24 -Extended $true
    Stop-FetchInterceptor -InterceptorPid $interceptor.pid
    $interceptor = $null
    Assert-Levels -Stage 'slow adoption run' -Entries @(Get-RunEntries -ProcessId $fifth.Id)

    Write-StepResult -Id '8' -Result (Get-StepPartResult -Id '8') -Ledger $stepLedger
    Start-StepPart -Id '9'
    # 9. Ticket 11.6 (AD-10 "Dokument spoza aplikacji", DW-203, DW-204, DW-205): the same check's browser, taken to a page outside the app by the check's own CDP
    # while MediaStation is dead (`Stop-Process -Force`, the browser stays), then adopted by the next run. Each case has its own holds file in the evidence.
    Note '=== 9. documents outside the app: new tab, error pages, Renew after hello, a navigation that gets no reply ==='
    $reconnectTimeout = [int](([System.IO.File]::ReadAllText((Join-Path $dataRoot 'config\settings.json')) | ConvertFrom-Json).cdpReconnectTimeout)
    $case9cUrl = "$slowOrigin/watch/dw-204?case=9c"
    $slowStartUrl = "$slowOrigin/"

    # 9a. The new tab page: the adoption navigates once to startUrl (target startUrl), as in step 7 for the browser's own page.
    Stop-RunKeepingBrowser -App $fifth -RootPid $slowRoot
    $fifth = $null
    [void](Set-ForeignPage -Case '9a' -Url 'edge://newtab/' -Pattern '^(edge|chrome|about):|^https://(?!browserhost-slow\.)')
    $origins9a = @(Wait-ForeignOrigins -AppOrigin $slowOrigin)
    if ($origins9a.Count -eq 0) { throw "9a: the page never left $slowOrigin ($script:lastSeenOrigins)" }
    Note ("9a: foreign origins seen [{0}], last {1}" -f ($origins9a -join ', '), $script:lastSeenOrigins)
    $holds9a = Start-HoldingInterceptor -Name '9a' -DelayMs 1000 -IncludeNewTab
    $sixth = Start-Run
    [void](Complete-ForeignRun -Case '9a' -App $sixth -Origins $origins9a -Target 'startUrl' -HoldsFile $holds9a -HoldUrls @($slowStartUrl))

    # 9b. A network error page of an address outside the app (a port without a listener): target startUrl, the unreachable origin only in the log.
    Stop-RunKeepingBrowser -App $sixth -RootPid $slowRoot
    $sixth = $null
    Stop-HoldingInterceptor
    Set-ErrorPage -Case '9b' -Url "$ErrorOrigin/"
    $holds9b = Start-HoldingInterceptor -Name '9b' -DelayMs 1000
    $seventh = Start-Run
    [void](Complete-ForeignRun -Case '9b' -App $seventh -Origins @('chrome-error:') -Target 'startUrl' -UnreachableOrigin $ErrorOrigin -HoldsFile $holds9b -HoldUrls @($slowStartUrl))

    # 9c. A network error page of an address of the app (the name does not resolve without the interceptor): the one navigation goes to that exact address.
    Stop-RunKeepingBrowser -App $seventh -RootPid $slowRoot
    $seventh = $null
    Stop-HoldingInterceptor
    Set-ErrorPage -Case '9c' -Url $case9cUrl
    $holds9c = Start-HoldingInterceptor -Name '9c' -DelayMs 1000
    Assert-ErrorPage -Case '9c' -Url $case9cUrl
    $eighth = Start-Run
    [void](Complete-ForeignRun -Case '9c' -App $eighth -Origins @('chrome-error:') -Target 'unreachableUrl' -UnreachableOrigin $slowOrigin -Forbidden 'dw-204' -HoldsFile $holds9c -HoldUrls @($case9cUrl))

    # 9d. After the hello, the page is taken to about:blank and a synthetic resume renews the session: the reconnect checks the origin on the whole session.
    $marker9d = @(Get-RunEntries -ProcessId $eighth.Id).Count
    [void](Set-ForeignPage -Case '9d' -Url 'about:blank' -Pattern '^about:blank$')
    $eighth.Refresh()
    $msWindow = [IntPtr]$eighth.MainWindowHandle
    if (-not $native::PostMessage($msWindow, $WM_POWERBROADCAST, [IntPtr]$PBT_APMRESUMEAUTOMATIC, [IntPtr]::Zero)) { throw "9d: PostMessage(WM_POWERBROADCAST) failed (Win32: $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error()))." }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'synthetic-resume-9d'; hwnd = $msWindow.ToInt64(); source = 'PBT_APMRESUMEAUTOMATIC'; synthetic = $true })
    if (-not (Wait-Log -App $eighth -Msg 'cdpReconnected' -Seconds 35 -Where { $_.data.trigger -ceq 'renewSession' })) { Problem '9d: no cdpReconnected {trigger: renewSession} within 35s' }
    if (-not (Wait-Log -App $eighth -Msg 'pageNavigated' -Seconds 30 -Where { $_.data.trigger -ceq 'renewSession' })) { Problem '9d: no pageNavigated {trigger: renewSession} within 30s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { @(Get-RunEntries -ProcessId $eighth.Id -Msg 'pageHello').Count -gt 1 })) { Problem "9d: no new pageHello within ${HelloSeconds}s of the Renew" }
    if (-not (Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $eighth.Id -Msg 'pageSessionReady').Count -gt 1 })) { Problem '9d: no new pageSessionReady within 15s of the hello' }
    Start-Sleep -Seconds 2
    $entries9d = @(Get-RunEntries -ProcessId $eighth.Id | Select-Object -Skip $marker9d)
    $holds9d = @(Read-FetchHolds -HoldsFile $holds9c)
    $found9d = @(Get-RenewForeignProblems -Entries $entries9d -Holds $holds9d -HoldsOrigin $slowOrigin -HoldUrls @($case9cUrl, $slowStartUrl))
    foreach ($problem in $found9d) { Problem "9d: $problem" }
    $facts9d = @($entries9d | Where-Object { $_.msg -cin @('renewSession', 'cdpReconnected', 'cdpDocumentForeign', 'pageNavigated', 'pageHello', 'pageSessionReady') })
    foreach ($e in $facts9d) { Note ("9d {0} {1}" -f $e.msg, ($e.data | ConvertTo-Json -Compress)) }
    $window9d = [IntPtr]([int64](@(Get-RunEntries -ProcessId $eighth.Id -Msg 'appAdopted' | Select-Object -First 1).data.hwnd))
    [void](Save-Evidence -Stage 'after-9d' -Window $window9d -Extra @{ case = '9d'; problems = $found9d; holds = $holds9d; entries = @($facts9d | ForEach-Object { [ordered]@{ msg = $_.msg; data = $_.data } }) })
    Assert-Levels -Stage 'step 9 (9c and 9d run)' -Entries @(Get-RunEntries -ProcessId $eighth.Id)

    # 9e. The document of the navigation is held longer than cdpReconnectTimeout: no reply in the deadline is a navigation failure, not `helloTimeout`.
    Stop-RunKeepingBrowser -App $eighth -RootPid $slowRoot
    $eighth = $null
    Stop-HoldingInterceptor
    [void](Set-ForeignPage -Case '9e' -Url 'about:blank' -Pattern '^about:blank$')
    $delay9e = ($reconnectTimeout + 15) * 1000
    $holds9e = Start-HoldingInterceptor -Name '9e' -DelayMs $delay9e
    $ninth = Start-Run
    [void](Complete-ForeignRun -Case '9e' -App $ninth -Origins @('about:') -Target 'startUrl' -HoldsFile $holds9e -HoldUrls @($slowStartUrl) -Outcome 'timeout' -MinHeldMs ($delay9e - 1000))
    Stop-HoldingInterceptor

    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; rootPid = $rootPid; launchesInAdoptingRun = $launchesInAdoptingRun; pageReloadedInAdoptingRun = $reloadsInAdoptingRun; pageNavigatedInAdoptingRun = $navigationsInAdoptingRun; adoptionReloads = $reloaded3.Count; adoptionNavigationsOnReload = $navigated3.Count; foreignBy = $foreignBy; foreignOrigin = $foreignOrigin; foreignNavigations = $navigated4.Count; foreignReloads = $reloaded4.Count; slowOkBranch = $scored.Branch; slowBackTimeouts = $scored.BackTimeouts; slowDroppedWithAdoptionPending = $scored.Dropped; problems = @($problems) })
    Write-StepResult -Id '9' -Result (Get-StepPartResult -Id '9') -Ledger $stepLedger
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # Step 10 (AD-22) counts the problems of this block only.
    Add-StepBegin -Id '10'
    Invoke-RunCleanup -Actions @(
        {
            foreach ($app in @($first, $second, $third, $fourth, $fifth, $sixth, $seventh, $eighth, $ninth)) {
                if ($null -ne $app -and -not $app.HasExited) {
                    [void]$app.CloseMainWindow()
                    if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
                }
            }
        },
        {
            # The interceptor is stopped by its own pid, nothing else.
            if ($null -ne $interceptor) { Stop-FetchInterceptor -InterceptorPid $interceptor.pid }
        },
        {
            try { Remove-TestProfile } catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
        },
        {
            # Only what runs from under the check's folder (the app copy, the browser of the check on its profile), never anything else.
            if (-not (Stop-ProcessesUnder -Folder $tmp)) { $problems.Add("cleanup: processes under $tmp are still alive") }
        },
        {
            # The log of the check's own data root is the run's log, kept in the evidence.
            try {
                $runLog = @(Get-ChildItem -LiteralPath $checkLogsDir -Filter 'mediastation-*.jsonl' -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { [System.IO.File]::ReadAllLines($_.FullName, $utf8) })
                [void](New-Item -ItemType Directory -Path $evidenceDir -Force)
                [System.IO.File]::WriteAllText((Join-Path $evidenceDir 'mediastation.jsonl'), $(if ($runLog.Count -gt 0) { ($runLog -join "`n") + "`n" } else { '' }), $utf8)
                # Step 9c: the path of the address of an error page never reaches the log (AD-10), in any run of the check.
                if (($runLog -join "`n") -clike '*dw-204*') { $problems.Add('cleanup: the log of the check carries dw-204, the path of the address of step 9c') }
            }
            catch { $problems.Add('cleanup: the run log was not kept: ' + $_.Exception.Message) }
        },
        {
            # The user's own data stayed untouched: its config is byte for byte the same and its log has no start of a process of the check.
            try {
                if ((Get-FolderHash -Folder $userConfigDir) -cne $userConfigHashBefore) { $problems.Add("the user's config folder changed during the run") }
                foreach ($problem in (Get-UserLogStartProblems -LogsDir $userLogsDir -Since $notBefore -Pids @(Get-StartPids -LogsDir $checkLogsDir))) { $problems.Add($problem) }
            }
            catch { $problems.Add('cleanup: the isolation check failed: ' + $_.Exception.Message) }
        },
        {
            # No certificate and no Edge policy was added or changed (AD-13): the stores and policy keys are read as they were before step 1.
            try {
                $trust = Get-TrustProblems -Before $trustBefore -After (Get-TrustSnapshot)
                foreach ($problem in @($trust.Problems)) { $problems.Add($problem) }
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'trust'; problems = @($trust.Problems); notes = @($trust.Notes) })
            }
            catch { $problems.Add('cleanup: the trust check failed: ' + $_.Exception.Message) }
        },
        {
            if (@(Get-ProcessesUnder -Folder $tmp).Count -ne 0) { $problems.Add("a process under $tmp is still alive after the run") }
        },
        {
            try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Note ("could not remove $tmp (" + $_.Exception.Message + ')') }
        }
    )
}

# A run that stopped in a step still gives every step its line: the step at work FAIL, the rest FAIL too (no reason is known). Step 10 (the finally block) has its own line, last.
Write-MissingSteps -InProgress $stepRecord.Open -Except '10'
Write-StepResult -Id '10' -Result (Get-StepPartResult -Id '10') -Ledger $stepLedger
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

Write-Host 'PASS: the live Edge was adopted after a crash without a second launch, a synthetic wake renewed its CDP session, the bridge said hello after a reload, a document loaded while MediaStation was down got one silent reload from the adoption, a page outside the app got one navigation back to startUrl, and the adoption of a browser on about:blank waited for a start page held for 8 s without a warning in the window; the new tab page, network error pages (of a foreign address and of the app''s own, which went back to its exact address), a Renew after the hello on about:blank and a navigation that got no reply were each reported as a navigation, never as helloTimeout.' -ForegroundColor Green
exit 0
