<#
.SYNOPSIS
    Tickets 11.2, 11.4, 11.11 and 11.12 check (AD-2, AD-10, AD-14, AD-17): `--supervise` restarts its child after a crash with a backoff that a readiness signal resets, and the restarted child returns to the home screen and adopts the apps that are still running; the WebView2 of the shell is reloaded or restarted, a missing shell document and a dead app process leave the right entries; `--apply-version` over the running version makes the supervisor hand off to the new version folder (task re-pointed, new supervisor with `--rollback-to`, the running apps adopted); a new version whose child never reports readiness is rolled back to the previous one after three failed starts and is never proposed again, and after a good start only the current and the previous version folder stay (ticket 11.12). Ticket 11.23 (DW-323, DW-351): runs W and L wait for the state of the supervisor that survives a failing shell (`superviseChildReady` of a child that started after the restore) and not for `snapshotPublished`; a `warn updateCheckFailed` that carries GitHub HTTP 403 or 429 is let through and counted; a step that checked nothing is `couldNotRun`, never `pass`; the profiles of the user are compared by a manifest.

.DESCRIPTION
    Windows PowerShell 5.1 or PowerShell 7, no elevation. The live run installs a package of its own into a temporary folder with a test task and a
    data root of its own (`<tmp>\data`, from `install.json`, AD-17), a `config\` of its own and a stand-in app of its own, so it never touches the
    install, the config, the profiles, the log or the apps.json of the user. `<tmp>` is `<LocalApplicationData>\Temp\ms-check-supervise-<ts>-<pid>`, the
    task `MediaStation-Check-<same suffix>`, the version `0.0.0-check.<ts>`. Every step writes a record to steps.jsonl in the evidence folder.
      0. Preflight as check-install: foreground.lock free, the instance mutex `Local\MediaStation.SingleInstance` free, no MediaStation.exe outside
         `<tmp>`; otherwise `VERDICT could not run: <reason>` (exit 2) before anything is built, and nothing is stopped. The hash of the user's
         `config\` and the folders the user's data root lacks are recorded. With -Netflix the reasons that make step 12 not applicable are found here
         (no `profiles\netflix` of the user, no Edge, port 9239 busy); they do not stop the other steps.
      1. `tools/package.ps1` twice (version N `0.0.0-check.<ts>` and N+1 `0.0.1-check.<ts>`, ticket 11.11); `dotnet build tools/sdl-app-standin -c Release -o <tmp>\standin` (the stand-in app: a window of class SDL_app).
      2. `tools/install.ps1 -DataRoot <tmp>\data`; `<tmp>\data\config` with one `native` tile `supervise-check-native` whose exe is the stand-in.
      3. Run K (kill): the task starts the supervisor S and its child C1; C1 shows the home screen; OK on the tile starts the stand-in (`appWindowAttached`
         `adopted: false`, window H, root pid P). Three times the check kills the current child (`Stop-Process -Force`): S logs `supervisorChildExited`
         (`exitCode` -1, `attempt` n, `restartInMs`), the next child starts no sooner than `restartInMs` - 100 ms later, publishes a snapshot (the home
         screen) and logs `appWindowAttached` `adopted: true` with the same H and P and no `appLaunch`. Every 250 ms: at most one MediaStation.exe
         under S, P alive, exactly one stand-in process. Ticket 11.11 (AD-17, readiness): every killed child had reported readiness (`readySignaled` after its
         first `snapshotPublished`, `superviseChildReady` of S), so each failure is `attempt` 1 with `restartInMs` 1000; a child that fails before
         readiness (runs W and L) is the previous attempt + 1 and `restartInMs` is exactly 1000 * 2^(attempt - 1) up to 30000. Measured and only
         reported: whether the window on top after each restart is the stand-in or the child. Then the last child's window is closed: it exits 0, S logs
         `superviseChildExited` 0 and ends with 0, nothing starts for 10 s, the task result is 0.
      4. Run W (the shell cannot start): `<tmp>\data\webview2` is an empty file, so the shell of each child fails (`webView2StartFailed`, exit 5). The
         check removes the file right after the second `supervisorChildExited`. Each failed child ends within 15 s of its start and no dialog window
         (class #32770) of its pid ever exists; `attempt` 1, 2 and `restartInMs` rising; the next child shows the home screen; closing it gives 0.
      5. Run U (instance mutex): the check creates an event named `Local\MediaStation.SingleInstance`; the child logs `mutexUnavailable` and
         `instanceRejected` and exits 3; S logs `superviseChildExited` 3, no `supervisorChildExited`, no second child, the task result is 3.
      6. Run I (install.json invalid): `<tmp>\install\install.json` is `{"schemaVersion":2}`; the task result is 10 and no process of the folder
         runs, the log gets no new line; then `tools/install.ps1` with the same arguments repairs the file.
      7. Run R (ticket 11.4, DW-115: the WebView2 of the shell fails; one child, found by parentage: the browser process B is a
         `msedgewebview2.exe` whose parent is the child, with no `--type=` and created no earlier than the child, and the renderers are the
         `msedgewebview2.exe` with `--type=renderer` whose parent is B; never by name alone). R1: the check kills the renderers of the child C1: C1
         logs `webViewProcessFailed {kind: RenderProcessExited, action: reload}` on `warn`, then `shellReady` again, lives on, and the supervisor logs
         no `supervisorChildExited`. R2 (2 s later, within 60 s of R1): the renderers are killed again: `webViewProcessFailed {action: exit}`,
         `shellFailed {reason: repeatedFailure, exitCode: 11}`, `stop {exitCode: 11}`; the supervisor logs `supervisorChildExited {exitCode: 11,
         attempt: 1}` and the next child C2 publishes a snapshot (the home screen). R3: `taskkill /T /F` on the browser process of C2:
         `webViewProcessFailed {kind: BrowserProcessExited, action: exit}`, `shellFailed {reason: browserProcessExited}`, `stop {exitCode: 11}`,
         `supervisorChildExited {exitCode: 11, attempt: 2}` and a snapshot of C3; closing C3 gives 0.
      8. Run A (ticket 11.4, DW-175: the process of an app dies; AD-14 "Wejscie w Failed"). A1: OK on the tile starts the stand-in (`Foreground`); the
         check kills it (its exe is under `<tmp>\standin`): the child logs `info processExited` and exactly one `warn`, `appStateChanged {from:
         foreground, to: failed, cause: ProcessExited}`, nothing else on warn/error from the attach to 5 s after it, and no restart. A2: the check
         starts a stand-in of its own and kills the child C1; the next child adopts it (`appWindowAttached {adopted: true}`, `Background`); killing
         it gives `info processExited` and exactly one `warn appStateChanged {from: background, to: failed, cause: ProcessExited}`, again with no
         restart of the child. Closing the last child gives 0.
      9. Run L (ticket 11.4, DW-116: the shell document does not load): `<versionDir>\shell\index.html` is renamed to `index.html.check-off` (a copy of
         the check; restored in `finally`), so every child logs `navigationFailed` (error) and then `webView2StartFailed {supervised: true}`, ends with
         5 within 15 s and shows no dialog (class #32770); the file is restored right after the second `supervisorChildExited` and the next child shows
         the home screen; closing it gives 0. Ticket 11.23 (DW-323): a failing child never logs `snapshotPublished` (the product logs it only for a page
         that said `ready`), and the wait ends on `superviseChildReady` of S for a child whose `superviseChildStarted` is later than the restore (the
         same wait ends run W). The detail of the step says how many children were scored.
     10. Run F (ticket 11.5, AD-14 "Okno adopcji", AD-13 "Wlasne CDP kontroli", DW-191, DW-192, DW-216): a `web` tile `supervise-check-web` (service
         `supervise-slow`, Edge, cdpPort 9233, an empty profile under `<tmp>\data\profiles`) whose driver manifest, written into `<versionDir>\page\drivers`,
         has the start page `https://supervise-slow.mediastation.invalid/` (the product's validation is unchanged). Before the task starts, the check starts
         a browser of its own (the argument list of `BrowserLaunch.BuildArguments`: that profile, port 9233, `--kiosk`, `about:blank`) and a process of its own
         with a CDP Fetch interceptor that holds the document request of that origin for 8 s. The first child adopts that browser at once (no key), finds
         `about:blank` and navigates it to the start page, which is held; after its `pageSessionReady` the check kills it and, at once, takes the page to
         `about:blank` with its own CDP; the supervisor starts the second child, and at once after its `snapshotPublished` the check sends OK (no lead-in)
         and, 500 ms later, Back. Each child must log `appAdopted` and `probeExisting {adopted}` with the root pid of the check's browser (the second child
         the same window as the first), one `adoptionProbed {foreign, navigate, origin: about:}`, one `pageNavigated {trigger: adoption}` at least 7 s later,
         no `appLaunch`, `browserStartFailed`, `pageNavigateFailed`, `pageReloaded` or `cdpLost`, then `pageHello` and `pageSessionReady`. The second child
         also: exactly one `backTimeout` on info with `reason: adoptionPending`, only info from `pauseResolved`, `closeResolved` and every `page*Dropped` entry
         (each with `result`), no `adoptionWindowExpired`; the branch of OK (`starting` or `resumed`) is in steps.jsonl. `fetch-holds-run-f.jsonl` in the evidence
         must hold exactly two held and answered documents of that origin (one per adoption), held at least 8 s. `notApplicable` when Edge is missing or port 9233
         is busy. Not live (tests only): the window running out.
     11. Warnings: in runs K, W, U, R, A, L and F `warn`/`error` entries only from the list of the run (`supervisorChildExited`, `mutexAbandoned`,
         `appIconMissing`; W adds `webView2StartFailed`; U adds `mutexUnavailable` and `instanceRejected`; R adds `webViewProcessFailed`, `shellFailed`
         and `shellSendFailed`; L adds W's and `navigationFailed`; A adds the warn `appStateChanged` whose `data.to` is `failed` and no other
         `appStateChanged`, exactly two of them in the run). Ticket 11.23 (DW-351): in every run a `warn updateCheckFailed` with `reason: httpStatus` and
         `status` 403 or 429 (the rate limit of GitHub; the child of the check asks api.github.com and the check does not test the updater) is not a problem;
         any other `updateCheckFailed` is. The step counts the runs it scored, the `warn`/`error` entries it checked and the entries let through by this
         exception (in its detail, in a Note line and, when there are any, in a REMARK); a step that scored no run is `couldNotRun`, and a `couldNotRun`
         step without a problem makes the verdict `could not run` (exit 2), never `PASS`.
     12. Netflix (only with -Netflix, otherwise `notApplicable: not requested`): the Netflix profile of the user is copied (read only, robocopy) to
         `<tmp>\data\profiles\supervise-check-netflix`; a `web` tile `supervise-check-netflix` (Edge, cdpPort 9239, nothing of apps.json of the user)
         is the only one. OK on the tile opens the page of the copy; with `pageHello` the child is killed; the next child adopts the browser: the
         browser host logs `appAdopted` (not `appWindowAttached` `adopted: true`, which is the native host's entry) with the same window and root pid,
         `probeExisting` outcome `adopted`, `adoptionProbed`, `pageSessionReady`, no `appLaunch`, one browser root on the copy. The check does nothing on the page (no playback, no profile choice, no click). No `pageHello` within 60 s, a `limit` screen or a
         login: `notApplicable` with the reason, not a failure. Then the child is closed and the browser of the copy is stopped.
     13. Run H (ticket 11.11, AD-17, the handoff): N+1 is unpacked beside N (no `install.ps1`: it would point the task at N+1). The task starts S and its child C1
         of N, OK on the tile starts the stand-in (window H, root P). The negative: `MediaStation.exe --apply-version <root>\9.9.9-check-missing` exits 16 with
         `applyVersionRejected {reason: noExe}` on error, leaves no request in `<tmp>\data\staging`, and C1, S and the task (still on N) are as they were.
         The positive: `--apply-version <root>\N+1` exits 0 (`applyVersionDelivered`). C1 logs `applyVersionRequested`, `applyUpdate {version: N+1}` and ends with 15;
         S logs `superviseHandoffRequested`, `superviseTaskRepointed` (exe of N+1), `superviseHandoff {fromVersion: N, toVersion: N+1, rollbackTo: N,
         supervisorPid: the new S, breakaway}` and no `supervisorChildExited` and no `superviseChildExited`. The `breakaway` field names one of two paths (AD-17,
         backlog-52), here and in steps 14 and 15: `true`: the old supervisor ends by itself with 0 (`LastTaskResult` 0); `false` (the job of the task refused the breakaway):
         it logged `superviseBreakawayRefused {win32Error: 5}` before the switch entry, logs `superviseHandoffWaiting {supervisorPid}` after it, stays until the new supervisor
         ends and ends with its code (`LastTaskResult` then, after the new one). The task action is then
         `<root>\N+1\MediaStation.exe` with exactly `--supervise` and the version folder as its directory, trigger and settings as after install.ps1. The new S has the
         command line `--supervise --rollback-to N`, the start entry of N+1, and a child of N+1 that shows the home screen, reports readiness and logs
         `appWindowAttached {adopted: true}` of the stand-in (the same H and P, no `appLaunch`); closing it ends the new S with 0. Every 250 ms from the
         `--apply-version` to 30 s after the end of the old S: P alive, one child at most, the new S alive. After a refused breakaway the sampling ends 30 s after
         `superviseHandoff`, and every sample from the first one with the new S has the old S alive too (two `--supervise` processes). Warnings: only `mutexAbandoned`,
         `appIconMissing`, the one `applyVersionRejected` and `superviseBreakawayRefused` (judged by the path). The scoring is the pure Get-HandoffRunProblems.
     14. Run H2 (only with -Netflix and when step 12 ran on the copy of the profile, otherwise `notApplicable` with the reason): the task now starts N+1; OK on the
         Netflix tile opens the page of the copy; with `pageHello`, `--apply-version <root>\N` from the exe of N+1 hands off back to N: the new S has `--supervise
         --rollback-to N+1`, and its child adopts the browser (`appAdopted`, `probeExisting` adopted, `adoptionProbed`, `pageSessionReady`, no `appLaunch`, one browser root).
         Nothing is done on the page. No `pageHello`, a `limit` screen or a login: `notApplicable`, never a failure.
     15. Run X (ticket 11.12, AD-17, the rollback and the cleanup of older versions): the check starts the supervisor S1 of N+1 itself (`MediaStation.exe --supervise`
         from the folder of N+1) with `MEDIASTATION_DEBUG_CRASH=dispatcher:0.05@<N+2>` in the environment of that one start; S1 and everything it starts inherit it (Task Scheduler
         and the supervisor never set it), and the `@<version>` suffix makes only the exe of the folder named N+2 crash, 50 ms after its start and so before readiness. N+2 is
         the package of N+1 unpacked under the name `0.0.2-check.<ts>` (a `.partial-<guid>` folder and `Directory.Move`, as H does); an older folder `0.0.0-check.1` with a marker file lies
         beside N and N+1. S1 shows the home screen, reports readiness and logs `superviseCleanup {removed: [0.0.0-check.1]}` (N+1 is current, N the previous version, N+2 is higher
         and not rejected, so it stays). The check records the hashes of `config\`, `data\` and `profiles\` of its data root and the length and hash of every log file, then
         `--apply-version <root>\N+2` (exit 0): S1 hands off to S2 (`--supervise --rollback-to N+1`). The three children of N+2 crash before readiness
         (`debugCrashScheduled`, exit code -532462766, no `readySignaled`; the backoff of ticket 11.11 between them, 1000 and 2000 ms); the third failed start does not restart: S2 logs
         `superviseRollback {failedStarts: 3, fromVersion: N+2, toVersion: N+1}`, writes N+2 to `<tmp>\data\rejected-versions.json` (`superviseVersionRejected`, before the task
         is repointed), points the task at `<root>\N+1\MediaStation.exe` with exactly `--supervise` and the folder of N+1 as directory (`superviseTaskRepointed`), starts S3 with the
         command line `--supervise` (no `--rollback-to`) and logs `superviseRolledBack {supervisorPid: S3, breakaway}`; it ends by the path of step 13. The child of S3 shows the home screen (`snapshotPublished`),
         reports readiness (`readySignaled`; the window on top is recorded as a measurement, as in run K) and S3 logs `superviseCleanup {removed: [N+2]}`: the install root keeps
         only the folders of N and N+1. When the rollback had a refused breakaway, S2 still runs from N+2: S3 logs `removed: []` and `skipped` of N+2 (`processRunning`), and
         N+2 stays. After the child of S3 is ready, the number of `--supervise` processes is one plus the number of switches with a refused breakaway. `config\`, `data\` and `profiles\` of the check's data root keep their hash, the log files only get lines appended (every earlier file starts
         with the same bytes), the user's data root has no `rejected-versions.json` (when it had none before), and closing the child ends S3 with 0. The scoring is the pure
         Get-RollbackRunProblems with Get-VersionFolderProblems, Get-RejectedFileProblems and Get-LogAppendProblems. Warnings: S1 and S3 `mutexAbandoned` and `appIconMissing`; S2 adds
         `supervisorChildExited`, `superviseRollback`, `debugCrashScheduled`, the error `dispatcherUnhandledException` and `lastChanceUnmute`; all three may have
         `superviseBreakawayRefused` (judged by the path).
     16. `finally`: the event and the mutex are released, the test task is unregistered, the processes of `<tmp>` (exe under it, or a browser with a
         --user-data-dir under it, and their children) are killed and nothing else, `<tmp>` is removed (best effort; it holds the copy of the profile),
         the user's log has no `start` entry of a pid the check's data root saw, the folders the user lacked are still missing, the hash of `config\`
         is the one of step 0, the manifest of `profiles\` of the user (the relative name, the length and the write time of every file, not the bytes: the folder
         holds gigabytes; ticket 11.23) is the one of step 0 and `Programs\MediaStation` was not created. The interceptor of run F is stopped by its own pid, and the certificate stores
         (CurrentUser Root and My, LocalMachine Root) and the Edge policy keys are compared with their state before step 1: a changed policy, or a certificate
         added with a name of the check, fails the run (other added certificates are notes in steps.jsonl: Windows updates its root store by itself).
    A real Moonlight after a restart and the restart of Windows are not applicable here (the user's batch acceptance on UM760). The verdict says so.
    Branches that do not occur live (unit tests only): exit codes 2 and 6 (the child gets no arguments, and a bad config of the main mode shows
    the error screen instead of exiting), the .NET unhandled-exception code 0xE0434352, a child whose start throws, the 30 s ceiling and the reset
    after 60 s (time; since ticket 11.11 readiness resets it), an unreadable install.json; from ticket 11.4: a blocked navigation of the main frame (DW-114; its trigger, a dropped file or
    DevTools, cannot be made without a mouse or a change of the product), `RenderProcessUnresponsive`, an exception from `Reload()`, a load failure
    after a successful load (`loadFailed`), `shellSendFailed`, the process kinds that need no action (GPU, utility, frame) and `ProcessExited`
    while the app is `Starting`. From ticket 11.11 (unit tests only): `--apply-version` from an exe without `install.json` (it would write to the log of the user), no
    running child to take the request (exit 16 after 10 s), `applyVersionRequestInvalid` and a file left from before the start, a handoff request that is missing or
    wrong, an `install.json` with no `taskName`, `taskRepointFailed`, `startFailed` with the task pointed back at the current version, `readySignalFailed`, and
    `ApplyUpdate` for a target the executor rejects (`CommandFailed`).
    From ticket 11.12 (unit tests only): the limit of 120 s without readiness (`superviseChildNotReady`, the child killed alone), a start that throws or an exit code of an intended end
    (0, 2, 3, 6, 10) in the probation counting as a failed start, every reason of `superviseRollbackFailed` and the task pointed back at the current version, a list of rejected versions that
    cannot be read or written (`rejectedVersionsUnreadable`, `superviseRejectWriteFailed`), a cleanup that skips a folder with a live process or finds no path of a MediaStation process
    (`superviseCleanup` `skipped`, `processRunning`, `processPathUnknown`), a junction in the install root, `superviseCleanupFailed`, and a restart of Windows during the probation (DW-328).

    Evidence goes to `%LOCALAPPDATA%\MediaStation\logs\supervise-evidence-<ts>` (`steps.jsonl`, the log of `<tmp>\data\logs` and the samples).

    -SelfTest needs no app, task or log: the scoring runs on `tools/fixtures/check-supervise.fixture.jsonl` and short mutations of it (one problem
    each), the sampling and preflight on artificial lists, install.json and the user's log as in check-install. Every case prints one `CASE PASS <case>` or
    `CASE FAIL <case>` line (`Write-CaseResult`, AD-20). Two more cases run this script as a child of the same edition on a `foreground.lock` that this process
    holds, and check the verdict and the STEP lines.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (reason in the verdict).

    Steps (AD-22): `$Steps` is the list 0 to 16 above, and a live run prints one `STEP <id> <result> [<reason>]` line for each of them at its end (`Write-RunSteps`,
    after the cleanup of step 16, before the blank line, `Evidence:` and `VERDICT`). The result of a step is the one that `Save-StepResult` recorded right after its
    `Complete-Step`: PASS without a problem, FAIL with one. Step 0 is PASS when the preflight passed. A step that does not apply is NOT-APPLICABLE: steps 10, 12 and 14
    when their record says notApplicable (the reason is the code `busy`, `no-profile` or `limit` when the text says one, else the step is FAIL), and steps 12 and 14 without
    -Netflix (the reason `not-selected`). Step 14 after a step 12 that did not run takes the result and reason of step 12. Step 11 with no run scored is FAIL. A step that began and has no result (the run stopped in it, `run aborted`) is FAIL. A step that did not begin
    is FAIL. When the run stops before step 0 ends, every step is COULD-NOT-RUN with the reason `lock` (foreground.lock held) or `busy` (the instance mutex or
    a MediaStation.exe), and steps 12 and 14 are NOT-APPLICABLE `not-selected` without -Netflix. tools/coverage-map.json has one item for each step (`check-supervise#<id>`).

.PARAMETER SelfTest
    Runs the self-test and exits.

.PARAMETER Netflix
    Adds step 12, the adoption of a browser on a copy of the Netflix profile (best effort, no playback).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock (default 30).

.PARAMETER LogsDir
    The log folder of the user's data root: the evidence goes there and the check asserts that it wrote nothing to it.

.PARAMETER EvidenceDir
    Evidence folder (default: <LogsDir>\supervise-evidence-<ts>).

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -Netflix
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-supervise.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [switch]$Netflix,
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [string]$EvidenceDir = '',
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$Steps = @('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '10', '11', '12', '13', '14', '15', '16')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that ended (PASS, FAIL, NOT-APPLICABLE or COULD-NOT-RUN), the reason
# code of a step that has one, the steps that began, and the steps that do not apply to this run (12 and 14 without -Netflix).
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepsNotApplicable = @(if ($Netflix) { @() } else { @('12', '14') })

$MutexName = 'Local\MediaStation.SingleInstance'
$DataFolders = @('config', 'data', 'profiles', 'logs')
$NativeAppId = 'supervise-check-native'
$NetflixAppId = 'supervise-check-netflix'
$NetflixPort = 9239
$SlowAppId = 'supervise-check-web'
$SlowService = 'supervise-slow'
$SlowPort = 9233
$MaxDelayMs = 30000
# Ticket 11.12 (run X): the exit code of a .NET process that ended with an unhandled exception (0xE0434352), the one the test switch of 11.3 produces, and the warnings of the run.
$CrashExitCode = -532462766
$AllowedX = @('mutexAbandoned', 'appIconMissing', 'superviseBreakawayRefused')
$AllowedX2 = $AllowedX + @('supervisorChildExited', 'superviseRollback', 'debugCrashScheduled', 'dispatcherUnhandledException', 'lastChanceUnmute')
# The warnings of the supervisors of runs H and H2. A job that refuses the breakaway adds `superviseBreakawayRefused` (AD-17); Get-SwitchPathProblems judges it.
$AllowedH = @('mutexAbandoned', 'appIconMissing', 'applyVersionRejected', 'superviseBreakawayRefused')
$utf8 = New-Object System.Text.UTF8Encoding $false

if (-not ('SuperviseCheck.Native' -as [type])) {
    Add-Type -Namespace SuperviseCheck -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string windowClass, string title);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowExW(uint exStyle, string windowClass, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
[DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr hWnd);
'@
}

function Stop-CouldNotRun {
    # Every "could not run" before step 0 ends here: the STEP lines (the result of -StepReason, Get-StepReasonResult, else FAIL; 12 and 14 NOT-APPLICABLE not-selected without -Netflix),
    # then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -NotApplicable $stepsNotApplicable -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow
    exit 2
}

# --- Scoring: pure functions, shared by the live run and -SelfTest ---

function Split-SupervisorRuns {
    # The entries of the log (parsed, in order) as one object per supervisor run: S's own entries (its `start`, everything of src `supervise`, its `stop`)
    # and one segment per child (from its `start`).
    # Ticket 11.11: a `start` whose first argument is `--apply-version` is the author's CLI, not a child, and its entries go to `ApplyVersionEntries` of the run that was
    # current, so a CLI run in the middle of a child does not cut the child's segment.
    # Ticket backlog-52: two processes of the log write at once (AD-17: the old supervisor writes `superviseHandoff` after the new one's `start`, and waits beside it when
    # the breakaway is refused). The envelope of an entry has the `pid` of its writer, so an entry goes to the newest owner of that pid (a supervisor, a child or a CLI, each
    # from its `start`); an entry of a pid with no `start` goes to no run. The first `stop` of a supervisor or a child is its `Stop`.
    # An entry without `pid` (a log of an older build) keeps the order rule: it belongs to the run and the child that started last, and the first `stop` after a child's
    # `start` is the child's, a later one the supervisor's.
    param([object[]]$Entries)
    $runs = New-Object System.Collections.Generic.List[object]
    $owners = @{}
    $run = $null
    $child = $null
    foreach ($entry in @($Entries)) {
        if ($entry.msg -ceq 'start' -and (@($entry.data.args | ForEach-Object { [string]$_ }) -contains '--supervise')) {
            $run = [pscustomobject]@{ Pid = [int]$entry.data.pid; Start = $entry; SEntries = (New-Object System.Collections.Generic.List[object]); Children = (New-Object System.Collections.Generic.List[object]); Stop = $null; ApplyVersionEntries = (New-Object System.Collections.Generic.List[object]) }
            $run.SEntries.Add($entry)
            $runs.Add($run)
            $child = $null
            $owners[[int]$entry.data.pid] = [pscustomobject]@{ Run = $run; Child = $null; Cli = $false }
            continue
        }
        if ($null -eq $run) { continue }
        if ($entry.msg -ceq 'start' -and (@($entry.data.args | ForEach-Object { [string]$_ }) | Select-Object -First 1) -ceq '--apply-version') {
            $owners[[int]$entry.data.pid] = [pscustomobject]@{ Run = $run; Child = $null; Cli = $true }
            $run.ApplyVersionEntries.Add($entry)
            continue
        }
        if ($entry.msg -ceq 'start') {
            $child = [pscustomobject]@{ Pid = [int]$entry.data.pid; Entries = (New-Object System.Collections.Generic.List[object]); Stop = $null }
            $child.Entries.Add($entry)
            $run.Children.Add($child)
            $owners[[int]$entry.data.pid] = [pscustomobject]@{ Run = $run; Child = $child; Cli = $false }
            continue
        }
        if ($null -ne $entry.PSObject.Properties['pid']) {
            $owner = $owners[[int]$entry.pid]
            if ($null -eq $owner) { continue }
            if ($owner.Cli) { $owner.Run.ApplyVersionEntries.Add($entry) }
            elseif ($null -ne $owner.Child) {
                $owner.Child.Entries.Add($entry)
                if ($entry.msg -ceq 'stop' -and $null -eq $owner.Child.Stop) { $owner.Child.Stop = $entry }
            }
            else {
                $owner.Run.SEntries.Add($entry)
                if ($entry.msg -ceq 'stop' -and $null -eq $owner.Run.Stop) { $owner.Run.Stop = $entry }
            }
            continue
        }
        if ([string]$entry.src -ceq 'applyVersion') { $run.ApplyVersionEntries.Add($entry); continue }
        if ([string]$entry.src -ceq 'supervise') { $run.SEntries.Add($entry); continue }
        if ($entry.msg -ceq 'stop') {
            if ($null -ne $child -and $null -eq $child.Stop) { $child.Stop = $entry; $child.Entries.Add($entry) }
            else { $run.Stop = $entry; $run.SEntries.Add($entry) }
            continue
        }
        if ($null -ne $child) { $child.Entries.Add($entry) } else { $run.SEntries.Add($entry) }
    }
    # Plain arrays for the callers: @() over a List held in a custom object fails in PowerShell 7.
    foreach ($finished in $runs) {
        foreach ($c in $finished.Children) { $c.Entries = $c.Entries.ToArray() }
        $finished.SEntries = $finished.SEntries.ToArray()
        $finished.Children = $finished.Children.ToArray()
        $finished.ApplyVersionEntries = $finished.ApplyVersionEntries.ToArray()
    }
    return $runs.ToArray()
}

function Find-RunOfPid {
    # The run of one supervisor pid, out of the runs of a log. Windows hands a pid out again within seconds, and the log of the check keeps every run, so the
    # same pid can be the supervisor of two runs: the newest one is the one the caller has just started (ticket 11.23, N1 of E2E attempt 1).
    param([object[]]$Runs, [int]$SupervisorPid)
    return @(@($Runs) | Where-Object { $_.Pid -eq $SupervisorPid }) | Select-Object -Last 1
}

function Find-ChildOfPid {
    # The segment of one child pid, out of the runs of a log: the newest child of that pid, for the reason of Find-RunOfPid. The first match was the one of an
    # older run in N1 of E2E attempt 1 (pid 19716 and 1944 were children twice), so steps 12 and 13 read the entries of the wrong child.
    param([object[]]$Runs, [int]$ChildPid)
    return @(foreach ($run in @($Runs)) { foreach ($child in @($run.Children)) { if ($child.Pid -eq $ChildPid) { $child } } }) | Select-Object -Last 1
}

function Get-RunStartProblems {
    # The supervisor's own `start` and the way its child began: args, version, not older than the check.
    # -ExpectedArgs is `--supervise` for the supervisor the task starts and `--supervise --rollback-to <version>` for the one a handoff starts (ticket 11.11).
    param([object]$Run, [string]$Version, [DateTimeOffset]$NotBefore, [string[]]$ExpectedArgs = @('--supervise'))
    $problems = New-Object System.Collections.Generic.List[string]
    $data = $Run.Start.data
    $argList = @($data.args | ForEach-Object { [string]$_ })
    if (($argList -join ' ') -cne (@($ExpectedArgs) -join ' ') -or $argList.Count -ne @($ExpectedArgs).Count) { $problems.Add("supervisor: start args [$($argList -join ' ')], expected [$(@($ExpectedArgs) -join ' ')]") }
    if ([string]$data.version -cne $Version) { $problems.Add("supervisor: start version '$($data.version)', expected '$Version'") }
    if ((ConvertTo-UtcOffset $Run.Start.ts) -lt $NotBefore) { $problems.Add('supervisor: the start entry is older than this check') }
    foreach ($child in @($Run.Children)) {
        $childData = $child.Entries[0].data
        $childArgs = @($childData.args | ForEach-Object { [string]$_ })
        if ($childArgs.Count -ne 0) { $problems.Add("child $($child.Pid): start args [$($childArgs -join ' ')], expected none") }
        if ([string]$childData.version -cne $Version) { $problems.Add("child $($child.Pid): start version '$($childData.version)', expected '$Version'") }
    }
    return $problems.ToArray()
}

function Get-FailureSequenceProblems {
    # The `supervisorChildExited` entries of S against its children: one per child but the last, the exit code, the pid of the child it belongs to, and the next
    # child started no sooner than `restartInMs` - 100 ms. Ticket 11.11 (AD-17): readiness replaced "the child lived 60 s". A child that reported readiness
    # (S logged `superviseChildReady` with its pid) fails as attempt 1; one that did not is the previous attempt + 1 (the first is 1). `restartInMs` is then exactly
    # 1000 ms * 2^(attempt - 1) within the ceiling. The expected attempt does not depend on the attempt S logged, so one wrong entry is one problem.
    param([object]$Run, [int]$ExitCode, [int]$MaxDelayMs)
    $problems = New-Object System.Collections.Generic.List[string]
    $children = @($Run.Children)
    $failures = @($Run.SEntries | Where-Object { $_.msg -ceq 'supervisorChildExited' })
    $started = @($Run.SEntries | Where-Object { $_.msg -ceq 'superviseChildStarted' })
    if ($started.Count -ne $children.Count) { $problems.Add("supervisor: $($started.Count) superviseChildStarted entries for $($children.Count) children") }
    else {
        for ($i = 0; $i -lt $children.Count; $i++) {
            if ([int]$started[$i].data.pid -ne $children[$i].Pid) { $problems.Add("supervisor: superviseChildStarted #$($i + 1) says pid $($started[$i].data.pid), the child's start says pid $($children[$i].Pid)") }
        }
    }
    if ($failures.Count -ne [Math]::Max(0, $children.Count - 1)) { $problems.Add("supervisor: $($failures.Count) supervisorChildExited entries for $($children.Count) children, expected $([Math]::Max(0, $children.Count - 1))") }
    $readyPids = @($Run.SEntries | Where-Object { $_.msg -ceq 'superviseChildReady' } | ForEach-Object { [int]$_.data.pid })
    $previousAttempt = 0
    for ($i = 0; $i -lt $failures.Count; $i++) {
        $failure = $failures[$i]
        $n = $i + 1
        if ([string]$failure.level -cne 'warn') { $problems.Add("supervisor: supervisorChildExited #$n is level '$($failure.level)', expected warn") }
        if ([int]$failure.data.exitCode -ne $ExitCode) { $problems.Add("supervisor: supervisorChildExited #$n exitCode $($failure.data.exitCode), expected $ExitCode") }
        $wasReady = $readyPids -contains [int]$failure.data.pid
        $expectedAttempt = if ($wasReady) { 1 } else { $previousAttempt + 1 }
        if ([int]$failure.data.attempt -ne $expectedAttempt) { $problems.Add("supervisor: supervisorChildExited #$n attempt $($failure.data.attempt), expected $expectedAttempt ($(if ($wasReady) { 'the child had reported readiness' } else { 'the child had not reported readiness' }))") }
        $delay = [int]$failure.data.restartInMs
        $expectedDelay = [int][Math]::Min(1000 * [Math]::Pow(2, [Math]::Min($expectedAttempt - 1, 5)), $MaxDelayMs)
        if ($delay -ne $expectedDelay) { $problems.Add("supervisor: supervisorChildExited #$n restartInMs $delay, expected $expectedDelay for attempt $expectedAttempt") }
        if ($delay -gt $MaxDelayMs) { $problems.Add("supervisor: supervisorChildExited #$n restartInMs $delay is above the ceiling $MaxDelayMs") }
        $previousAttempt = $expectedAttempt
        if ($i -lt $children.Count -and [int]$failure.data.pid -ne $children[$i].Pid) { $problems.Add("supervisor: supervisorChildExited #$n says pid $($failure.data.pid), the child is $($children[$i].Pid)") }
        if ($started.Count -gt $i + 1) {
            $gap = ((ConvertTo-UtcOffset $started[$i + 1].ts) - (ConvertTo-UtcOffset $failure.ts)).TotalMilliseconds
            if ($gap -lt $delay - 100) { $problems.Add("supervisor: child #$($n + 1) started $([int]$gap) ms after the failure, restartInMs was $delay") }
        }
    }
    return $problems.ToArray()
}

function Get-ReadinessProblems {
    # Ticket 11.11 (AD-17): a child reports readiness after the first snapshot of the home screen that reached its page and not before. It logs one `readySignaled`
    # {supervisorPid: S} after its first `snapshotPublished` and S logs one `superviseChildReady` {pid} for it; a child with no snapshot (it failed first) has neither.
    param([object]$Run)
    $problems = New-Object System.Collections.Generic.List[string]
    $readyEntries = @($Run.SEntries | Where-Object { $_.msg -ceq 'superviseChildReady' })
    foreach ($child in @($Run.Children)) {
        $label = "child $($child.Pid)"
        $entries = @($child.Entries)
        $snapshotAt = -1
        for ($k = 0; $k -lt $entries.Count; $k++) { if ($entries[$k].msg -ceq 'snapshotPublished') { $snapshotAt = $k; break } }
        $signals = @($entries | Where-Object { $_.msg -ceq 'readySignaled' })
        $mine = @($readyEntries | Where-Object { [int]$_.data.pid -eq [int]$child.Pid })
        if ($snapshotAt -lt 0) {
            if ($signals.Count -ne 0) { $problems.Add("${label}: readySignaled without a snapshotPublished (readiness before the home screen)") }
        }
        elseif ($signals.Count -ne 1) { $problems.Add("${label}: $($signals.Count) readySignaled entries, expected 1") }
        else {
            if ([int]$signals[0].data.supervisorPid -ne [int]$Run.Pid) { $problems.Add("${label}: readySignaled supervisorPid $($signals[0].data.supervisorPid), expected $($Run.Pid)") }
            $signalAt = [array]::IndexOf($entries, $signals[0])
            if ($signalAt -lt $snapshotAt) { $problems.Add("${label}: readySignaled before the first snapshotPublished") }
        }
        if ($signals.Count -eq 1 -and $mine.Count -ne 1) { $problems.Add("${label}: the supervisor logged $($mine.Count) superviseChildReady entries for it, expected 1") }
        if ($signals.Count -eq 0 -and $mine.Count -ne 0) { $problems.Add("${label}: the supervisor logged superviseChildReady but the child never signaled") }
    }
    return $problems.ToArray()
}

function Get-ClosingProblems {
    # The last child ends with $ExitCode, S passes it on, and S's own stop has it too; no failure entry after the intended end.
    param([object]$Run, [int]$ExitCode)
    $problems = New-Object System.Collections.Generic.List[string]
    $children = @($Run.Children)
    if ($children.Count -eq 0) { return @('no child at all') }
    $last = $children[-1]
    if ($null -eq $last.Stop) { $problems.Add("child $($last.Pid): no stop entry") }
    elseif ([int]$last.Stop.data.exitCode -ne $ExitCode) { $problems.Add("child $($last.Pid): stop exitCode $($last.Stop.data.exitCode), expected $ExitCode") }
    $exited = @($Run.SEntries | Where-Object { $_.msg -ceq 'superviseChildExited' })
    if ($exited.Count -ne 1) { $problems.Add("supervisor: $($exited.Count) superviseChildExited entries, expected 1") }
    else {
        if ([int]$exited[0].data.exitCode -ne $ExitCode) { $problems.Add("supervisor: superviseChildExited exitCode $($exited[0].data.exitCode), expected $ExitCode") }
        if ([int]$exited[0].data.pid -ne $last.Pid) { $problems.Add("supervisor: superviseChildExited pid $($exited[0].data.pid), expected $($last.Pid)") }
        $seen = $false
        $later = 0
        foreach ($entry in @($Run.SEntries)) {
            if ([object]::ReferenceEquals($entry, $exited[0])) { $seen = $true; continue }
            if ($seen -and ($entry.msg -ceq 'supervisorChildExited' -or $entry.msg -ceq 'superviseChildStarted')) { $later++ }
        }
        if ($later -ne 0) { $problems.Add('supervisor: it logged a failure or a start after the intended end') }
    }
    if ($null -eq $Run.Stop) { $problems.Add('supervisor: no stop entry of its own') }
    elseif ([int]$Run.Stop.data.exitCode -ne $ExitCode) { $problems.Add("supervisor: stop exitCode $($Run.Stop.data.exitCode), expected $ExitCode") }
    return $problems.ToArray()
}

function Get-RestartRunProblems {
    # Run K: three kills, the home screen again after each, the stand-in adopted by the same window and process.
    param([object]$Run, [string]$Version, [DateTimeOffset]$NotBefore, [string]$AppId, [int]$MaxDelayMs)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($problem in (Get-RunStartProblems -Run $Run -Version $Version -NotBefore $NotBefore)) { $problems.Add($problem) }
    foreach ($problem in (Get-FailureSequenceProblems -Run $Run -ExitCode -1 -MaxDelayMs $MaxDelayMs)) { $problems.Add($problem) }
    foreach ($problem in (Get-ReadinessProblems -Run $Run)) { $problems.Add($problem) }
    $children = @($Run.Children)
    $hwnd = $null
    $rootPid = $null
    for ($i = 0; $i -lt $children.Count; $i++) {
        $child = $children[$i]
        $label = "child $($i + 1) (pid $($child.Pid))"
        if (@($child.Entries | Where-Object { $_.msg -ceq 'snapshotPublished' }).Count -lt 1) { $problems.Add("${label}: no snapshotPublished (the home screen got no snapshot)") }
        $attached = @($child.Entries | Where-Object { $_.msg -ceq 'appWindowAttached' -and [string]$_.data.appId -ceq $AppId })
        $launches = @($child.Entries | Where-Object { $_.msg -ceq 'appLaunch' })
        if ($i -eq 0) {
            if ($attached.Count -ne 1) { $problems.Add("${label}: $($attached.Count) appWindowAttached entries of $AppId, expected 1") }
            else {
                if ($attached[0].data.adopted -ne $false) { $problems.Add("${label}: appWindowAttached adopted '$($attached[0].data.adopted)', expected false") }
                $hwnd = [int64]$attached[0].data.hwnd
                $rootPid = [int]$attached[0].data.rootPid
            }
            if ($launches.Count -ne 1) { $problems.Add("${label}: $($launches.Count) appLaunch entries, expected 1") }
        }
        else {
            if ($attached.Count -lt 1) { $problems.Add("${label}: no appWindowAttached of $AppId (the running app was not adopted)") }
            else {
                if ($attached[0].data.adopted -ne $true) { $problems.Add("${label}: appWindowAttached adopted '$($attached[0].data.adopted)', expected true") }
                if ($null -ne $hwnd -and [int64]$attached[0].data.hwnd -ne $hwnd) { $problems.Add("${label}: adopted window $($attached[0].data.hwnd), expected $hwnd") }
                if ($null -ne $rootPid -and [int]$attached[0].data.rootPid -ne $rootPid) { $problems.Add("${label}: adopted rootPid $($attached[0].data.rootPid), expected $rootPid") }
            }
            if ($launches.Count -ne 0) { $problems.Add("${label}: $($launches.Count) appLaunch entries, expected none (the app runs already)") }
        }
    }
    foreach ($problem in (Get-ClosingProblems -Run $Run -ExitCode 0)) { $problems.Add($problem) }
    return $problems.ToArray()
}

function Get-BrowserAdoptionProblems {
    # Step 12: the child after a restart adopts the browser of the tile. The browser host (BrowserHost.Probe.cs) logs the adoption as `appAdopted`
    # {appId, rootPid, hwnd, class} and ends the probe with `probeExisting` {outcome: adopted}; `appWindowAttached` with `adopted: true` is the
    # native host's entry (run K) and is not evidence of a browser adoption. $First is the `appWindowAttached` entry of the first child (the launch),
    # $Entries are all entries of the new child. `pageSessionReady` is waited for by the live step, not scored here.
    param([object]$First, [object[]]$Entries, [string]$AppId)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $First -or $null -eq $First.data.hwnd -or $null -eq $First.data.rootPid) { return @('the first child has no appWindowAttached with hwnd and rootPid to compare the adoption with') }
    $adopted = @($Entries | Where-Object { $_.msg -ceq 'appAdopted' -and [string]$_.data.appId -ceq $AppId })
    if ($adopted.Count -lt 1) { $problems.Add("no appAdopted of $AppId in the new child (the running browser was not adopted)") }
    elseif ($null -eq $adopted[0].data.hwnd -or $null -eq $adopted[0].data.rootPid) { $problems.Add('appAdopted has no hwnd or rootPid') }
    else {
        if ([int64]$adopted[0].data.hwnd -ne [int64]$First.data.hwnd) { $problems.Add("adopted window $($adopted[0].data.hwnd), expected $($First.data.hwnd)") }
        if ([int]$adopted[0].data.rootPid -ne [int]$First.data.rootPid) { $problems.Add("adopted rootPid $($adopted[0].data.rootPid), expected $($First.data.rootPid)") }
    }
    $probes = @($Entries | Where-Object { $_.msg -ceq 'probeExisting' -and [string]$_.data.appId -ceq $AppId })
    if ($probes.Count -lt 1) { $problems.Add("no probeExisting of $AppId in the new child") }
    elseif ([string]$probes[0].data.outcome -cne 'adopted') { $problems.Add("probeExisting outcome '$($probes[0].data.outcome)', expected adopted") }
    if (@($Entries | Where-Object { $_.msg -ceq 'adoptionProbed' -and [string]$_.data.appId -ceq $AppId }).Count -lt 1) { $problems.Add("no adoptionProbed of $AppId in the new child") }
    if (@($Entries | Where-Object { $_.msg -ceq 'appLaunch' }).Count -ne 0) { $problems.Add('the new child launched the browser again (appLaunch)') }
    return $problems.ToArray()
}

function Get-AdoptedChildProblems {
    # One child of run F (ticket 11.5, AD-13 "Wlasne CDP kontroli"): the browser of the check stands on `about:blank` with an interceptor in front of the start page,
    # so the child adopts it (`appAdopted` and `probeExisting {adopted}` with the browser's root), finds a foreign document and navigates it once to the start
    # page, which the interceptor holds for 8 s: `pageNavigated` (logged after the reply of Page.navigate) comes at least -MinNavigateMs after `adoptionProbed`.
    # Then the page says `pageHello` and `pageSessionReady`, never before the decision. The child never launches a browser, never fails to start or navigate,
    # never reloads and never loses CDP. Pure: the entries of the child are the only input.
    param([object[]]$Entries, [string]$AppId, [int]$EdgeRootPid, [string]$Label, [int]$MinNavigateMs = 7000)
    $problems = New-Object System.Collections.Generic.List[string]
    $adopted = @($Entries | Where-Object { $_.msg -ceq 'appAdopted' -and [string]$_.data.appId -ceq $AppId })
    if ($adopted.Count -ne 1) { $problems.Add("${Label}: $($adopted.Count) appAdopted entries of $AppId, expected 1") }
    elseif ([int]$adopted[0].data.rootPid -ne $EdgeRootPid) { $problems.Add("${Label}: adopted rootPid $($adopted[0].data.rootPid), expected the browser of the check ($EdgeRootPid)") }
    $probes = @($Entries | Where-Object { $_.msg -ceq 'probeExisting' -and [string]$_.data.appId -ceq $AppId })
    if ($probes.Count -ne 1 -or [string]$probes[0].data.outcome -cne 'adopted' -or [int]$probes[0].data.rootPid -ne $EdgeRootPid) { $problems.Add("${Label}: probeExisting is not {adopted, rootPid: $EdgeRootPid}") }
    $probed = @($Entries | Where-Object { $_.msg -ceq 'adoptionProbed' -and [string]$_.data.appId -ceq $AppId })
    if ($probed.Count -ne 1 -or [string]$probed[0].data.result -cne 'foreign' -or [string]$probed[0].data.action -cne 'navigate' -or [string]$probed[0].data.origin -cne 'about:') { $problems.Add("${Label}: expected one adoptionProbed {foreign, navigate, origin: about:}, got: " + (@($probed | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join '; ')) }
    $navigated = @($Entries | Where-Object { $_.msg -ceq 'pageNavigated' -and [string]$_.data.trigger -ceq 'adoption' })
    if ($navigated.Count -ne 1) { $problems.Add("${Label}: expected one pageNavigated {trigger: adoption}, got $($navigated.Count)") }
    elseif ($probed.Count -eq 1 -and ($null -eq $probed[0].ts -or $null -eq $navigated[0].ts)) { $problems.Add("${Label}: adoptionProbed or pageNavigated has no ts: the wait for the held document cannot be measured") }
    elseif ($probed.Count -eq 1) {
        $waitedMs = [int]((ConvertTo-UtcOffset $navigated[0].ts) - (ConvertTo-UtcOffset $probed[0].ts)).TotalMilliseconds
        if ($waitedMs -lt $MinNavigateMs) { $problems.Add("${Label}: pageNavigated came $waitedMs ms after adoptionProbed, expected at least $MinNavigateMs ms (the document was not held)") }
    }
    foreach ($name in @('appLaunch', 'browserStartFailed', 'pageNavigateFailed', 'pageReloaded', 'cdpLost')) {
        $count = @($Entries | Where-Object { $_.msg -ceq $name }).Count
        if ($count -ne 0) { $problems.Add("${Label}: $name x$count") }
    }
    $names = @($Entries | ForEach-Object { [string]$_.msg })
    $probedAt = $names.IndexOf('adoptionProbed')
    $helloAt = -1
    $readyAt = -1
    for ($i = $probedAt + 1; $probedAt -ge 0 -and $i -lt $Entries.Count; $i++) {
        if ($helloAt -lt 0 -and $Entries[$i].msg -ceq 'pageHello') { $helloAt = $i }
        elseif ($helloAt -ge 0 -and $readyAt -lt 0 -and $Entries[$i].msg -ceq 'pageSessionReady') { $readyAt = $i }
    }
    if ($helloAt -lt 0) { $problems.Add("${Label}: no pageHello after adoptionProbed") }
    if ($readyAt -lt 0) { $problems.Add("${Label}: no pageSessionReady after that pageHello") }
    if ($probedAt -ge 0 -and @($Entries[0..$probedAt] | Where-Object { $_.msg -ceq 'pageSessionReady' }).Count -ne 0) { $problems.Add("${Label}: pageSessionReady before the adoption's navigation") }
    return $problems.ToArray()
}

function Get-AdoptionWindowRunProblems {
    # Run F (ticket 11.5, AD-14 "Okno adopcji", AD-13 "Wlasne CDP kontroli", DW-191, DW-192, DW-216): the first child adopts the browser of the check (root
    # -EdgeRootPid) and reaches `pageSessionReady`; the check kills it and takes the page to about:blank; the second child adopts the same window and process,
    # and OK and Back after its shell was up land in the wait for the slow page's `hello`. Each child is scored by Get-AdoptedChildProblems; the second leaves
    # only info entries with `reason: adoptionPending` and exactly one `backTimeout`; the first, with no key sent, has none. Pure: the run is the only input.
    param([object]$Run, [string]$AppId, [int]$EdgeRootPid)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $Run -or $Run.Children.Count -ne 2) { return @("run F has $(if ($null -eq $Run) { 0 } else { $Run.Children.Count }) children, expected 2") }
    foreach ($problem in (Get-ReadinessProblems -Run $Run)) { $problems.Add($problem) }
    $firstEntries = @($Run.Children[0].Entries)
    $entries = @($Run.Children[1].Entries)
    foreach ($problem in (Get-AdoptedChildProblems -Entries $firstEntries -AppId $AppId -EdgeRootPid $EdgeRootPid -Label 'first child')) { $problems.Add($problem) }
    foreach ($problem in (Get-AdoptedChildProblems -Entries $entries -AppId $AppId -EdgeRootPid $EdgeRootPid -Label 'second child')) { $problems.Add($problem) }
    $firstAdopted = @($firstEntries | Where-Object { $_.msg -ceq 'appAdopted' -and [string]$_.data.appId -ceq $AppId })
    $secondAdopted = @($entries | Where-Object { $_.msg -ceq 'appAdopted' -and [string]$_.data.appId -ceq $AppId })
    if ($firstAdopted.Count -eq 1 -and $secondAdopted.Count -eq 1 -and [int64]$firstAdopted[0].data.hwnd -ne [int64]$secondAdopted[0].data.hwnd) { $problems.Add("second child: adopted window $($secondAdopted[0].data.hwnd), expected $($firstAdopted[0].data.hwnd) (the first child's)") }
    $exited = @($Run.SEntries | Where-Object { $_.msg -ceq 'supervisorChildExited' })
    if ($exited.Count -ne 1 -or [int]$exited[0].data.attempt -ne 1) { $problems.Add("expected one supervisorChildExited with attempt 1, got $($exited.Count)") }
    $firstWindow = Get-AdoptionWindowProblems -Entries $firstEntries -AppId $AppId
    foreach ($problem in @($firstWindow.Problems)) { $problems.Add("first child: $problem") }
    if ($firstWindow.BackTimeouts -ne 0) { $problems.Add("first child: $($firstWindow.BackTimeouts) backTimeout entries, expected none (no key was sent)") }
    $window = Get-AdoptionWindowProblems -Entries $entries -AppId $AppId
    foreach ($problem in @($window.Problems)) { $problems.Add($problem) }
    if ($window.Branch -ceq 'none') { $problems.Add('the tile never took OK in the second child (no appStateChanged to foreground)') }
    if ($window.BackTimeouts -ne 1) { $problems.Add("expected exactly one backTimeout, got $($window.BackTimeouts)") }
    foreach ($problem in @(Get-DropEntryProblems -Entries $entries)) { $problems.Add($problem) }
    return $problems.ToArray()
}

function Get-SlowRunNotApplicableReasons {
    # Why run F cannot run here (empty when it can): no Edge, or its port is busy.
    $reasons = New-Object System.Collections.Generic.List[string]
    if ((Get-CheckEdgeExe).Length -eq 0) { $reasons.Add('Edge is not installed') }
    if (@([System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object { $_.Port -eq $SlowPort }).Count -gt 0) { $reasons.Add("port $SlowPort is busy") }
    return $reasons.ToArray()
}

function Get-CheckPageUrl {
    # The URL of the only page of the browser on -Port, as /json/list shows it.
    param([int]$Port)
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { $json = $client.DownloadString("http://127.0.0.1:$Port/json/list") } finally { $client.Dispose() }
    $pages = @(($json | ConvertFrom-Json) | Where-Object { $_.type -eq 'page' -and -not ([string]$_.url).StartsWith('devtools://') })
    if ($pages.Count -ne 1) { throw "expected one page target on port $Port, found $($pages.Count)" }
    return [string]$pages[0].url
}

function Invoke-CheckPageEvaluate {
    # The tool's own short-lived CDP connection to the only page of the browser on -Port and one Runtime.evaluate (as check-browserhost-adopt.ps1 does).
    param([int]$Port, [string]$Expression)
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { $json = $client.DownloadString("http://127.0.0.1:$Port/json/list") } finally { $client.Dispose() }
    $pages = @(($json | ConvertFrom-Json) | Where-Object { $_.type -eq 'page' -and -not ([string]$_.url).StartsWith('devtools://') })
    if ($pages.Count -ne 1) { throw "expected one page target on port $Port, found $($pages.Count)" }
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    try {
        [void]$socket.ConnectAsync([Uri]([string]$pages[0].webSocketDebuggerUrl), $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = 'Runtime.evaluate'; params = @{ expression = $Expression; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
        return [System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count)
    }
    finally { $socket.Abort(); $socket.Dispose(); $cts.Dispose() }
}

function Get-ShellFailureRunProblems {
    # Run W: the shell fails to start under the supervisor, with no dialog (the live part checks that), and the supervisor restarts the child until it works.
    # Run L (ticket 11.4, -DocumentMissing): the same, but the failure is the shell document that does not load, so each failing child logs `navigationFailed`
    # (error) before its `webView2StartFailed`.
    param([object]$Run, [string]$Version, [DateTimeOffset]$NotBefore, [int]$MaxDelayMs, [switch]$DocumentMissing)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($problem in (Get-RunStartProblems -Run $Run -Version $Version -NotBefore $NotBefore)) { $problems.Add($problem) }
    foreach ($problem in (Get-FailureSequenceProblems -Run $Run -ExitCode 5 -MaxDelayMs $MaxDelayMs)) { $problems.Add($problem) }
    foreach ($problem in (Get-ReadinessProblems -Run $Run)) { $problems.Add($problem) }
    $children = @($Run.Children)
    if ($children.Count -lt 3) { $problems.Add("$($children.Count) children, expected at least 3 (two that fail and one that shows the home screen)") }
    for ($i = 0; $i -lt $children.Count; $i++) {
        $child = $children[$i]
        $label = "child $($i + 1) (pid $($child.Pid))"
        $failedStart = @($child.Entries | Where-Object { $_.msg -ceq 'webView2StartFailed' })
        $snapshots = @($child.Entries | Where-Object { $_.msg -ceq 'snapshotPublished' })
        if ($i -lt $children.Count - 1) {
            if ($failedStart.Count -ne 1) { $problems.Add("${label}: $($failedStart.Count) webView2StartFailed entries, expected 1") }
            else {
                if ([string]$failedStart[0].level -cne 'error') { $problems.Add("${label}: webView2StartFailed is level '$($failedStart[0].level)', expected error") }
                if ($failedStart[0].data.supervised -ne $true) { $problems.Add("${label}: webView2StartFailed supervised '$($failedStart[0].data.supervised)', expected true") }
            }
            if ($DocumentMissing) {
                $navFailed = @($child.Entries | Where-Object { $_.msg -ceq 'navigationFailed' })
                if ($navFailed.Count -ne 1) { $problems.Add("${label}: $($navFailed.Count) navigationFailed entries, expected 1") }
                else {
                    if ([string]$navFailed[0].level -cne 'error') { $problems.Add("${label}: navigationFailed is level '$($navFailed[0].level)', expected error") }
                    if ($failedStart.Count -eq 1 -and [array]::IndexOf($child.Entries, $navFailed[0]) -gt [array]::IndexOf($child.Entries, $failedStart[0])) { $problems.Add("${label}: navigationFailed came after webView2StartFailed") }
                }
            }
            if ($null -eq $child.Stop) { $problems.Add("${label}: no stop entry") }
            else {
                if ([int]$child.Stop.data.exitCode -ne 5) { $problems.Add("${label}: stop exitCode $($child.Stop.data.exitCode), expected 5") }
                $lived = ((ConvertTo-UtcOffset $child.Stop.ts) - (ConvertTo-UtcOffset $child.Entries[0].ts)).TotalSeconds
                if ($lived -gt 15) { $problems.Add("${label}: ended $([int]$lived) s after its start, expected within 15 s (an open dialog?)") }
            }
            if ($snapshots.Count -ne 0) { $problems.Add("${label}: snapshotPublished although the shell failed") }
        }
        else {
            if ($failedStart.Count -ne 0) { $problems.Add("${label}: webView2StartFailed in the child that should work") }
            if ($DocumentMissing -and @($child.Entries | Where-Object { $_.msg -ceq 'navigationFailed' }).Count -ne 0) { $problems.Add("${label}: navigationFailed in the child that should work") }
            if ($snapshots.Count -lt 1) { $problems.Add("${label}: no snapshotPublished (the home screen after the file was removed)") }
        }
    }
    foreach ($problem in (Get-ClosingProblems -Run $Run -ExitCode 0)) { $problems.Add($problem) }
    return $problems.ToArray()
}

function Get-WebView2Tree {
    # The WebView2 processes of one child, found by parentage and never by name alone (ticket 11.4): the browser process B is a msedgewebview2.exe
    # whose parent is the child, with no --type= in its command line and created no earlier than the child (so a reused pid does not count); the
    # renderers are the msedgewebview2.exe whose parent is B and whose command line has --type=renderer. -Processes is one snapshot of Win32_Process
    # (the seam of the self-test).
    param([object[]]$Processes, [int]$ChildPid)
    $none = [pscustomobject]@{ Browser = $null; Renderers = @() }
    $child = @($Processes | Where-Object { [int]$_.ProcessId -eq $ChildPid }) | Select-Object -First 1
    if ($null -eq $child) { return $none }
    $webview = @($Processes | Where-Object { [string]$_.Name -ieq 'msedgewebview2.exe' })
    $browser = @($webview | Where-Object { [int]$_.ParentProcessId -eq $ChildPid -and ([string]$_.CommandLine) -notmatch '--type=' -and $_.CreationDate -ge $child.CreationDate }) | Select-Object -First 1
    if ($null -eq $browser) { return $none }
    $renderers = @($webview | Where-Object { [int]$_.ParentProcessId -eq [int]$browser.ProcessId -and ([string]$_.CommandLine) -match '--type=renderer' })
    return [pscustomobject]@{ Browser = $browser; Renderers = $renderers }
}

function Get-WebViewFailureRunProblems {
    # Run R: C1 loses its renderer twice (a reload, then code 11), C2 loses its WebView2 browser process (code 11), C3 shows the home screen and is closed.
    param([object]$Run, [string]$Version, [DateTimeOffset]$NotBefore, [int]$MaxDelayMs)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($problem in (Get-RunStartProblems -Run $Run -Version $Version -NotBefore $NotBefore)) { $problems.Add($problem) }
    foreach ($problem in (Get-FailureSequenceProblems -Run $Run -ExitCode 11 -MaxDelayMs $MaxDelayMs)) { $problems.Add($problem) }
    foreach ($problem in (Get-ReadinessProblems -Run $Run)) { $problems.Add($problem) }
    $children = @($Run.Children)
    if ($children.Count -ne 3) { $problems.Add("$($children.Count) children, expected 3 (two that end with 11 and one that shows the home screen)") }
    $reasons = @('repeatedFailure', 'browserProcessExited')
    for ($i = 0; $i -lt $children.Count; $i++) {
        $child = $children[$i]
        $label = "child $($i + 1) (pid $($child.Pid))"
        $entries = @($child.Entries)
        $failed = @($entries | Where-Object { $_.msg -ceq 'webViewProcessFailed' })
        $shellFailed = @($entries | Where-Object { $_.msg -ceq 'shellFailed' })
        $ready = @($entries | Where-Object { $_.msg -ceq 'shellReady' })
        if (@($entries | Where-Object { $_.msg -ceq 'snapshotPublished' }).Count -lt 1) { $problems.Add("${label}: no snapshotPublished (the home screen got no snapshot)") }
        if ($i -ge $children.Count - 1) {
            if ($failed.Count -ne 0) { $problems.Add("${label}: $($failed.Count) webViewProcessFailed entries in the child that should work") }
            if ($shellFailed.Count -ne 0) { $problems.Add("${label}: shellFailed in the child that should work") }
            continue
        }
        foreach ($entry in $failed) {
            if ([string]$entry.level -cne 'warn') { $problems.Add("${label}: webViewProcessFailed is level '$($entry.level)', expected warn") }
        }
        if ($i -eq 0) {
            $reloads = @($failed | Where-Object { [string]$_.data.action -ceq 'reload' })
            $exits = @($failed | Where-Object { [string]$_.data.action -ceq 'exit' })
            if ($failed.Count -ne 2) { $problems.Add("${label}: $($failed.Count) webViewProcessFailed entries, expected 2 (a reload and an exit)") }
            if ($reloads.Count -ne 1) { $problems.Add("${label}: $($reloads.Count) webViewProcessFailed entries with action reload, expected 1") }
            else {
                if ([string]$reloads[0].data.kind -cne 'RenderProcessExited') { $problems.Add("${label}: the reload was for kind '$($reloads[0].data.kind)', expected RenderProcessExited") }
                $at = -1
                for ($k = 0; $k -lt $entries.Count; $k++) { if ([object]::ReferenceEquals($entries[$k], $reloads[0])) { $at = $k; break } }
                $readyAfter = 0
                for ($k = $at + 1; $at -ge 0 -and $k -lt $entries.Count; $k++) { if ($entries[$k].msg -ceq 'shellReady') { $readyAfter++ } }
                if ($readyAfter -lt 1) { $problems.Add("${label}: no shellReady after the reload (the shell did not come back)") }
            }
            if ($exits.Count -ne 1) { $problems.Add("${label}: $($exits.Count) webViewProcessFailed entries with action exit, expected 1") }
            elseif ([string]$exits[0].data.kind -cne 'RenderProcessExited') { $problems.Add("${label}: the exit was for kind '$($exits[0].data.kind)', expected RenderProcessExited") }
        }
        else {
            if ($failed.Count -ne 1) { $problems.Add("${label}: $($failed.Count) webViewProcessFailed entries, expected 1") }
            else {
                if ([string]$failed[0].data.kind -cne 'BrowserProcessExited') { $problems.Add("${label}: webViewProcessFailed kind '$($failed[0].data.kind)', expected BrowserProcessExited") }
                if ([string]$failed[0].data.action -cne 'exit') { $problems.Add("${label}: webViewProcessFailed action '$($failed[0].data.action)', expected exit") }
            }
        }
        if ($shellFailed.Count -ne 1) { $problems.Add("${label}: $($shellFailed.Count) shellFailed entries, expected 1") }
        else {
            if ([string]$shellFailed[0].level -cne 'error') { $problems.Add("${label}: shellFailed is level '$($shellFailed[0].level)', expected error") }
            if ([string]$shellFailed[0].data.reason -cne $reasons[$i]) { $problems.Add("${label}: shellFailed reason '$($shellFailed[0].data.reason)', expected $($reasons[$i])") }
            if ([int]$shellFailed[0].data.exitCode -ne 11) { $problems.Add("${label}: shellFailed exitCode $($shellFailed[0].data.exitCode), expected 11") }
        }
        if ($null -eq $child.Stop) { $problems.Add("${label}: no stop entry") }
        elseif ([int]$child.Stop.data.exitCode -ne 11) { $problems.Add("${label}: stop exitCode $($child.Stop.data.exitCode), expected 11") }
    }
    foreach ($problem in (Get-ClosingProblems -Run $Run -ExitCode 0)) { $problems.Add($problem) }
    return $problems.ToArray()
}

function Get-ProcessDeathProblems {
    # One death of the app process in one child (ticket 11.4, DW-175, AD-14 "Wejscie w Failed"): from the attach of the app to 5 s after its Failed entry
    # there is exactly one warn/error entry, the appStateChanged to failed (found by data.to, not by name) with the cause ProcessExited, and the host's
    # `processExited` stays info. -ExpectAdopted is the `adopted` of the attach (the launch in A1, the adoption after a restart in A2).
    param([object]$Child, [string]$AppId, [bool]$ExpectAdopted, [string]$From, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $entries = @($Child.Entries)
    $attachAt = -1
    for ($k = 0; $k -lt $entries.Count; $k++) {
        if ($entries[$k].msg -ceq 'appWindowAttached' -and [string]$entries[$k].data.appId -ceq $AppId) { $attachAt = $k; break }
    }
    if ($attachAt -lt 0) { return @("${Label}: no appWindowAttached of $AppId") }
    if ($entries[$attachAt].data.adopted -ne $ExpectAdopted) { $problems.Add("${Label}: appWindowAttached adopted '$($entries[$attachAt].data.adopted)', expected $ExpectAdopted") }
    $after = @(for ($k = $attachAt + 1; $k -lt $entries.Count; $k++) { $entries[$k] })
    $deaths = @($after | Where-Object { Test-FailedStateEntry -Entry $_ })
    if ($deaths.Count -ne 1) { $problems.Add("${Label}: $($deaths.Count) warn appStateChanged entries to failed after the attach, expected 1"); return $problems.ToArray() }
    $death = $deaths[0]
    if ([string]$death.data.appId -cne $AppId) { $problems.Add("${Label}: the failed entry is of '$($death.data.appId)', expected $AppId") }
    if ([string]$death.data.from -cne $From) { $problems.Add("${Label}: the failed entry is from '$($death.data.from)', expected $From") }
    if ([string]$death.data.cause -cne 'ProcessExited') { $problems.Add("${Label}: the failed entry has cause '$($death.data.cause)', expected ProcessExited") }
    $limit = (ConvertTo-UtcOffset $death.ts).AddSeconds(5)
    $window = @($after | Where-Object { (ConvertTo-UtcOffset $_.ts) -le $limit })
    # Ticket 11.23 (DW-351): the GitHub rate limit of the update check is no second warn here (Test-UpdateCheckRateLimitEntry).
    $bad = @($window | Where-Object { @('warn', 'error') -contains [string]$_.level -and -not (Test-UpdateCheckRateLimitEntry -Entry $_) })
    if ($bad.Count -ne 1) { $problems.Add("${Label}: $($bad.Count) warn/error entries [$((@($bad | ForEach-Object { $_.msg }) -join ', '))] from the attach to 5 s after the failure, expected exactly 1") }
    $exited = @($window | Where-Object { $_.msg -ceq 'processExited' -and [string]$_.data.appId -ceq $AppId })
    if ($exited.Count -ne 1) { $problems.Add("${Label}: $($exited.Count) processExited entries of $AppId, expected 1") }
    elseif ([string]$exited[0].level -cne 'info') { $problems.Add("${Label}: processExited is level '$($exited[0].level)', expected info (AD-14: the host does not know the state)") }
    return $problems.ToArray()
}

function Get-ProcessDeathRunProblems {
    # Run A: the stand-in is killed in Foreground (C1), C1 is killed, the next child adopts a stand-in of the check and it is killed in Background (C2).
    # The deaths of the stand-in restart nothing: one `supervisorChildExited`, the one of the kill of C1.
    param([object]$Run, [string]$Version, [DateTimeOffset]$NotBefore, [string]$AppId, [int]$MaxDelayMs)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($problem in (Get-RunStartProblems -Run $Run -Version $Version -NotBefore $NotBefore)) { $problems.Add($problem) }
    foreach ($problem in (Get-FailureSequenceProblems -Run $Run -ExitCode -1 -MaxDelayMs $MaxDelayMs)) { $problems.Add($problem) }
    foreach ($problem in (Get-ReadinessProblems -Run $Run)) { $problems.Add($problem) }
    $children = @($Run.Children)
    if ($children.Count -ne 2) { $problems.Add("$($children.Count) children, expected 2 (the check kills the first one itself; the death of the stand-in restarts nothing)") }
    if ($children.Count -ge 1) { foreach ($problem in (Get-ProcessDeathProblems -Child $children[0] -AppId $AppId -ExpectAdopted $false -From 'foreground' -Label 'child 1')) { $problems.Add($problem) } }
    if ($children.Count -ge 2) {
        foreach ($problem in (Get-ProcessDeathProblems -Child $children[1] -AppId $AppId -ExpectAdopted $true -From 'background' -Label 'child 2')) { $problems.Add($problem) }
        $first = @($children[0].Entries | Where-Object { $_.msg -ceq 'appWindowAttached' -and [string]$_.data.appId -ceq $AppId }) | Select-Object -First 1
        $second = @($children[1].Entries | Where-Object { $_.msg -ceq 'appWindowAttached' -and [string]$_.data.appId -ceq $AppId }) | Select-Object -First 1
        if ($null -ne $first -and $null -ne $second -and [int]$first.data.rootPid -eq [int]$second.data.rootPid) { $problems.Add('child 2 adopted the stand-in that child 1 had started (expected the second stand-in, started by the check)') }
    }
    foreach ($problem in (Get-ClosingProblems -Run $Run -ExitCode 0)) { $problems.Add($problem) }
    return $problems.ToArray()
}

function Get-FailedStateCountProblems {
    # Run A: the warn appStateChanged entries to failed (Test-FailedStateEntry) are exactly -Expected in the whole run.
    param([object]$Run, [int]$Expected)
    $entries = @($Run.SEntries) + @($Run.Children | ForEach-Object { $_.Entries })
    $count = @($entries | Where-Object { Test-FailedStateEntry -Entry $_ }).Count
    if ($count -ne $Expected) { return @("$count warn appStateChanged entries to failed in the run, expected $Expected") }
    return @()
}

function Get-RejectedRunProblems {
    # Run U: the instance mutex is not available, the child is rejected with 3, the supervisor passes 3 on and does not restart.
    param([object]$Run, [string]$Version, [DateTimeOffset]$NotBefore)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($problem in (Get-RunStartProblems -Run $Run -Version $Version -NotBefore $NotBefore)) { $problems.Add($problem) }
    $children = @($Run.Children)
    if ($children.Count -ne 1) { $problems.Add("$($children.Count) children, expected 1 (no restart after exit 3)") }
    if (@($Run.SEntries | Where-Object { $_.msg -ceq 'supervisorChildExited' }).Count -ne 0) { $problems.Add('supervisor: a supervisorChildExited entry, expected none (exit 3 ends on purpose)') }
    if ($children.Count -ge 1) {
        $child = $children[0]
        $unavailable = @($child.Entries | Where-Object { $_.msg -ceq 'mutexUnavailable' })
        if ($unavailable.Count -ne 1) { $problems.Add("child: $($unavailable.Count) mutexUnavailable entries, expected 1") }
        elseif ([string]$unavailable[0].level -cne 'error') { $problems.Add("child: mutexUnavailable is level '$($unavailable[0].level)', expected error") }
        if (@($child.Entries | Where-Object { $_.msg -ceq 'instanceRejected' }).Count -ne 1) { $problems.Add('child: no single instanceRejected entry') }
        if (@($child.Entries | Where-Object { $_.msg -ceq 'snapshotPublished' }).Count -ne 0) { $problems.Add('child: snapshotPublished although the mutex was unavailable') }
    }
    foreach ($problem in (Get-ClosingProblems -Run $Run -ExitCode 3)) { $problems.Add($problem) }
    return $problems.ToArray()
}

function Test-SwitchRefused {
    # AD-17: `breakaway: false` on the switch entry (`superviseHandoff`, `superviseRolledBack`) says that the job refused the breakaway: the old supervisor waits for the new one.
    param([object]$SwitchEntry)
    return ($null -ne $SwitchEntry -and $SwitchEntry.data.breakaway -is [bool] -and -not $SwitchEntry.data.breakaway)
}

function Get-SwitchPathProblems {
    # The rules of the old supervisor of one switch against the path that the `breakaway` field of the switch entry names (AD-17). With the breakaway the old supervisor
    # ends by itself with 0 and logs nothing about a refusal. Without it: `superviseBreakawayRefused` (warn, win32Error 5) before the switch entry, `superviseHandoffWaiting`
    # with the pid of the new supervisor after it, and the old supervisor ends only after the new one, with its code.
    param([object]$OldRun, [object]$NewRun, [object]$SwitchEntry, [object]$OldStop, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $s = @($OldRun.SEntries)
    if (-not ($SwitchEntry.data.breakaway -is [bool])) { $problems.Add("${Label}: $($SwitchEntry.msg) has no boolean breakaway field") }
    if (-not (Test-SwitchRefused -SwitchEntry $SwitchEntry)) {
        foreach ($name in @('superviseBreakawayRefused', 'superviseHandoffWaiting', 'superviseHandoffWaitFailed')) {
            if (@($s | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("${Label}: a $name entry on the path with the breakaway") }
        }
        if ($null -eq $OldStop) { $problems.Add("${Label}: no stop entry of its own") }
        elseif ([int]$OldStop.data.exitCode -ne 0) { $problems.Add("${Label}: stop exitCode $($OldStop.data.exitCode), expected 0 (an intended end)") }
        return $problems.ToArray()
    }
    $switchAt = -1
    for ($i = 0; $i -lt $s.Count; $i++) { if ($s[$i].msg -ceq $SwitchEntry.msg) { $switchAt = $i; break } }
    foreach ($name in @('superviseBreakawayRefused', 'superviseHandoffWaiting')) {
        $positions = @(for ($i = 0; $i -lt $s.Count; $i++) { if ($s[$i].msg -ceq $name) { $i } })
        if ($positions.Count -ne 1) { $problems.Add("${Label}: $($positions.Count) $name entries, expected 1"); continue }
        $entry = $s[$positions[0]]
        if ($name -ceq 'superviseBreakawayRefused') {
            if ([string]$entry.level -cne 'warn') { $problems.Add("${Label}: $name is level '$($entry.level)', expected warn") }
            if ([int]$entry.data.win32Error -ne 5) { $problems.Add("${Label}: $name win32Error $($entry.data.win32Error), expected 5") }
            if ($positions[0] -gt $switchAt) { $problems.Add("${Label}: $name is after $($SwitchEntry.msg)") }
        }
        else {
            if ([int]$entry.data.supervisorPid -ne [int]$NewRun.Pid) { $problems.Add("${Label}: $name supervisorPid $($entry.data.supervisorPid), expected the new supervisor $($NewRun.Pid)") }
            if ($positions[0] -lt $switchAt) { $problems.Add("${Label}: $name is before $($SwitchEntry.msg)") }
        }
    }
    if (@($s | Where-Object { $_.msg -ceq 'superviseHandoffWaitFailed' }).Count -ne 0) { $problems.Add("${Label}: a superviseHandoffWaitFailed entry") }
    if ($null -eq $NewRun.Stop) {
        if ($null -ne $OldStop) { $problems.Add("${Label}: a stop entry although the new supervisor has none (it waits for the new one)") }
    }
    elseif ($null -eq $OldStop) { $problems.Add("${Label}: no stop entry of its own") }
    else {
        if ([int]$OldStop.data.exitCode -ne [int]$NewRun.Stop.data.exitCode) { $problems.Add("${Label}: stop exitCode $($OldStop.data.exitCode), expected the code $($NewRun.Stop.data.exitCode) of the new supervisor") }
        if ((ConvertTo-UtcOffset $OldStop.ts) -lt (ConvertTo-UtcOffset $NewRun.Stop.ts)) { $problems.Add("${Label}: the stop entry is before the new one (the old supervisor did not wait)") }
    }
    return $problems.ToArray()
}

function Get-SupervisorCountProblems {
    # AD-17: a switch with a refused breakaway leaves the old supervisor waiting, so N refused switches leave N + 1 `--supervise` processes.
    param([int]$Actual, [object[]]$Switches)
    $expected = 1 + @(@($Switches) | Where-Object { Test-SwitchRefused -SwitchEntry $_ }).Count
    if ($Actual -ne $expected) { return @("$Actual --supervise processes, expected $expected (one more for each switch with a refused breakaway)") }
    return @()
}

function Get-HandoffOldRunProblems {
    # The run of the supervisor that hands off (ticket 11.11, AD-17): one child that reports readiness, takes the request of `--apply-version` and ends with 15 after
    # `applyVersionRequested` and `applyUpdate {version}`; the supervisor logs `superviseHandoffRequested`, `superviseTaskRepointed` (the new exe), `superviseHandoff`
    # {fromVersion, toVersion, rollbackTo = fromVersion, supervisorPid = the new supervisor, breakaway} and ends as Get-SwitchPathProblems says (-NewRun is the run of the new
    # supervisor). It restarts nothing and logs no failure and no `superviseChildExited`. The CLI left `applyVersionDelivered` once and `applyVersionRejected`
    # -ExpectedRejected times (each with reason noExe, on error).
    param([object]$Run, [string]$VersionFrom, [string]$VersionTo, [object]$NewRun, [DateTimeOffset]$NotBefore, [int]$ExpectedRejected = 0)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($problem in (Get-RunStartProblems -Run $Run -Version $VersionFrom -NotBefore $NotBefore)) { $problems.Add("old supervisor: $problem") }
    foreach ($problem in (Get-ReadinessProblems -Run $Run)) { $problems.Add($problem) }
    $children = @($Run.Children)
    if ($children.Count -ne 1) { $problems.Add("old supervisor: $($children.Count) children, expected 1 (nothing restarts before a handoff)"); return $problems.ToArray() }
    $child = $children[0]
    $entries = @($child.Entries)
    foreach ($name in @('readySignaled', 'applyVersionRequested', 'applyUpdate')) {
        $found = @($entries | Where-Object { $_.msg -ceq $name })
        if ($found.Count -ne 1) { $problems.Add("child $($child.Pid): $($found.Count) $name entries, expected 1") }
    }
    foreach ($name in @('applyVersionRequestInvalid', 'applyUpdateRejected', 'applyUpdateFailed', 'applyVersionRequestDiscarded')) {
        if (@($entries | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("child $($child.Pid): an $name entry") }
    }
    $requested = @($entries | Where-Object { $_.msg -ceq 'applyVersionRequested' })
    if ($requested.Count -eq 1 -and -not ([string]$requested[0].data.path).TrimEnd('\').EndsWith("\$VersionTo", [StringComparison]::OrdinalIgnoreCase)) { $problems.Add("child $($child.Pid): applyVersionRequested path '$($requested[0].data.path)' does not end with \$VersionTo") }
    $update = @($entries | Where-Object { $_.msg -ceq 'applyUpdate' })
    if ($update.Count -eq 1 -and [string]$update[0].data.version -cne $VersionTo) { $problems.Add("child $($child.Pid): applyUpdate version '$($update[0].data.version)', expected $VersionTo") }
    if ($null -eq $child.Stop) { $problems.Add("child $($child.Pid): no stop entry") }
    elseif ([int]$child.Stop.data.exitCode -ne 15) { $problems.Add("child $($child.Pid): stop exitCode $($child.Stop.data.exitCode), expected 15 (apply version)") }
    $s = @($Run.SEntries)
    foreach ($name in @('supervisorChildExited', 'superviseChildExited', 'superviseHandoffFailed')) {
        if (@($s | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("old supervisor: a $name entry, expected none (the handoff is not a failure and not an intended end of the child)") }
    }
    $requestedS = @($s | Where-Object { $_.msg -ceq 'superviseHandoffRequested' })
    if ($requestedS.Count -ne 1) { $problems.Add("old supervisor: $($requestedS.Count) superviseHandoffRequested entries, expected 1") }
    elseif ([string]$requestedS[0].data.version -cne $VersionTo) { $problems.Add("old supervisor: superviseHandoffRequested version '$($requestedS[0].data.version)', expected $VersionTo") }
    $repointed = @($s | Where-Object { $_.msg -ceq 'superviseTaskRepointed' })
    if ($repointed.Count -ne 1) { $problems.Add("old supervisor: $($repointed.Count) superviseTaskRepointed entries, expected 1") }
    elseif (-not ([string]$repointed[0].data.exe).EndsWith("\$VersionTo\MediaStation.exe", [StringComparison]::OrdinalIgnoreCase)) { $problems.Add("old supervisor: superviseTaskRepointed exe '$($repointed[0].data.exe)' is not the exe of $VersionTo") }
    $handoff = @($s | Where-Object { $_.msg -ceq 'superviseHandoff' })
    if ($handoff.Count -ne 1) { $problems.Add("old supervisor: $($handoff.Count) superviseHandoff entries, expected 1") }
    else {
        $d = $handoff[0].data
        if ([string]$d.fromVersion -cne $VersionFrom) { $problems.Add("old supervisor: superviseHandoff fromVersion '$($d.fromVersion)', expected $VersionFrom") }
        if ([string]$d.toVersion -cne $VersionTo) { $problems.Add("old supervisor: superviseHandoff toVersion '$($d.toVersion)', expected $VersionTo") }
        if ([string]$d.rollbackTo -cne $VersionFrom) { $problems.Add("old supervisor: superviseHandoff rollbackTo '$($d.rollbackTo)', expected $VersionFrom") }
        if ([int]$d.supervisorPid -ne [int]$NewRun.Pid) { $problems.Add("old supervisor: superviseHandoff supervisorPid $($d.supervisorPid), expected the new supervisor $($NewRun.Pid)") }
    }
    if ($handoff.Count -eq 1) { foreach ($problem in (Get-SwitchPathProblems -OldRun $Run -NewRun $NewRun -SwitchEntry $handoff[0] -OldStop $Run.Stop -Label 'old supervisor')) { $problems.Add($problem) } }
    elseif ($null -eq $Run.Stop) { $problems.Add('old supervisor: no stop entry of its own') }
    elseif ([int]$Run.Stop.data.exitCode -ne 0) { $problems.Add("old supervisor: stop exitCode $($Run.Stop.data.exitCode), expected 0 (an intended end)") }
    $cli = @($Run.ApplyVersionEntries)
    $delivered = @($cli | Where-Object { $_.msg -ceq 'applyVersionDelivered' })
    if ($delivered.Count -ne 1) { $problems.Add("--apply-version: $($delivered.Count) applyVersionDelivered entries, expected 1") }
    elseif ([string]$delivered[0].data.version -cne $VersionTo) { $problems.Add("--apply-version: applyVersionDelivered version '$($delivered[0].data.version)', expected $VersionTo") }
    $rejected = @($cli | Where-Object { $_.msg -ceq 'applyVersionRejected' })
    if ($rejected.Count -ne $ExpectedRejected) { $problems.Add("--apply-version: $($rejected.Count) applyVersionRejected entries, expected $ExpectedRejected") }
    foreach ($entry in $rejected) {
        if ([string]$entry.level -cne 'error') { $problems.Add("--apply-version: applyVersionRejected is level '$($entry.level)', expected error") }
        if ([string]$entry.data.reason -cne 'noExe') { $problems.Add("--apply-version: applyVersionRejected reason '$($entry.data.reason)', expected noExe") }
    }
    if (@($cli | Where-Object { $_.msg -ceq 'applyVersionUndelivered' }).Count -ne 0) { $problems.Add('--apply-version: an applyVersionUndelivered entry') }
    return $problems.ToArray()
}

function Get-HandoffRunProblems {
    # Run H (ticket 11.11): the supervisor of version N hands off to N+1 (Get-HandoffOldRunProblems); the new supervisor starts with `--supervise --rollback-to N`
    # and runs a child of N+1 that shows the home screen, reports readiness and adopts the stand-in the old child had started: the same window and process, no
    # `appLaunch`. Closing that child ends the new supervisor with 0, and it logged no failure.
    param([object]$OldRun, [object]$NewRun, [string]$VersionFrom, [string]$VersionTo, [string]$AppId, [DateTimeOffset]$NotBefore, [int]$MaxDelayMs)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $OldRun -or $null -eq $NewRun) { return @('run H: the old or the new supervisor has no run in the log') }
    foreach ($problem in (Get-HandoffOldRunProblems -Run $OldRun -VersionFrom $VersionFrom -VersionTo $VersionTo -NewRun $NewRun -NotBefore $NotBefore -ExpectedRejected 1)) { $problems.Add($problem) }
    foreach ($problem in (Get-RunStartProblems -Run $NewRun -Version $VersionTo -NotBefore $NotBefore -ExpectedArgs @('--supervise', '--rollback-to', $VersionFrom))) { $problems.Add("new supervisor: $problem") }
    foreach ($problem in (Get-FailureSequenceProblems -Run $NewRun -ExitCode -1 -MaxDelayMs $MaxDelayMs)) { $problems.Add("new supervisor: $problem") }
    foreach ($problem in (Get-ReadinessProblems -Run $NewRun)) { $problems.Add($problem) }
    $oldChild = @($OldRun.Children) | Select-Object -First 1
    $newChildren = @($NewRun.Children)
    if ($newChildren.Count -ne 1) { $problems.Add("new supervisor: $($newChildren.Count) children, expected 1") }
    if ($null -ne $oldChild -and $newChildren.Count -ge 1) {
        $first = @($oldChild.Entries | Where-Object { $_.msg -ceq 'appWindowAttached' -and [string]$_.data.appId -ceq $AppId }) | Select-Object -First 1
        $second = @($newChildren[0].Entries | Where-Object { $_.msg -ceq 'appWindowAttached' -and [string]$_.data.appId -ceq $AppId }) | Select-Object -First 1
        if ($null -eq $first) { $problems.Add("old child: no appWindowAttached of $AppId (the stand-in was never started)") }
        elseif ($first.data.adopted -ne $false) { $problems.Add("old child: appWindowAttached adopted '$($first.data.adopted)', expected false") }
        if ($null -eq $second) { $problems.Add("new child: no appWindowAttached of $AppId (the running app was not adopted after the handoff)") }
        else {
            if ($second.data.adopted -ne $true) { $problems.Add("new child: appWindowAttached adopted '$($second.data.adopted)', expected true") }
            if ($null -ne $first -and [int64]$second.data.hwnd -ne [int64]$first.data.hwnd) { $problems.Add("new child: adopted window $($second.data.hwnd), expected $($first.data.hwnd)") }
            if ($null -ne $first -and [int]$second.data.rootPid -ne [int]$first.data.rootPid) { $problems.Add("new child: adopted rootPid $($second.data.rootPid), expected $($first.data.rootPid)") }
        }
        if (@($newChildren[0].Entries | Where-Object { $_.msg -ceq 'appLaunch' }).Count -ne 0) { $problems.Add('new child: appLaunch (the app runs already)') }
    }
    # Ticket 11.12: each supervisor cleans up once after its first ready child and in run H there is nothing to delete (N+1 is higher than N and stays; N is the previous one).
    foreach ($problem in (Get-CleanupEntryProblems -Run $OldRun -Label 'old supervisor' -Current $VersionFrom -Previous '' -Removed @())) { $problems.Add($problem) }
    foreach ($problem in (Get-CleanupEntryProblems -Run $NewRun -Label 'new supervisor' -Current $VersionTo -Previous $VersionFrom -Removed @())) { $problems.Add($problem) }
    foreach ($problem in (Get-ClosingProblems -Run $NewRun -ExitCode 0)) { $problems.Add("new supervisor: $problem") }
    return $problems.ToArray()
}

function Get-NewSupervisorProblems {
    # Run H, the new supervisor against the old one: another process; with the breakaway the old one is gone, and after a refused breakaway it waits (AD-17). The parent
    # link is not judged: the new supervisor is started by the old one, and WMI keeps the pid of the creator as ParentProcessId after the creator ended (ticket 11.11, E2E).
    # The life of both over the whole handoff is judged by Get-HandoffSamplingProblems.
    param([int]$OldPid, [int]$NewPid, [bool]$OldAlive, [int]$NewParentPid, [bool]$Breakaway = $true)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($NewPid -eq $OldPid) { $problems.Add('the new supervisor has the pid of the old one') }
    if ($Breakaway -and $OldAlive) { $problems.Add('the old supervisor is still alive when the new one is found') }
    if (-not $Breakaway -and -not $OldAlive) { $problems.Add('the old supervisor is gone when the new one is found (after a refused breakaway it waits for the new one)') }
    return $problems.ToArray()
}

function Get-HandoffSamplingProblems {
    # Run H, a sample of the process list every 250 ms from the `--apply-version` to the end of Test-HandoffSamplingDone: the stand-in stays alive and at most one
    # child (a MediaStation.exe that is neither a supervisor nor the CLI) lives at a time. With the breakaway the new supervisor lives in every sample after the old one
    # ended. After a refused breakaway every sample from the first one with the new supervisor has the old supervisor alive and one new one (AD-17).
    param([object[]]$Samples, [bool]$Breakaway = $true)
    $problems = New-Object System.Collections.Generic.List[string]
    $dead = @($Samples | Where-Object { -not $_.PAlive })
    if ($dead.Count -gt 0) { $problems.Add("$($dead.Count) samples in which the stand-in process was not alive during the handoff") }
    $two = @($Samples | Where-Object { [int]$_.Children -gt 1 })
    if ($two.Count -gt 0) { $problems.Add("$($two.Count) samples with two children at once during the handoff") }
    if ($Breakaway) {
        $lost = @($Samples | Where-Object { -not $_.OldAlive -and [int]$_.NewSupervisors -ne 1 })
        if ($lost.Count -gt 0) { $problems.Add("$($lost.Count) samples after the old supervisor ended in which the new supervisor was not the only supervisor (the task instance took it along?)") }
        if (@($Samples | Where-Object { -not $_.OldAlive }).Count -lt 1) { $problems.Add('no sample after the old supervisor ended') }
        return $problems.ToArray()
    }
    $first = -1
    for ($i = 0; $i -lt @($Samples).Count; $i++) { if ([int]$Samples[$i].NewSupervisors -ge 1) { $first = $i; break } }
    if ($first -lt 0) { $problems.Add('no sample with the new supervisor'); return $problems.ToArray() }
    $after = @($Samples[$first..(@($Samples).Count - 1)])
    $gone = @($after | Where-Object { -not $_.OldAlive })
    if ($gone.Count -gt 0) { $problems.Add("$($gone.Count) samples beside the new supervisor in which the old supervisor is not alive (after a refused breakaway it waits)") }
    $other = @($after | Where-Object { [int]$_.NewSupervisors -ne 1 })
    if ($other.Count -gt 0) { $problems.Add("$($other.Count) samples in which there is not exactly one new supervisor") }
    return $problems.ToArray()
}

function Test-HandoffSamplingDone {
    # Run H: the sampling ends 30 s after the old supervisor ended, and after a refused breakaway (it waits for the new one) 30 s after its `superviseHandoff` was read.
    param([bool]$Refused, [object]$OldEndedAt, [object]$SeenAt, [DateTimeOffset]$Now)
    $from = if ($Refused) { $SeenAt } else { $OldEndedAt }
    return ($null -ne $from -and ($Now - [DateTimeOffset]$from).TotalSeconds -ge 30)
}

function Get-RollbackFolders {
    # The version folders that run X leaves: N and N+1; after a rollback with a refused breakaway also N+2, because S2 still runs from it when S3 cleans up (AD-17).
    param([string]$Previous, [string]$Current, [string]$Broken, [object]$SwitchEntry)
    if (Test-SwitchRefused -SwitchEntry $SwitchEntry) { return @($Previous, $Current, $Broken) }
    return @($Previous, $Current)
}

function Select-SupervisorOfPid {
    # The supervisor of one pid and its child, out of the processes of one folder. S3 runs from the folder of N+1, where S1 still waits after a refused breakaway, so the
    # first `--supervise` of the folder can be S1.
    param([object[]]$Processes, [int]$SupervisorPid)
    $supervisor = @($Processes | Where-Object { [int]$_.ProcessId -eq $SupervisorPid -and ([string]$_.CommandLine) -match '--supervise' }) | Select-Object -First 1
    $child = $null
    if ($null -ne $supervisor) { $child = @($Processes | Where-Object { [int]$_.ParentProcessId -eq $SupervisorPid -and ([string]$_.CommandLine) -notmatch '--supervise' -and ([string]$_.CommandLine) -notmatch '--apply-version' }) | Select-Object -First 1 }
    return [pscustomobject]@{ Supervisor = $supervisor; Child = $child }
}

function Get-CleanupEntryProblems {
    # Ticket 11.12 (AD-17): a supervisor with an installation logs one `superviseCleanup` after its first ready child (info): the current and the previous version, the
    # version folders it deleted (-Removed, the same names in any order) and those it skipped (-Skipped, `<version>|<reason>`, none by default).
    # `superviseCleanupFailed` is never expected on a live run.
    param([object]$Run, [string]$Label, [string]$Current, [string]$Previous, [string[]]$Removed = @(), [string[]]$Skipped = @())
    $problems = New-Object System.Collections.Generic.List[string]
    $entries = @($Run.SEntries | Where-Object { $_.msg -ceq 'superviseCleanup' })
    if ($entries.Count -ne 1) { $problems.Add("${Label}: $($entries.Count) superviseCleanup entries, expected 1"); return $problems.ToArray() }
    $data = $entries[0].data
    if ([string]$entries[0].level -cne 'info') { $problems.Add("${Label}: superviseCleanup is level '$($entries[0].level)', expected info") }
    if ([string]$data.current -cne $Current) { $problems.Add("${Label}: superviseCleanup current '$($data.current)', expected $Current") }
    if ([string]$data.previous -cne $Previous) { $problems.Add("${Label}: superviseCleanup previous '$($data.previous)', expected $Previous") }
    $actualRemoved = @(@($data.removed) | Where-Object { $null -ne $_ } | ForEach-Object { [string]$_ } | Sort-Object)
    $expected = @(@($Removed) | ForEach-Object { [string]$_ } | Sort-Object)
    if (($actualRemoved -join '|') -cne ($expected -join '|')) { $problems.Add("${Label}: superviseCleanup removed [$($actualRemoved -join ', ')], expected [$($expected -join ', ')]") }
    $actualSkipped = @(@($data.skipped) | Where-Object { $null -ne $_ } | ForEach-Object { "$($_.version)|$($_.reason)" } | Sort-Object)
    $expectedSkipped = @(@($Skipped) | ForEach-Object { [string]$_ } | Sort-Object)
    if (($actualSkipped -join ', ') -cne ($expectedSkipped -join ', ')) {
        if ($expectedSkipped.Count -eq 0) { $problems.Add("${Label}: superviseCleanup skipped a folder [$($actualSkipped -join ', ')] (a process of this check runs from an older version?)") }
        else { $problems.Add("${Label}: superviseCleanup skipped [$($actualSkipped -join ', ')], expected [$($expectedSkipped -join ', ')]") }
    }
    if (@($Run.SEntries | Where-Object { $_.msg -ceq 'superviseCleanupFailed' }).Count -ne 0) { $problems.Add("${Label}: a superviseCleanupFailed entry") }
    return $problems.ToArray()
}

function Get-RollbackRunProblems {
    # Run X (ticket 11.12, AD-17), three supervisors in a row. S1 = the supervisor of N+1 (`--supervise`): one ready child, `superviseCleanup` that deletes the old
    # folder, then the handoff to N+2 (the scoring of Get-HandoffOldRunProblems). S2 = the supervisor of N+2 (`--supervise --rollback-to N+1`): three children that crash
    # before readiness (`debugCrashScheduled`, no `readySignaled`), two `supervisorChildExited` with the backoff of 11.11, then `superviseRollback` {failedStarts 3},
    # the rejected version written (`superviseVersionRejected`) before the task is repointed at N+1, and `superviseRolledBack` with the pid of S3; no readiness, no cleanup
    # and no failure of the rollback. S3 = the supervisor N+1 started by the rollback (`--supervise` and nothing else): one ready child, `superviseCleanup` that deletes N+2,
    # no rollback and no probation, an intended end with 0. Each of the two switches is judged by the path of its `breakaway` field (Get-SwitchPathProblems): after a refused
    # rollback S2 still runs from N+2, so the cleanup of S3 skips that folder (`processRunning`) and removes nothing. The `start` entries of S2 and its children carry the product version of the exe (N+1: the package of N+1 under the name of N+2);
    # the folder names are in `fromVersion` and `toVersion`.
    param([object]$S1, [object]$S2, [object]$S3, [string]$VersionOld, [string]$VersionPrevious, [string]$VersionCurrent, [string]$VersionBroken, [int]$CrashExitCode, [DateTimeOffset]$NotBefore, [int]$MaxDelayMs)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $S1 -or $null -eq $S2 -or $null -eq $S3) { return @('run X: one of the three supervisors has no run in the log') }

    foreach ($problem in (Get-HandoffOldRunProblems -Run $S1 -VersionFrom $VersionCurrent -VersionTo $VersionBroken -NewRun $S2 -NotBefore $NotBefore -ExpectedRejected 0)) { $problems.Add("S1: $problem") }
    foreach ($problem in (Get-CleanupEntryProblems -Run $S1 -Label 'S1' -Current $VersionCurrent -Previous $VersionPrevious -Removed @($VersionOld))) { $problems.Add($problem) }

    foreach ($problem in (Get-RunStartProblems -Run $S2 -Version $VersionCurrent -NotBefore $NotBefore -ExpectedArgs @('--supervise', '--rollback-to', $VersionCurrent))) { $problems.Add("S2: $problem") }
    $children = @($S2.Children)
    if ($children.Count -ne 3) { $problems.Add("S2: $($children.Count) children, expected 3 (the third failed start rolls back, it does not restart)") }
    foreach ($problem in (Get-FailureSequenceProblems -Run $S2 -ExitCode $CrashExitCode -MaxDelayMs $MaxDelayMs)) { $problems.Add("S2: $problem") }
    foreach ($child in $children) {
        $scheduled = @($child.Entries | Where-Object { $_.msg -ceq 'debugCrashScheduled' })
        if ($scheduled.Count -ne 1) { $problems.Add("S2: child $($child.Pid): $($scheduled.Count) debugCrashScheduled entries, expected 1 (the switch of N+2 did not reach it)") }
        if (@($child.Entries | Where-Object { $_.msg -ceq 'readySignaled' }).Count -ne 0) { $problems.Add("S2: child $($child.Pid): readySignaled (the crash must come before readiness)") }
    }
    $s2Entries = @($S2.SEntries)
    foreach ($name in @('superviseChildReady', 'superviseProbationEnded', 'superviseCleanup', 'superviseCleanupFailed', 'superviseRollbackFailed', 'superviseRejectWriteFailed', 'rejectedVersionsUnreadable', 'superviseChildNotReady', 'superviseChildExited', 'superviseHandoff', 'superviseHandoffFailed')) {
        if (@($s2Entries | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("S2: a $name entry, expected none") }
    }
    $rollback = @($s2Entries | Where-Object { $_.msg -ceq 'superviseRollback' })
    $rejected = @($s2Entries | Where-Object { $_.msg -ceq 'superviseVersionRejected' })
    $repointed = @($s2Entries | Where-Object { $_.msg -ceq 'superviseTaskRepointed' })
    $rolledBack = @($s2Entries | Where-Object { $_.msg -ceq 'superviseRolledBack' })
    if ($rollback.Count -ne 1) { $problems.Add("S2: $($rollback.Count) superviseRollback entries, expected 1") }
    else {
        $d = $rollback[0].data
        if ([string]$rollback[0].level -cne 'warn') { $problems.Add("S2: superviseRollback is level '$($rollback[0].level)', expected warn") }
        if ([int]$d.failedStarts -ne 3) { $problems.Add("S2: superviseRollback failedStarts $($d.failedStarts), expected 3") }
        if ([string]$d.fromVersion -cne $VersionBroken) { $problems.Add("S2: superviseRollback fromVersion '$($d.fromVersion)', expected $VersionBroken") }
        if ([string]$d.toVersion -cne $VersionCurrent) { $problems.Add("S2: superviseRollback toVersion '$($d.toVersion)', expected $VersionCurrent") }
        if ($children.Count -ge 1 -and [int]$d.pid -ne [int]$children[-1].Pid) { $problems.Add("S2: superviseRollback pid $($d.pid), expected the third child $($children[-1].Pid)") }
        if ([int]$d.exitCode -ne $CrashExitCode) { $problems.Add("S2: superviseRollback exitCode $($d.exitCode), expected $CrashExitCode") }
    }
    if ($rejected.Count -ne 1) { $problems.Add("S2: $($rejected.Count) superviseVersionRejected entries, expected 1") }
    elseif ([string]$rejected[0].data.version -cne $VersionBroken) { $problems.Add("S2: superviseVersionRejected version '$($rejected[0].data.version)', expected $VersionBroken") }
    if ($repointed.Count -ne 1) { $problems.Add("S2: $($repointed.Count) superviseTaskRepointed entries, expected 1") }
    elseif (-not ([string]$repointed[0].data.exe).EndsWith("\$VersionCurrent\MediaStation.exe", [StringComparison]::OrdinalIgnoreCase)) { $problems.Add("S2: superviseTaskRepointed exe '$($repointed[0].data.exe)' is not the exe of $VersionCurrent") }
    if ($rolledBack.Count -ne 1) { $problems.Add("S2: $($rolledBack.Count) superviseRolledBack entries, expected 1") }
    else {
        $d = $rolledBack[0].data
        if ([string]$d.fromVersion -cne $VersionBroken) { $problems.Add("S2: superviseRolledBack fromVersion '$($d.fromVersion)', expected $VersionBroken") }
        if ([string]$d.toVersion -cne $VersionCurrent) { $problems.Add("S2: superviseRolledBack toVersion '$($d.toVersion)', expected $VersionCurrent") }
        if ([int]$d.supervisorPid -ne [int]$S3.Pid) { $problems.Add("S2: superviseRolledBack supervisorPid $($d.supervisorPid), expected the new supervisor $($S3.Pid)") }
    }
    if ($rollback.Count -eq 1 -and $rejected.Count -eq 1 -and $repointed.Count -eq 1 -and $rolledBack.Count -eq 1) {
        $order = @('superviseRollback', 'superviseVersionRejected', 'superviseTaskRepointed', 'superviseRolledBack')
        $positions = @($order | ForEach-Object { $name = $_; for ($k = 0; $k -lt $s2Entries.Count; $k++) { if ($s2Entries[$k].msg -ceq $name) { $k; break } } })
        if ($positions.Count -ne 4 -or $positions[0] -gt $positions[1] -or $positions[1] -gt $positions[2] -or $positions[2] -gt $positions[3]) { $problems.Add('S2: the rollback entries are not in the order rollback, rejected (written before the task is repointed), repointed, rolled back') }
    }
    # The supervisor's own stop: a child that crashed logs none, so in a log without `pid` the stop of S2 may be the one the splitter gave to its last child.
    $stop = $S2.Stop
    if ($null -eq $stop -and $children.Count -ge 1) { $stop = $children[-1].Stop }
    if ($rolledBack.Count -eq 1) { foreach ($problem in (Get-SwitchPathProblems -OldRun $S2 -NewRun $S3 -SwitchEntry $rolledBack[0] -OldStop $stop -Label 'S2')) { $problems.Add($problem) } }
    elseif ($null -eq $stop) { $problems.Add('S2: no stop entry') }
    elseif ([int]$stop.data.exitCode -ne 0) { $problems.Add("S2: stop exitCode $($stop.data.exitCode), expected 0") }

    foreach ($problem in (Get-RunStartProblems -Run $S3 -Version $VersionCurrent -NotBefore $NotBefore -ExpectedArgs @('--supervise'))) { $problems.Add("S3: $problem") }
    foreach ($problem in (Get-FailureSequenceProblems -Run $S3 -ExitCode -1 -MaxDelayMs $MaxDelayMs)) { $problems.Add("S3: $problem") }
    foreach ($problem in (Get-ReadinessProblems -Run $S3)) { $problems.Add("S3: $problem") }
    $c3 = @($S3.Children)
    if ($c3.Count -ne 1) { $problems.Add("S3: $($c3.Count) children, expected 1") }
    elseif (@($c3[0].Entries | Where-Object { $_.msg -ceq 'snapshotPublished' }).Count -lt 1) { $problems.Add('S3: the child never showed the home screen (no snapshotPublished)') }
    foreach ($name in @('superviseRollback', 'superviseVersionRejected', 'superviseRolledBack', 'superviseRollbackFailed')) {
        if (@($S3.SEntries | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("S3: a $name entry (the good version must not roll back)") }
    }
    if (@($S3.SEntries | Where-Object { $_.msg -ceq 'superviseProbationEnded' }).Count -ne 0) { $problems.Add('S3: a superviseProbationEnded entry (no --rollback-to, so no probation)') }
    $refused = ($rolledBack.Count -eq 1 -and (Test-SwitchRefused -SwitchEntry $rolledBack[0]))
    $removed = @(if (-not $refused) { $VersionBroken })
    $skipped = @(if ($refused) { "$VersionBroken|processRunning" })
    foreach ($problem in (Get-CleanupEntryProblems -Run $S3 -Label 'S3' -Current $VersionCurrent -Previous $VersionPrevious -Removed $removed -Skipped $skipped)) { $problems.Add($problem) }
    foreach ($problem in (Get-ClosingProblems -Run $S3 -ExitCode 0)) { $problems.Add("S3: $problem") }
    return $problems.ToArray()
}

function Get-VersionFolderProblems {
    # The names of the version folders in the install root (-Present: every folder name that is a version name) against the ones that must be left.
    param([string[]]$Present, [string[]]$Expected)
    $problems = New-Object System.Collections.Generic.List[string]
    $names = @(@($Present) | Where-Object { $_ -cmatch '^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$' } | Sort-Object)
    foreach ($name in $names) { if (@($Expected) -cnotcontains $name) { $problems.Add("the version folder $name is still in the install root (it should have been deleted)") } }
    foreach ($name in @($Expected)) { if ($names -cnotcontains $name) { $problems.Add("the version folder $name is missing from the install root (it must stay)") } }
    return $problems.ToArray()
}

function Get-LogSnapshot {
    # The log files of a folder as name -> {Length, Sha256}: the size and the SHA-256 of the first bytes. -Prefix is an earlier snapshot: the hash is then over the first
    # Length bytes of the earlier one, so a file that only grew keeps its hash (Get-LogAppendProblems). The files are opened shared: the app keeps its log open.
    param([string]$Dir, [hashtable]$Prefix = @{})
    $snapshot = @{}
    if (-not (Test-Path -LiteralPath $Dir -PathType Container)) { return $snapshot }
    foreach ($file in @(Get-ChildItem -LiteralPath $Dir -File)) {
        $stream = [System.IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite')
        try {
            $length = [int64]$stream.Length
            $take = if ($Prefix.ContainsKey($file.Name)) { [Math]::Min([int64]$Prefix[$file.Name].Length, $length) } else { $length }
            $buffer = New-Object byte[] ([int]$take)
            $read = 0
            while ($read -lt $take) { $got = $stream.Read($buffer, $read, [int]($take - $read)); if ($got -le 0) { break }; $read += $got }
            $sha = [System.Security.Cryptography.SHA256]::Create()
            try { $hash = [System.BitConverter]::ToString($sha.ComputeHash($buffer, 0, $read)).Replace('-', '') } finally { $sha.Dispose() }
            $snapshot[$file.Name] = [pscustomobject]@{ Length = $length; Sha256 = $hash }
        }
        finally { $stream.Dispose() }
    }
    return $snapshot
}

function Get-LogAppendProblems {
    # Ticket 11.12: in the logs of the check's data root only lines are appended. Every file of the earlier snapshot is still there, has not got shorter and starts with the
    # same bytes (the hash of -After is over the length of -Before, see Get-LogSnapshot -Prefix); new files are allowed.
    param([hashtable]$Before, [hashtable]$After)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($name in $Before.Keys) {
        if (-not $After.ContainsKey($name)) { $problems.Add("the log file $name was removed"); continue }
        if ([int64]$After[$name].Length -lt [int64]$Before[$name].Length) { $problems.Add("the log file $name got shorter ($($Before[$name].Length) to $($After[$name].Length) bytes)"); continue }
        if ([string]$After[$name].Sha256 -cne [string]$Before[$name].Sha256) { $problems.Add("the first $($Before[$name].Length) bytes of the log file $name changed (rewritten, not appended)") }
    }
    return $problems.ToArray()
}

function Get-RejectedFileProblems {
    # The list of rejected versions of the check's data root: schema 1 and exactly one entry, the broken version, reason notReady, three failed starts (AD-17, ticket 11.12).
    param([string]$Text, [string]$Version)
    try { $doc = $Text | ConvertFrom-Json } catch { return @("rejected-versions.json is not JSON: $($_.Exception.Message)") }
    $problems = New-Object System.Collections.Generic.List[string]
    if ([int]$doc.schemaVersion -ne 1) { $problems.Add("rejected-versions.json: schemaVersion $($doc.schemaVersion), expected 1") }
    $versions = @($doc.versions)
    if ($versions.Count -ne 1) { $problems.Add("rejected-versions.json: $($versions.Count) entries, expected 1"); return $problems.ToArray() }
    if ([string]$versions[0].version -cne $Version) { $problems.Add("rejected-versions.json: version '$($versions[0].version)', expected $Version") }
    if ([string]$versions[0].reason -cne 'notReady') { $problems.Add("rejected-versions.json: reason '$($versions[0].reason)', expected notReady") }
    if ([int]$versions[0].failedStarts -ne 3) { $problems.Add("rejected-versions.json: failedStarts $($versions[0].failedStarts), expected 3") }
    return $problems.ToArray()
}

function Get-LevelProblems {
    # `warn` and `error` entries of a run whose message is not in the list of the run. -AllowFailedState (run A, ticket 11.4) also lets the one warn that
    # entering Failed leaves through: appStateChanged whose data.to is `failed` (Test-FailedStateEntry), never an appStateChanged by its name.
    # Ticket 11.23 (DW-351): the warn of the update check that carries a GitHub rate limit is let through in every run (Test-UpdateCheckRateLimitEntry).
    param([object]$Run, [string[]]$Allowed, [switch]$AllowFailedState)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($entry in @(Get-WarnErrorEntries -Run $Run)) {
        if ($AllowFailedState -and (Test-FailedStateEntry -Entry $entry)) { continue }
        if (Test-UpdateCheckRateLimitEntry -Entry $entry) { continue }
        if ($Allowed -cnotcontains [string]$entry.msg) { $problems.Add("$($entry.level) entry '$($entry.msg)' is not on the list of the run") }
    }
    return $problems.ToArray()
}

function Get-WarnErrorEntries {
    # Every `warn` and `error` entry of a run: the supervisor's own, those of its children and those of the `--apply-version` runs.
    param([object]$Run)
    $entries = @($Run.SEntries) + @($Run.Children | ForEach-Object { $_.Entries })
    if ($null -ne $Run.PSObject.Properties['ApplyVersionEntries']) { $entries = $entries + @($Run.ApplyVersionEntries) }
    return @($entries | Where-Object { @('warn', 'error') -contains [string]$_.level })
}

function Test-UpdateCheckRateLimitEntry {
    # Ticket 11.23 (DW-351): `warn updateCheckFailed` {reason: httpStatus, status: 403 or 429}. The child of the check keeps `update.repo` of the sample config, so it asks
    # api.github.com without a token, and GitHub answers a busy address with 403 (rate limit) or 429. This check does not test the updater (check-update.ps1 does), so that
    # answer is not a problem of the supervisor; every other failure of the update check (another reason, another status, no status, another level) still is.
    param([object]$Entry)
    if ([string]$Entry.level -cne 'warn' -or [string]$Entry.msg -cne 'updateCheckFailed') { return $false }
    if ([string]$Entry.data.reason -cne 'httpStatus') { return $false }
    $status = 0
    if (-not [int]::TryParse([string]$Entry.data.status, [ref]$status)) { return $false }
    return ($status -eq 403 -or $status -eq 429)
}

function Get-LevelCounts {
    # What step 11 checked in one run: the `warn`/`error` entries it compared with the list, and how many of them the rate-limit exception let through.
    param([object]$Run)
    $entries = @(Get-WarnErrorEntries -Run $Run)
    return [pscustomobject]@{ Checked = $entries.Count; Excepted = @($entries | Where-Object { Test-UpdateCheckRateLimitEntry -Entry $_ }).Count }
}

function Get-CheckedStepStatus {
    # Ticket 11.23 (P2): the status of a step by what it checked. A step that found a problem is `fail`; a step that checked no object at all is `couldNotRun`, never `pass`.
    param([int]$Checked, [int]$Problems)
    if ($Problems -gt 0) { return 'fail' }
    if ($Checked -eq 0) { return 'couldNotRun' }
    return 'pass'
}

function Get-RestoredReadyChildPid {
    # Ticket 11.23 (DW-323): the end of the wait of runs W and L. The shell of a failing child never says `ready`, so the child logs no `snapshotPublished` (the home screen
    # marker); the state of the supervisor outlives it. The wait is over when the broken file is back (-RestoredAt, the time the check restored it; $null while it is not)
    # and S logged `superviseChildReady` for a child whose `superviseChildStarted` is later than that time: that child found the document, said `ready` and got the
    # snapshot. Returns the pid of that child, or 0. A ready child that started before the restore does not count.
    param([object[]]$SEntries, [object]$RestoredAt)
    if ($null -eq $RestoredAt) { return 0 }
    $started = @($SEntries | Where-Object { $_.msg -ceq 'superviseChildStarted' })
    foreach ($ready in @($SEntries | Where-Object { $_.msg -ceq 'superviseChildReady' })) {
        $start = @($started | Where-Object { [int]$_.data.pid -eq [int]$ready.data.pid }) | Select-Object -First 1
        if ($null -eq $start) { continue }
        if ((ConvertTo-UtcOffset $start.ts) -gt [DateTimeOffset]$RestoredAt) { return [int]$ready.data.pid }
    }
    return 0
}

function Get-FolderManifest {
    # Ticket 11.23 (P3): a manifest instead of the bytes for a folder that is too big to read (the profiles of the user: gigabytes, over twelve thousand files). One hash over
    # the relative name, the length and the write time of every file. The check only reads the folder (robocopy of the copy of the profile), so a change of any of these is the proof.
    # `absent` for no folder.
    param([string]$Folder)
    if (-not (Test-Path -LiteralPath $Folder -PathType Container)) { return [pscustomobject]@{ Present = $false; Files = 0; Hash = 'absent' } }
    $prefix = (Resolve-Path -LiteralPath $Folder).ProviderPath.TrimEnd('\') + '\'
    $rows = New-Object System.Collections.Generic.List[string]
    foreach ($file in @(Get-ChildItem -LiteralPath $Folder -Recurse -File -Force -ErrorAction SilentlyContinue)) {
        $rows.Add(('{0}|{1}|{2}' -f $file.FullName.Substring($prefix.Length).ToLowerInvariant(), $file.Length, $file.LastWriteTimeUtc.Ticks))
    }
    $rows.Sort([StringComparer]::Ordinal)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { $hash = ([System.BitConverter]::ToString($sha.ComputeHash($utf8.GetBytes(($rows.ToArray() -join "`n"))))).Replace('-', '') } finally { $sha.Dispose() }
    return [pscustomobject]@{ Present = $true; Files = $rows.Count; Hash = $hash }
}

function Get-ManifestProblems {
    # The manifest of a folder before and after the run (Get-FolderManifest): the same files with the same lengths and write times.
    param([object]$Before, [object]$After, [string]$Name)
    if ($Before.Present -and -not $After.Present) { return @("$Name was there before the run and is gone after it") }
    if (-not $Before.Present -and $After.Present) { return @("$Name was not there before the run and exists after it") }
    if ($Before.Hash -cne $After.Hash) { return @("the manifest of $Name changed during the run ($($Before.Files) files before, $($After.Files) after)") }
    return @()
}

function Get-SamplingProblems {
    # Samples of the process list (every 250 ms during run K): at most one child of the supervisor, the stand-in alive and the only one.
    param([object[]]$Samples)
    $problems = New-Object System.Collections.Generic.List[string]
    $two = @($Samples | Where-Object { [int]$_.Children -gt 1 })
    if ($two.Count -gt 0) { $problems.Add("$($two.Count) samples with two children of the supervisor at once (max $(($two | ForEach-Object { $_.Children } | Measure-Object -Maximum).Maximum))") }
    $dead = @($Samples | Where-Object { -not $_.PAlive })
    if ($dead.Count -gt 0) { $problems.Add("$($dead.Count) samples in which the stand-in process was not alive") }
    $odd = @($Samples | Where-Object { [int]$_.StandIns -ne 1 })
    if ($odd.Count -gt 0) { $problems.Add("$($odd.Count) samples with $(($odd | ForEach-Object { $_.StandIns } | Select-Object -First 1)) stand-in processes, expected exactly 1") }
    return $problems.ToArray()
}

function Get-LogGrowthProblems {
    # Run I: the log of the data root has the same files with the same sizes after the run (name -> length hashtables).
    param([hashtable]$Before, [hashtable]$After)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($name in $After.Keys) {
        if (-not $Before.ContainsKey($name)) { $problems.Add("a new log file $name") }
        elseif ([int64]$After[$name] -ne [int64]$Before[$name]) { $problems.Add("$name grew from $($Before[$name]) to $($After[$name]) bytes") }
    }
    return $problems.ToArray()
}

function Get-DialogProblems {
    # Pids that owned a dialog window (#32770) while a failing child ran, against the pids of the children.
    param([int[]]$DialogOwners, [int[]]$ChildPids)
    $hit = @($DialogOwners | Where-Object { $ChildPids -contains $_ } | Select-Object -Unique)
    if ($hit.Count -gt 0) { return @("a dialog window (#32770) of pid $($hit -join ', ') existed: a child showed a modal dialog") }
    return @()
}

# PowerShell passes $null to a string parameter of a .NET method as '', so FindWindowExW would match only windows with an EMPTY title: [NullString]::Value is the real null (11.4).
function Get-DialogOwnerPids {
    # The pids that own a top-level dialog window (class #32770) at this moment.
    $owners = New-Object System.Collections.Generic.List[int]
    $handle = [IntPtr]::Zero
    while ($true) {
        $handle = [SuperviseCheck.Native]::FindWindowExW([IntPtr]::Zero, $handle, '#32770', [NullString]::Value)
        if ($handle -eq [IntPtr]::Zero) { break }
        [uint32]$windowPid = 0
        [void][SuperviseCheck.Native]::GetWindowThreadProcessId($handle, [ref]$windowPid)
        $owners.Add([int]$windowPid)
    }
    return $owners.ToArray()
}

function Test-WindowOfPid {
    # Whether a top-level window of the class is owned by the pid.
    param([string]$WindowClass, [int]$ProcessId)
    $handle = [IntPtr]::Zero
    while ($true) {
        $handle = [SuperviseCheck.Native]::FindWindowExW([IntPtr]::Zero, $handle, $WindowClass, [NullString]::Value)
        if ($handle -eq [IntPtr]::Zero) { return $false }
        [uint32]$windowPid = 0
        [void][SuperviseCheck.Native]::GetWindowThreadProcessId($handle, [ref]$windowPid)
        if ([int]$windowPid -eq $ProcessId) { return $true }
    }
}

function Get-SuperviseStepReason {
    # AD-22: the reason code of the texts of a step that is not applicable, by the start of each text; the code of the first text that has one, else '' (no reason).
    # The texts are the ones of Get-SlowRunNotApplicableReasons, Get-NotApplicableReasons and the branches of steps 12 and 14, so a changed text there gives no reason here,
    # never another one. A text that has the Edge row in Get-StopReason of the module (`Edge is not installed`: no-hardware:edge, ticket 6.23) takes the reason of that row; the rows of
    # other checks give none here (review of 6.23), so a new row of the module does not change the steps of this check. The texts
    # that no code owns (`the profile could not be copied: ...`, `no pageHello within 60 s ...`, `not requested (-Netflix)`, `step 12 did not run ...`) give none.
    param([string[]]$Reasons = @())
    foreach ($text in @($Reasons)) {
        if ($text -cmatch '^port [0-9]+ is busy') { return 'busy' }
        if ($text.StartsWith('no profiles\netflix in the data of the user', [StringComparison]::Ordinal)) { return 'no-profile' }
        if ($text.StartsWith('Netflix shows its screen limit', [StringComparison]::Ordinal)) { return 'limit' }
        $stop = Get-StopReason -Text $text
        if ($stop.Reason -ceq 'no-hardware:edge') { return $stop.Reason }
    }
    return ''
}

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> PASS, FAIL, NOT-APPLICABLE or COULD-NOT-RUN of a step that ended. -Reasons: step -> reason code of such a step ('' = none); only NOT-APPLICABLE and
    # COULD-NOT-RUN take one. -Begun: the steps that began. -NotApplicable: the steps that do not apply to this run (12 and 14 without -Netflix).
    # A step in -Results has that result; NOT-APPLICABLE or COULD-NOT-RUN with no reason code is FAIL. A step in -Begun with no result is FAIL (the run stopped in it).
    # A step in -NotApplicable is NOT-APPLICABLE not-selected. Any other step has the result that goes with -Reason (Get-StepReasonResult), and FAIL when there is no -Reason.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.Dictionary[string,string]]$Reasons = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [string[]]$NotApplicable = @(),
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Results -and $Results.ContainsKey($id)) {
            $result[$id] = $Results[$id]
            if (($result[$id] -ceq 'NOT-APPLICABLE' -or $result[$id] -ceq 'COULD-NOT-RUN') -and $null -ne $Reasons -and $Reasons.ContainsKey($id)) { $why[$id] = $Reasons[$id] }
            if (($result[$id] -ceq 'NOT-APPLICABLE' -or $result[$id] -ceq 'COULD-NOT-RUN') -and $why[$id].Length -eq 0) { $result[$id] = 'FAIL' }
            # One result for each reason (ticket 6.23, AD-22): a step that is not applicable because the port is busy or the profile or the limit is missing is COULD-NOT-RUN with
            # that reason; no-hardware:edge is NOT-APPLICABLE. The result of the table replaces the one that the call of Save-StepResult gave.
            elseif (($result[$id] -ceq 'NOT-APPLICABLE' -or $result[$id] -ceq 'COULD-NOT-RUN') -and (Get-StepReasonResult -Reason $why[$id]).Length -gt 0) { $result[$id] = Get-StepReasonResult -Reason $why[$id] }
        }
        elseif ($null -ne $Begun -and $Begun.Contains($id)) { $result[$id] = 'FAIL' }
        elseif ($NotApplicable -ccontains $id) { $result[$id] = 'NOT-APPLICABLE'; $why[$id] = 'not-selected' }
        elseif ($Reason.Length -gt 0) { $result[$id] = 'COULD-NOT-RUN'; $why[$id] = $Reason }
        else { $result[$id] = 'FAIL' }
    }
    Write-StepResult -Id '0' -Result $result['0'] -Reason $why['0'] -Ledger $Ledger
    Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger
    Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger
    Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger
    Write-StepResult -Id '4' -Result $result['4'] -Reason $why['4'] -Ledger $Ledger
    Write-StepResult -Id '5' -Result $result['5'] -Reason $why['5'] -Ledger $Ledger
    Write-StepResult -Id '6' -Result $result['6'] -Reason $why['6'] -Ledger $Ledger
    Write-StepResult -Id '7' -Result $result['7'] -Reason $why['7'] -Ledger $Ledger
    Write-StepResult -Id '8' -Result $result['8'] -Reason $why['8'] -Ledger $Ledger
    Write-StepResult -Id '9' -Result $result['9'] -Reason $why['9'] -Ledger $Ledger
    Write-StepResult -Id '10' -Result $result['10'] -Reason $why['10'] -Ledger $Ledger
    Write-StepResult -Id '11' -Result $result['11'] -Reason $why['11'] -Ledger $Ledger
    Write-StepResult -Id '12' -Result $result['12'] -Reason $why['12'] -Ledger $Ledger
    Write-StepResult -Id '13' -Result $result['13'] -Reason $why['13'] -Ledger $Ledger
    Write-StepResult -Id '14' -Result $result['14'] -Reason $why['14'] -Ledger $Ledger
    Write-StepResult -Id '15' -Result $result['15'] -Reason $why['15'] -Ledger $Ledger
    Write-StepResult -Id '16' -Result $result['16'] -Reason $why['16'] -Ledger $Ledger
}

# --- Self-test ---

function Invoke-SelfTest {
    $failed = New-Object System.Collections.Generic.List[string]
    $script:caseNo = 0
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        $script:caseNo++
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger; $failed.Add($Name) }
    }
    function Assert-One {
        param([string]$Name, [object[]]$Problems, [string]$Needle)
        Assert-Case $Name ($Problems.Count -eq 1 -and $Problems[0] -like "*$Needle*") "got $($Problems.Count): $($Problems -join ' | ')"
    }

    $fixture = Join-Path $PSScriptRoot 'fixtures\check-supervise.fixture.jsonl'
    $version = '0.0.0-selftest'
    $before = [DateTimeOffset]::Parse('2026-11-25T11:00:00Z')
    $lines = [string[]]@(Get-Content -LiteralPath $fixture -Encoding UTF8 | Where-Object { $_.Trim().Length -gt 0 })

    function Get-Runs { param([string[]]$Lines) return @(Split-SupervisorRuns -Entries (ConvertTo-Entries $Lines)) }
    function Score-K { param([string[]]$Lines, [DateTimeOffset]$NotBefore = $before) $runs = Get-Runs $Lines; return @(Get-RestartRunProblems -Run $runs[0] -Version $version -NotBefore $NotBefore -AppId $NativeAppId -MaxDelayMs $MaxDelayMs) }
    function Score-W { param([string[]]$Lines) $runs = Get-Runs $Lines; return @(Get-ShellFailureRunProblems -Run $runs[1] -Version $version -NotBefore $before -MaxDelayMs $MaxDelayMs) }
    function Score-U { param([string[]]$Lines) $runs = Get-Runs $Lines; return @(Get-RejectedRunProblems -Run $runs[2] -Version $version -NotBefore $before) }
    # Run N (the Netflix tile, browser host): the first child's `appWindowAttached` and all entries of the second child go to the scoring of step 11.
    function Score-R { param([string[]]$Lines) $runs = Get-Runs $Lines; return @(Get-WebViewFailureRunProblems -Run $runs[4] -Version $version -NotBefore $before -MaxDelayMs $MaxDelayMs) }
    function Score-A { param([string[]]$Lines) $runs = Get-Runs $Lines; return @(Get-ProcessDeathRunProblems -Run $runs[5] -Version $version -NotBefore $before -AppId $NativeAppId -MaxDelayMs $MaxDelayMs) }
    function Score-L { param([string[]]$Lines) $runs = Get-Runs $Lines; return @(Get-ShellFailureRunProblems -Run $runs[6] -Version $version -NotBefore $before -MaxDelayMs $MaxDelayMs -DocumentMissing) }
    function Score-F { param([string[]]$Lines) $runs = Get-Runs $Lines; return @(Get-AdoptionWindowRunProblems -Run $runs[7] -AppId $SlowAppId -EdgeRootPid 17100) }
    function Score-H { param([string[]]$Lines) $r = Get-Runs $Lines; return @(Get-HandoffRunProblems -OldRun $r[8] -NewRun $r[9] -VersionFrom '0.0.0-selftest' -VersionTo '0.0.1-selftest' -AppId $NativeAppId -NotBefore $before -MaxDelayMs $MaxDelayMs) }
    function Score-X { param([string[]]$Lines) $r = Get-Runs $Lines; return @(Get-RollbackRunProblems -S1 $r[10] -S2 $r[11] -S3 $r[12] -VersionOld '0.0.0-check.1' -VersionPrevious '0.0.0-selftest' -VersionCurrent '0.0.1-selftest' -VersionBroken '0.0.2-selftest' -CrashExitCode $CrashExitCode -NotBefore $before -MaxDelayMs $MaxDelayMs) }
    function Score-N {
        param([string[]]$Lines)
        $run = (Get-Runs $Lines)[3]
        $first = @($run.Children[0].Entries | Where-Object { $_.msg -ceq 'appWindowAttached' -and [string]$_.data.appId -ceq $NetflixAppId })[0]
        return @(Get-BrowserAdoptionProblems -First $first -Entries $run.Children[1].Entries -AppId $NetflixAppId)
    }
    function Drop { param([string[]]$Lines, [string]$Needle) return [string[]]@($Lines | Where-Object { $_ -notlike "*$Needle*" }) }
    function MutateLine {
        # Replaces $Old by $New in the lines that contain $Match (one line of the fixture, found by its timestamp or message).
        param([string[]]$Lines, [string]$Match, [string]$Old, [string]$New)
        $hit = @($Lines | Where-Object { $_.Contains($Match) -and $_.Contains($Old) })
        if ($hit.Count -lt 1) { throw "mutation anchor not found: $Match / $Old" }
        return [string[]]@($Lines | ForEach-Object { if ($_.Contains($Match) -and $_.Contains($Old)) { $_.Replace($Old, $New) } else { $_ } })
    }
    function InsertAfter {
        param([string[]]$Lines, [string]$Match, [string]$Line)
        $out = New-Object System.Collections.Generic.List[string]
        $done = $false
        foreach ($l in $Lines) { $out.Add($l); if (-not $done -and $l.Contains($Match)) { $out.Add($Line); $done = $true } }
        if (-not $done) { throw "insert anchor not found: $Match" }
        return $out.ToArray()
    }
    function Assert-Has {
        param([string]$Name, [object[]]$Problems, [string]$Needle)
        Assert-Case $Name (@($Problems | Where-Object { $_ -like "*$Needle*" }).Count -ge 1) "got $($Problems.Count): $($Problems -join ' | ')"
    }

    $runs = Get-Runs $lines
    # The fixture: runs 0 to 12 (13:00 and 13:10 are H and X with the breakaway), then H (13:30) and X (13:40) again on the path of a refused breakaway (backlog-52).
    $agreedRuns = Get-Runs ([string[]]@($lines | Where-Object { $_ -notlike '*"ts":"2026-11-25T13:30:*' -and $_ -notlike '*"ts":"2026-11-25T13:40:*' }))
    Assert-Case 'fixture: thirteen runs, 4 + 3 + 1 + 2 + 3 + 2 + 3 + 2 + 1 + 1 + 1 + 3 + 1 children' ($agreedRuns.Count -eq 13 -and $runs[10].Children.Count -eq 1 -and $runs[11].Children.Count -eq 3 -and $runs[12].Children.Count -eq 1 -and $runs[8].Children.Count -eq 1 -and $runs[9].Children.Count -eq 1 -and $runs[7].Children.Count -eq 2 -and $runs[0].Children.Count -eq 4 -and $runs[1].Children.Count -eq 3 -and $runs[2].Children.Count -eq 1 -and $runs[3].Children.Count -eq 2 -and $runs[4].Children.Count -eq 3 -and $runs[5].Children.Count -eq 2 -and $runs[6].Children.Count -eq 3) "runs $($agreedRuns.Count)"
    Assert-Case 'fixture: five more runs on the path of a refused breakaway, 1 + 1 + 1 + 3 + 1 children' ($runs.Count -eq 18 -and $runs[13].Children.Count -eq 1 -and $runs[14].Children.Count -eq 1 -and $runs[15].Children.Count -eq 1 -and $runs[16].Children.Count -eq 3 -and $runs[17].Children.Count -eq 1) "runs $($runs.Count)"
    Assert-Case 'fixture: the supervisor stops are its own' ($null -ne $runs[0].Stop -and $null -ne $runs[1].Stop -and $null -ne $runs[2].Stop -and $null -ne $runs[3].Stop -and $null -ne $runs[4].Stop -and $null -ne $runs[5].Stop -and $null -ne $runs[6].Stop -and $null -ne $runs[7].Stop -and $null -ne $runs[8].Stop -and $null -ne $runs[9].Stop -and $null -ne $runs[10].Stop -and $null -ne $runs[12].Stop -and $null -eq $runs[0].Children[0].Stop -and $null -ne $runs[0].Children[3].Stop)
    Assert-Case 'run K fixture has no problems' ((Score-K $lines).Count -eq 0) ((Score-K $lines) -join ' | ')
    Assert-Case 'run W fixture has no problems' ((Score-W $lines).Count -eq 0) ((Score-W $lines) -join ' | ')
    Assert-Case 'run U fixture has no problems' ((Score-U $lines).Count -eq 0) ((Score-U $lines) -join ' | ')
    Assert-Case 'run R fixture has no problems' ((Score-R $lines).Count -eq 0) ((Score-R $lines) -join ' | ')
    Assert-Case 'run A fixture has no problems' ((Score-A $lines).Count -eq 0) ((Score-A $lines) -join ' | ')
    Assert-Case 'run L fixture has no problems' ((Score-L $lines).Count -eq 0) ((Score-L $lines) -join ' | ')
    Assert-Case 'run F fixture has no problems' ((Score-F $lines).Count -eq 0) ((Score-F $lines) -join ' | ')
    Assert-Case 'run H fixture (the handoff of 11.11) has no problems' ((Score-H $lines).Count -eq 0) ((Score-H $lines) -join ' | ')
    Assert-Case 'run X fixture (the rollback of 11.12) has no problems' ((Score-X $lines).Count -eq 0) ((Score-X $lines) -join ' | ')

    # Run K, one problem each.
    Assert-One 'K: a ready child that failed waits longer than 1000 ms' (Score-K (MutateLine $lines '12:00:30.000Z' '"restartInMs":1000' '"restartInMs":2000')) 'restartInMs 2000, expected 1000'
    Assert-Has 'K: restartInMs above the ceiling' (Score-K (MutateLine $lines '12:00:40.000Z' '"restartInMs":1000' '"restartInMs":40000')) 'above the ceiling'
    Assert-One 'K: a wrong attempt' (Score-K (MutateLine $lines '12:00:30.000Z' '"attempt":1' '"attempt":5')) 'attempt 5, expected 1'
    Assert-One 'K: the child exit code is not -1' (Score-K (MutateLine $lines '12:00:20.000Z' '"exitCode":-1' '"exitCode":1')) 'exitCode 1, expected -1'
    Assert-Has 'K: no snapshotPublished after a restart' (Score-K (Drop $lines '12:00:23.000Z')) 'child 2 (pid 7002): no snapshotPublished'
    Assert-One 'K: the restarted child launched the app again' (Score-K (InsertAfter $lines '12:00:23.000Z' '{"ts":"2026-11-25T12:00:23.100Z","level":"info","src":"native","msg":"appLaunch","data":{"appId":"x","pid":1}}')) 'appLaunch'
    Assert-One 'K: not adopted after a restart' (Score-K (MutateLine $lines '12:00:23.500Z' '"adopted":true' '"adopted":false')) 'adopted'
    Assert-One 'K: another window after a restart' (Score-K (MutateLine $lines '12:00:23.500Z' '"hwnd":1311222' '"hwnd":999')) 'adopted window'
    Assert-One 'K: another process after a restart' (Score-K (MutateLine $lines '12:00:34.500Z' '"rootPid":7777' '"rootPid":7778')) 'adopted rootPid'
    Assert-One 'K: a restart before the backoff passed' (Score-K (MutateLine $lines '12:00:32.100Z' '12:00:32.100Z' '12:00:30.500Z')) 'restartInMs was 1000'
    Assert-Has 'K: a failure after the intended end' (Score-K (InsertAfter $lines '12:01:00.100Z' '{"ts":"2026-11-25T12:01:00.200Z","level":"warn","src":"supervise","msg":"supervisorChildExited","data":{"pid":7004,"exitCode":-1,"restartInMs":1000,"attempt":1}}')) 'after the intended end'
    Assert-One 'K: older than the check' (Score-K $lines -NotBefore ([DateTimeOffset]::Parse('2026-11-25T13:00:00Z'))) 'older than this check'
    Assert-One 'K: the last child did not exit 0' (Score-K (MutateLine $lines '12:01:00.000Z' '"exitCode":0' '"exitCode":9')) 'stop exitCode 9'
    Assert-One 'K: a warn that is not on the list' @(Get-LevelProblems -Run ((Get-Runs (MutateLine $lines 'mutexAbandoned' '"msg":"mutexAbandoned"' '"msg":"somethingOdd"'))[0]) -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')) 'somethingOdd'
    Assert-Case 'K: the list of warnings passes the fixture' (@(Get-LevelProblems -Run $runs[0] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')).Count -eq 0)

    # Run W and run U.
    Assert-One 'W: no webView2StartFailed in a failing child' (Score-W (Drop $lines '12:05:03.000Z')) 'webView2StartFailed'
    Assert-One 'W: the failing child was not supervised' (Score-W (MutateLine $lines '12:05:03.000Z' '"supervised":true' '"supervised":false')) 'supervised'
    Assert-One 'W: a failing child lived too long' (Score-W (MutateLine $lines '12:05:03.100Z' '12:05:03.100Z' '12:05:40.100Z')) 'within 15 s'
    Assert-Has 'W: no home screen at the end' (Score-W (Drop $lines '12:05:12.000Z')) 'no snapshotPublished'
    Assert-One 'W: the exit code of a failing child' (Score-W (MutateLine $lines '12:05:03.100Z' '"exitCode":5' '"exitCode":1')) 'stop exitCode 1, expected 5'
    Assert-Has 'U: a restart after exit 3' (Score-U (MutateLine $lines '12:10:00.650Z' '"msg":"superviseChildExited"' '"msg":"supervisorChildExited"')) 'supervisorChildExited'
    Assert-One 'U: no instanceRejected' (Score-U (Drop $lines 'instanceRejected')) 'instanceRejected'
    Assert-One 'U: no mutexUnavailable' (Score-U (Drop $lines 'mutexUnavailable')) 'mutexUnavailable'
    Assert-Case 'U: the list of warnings passes the fixture' (@(Get-LevelProblems -Run $runs[2] -Allowed @('mutexUnavailable', 'instanceRejected')).Count -eq 0)

    # Run N: the browser host adopts after a restart (step 11). It logs `appAdopted`, never `appWindowAttached` with `adopted: true`.
    Assert-Case 'run N fixture has no problems' ((Score-N $lines).Count -eq 0) ((Score-N $lines) -join ' | ')
    Assert-Case 'N: the fixture shape (one failure, a clean end) passes the shared scorers' ((@(Get-FailureSequenceProblems -Run $runs[3] -ExitCode -1 -MaxDelayMs $MaxDelayMs).Count + @(Get-ClosingProblems -Run $runs[3] -ExitCode 0).Count) -eq 0) ((@(Get-FailureSequenceProblems -Run $runs[3] -ExitCode -1 -MaxDelayMs $MaxDelayMs) + @(Get-ClosingProblems -Run $runs[3] -ExitCode 0)) -join ' | ')
    Assert-One 'N: no appAdopted in the new child' (Score-N (Drop $lines '"msg":"appAdopted"')) 'no appAdopted'
    Assert-One 'N: the native wording (appWindowAttached adopted true) is not accepted' (Score-N (MutateLine $lines '12:15:23.400Z' '"msg":"appAdopted","data":{"appId":"supervise-check-netflix","rootPid":16708,"hwnd":16450018,"class":"Chrome_WidgetWin_1"}' '"msg":"appWindowAttached","data":{"appId":"supervise-check-netflix","hwnd":16450018,"class":"Chrome_WidgetWin_1","rootPid":16708,"adopted":true}')) 'no appAdopted'
    Assert-One 'N: another window after a restart' (Score-N (MutateLine $lines '12:15:23.400Z' '"hwnd":16450018' '"hwnd":999')) 'adopted window'
    Assert-One 'N: another process after a restart' (Score-N (MutateLine $lines '12:15:23.400Z' '"rootPid":16708' '"rootPid":16709')) 'adopted rootPid'
    Assert-One 'N: the probe found nothing to adopt' (Score-N (MutateLine $lines '12:15:23.450Z' '"outcome":"adopted"' '"outcome":"noWindow"')) "outcome 'noWindow'"
    Assert-One 'N: no probeExisting' (Score-N (Drop $lines '"msg":"probeExisting"')) 'no probeExisting'
    Assert-One 'N: no adoptionProbed' (Score-N (Drop $lines '"msg":"adoptionProbed"')) 'no adoptionProbed'
    Assert-One 'N: an adoptionProbed of another app does not count' (Score-N (MutateLine $lines '"msg":"adoptionProbed"' '"appId":"supervise-check-netflix"' '"appId":"other"')) 'no adoptionProbed'
    Assert-One 'N: the first child has no appWindowAttached to compare with' (Score-N (Drop $lines '12:15:09.000Z')) 'no appWindowAttached'
    Assert-One 'N: appAdopted without hwnd and rootPid' (Score-N (MutateLine $lines '12:15:23.400Z' '"rootPid":16708,"hwnd":16450018,' '')) 'no hwnd or rootPid'
    Assert-One 'N: the restarted child launched the browser again' (Score-N (InsertAfter $lines '12:15:23.000Z' '{"ts":"2026-11-25T12:15:23.100Z","level":"info","src":"browser","msg":"appLaunch","data":{"appId":"supervise-check-netflix","pid":1}}')) 'appLaunch'
    # Run F (ticket 11.5): the adoption window with a slow start page.
    Assert-Has 'F: a warn backTimeout in the window' (Score-F (MutateLine $lines '12:50:29.900Z' '"level":"info"' '"level":"warn"')) 'backTimeout'
    Assert-Has 'F: a backTimeout without the adoption reason' (Score-F (MutateLine $lines '12:50:29.900Z' ',"reason":"adoptionPending"' '')) 'backTimeout'
    Assert-Has 'F: no backTimeout' (Score-F (Drop $lines '"msg":"backTimeout"')) 'exactly one backTimeout'
    Assert-Has 'F: a dropped Back on warn' (Score-F (MutateLine $lines '12:50:29.800Z' '"level":"info"' '"level":"warn"')) 'pageBackDropped'
    Assert-Has 'F: a drop without a result' (Score-F (MutateLine $lines '12:50:29.800Z' '"result":"noRuntime",' '')) 'no result'
    Assert-Has 'F: a drop of a live page with the adoption reason' (Score-F (MutateLine $lines '12:50:29.800Z' '"result":"noRuntime"' '"result":"version"')) 'live page'
    Assert-Has 'F: the window ran out' (Score-F (InsertAfter $lines '12:50:29.900Z' '{"ts":"2026-11-25T12:50:30.000Z","level":"warn","src":"orchestrator","msg":"adoptionWindowExpired","data":{"appId":"supervise-check-web"}}')) 'adoptionWindowExpired'
    Assert-Has 'F: the tile never took OK' (Score-F (Drop $lines '12:50:29.100Z')) 'never took OK'
    Assert-Has 'F: the document was not foreign' (Score-F (MutateLine $lines '12:50:28.700Z' '"result":"foreign","action":"navigate","origin":"about:"' '"result":"unhandled","action":"ready"')) 'second child: expected one adoptionProbed {foreign, navigate'
    Assert-Has 'F: no navigation back' (Score-F (Drop $lines '12:50:36.700Z')) 'second child: expected one pageNavigated'
    Assert-Has 'F: a reload of the document' (Score-F (InsertAfter $lines '12:50:36.700Z' '{"ts":"2026-11-25T12:50:36.720Z","level":"info","src":"browser","msg":"pageReloaded","data":{"appId":"supervise-check-web","trigger":"adoption"}}')) 'pageReloaded'
    Assert-Has 'F: the second child launched the browser again' (Score-F (InsertAfter $lines '12:50:28.000Z' '{"ts":"2026-11-25T12:50:28.100Z","level":"info","src":"browser","msg":"appLaunch","data":{"appId":"supervise-check-web","pid":1}}')) 'appLaunch'
    Assert-Has 'F: another process adopted' (Score-F (MutateLine $lines '12:50:28.400Z' '"rootPid":17100' '"rootPid":17101')) 'adopted rootPid'
    Assert-Has 'F: no pageSessionReady after the hello' (Score-F (Drop $lines '12:50:36.800Z')) 'second child: no pageSessionReady'
    Assert-Has 'F: a pageSessionReady before the navigation' (Score-F (InsertAfter $lines '12:50:28.000Z' '{"ts":"2026-11-25T12:50:28.050Z","level":"info","src":"browser","msg":"pageSessionReady","data":{"appId":"supervise-check-web"}}')) 'before the adoption'
    Assert-Has 'F: the first child launched the browser' (Score-F (InsertAfter $lines '12:50:03.000Z' '{"ts":"2026-11-25T12:50:03.100Z","level":"info","src":"browser","msg":"appLaunch","data":{"appId":"supervise-check-web","pid":1}}')) 'first child: appLaunch'
    Assert-Has 'F: the first child adopted another browser' (Score-F (MutateLine $lines '12:50:04.000Z' '"rootPid":17100' '"rootPid":17101')) 'first child: adopted rootPid'
    Assert-Has 'F: the first child did not report probeExisting adopted' (Score-F (MutateLine $lines '12:50:04.050Z' '"outcome":"adopted"' '"outcome":"noWindow"')) 'first child: probeExisting'
    Assert-Has 'F: no pageSessionReady in the first child' (Score-F (Drop $lines '12:50:12.700Z')) 'first child: no pageSessionReady'
    Assert-Has 'F: the first child navigated without waiting for the held document' (Score-F (MutateLine $lines '12:50:12.500Z' '12:50:12.500Z' '12:50:06.000Z')) 'first child: pageNavigated came'
    Assert-Has 'F: a navigation entry without ts' (Score-F (MutateLine $lines '12:50:12.500Z' '"ts":"2026-11-25T12:50:12.500Z",' '')) 'first child: adoptionProbed or pageNavigated has no ts'
    Assert-Has 'F: the second child navigated without waiting for the held document' (Score-F (MutateLine $lines '12:50:36.700Z' '12:50:36.700Z' '12:50:30.000Z')) 'second child: pageNavigated came'
    Assert-Has 'F: the first child had a start error' (Score-F (InsertAfter $lines '12:50:03.000Z' '{"ts":"2026-11-25T12:50:03.100Z","level":"warn","src":"browser","msg":"browserStartFailed","data":{"appId":"supervise-check-web","reason":"pageAssetInvalid"}}')) 'first child: browserStartFailed'
    Assert-Has 'F: a navigation error in the second child' (Score-F (InsertAfter $lines '12:50:29.900Z' '{"ts":"2026-11-25T12:50:30.000Z","level":"warn","src":"browser","msg":"pageNavigateFailed","data":{"appId":"supervise-check-web","trigger":"adoption","reason":"net::ERR_NAME_NOT_RESOLVED"}}')) 'second child: pageNavigateFailed'
    Assert-Has 'F: a key in the first child (a backTimeout there)' (Score-F (InsertAfter $lines '12:50:12.700Z' '{"ts":"2026-11-25T12:50:12.800Z","level":"info","src":"orchestrator","msg":"backTimeout","data":{"appId":"supervise-check-web","cmdId":3,"reason":"adoptionPending"}}')) 'first child: 1 backTimeout'
    Assert-Has 'F: the second child adopted another window' (Score-F (MutateLine $lines '12:50:28.400Z' '"hwnd":17200' '"hwnd":17201')) 'second child: adopted window'
    Assert-Has 'F: another browser root than the one of the check' ((Get-AdoptionWindowRunProblems -Run $runs[7] -AppId $SlowAppId -EdgeRootPid 17999)) 'expected the browser of the check'
    Assert-Has 'F: the supervisor did not restart after the kill' (Score-F (MutateLine $lines '12:50:25.000Z' '"attempt":1' '"attempt":2')) 'attempt 1'
    Assert-Case 'F: the list of warnings passes the fixture' (@(Get-LevelProblems -Run $runs[7] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')).Count -eq 0) ((Get-LevelProblems -Run $runs[7] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')) -join ' | ')
    Assert-Case 'F: the free port and the not-applicable reasons are lists' ($SlowPort -ne $NetflixPort -and @(9223, 9224, 9236) -notcontains $SlowPort -and @(Get-SlowRunNotApplicableReasons) -is [array])
    Assert-Case 'N: the list of warnings passes the fixture' (@(Get-LevelProblems -Run $runs[3] -Allowed @('supervisorChildExited', 'appIconMissing')).Count -eq 0)

    # Run R (ticket 11.4, DW-115): a renderer that dies is reloaded, a second death within 60 s and a dead browser process end the child with 11.
    Assert-Has 'R: the first renderer failure exits instead of reloading' (Score-R (MutateLine $lines '12:20:10.000Z' '"action":"reload"' '"action":"exit"')) 'action reload, expected 1'
    Assert-Has 'R: no shellReady after the reload' (Score-R (Drop $lines '12:20:11.200Z')) 'no shellReady after the reload'
    Assert-Has 'R: the supervisor restarted the child after the first failure' (Score-R (InsertAfter $lines '12:20:10.000Z' '{"ts":"2026-11-25T12:20:10.500Z","level":"warn","src":"supervise","msg":"supervisorChildExited","data":{"pid":11001,"exitCode":-1,"restartInMs":1000,"attempt":1}}')) 'supervisorChildExited'
    Assert-Has 'R: the child stops with another code than 11' (Score-R (MutateLine $lines '12:20:14.100Z' '"exitCode":11' '"exitCode":1')) 'stop exitCode 1, expected 11'
    Assert-Has 'R: no snapshotPublished after the restart' (Score-R (Drop $lines '12:20:17.500Z')) 'no snapshotPublished'
    Assert-One 'R: a ready child that failed is attempt one, not a longer sequence' (Score-R (MutateLine $lines '12:20:25.150Z' '"attempt":1' '"attempt":2')) 'attempt 2, expected 1'
    Assert-Has 'R: a dead browser process reloads' (Score-R (MutateLine $lines '12:20:25.000Z' '"action":"exit"' '"action":"reload"')) 'expected exit'
    Assert-Has 'R: another reason of the exit' (Score-R (MutateLine $lines '12:20:14.010Z' 'repeatedFailure' 'somethingElse')) 'shellFailed reason'
    Assert-Has 'R: webViewProcessFailed on info' (Score-R (MutateLine $lines '12:20:10.000Z' '"level":"warn"' '"level":"info"')) 'expected warn'
    Assert-Has 'R: shellFailed on warn' (Score-R (MutateLine $lines '12:20:25.010Z' '"level":"error"' '"level":"warn"')) 'expected error'
    Assert-Has 'R: the browser failure of the wrong kind' (Score-R (MutateLine $lines '12:20:25.000Z' '"kind":"BrowserProcessExited"' '"kind":"RenderProcessExited"')) 'expected BrowserProcessExited'
    Assert-Case 'R: the list of warnings passes the fixture' (@(Get-LevelProblems -Run $runs[4] -Allowed @('webViewProcessFailed', 'shellFailed', 'shellSendFailed', 'supervisorChildExited', 'mutexAbandoned', 'appIconMissing')).Count -eq 0) ((Get-LevelProblems -Run $runs[4] -Allowed @('webViewProcessFailed', 'shellFailed', 'shellSendFailed', 'supervisorChildExited', 'mutexAbandoned', 'appIconMissing')) -join ' | ')
    Assert-Has 'R: webViewProcessFailed is not on the list of run K' @(Get-LevelProblems -Run $runs[4] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')) 'webViewProcessFailed'

    # Run A (ticket 11.4, DW-175, AD-14 "Wejscie w Failed"): the death of the app process is one warn, `to: failed`, found by the field.
    Assert-Has 'A: no warn after the kill' (Score-A (Drop $lines '12:30:20.050Z')) '0 warn appStateChanged entries to failed'
    Assert-Has 'A: two warns after one kill' (Score-A (InsertAfter $lines '12:30:20.050Z' '{"ts":"2026-11-25T12:30:20.060Z","level":"warn","src":"orchestrator","msg":"appStateChanged","data":{"appId":"supervise-check-native","from":"foreground","to":"failed","cause":"ProcessExited"}}')) '2 warn appStateChanged entries to failed'
    Assert-Has 'A: processExited on warn' (Score-A (MutateLine $lines '12:30:20.000Z' '"level":"info"' '"level":"warn"')) 'warn/error entries'
    Assert-Has 'A: appStateChanged on warn to background' (Score-A (MutateLine $lines '12:30:20.050Z' '"to":"failed"' '"to":"background"')) '0 warn appStateChanged entries to failed'
    Assert-Has 'A: appStateChanged to failed on info' (Score-A (MutateLine $lines '12:30:40.050Z' '"level":"warn"' '"level":"info"')) 'child 2'
    Assert-Has 'A: another cause' (Score-A (MutateLine $lines '12:30:20.050Z' '"cause":"ProcessExited"' '"cause":"CommandFailed"')) 'cause'
    Assert-Has 'A: the failure came from another state' (Score-A (MutateLine $lines '12:30:40.050Z' '"from":"background"' '"from":"foreground"')) 'from'
    Assert-Has 'A: a child restart after the stand-in died' (Score-A (InsertAfter $lines '12:30:40.050Z' '{"ts":"2026-11-25T12:30:41.000Z","level":"warn","src":"supervise","msg":"supervisorChildExited","data":{"pid":12002,"exitCode":-1,"restartInMs":2000,"attempt":2}}')) 'supervisorChildExited entries'
    Assert-Has 'A: the second child did not adopt' (Score-A (MutateLine $lines '12:30:29.500Z' '"adopted":true' '"adopted":false')) 'adopted'
    Assert-Has 'A: no processExited of the app' (Score-A (Drop $lines '12:30:20.000Z')) '0 processExited'
    Assert-Has 'A: an extra warn in the window' (Score-A (InsertAfter $lines '12:30:20.050Z' '{"ts":"2026-11-25T12:30:22.000Z","level":"warn","src":"shell","msg":"somethingOdd","data":{}}')) 'expected exactly 1'
    Assert-Case 'A: the list of warnings passes the fixture with the field rule' (@(Get-LevelProblems -Run $runs[5] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing') -AllowFailedState).Count -eq 0) ((Get-LevelProblems -Run $runs[5] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing') -AllowFailedState) -join ' | ')
    Assert-Case 'A: the same list refuses the entering of Failed without the field rule' (@(Get-LevelProblems -Run $runs[5] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')).Count -eq 2)
    Assert-One 'A: an appStateChanged on warn that is not to failed is not on the list' @(Get-LevelProblems -Run ((Get-Runs (MutateLine $lines '12:30:20.050Z' '"to":"failed"' '"to":"background"'))[5]) -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing') -AllowFailedState) 'appStateChanged'
    Assert-Case 'A: exactly two entries to failed in the run' (@(Get-FailedStateCountProblems -Run $runs[5] -Expected 2).Count -eq 0)
    Assert-One 'A: one entry to failed is not two' @(Get-FailedStateCountProblems -Run ((Get-Runs (Drop $lines '12:30:40.050Z'))[5]) -Expected 2) '1 warn appStateChanged'

    # Run L (ticket 11.4, DW-116): the shell document does not load, so each failing child reports it and ends with 5, without a dialog.
    Assert-Has 'L: no navigationFailed in a failing child' (Score-L (Drop $lines '12:40:03.000Z')) '0 navigationFailed'
    Assert-Has 'L: code 11 instead of 5' (Score-L (MutateLine $lines '12:40:03.100Z' '"exitCode":5' '"exitCode":11')) 'stop exitCode 11, expected 5'
    Assert-Has 'L: a snapshot of the failed child' (Score-L (InsertAfter $lines '12:40:03.010Z' '{"ts":"2026-11-25T12:40:03.050Z","level":"info","src":"shell","msg":"snapshotPublished","data":{"rev":1,"shellOsk":false}}')) 'snapshotPublished although'
    Assert-Has 'L: navigationFailed on warn' (Score-L (MutateLine $lines '12:40:03.000Z' '"level":"error"' '"level":"warn"')) 'navigationFailed is level'
    Assert-Has 'L: navigationFailed in the working child' (Score-L (InsertAfter $lines '12:40:12.000Z' '{"ts":"2026-11-25T12:40:12.100Z","level":"error","src":"shell","msg":"navigationFailed","data":{"uri":"https://shell.mediastation.example/index.html"}}')) 'navigationFailed in the child that should work'
    Assert-Has 'L: navigationFailed after the start failure' (Score-L (InsertAfter (Drop $lines '12:40:03.000Z') '12:40:03.010Z' (@($lines | Where-Object { $_.Contains('12:40:03.000Z') })[0]))) 'came after'
    Assert-Case 'L: the list of warnings passes the fixture' (@(Get-LevelProblems -Run $runs[6] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing', 'webView2StartFailed', 'navigationFailed')).Count -eq 0) ((Get-LevelProblems -Run $runs[6] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing', 'webView2StartFailed', 'navigationFailed')) -join ' | ')
    Assert-Has 'L: navigationFailed is not on the list of run W' @(Get-LevelProblems -Run $runs[6] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing', 'webView2StartFailed')) 'navigationFailed'
    Assert-Case 'W: the document rule is off for run W (no navigationFailed needed)' (@(Get-ShellFailureRunProblems -Run $runs[1] -Version $version -NotBefore $before -MaxDelayMs $MaxDelayMs).Count -eq 0)

    # Ticket 11.23 (DW-323): the real log of run L of the baseline (UM760, 2026-11-27: the shell of each failing child logged snapshotPublished about 40 ms before its navigationFailed
    # because the product sent a snapshot to a page that had not said ready). The old wait (the newest child logged snapshotPublished) was true at once on it.
    $baseLines = [string[]]@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures\check-supervise.run-l-baseline.fixture.jsonl') -Encoding UTF8 | Where-Object { $_.Trim().Length -gt 0 })
    $baseVersion = '0.0.0-check.20261127153441'
    function Get-BaseRun { param([string[]]$Lines) return @(Split-SupervisorRuns -Entries (ConvertTo-Entries $Lines))[0] }
    function Test-BaselineWait {
        # The wait of the check before ticket 11.23: the newest child of S logged a snapshotPublished.
        param([object]$Run)
        $newest = @($Run.SEntries | Where-Object { $_.msg -ceq 'superviseChildStarted' })[-1]
        return (@($Run.Children | Where-Object { $_.Pid -eq [int]$newest.data.pid } | ForEach-Object { $_.Entries } | Where-Object { $_.msg -ceq 'snapshotPublished' }).Count -ge 1)
    }
    $baseRun = Get-BaseRun $baseLines
    $firstFailure = [Array]::FindIndex($baseLines, [Predicate[string]]{ param($line) $line.Contains('webView2StartFailed') })
    $baseRunChild1 = Get-BaseRun ([string[]]@($baseLines[0..$firstFailure]))
    $readyOf7108 = '{"ts":"2026-11-27T15:36:34.960Z","level":"info","src":"supervise","msg":"superviseChildReady","data":{"pid":7108}}'
    $readyOf7620 = '{"ts":"2026-11-27T15:36:32.130Z","level":"info","src":"supervise","msg":"superviseChildReady","data":{"pid":7620}}'
    $restoredBetween = [DateTimeOffset]::Parse('2026-11-27T15:36:33Z')
    Assert-Case 'baseline L: the log slice holds three children of one supervisor' ($baseRun.Children.Count -eq 3 -and @($baseRun.SEntries | Where-Object { $_.msg -ceq 'supervisorChildExited' }).Count -eq 3)
    Assert-Case 'baseline L: the old wait is true after the entries of child 1 (it ended the wait 40 ms before the failure)' (Test-BaselineWait $baseRunChild1)
    Assert-Case 'baseline L: the new wait is false after the entries of child 1' ((Get-RestoredReadyChildPid -SEntries $baseRunChild1.SEntries -RestoredAt $null) -eq 0 -and (Get-RestoredReadyChildPid -SEntries $baseRunChild1.SEntries -RestoredAt $restoredBetween) -eq 0)
    Assert-Case 'baseline L: the new wait is false on the whole slice, restored or not (no child reported readiness)' ((Get-RestoredReadyChildPid -SEntries $baseRun.SEntries -RestoredAt $null) -eq 0 -and (Get-RestoredReadyChildPid -SEntries $baseRun.SEntries -RestoredAt $restoredBetween) -eq 0)
    Assert-Has 'baseline L: Get-ShellFailureRunProblems -DocumentMissing reports snapshotPublished although the shell failed' @(Get-ShellFailureRunProblems -Run $baseRun -Version $baseVersion -NotBefore $before -MaxDelayMs $MaxDelayMs -DocumentMissing) 'snapshotPublished although the shell failed'
    $withReady = Get-BaseRun (InsertAfter $baseLines '15:36:34.950Z' $readyOf7108)
    Assert-Case 'new L wait: true once the file is restored and a child that started after it reported readiness' ((Get-RestoredReadyChildPid -SEntries $withReady.SEntries -RestoredAt $restoredBetween) -eq 7108)
    Assert-Case 'new L wait: false while the file is not restored' ((Get-RestoredReadyChildPid -SEntries $withReady.SEntries -RestoredAt $null) -eq 0)
    Assert-Case 'new L wait: false when the child that reported readiness started before the restore' ((Get-RestoredReadyChildPid -SEntries $withReady.SEntries -RestoredAt ([DateTimeOffset]::Parse('2026-11-27T15:36:35Z'))) -eq 0)
    $readyOfEarlier = Get-BaseRun (InsertAfter $baseLines '15:36:32.119Z' $readyOf7620)
    Assert-Case 'new L wait: false for a ready child of before the restore, true only for the later one' ((Get-RestoredReadyChildPid -SEntries $readyOfEarlier.SEntries -RestoredAt $restoredBetween) -eq 0)
    $bothReady = Get-BaseRun (InsertAfter (InsertAfter $baseLines '15:36:32.119Z' $readyOf7620) '15:36:34.950Z' $readyOf7108)
    Assert-Case 'new L wait: the pid of the child after the restore wins over a ready child before it' ((Get-RestoredReadyChildPid -SEntries $bothReady.SEntries -RestoredAt $restoredBetween) -eq 7108)
    Assert-Case 'new L wait: a ready entry without the start of that child counts for nothing' ((Get-RestoredReadyChildPid -SEntries (Get-BaseRun (InsertAfter $baseLines '15:36:34.950Z' $readyOf7108.Replace('7108', '9999'))).SEntries -RestoredAt $restoredBetween) -eq 0)

    # Ticket 11.23 (E2E attempt 1, N1): Windows handed the same pid out twice within one check, and the log of the check keeps every run. Child 19716 was the child of
    # the supervisor 7032 (20:15:18, run K, no browser) and again the new child of the supervisor 15632 of step 12 (20:16:26, adopted the browser); child 1944
    # was the child of 20124 (run W, 20:14:56) and again the child of the supervisor 4480 of step 13 (the handoff to N+1). The lookup returned the first child of that pid,
    # so steps 12 and 13 judged the entries of the wrong child. Real slices of that log (pid-reuse fixture, 4 runs).
    $reuseLines = [string[]]@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures\check-supervise.pid-reuse.fixture.jsonl') -Encoding UTF8 | Where-Object { $_.Trim().Length -gt 0 })
    $reuseRuns = Get-Runs $reuseLines
    Assert-Case 'pid reuse: the log slice holds four supervisor runs' ($reuseRuns.Count -eq 4 -and @($reuseRuns | ForEach-Object { $_.Pid }) -join ',' -ceq '20124,7032,15632,4480') (@($reuseRuns | ForEach-Object { $_.Pid }) -join ',')
    $child19716 = Find-ChildOfPid -Runs $reuseRuns -ChildPid 19716
    Assert-Case 'pid reuse: the child 19716 is the one of the supervisor 15632 (the newest), not of 7032' ($null -ne $child19716 -and @($child19716.Entries | Where-Object { $_.msg -ceq 'pageSessionReady' }).Count -eq 1 -and @($child19716.Entries | Where-Object { $_.msg -ceq 'appAdopted' }).Count -eq 1)
    Assert-Case 'pid reuse: the child 19716 has no appLaunch of the Netflix tile and has the entries that step 12 waits for' (@($child19716.Entries | Where-Object { $_.msg -ceq 'appLaunch' }).Count -eq 0 -and @($child19716.Entries | Where-Object { $_.msg -ceq 'probeExisting' }).Count -eq 1 -and @($child19716.Entries | Where-Object { $_.msg -ceq 'adoptionProbed' }).Count -eq 1)
    $firstNetflix = @((Find-ChildOfPid -Runs $reuseRuns -ChildPid 14416).Entries | Where-Object { $_.msg -ceq 'appWindowAttached' -and [string]$_.data.appId -ceq $NetflixAppId })[0]
    Assert-Case 'pid reuse: step 12 scores the newest child 19716 against the first child 14416 with no problem' ($null -ne $firstNetflix -and @(Get-BrowserAdoptionProblems -First $firstNetflix -Entries $child19716.Entries -AppId $NetflixAppId).Count -eq 0) ((Get-BrowserAdoptionProblems -First $firstNetflix -Entries $child19716.Entries -AppId $NetflixAppId) -join ' | ')
    $oldChild19716 = @($reuseRuns[1].Children | Where-Object { $_.Pid -eq 19716 })[0]
    Assert-Case 'pid reuse: the old child 19716 (what the first-match lookup returned) lacks pageSessionReady and appAdopted, so it gave the five problems of N1' ($null -ne $oldChild19716 -and @($oldChild19716.Entries | Where-Object { $_.msg -ceq 'pageSessionReady' -or $_.msg -ceq 'appAdopted' }).Count -eq 0 -and @(Get-BrowserAdoptionProblems -First $firstNetflix -Entries $oldChild19716.Entries -AppId $NetflixAppId).Count -gt 0)
    $child1944 = Find-ChildOfPid -Runs $reuseRuns -ChildPid 1944
    Assert-Case 'pid reuse: the child 1944 is the one of the supervisor 4480 (N+1, snapshotPublished and readySignaled), not of 20124 (no snapshotPublished)' ($null -ne $child1944 -and @($child1944.Entries | Where-Object { $_.msg -ceq 'snapshotPublished' }).Count -ge 1 -and @($child1944.Entries | Where-Object { $_.msg -ceq 'readySignaled' }).Count -eq 1)
    Assert-Case 'pid reuse: the old child 1944 (first match) has no snapshotPublished' (@(@($reuseRuns[0].Children | Where-Object { $_.Pid -eq 1944 })[0].Entries | Where-Object { $_.msg -ceq 'snapshotPublished' }).Count -eq 0)
    Assert-Case 'pid reuse: a pid that is the child of no run gives nothing' ($null -eq (Find-ChildOfPid -Runs $reuseRuns -ChildPid 4242))
    Assert-Case 'pid reuse: a pid used by one run only is found' ((Find-ChildOfPid -Runs $reuseRuns -ChildPid 14416).Pid -eq 14416 -and (Find-RunOfPid -Runs $reuseRuns -SupervisorPid 15632).Pid -eq 15632)
    $twinLines = [string[]]@($reuseLines + '{"ts":"2026-11-27T20:21:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"0.0.0-check.20261127201346","pid":15632,"args":["--supervise"]}}')
    $twinRuns = Get-Runs $twinLines
    Assert-Case 'pid reuse: a supervisor pid used twice gives the newest run (no children yet)' ((Find-RunOfPid -Runs $twinRuns -SupervisorPid 15632).Children.Count -eq 0 -and (ConvertTo-UtcOffset (Find-RunOfPid -Runs $twinRuns -SupervisorPid 15632).Start.ts) -eq [DateTimeOffset]::Parse('2026-11-27T20:21:00Z'))

    # Ticket 11.23 (DW-351): the warn of the update check with the GitHub rate limit.
    function Get-UpdateEntry { param([string]$Level = 'warn', [string]$Msg = 'updateCheckFailed', [string]$Data) return ('{"ts":"2026-11-25T12:00:23.050Z","level":"' + $Level + '","src":"update","msg":"' + $Msg + '","data":' + $Data + '}') }
    $update403 = Get-UpdateEntry -Data '{"reason":"httpStatus","status":403}'
    Assert-Case 'update check: HTTP 403 is let through' (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @($update403))[0])
    Assert-Case 'update check: HTTP 429 is let through' (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @((Get-UpdateEntry -Data '{"reason":"httpStatus","status":429}')))[0])
    Assert-Case 'update check: HTTP 500 is not let through' (-not (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @((Get-UpdateEntry -Data '{"reason":"httpStatus","status":500}')))[0]))
    Assert-Case 'update check: a network failure is not let through' (-not (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @((Get-UpdateEntry -Data '{"reason":"network"}')))[0]))
    Assert-Case 'update check: reason httpStatus without a status is not let through' (-not (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @((Get-UpdateEntry -Data '{"reason":"httpStatus"}')))[0]))
    Assert-Case 'update check: the status 403 on another reason is not let through' (-not (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @((Get-UpdateEntry -Data '{"reason":"network","status":403}')))[0]))
    Assert-Case 'update check: an info entry is not let through' (-not (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @((Get-UpdateEntry -Level 'info' -Data '{"reason":"httpStatus","status":403}')))[0]))
    Assert-Case 'update check: another message with the same data is not let through' (-not (Test-UpdateCheckRateLimitEntry -Entry (ConvertTo-Entries @((Get-UpdateEntry -Msg 'updateCheckOther' -Data '{"reason":"httpStatus","status":403}')))[0]))
    $withRateLimit = (Get-Runs (InsertAfter $lines '12:00:23.000Z' $update403))[0]
    Assert-Case 'update check: Get-LevelProblems passes a run with the 403 and the counts say so' (@(Get-LevelProblems -Run $withRateLimit -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')).Count -eq 0 -and (Get-LevelCounts -Run $withRateLimit).Excepted -eq 1 -and (Get-LevelCounts -Run $withRateLimit).Checked -gt 1) ((Get-LevelProblems -Run $withRateLimit -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')) -join ' | ')
    Assert-One 'update check: Get-LevelProblems refuses the same entry with HTTP 500' @(Get-LevelProblems -Run (Get-Runs (InsertAfter $lines '12:00:23.000Z' (Get-UpdateEntry -Data '{"reason":"httpStatus","status":500}')))[0] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')) 'updateCheckFailed'
    $ts403 = Get-UpdateEntry -Data '{"reason":"httpStatus","status":403}'
    $inWindow403 = $ts403.Replace('2026-11-25T12:00:23.050Z', '2026-11-25T12:30:21.000Z')
    Assert-Case 'update check: run A does not count the 403 as a second warn in the window of the death' ((Score-A (InsertAfter $lines '12:30:20.050Z' $inWindow403)).Count -eq 0) ((Score-A (InsertAfter $lines '12:30:20.050Z' $inWindow403)) -join ' | ')
    Assert-Has 'update check: run A still counts a 500 in that window' (Score-A (InsertAfter $lines '12:30:20.050Z' $inWindow403.Replace('403', '500'))) 'expected exactly 1'
    Assert-Case 'update check: the fixture itself has no entry let through' ((Get-LevelCounts -Run $runs[0]).Excepted -eq 0 -and (Get-LevelCounts -Run $runs[0]).Checked -gt 0)

    # Ticket 11.23 (P2): a step that checked no object is couldNotRun, never pass.
    Assert-Case 'step status: nothing checked and no problem is couldNotRun' ((Get-CheckedStepStatus -Checked 0 -Problems 0) -ceq 'couldNotRun')
    Assert-Case 'step status: a problem is fail, also when nothing was checked' ((Get-CheckedStepStatus -Checked 0 -Problems 1) -ceq 'fail' -and (Get-CheckedStepStatus -Checked 3 -Problems 2) -ceq 'fail')
    Assert-Case 'step status: something checked and no problem is pass' ((Get-CheckedStepStatus -Checked 3 -Problems 0) -ceq 'pass')

    # Ticket 11.23 (P3): the manifest of the profiles of the user (name, length, write time of every file), in a folder of its own.
    $manifestRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('ms-selftest-manifest-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path (Join-Path $manifestRoot 'netflix\Default') -Force)
        [System.IO.File]::WriteAllText((Join-Path $manifestRoot 'netflix\Default\Cookies'), 'abcdef')
        [System.IO.File]::WriteAllText((Join-Path $manifestRoot 'netflix\Local State'), '{}')
        $manifestA = Get-FolderManifest -Folder $manifestRoot
        $manifestSame = Get-FolderManifest -Folder $manifestRoot
        Assert-Case 'manifest: two readings of the same folder are the same' ($manifestA.Present -and $manifestA.Files -eq 2 -and $manifestA.Hash -ceq $manifestSame.Hash -and @(Get-ManifestProblems -Before $manifestA -After $manifestSame -Name 'profiles').Count -eq 0)
        [System.IO.File]::WriteAllText((Join-Path $manifestRoot 'netflix\Default\Cookies'), 'abcdefgh')
        Assert-One 'manifest: a changed length is a problem' @(Get-ManifestProblems -Before $manifestA -After (Get-FolderManifest -Folder $manifestRoot) -Name 'profiles') 'manifest of profiles changed'
        [System.IO.File]::WriteAllText((Join-Path $manifestRoot 'netflix\Default\Cookies'), 'abcdef')
        (Get-Item -LiteralPath (Join-Path $manifestRoot 'netflix\Default\Cookies')).LastWriteTimeUtc = [DateTime]::UtcNow.AddHours(-5)
        Assert-One 'manifest: a changed write time is a problem' @(Get-ManifestProblems -Before $manifestA -After (Get-FolderManifest -Folder $manifestRoot) -Name 'profiles') 'manifest of profiles changed'
        [System.IO.File]::WriteAllText((Join-Path $manifestRoot 'netflix\Default\New'), 'x')
        $manifestNew = Get-FolderManifest -Folder $manifestRoot
        Assert-Case 'manifest: a new file is a problem and the count says so' ($manifestNew.Files -eq 3 -and @(Get-ManifestProblems -Before $manifestA -After $manifestNew -Name 'profiles').Count -eq 1)
        $manifestMissing = Get-FolderManifest -Folder (Join-Path $manifestRoot 'no-such-folder')
        Assert-Case 'manifest: no folder is absent, not a failure' (-not $manifestMissing.Present -and $manifestMissing.Hash -ceq 'absent' -and @(Get-ManifestProblems -Before $manifestMissing -After (Get-FolderManifest -Folder (Join-Path $manifestRoot 'no-such-folder')) -Name 'profiles').Count -eq 0)
        Assert-One 'manifest: a folder that was there and is gone is a problem' @(Get-ManifestProblems -Before $manifestA -After $manifestMissing -Name 'profiles') 'is gone'
        Assert-One 'manifest: a folder that appeared is a problem' @(Get-ManifestProblems -Before $manifestMissing -After $manifestA -Name 'profiles') 'exists after it'
    }
    finally { if (Test-Path -LiteralPath $manifestRoot) { Remove-Item -LiteralPath $manifestRoot -Recurse -Force -ErrorAction SilentlyContinue } }

    # Readiness (ticket 11.11, AD-17): the first snapshot of the home screen that reached the page sets the event of the supervisor; a ready child resets the backoff.
    Assert-Has 'readiness: a ready child that never signaled' (Score-K (Drop $lines '12:00:23.010Z')) 'readySignaled entries'
    Assert-Has 'readiness: readySignaled before the first snapshotPublished' (Score-K (InsertAfter (Drop $lines '12:00:23.010Z') '12:00:21.900Z' (@($lines | Where-Object { $_.Contains('12:00:23.010Z') })[0]))) 'before the first snapshotPublished'
    Assert-Has 'readiness: the supervisor did not log superviseChildReady for a ready child' (Score-K (Drop $lines '12:00:23.011Z')) 'superviseChildReady'
    Assert-Has 'readiness: readySignaled names another supervisor' (Score-K (MutateLine $lines '12:00:23.010Z' '"supervisorPid":7000' '"supervisorPid":7001')) 'supervisorPid'
    Assert-Has 'readiness: a supervisor that never saw readiness restarts the child as a longer sequence' (Score-K (Drop $lines '12:00:23.011Z')) 'expected 2'
    Assert-Has 'readiness: W, a child that fails before readiness, extends the sequence' (Score-W (MutateLine $lines '12:05:07.150Z' '"attempt":2' '"attempt":1')) 'attempt 1, expected 2'
    Assert-Has 'readiness: a failing child that never reached the home screen has no readySignaled' (Score-W (InsertAfter $lines '12:05:03.000Z' '{"ts":"2026-11-25T12:05:03.050Z","level":"info","src":"app","msg":"readySignaled","data":{"supervisorPid":8000}}')) 'readiness before the home screen'
    Assert-Case 'readiness: the backoff table, 1 s doubling to the ceiling, is exact' ((@(1, 2, 3, 6, 7 | ForEach-Object { [int][Math]::Min(1000 * [Math]::Pow(2, [Math]::Min($_ - 1, 5)), $MaxDelayMs) }) -join ',') -ceq '1000,2000,4000,30000,30000')

    # Run H (ticket 11.11, AD-17): `--apply-version` over the running version, the handoff of the supervisor, the new supervisor with `--rollback-to`.
    Assert-Case 'H: a CLI start in the middle of the child does not cut its segment and its entries are the run''s own' ($runs[8].Children.Count -eq 1 -and $runs[8].ApplyVersionEntries.Count -eq 4 -and @($runs[8].Children[0].Entries | Where-Object { $_.msg -ceq 'applyUpdate' }).Count -eq 1) "children $($runs[8].Children.Count), cli entries $($runs[8].ApplyVersionEntries.Count)"
    Assert-Has 'H: no superviseHandoff' (Score-H (Drop $lines '"msg":"superviseHandoff"')) '0 superviseHandoff entries'
    Assert-One 'H: a wrong rollbackTo' (Score-H (MutateLine $lines '"msg":"superviseHandoff"' '"rollbackTo":"0.0.0-selftest"' '"rollbackTo":"0.0.1-selftest"')) 'rollbackTo'
    Assert-One 'H: the handoff names another supervisor' (Score-H (MutateLine $lines '"msg":"superviseHandoff"' '"supervisorPid":15100' '"supervisorPid":15200')) 'supervisorPid'
    Assert-One 'H: the old child ended with 0 instead of 15' (Score-H (MutateLine $lines '13:00:15.350Z' '"exitCode":15' '"exitCode":0')) 'expected 15'
    Assert-Has 'H: the old supervisor restarted the child' (Score-H (InsertAfter $lines '13:00:15.350Z' '{"ts":"2026-11-25T13:00:15.360Z","level":"warn","src":"supervise","msg":"supervisorChildExited","data":{"pid":15001,"exitCode":15,"restartInMs":1000,"attempt":1}}')) 'supervisorChildExited'
    Assert-Has 'H: the old supervisor logged a failed handoff' (Score-H (InsertAfter $lines '13:00:15.350Z' '{"ts":"2026-11-25T13:00:15.360Z","level":"error","src":"supervise","msg":"superviseHandoffFailed","data":{"pid":15001,"reason":"noExe"}}')) 'superviseHandoffFailed'
    Assert-One 'H: the old supervisor did not end with 0' (Score-H (MutateLine $lines '13:00:16.520Z' '"exitCode":0' '"exitCode":9')) 'stop exitCode 9'
    Assert-One 'H: the task was pointed at the old exe' (Score-H (MutateLine $lines '"msg":"superviseTaskRepointed"' 'install\\0.0.1-selftest' 'install\\0.0.0-selftest')) 'is not the exe of'
    Assert-Has 'H: no applyUpdate in the old child' (Score-H (Drop $lines '"msg":"applyUpdate"')) '0 applyUpdate entries'
    Assert-Has 'H: the applyUpdate names another version' (Score-H (MutateLine $lines '"msg":"applyUpdate"' '"version":"0.0.1-selftest"' '"version":"0.0.2-selftest"')) 'applyUpdate version'
    Assert-Has 'H: the request path is not the new version' (Score-H (MutateLine $lines '"msg":"applyVersionRequested"' '0.0.1-selftest' '0.0.2-selftest')) 'applyVersionRequested path'
    Assert-Has 'H: the negative --apply-version left no applyVersionRejected' (Score-H (Drop $lines '"msg":"applyVersionRejected"')) '0 applyVersionRejected entries'
    Assert-Has 'H: the negative --apply-version was rejected for another reason' (Score-H (MutateLine $lines '"msg":"applyVersionRejected"' '"reason":"noExe"' '"reason":"notInInstallRoot"')) 'reason'
    Assert-Has 'H: the negative --apply-version logged on warn' (Score-H (MutateLine $lines '"msg":"applyVersionRejected"' '"level":"error"' '"level":"warn"')) 'is level'
    Assert-Has 'H: the positive --apply-version was not delivered' (Score-H (Drop $lines '"msg":"applyVersionDelivered"')) '0 applyVersionDelivered entries'
    Assert-Has 'H: the positive --apply-version was undelivered' (Score-H (InsertAfter $lines '"msg":"applyVersionDelivered"' '{"ts":"2026-11-25T13:00:15.410Z","level":"error","src":"applyVersion","msg":"applyVersionUndelivered","data":{"path":"x","version":"0.0.1-selftest"}}')) 'applyVersionUndelivered'
    Assert-Has 'H: the new supervisor did not get --rollback-to' (Score-H (MutateLine $lines '13:00:16.200Z' '"args":["--supervise","--rollback-to","0.0.0-selftest"]' '"args":["--supervise"]')) 'start args'
    Assert-Has 'H: the new supervisor is the old version' (Score-H (MutateLine $lines '13:00:16.200Z' '"version":"0.0.1-selftest"' '"version":"0.0.0-selftest"')) 'start version'
    Assert-Has 'H: the new supervisor rolls back to another version' (Score-H (MutateLine $lines '13:00:16.200Z' '"0.0.0-selftest"]' '"0.0.5-selftest"]')) 'start args'
    Assert-One 'H: the stand-in was not adopted after the handoff' (Score-H (MutateLine $lines '13:00:19.500Z' '"adopted":true' '"adopted":false')) 'adopted'
    Assert-One 'H: another window after the handoff' (Score-H (MutateLine $lines '13:00:19.500Z' '"hwnd":1511222' '"hwnd":999')) 'adopted window'
    Assert-One 'H: another process after the handoff' (Score-H (MutateLine $lines '13:00:19.500Z' '"rootPid":15777' '"rootPid":15778')) 'adopted rootPid'
    Assert-Has 'H: the new child launched the app again' (Score-H (InsertAfter $lines '13:00:19.000Z' '{"ts":"2026-11-25T13:00:19.050Z","level":"info","src":"native","msg":"appLaunch","data":{"appId":"supervise-check-native","pid":1}}')) 'appLaunch'
    Assert-Has 'H: the new child never adopted' (Score-H (Drop $lines '13:00:19.500Z')) 'was not adopted after the handoff'
    Assert-Has 'H: the new child never signaled readiness' (Score-H (Drop $lines '13:00:19.010Z')) 'readySignaled entries'
    Assert-Has 'H: the new child ended with a failure' (Score-H (MutateLine $lines '13:00:40.000Z' '"exitCode":0' '"exitCode":3')) 'stop exitCode 3'
    Assert-Has 'H: the new supervisor restarted its child' (Score-H (InsertAfter $lines '13:00:19.500Z' '{"ts":"2026-11-25T13:00:20.000Z","level":"warn","src":"supervise","msg":"supervisorChildExited","data":{"pid":15101,"exitCode":-1,"restartInMs":1000,"attempt":1}}')) 'supervisorChildExited'
    Assert-Has 'H: the old run has a second child' (Score-H (InsertAfter $lines '13:00:15.350Z' '{"ts":"2026-11-25T13:00:15.360Z","level":"info","src":"app","msg":"start","data":{"version":"0.0.0-selftest","pid":15002,"args":[]}}')) 'expected 1 (nothing restarts before a handoff)'
    Assert-Has 'H: the old run is older than the check' @(Get-HandoffRunProblems -OldRun $runs[8] -NewRun $runs[9] -VersionFrom '0.0.0-selftest' -VersionTo '0.0.1-selftest' -AppId $NativeAppId -NotBefore ([DateTimeOffset]::Parse('2026-11-25T14:00:00Z')) -MaxDelayMs $MaxDelayMs) 'older than this check'
    Assert-Case 'H: the list of warnings passes both runs' (@(Get-LevelProblems -Run $runs[8] -Allowed @('mutexAbandoned', 'appIconMissing', 'applyVersionRejected')).Count -eq 0 -and @(Get-LevelProblems -Run $runs[9] -Allowed @('mutexAbandoned', 'appIconMissing', 'applyVersionRejected')).Count -eq 0) ((Get-LevelProblems -Run $runs[8] -Allowed @('mutexAbandoned', 'appIconMissing', 'applyVersionRejected')) -join ' | ')
    Assert-Has 'H: applyVersionRejected is not on the list of run K' @(Get-LevelProblems -Run $runs[8] -Allowed @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')) 'applyVersionRejected'
    # Regression of the E2E failure of ticket 11.11: WMI shows the ended old supervisor as the parent of the new one; that is not a problem.
    Assert-Case 'H new supervisor: the creator pid as ParentProcessId passes (the old one ended)' (@(Get-NewSupervisorProblems -OldPid 100 -NewPid 200 -OldAlive $false -NewParentPid 100).Count -eq 0) ((Get-NewSupervisorProblems -OldPid 100 -NewPid 200 -OldAlive $false -NewParentPid 100) -join ' | ')
    Assert-One 'H new supervisor: the same pid as the old one' @(Get-NewSupervisorProblems -OldPid 100 -NewPid 100 -OldAlive $false -NewParentPid 4) 'pid of the old one'
    Assert-One 'H new supervisor: the old one is still alive' @(Get-NewSupervisorProblems -OldPid 100 -NewPid 200 -OldAlive $true -NewParentPid 100) 'still alive'
    $goodHandoff = @(1..8 | ForEach-Object { [pscustomobject]@{ PAlive = $true; Children = ($_ % 2); OldAlive = ($_ -lt 4); NewSupervisors = 1 } })
    Assert-Case 'H sampling: the stand-in lives, one child at most, the new supervisor outlives the old one' (@(Get-HandoffSamplingProblems -Samples $goodHandoff).Count -eq 0) ((Get-HandoffSamplingProblems -Samples $goodHandoff) -join ' | ')
    Assert-One 'H sampling: the stand-in died' @(Get-HandoffSamplingProblems -Samples ($goodHandoff + @([pscustomobject]@{ PAlive = $false; Children = 1; OldAlive = $false; NewSupervisors = 1 }))) 'not alive'
    Assert-One 'H sampling: two children at once' @(Get-HandoffSamplingProblems -Samples ($goodHandoff + @([pscustomobject]@{ PAlive = $true; Children = 2; OldAlive = $false; NewSupervisors = 1 }))) 'two children'
    Assert-One 'H sampling: the new supervisor vanished after the old one ended' @(Get-HandoffSamplingProblems -Samples ($goodHandoff + @([pscustomobject]@{ PAlive = $true; Children = 1; OldAlive = $false; NewSupervisors = 0 }))) 'new supervisor was not the only'
    Assert-One 'H sampling: the old supervisor never ended' @(Get-HandoffSamplingProblems -Samples @(1..3 | ForEach-Object { [pscustomobject]@{ PAlive = $true; Children = 1; OldAlive = $true; NewSupervisors = 0 } })) 'no sample after'
    $taskFacts = [pscustomobject]@{ TriggerClasses = @('MSFT_TaskLogonTrigger'); TriggerUser = 'DOM\u'; ActionCount = 1; Execute = 'C:\t\install\0.0.1-selftest\MediaStation.exe'; Arguments = '--supervise'; WorkingDirectory = 'C:\t\install\0.0.1-selftest'; LogonType = 'Interactive'; RunLevel = 'Limited'; TimeLimit = 'PT0S'; Priority = 4; MultipleInstances = 'IgnoreNew' }
    Assert-Case 'H task: the action points at the new version, trigger and settings as after install.ps1' (@(Get-TaskProblems -Facts $taskFacts -ExePath 'C:\t\install\0.0.1-selftest\MediaStation.exe' -VersionDir 'C:\t\install\0.0.1-selftest' -User 'DOM\u').Count -eq 0)
    Assert-One 'H task: the action still points at the old exe' @(Get-TaskProblems -Facts $taskFacts -ExePath 'C:\t\install\0.0.0-selftest\MediaStation.exe' -VersionDir 'C:\t\install\0.0.1-selftest' -User 'DOM\u') 'action runs'
    Assert-One 'H task: a rollback flag in the task action' @(Get-TaskProblems -Facts ([pscustomobject]@{ TriggerClasses = @('MSFT_TaskLogonTrigger'); TriggerUser = 'DOM\u'; ActionCount = 1; Execute = 'C:\t\install\0.0.1-selftest\MediaStation.exe'; Arguments = '--supervise --rollback-to 0.0.0-selftest'; WorkingDirectory = 'C:\t\install\0.0.1-selftest'; LogonType = 'Interactive'; RunLevel = 'Limited'; TimeLimit = 'PT0S'; Priority = 4; MultipleInstances = 'IgnoreNew' }) -ExePath 'C:\t\install\0.0.1-selftest\MediaStation.exe' -VersionDir 'C:\t\install\0.0.1-selftest' -User 'DOM\u') 'arguments'
    # Ticket 11.12: the cleanup of run H deletes nothing, and run X (S1 = N+1 with the cleanup of the old folder and the handoff to N+2, S2 = N+2 with three crashes and the rollback, S3 = N+1 again).
    Assert-One 'H: the old supervisor has no superviseCleanup' (Score-H (Drop $lines '13:00:03.500Z')) 'old supervisor: 0 superviseCleanup entries, expected 1'
    Assert-One 'H: the new supervisor has no superviseCleanup' (Score-H (Drop $lines '13:00:19.100Z')) 'new supervisor: 0 superviseCleanup entries, expected 1'
    Assert-One 'H: the old supervisor deleted a folder' (Score-H (MutateLine $lines '13:00:03.500Z' '"removed":[]' '"removed":["0.0.0-old"]')) 'old supervisor: superviseCleanup removed'
    Assert-One 'H: the new supervisor skipped a folder' (Score-H (MutateLine $lines '13:00:19.100Z' '"skipped":[]' '"skipped":[{"version":"0.0.0-selftest","reason":"processRunning"}]')) 'skipped a folder'
    Assert-One 'H: the cleanup names another current version' (Score-H (MutateLine $lines '13:00:19.100Z' '"current":"0.0.1-selftest"' '"current":"0.0.2-selftest"')) "current '0.0.2-selftest'"
    Assert-One 'X: the cleanup entry failed to delete a folder' (Score-X (InsertAfter $lines '13:10:03.500Z' '{"ts":"2026-11-25T13:10:03.600Z","level":"warn","src":"supervise","msg":"superviseCleanupFailed","data":{"version":"0.0.0-check.1"}}')) 'superviseCleanupFailed'
    Assert-One 'X: the rollback came after two failed starts' (Score-X (MutateLine $lines '13:10:15.900Z' '"failedStarts":3' '"failedStarts":2')) 'failedStarts 2, expected 3'
    Assert-One 'X: no superviseRollback' (Score-X (Drop $lines '13:10:15.900Z')) '0 superviseRollback entries, expected 1'
    Assert-One 'X: the rollback goes to another version' (Score-X (MutateLine $lines '13:10:15.900Z' '"toVersion":"0.0.1-selftest"' '"toVersion":"0.0.0-selftest"')) 'superviseRollback toVersion'
    Assert-One 'X: the rollback leaves another version' (Score-X (MutateLine $lines '13:10:15.900Z' '"fromVersion":"0.0.2-selftest"' '"fromVersion":"0.0.1-selftest"')) 'superviseRollback fromVersion'
    Assert-One 'X: the rollback is not on warn' (Score-X (MutateLine $lines '13:10:15.900Z' '"level":"warn"' '"level":"info"')) 'superviseRollback is level'
    Assert-One 'X: the third failed child is not the one of the rollback' (Score-X (MutateLine $lines '13:10:15.900Z' '"pid":16103' '"pid":16102')) 'superviseRollback pid 16102'
    Assert-One 'X: a child of N+2 signaled readiness' (Score-X (InsertAfter $lines '13:10:15.760Z' '{"ts":"2026-11-25T13:10:15.770Z","level":"info","src":"app","msg":"readySignaled","data":{"supervisorPid":16100}}')) 'readySignaled (the crash must come before readiness)'
    Assert-One 'X: S2 logged a ready child' (Score-X (InsertAfter $lines '13:10:15.760Z' '{"ts":"2026-11-25T13:10:15.770Z","level":"info","src":"supervise","msg":"superviseChildReady","data":{"pid":16103}}')) 'superviseChildReady entry'
    Assert-One 'X: the switch of N+2 did not reach the third child' (Score-X (Drop $lines '13:10:15.700Z')) 'child 16103: 0 debugCrashScheduled'
    Assert-One 'X: a failed child of N+2 did not end with the crash code' (Score-X (MutateLine $lines '13:10:11.900Z' '"exitCode":-532462766' '"exitCode":-1')) 'exitCode -1, expected -532462766'
    Assert-One 'X: the second backoff is not doubled' (Score-X (MutateLine $lines '13:10:13.400Z' '"restartInMs":2000' '"restartInMs":1000')) 'restartInMs 1000, expected 2000'
    Assert-One 'X: the rejected version is written after the task is repointed' (Score-X (InsertAfter (Drop $lines '13:10:15.920Z') '13:10:15.950Z' '{"ts":"2026-11-25T13:10:15.960Z","level":"info","src":"supervise","msg":"superviseVersionRejected","data":{"version":"0.0.2-selftest"}}')) 'rollback entries are not in the order'
    Assert-One 'X: no rejected version' (Score-X (Drop $lines '13:10:15.920Z')) '0 superviseVersionRejected entries, expected 1'
    Assert-One 'X: another version was rejected' (Score-X (MutateLine $lines '13:10:15.920Z' '"version":"0.0.2-selftest"' '"version":"0.0.1-selftest"')) 'superviseVersionRejected version'
    Assert-One 'X: the task is repointed at another exe' (Score-X (MutateLine $lines '13:10:15.950Z' '0.0.1-selftest' '0.0.2-selftest')) 'not the exe of 0.0.1-selftest'
    Assert-One 'X: the rollback names another new supervisor' (Score-X (MutateLine $lines '13:10:16.600Z' '"supervisorPid":16200' '"supervisorPid":16999')) 'expected the new supervisor 16200'
    Assert-One 'X: the rollback failed' (Score-X (InsertAfter $lines '13:10:15.900Z' '{"ts":"2026-11-25T13:10:15.910Z","level":"error","src":"supervise","msg":"superviseRollbackFailed","data":{"reason":"startFailed","version":"0.0.1-selftest"}}')) 'superviseRollbackFailed entry'
    Assert-One 'X: S2 cleaned up' (Score-X (InsertAfter $lines '13:10:15.900Z' '{"ts":"2026-11-25T13:10:15.910Z","level":"info","src":"supervise","msg":"superviseCleanup","data":{"current":"0.0.2-selftest","previous":"0.0.1-selftest","removed":[],"skipped":[]}}')) 'a superviseCleanup entry, expected none'
    Assert-One 'X: S2 ended with another code' (Score-X (MutateLine $lines '13:10:16.820Z' '"exitCode":0' '"exitCode":1')) 'S2: stop exitCode 1'
    Assert-One 'X: the new supervisor of the rollback has --rollback-to' (Score-X (MutateLine $lines '13:10:16.500Z' '"args":["--supervise"]' '"args":["--supervise","--rollback-to","0.0.1-selftest"]')) 'S3: supervisor: start args'
    Assert-One 'X: the supervisor N+1 started by the rollback has the wrong version' (Score-X (MutateLine $lines '13:10:16.500Z' '"version":"0.0.1-selftest"' '"version":"0.0.2-selftest"')) "S3: supervisor: start version '0.0.2-selftest'"
    Assert-One 'X: S3 deleted nothing of N+2 (no cleanup)' (Score-X (Drop $lines '13:10:19.500Z')) 'S3: 0 superviseCleanup entries, expected 1'
    Assert-One 'X: S3 did not delete N+2' (Score-X (MutateLine $lines '13:10:19.500Z' '"removed":["0.0.2-selftest"]' '"removed":[]')) 'S3: superviseCleanup removed'
    Assert-One 'X: S3 deleted the previous version too' (Score-X (MutateLine $lines '13:10:19.500Z' '"removed":["0.0.2-selftest"]' '"removed":["0.0.2-selftest","0.0.0-selftest"]')) '0.0.0-selftest, 0.0.2-selftest]'
    Assert-One 'X: S3 names another previous version' (Score-X (MutateLine $lines '13:10:19.500Z' '"previous":"0.0.0-selftest"' '"previous":"0.0.0-check.1"')) 'superviseCleanup previous'
    Assert-One 'X: S3 rolled back again' (Score-X (InsertAfter $lines '13:10:19.011Z' '{"ts":"2026-11-25T13:10:19.020Z","level":"warn","src":"supervise","msg":"superviseRollback","data":{"fromVersion":"0.0.1-selftest","toVersion":"0.0.0-selftest","failedStarts":3}}')) 'a superviseRollback entry'
    Assert-One 'X: S3 was on probation' (Score-X (InsertAfter $lines '13:10:19.011Z' '{"ts":"2026-11-25T13:10:19.020Z","level":"info","src":"supervise","msg":"superviseProbationEnded","data":{"version":"0.0.1-selftest","failedStarts":0}}')) 'superviseProbationEnded entry'
    Assert-Has 'X: the child of S3 never showed the home screen' (Score-X (Drop $lines '13:10:19.000Z')) 'never showed the home screen'
    Assert-One 'X: S3 did not end with 0' (Score-X (MutateLine $lines '13:10:40.100Z' '"exitCode":0' '"exitCode":4')) 'S3: supervisor: stop exitCode 4'
    Assert-One 'X: S1 has no handoff to N+2' (Score-X (Drop $lines '13:10:11.300Z')) 'S1: old supervisor: 0 superviseHandoff entries, expected 1'
    Assert-One 'X: S1 deleted nothing of the old version' (Score-X (MutateLine $lines '13:10:03.500Z' '"removed":["0.0.0-check.1"]' '"removed":[]')) 'S1: superviseCleanup removed'
    Assert-Case 'X: S2 has the warnings of the run' (@(Get-LevelProblems -Run $runs[11] -Allowed $AllowedX2).Count -eq 0) ((Get-LevelProblems -Run $runs[11] -Allowed $AllowedX2) -join ' | ')
    Assert-Case 'X: S1 and S3 have the warnings of the run' (@(Get-LevelProblems -Run $runs[10] -Allowed $AllowedX).Count -eq 0 -and @(Get-LevelProblems -Run $runs[12] -Allowed $AllowedX).Count -eq 0) ((Get-LevelProblems -Run $runs[12] -Allowed $AllowedX) -join ' | ')
    Assert-Has 'X: the warnings of S2 are not allowed in S3' @(Get-LevelProblems -Run $runs[11] -Allowed $AllowedX) 'superviseRollback'
    Assert-Case 'X: the crash code is the code of an unhandled .NET exception' ($CrashExitCode -eq [int][BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]3762504530), 0))
    Assert-One 'X: S3 skipped a folder on the path with the breakaway' (Score-X (MutateLine $lines '13:10:19.500Z' '"skipped":[]' '"skipped":[{"version":"0.0.0-selftest","reason":"processRunning"}]')) 'S3: superviseCleanup skipped'

    # Ticket backlog-52 (DW-402): the envelope of an entry has the pid of its writer, so the split takes the entry by pid. Runs H and X of the fixture have the order of
    # ticket 14.2 (the switch entry of the old supervisor after the `start` of the new one, its `stop` after the `start` of the new child).
    function Get-RunEntry { param([object]$Run, [string]$Msg) return @($Run.SEntries | Where-Object { $_.msg -ceq $Msg }) }
    function Test-At { param([object]$Entry, [string]$Ts) return ($null -ne $Entry -and (ConvertTo-UtcOffset $Entry.ts) -eq [DateTimeOffset]::Parse($Ts)) }
    Assert-Case 'split by pid: in run H of the order of 14.2 superviseHandoff and the stop are in the run of the old supervisor' (@(Get-RunEntry $runs[8] 'superviseHandoff').Count -eq 1 -and (Test-At $runs[8].Stop '2026-11-25T13:00:16.520Z'))
    Assert-Case 'split by pid: the new supervisor and its child get no entry of the old supervisor' (@(Get-RunEntry $runs[9] 'superviseHandoff').Count -eq 0 -and @($runs[9].Children[0].Entries | Where-Object { $_.msg -ceq 'stop' }).Count -eq 1 -and (Test-At $runs[9].Children[0].Stop '2026-11-25T13:00:40.000Z'))
    Assert-Case 'split by pid: in run X each switch entry and stop is in the run of its own supervisor' (@(Get-RunEntry $runs[10] 'superviseHandoff').Count -eq 1 -and (Test-At $runs[10].Stop '2026-11-25T13:10:11.520Z') -and @(Get-RunEntry $runs[11] 'superviseRolledBack').Count -eq 1 -and (Test-At $runs[11].Stop '2026-11-25T13:10:16.820Z') -and @(Get-RunEntry $runs[12] 'superviseRolledBack').Count -eq 0)
    $strayRuns = Get-Runs (InsertAfter $lines '13:00:16.520Z' '{"ts":"2026-11-25T13:00:16.530Z","level":"warn","src":"shell","msg":"strayEntry","data":{},"pid":4242}')
    $strayFound = @($strayRuns | ForEach-Object { @($_.SEntries) + @($_.Children | ForEach-Object { $_.Entries }) + @($_.ApplyVersionEntries) } | Where-Object { $_.msg -ceq 'strayEntry' }).Count
    Assert-Case 'split by pid: an entry of a pid that has no start goes to no run' ($strayRuns.Count -eq 18 -and $strayFound -eq 0) "found $strayFound"
    $again = Get-Runs @(
        '{"ts":"2026-11-25T14:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"v","pid":30000,"args":["--supervise"]},"pid":30000}',
        '{"ts":"2026-11-25T14:00:00.100Z","level":"info","src":"app","msg":"start","data":{"version":"v","pid":30001,"args":[]},"pid":30001}',
        '{"ts":"2026-11-25T14:00:00.200Z","level":"info","src":"app","msg":"stop","data":{"exitCode":0},"pid":30001}',
        '{"ts":"2026-11-25T14:00:00.300Z","level":"info","src":"app","msg":"start","data":{"version":"v","pid":30001,"args":["--supervise"]},"pid":30001}',
        '{"ts":"2026-11-25T14:00:00.400Z","level":"info","src":"supervise","msg":"superviseChildReady","data":{"pid":30002},"pid":30000}',
        '{"ts":"2026-11-25T14:00:00.500Z","level":"info","src":"supervise","msg":"superviseChildStarted","data":{"pid":30002},"pid":30001}')
    Assert-Case 'split by pid: a pid used twice belongs to the newest owner before the entry' ($again.Count -eq 2 -and @(Get-RunEntry $again[0] 'superviseChildReady').Count -eq 1 -and @(Get-RunEntry $again[1] 'superviseChildStarted').Count -eq 1 -and @(Get-RunEntry $again[1] 'superviseChildReady').Count -eq 0 -and $again[0].Children.Count -eq 1 -and @($again[0].Children[0].Entries).Count -eq 2) "runs $($again.Count)"

    # The path of a switch is read from the breakaway field of superviseHandoff and superviseRolledBack (AD-17).
    Assert-One 'H: superviseHandoff without a breakaway field' (Score-H (MutateLine $lines '13:00:16.300Z' ',"breakaway":true' '')) 'no boolean breakaway field'
    Assert-One 'H: a refused-breakaway warn on the path with the breakaway' (Score-H (InsertAfter $lines '13:00:15.700Z' '{"ts":"2026-11-25T13:00:15.750Z","level":"warn","src":"supervise","msg":"superviseBreakawayRefused","data":{"win32Error":5},"pid":15000}')) 'superviseBreakawayRefused'
    Assert-One 'H: superviseHandoffWaiting on the path with the breakaway' (Score-H (InsertAfter $lines '13:00:16.300Z' '{"ts":"2026-11-25T13:00:16.310Z","level":"info","src":"supervise","msg":"superviseHandoffWaiting","data":{"supervisorPid":15100},"pid":15000}')) 'superviseHandoffWaiting'

    # Run H on the path of a refused breakaway: the old supervisor waits for the new one and ends with its code.
    function Score-HR { param([string[]]$Lines) $r = Get-Runs $Lines; return @(Get-HandoffRunProblems -OldRun $r[13] -NewRun $r[14] -VersionFrom '0.0.0-selftest' -VersionTo '0.0.1-selftest' -AppId $NativeAppId -NotBefore $before -MaxDelayMs $MaxDelayMs) }
    function Get-OldHR { param([string[]]$Lines) $r = Get-Runs $Lines; return @(Get-HandoffOldRunProblems -Run $r[13] -NewRun $r[14] -VersionFrom '0.0.0-selftest' -VersionTo '0.0.1-selftest' -NotBefore $before -ExpectedRejected 1) }
    Assert-Case 'H refused: the fixture of the refused breakaway has no problems' ((Score-HR $lines).Count -eq 0) ((Score-HR $lines) -join ' | ')
    Assert-Case 'H refused: the warnings of both runs are on the list of run H' (@(Get-LevelProblems -Run $runs[13] -Allowed $AllowedH).Count -eq 0 -and @(Get-LevelProblems -Run $runs[14] -Allowed $AllowedH).Count -eq 0) ((Get-LevelProblems -Run $runs[13] -Allowed $AllowedH) -join ' | ')
    Assert-Has 'H refused: no superviseHandoff' (Score-HR (Drop $lines '"supervisorPid":25100,"rollbackTo"')) '0 superviseHandoff entries'
    Assert-One 'H refused: the old supervisor ends with another code than the new one' (Score-HR (MutateLine $lines '13:30:40.150Z' '"exitCode":0' '"exitCode":9')) 'stop exitCode 9, expected the code 0 of the new supervisor'
    Assert-Has 'H refused: only the code of the new supervisor changed' (Score-HR (MutateLine $lines '13:30:40.100Z' '"exitCode":0' '"exitCode":3')) 'expected the code 3 of the new supervisor'
    Assert-One 'H refused: no superviseBreakawayRefused' (Score-HR (Drop $lines '13:30:15.750Z')) '0 superviseBreakawayRefused entries'
    Assert-One 'H refused: superviseBreakawayRefused not on warn' (Score-HR (MutateLine $lines '13:30:15.750Z' '"level":"warn"' '"level":"info"')) 'superviseBreakawayRefused is level'
    Assert-One 'H refused: no superviseHandoffWaiting' (Score-HR (Drop $lines '13:30:16.310Z')) '0 superviseHandoffWaiting entries'
    Assert-One 'H refused: superviseHandoffWaiting names another supervisor' (Score-HR (MutateLine $lines '13:30:16.310Z' '"supervisorPid":25100' '"supervisorPid":25999')) 'superviseHandoffWaiting supervisorPid 25999'
    Assert-One 'H refused: the old supervisor ends before the new one' (Score-HR (MutateLine $lines '13:30:40.150Z' '13:30:40.150Z' '13:30:40.090Z')) 'before the new one'
    Assert-Has 'H refused: the old supervisor ended but the new one did not' (Score-HR (Drop $lines '13:30:40.100Z')) 'a stop entry although the new supervisor has none'
    Assert-One 'H refused: superviseHandoffWaitFailed' (Score-HR (InsertAfter $lines '13:30:16.310Z' '{"ts":"2026-11-25T13:30:16.320Z","level":"error","src":"supervise","msg":"superviseHandoffWaitFailed","data":{"supervisorPid":25100},"pid":25000}')) 'superviseHandoffWaitFailed'
    Assert-One 'H refused: superviseBreakawayRefused with another Win32 error' (Score-HR (MutateLine $lines '13:30:15.750Z' '"win32Error":5' '"win32Error":87')) 'win32Error 87, expected 5'
    Assert-One 'H refused: superviseBreakawayRefused after the handoff' (Score-HR (InsertAfter (Drop $lines '13:30:15.750Z') '13:30:16.310Z' '{"ts":"2026-11-25T13:30:16.315Z","level":"warn","src":"supervise","msg":"superviseBreakawayRefused","data":{"win32Error":5},"pid":25000}')) 'superviseBreakawayRefused is after superviseHandoff'
    Assert-One 'H refused: superviseHandoffWaiting before the handoff' (Score-HR (InsertAfter (Drop $lines '13:30:16.310Z') '13:30:15.750Z' '{"ts":"2026-11-25T13:30:15.760Z","level":"info","src":"supervise","msg":"superviseHandoffWaiting","data":{"supervisorPid":25100},"pid":25000}')) 'superviseHandoffWaiting is before superviseHandoff'
    $stillRunning = Get-OldHR (Drop (Drop $lines '13:30:40.100Z') '13:30:40.150Z')
    Assert-Case 'H refused: while the new supervisor runs there is no end of the old one to judge' ($stillRunning.Count -eq 0) ($stillRunning -join ' | ')

    # Run X on the path of a refused breakaway: S1 waits for S2 and S2 for S3; S2 runs from the folder of N+2, so the cleanup of S3 skips it.
    function Score-XR { param([string[]]$Lines) $r = Get-Runs $Lines; return @(Get-RollbackRunProblems -S1 $r[15] -S2 $r[16] -S3 $r[17] -VersionOld '0.0.0-check.1' -VersionPrevious '0.0.0-selftest' -VersionCurrent '0.0.1-selftest' -VersionBroken '0.0.2-selftest' -CrashExitCode $CrashExitCode -NotBefore $before -MaxDelayMs $MaxDelayMs) }
    Assert-Case 'X refused: the fixture of the refused breakaway has no problems' ((Score-XR $lines).Count -eq 0) ((Score-XR $lines) -join ' | ')
    Assert-Case 'X refused: the warnings of the three supervisors are on the lists of run X' (@(Get-LevelProblems -Run $runs[15] -Allowed $AllowedX).Count -eq 0 -and @(Get-LevelProblems -Run $runs[16] -Allowed $AllowedX2).Count -eq 0 -and @(Get-LevelProblems -Run $runs[17] -Allowed $AllowedX).Count -eq 0) ((Get-LevelProblems -Run $runs[15] -Allowed $AllowedX) -join ' | ')
    Assert-One 'X refused: S1 without superviseHandoff' (Score-XR (Drop $lines '13:40:11.300Z')) 'S1: old supervisor: 0 superviseHandoff entries'
    Assert-Has 'X refused: S2 ends with another code than S3' (Score-XR (MutateLine $lines '13:40:40.150Z' '"exitCode":0' '"exitCode":9')) 'S2: stop exitCode 9, expected the code 0'
    Assert-One 'X refused: S1 ends before S2' (Score-XR (MutateLine $lines '13:40:40.200Z' '13:40:40.200Z' '13:40:40.140Z')) 'before the new one'
    Assert-One 'X refused: S2 without superviseHandoffWaiting' (Score-XR (Drop $lines '13:40:16.610Z')) 'S2: 0 superviseHandoffWaiting entries'
    Assert-Has 'X refused: superviseRolledBack without a breakaway field' (Score-XR (MutateLine $lines '13:40:16.600Z' ',"breakaway":false' '')) 'superviseRolledBack has no boolean breakaway field'
    Assert-Has 'X refused: S3 removed the folder of the waiting S2' (Score-XR (MutateLine $lines '13:40:19.500Z' '"removed":[]' '"removed":["0.0.2-selftest"]')) 'S3: superviseCleanup removed'
    Assert-One 'X refused: S3 did not skip the folder of the waiting S2' (Score-XR (MutateLine $lines '13:40:19.500Z' '"skipped":[{"version":"0.0.2-selftest","reason":"processRunning"}]' '"skipped":[]')) 'S3: superviseCleanup skipped'

    # The samples of run H and the processes of run X: N refused switches leave N + 1 `--supervise` processes (AD-17).
    function Sample { param([bool]$OldAlive, [int]$New) return [pscustomobject]@{ PAlive = $true; Children = 1; OldAlive = $OldAlive; NewSupervisors = $New } }
    $waitingHandoff = @((Sample $true 0), (Sample $true 0), (Sample $true 1), (Sample $true 1), (Sample $true 1))
    Assert-Case 'H sampling refused: the old supervisor waits beside the new one' (@(Get-HandoffSamplingProblems -Samples $waitingHandoff -Breakaway $false).Count -eq 0) ((Get-HandoffSamplingProblems -Samples $waitingHandoff -Breakaway $false) -join ' | ')
    Assert-One 'H sampling refused: the old supervisor vanished while the new one lives' @(Get-HandoffSamplingProblems -Samples ($waitingHandoff + @((Sample $false 1))) -Breakaway $false) 'the old supervisor is not alive'
    Assert-One 'H sampling refused: no sample has the new supervisor' @(Get-HandoffSamplingProblems -Samples @((Sample $true 0), (Sample $true 0)) -Breakaway $false) 'no sample with the new supervisor'
    Assert-One 'H sampling refused: the new supervisor vanished while the old one waits' @(Get-HandoffSamplingProblems -Samples ($waitingHandoff + @((Sample $true 0))) -Breakaway $false) 'not exactly one new supervisor'
    Assert-One 'H sampling: two supervisors after the old one ended' @(Get-HandoffSamplingProblems -Samples ($goodHandoff + @((Sample $false 2))) -Breakaway $true) 'new supervisor was not the only'
    Assert-Case 'H new supervisor refused: the old one alive passes' (@(Get-NewSupervisorProblems -OldPid 100 -NewPid 200 -OldAlive $true -NewParentPid 100 -Breakaway $false).Count -eq 0) ((Get-NewSupervisorProblems -OldPid 100 -NewPid 200 -OldAlive $true -NewParentPid 100 -Breakaway $false) -join ' | ')
    Assert-One 'H new supervisor refused: the old one is gone' @(Get-NewSupervisorProblems -OldPid 100 -NewPid 200 -OldAlive $false -NewParentPid 100 -Breakaway $false) 'the old supervisor is gone'
    $t = [DateTimeOffset]::Parse('2026-11-25T13:00:00Z')
    Assert-Case 'H sampling end: with the breakaway 30 s after the old supervisor ended' ((Test-HandoffSamplingDone -Refused $false -OldEndedAt $t -SeenAt $t -Now $t.AddSeconds(31)) -and -not (Test-HandoffSamplingDone -Refused $false -OldEndedAt $t -SeenAt $t -Now $t.AddSeconds(29)) -and -not (Test-HandoffSamplingDone -Refused $false -OldEndedAt $null -SeenAt $t -Now $t.AddSeconds(90)))
    Assert-Case 'H sampling end: after a refused breakaway 30 s after the first superviseHandoff' ((Test-HandoffSamplingDone -Refused $true -OldEndedAt $null -SeenAt $t -Now $t.AddSeconds(31)) -and -not (Test-HandoffSamplingDone -Refused $true -OldEndedAt $null -SeenAt $t -Now $t.AddSeconds(29)) -and -not (Test-HandoffSamplingDone -Refused $true -OldEndedAt $null -SeenAt $null -Now $t.AddSeconds(90)))
    $switchH = @(Get-RunEntry $runs[8] 'superviseHandoff')
    $switchHR = @(Get-RunEntry $runs[13] 'superviseHandoff')
    $switchesXR = @(Get-RunEntry $runs[15] 'superviseHandoff') + @(Get-RunEntry $runs[16] 'superviseRolledBack')
    Assert-Case 'supervisor count: one after a switch with the breakaway' ($switchH.Count -eq 1 -and @(Get-SupervisorCountProblems -Actual 1 -Switches $switchH).Count -eq 0)
    Assert-One 'supervisor count: two after a switch with the breakaway' @(Get-SupervisorCountProblems -Actual 2 -Switches $switchH) 'expected 1'
    Assert-Case 'supervisor count: two after one refused switch' ($switchHR.Count -eq 1 -and @(Get-SupervisorCountProblems -Actual 2 -Switches $switchHR).Count -eq 0)
    Assert-Case 'supervisor count: three after the two refused switches of run X' ($switchesXR.Count -eq 2 -and @(Get-SupervisorCountProblems -Actual 3 -Switches $switchesXR).Count -eq 0)
    Assert-One 'supervisor count: one process after two refused switches' @(Get-SupervisorCountProblems -Actual 1 -Switches $switchesXR) 'expected 3'
    $rolledOk = @(Get-RunEntry $runs[11] 'superviseRolledBack') | Select-Object -First 1
    $rolledRefused = @(Get-RunEntry $runs[16] 'superviseRolledBack') | Select-Object -First 1
    Assert-Case 'X folders: after a rollback with the breakaway only N and N+1 stay' ((@(Get-RollbackFolders -Previous '0.0.0-selftest' -Current '0.0.1-selftest' -Broken '0.0.2-selftest' -SwitchEntry $rolledOk) -join ',') -ceq '0.0.0-selftest,0.0.1-selftest')
    Assert-Case 'X folders: after a refused rollback the folder of N+2 stays too' ((@(Get-RollbackFolders -Previous '0.0.0-selftest' -Current '0.0.1-selftest' -Broken '0.0.2-selftest' -SwitchEntry $rolledRefused) -join ',') -ceq '0.0.0-selftest,0.0.1-selftest,0.0.2-selftest')
    $folderProcs = @(
        [pscustomobject]@{ ProcessId = 100; ParentProcessId = 4; CommandLine = '"C:\t\install\1.0.1\MediaStation.exe" --supervise' },
        [pscustomobject]@{ ProcessId = 300; ParentProcessId = 200; CommandLine = '"C:\t\install\1.0.1\MediaStation.exe" --supervise' },
        [pscustomobject]@{ ProcessId = 301; ParentProcessId = 300; CommandLine = '"C:\t\install\1.0.1\MediaStation.exe"' })
    $pairS3 = Select-SupervisorOfPid -Processes $folderProcs -SupervisorPid 300
    Assert-Case 'X S3: found by its pid beside the waiting S1' ($null -ne $pairS3.Supervisor -and [int]$pairS3.Supervisor.ProcessId -eq 300 -and $null -ne $pairS3.Child -and [int]$pairS3.Child.ProcessId -eq 301)
    $pairNone = Select-SupervisorOfPid -Processes $folderProcs -SupervisorPid 301
    Assert-Case 'X S3: a pid that is not a supervisor of the folder gives nothing' ($null -eq $pairNone.Supervisor -and $null -eq $pairNone.Child)
    # The folders of the install root after run X: only N and N+1.
    Assert-Case 'X folders: only N and N+1 are left' (@(Get-VersionFolderProblems -Present @('0.0.0-selftest', '0.0.1-selftest', 'install.json', '.0.0.3-x.partial-1') -Expected @('0.0.0-selftest', '0.0.1-selftest')).Count -eq 0)
    Assert-One 'X folders: N+2 is still there' @(Get-VersionFolderProblems -Present @('0.0.0-selftest', '0.0.1-selftest', '0.0.2-selftest') -Expected @('0.0.0-selftest', '0.0.1-selftest')) '0.0.2-selftest is still in the install root'
    Assert-One 'X folders: the old folder is still there' @(Get-VersionFolderProblems -Present @('0.0.0-check.1', '0.0.0-selftest', '0.0.1-selftest') -Expected @('0.0.0-selftest', '0.0.1-selftest')) '0.0.0-check.1 is still in the install root'
    Assert-One 'X folders: N is missing' @(Get-VersionFolderProblems -Present @('0.0.1-selftest') -Expected @('0.0.0-selftest', '0.0.1-selftest')) '0.0.0-selftest is missing'
    # The list of rejected versions and the growth of the logs.
    $rejectedGood = '{"schemaVersion":1,"versions":[{"version":"0.0.2-selftest","rejectedAt":"2026-11-25T13:10:15.920Z","reason":"notReady","failedStarts":3}]}'
    Assert-Case 'rejected list: the broken version with three failed starts' (@(Get-RejectedFileProblems -Text $rejectedGood -Version '0.0.2-selftest').Count -eq 0)
    Assert-One 'rejected list: another version' @(Get-RejectedFileProblems -Text $rejectedGood -Version '0.0.1-selftest') "version '0.0.2-selftest', expected 0.0.1-selftest"
    Assert-One 'rejected list: not JSON' @(Get-RejectedFileProblems -Text '{ nope' -Version '0.0.2-selftest') 'not JSON'
    Assert-One 'rejected list: another schema' @(Get-RejectedFileProblems -Text $rejectedGood.Replace('"schemaVersion":1', '"schemaVersion":2') -Version '0.0.2-selftest') 'schemaVersion 2'
    Assert-One 'rejected list: two entries' @(Get-RejectedFileProblems -Text ($rejectedGood.Replace(']}', ',{"version":"0.0.3","rejectedAt":"2026-11-25T13:10:15.920Z","reason":"notReady","failedStarts":3}]}')) -Version '0.0.2-selftest') '2 entries, expected 1'
    Assert-One 'rejected list: two failed starts' @(Get-RejectedFileProblems -Text $rejectedGood.Replace('"failedStarts":3', '"failedStarts":2') -Version '0.0.2-selftest') 'failedStarts 2'
    Assert-One 'rejected list: another reason' @(Get-RejectedFileProblems -Text $rejectedGood.Replace('notReady', 'other') -Version '0.0.2-selftest') "reason 'other'"
    $snapA = @{ 'a.jsonl' = [pscustomobject]@{ Length = 100; Sha256 = 'AA' }; 'b.jsonl' = [pscustomobject]@{ Length = 50; Sha256 = 'BB' } }
    Assert-Case 'log append: nothing changed' (@(Get-LogAppendProblems -Before $snapA -After $snapA).Count -eq 0)
    Assert-Case 'log append: lines were appended and a new file came' (@(Get-LogAppendProblems -Before $snapA -After @{ 'a.jsonl' = [pscustomobject]@{ Length = 180; Sha256 = 'AA' }; 'b.jsonl' = [pscustomobject]@{ Length = 50; Sha256 = 'BB' }; 'c.jsonl' = [pscustomobject]@{ Length = 5; Sha256 = 'CC' } }).Count -eq 0)
    Assert-One 'log append: a file got shorter' @(Get-LogAppendProblems -Before $snapA -After @{ 'a.jsonl' = [pscustomobject]@{ Length = 90; Sha256 = 'AA' }; 'b.jsonl' = $snapA['b.jsonl'] }) 'got shorter'
    Assert-One 'log append: a file was rewritten with the same length' @(Get-LogAppendProblems -Before $snapA -After @{ 'a.jsonl' = [pscustomobject]@{ Length = 100; Sha256 = 'XX' }; 'b.jsonl' = $snapA['b.jsonl'] }) 'rewritten, not appended'
    Assert-One 'log append: a file was rewritten and grew' @(Get-LogAppendProblems -Before $snapA -After @{ 'a.jsonl' = [pscustomobject]@{ Length = 150; Sha256 = 'XX' }; 'b.jsonl' = $snapA['b.jsonl'] }) 'rewritten, not appended'
    Assert-One 'log append: a file was removed' @(Get-LogAppendProblems -Before $snapA -After @{ 'a.jsonl' = $snapA['a.jsonl'] }) 'b.jsonl was removed'
    $logDir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-supervise-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $logDir -Force)
        [System.IO.File]::WriteAllText((Join-Path $logDir 'one.jsonl'), "line one`nline two`n", $utf8)
        $snapBefore = Get-LogSnapshot -Dir $logDir
        Assert-Case 'log snapshot: the length and a hash of every file' ($snapBefore['one.jsonl'].Length -eq 18 -and $snapBefore['one.jsonl'].Sha256.Length -eq 64)
        [System.IO.File]::AppendAllText((Join-Path $logDir 'one.jsonl'), "line three`n", $utf8)
        [System.IO.File]::WriteAllText((Join-Path $logDir 'two.jsonl'), "new file`n", $utf8)
        $snapAppended = Get-LogSnapshot -Dir $logDir -Prefix $snapBefore
        Assert-Case 'log snapshot: an appended file has the hash of its earlier bytes, and a new file is no problem' (@(Get-LogAppendProblems -Before $snapBefore -After $snapAppended).Count -eq 0 -and $snapAppended['one.jsonl'].Length -eq 29) ((Get-LogAppendProblems -Before $snapBefore -After $snapAppended) -join ' | ')
        [System.IO.File]::WriteAllText((Join-Path $logDir 'one.jsonl'), "LINE one`nline two`nline three`n", $utf8)
        Assert-One 'log snapshot: a rewritten first line is found though the file is longer' @(Get-LogAppendProblems -Before $snapBefore -After (Get-LogSnapshot -Dir $logDir -Prefix $snapBefore)) 'rewritten, not appended'
        Assert-Case 'log snapshot: an absent folder is an empty snapshot' ((Get-LogSnapshot -Dir (Join-Path $logDir 'absent')).Count -eq 0)
    }
    finally { if (Test-Path -LiteralPath $logDir) { Remove-Item -LiteralPath $logDir -Recurse -Force -ErrorAction SilentlyContinue } }
    # The WebView2 processes of a child: by parentage, never by name alone.
    $t0 = [DateTime]::Parse('2026-11-25T12:00:00Z').ToUniversalTime()
    function Proc { param([int]$Id, [int]$Parent, [string]$Name, [string]$Cmd, [DateTime]$Created) return [pscustomobject]@{ ProcessId = $Id; ParentProcessId = $Parent; Name = $Name; CommandLine = $Cmd; CreationDate = $Created } }
    $childProc = Proc 100 4 'MediaStation.exe' '"C:\t\install\1.0.0\MediaStation.exe"' $t0
    $browserProc = Proc 101 100 'msedgewebview2.exe' '"msedgewebview2.exe" --embedded-browser-webview=1 --webview-exe-name=MediaStation.exe' $t0.AddSeconds(1)
    $rendererProc = Proc 102 101 'msedgewebview2.exe' '"msedgewebview2.exe" --type=renderer --webview-exe-name=MediaStation.exe' $t0.AddSeconds(2)
    $rendererProc2 = Proc 105 101 'msedgewebview2.exe' '"msedgewebview2.exe" --type=renderer --extension-process' $t0.AddSeconds(2)
    $gpuProc = Proc 103 101 'msedgewebview2.exe' '"msedgewebview2.exe" --type=gpu-process' $t0.AddSeconds(2)
    $crashpadProc = Proc 106 101 'msedgewebview2.exe' '"msedgewebview2.exe" --type=crashpad-handler' $t0.AddSeconds(2)
    $foreignRenderer = Proc 200 150 'msedgewebview2.exe' '"msedgewebview2.exe" --type=renderer' $t0.AddSeconds(2)
    $foreignBrowser = Proc 201 7 'msedgewebview2.exe' '"msedgewebview2.exe" --embedded-browser-webview=1' $t0.AddSeconds(1)
    $staleBrowser = Proc 104 100 'msedgewebview2.exe' '"msedgewebview2.exe" --embedded-browser-webview=1' $t0.AddSeconds(-5)
    $edgeRenderer = Proc 300 101 'msedge.exe' '"msedge.exe" --type=renderer' $t0.AddSeconds(2)
    $tree = Get-WebView2Tree -Processes @($childProc, $browserProc, $rendererProc, $rendererProc2, $gpuProc, $crashpadProc, $foreignRenderer, $foreignBrowser, $edgeRenderer) -ChildPid 100
    Assert-Case 'WebView2 tree: the browser is the child without --type' ($null -ne $tree.Browser -and [int]$tree.Browser.ProcessId -eq 101) "browser $($tree.Browser.ProcessId)"
    Assert-Case 'WebView2 tree: the renderers are the --type=renderer of the browser, not gpu, crashpad, another browser tree or msedge' ((@($tree.Renderers | ForEach-Object { [int]$_.ProcessId } | Sort-Object) -join ',') -eq '102,105') (@($tree.Renderers | ForEach-Object { [int]$_.ProcessId }) -join ',')
    Assert-Case 'WebView2 tree: a browser that is older than the child (a reused pid) is not found' ($null -eq (Get-WebView2Tree -Processes @($childProc, $staleBrowser, $foreignRenderer) -ChildPid 100).Browser)
    Assert-Case 'WebView2 tree: no child, no tree' ($null -eq (Get-WebView2Tree -Processes @($browserProc, $rendererProc) -ChildPid 100).Browser)
    Assert-Case 'WebView2 tree: a renderer of no browser of the child is never returned' (@((Get-WebView2Tree -Processes @($childProc, $foreignRenderer) -ChildPid 100).Renderers).Count -eq 0)
    Assert-Case 'WebView2 tree: Test-FailedStateEntry by the field' ((Test-FailedStateEntry -Entry ('{"msg":"appStateChanged","level":"warn","data":{"to":"failed"}}' | ConvertFrom-Json)) -and -not (Test-FailedStateEntry -Entry ('{"msg":"appStateChanged","level":"warn","data":{"to":"background"}}' | ConvertFrom-Json))) 'the rule is wrong'

    # Sampling, dialogs, log growth, preflight.
    $good = @(1..5 | ForEach-Object { [pscustomobject]@{ Children = ($_ % 2); StandIns = 1; PAlive = $true } })
    Assert-Case 'sampling: one child at most, the stand-in alive' (@(Get-SamplingProblems -Samples $good).Count -eq 0)
    Assert-One 'sampling: two children at once' @(Get-SamplingProblems -Samples ($good + @([pscustomobject]@{ Children = 2; StandIns = 1; PAlive = $true }))) 'two children'
    Assert-One 'sampling: the stand-in died' @(Get-SamplingProblems -Samples ($good + @([pscustomobject]@{ Children = 1; StandIns = 1; PAlive = $false }))) 'not alive'
    Assert-One 'sampling: two stand-ins' @(Get-SamplingProblems -Samples ($good + @([pscustomobject]@{ Children = 1; StandIns = 2; PAlive = $true }))) 'stand-in processes'
    Assert-Case 'dialog: none of a child' (@(Get-DialogProblems -DialogOwners @(10, 11) -ChildPids @(20, 21)).Count -eq 0)
    Assert-One 'dialog: one of a child' @(Get-DialogProblems -DialogOwners @(10, 21) -ChildPids @(20, 21)) '#32770'
    Assert-Case 'log growth: same sizes' (@(Get-LogGrowthProblems -Before @{ 'a.jsonl' = 10 } -After @{ 'a.jsonl' = 10 }).Count -eq 0)
    Assert-One 'log growth: a file grew' @(Get-LogGrowthProblems -Before @{ 'a.jsonl' = 10 } -After @{ 'a.jsonl' = 12 }) 'grew'
    Assert-One 'log growth: a new file' @(Get-LogGrowthProblems -Before @{} -After @{ 'b.jsonl' = 1 }) 'new log file'

    $exeProc = [pscustomobject]@{ ProcessId = 10; ParentProcessId = 4; ExecutablePath = 'C:\t\install\1.0.0\MediaStation.exe'; CommandLine = '"C:\t\install\1.0.0\MediaStation.exe"' }
    $elsewhere = [pscustomobject]@{ ProcessId = 11; ParentProcessId = 4; ExecutablePath = 'C:\other\MediaStation.exe'; CommandLine = '' }
    Assert-Case 'preflight: nothing runs' ((Get-PreflightReason -MutexExists $false -Processes @() -TempRoot 'C:\t') -eq '')
    Assert-Case 'preflight: an exe under the temp folder is free' ((Get-PreflightReason -MutexExists $false -Processes @($exeProc) -TempRoot 'C:\t') -eq '')
    Assert-Case 'preflight: an exe elsewhere stops it' ((Get-PreflightReason -MutexExists $false -Processes @($elsewhere) -TempRoot 'C:\t') -like 'MediaStation.exe already runs*')
    Assert-Case 'preflight: a held mutex stops it' ((Get-PreflightReason -MutexExists $true -Processes @() -TempRoot 'C:\t') -like '*mutex*')

    # install.json and the user's log, as in check-install.
    $jsonDir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-supervise-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $jsonDir -Force)
        $jsonPath = Join-Path $jsonDir 'install.json'
        [System.IO.File]::WriteAllText($jsonPath, '{"schemaVersion":1,"dataRoot":"C:\\t\\data","taskName":"T"}', $utf8)
        Assert-Case 'install.json: a correct file' (@(Get-InstallJsonProblems -Path $jsonPath -DataRoot 'C:\t\data' -TaskName 'T').Count -eq 0)
        Assert-One 'install.json: another dataRoot' @(Get-InstallJsonProblems -Path $jsonPath -DataRoot 'C:\u\data' -TaskName 'T') 'dataRoot'
        [System.IO.File]::WriteAllText($jsonPath, '{"schemaVersion":2}', $utf8)
        Assert-Case 'install.json: the invalid file of run I has problems' (@(Get-InstallJsonProblems -Path $jsonPath -DataRoot 'C:\t\data' -TaskName 'T').Count -ge 1)

        # The check's own config: only the given tile, no tile of the user's apps.json.
        Write-CheckConfig -DataRoot $jsonDir -Apps @([ordered]@{ type = 'native'; id = $NativeAppId; category = 'video'; title = 'Supervise check'; icon = 'supervise-check.png'; exe = 'C:\t\standin\sdl-app-standin.exe'; args = @() })
        $written = Get-Content -LiteralPath (Join-Path $jsonDir 'config\apps.json') -Raw -Encoding UTF8 | ConvertFrom-Json
        Assert-Case 'config: one tile, the stand-in, no args' (@($written.apps).Count -eq 1 -and $written.apps[0].id -ceq $NativeAppId -and @($written.apps[0].args).Count -eq 0)
        Assert-Case 'config: input.json and settings.json come with it' ((Test-Path -LiteralPath (Join-Path $jsonDir 'config\input.json')) -and (Test-Path -LiteralPath (Join-Path $jsonDir 'config\settings.json')))
        $bytes = [System.IO.File]::ReadAllBytes((Join-Path $jsonDir 'config\apps.json'))
        Assert-Case 'config: apps.json has no BOM' (-not ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF))
    }
    finally { if (Test-Path -LiteralPath $jsonDir) { Remove-Item -LiteralPath $jsonDir -Recurse -Force -ErrorAction SilentlyContinue } }
    $userLines = @('{"ts":"2026-11-25T12:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"1.0.0","pid":100,"args":[]}}')
    Assert-One 'user log: a start of a check pid' @(Get-UserLogStartProblems -Lines $userLines -Since $before -Pids @(100, 300)) 'pid 100'
    Assert-Case 'user log: the pid of another process' (@(Get-UserLogStartProblems -Lines $userLines -Since $before -Pids @(200)).Count -eq 0)

    # Window lookup by class with a title (11.4, E2E attempt 1): a real top-level window with a non-empty title must be found by class and pid alone.
    # Passing $null as the title searched for windows with an EMPTY title only, so run A's second stand-in was never found and the dialog check of runs W and L saw nothing.
    $probe = [SuperviseCheck.Native]::CreateWindowExW(0, 'Static', 'selftest window', 0x10000000, 0, 0, 10, 10, [IntPtr]::Zero, [IntPtr]::Zero, [IntPtr]::Zero, [IntPtr]::Zero)
    try {
        Assert-Case 'window lookup: the probe window was created' ($probe -ne [IntPtr]::Zero)
        Assert-Case 'window lookup: a window with a title is found by class and its owner pid' (Test-WindowOfPid -WindowClass 'Static' -ProcessId $PID)
        Assert-Case 'window lookup: another pid does not own it' (-not (Test-WindowOfPid -WindowClass 'Static' -ProcessId 1))
        Assert-Case 'window lookup: another class does not match' (-not (Test-WindowOfPid -WindowClass 'SuperviseCheckNoSuchClass' -ProcessId $PID))
    }
    finally { if ($probe -ne [IntPtr]::Zero) { [void][SuperviseCheck.Native]::DestroyWindow($probe) } }

    # The check's ports and ids against the user's apps.json sample (a fixed list of what the user has): none is shared.
    Assert-Case 'isolation: the check shares no appId or port with the apps of the user' (@('netflix', 'chrome-test', 'moonlight-pc', 'plex') -cnotcontains $NativeAppId -and @('netflix', 'chrome-test', 'moonlight-pc', 'plex') -cnotcontains $NetflixAppId -and @(9223, 9224, 9236) -notcontains $NetflixPort -and @('netflix', 'chrome-test', 'moonlight-pc', 'plex') -cnotcontains $SlowAppId)

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    # -Pass, -Fail, -Na and -CouldNot are the steps with that result (a result of a step that ended), -Why the reason code of a step by id.
    function Get-RunStepLines {
        param([string[]]$Pass = @(), [string[]]$Fail = @(), [string[]]$Na = @(), [string[]]$CouldNot = @(), [hashtable]$Why = @{}, [string[]]$Begun = @(), [string[]]$NotApplicable = @(), [string]$Reason = '')
        $resultMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Pass) { $resultMap[$id] = 'PASS' }
        foreach ($id in $Fail) { $resultMap[$id] = 'FAIL' }
        foreach ($id in $Na) { $resultMap[$id] = 'NOT-APPLICABLE' }
        foreach ($id in $CouldNot) { $resultMap[$id] = 'COULD-NOT-RUN' }
        $reasonMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($id in @($Why.Keys)) { $reasonMap[[string]$id] = [string]$Why[$id] }
        # Not `$begun`: a variable name has no case, so it would be the parameter $Begun.
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Begun) { [void]$begunSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $resultMap -Reasons $reasonMap -Begun $begunSet -NotApplicable $NotApplicable -Reason $Reason -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{}, [bool]$InOrder = $true)
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $problems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $problems.Count -eq 0 -and $InOrder) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($problems -join ' | ')], before the VERDICT line $InOrder"
    }
    $allIds = @($Steps)
    $withoutNetflix = @($allIds | Where-Object { $_ -cne '12' -and $_ -cne '14' })
    $naPair = @('12', '14')
    $nsWhy = @{ '12' = 'not-selected'; '14' = 'not-selected' }
    $nsTail = @{ '12' = 'NOT-APPLICABLE not-selected'; '14' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: a full run with -Netflix' (Get-RunStepLines -Pass $allIds -Begun $allIds) 'PASS'
    Assert-StepLines 'steps: a full run without -Netflix' (Get-RunStepLines -Pass $withoutNetflix -Na $naPair -Why $nsWhy -Begun $allIds -NotApplicable $naPair) 'PASS' $nsTail
    Assert-StepLines 'steps: run F not applicable (port busy)' (Get-RunStepLines -Pass @($withoutNetflix | Where-Object { $_ -cne '10' }) -Na @('10', '12', '14') -Why @{ '10' = 'busy'; '12' = 'not-selected'; '14' = 'not-selected' } -Begun $allIds -NotApplicable $naPair) 'PASS' @{ '10' = 'COULD-NOT-RUN busy'; '12' = 'NOT-APPLICABLE not-selected'; '14' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: run F not applicable and no reason fits' (Get-RunStepLines -Pass @($withoutNetflix | Where-Object { $_ -cne '10' }) -Na @('10', '12', '14') -Why $nsWhy -Begun $allIds -NotApplicable $naPair) 'PASS' @{ '10' = 'FAIL'; '12' = 'NOT-APPLICABLE not-selected'; '14' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: no run scored in step 11' (Get-RunStepLines -Pass @($withoutNetflix | Where-Object { $_ -cne '11' }) -Na $naPair -Why $nsWhy -Fail @('11') -Begun $allIds -NotApplicable $naPair) 'PASS' (@{ '11' = 'FAIL' } + $nsTail)
    Assert-StepLines 'steps: a limit screen in step 12' (Get-RunStepLines -Pass $withoutNetflix -Na $naPair -Why @{ '12' = 'limit'; '14' = 'limit' } -Begun $allIds) 'PASS' @{ '12' = 'COULD-NOT-RUN limit'; '14' = 'COULD-NOT-RUN limit' }
    Assert-StepLines 'steps: step 12 did not run and no reason fits' (Get-RunStepLines -Pass $withoutNetflix -Na $naPair -Begun $allIds) 'PASS' @{ '12' = 'FAIL'; '14' = 'FAIL' }
    Assert-StepLines 'steps: a problem in step 7' (Get-RunStepLines -Pass @($withoutNetflix | Where-Object { $_ -cne '7' }) -Fail @('7') -Na $naPair -Why $nsWhy -Begun $allIds -NotApplicable $naPair) 'PASS' (@{ '7' = 'FAIL' } + $nsTail)
    Assert-StepLines 'steps: no package' (Get-RunStepLines -Pass @('0', '16') -Fail @('1') -Begun @('1', '16') -NotApplicable $naPair) 'FAIL' (@{ '0' = 'PASS'; '16' = 'PASS' } + $nsTail)
    Assert-StepLines 'steps: run aborted in step 5' (Get-RunStepLines -Pass @('0', '1', '2', '3', '4', '16') -Begun @('1', '2', '3', '4', '5', '16') -NotApplicable $naPair) 'FAIL' (@{ '0' = 'PASS'; '1' = 'PASS'; '2' = 'PASS'; '3' = 'PASS'; '4' = 'PASS'; '16' = 'PASS' } + $nsTail)
    Assert-StepLines 'steps: a cleanup problem' (Get-RunStepLines -Pass @($withoutNetflix | Where-Object { $_ -cne '16' }) -Fail @('16') -Na $naPair -Why $nsWhy -Begun $allIds -NotApplicable $naPair) 'PASS' (@{ '16' = 'FAIL' } + $nsTail)
    Assert-StepLines 'steps: lock' (Get-RunStepLines -NotApplicable $naPair -Reason 'lock') 'COULD-NOT-RUN lock' $nsTail
    Assert-StepLines 'steps: busy' (Get-RunStepLines -NotApplicable $naPair -Reason 'busy') 'COULD-NOT-RUN busy' $nsTail
    Assert-StepLines 'steps: no step began and no reason fits' (Get-RunStepLines -NotApplicable $naPair) 'FAIL' $nsTail

    # AD-22: the reason code of the texts of a step that is not applicable.
    foreach ($case in @(
            @{ Name = 'a busy port'; Texts = @('port 9233 is busy'); Code = 'busy' },
            @{ Name = 'no profile of the user'; Texts = @('no profiles\netflix in the data of the user (nothing to copy)'); Code = 'no-profile' },
            @{ Name = 'the limit screen'; Texts = @('Netflix shows its screen limit; the check did not touch the page'); Code = 'limit' },
            @{ Name = 'no Edge'; Texts = @('Edge is not installed'); Code = 'no-hardware:edge' },
            @{ Name = 'no pageHello has no reason'; Texts = @('no pageHello within 60 s of OK (login, a limit screen or the page did not load); nothing was done on the page'); Code = '' },
            @{ Name = 'the first text that has a code'; Texts = @('step 12 did not run', 'port 9239 is busy'); Code = 'busy' },
            @{ Name = 'no Edge before a busy port'; Texts = @('Edge is not installed', 'port 9239 is busy'); Code = 'no-hardware:edge' },
            @{ Name = 'a row of another check gives none'; Texts = @('the gate has 1 tile, so there is no other profile to pick', 'expected one MediaStation process, found 2.', 'elevation refused (x).'); Code = '' })) {
        $code = Get-SuperviseStepReason -Reasons $case.Texts
        Assert-Case "step reason: $($case.Name)" ($code -ceq $case.Code) "[$($case.Texts -join ' | ')] gave '$code', expected '$($case.Code)'"
    }

    # AD-22: this script as a child of this edition on a foreground.lock that this process holds. The lock is the first step of the preflight and the run creates
    # nothing before it, so the child ends at once: exit 2, one VERDICT line, no logs and no evidence folder. The preflight with a held mutex stays in-process
    # (the child would reject a real start of MediaStation on this machine).
    $lockWork = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-supervise-selftest-lock-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $lockWork -Force)
        $lockFile = Join-Path $lockWork 'foreground.lock'
        [System.IO.File]::WriteAllText($lockFile, (@{ pid = $PID; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress))
        $childOut = @()
        $childCode = -1
        $childNote = ''
        if ((Get-ForegroundLockState -Path $lockFile -OwnerPid 0) -cne 'held') { $childNote = 'the lock file is not held; the child was not started' }
        else {
            $edition = (Get-Process -Id $PID).Path
            $savedPreference = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try {
                $childOut = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -LockPath $lockFile -LockWaitMinutes 0 -LogsDir (Join-Path $lockWork 'logs') -EvidenceDir (Join-Path $lockWork 'evidence') 2>&1 | ForEach-Object { [string]$_ })
                $childCode = $LASTEXITCODE
            }
            finally { $ErrorActionPreference = $savedPreference }
            $childNote = "exit $childCode, output [$($childOut -join ' | ')]"
        }
        $verdicts = @($childOut | Where-Object { $_.StartsWith('VERDICT ', [StringComparison]::Ordinal) })
        $stepLines = @($childOut | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $seenVerdict = $false
        $lateStep = $false
        foreach ($childLine in $childOut) {
            if ($childLine.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $childLine.StartsWith('STEP ', [StringComparison]::Ordinal)) { $lateStep = $true }
        }
        $noFolders = -not (Test-Path -LiteralPath (Join-Path $lockWork 'evidence')) -and -not (Test-Path -LiteralPath (Join-Path $lockWork 'logs'))
        Assert-Case 'held foreground.lock' ($childCode -eq 2 -and $verdicts.Count -eq 1 -and $verdicts[0] -ceq 'VERDICT could not run: foreground.lock still held after 0 minutes' -and $noFolders) $(if ($childNote -like 'the lock file is not held*') { $childNote } else { "$childNote, evidence or logs folder left: $(-not $noFolders)" })
        if ($childNote -like 'the lock file is not held*') { Assert-Case 'steps: held foreground.lock' $false $childNote }
        else { Assert-StepLines 'steps: held foreground.lock' $stepLines 'COULD-NOT-RUN lock' @{ '12' = 'NOT-APPLICABLE not-selected'; '14' = 'NOT-APPLICABLE not-selected' } ($seenVerdict -and -not $lateStep) }
    }
    finally { if (Test-Path -LiteralPath $lockWork) { Remove-Item -LiteralPath $lockWork -Recurse -Force -ErrorAction SilentlyContinue } }

    Write-Host ''
    if ($failed.Count -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $failed.Count, $script:caseNo) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseNo) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# --- Live run ---

$failures = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $failures
$stepResults = $stepRecord.Results
$stepsBegun = $stepRecord.Begun
$stepReasons = $stepRecord.Reasons
$remarks = New-Object System.Collections.Generic.List[string]
$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$unique = "$stamp-$PID"
$localApp = [Environment]::GetFolderPath('LocalApplicationData')
$tmp = Join-Path $localApp "Temp\ms-check-supervise-$unique"
$taskName = "MediaStation-Check-$unique"
$version = "0.0.0-check.$stamp"
$userDataRoot = Join-Path $localApp 'MediaStation'
$dataRoot = Join-Path $tmp 'data'
$checkLogsDir = Join-Path $dataRoot 'logs'
$installRoot = Join-Path $tmp 'install'
$versionDir = Join-Path $installRoot $version
$exePath = Join-Path $versionDir 'MediaStation.exe'
# Ticket 11.11: the second version (N+1) of the same package for the handoff of run H; the name follows the rule of the package name of install.ps1.
$versionNext = "0.0.1-check.$stamp"
$versionDirNext = Join-Path $installRoot $versionNext
$exePathNext = Join-Path $versionDirNext 'MediaStation.exe'
$standinDir = Join-Path $tmp 'standin'
$standinExe = Join-Path $standinDir 'sdl-app-standin.exe'
$user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('supervise-evidence-' + $stamp) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $stepsJsonl -LockPath $LockPath -LockWaitMinutes $LockWaitMinutes

function Get-RunOf {
    # The run of one supervisor pid, from the log of the check.
    param([int]$SupervisorPid)
    return Find-RunOfPid -Runs @(Split-SupervisorRuns -Entries (Read-CheckLog -Folder $checkLogsDir)) -SupervisorPid $SupervisorPid
}

function Get-LogSizes {
    $sizes = @{}
    if (Test-Path -LiteralPath $checkLogsDir -PathType Container) { foreach ($file in @(Get-ChildItem -LiteralPath $checkLogsDir -File)) { $sizes[$file.Name] = [int64]$file.Length } }
    return $sizes
}

function Get-SEntries {
    param([int]$SupervisorPid, [string]$Msg = '')
    $run = Get-RunOf -SupervisorPid $SupervisorPid
    if ($null -eq $run) { return @() }
    return @($run.SEntries | Where-Object { $Msg.Length -eq 0 -or $_.msg -ceq $Msg })
}

function Get-ChildEntries {
    # All entries of the child when $Msg is empty.
    param([int]$ChildPid, [string]$Msg = '')
    $child = Find-ChildOfPid -Runs @(Split-SupervisorRuns -Entries (Read-CheckLog -Folder $checkLogsDir)) -ChildPid $ChildPid
    if ($null -eq $child) { return @() }
    return @($child.Entries | Where-Object { $Msg.Length -eq 0 -or $_.msg -ceq $Msg })
}

function Wait-TaskDone {
    # The task has run since $Since and is not running any more; returns its LastTaskResult, or $null on a timeout.
    param([DateTimeOffset]$Since, [double]$Seconds = 60)
    $done = Wait-For -Seconds $Seconds -Condition {
        $info = Get-ScheduledTaskInfo -TaskName $taskName
        ([DateTimeOffset]$info.LastRunTime) -ge $Since -and (Get-ScheduledTask -TaskName $taskName).State -ne 'Running'
    }
    if (-not $done) { return $null }
    return [int](Get-ScheduledTaskInfo -TaskName $taskName).LastTaskResult
}

function Close-ShellWindow {
    # Closes the main window of a child the way a user would.
    param([int]$ChildPid)
    $process = Get-Process -Id $ChildPid -ErrorAction SilentlyContinue
    if ($null -eq $process) { return }
    if (-not (Wait-For -Seconds 20 -Condition { $process.Refresh(); $process.MainWindowHandle -ne [IntPtr]::Zero })) { Note 'the child has no main window yet; closing it anyway' }
    [void]$process.CloseMainWindow()
}

function Wait-SupervisorEnded {
    param([int]$SupervisorPid, [double]$Seconds = 60)
    return (Wait-For -Seconds $Seconds -What "the supervisor $SupervisorPid ends" -Condition { $null -eq (Get-Process -Id $SupervisorPid -ErrorAction SilentlyContinue) })
}


function Get-ForegroundPid {
    [uint32]$windowPid = 0
    [void][SuperviseCheck.Native]::GetWindowThreadProcessId([SuperviseCheck.Native]::GetForegroundWindow(), [ref]$windowPid)
    return [int]$windowPid
}

# The sampler of run K: one sample of the process list every 250 ms while a wait runs.
$script:samplerS = 0
$script:samplerP = 0
$script:samples = New-Object System.Collections.Generic.List[object]

function Get-ProcessSample {
    $all = @(Get-CimInstance Win32_Process)
    $under = @(Get-ProcessesUnder -Folder $tmp -Processes $all)
    return [pscustomobject]@{
        Utc = [DateTimeOffset]::UtcNow.ToString('o')
        Children = @($under | Where-Object { [string]$_.Name -ieq 'MediaStation.exe' -and [int]$_.ParentProcessId -eq $script:samplerS }).Count
        StandIns = @($under | Where-Object { [string]$_.Name -ieq 'sdl-app-standin.exe' }).Count
        PAlive = (@($all | Where-Object { [int]$_.ProcessId -eq $script:samplerP }).Count -eq 1)
    }
}

function Wait-Sampled {
    # Wait-For that takes a sample first on every pass while the sampler is on (the supervisor and the stand-in are known).
    param([scriptblock]$Condition, [double]$Seconds = 10, [string]$What = '')
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($Seconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        if ($script:samplerS -gt 0 -and $script:samplerP -gt 0) { $script:samples.Add((Get-ProcessSample)) }
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 250
    }
    if (& $Condition) { return $true }
    if ($What.Length -gt 0) { Note "timeout: $What" }
    return $false
}

function Stop-AllOfCheck {
    return (Stop-ProcessesUnder -Folder $tmp)
}

function Get-LiveWebView2Tree {
    # One snapshot of the process list, the WebView2 processes of the child found by parentage (Get-WebView2Tree).
    param([int]$ChildPid)
    return (Get-WebView2Tree -Processes @(Get-CimInstance Win32_Process) -ChildPid $ChildPid)
}

function Stop-RenderersOf {
    # Kills the renderers of a tree found by Get-WebView2Tree (descendants of the child of this check, never found by name alone); returns how many.
    param([object]$Tree)
    $killed = 0
    foreach ($renderer in @($Tree.Renderers)) {
        try { Stop-Process -Id ([int]$renderer.ProcessId) -Force -ErrorAction Stop; $killed++ } catch { Note "could not stop the renderer $($renderer.ProcessId): $($_.Exception.Message)" }
    }
    return $killed
}


function Test-ProcessIsStandIn {
    # The pid is a stand-in of this check: its exe is under <tmp>\standin. Nothing else is ever killed by run A.
    param([int]$ProcessId)
    $process = @(Get-CimInstance Win32_Process -Filter "ProcessId=$ProcessId") | Select-Object -First 1
    return ($null -ne $process -and (Test-PathUnderFolder -Path ([string]$process.ExecutablePath) -Folder $standinDir))
}

function Get-NotApplicableReasons {
    # Why step 12 cannot run here (empty when it can).
    $reasons = New-Object System.Collections.Generic.List[string]
    if (-not (Test-Path -LiteralPath (Join-Path $userDataRoot 'profiles\netflix') -PathType Container)) { $reasons.Add('no profiles\netflix in the data of the user (nothing to copy)') }
    $edgeFound = $false
    foreach ($root in @($env:ProgramFiles, ${env:ProgramFiles(x86)})) {
        if (-not [string]::IsNullOrEmpty($root) -and (Test-Path -LiteralPath (Join-Path $root 'Microsoft\Edge\Application\msedge.exe'))) { $edgeFound = $true }
    }
    if (-not $edgeFound) { $reasons.Add('Edge is not installed') }
    $listeners = @([System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object { $_.Port -eq $NetflixPort })
    if ($listeners.Count -gt 0) { $reasons.Add("port $NetflixPort is busy") }
    return $reasons.ToArray()
}

# --- Preflight (before anything is built) ---

$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
$mutexProbe = $null
$mutexExists = [System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)
if ($mutexExists) { $mutexProbe.Dispose() }
$running = @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'")
# $tmp does not exist yet, so any running MediaStation.exe (also a leftover of an earlier run of this check) stops the run.
$preflight = Get-PreflightReason -MutexExists $mutexExists -Processes $running -TempRoot $tmp
if ($preflight) { Stop-CouldNotRun $preflight -StepReason 'busy' }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
$configDir = Join-Path $userDataRoot 'config'
$configHashBefore = Get-FolderHash -Folder $configDir
# Ticket 11.23 (P3): the profiles of the user are compared by a manifest (name, length, write time), not by bytes: the folder is gigabytes.
$profilesDir = Join-Path $userDataRoot 'profiles'
$profilesManifestBefore = Get-FolderManifest -Folder $profilesDir
$userFoldersAbsent = @($DataFolders | Where-Object { -not (Test-Path -LiteralPath (Join-Path $userDataRoot $_)) })
$installRootExisted = Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation')
$netflixReasons = @()
$slowReasons = @(Get-SlowRunNotApplicableReasons)
$interceptorF = $null
# What the check must leave as it found it (AD-13): no certificate and no Edge policy changes, read again in the cleanup.
$trustBefore = Get-TrustSnapshot
if ($Netflix) { $netflixReasons = @(Get-NotApplicableReasons) }
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '0 preflight'; status = 'pass'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; version = $version; task = $taskName; tmp = $tmp; configHash = $configHashBefore; profilesManifest = $profilesManifestBefore.Hash; profilesFiles = $profilesManifestBefore.Files; programsFolderExisted = $installRootExisted; userFoldersAbsent = $userFoldersAbsent; netflixRequested = [bool]$Netflix; netflixNotApplicable = $netflixReasons })
Save-StepResult -Id '0'
Note ("machine {0} / {1} / {2}; version {3}; task {4}" -f $env:COMPUTERNAME, $board.Product, $system.Model, $version, $taskName)
$notBefore = [DateTimeOffset]::UtcNow.AddSeconds(-1)
$mutex = $null
$instanceEvent = $null
$taskRegistered = $false
$allowedK = @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')
$allowedW = @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing', 'webView2StartFailed')
$allowedU = @('mutexUnavailable', 'instanceRejected')
$allowedR = @('webViewProcessFailed', 'shellFailed', 'shellSendFailed', 'supervisorChildExited', 'mutexAbandoned', 'appIconMissing')
$allowedA = @('supervisorChildExited', 'mutexAbandoned', 'appIconMissing')
$allowedL = $allowedW + @('navigationFailed')
# Run H (ticket 11.11): the one expected error is the negative `--apply-version`, exactly one of them is checked by Get-HandoffOldRunProblems.
$netflixSkip = ''
$stepH2Reason = ''
# Run F is run K's restart with a browser tile: the same warnings (the supervisor's own exit of the killed child).
$allowedF = $allowedK
$runsToScore = @{}
# Ticket 11.23 (P2): the steps that checked nothing; with no problem they make the verdict `could not run`, never PASS.
$couldNotRunSteps = New-Object System.Collections.Generic.List[string]

try {
    [void](New-Item -ItemType Directory -Path $tmp -Force)

    # --- 1. Package and the stand-in app ---
    Add-StepBegin -Id '1'
    $found = New-Found
    $pkgDir = Join-Path $tmp 'pkg'
    $pkg = Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $version, '-OutDir', $pkgDir)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'package-output.txt'), [string[]]$pkg.Output, $utf8)
    $zip = Join-Path $pkgDir "MediaStation-$version-win-x64.zip"
    if ($pkg.ExitCode -ne 0) { $found.Add("package.ps1 exit $($pkg.ExitCode)") }
    elseif (-not (Test-Path -LiteralPath $zip)) { $found.Add("no zip at $zip") }
    else {
        $productVersion = (Get-Item -LiteralPath (Join-Path $pkgDir "publish-$version\MediaStation.exe")).VersionInfo.ProductVersion
        if ($productVersion -cne $version) { $found.Add("ProductVersion '$productVersion', expected '$version'") }
    }
    # Ticket 11.11: the same package under a second version number (N+1), for run H.
    $pkgNext = Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $versionNext, '-OutDir', $pkgDir)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'package-next-output.txt'), [string[]]$pkgNext.Output, $utf8)
    $zipNext = Join-Path $pkgDir "MediaStation-$versionNext-win-x64.zip"
    if ($pkgNext.ExitCode -ne 0) { $found.Add("package.ps1 (version $versionNext) exit $($pkgNext.ExitCode)") }
    elseif (-not (Test-Path -LiteralPath $zipNext)) { $found.Add("no zip at $zipNext") }
    else {
        $productVersionNext = (Get-Item -LiteralPath (Join-Path $pkgDir "publish-$versionNext\MediaStation.exe")).VersionInfo.ProductVersion
        if ($productVersionNext -cne $versionNext) { $found.Add("ProductVersion of the second package '$productVersionNext', expected '$versionNext'") }
    }
    $standinProject = Join-Path $PSScriptRoot 'sdl-app-standin\sdl-app-standin.csproj'
    $build = @(& dotnet build $standinProject -c Release -o $standinDir 2>&1 | ForEach-Object { [string]$_ })
    $buildExit = $LASTEXITCODE
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'standin-build-output.txt'), [string[]]$build, $utf8)
    if ($buildExit -ne 0 -or -not (Test-Path -LiteralPath $standinExe)) { $found.Add("the stand-in app did not build (exit $buildExit)") }
    Complete-Step -Failures $failures -Name '1 package' -Found $found -Detail $zip
    Save-StepResult -Id '1' -Found $found
    if ($found.Count -gt 0) { throw 'no package or no stand-in, the next steps cannot run' }

    # --- 2. Install into the data root of the check ---
    Add-StepBegin -Id '2'
    $found = New-Found
    $install = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-DataRoot', $dataRoot, '-TaskName', $taskName)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'install-output.txt'), [string[]]$install.Output, $utf8)
    $taskRegistered = $null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)
    if ($install.ExitCode -ne 0) { $found.Add("install.ps1 exit $($install.ExitCode)") }
    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { $found.Add("no $exePath") }
    foreach ($name in $DataFolders) {
        if (-not (Test-Path -LiteralPath (Join-Path $dataRoot $name) -PathType Container)) { $found.Add("no $name\ in the data root $dataRoot") }
        if (Test-Path -LiteralPath (Join-Path $versionDir $name)) { $found.Add("$name\ is inside the version folder") }
        if ($userFoldersAbsent -contains $name -and (Test-Path -LiteralPath (Join-Path $userDataRoot $name))) { $found.Add("$name\ was created in the data of the user") }
    }
    foreach ($problem in (Get-InstallJsonProblems -Path (Join-Path $installRoot 'install.json') -DataRoot $dataRoot -TaskName $taskName)) { $found.Add($problem) }
    if (-not $taskRegistered) { $found.Add("the task $taskName is not registered") }
    else { foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePath -VersionDir $versionDir -User $user)) { $found.Add($problem) } }
    Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'native'; id = $NativeAppId; category = 'video'; title = 'Supervise check'; icon = 'supervise-check.png'; exe = $standinExe; args = @() })
    Set-CheckContext -LogsDir $checkLogsDir
    Complete-Step -Failures $failures -Name '2 install' -Found $found -Detail $versionDir
    Save-StepResult -Id '2' -Found $found
    if ($found.Count -gt 0 -and -not $taskRegistered) { throw 'the task is not registered, the runs cannot start' }

    # --- 3. Run K: kill the child three times ---
    Add-StepBegin -Id '3'
    $found = New-Found
    $markK = [DateTimeOffset]::UtcNow.AddSeconds(-1)
    Start-TestTask -TaskName $taskName
    $pair = $null
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child' -Condition { $script:pair = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pair.Supervisor -and $null -ne $script:pair.Child })) {
        $found.Add('no supervisor with a child of the version folder within 60 s')
    }
    else {
        $sPid = [int]$pair.Supervisor.ProcessId
        $currentPid = [int]$pair.Child.ProcessId
        Note "supervisor pid $sPid, child pid $currentPid"
        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the first child' -Condition { @(Get-ChildEntries -ChildPid $currentPid -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the first child within 60 s') }
        Send-ShellTileKey -App (Get-Process -Id $currentPid) -Vk 0x0D -Name 'OK (start the stand-in)'
        if (-not (Wait-For -Seconds 30 -What 'appWindowAttached of the stand-in' -Condition { @(Get-ChildEntries -ChildPid $currentPid -Msg 'appWindowAttached').Count -ge 1 })) { $found.Add('no appWindowAttached of the stand-in within 30 s of OK') }
        else {
            $attached = @(Get-ChildEntries -ChildPid $currentPid -Msg 'appWindowAttached')[0]
            $script:samplerS = $sPid
            $script:samplerP = [int]$attached.data.rootPid
            Note "stand-in window $($attached.data.hwnd), root pid $($attached.data.rootPid)"
            $measure = New-Object System.Collections.Generic.List[string]
            for ($n = 1; $n -le 3; $n++) {
                Stop-Process -Id $currentPid -Force
                Note "killed the child $currentPid (kill $n)"
                if (-not (Wait-Sampled -Seconds 30 -What "supervisorChildExited $n" -Condition { @(Get-SEntries -SupervisorPid $sPid -Msg 'supervisorChildExited').Count -ge $n })) { $found.Add("no supervisorChildExited #$n within 30 s of the kill"); break }
                if (-not (Wait-Sampled -Seconds 60 -What "superviseChildStarted $($n + 1)" -Condition { @(Get-SEntries -SupervisorPid $sPid -Msg 'superviseChildStarted').Count -ge $n + 1 })) { $found.Add("no new child after kill $n within 60 s"); break }
                $currentPid = [int]@(Get-SEntries -SupervisorPid $sPid -Msg 'superviseChildStarted')[-1].data.pid
                $pidNow = $currentPid
                if (-not (Wait-Sampled -Seconds 60 -What "snapshotPublished of child $($n + 1)" -Condition { @(Get-ChildEntries -ChildPid $pidNow -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add("no snapshotPublished of child $($n + 1) within 60 s") }
                if (-not (Wait-Sampled -Seconds 30 -What "appWindowAttached of child $($n + 1)" -Condition { @(Get-ChildEntries -ChildPid $pidNow -Msg 'appWindowAttached').Count -ge 1 })) { $found.Add("no appWindowAttached (adoption) of child $($n + 1) within 30 s") }
                Start-Sleep -Milliseconds 500
                $front = Get-ForegroundPid
                $who = if ($front -eq $currentPid) { 'child' } elseif ($front -eq $script:samplerP) { 'stand-in' } else { "other pid $front" }
                $measure.Add("restart ${n}: the window on top belongs to the $who")
            }
            foreach ($line in $measure) { Note "MEASURED $line" }
            $remarks.Add('Window on top after each restart (measured, not a gate): ' + ($measure -join '; '))
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '3 window on top'; status = 'measured'; detail = @($measure) })
            # The sampler stops before the window is closed: the product may stop the stand-in on a normal exit.
            $script:samplerS = 0
            Close-ShellWindow -ChildPid $currentPid
            if (-not (Wait-For -Seconds 60 -What 'the supervisor ends after the child closed' -Condition { $null -eq (Get-Process -Id $sPid -ErrorAction SilentlyContinue) })) { $found.Add('the supervisor did not end within 60 s of the last child closing') }
            $startsAtEnd = @(Get-SEntries -SupervisorPid $sPid -Msg 'superviseChildStarted').Count
            Start-Sleep -Seconds 10
            if (@(Get-SEntries -SupervisorPid $sPid -Msg 'superviseChildStarted').Count -ne $startsAtEnd -or @(Get-MediaStationProcessesUnder -Folder $versionDir).Count -ne 0) { $found.Add('something started or still runs 10 s after the intended end') }
            foreach ($problem in (Get-SamplingProblems -Samples @($script:samples.ToArray()))) { $found.Add($problem) }
            [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'samples-K.jsonl'), [string[]]@($script:samples | ForEach-Object { $_ | ConvertTo-Json -Compress }), $utf8)
            Note "samples: $($script:samples.Count)"
        }
        $result = Wait-TaskDone -Since $markK -Seconds 30
        if ($null -eq $result -or $result -ne 0) { $found.Add("LastTaskResult $result, expected 0") }
        $runK = Get-RunOf -SupervisorPid $sPid
        if ($null -eq $runK) { $found.Add('the log of the check has no run of this supervisor') }
        else {
            $runsToScore['K'] = $runK
            foreach ($problem in (Get-RestartRunProblems -Run $runK -Version $version -NotBefore $notBefore -AppId $NativeAppId -MaxDelayMs $MaxDelayMs)) { $found.Add($problem) }
        }
    }
    Complete-Step -Failures $failures -Name '3 run K (kill and restart)' -Found $found
    Save-StepResult -Id '3' -Found $found
    [void](Stop-AllOfCheck)

    # --- 4. Run W: the shell cannot start ---
    Add-StepBegin -Id '4'
    $found = New-Found
    $webView2 = Join-Path $dataRoot 'webview2'
    $dialogOwners = New-Object System.Collections.Generic.List[int]
    $detailW = 'no child scored'
    try {
        if (Test-Path -LiteralPath $webView2) { Remove-Item -LiteralPath $webView2 -Recurse -Force }
        [System.IO.File]::WriteAllBytes($webView2, [byte[]]@())
    }
    catch { $found.Add("could not make $webView2 an empty file: $($_.Exception.Message)") }
    if ($found.Count -eq 0) {
        $markW = [DateTimeOffset]::UtcNow.AddSeconds(-1)
        Start-TestTask -TaskName $taskName
        $sPidW = 0
        if (-not (Wait-For -Seconds 60 -What 'the start entry of the supervisor (run W)' -Condition { $script:sPidW = Get-SupervisorPidSince -Since $markW; $script:sPidW -gt 0 })) { $found.Add('no start entry of a supervisor within 60 s') }
        else {
            $removedAtW = $null
            $readyChildW = 0
            $sampleDialogs = {
                foreach ($owner in (Get-DialogOwnerPids)) { $dialogOwners.Add($owner) }
                if ($null -eq $removedAtW -and @(Get-SEntries -SupervisorPid $sPidW -Msg 'supervisorChildExited').Count -ge 2) {
                    # Inside the 2 s backoff after the second failure: the next child can create the folder.
                    Remove-Item -LiteralPath $webView2 -Force
                    $script:removedAtW = [DateTimeOffset]::UtcNow
                    Note 'removed the webview2 file after the second supervisorChildExited'
                }
                # Ticket 11.23 (DW-323): the wait is for the state of the supervisor (a child that started after the restore reported readiness), not for a snapshotPublished.
                $script:readyChildW = Get-RestoredReadyChildPid -SEntries @(Get-SEntries -SupervisorPid $sPidW) -RestoredAt $removedAtW
                return ($readyChildW -gt 0)
            }
            if (-not (Wait-For -Seconds 120 -What 'the first working child of run W' -Condition $sampleDialogs)) { $found.Add('no child showed the home screen within 120 s of the start') }
            Close-ShellWindow -ChildPid $(if ($readyChildW -gt 0) { $readyChildW } else { [int]@(Get-SEntries -SupervisorPid $sPidW -Msg 'superviseChildStarted')[-1].data.pid })
            if (-not (Wait-SupervisorEnded -SupervisorPid $sPidW -Seconds 60)) { $found.Add('the supervisor did not end within 60 s of the child closing') }
            $result = Wait-TaskDone -Since $markW -Seconds 30
            if ($null -eq $result -or $result -ne 0) { $found.Add("LastTaskResult $result, expected 0") }
            $runW = Get-RunOf -SupervisorPid $sPidW
            if ($null -eq $runW) { $found.Add('the log of the check has no run of this supervisor') }
            else {
                $runsToScore['W'] = $runW
                foreach ($problem in (Get-ShellFailureRunProblems -Run $runW -Version $version -NotBefore $notBefore -MaxDelayMs $MaxDelayMs)) { $found.Add($problem) }
                $detailW = "scored $(@($runW.Children).Count) children: $([Math]::Max(0, @($runW.Children).Count - 1)) failed without snapshotPublished, ready child after the restore: pid $readyChildW"
                Note "run W: $detailW"
                foreach ($problem in (Get-DialogProblems -DialogOwners @($dialogOwners.ToArray()) -ChildPids @($runW.Children | ForEach-Object { $_.Pid }))) { $found.Add($problem) }
            }
        }
    }
    if (Test-Path -LiteralPath $webView2 -PathType Leaf) { Remove-Item -LiteralPath $webView2 -Force -ErrorAction SilentlyContinue }
    Complete-Step -Failures $failures -Name '4 run W (shell start fails, no dialog)' -Found $found -Detail $detailW
    Save-StepResult -Id '4' -Found $found
    [void](Stop-AllOfCheck)

    # --- 5. Run U: the instance mutex is not available ---
    Add-StepBegin -Id '5'
    $found = New-Found
    $instanceEvent = New-Object System.Threading.EventWaitHandle($false, [System.Threading.EventResetMode]::ManualReset, $MutexName)
    $markU = [DateTimeOffset]::UtcNow.AddSeconds(-1)
    Start-TestTask -TaskName $taskName
    $sPidU = 0
    if (-not (Wait-For -Seconds 60 -What 'the start entry of the supervisor (run U)' -Condition { $script:sPidU = Get-SupervisorPidSince -Since $markU; $script:sPidU -gt 0 })) { $found.Add('no start entry of a supervisor within 60 s') }
    else {
        if (-not (Wait-SupervisorEnded -SupervisorPid $sPidU -Seconds 60)) { $found.Add('the supervisor did not end within 60 s of the rejected child') }
        $result = Wait-TaskDone -Since $markU -Seconds 30
        if ($null -eq $result -or $result -ne 3) { $found.Add("LastTaskResult $result, expected 3") }
        Start-Sleep -Seconds 3
        $runU = Get-RunOf -SupervisorPid $sPidU
        if ($null -eq $runU) { $found.Add('the log of the check has no run of this supervisor') }
        else {
            $runsToScore['U'] = $runU
            foreach ($problem in (Get-RejectedRunProblems -Run $runU -Version $version -NotBefore $notBefore)) { $found.Add($problem) }
        }
    }
    $instanceEvent.Dispose()
    $instanceEvent = $null
    Complete-Step -Failures $failures -Name '5 run U (instance mutex unavailable)' -Found $found
    Save-StepResult -Id '5' -Found $found
    [void](Stop-AllOfCheck)

    # --- 6. Run I: install.json invalid ---
    Add-StepBegin -Id '6'
    $found = New-Found
    $installJson = Join-Path $installRoot 'install.json'
    [System.IO.File]::WriteAllText($installJson, '{"schemaVersion":2}', $utf8)
    $sizesBefore = Get-LogSizes
    $markI = [DateTimeOffset]::UtcNow.AddSeconds(-1)
    Start-TestTask -TaskName $taskName
    $result = Wait-TaskDone -Since $markI -Seconds 45
    if ($null -eq $result -or $result -ne 10) { $found.Add("LastTaskResult $result, expected 10 (InstallInvalid)") }
    Start-Sleep -Seconds 2
    foreach ($problem in (Get-LogGrowthProblems -Before $sizesBefore -After (Get-LogSizes))) { $found.Add("the log of the check: $problem") }
    if (@(Get-ProcessesUnder -Folder $tmp).Count -ne 0) { $found.Add('a process of the check runs although install.json is invalid') }
    $repair = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-DataRoot', $dataRoot, '-TaskName', $taskName)
    if ($repair.ExitCode -ne 0) { $found.Add("the repairing install.ps1 exit $($repair.ExitCode)") }
    foreach ($problem in (Get-InstallJsonProblems -Path $installJson -DataRoot $dataRoot -TaskName $taskName)) { $found.Add("after the repair: $problem") }
    Complete-Step -Failures $failures -Name '6 run I (install.json invalid)' -Found $found
    Save-StepResult -Id '6' -Found $found

    # --- 7. Run R: the WebView2 of the shell fails (renderer twice, then the browser process) ---
    Add-StepBegin -Id '7'
    $found = New-Found
    Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'native'; id = $NativeAppId; category = 'video'; title = 'Supervise check'; icon = 'supervise-check.png'; exe = $standinExe; args = @() })
    $markR = [DateTimeOffset]::UtcNow.AddSeconds(-1)
    Start-TestTask -TaskName $taskName
    $pairR = $null
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child (run R)' -Condition { $script:pairR = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pairR.Supervisor -and $null -ne $script:pairR.Child })) { $found.Add('no supervisor with a child of the version folder within 60 s') }
    else {
        $sPidR = [int]$pairR.Supervisor.ProcessId
        $rc1 = [int]$pairR.Child.ProcessId
        Note "run R: supervisor pid $sPidR, child pid $rc1"
        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the first child (run R)' -Condition { @(Get-ChildEntries -ChildPid $rc1 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the first child within 60 s') }
        if (-not (Wait-For -Seconds 30 -What 'shellReady of the first child (run R)' -Condition { @(Get-ChildEntries -ChildPid $rc1 -Msg 'shellReady').Count -ge 1 })) { $found.Add('no shellReady of the first child within 30 s') }
        $script:treeR = $null
        if (-not (Wait-For -Seconds 30 -What 'the WebView2 browser process and a renderer under the child (run R)' -Condition { $t = Get-LiveWebView2Tree -ChildPid $rc1; if ($null -ne $t.Browser -and @($t.Renderers).Count -ge 1) { $script:treeR = $t; $true } else { $false } })) {
            $found.Add('no WebView2 browser process with a renderer under the first child within 30 s (found by parent pid, never by name)')
        }
        else {
            # R1: the renderers die, the shell is reloaded and the child lives on.
            $killedR1 = Stop-RenderersOf -Tree $script:treeR
            Note "R1: killed $killedR1 renderer(s) of the WebView2 browser process $($script:treeR.Browser.ProcessId) of child $rc1"
            if ($killedR1 -lt 1) { $found.Add('R1: no renderer could be stopped') }
            if (-not (Wait-For -Seconds 30 -What 'webViewProcessFailed of R1' -Condition { @(Get-ChildEntries -ChildPid $rc1 -Msg 'webViewProcessFailed').Count -ge 1 })) { $found.Add('R1: no webViewProcessFailed within 30 s of the kill') }
            if (-not (Wait-For -Seconds 30 -What 'shellReady after the reload' -Condition { @(Get-ChildEntries -ChildPid $rc1 -Msg 'shellReady').Count -ge 2 })) { $found.Add('R1: no shellReady after the reload within 30 s') }
            if (-not (Get-Process -Id $rc1 -ErrorAction SilentlyContinue)) { $found.Add('R1: the child is gone after the first renderer failure (it should have reloaded the shell)') }
            if (@(Get-SEntries -SupervisorPid $sPidR -Msg 'supervisorChildExited').Count -ne 0) { $found.Add('R1: the supervisor restarted the child after the first renderer failure') }
            # R2: the renderers of the reloaded page die again within 60 s: the child ends with 11 and the supervisor restarts it.
            Start-Sleep -Seconds 2
            $script:treeR2 = $null
            if (-not (Wait-For -Seconds 20 -What 'a renderer of the reloaded shell' -Condition { $t = Get-LiveWebView2Tree -ChildPid $rc1; if ($null -ne $t.Browser -and @($t.Renderers).Count -ge 1) { $script:treeR2 = $t; $true } else { $false } })) {
                $found.Add('R2: no renderer of the reloaded shell within 20 s')
            }
            else {
                $killedR2 = Stop-RenderersOf -Tree $script:treeR2
                Note "R2: killed $killedR2 renderer(s) of child $rc1"
                if (-not (Wait-For -Seconds 30 -What 'supervisorChildExited of R2' -Condition { @(Get-SEntries -SupervisorPid $sPidR -Msg 'supervisorChildExited').Count -ge 1 })) { $found.Add('R2: no supervisorChildExited within 30 s of the second kill') }
                if (-not (Wait-For -Seconds 60 -What 'the second child (run R)' -Condition { @(Get-SEntries -SupervisorPid $sPidR -Msg 'superviseChildStarted').Count -ge 2 })) { $found.Add('R2: no new child within 60 s') }
                else {
                    $rc2 = [int]@(Get-SEntries -SupervisorPid $sPidR -Msg 'superviseChildStarted')[-1].data.pid
                    if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the second child (run R)' -Condition { @(Get-ChildEntries -ChildPid $rc2 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('R2: no snapshotPublished of the second child within 60 s (the home screen did not come back)') }
                    if (-not (Wait-For -Seconds 30 -What 'shellReady of the second child (run R)' -Condition { @(Get-ChildEntries -ChildPid $rc2 -Msg 'shellReady').Count -ge 1 })) { $found.Add('R2: no shellReady of the second child within 30 s') }
                    # R3: the WebView2 browser process of the second child dies; taskkill /T takes the tree of that process only.
                    $script:treeR3 = $null
                    if (-not (Wait-For -Seconds 30 -What 'the WebView2 browser process of the second child' -Condition { $t = Get-LiveWebView2Tree -ChildPid $rc2; if ($null -ne $t.Browser) { $script:treeR3 = $t; $true } else { $false } })) { $found.Add('R3: no WebView2 browser process under the second child within 30 s') }
                    else {
                        $browserR3 = [int]$script:treeR3.Browser.ProcessId
                        $taskkill = Start-Process -FilePath 'taskkill.exe' -ArgumentList @('/T', '/F', '/PID', [string]$browserR3) -WindowStyle Hidden -Wait -PassThru
                        Note "R3: taskkill /T /F /PID $browserR3 (the WebView2 browser process of child $rc2), exit $($taskkill.ExitCode)"
                        if (-not (Wait-For -Seconds 30 -What 'supervisorChildExited of R3' -Condition { @(Get-SEntries -SupervisorPid $sPidR -Msg 'supervisorChildExited').Count -ge 2 })) { $found.Add('R3: no second supervisorChildExited within 30 s of the kill') }
                        if (-not (Wait-For -Seconds 60 -What 'the third child (run R)' -Condition { @(Get-SEntries -SupervisorPid $sPidR -Msg 'superviseChildStarted').Count -ge 3 })) { $found.Add('R3: no third child within 60 s') }
                        else {
                            $rc3 = [int]@(Get-SEntries -SupervisorPid $sPidR -Msg 'superviseChildStarted')[-1].data.pid
                            if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the third child (run R)' -Condition { @(Get-ChildEntries -ChildPid $rc3 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('R3: no snapshotPublished of the third child within 60 s (the home screen did not come back)') }
                            Close-ShellWindow -ChildPid $rc3
                        }
                    }
                }
            }
            if (-not (Wait-SupervisorEnded -SupervisorPid $sPidR -Seconds 60)) { $found.Add('the supervisor did not end within 60 s of the last child closing') }
            $result = Wait-TaskDone -Since $markR -Seconds 30
            if ($null -eq $result -or $result -ne 0) { $found.Add("LastTaskResult $result, expected 0") }
        }
        $runR = Get-RunOf -SupervisorPid $sPidR
        if ($null -eq $runR) { $found.Add('the log of the check has no run of this supervisor') }
        else {
            $runsToScore['R'] = $runR
            foreach ($problem in (Get-WebViewFailureRunProblems -Run $runR -Version $version -NotBefore $notBefore -MaxDelayMs $MaxDelayMs)) { $found.Add($problem) }
        }
    }
    Complete-Step -Failures $failures -Name '7 run R (WebView2 of the shell fails)' -Found $found
    Save-StepResult -Id '7' -Found $found
    [void](Stop-AllOfCheck)

    # --- 8. Run A: the process of the app dies in Foreground and in Background ---
    Add-StepBegin -Id '8'
    $found = New-Found
    $markA = [DateTimeOffset]::UtcNow.AddSeconds(-1)
    Start-TestTask -TaskName $taskName
    $pairA = $null
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child (run A)' -Condition { $script:pairA = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pairA.Supervisor -and $null -ne $script:pairA.Child })) { $found.Add('no supervisor with a child of the version folder within 60 s') }
    else {
        $sPidA = [int]$pairA.Supervisor.ProcessId
        $ac1 = [int]$pairA.Child.ProcessId
        Note "run A: supervisor pid $sPidA, child pid $ac1"
        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the first child (run A)' -Condition { @(Get-ChildEntries -ChildPid $ac1 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the first child within 60 s') }
        Send-ShellTileKey -App (Get-Process -Id $ac1) -Vk 0x0D -Name 'OK (start the stand-in)'
        if (-not (Wait-For -Seconds 30 -What 'appWindowAttached of the stand-in (run A)' -Condition { @(Get-ChildEntries -ChildPid $ac1 -Msg 'appWindowAttached').Count -ge 1 })) { $found.Add('no appWindowAttached of the stand-in within 30 s of OK') }
        else {
            # A1: the stand-in of the first child dies in Foreground.
            $p1 = [int]@(Get-ChildEntries -ChildPid $ac1 -Msg 'appWindowAttached')[0].data.rootPid
            if (-not (Test-ProcessIsStandIn -ProcessId $p1)) { $found.Add("A1: pid $p1 is not a stand-in under $standinDir, so it is not stopped") }
            else {
                Stop-Process -Id $p1 -Force
                Note "A1: killed the stand-in $p1 (Foreground)"
                if (-not (Wait-For -Seconds 15 -What 'the entries of the death (A1)' -Condition { @(Get-ChildEntries -ChildPid $ac1 -Msg 'processExited').Count -ge 1 -and @(Get-ChildEntries -ChildPid $ac1 -Msg 'appStateChanged' | Where-Object { Test-FailedStateEntry -Entry $_ }).Count -ge 1 })) { $found.Add('A1: no processExited and warn appStateChanged to failed within 15 s of the kill') }
                Start-Sleep -Seconds 6
                # A2: a stand-in of the check, adopted by the next child after the check kills this one, dies in Background.
                $standin2 = Start-Process -FilePath $standinExe -WorkingDirectory $standinDir -PassThru
                $p2 = [int]$standin2.Id
                Note "A2: started a stand-in of the check, pid $p2"
                if (-not (Wait-For -Seconds 15 -What 'the window of the second stand-in' -Condition { Test-WindowOfPid -WindowClass 'SDL_app' -ProcessId $p2 })) { $found.Add('A2: the second stand-in showed no SDL_app window within 15 s') }
                else {
                    Stop-Process -Id $ac1 -Force
                    Note "A2: killed the child $ac1"
                    if (-not (Wait-For -Seconds 30 -What 'supervisorChildExited (A2)' -Condition { @(Get-SEntries -SupervisorPid $sPidA -Msg 'supervisorChildExited').Count -ge 1 })) { $found.Add('A2: no supervisorChildExited within 30 s of the kill of the child') }
                    if (-not (Wait-For -Seconds 60 -What 'the second child (run A)' -Condition { @(Get-SEntries -SupervisorPid $sPidA -Msg 'superviseChildStarted').Count -ge 2 })) { $found.Add('A2: no new child within 60 s') }
                    else {
                        $ac2 = [int]@(Get-SEntries -SupervisorPid $sPidA -Msg 'superviseChildStarted')[-1].data.pid
                        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the second child (run A)' -Condition { @(Get-ChildEntries -ChildPid $ac2 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('A2: no snapshotPublished of the second child within 60 s') }
                        if (-not (Wait-For -Seconds 30 -What 'appWindowAttached (adoption) of the second child' -Condition { @(Get-ChildEntries -ChildPid $ac2 -Msg 'appWindowAttached').Count -ge 1 })) { $found.Add('A2: no appWindowAttached (adoption) of the second child within 30 s') }
                        else {
                            if (-not (Test-ProcessIsStandIn -ProcessId $p2)) { $found.Add("A2: pid $p2 is not a stand-in under $standinDir, so it is not stopped") }
                            else {
                                Stop-Process -Id $p2 -Force
                                Note "A2: killed the adopted stand-in $p2 (Background)"
                                if (-not (Wait-For -Seconds 15 -What 'the entries of the death (A2)' -Condition { @(Get-ChildEntries -ChildPid $ac2 -Msg 'processExited').Count -ge 1 -and @(Get-ChildEntries -ChildPid $ac2 -Msg 'appStateChanged' | Where-Object { Test-FailedStateEntry -Entry $_ }).Count -ge 1 })) { $found.Add('A2: no processExited and warn appStateChanged to failed within 15 s of the kill') }
                                Start-Sleep -Seconds 6
                            }
                            if (@(Get-SEntries -SupervisorPid $sPidA -Msg 'supervisorChildExited').Count -ne 1) { $found.Add('A2: the supervisor logged another supervisorChildExited than the one of the kill of the child (the death of the stand-in restarted the child)') }
                            Close-ShellWindow -ChildPid $ac2
                        }
                    }
                }
            }
        }
        if (-not (Wait-SupervisorEnded -SupervisorPid $sPidA -Seconds 60)) { $found.Add('the supervisor did not end within 60 s of the last child closing') }
        $result = Wait-TaskDone -Since $markA -Seconds 30
        if ($null -eq $result -or $result -ne 0) { $found.Add("LastTaskResult $result, expected 0") }
        $runA = Get-RunOf -SupervisorPid $sPidA
        if ($null -eq $runA) { $found.Add('the log of the check has no run of this supervisor') }
        else {
            $runsToScore['A'] = $runA
            foreach ($problem in (Get-ProcessDeathRunProblems -Run $runA -Version $version -NotBefore $notBefore -AppId $NativeAppId -MaxDelayMs $MaxDelayMs)) { $found.Add($problem) }
        }
    }
    Complete-Step -Failures $failures -Name '8 run A (app process dies)' -Found $found
    Save-StepResult -Id '8' -Found $found
    [void](Stop-AllOfCheck)

    # --- 9. Run L: the shell document does not load ---
    Add-StepBegin -Id '9'
    $found = New-Found
    $shellIndex = Join-Path $versionDir 'shell\index.html'
    $shellOff = $shellIndex + '.check-off'
    $dialogOwnersL = New-Object System.Collections.Generic.List[int]
    $detailL = 'no child scored'
    try {
        if (-not (Test-Path -LiteralPath $shellIndex -PathType Leaf)) { throw "no $shellIndex (the shell files of the package)" }
        Move-Item -LiteralPath $shellIndex -Destination $shellOff -Force
    }
    catch { $found.Add("could not move the shell document away: $($_.Exception.Message)") }
    if ($found.Count -eq 0) {
        $markL = [DateTimeOffset]::UtcNow.AddSeconds(-1)
        Start-TestTask -TaskName $taskName
        $sPidL = 0
        if (-not (Wait-For -Seconds 60 -What 'the start entry of the supervisor (run L)' -Condition { $script:sPidL = Get-SupervisorPidSince -Since $markL; $script:sPidL -gt 0 })) { $found.Add('no start entry of a supervisor within 60 s') }
        else {
            $restoredAtL = $null
            $readyChildL = 0
            $sampleDialogsL = {
                foreach ($owner in (Get-DialogOwnerPids)) { $dialogOwnersL.Add($owner) }
                if ($null -eq $restoredAtL -and @(Get-SEntries -SupervisorPid $sPidL -Msg 'supervisorChildExited').Count -ge 2) {
                    # Inside the 2 s backoff after the second failure: the next child finds the document.
                    Move-Item -LiteralPath $shellOff -Destination $shellIndex -Force
                    $script:restoredAtL = [DateTimeOffset]::UtcNow
                    Note 'restored index.html after the second supervisorChildExited'
                }
                # Ticket 11.23 (DW-323): a failing child logged snapshotPublished before its navigationFailed (the product sent a snapshot to a page that was not loaded), so that entry
                # ended the wait at once and the file was never restored. The wait is for the state of the supervisor: a child that started after the restore reported readiness.
                $script:readyChildL = Get-RestoredReadyChildPid -SEntries @(Get-SEntries -SupervisorPid $sPidL) -RestoredAt $restoredAtL
                return ($readyChildL -gt 0)
            }
            if (-not (Wait-For -Seconds 120 -What 'the first working child of run L' -Condition $sampleDialogsL)) { $found.Add('no child showed the home screen within 120 s of the start') }
            Close-ShellWindow -ChildPid $(if ($readyChildL -gt 0) { $readyChildL } else { [int]@(Get-SEntries -SupervisorPid $sPidL -Msg 'superviseChildStarted')[-1].data.pid })
            if (-not (Wait-SupervisorEnded -SupervisorPid $sPidL -Seconds 60)) { $found.Add('the supervisor did not end within 60 s of the child closing') }
            $result = Wait-TaskDone -Since $markL -Seconds 30
            if ($null -eq $result -or $result -ne 0) { $found.Add("LastTaskResult $result, expected 0") }
            $runL = Get-RunOf -SupervisorPid $sPidL
            if ($null -eq $runL) { $found.Add('the log of the check has no run of this supervisor') }
            else {
                $runsToScore['L'] = $runL
                foreach ($problem in (Get-ShellFailureRunProblems -Run $runL -Version $version -NotBefore $notBefore -MaxDelayMs $MaxDelayMs -DocumentMissing)) { $found.Add($problem) }
                $detailL = "scored $(@($runL.Children).Count) children: $([Math]::Max(0, @($runL.Children).Count - 1)) failed without snapshotPublished, ready child after the restore: pid $readyChildL"
                Note "run L: $detailL"
                foreach ($problem in (Get-DialogProblems -DialogOwners @($dialogOwnersL.ToArray()) -ChildPids @($runL.Children | ForEach-Object { $_.Pid }))) { $found.Add($problem) }
            }
        }
    }
    if (Test-Path -LiteralPath $shellOff -PathType Leaf) { try { Move-Item -LiteralPath $shellOff -Destination $shellIndex -Force } catch { $found.Add("could not restore index.html: $($_.Exception.Message)") } }
    Complete-Step -Failures $failures -Name '9 run L (shell document missing, no dialog)' -Found $found -Detail $detailL
    Save-StepResult -Id '9' -Found $found
    [void](Stop-AllOfCheck)

    # --- 10. Run F: the adoption window with a slow start page (ticket 11.5, AD-14 "Okno adopcji", AD-13 "Wlasne CDP kontroli") ---
    Add-StepBegin -Id '10'
    $found = New-Found
    if ($slowReasons.Count -gt 0) {
        $reasonF = $slowReasons -join '; '
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '10 run F'; status = 'notApplicable'; reason = $reasonF })
        Note "10 run F: notApplicable ($reasonF)"
        $remarks.Add("Step 10 (run F) not applicable: $reasonF")
        Save-StepResult -Id '10' -Found $found -Result 'NOT-APPLICABLE' -Reason (Get-SuperviseStepReason -Reasons $slowReasons)
    }
    else {
        try {
            [void](Write-SlowPageDriver -AppDir $versionDir -Service $SlowService)
            $slowOrigin = Get-SlowPageOrigin -Service $SlowService
            $slowProfile = Join-Path $dataRoot "profiles\$SlowAppId"
            Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'web'; id = $SlowAppId; category = 'video'; title = 'Supervise check slow page'; icon = 'supervise-check-web.png'; service = $SlowService; browser = 'edge'; cdpPort = $SlowPort })
            # The browser of the check and its interceptor stand before the task starts: the first child adopts a browser on about:blank, so its navigation to the
            # start page is held for 8 s with no race against the interceptor (AD-13 "Bez wyscigu").
            $browserF = Start-CheckBrowser -EdgeExe (Get-CheckEdgeExe) -ProfileDir $slowProfile -Port $SlowPort -CheckFolder $tmp -UserConfigDir $configDir
            $holdsFileF = Join-Path $evidenceDir 'fetch-holds-run-f.jsonl'
            $interceptorF = Start-FetchInterceptor -Port $SlowPort -Origin $slowOrigin -DelayMs 8000 -ScriptDir (Join-Path $tmp 'fetch') -HoldsFile $holdsFileF -ModulePath (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1')
            $edgeRootF = [int]$browserF.rootPid
            Note ("run F: check browser pid {0}, root {1}, port {2}, profile {3}; interceptor pid {4}, origin {5}, delay 8000 ms" -f $browserF.pid, $edgeRootF, $SlowPort, $slowProfile, $interceptorF.pid, $slowOrigin)
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '10 run F browser'; browserPid = $browserF.pid; rootPid = $edgeRootF; port = $SlowPort; profile = $slowProfile; arguments = @(Get-CheckBrowserArguments -ProfileDir $slowProfile -Port $SlowPort); interceptorPid = $interceptorF.pid; origin = $slowOrigin; delayMs = 8000 })
            $markF = [DateTimeOffset]::UtcNow.AddSeconds(-1)
            Start-TestTask -TaskName $taskName
            $pairF = $null
            if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child (run F)' -Condition { $script:pairF = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pairF.Supervisor -and $null -ne $script:pairF.Child })) { $found.Add('no supervisor with a child within 60 s') }
            else {
                $sPidF = [int]$pairF.Supervisor.ProcessId
                $f1 = [int]$pairF.Child.ProcessId
                if (-not (Wait-For -Seconds 60 -What 'snapshotPublished (run F)' -Condition { @(Get-ChildEntries -ChildPid $f1 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the first child within 60 s') }
                # No key: the first child adopts the browser of the check (the first window), and its navigation waits for the held document.
                if (-not (Wait-For -Seconds 60 -What 'appAdopted of the first child (run F)' -Condition { @(Get-ChildEntries -ChildPid $f1 -Msg 'appAdopted' | Where-Object { [string]$_.data.appId -ceq $SlowAppId }).Count -ge 1 })) { $found.Add('the first child did not adopt the browser of the check within 60 s') }
                elseif (-not (Wait-For -Seconds 60 -What 'pageSessionReady of the first child (run F)' -Condition { @(Get-ChildEntries -ChildPid $f1 -Msg 'pageSessionReady').Count -ge 1 })) { $found.Add('no pageSessionReady of the first child within 60 s of the adoption') }
                else {
                    $firstAdopted = @(Get-ChildEntries -ChildPid $f1 -Msg 'appAdopted' | Where-Object { [string]$_.data.appId -ceq $SlowAppId })[0]
                    Note ("run F: the first child adopted root {0}, window {1}" -f $firstAdopted.data.rootPid, $firstAdopted.data.hwnd)
                    Stop-Process -Id $f1 -Force
                    Note "killed the child $f1 (run F)"
                    # At once, before the next child exists: the tool's own CDP takes the page to about:blank, so the adoption has a foreign document to navigate back.
                    [void](Invoke-CheckPageEvaluate -Port $SlowPort -Expression "setTimeout(()=>{location.href='about:blank'},0); 'sent'")
                    if (-not (Wait-For -Seconds 15 -What 'the page of run F at about:blank' -Condition { try { ((Get-CheckPageUrl -Port $SlowPort) -eq 'about:blank') } catch { $false } })) { $found.Add('the page did not go to about:blank within 15 s of the kill') }
                    if (-not (Wait-For -Seconds 90 -What 'the second child (run F)' -Condition { @(Get-SEntries -SupervisorPid $sPidF -Msg 'superviseChildStarted').Count -ge 2 })) { $found.Add('no new child within 90 s of the kill') }
                    else {
                        $f2 = [int]@(Get-SEntries -SupervisorPid $sPidF -Msg 'superviseChildStarted')[-1].data.pid
                        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the second child' -Condition { @(Get-ChildEntries -ChildPid $f2 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the second child within 60 s') }
                        # OK at once after the shell is up, Back 500 ms later: both land in the wait for the slow page's hello.
                        Send-ShellTileKey -App (Get-Process -Id $f2) -Vk 0x0D -Name 'OK (no lead-in)' -NoLeadIn
                        Start-Sleep -Milliseconds 500
                        Note 'injected Back'
                        Send-Key -Vk 0x1B
                        if (-not (Wait-For -Seconds 15 -What 'backTimeout of the second child' -Condition { @(Get-ChildEntries -ChildPid $f2 -Msg 'backTimeout').Count -ge 1 })) { $found.Add('no backTimeout within 15 s of Back') }
                        if (-not (Wait-For -Seconds 60 -What 'pageSessionReady of the second child' -Condition { @(Get-ChildEntries -ChildPid $f2 -Msg 'pageSessionReady').Count -ge 1 })) { $found.Add('no pageSessionReady of the second child within 60 s') }
                        [void](Wait-For -Seconds 15 -What 'appAdopted, probeExisting and adoptionProbed of the second child' -Condition { @(Get-ChildEntries -ChildPid $f2 | Where-Object { $_.msg -ceq 'appAdopted' -or $_.msg -ceq 'probeExisting' -or $_.msg -ceq 'adoptionProbed' }).Count -ge 3 })
                        # One browser root on the profile, read while the child still runs (the check's browser is the only one: nothing was launched).
                        $rootsF = @(Get-ProcessesUnder -Folder $dataRoot | Where-Object { [string]$_.Name -ieq 'msedge.exe' -and ([string]$_.CommandLine) -notmatch '--type=' })
                        if ($rootsF.Count -ne 1) { $found.Add("$($rootsF.Count) browser roots on the profile of run F, expected 1") }
                        Close-ShellWindow -ChildPid $f2
                        if (-not (Wait-SupervisorEnded -SupervisorPid $sPidF -Seconds 60)) { $found.Add('the supervisor did not end within 60 s of the child closing') }
                        $runF = Get-RunOf -SupervisorPid $sPidF
                        if ($null -eq $runF) { $found.Add('the log of the check has no run of this supervisor') }
                        else {
                            $runsToScore['F'] = $runF
                            foreach ($problem in (Get-AdoptionWindowRunProblems -Run $runF -AppId $SlowAppId -EdgeRootPid $edgeRootF)) { $found.Add($problem) }
                            $windowF = Get-AdoptionWindowProblems -Entries @($runF.Children[1].Entries) -AppId $SlowAppId
                            $holdsF = @(Read-FetchHolds -HoldsFile $holdsFileF)
                            foreach ($problem in (Get-FetchHoldProblems -Holds $holdsF -Origin $slowOrigin -Expected 2 -MinHeldMs 8000)) { $found.Add($problem) }
                            Note ("run F: OK branch {0}, backTimeout x{1}, *Dropped with adoptionPending x{2}, held documents x{3}" -f $windowF.Branch, $windowF.BackTimeouts, $windowF.Dropped, $holdsF.Count)
                            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '10 run F evidence'; edgeRootPid = $edgeRootF; okBranch = $windowF.Branch; backTimeouts = $windowF.BackTimeouts; droppedWithAdoptionPending = $windowF.Dropped; holds = $holdsF })
                        }
                    }
                }
            }
        }
        catch { $found.Add("run F aborted: $($_.Exception.Message)") }
        if ($null -ne $interceptorF) { Stop-FetchInterceptor -InterceptorPid $interceptorF.pid; $interceptorF = $null }
        Complete-Step -Failures $failures -Name '10 run F (adoption window, slow start page)' -Found $found
        Save-StepResult -Id '10' -Found $found
        [void](Stop-AllOfCheck)
    }

    # --- 11. Warnings of the runs ---
    Add-StepBegin -Id '11'
    $found = New-Found
    # Ticket 11.23 (P2): the step counts what it checked: the runs it scored, the warn/error entries it compared with the lists and the updateCheckFailed entries
    # (GitHub 403 or 429) it let through. A step that scored no run checked nothing, so it is `couldNotRun`, never `pass`.
    $levelRuns = 0
    $levelChecked = 0
    $levelExcepted = 0
    foreach ($entry in @(@('K', $allowedK), @('W', $allowedW), @('U', $allowedU), @('R', $allowedR), @('L', $allowedL), @('F', $allowedF))) {
        if (-not $runsToScore.ContainsKey($entry[0])) { continue }
        foreach ($problem in (Get-LevelProblems -Run $runsToScore[$entry[0]] -Allowed $entry[1])) { $found.Add("run $($entry[0]): $problem") }
        $counts = Get-LevelCounts -Run $runsToScore[$entry[0]]
        $levelRuns++
        $levelChecked += $counts.Checked
        $levelExcepted += $counts.Excepted
    }
    # Run A also lets the warn that entering Failed leaves (data.to is failed, found by the field) and needs exactly two of them.
    if ($runsToScore.ContainsKey('A')) {
        foreach ($problem in (Get-LevelProblems -Run $runsToScore['A'] -Allowed $allowedA -AllowFailedState)) { $found.Add("run A: $problem") }
        foreach ($problem in (Get-FailedStateCountProblems -Run $runsToScore['A'] -Expected 2)) { $found.Add("run A: $problem") }
        $counts = Get-LevelCounts -Run $runsToScore['A']
        $levelRuns++
        $levelChecked += $counts.Checked
        $levelExcepted += $counts.Excepted
    }
    $detail11 = "scored $levelRuns runs, checked $levelChecked warn/error entries, let through $levelExcepted updateCheckFailed (GitHub HTTP 403 or 429)"
    Note "11 warnings: $detail11"
    if ((Get-CheckedStepStatus -Checked $levelRuns -Problems $found.Count) -ceq 'couldNotRun') {
        $couldNotRunSteps.Add('11 warnings')
        Complete-Step -Failures $failures -Name '11 warnings' -Found $found -Detail "no run was scored, so no entry was checked ($detail11)" -Status 'couldNotRun'
        Save-StepResult -Id '11' -Found $found -Result 'FAIL'
    }
    else {
        Complete-Step -Failures $failures -Name '11 warnings' -Found $found -Detail $detail11
        Save-StepResult -Id '11' -Found $found
    }

    # --- 12. Netflix: the browser of a copied profile is adopted after a restart ---
    Add-StepBegin -Id '12'
    $found = New-Found
    if (-not $Netflix) {
        $netflixSkip = 'not requested (-Netflix)'
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '12 netflix'; status = 'notApplicable'; reason = 'not requested (-Netflix)' })
        Note '12 netflix: notApplicable (not requested)'
        Save-StepResult -Id '12' -Found $found -Result 'NOT-APPLICABLE' -Reason 'not-selected'
    }
    elseif ($netflixReasons.Count -gt 0) {
        $reason = $netflixReasons -join '; '
        $netflixSkip = $reason
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '12 netflix'; status = 'notApplicable'; reason = $reason })
        Note "12 netflix: notApplicable ($reason)"
        $remarks.Add("Step 12 (Netflix) not applicable: $reason")
        Save-StepResult -Id '12' -Found $found -Result 'NOT-APPLICABLE' -Reason (Get-SuperviseStepReason -Reasons $netflixReasons)
    }
    else {
        $naReason = ''
        try {
            Copy-NetflixProfile -Source (Join-Path $userDataRoot 'profiles\netflix') -Destination (Join-Path $dataRoot "profiles\$NetflixAppId")
            Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'web'; id = $NetflixAppId; category = 'video'; title = 'Supervise check Netflix'; icon = 'supervise-check-netflix.png'; service = 'netflix'; browser = 'edge'; cdpPort = $NetflixPort })
        }
        catch { $naReason = "the profile could not be copied: $($_.Exception.Message)" }
        if ($naReason.Length -eq 0) {
            $markN = [DateTimeOffset]::UtcNow.AddSeconds(-1)
            Start-TestTask -TaskName $taskName
            $pairN = $null
            if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child (Netflix)' -Condition { $script:pairN = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pairN.Supervisor -and $null -ne $script:pairN.Child })) { $found.Add('no supervisor with a child within 60 s') }
            else {
                $sPidN = [int]$pairN.Supervisor.ProcessId
                $c1 = [int]$pairN.Child.ProcessId
                if (-not (Wait-For -Seconds 60 -What 'snapshotPublished (Netflix)' -Condition { @(Get-ChildEntries -ChildPid $c1 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the first child within 60 s') }
                Send-ShellTileKey -App (Get-Process -Id $c1) -Vk 0x0D -Name 'OK (open the Netflix tile)'
                if (-not (Wait-For -Seconds 60 -What 'pageHello of the Netflix page' -Condition { @(Get-ChildEntries -ChildPid $c1 -Msg 'pageHello').Count -ge 1 })) {
                    $naReason = 'no pageHello within 60 s of OK (login, a limit screen or the page did not load); nothing was done on the page'
                }
                elseif (@(Get-ChildEntries -ChildPid $c1 -Msg 'pageScreen' | Where-Object { [string]$_.data.name -ceq 'limit' }).Count -gt 0) {
                    $naReason = 'Netflix shows its screen limit; the check did not touch the page'
                }
                else {
                    $first = @(Get-ChildEntries -ChildPid $c1 -Msg 'appWindowAttached' | Where-Object { [string]$_.data.appId -ceq $NetflixAppId }) | Select-Object -First 1
                    if ($null -eq $first) { $found.Add('no appWindowAttached of the Netflix tile in the first child') }
                    else {
                        Stop-Process -Id $c1 -Force
                        Note "killed the child $c1 (Netflix)"
                        if (-not (Wait-For -Seconds 90 -What 'a new child (Netflix)' -Condition { @(Get-SEntries -SupervisorPid $sPidN -Msg 'superviseChildStarted').Count -ge 2 })) { $found.Add('no new child within 90 s of the kill') }
                        else {
                            $c2 = [int]@(Get-SEntries -SupervisorPid $sPidN -Msg 'superviseChildStarted')[-1].data.pid
                            if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the new child' -Condition { @(Get-ChildEntries -ChildPid $c2 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the new child within 60 s') }
                            if (-not (Wait-For -Seconds 60 -What 'pageSessionReady of the new child' -Condition { @(Get-ChildEntries -ChildPid $c2 -Msg 'pageSessionReady').Count -ge 1 })) { $found.Add('no pageSessionReady of the new child within 60 s (the adopted page did not answer)') }
                            # `probeExisting` and `adoptionProbed` are logged by tasks of the probe, so they can lag behind `pageSessionReady`: wait for them before the entries are read once.
                            [void](Wait-For -Seconds 15 -What 'appAdopted, probeExisting and adoptionProbed of the new child' -Condition { @(Get-ChildEntries -ChildPid $c2 | Where-Object { $_.msg -ceq 'appAdopted' -or $_.msg -ceq 'probeExisting' -or $_.msg -ceq 'adoptionProbed' }).Count -ge 3 })
                            # The browser host logs a restart's adoption as `appAdopted`, not as `appWindowAttached` with `adopted: true` (the native host's entry).
                            foreach ($problem in (Get-BrowserAdoptionProblems -First $first -Entries @(Get-ChildEntries -ChildPid $c2) -AppId $NetflixAppId)) { $found.Add($problem) }
                            $roots = @(Get-ProcessesUnder -Folder $dataRoot | Where-Object { [string]$_.Name -ieq 'msedge.exe' -and ([string]$_.CommandLine) -notmatch '--type=' })
                            if ($roots.Count -ne 1) { $found.Add("$($roots.Count) browser roots on the copied profile, expected 1") }
                            Close-ShellWindow -ChildPid $c2
                            if (-not (Wait-SupervisorEnded -SupervisorPid $sPidN -Seconds 60)) { $found.Add('the supervisor did not end within 60 s of the child closing') }
                        }
                    }
                }
            }
            [void](Stop-AllOfCheck)
        }
        if ($naReason.Length -gt 0) { $netflixSkip = $naReason }
        if ($naReason.Length -gt 0 -and $found.Count -eq 0) {
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '12 netflix'; status = 'notApplicable'; reason = $naReason })
            Note "12 netflix: notApplicable ($naReason)"
            $remarks.Add("Step 12 (Netflix) not applicable: $naReason")
            Save-StepResult -Id '12' -Found $found -Result 'NOT-APPLICABLE' -Reason (Get-SuperviseStepReason -Reasons @($naReason))
        }
        else {
            Complete-Step -Failures $failures -Name '12 netflix' -Found $found
            Save-StepResult -Id '12' -Found $found
            if ($found.Count -gt 0) { $netflixSkip = 'step 12 failed' }
        }
    }

    # --- 13. Run H (ticket 11.11, AD-17): `--apply-version` over the running version N, the handoff of the supervisor to N+1 ---
    Add-StepBegin -Id '13'
    $found = New-Found
    $handoffSamples = New-Object System.Collections.Generic.List[object]
    $sPidH = 0
    $sNewH = 0
    try {
        # N+1 arrives as a folder of its own, the way a staged update puts it. Not through install.ps1: it would point the task at N+1 itself.
        $partialNext = Join-Path $installRoot ".$versionNext.partial-$([guid]::NewGuid().ToString('N'))"
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipNext, $partialNext)
        [System.IO.Directory]::Move($partialNext, $versionDirNext)
        if (-not (Test-Path -LiteralPath $exePathNext -PathType Leaf)) { throw "no $exePathNext after the extraction" }
        Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'native'; id = $NativeAppId; category = 'video'; title = 'Supervise check'; icon = 'supervise-check.png'; exe = $standinExe; args = @() })
        foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePath -VersionDir $versionDir -User $user)) { $found.Add("before the handoff: $problem") }
        $markH = [DateTimeOffset]::UtcNow.AddSeconds(-1)
        Start-TestTask -TaskName $taskName
        $pairH = $null
        if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child of N (run H)' -Condition { $script:pairH = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pairH.Supervisor -and $null -ne $script:pairH.Child })) {
            $found.Add('no supervisor with a child of the version folder N within 60 s')
        }
        else {
            $sPidH = [int]$pairH.Supervisor.ProcessId
            $c1H = [int]$pairH.Child.ProcessId
            Note "run H: supervisor pid $sPidH, child pid $c1H"
            if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the first child (run H)' -Condition { @(Get-ChildEntries -ChildPid $c1H -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the first child within 60 s') }
            if (-not (Wait-For -Seconds 15 -What 'readySignaled of the first child (run H)' -Condition { @(Get-ChildEntries -ChildPid $c1H -Msg 'readySignaled').Count -ge 1 })) { $found.Add('no readySignaled of the first child within 15 s of its home screen') }
            Send-ShellTileKey -App (Get-Process -Id $c1H) -Vk 0x0D -Name 'OK (start the stand-in)'
            if (-not (Wait-For -Seconds 30 -What 'appWindowAttached of the stand-in (run H)' -Condition { @(Get-ChildEntries -ChildPid $c1H -Msg 'appWindowAttached').Count -ge 1 })) { $found.Add('no appWindowAttached of the stand-in within 30 s of OK') }
            else {
                $attachedH = @(Get-ChildEntries -ChildPid $c1H -Msg 'appWindowAttached')[0]
                $standinPidH = [int]$attachedH.data.rootPid
                Note "run H: stand-in window $($attachedH.data.hwnd), root pid $standinPidH"
                $stagingRequest = Join-Path $dataRoot 'staging\apply-version.request.json'

                # The negative: a folder that does not exist is refused at once, nothing is left for the child and the task stays on N.
                $missing = Join-Path $installRoot '9.9.9-check-missing'
                $negative = Start-Process -FilePath $exePath -ArgumentList @('--apply-version', ('"' + $missing + '"')) -WorkingDirectory $versionDir -Wait -PassThru
                $negative.WaitForExit()
                Note "run H: --apply-version of a missing folder exited $($negative.ExitCode)"
                if ($negative.ExitCode -ne 16) { $found.Add("--apply-version of a missing folder exited $($negative.ExitCode), expected 16") }
                if (Test-Path -LiteralPath $stagingRequest) { $found.Add('the rejected --apply-version left a request file in staging') }
                foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePath -VersionDir $versionDir -User $user)) { $found.Add("after the rejected --apply-version: $problem") }
                if ($null -eq (Get-Process -Id $c1H -ErrorAction SilentlyContinue)) { $found.Add('the child of N died after the rejected --apply-version') }
                if ($null -eq (Get-Process -Id $sPidH -ErrorAction SilentlyContinue)) { $found.Add('the supervisor of N ended after the rejected --apply-version') }

                # The positive: N+1 over N. The child takes the request, ends with 15, the supervisor hands off and ends; the new supervisor adopts the stand-in.
                $positive = Start-Process -FilePath $exePath -ArgumentList @('--apply-version', ('"' + $versionDirNext + '"')) -WorkingDirectory $versionDir -Wait -PassThru
                $positive.WaitForExit()
                Note "run H: --apply-version of $versionNext exited $($positive.ExitCode)"
                if ($positive.ExitCode -ne 0) { $found.Add("--apply-version of the new version exited $($positive.ExitCode), expected 0") }
                # AD-17: the `breakaway` field of superviseHandoff says whether the old supervisor ends by itself or waits for the new one.
                $oldEndedAt = $null
                $seenAt = $null
                $handoffH = $null
                $refusedH = $false
                $deadlineH = [DateTimeOffset]::UtcNow.AddSeconds(120)
                while ([DateTimeOffset]::UtcNow -lt $deadlineH) {
                    $all = @(Get-CimInstance Win32_Process)
                    $mediaStationH = @(Get-ProcessesUnder -Folder $tmp -Processes $all | Where-Object { [string]$_.Name -ieq 'MediaStation.exe' })
                    $oldAlive = (@($all | Where-Object { [int]$_.ProcessId -eq $sPidH }).Count -eq 1)
                    if (-not $oldAlive -and $null -eq $oldEndedAt) { $oldEndedAt = [DateTimeOffset]::UtcNow; Note 'run H: the old supervisor ended' }
                    $handoffSamples.Add([pscustomobject]@{
                        Utc = [DateTimeOffset]::UtcNow.ToString('o')
                        PAlive = (@($all | Where-Object { [int]$_.ProcessId -eq $standinPidH }).Count -eq 1)
                        Children = @($mediaStationH | Where-Object { ([string]$_.CommandLine) -notmatch '--supervise' -and ([string]$_.CommandLine) -notmatch '--apply-version' }).Count
                        OldAlive = $oldAlive
                        NewSupervisors = @($mediaStationH | Where-Object { [int]$_.ProcessId -ne $sPidH -and ([string]$_.CommandLine) -match '--supervise' }).Count
                    })
                    if ($null -eq $handoffH -and $handoffSamples[$handoffSamples.Count - 1].NewSupervisors -ge 1) {
                        $handoffH = @(Get-SEntries -SupervisorPid $sPidH -Msg 'superviseHandoff') | Select-Object -First 1
                        if ($null -ne $handoffH) { $seenAt = [DateTimeOffset]::UtcNow; $refusedH = Test-SwitchRefused -SwitchEntry $handoffH; Note "run H: superviseHandoff, breakaway $($handoffH.data.breakaway)" }
                    }
                    if (Test-HandoffSamplingDone -Refused $refusedH -OldEndedAt $oldEndedAt -SeenAt $seenAt -Now ([DateTimeOffset]::UtcNow)) { break }
                    Start-Sleep -Milliseconds 250
                }
                if ($null -eq $handoffH) { $found.Add('no superviseHandoff within 120 s of --apply-version') }
                if (-not $refusedH -and $null -eq $oldEndedAt) { $found.Add('the old supervisor did not end within 120 s of --apply-version') }
                [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'samples-H.jsonl'), [string[]]@($handoffSamples | ForEach-Object { $_ | ConvertTo-Json -Compress }), $utf8)
                foreach ($problem in (Get-HandoffSamplingProblems -Samples @($handoffSamples.ToArray()) -Breakaway (-not $refusedH))) { $found.Add($problem) }

                $pairNewH = $null
                if (-not (Wait-For -Seconds 60 -What 'the new supervisor with its child (run H)' -Condition { $script:pairNewH = Find-SupervisorPair -Folder $versionDirNext; $null -ne $script:pairNewH.Supervisor -and $null -ne $script:pairNewH.Child })) {
                    $found.Add('no supervisor with a child of the version folder N+1 within 60 s of the handoff')
                }
                else {
                    $sNewH = [int]$pairNewH.Supervisor.ProcessId
                    $c2H = [int]$pairNewH.Child.ProcessId
                    Note "run H: new supervisor pid $sNewH, child pid $c2H"
                    if (([string]$pairNewH.Supervisor.CommandLine) -notmatch ('--supervise\s+--rollback-to\s+' + [regex]::Escape($version) + '\s*$')) { $found.Add("the new supervisor has the command line '$($pairNewH.Supervisor.CommandLine)', expected one that ends with --supervise --rollback-to $version") }
                    # What must hold is survival, not a parent link: WMI keeps the pid of the creator as ParentProcessId after it ended, so a new supervisor
                    # started by the old one always shows it. The sampling above proves that the new supervisor lived on after the old one ended.
                    foreach ($problem in (Get-NewSupervisorProblems -OldPid $sPidH -NewPid $sNewH -OldAlive ($null -ne (Get-Process -Id $sPidH -ErrorAction SilentlyContinue)) -NewParentPid ([int]$pairNewH.Supervisor.ParentProcessId) -Breakaway (-not $refusedH))) { $found.Add($problem) }
                    if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the new child (run H)' -Condition { @(Get-ChildEntries -ChildPid $c2H -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the child of N+1 within 60 s') }
                    if (-not (Wait-For -Seconds 30 -What 'appWindowAttached of the new child (run H)' -Condition { @(Get-ChildEntries -ChildPid $c2H -Msg 'appWindowAttached').Count -ge 1 })) { $found.Add('no appWindowAttached (adoption) of the child of N+1 within 30 s') }
                    if (-not (Wait-For -Seconds 15 -What 'readySignaled of the new child (run H)' -Condition { @(Get-ChildEntries -ChildPid $c2H -Msg 'readySignaled').Count -ge 1 })) { $found.Add('no readySignaled of the child of N+1 within 15 s of its home screen') }
                    foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePathNext -VersionDir $versionDirNext -User $user)) { $found.Add("after the handoff: $problem") }
                    if (-not $refusedH) {
                        $resultH = Wait-TaskDone -Since $markH -Seconds 30
                        if ($null -eq $resultH -or $resultH -ne 0) { $found.Add("LastTaskResult $resultH after the handoff, expected 0 (the old supervisor ended on purpose)") }
                    }
                    Close-ShellWindow -ChildPid $c2H
                    if (-not (Wait-SupervisorEnded -SupervisorPid $sNewH -Seconds 60)) { $found.Add('the new supervisor did not end within 60 s of the child closing') }
                    if ($refusedH) {
                        # The old supervisor waits for the new one and ends with its code; the task instance is done only then.
                        if (-not (Wait-SupervisorEnded -SupervisorPid $sPidH -Seconds 60)) { $found.Add('the old supervisor did not end within 60 s of the end of the new one') }
                        $resultH = Wait-TaskDone -Since $markH -Seconds 30
                        if ($null -eq $resultH -or $resultH -ne 0) { $found.Add("LastTaskResult $resultH after the new supervisor ended, expected 0 (its code, passed on by the old one)") }
                    }
                }
                $oldRunH = Get-RunOf -SupervisorPid $sPidH
                $newRunH = if ($sNewH -gt 0) { Get-RunOf -SupervisorPid $sNewH } else { $null }
                if ($null -eq $oldRunH -or $null -eq $newRunH) { $found.Add('the log of the check has no run of the old or the new supervisor') }
                else {
                    $runsToScore['H'] = $oldRunH
                    $runsToScore['H-new'] = $newRunH
                    foreach ($problem in (Get-HandoffRunProblems -OldRun $oldRunH -NewRun $newRunH -VersionFrom $version -VersionTo $versionNext -AppId $NativeAppId -NotBefore $notBefore -MaxDelayMs $MaxDelayMs)) { $found.Add($problem) }
                    foreach ($problem in (Get-LevelProblems -Run $oldRunH -Allowed $AllowedH)) { $found.Add("old supervisor: $problem") }
                    foreach ($problem in (Get-LevelProblems -Run $newRunH -Allowed $AllowedH)) { $found.Add("new supervisor: $problem") }
                }
            }
        }
    }
    catch { $found.Add("run H aborted: $($_.Exception.Message)") }
    Complete-Step -Failures $failures -Name '13 run H (--apply-version, the handoff to the new version)' -Found $found
    Save-StepResult -Id '13' -Found $found
    [void](Stop-AllOfCheck)

    # --- 14. Run H2 (only with -Netflix): the handoff back to N; the browser of the copied Netflix profile is adopted after it (best effort, nothing is done on the page) ---
    Add-StepBegin -Id '14'
    $found = New-Found
    if (-not $Netflix -or $netflixSkip.Length -gt 0) {
        $stepH2Reason = if (-not $Netflix) { 'not requested (-Netflix)' } else { "step 12 did not run on the copy of the Netflix profile: $netflixSkip" }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '14 run H2 (netflix after a handoff)'; status = 'notApplicable'; reason = $stepH2Reason })
        Note "14 run H2: notApplicable ($stepH2Reason)"
        if ($Netflix) { $remarks.Add("Step 14 (Netflix after a handoff) not applicable: $stepH2Reason") }
        # Without -Netflix the reason is not-selected; after a step 12 that did not run it is the reason of step 12; after a step 12 that failed it is none, and none gives FAIL in Write-RunSteps.
        $h2Code = if (-not $Netflix) { 'not-selected' } elseif ($stepReasons.ContainsKey('12')) { [string]$stepReasons['12'] } else { '' }
        Save-StepResult -Id '14' -Found $found -Result 'NOT-APPLICABLE' -Reason $h2Code
    }
    else {
        $naReasonH2 = ''
        $sA = 0
        $sB = 0
        try {
            Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'web'; id = $NetflixAppId; category = 'video'; title = 'Supervise check Netflix'; icon = 'supervise-check-netflix.png'; service = 'netflix'; browser = 'edge'; cdpPort = $NetflixPort })
            $markH2 = [DateTimeOffset]::UtcNow.AddSeconds(-1)
            Start-TestTask -TaskName $taskName
            $pairA = $null
            if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child of N+1 (run H2)' -Condition { $script:pairA = Find-SupervisorPair -Folder $versionDirNext; $null -ne $script:pairA.Supervisor -and $null -ne $script:pairA.Child })) { $found.Add('no supervisor with a child of the version folder N+1 within 60 s (the task did not start the new version)') }
            else {
                $sA = [int]$pairA.Supervisor.ProcessId
                $c1 = [int]$pairA.Child.ProcessId
                if (-not (Wait-For -Seconds 60 -What 'snapshotPublished (run H2)' -Condition { @(Get-ChildEntries -ChildPid $c1 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the first child within 60 s') }
                Send-ShellTileKey -App (Get-Process -Id $c1) -Vk 0x0D -Name 'OK (open the Netflix tile)'
                if (-not (Wait-For -Seconds 60 -What 'pageHello of the Netflix page (run H2)' -Condition { @(Get-ChildEntries -ChildPid $c1 -Msg 'pageHello').Count -ge 1 })) {
                    $naReasonH2 = 'no pageHello within 60 s of OK (login, a limit screen or the page did not load); nothing was done on the page'
                }
                elseif (@(Get-ChildEntries -ChildPid $c1 -Msg 'pageScreen' | Where-Object { [string]$_.data.name -ceq 'limit' }).Count -gt 0) {
                    $naReasonH2 = 'Netflix shows its screen limit; the check did not touch the page'
                }
                else {
                    $firstH2 = @(Get-ChildEntries -ChildPid $c1 -Msg 'appWindowAttached' | Where-Object { [string]$_.data.appId -ceq $NetflixAppId }) | Select-Object -First 1
                    if ($null -eq $firstH2) { $found.Add('no appWindowAttached of the Netflix tile in the first child') }
                    else {
                        $back = Start-Process -FilePath $exePathNext -ArgumentList @('--apply-version', ('"' + $versionDir + '"')) -WorkingDirectory $versionDirNext -Wait -PassThru
                        $back.WaitForExit()
                        Note "run H2: --apply-version of $version exited $($back.ExitCode)"
                        if ($back.ExitCode -ne 0) { $found.Add("--apply-version back to N exited $($back.ExitCode), expected 0") }
                        $script:handoffH2 = $null
                        if (-not (Wait-For -Seconds 60 -What 'superviseHandoff of the supervisor of N+1 (run H2)' -Condition { $script:handoffH2 = @(Get-SEntries -SupervisorPid $sA -Msg 'superviseHandoff') | Select-Object -First 1; $null -ne $script:handoffH2 })) { $found.Add('no superviseHandoff of the supervisor of N+1 within 60 s of --apply-version') }
                        $refusedH2 = Test-SwitchRefused -SwitchEntry $script:handoffH2
                        if (-not $refusedH2 -and -not (Wait-SupervisorEnded -SupervisorPid $sA -Seconds 60)) { $found.Add('the supervisor of N+1 did not end within 60 s of --apply-version') }
                        $pairB = $null
                        if (-not (Wait-For -Seconds 60 -What 'the new supervisor with its child of N (run H2)' -Condition { $script:pairB = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pairB.Supervisor -and $null -ne $script:pairB.Child })) { $found.Add('no supervisor with a child of the version folder N within 60 s of the handoff') }
                        else {
                            $sB = [int]$pairB.Supervisor.ProcessId
                            $c2 = [int]$pairB.Child.ProcessId
                            if ($refusedH2) {
                                foreach ($problem in (Get-NewSupervisorProblems -OldPid $sA -NewPid $sB -OldAlive ($null -ne (Get-Process -Id $sA -ErrorAction SilentlyContinue)) -NewParentPid ([int]$pairB.Supervisor.ParentProcessId) -Breakaway $false)) { $found.Add($problem) }
                            }
                            if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the new child (run H2)' -Condition { @(Get-ChildEntries -ChildPid $c2 -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the new child within 60 s') }
                            if (-not (Wait-For -Seconds 60 -What 'pageSessionReady of the new child (run H2)' -Condition { @(Get-ChildEntries -ChildPid $c2 -Msg 'pageSessionReady').Count -ge 1 })) { $found.Add('no pageSessionReady of the new child within 60 s (the adopted page did not answer)') }
                            [void](Wait-For -Seconds 15 -What 'appAdopted, probeExisting and adoptionProbed of the new child (run H2)' -Condition { @(Get-ChildEntries -ChildPid $c2 | Where-Object { $_.msg -ceq 'appAdopted' -or $_.msg -ceq 'probeExisting' -or $_.msg -ceq 'adoptionProbed' }).Count -ge 3 })
                            foreach ($problem in (Get-BrowserAdoptionProblems -First $firstH2 -Entries @(Get-ChildEntries -ChildPid $c2) -AppId $NetflixAppId)) { $found.Add("after the handoff: $problem") }
                            $rootsH2 = @(Get-ProcessesUnder -Folder $dataRoot | Where-Object { [string]$_.Name -ieq 'msedge.exe' -and ([string]$_.CommandLine) -notmatch '--type=' })
                            if ($rootsH2.Count -ne 1) { $found.Add("$($rootsH2.Count) browser roots on the copied profile after the handoff, expected 1") }
                            foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePath -VersionDir $versionDir -User $user)) { $found.Add("after the handoff back to N: $problem") }
                            Close-ShellWindow -ChildPid $c2
                            if (-not (Wait-SupervisorEnded -SupervisorPid $sB -Seconds 60)) { $found.Add('the supervisor of N did not end within 60 s of the child closing') }
                            if ($refusedH2 -and -not (Wait-SupervisorEnded -SupervisorPid $sA -Seconds 60)) { $found.Add('the supervisor of N+1 did not end within 60 s of the end of the new one') }
                        }
                        $runA = Get-RunOf -SupervisorPid $sA
                        $runB = if ($sB -gt 0) { Get-RunOf -SupervisorPid $sB } else { $null }
                        if ($null -eq $runA -or $null -eq $runB) { $found.Add('the log of the check has no run of the supervisor of N+1 or of the new supervisor of N') }
                        else {
                            foreach ($problem in (Get-HandoffOldRunProblems -Run $runA -VersionFrom $versionNext -VersionTo $version -NewRun $runB -NotBefore $notBefore -ExpectedRejected 0)) { $found.Add($problem) }
                            foreach ($problem in (Get-RunStartProblems -Run $runB -Version $version -NotBefore $notBefore -ExpectedArgs @('--supervise', '--rollback-to', $versionNext))) { $found.Add("new supervisor: $problem") }
                            foreach ($problem in (Get-ClosingProblems -Run $runB -ExitCode 0)) { $found.Add("new supervisor: $problem") }
                            foreach ($problem in (Get-LevelProblems -Run $runA -Allowed $AllowedH)) { $found.Add("supervisor of N+1: $problem") }
                            foreach ($problem in (Get-LevelProblems -Run $runB -Allowed $AllowedH)) { $found.Add("new supervisor of N: $problem") }
                        }
                    }
                }
            }
        }
        catch { $found.Add("run H2 aborted: $($_.Exception.Message)") }
        if ($naReasonH2.Length -gt 0 -and $found.Count -eq 0) {
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '14 run H2 (netflix after a handoff)'; status = 'notApplicable'; reason = $naReasonH2 })
            Note "14 run H2: notApplicable ($naReasonH2)"
            $remarks.Add("Step 14 (Netflix after a handoff) not applicable: $naReasonH2")
            Save-StepResult -Id '14' -Found $found -Result 'NOT-APPLICABLE' -Reason (Get-SuperviseStepReason -Reasons @($naReasonH2))
        }
        else {
            Complete-Step -Failures $failures -Name '14 run H2 (netflix after a handoff)' -Found $found
            Save-StepResult -Id '14' -Found $found
        }
        [void](Stop-AllOfCheck)
    }
    # --- 15. Run X (ticket 11.12, AD-17): N+2 never reports readiness and the supervisor rolls back to N+1; the older version folders go after a good start ---
    # S1 = the supervisor of N+1 (started by the check with a plain `Start-Process`, the only process that gets MEDIASTATION_DEBUG_CRASH=dispatcher:0.05@N+2, and so does everything it
    # starts: its child and, by the handoff, S2 and the children of N+2). N+2 is the package of N+1 under another folder name, so the switch crashes only the exe of that folder (before
    # readiness, 50 ms after the start), never N+1. S2 = the supervisor of N+2 (`--supervise --rollback-to N+1`), S3 = the supervisor of N+1 that the rollback starts (`--supervise`).
    Add-StepBegin -Id '15'
    $found = New-Found
    $sS1 = 0
    $sS2 = 0
    $sS3 = 0
    $versionOld = '0.0.0-check.1'
    $versionBroken = "0.0.2-check.$stamp"
    $versionDirOld = Join-Path $installRoot $versionOld
    $versionDirBroken = Join-Path $installRoot $versionBroken
    $userRejectedFile = Join-Path $userDataRoot 'rejected-versions.json'
    $userRejectedBefore = Test-Path -LiteralPath $userRejectedFile
    try {
        if (-not (Test-Path -LiteralPath $exePathNext -PathType Leaf)) { throw "no $exePathNext (run H did not unpack N+1)" }
        [void](New-Item -ItemType Directory -Path $versionDirOld -Force)
        [System.IO.File]::WriteAllText((Join-Path $versionDirOld 'marker.txt'), 'the old version folder of run X', $utf8)
        $partialBroken = Join-Path $installRoot ".$versionBroken.partial-$([guid]::NewGuid().ToString('N'))"
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipNext, $partialBroken)
        [System.IO.Directory]::Move($partialBroken, $versionDirBroken)
        if (-not (Test-Path -LiteralPath (Join-Path $versionDirBroken 'MediaStation.exe') -PathType Leaf)) { throw "no MediaStation.exe in $versionDirBroken after the extraction" }
        Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'native'; id = $NativeAppId; category = 'video'; title = 'Supervise check'; icon = 'supervise-check.png'; exe = $standinExe; args = @() })

        $crashSwitch = "dispatcher:0.05@$versionBroken"
        $s1Process = $null
        $env:MEDIASTATION_DEBUG_CRASH = $crashSwitch
        try { $s1Process = Start-Process -FilePath $exePathNext -ArgumentList @('--supervise') -WorkingDirectory $versionDirNext -PassThru }
        finally { Invoke-RunCleanup -Actions @({ Remove-Item Env:\MEDIASTATION_DEBUG_CRASH -ErrorAction SilentlyContinue }) -OnProblem { param($Message) $found.Add($Message) } }
        $sS1 = [int]$s1Process.Id
        Note "run X: S1 (supervisor of N+1) pid $sS1, MEDIASTATION_DEBUG_CRASH=$crashSwitch for this start only"
        $pairX = $null
        if (-not (Wait-For -Seconds 60 -What 'S1 with its child (run X)' -Condition { $script:pairX = Find-SupervisorPair -Folder $versionDirNext; $null -ne $script:pairX.Supervisor -and [int]$script:pairX.Supervisor.ProcessId -eq $sS1 -and $null -ne $script:pairX.Child })) {
            $found.Add('no supervisor S1 with a child of the version folder N+1 within 60 s')
        }
        else {
            $c1X = [int]$pairX.Child.ProcessId
            if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the child of S1 (run X)' -Condition { @(Get-ChildEntries -ChildPid $c1X -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the child of S1 within 60 s') }
            if (-not (Wait-For -Seconds 15 -What 'readySignaled of the child of S1 (run X)' -Condition { @(Get-ChildEntries -ChildPid $c1X -Msg 'readySignaled').Count -ge 1 })) { $found.Add('no readySignaled of the child of S1 within 15 s of its home screen') }
            if (-not (Wait-For -Seconds 30 -What 'superviseCleanup of S1 (run X)' -Condition { @(Get-SEntries -SupervisorPid $sS1 -Msg 'superviseCleanup').Count -ge 1 })) { $found.Add('S1 logged no superviseCleanup within 30 s of the first ready child') }
            if (Test-Path -LiteralPath $versionDirOld) { $found.Add("the old version folder $versionOld is still there after the first ready child of N+1") }
            foreach ($required in @($versionDir, $versionDirNext, $versionDirBroken)) { if (-not (Test-Path -LiteralPath $required -PathType Container)) { $found.Add("the folder $required was deleted by the cleanup of S1 (it is the previous version or a higher one)") } }
            # The state the rollback must leave alone: the check's own config, data and profiles by hash, and the logs by their first bytes.
            $hashesBeforeX = @{}
            foreach ($name in @('config', 'data', 'profiles')) { $hashesBeforeX[$name] = Get-FolderHash -Folder (Join-Path $dataRoot $name) }
            $logSnapshotX = Get-LogSnapshot -Dir $checkLogsDir

            $applyX = Start-Process -FilePath $exePathNext -ArgumentList @('--apply-version', ('"' + $versionDirBroken + '"')) -WorkingDirectory $versionDirNext -Wait -PassThru
            $applyX.WaitForExit()
            Note "run X: --apply-version of $versionBroken exited $($applyX.ExitCode)"
            if ($applyX.ExitCode -ne 0) { $found.Add("--apply-version of N+2 exited $($applyX.ExitCode), expected 0") }
            $script:handoffX = $null
            [void](Wait-For -Seconds 90 -What 'superviseHandoff of S1 (run X)' -Condition { $script:handoffX = @(Get-SEntries -SupervisorPid $sS1 -Msg 'superviseHandoff') | Select-Object -First 1; $null -ne $script:handoffX })
            $handoffX = $script:handoffX
            if ($null -eq $handoffX) { $found.Add('S1 logged no superviseHandoff within 90 s of --apply-version') }
            else {
                if (-not (Test-SwitchRefused -SwitchEntry $handoffX) -and -not (Wait-SupervisorEnded -SupervisorPid $sS1 -Seconds 60)) { $found.Add('S1 did not end within 60 s of the handoff') }
                $sS2 = [int]$handoffX.data.supervisorPid
                Note "run X: S2 (supervisor of N+2) pid $sS2"
                # Three starts that crash (backoff 1 s and 2 s between them; a crash may wait for the error reporting of Windows) and the rollback.
                if (-not (Wait-For -Seconds 120 -What 'superviseRolledBack of S2 (run X)' -Condition { @(Get-SEntries -SupervisorPid $sS2 -Msg 'superviseRolledBack').Count -ge 1 })) {
                    $found.Add('S2 logged no superviseRolledBack within 120 s of the handoff (no rollback after three failed starts)')
                }
                else {
                    $rolledX = @(Get-SEntries -SupervisorPid $sS2 -Msg 'superviseRolledBack') | Select-Object -First 1
                    $sS3 = [int]$rolledX.data.supervisorPid
                    Note "run X: S3 (supervisor of N+1 after the rollback) pid $sS3"
                    $pairS3 = $null
                    if (-not (Wait-For -Seconds 60 -What 'S3 with its child (run X)' -Condition { $script:pairS3 = Select-SupervisorOfPid -Processes (Find-SupervisorPair -Folder $versionDirNext).All -SupervisorPid $sS3; $null -ne $script:pairS3.Supervisor -and $null -ne $script:pairS3.Child })) {
                        $found.Add('no supervisor S3 with a child of the version folder N+1 within 60 s of the rollback')
                    }
                    else {
                        $c3X = [int]$pairS3.Child.ProcessId
                        $s3CommandLine = [string]$pairS3.Supervisor.CommandLine
                        if ($s3CommandLine -notmatch '--supervise\s*"?\s*$' -or $s3CommandLine -match '--rollback-to') { $found.Add("S3 has the command line '$s3CommandLine', expected one that ends with --supervise and has no --rollback-to") }
                        if (-not (Wait-For -Seconds 60 -What 'snapshotPublished of the child of S3 (run X)' -Condition { @(Get-ChildEntries -ChildPid $c3X -Msg 'snapshotPublished').Count -ge 1 })) { $found.Add('no snapshotPublished of the child of S3 within 60 s') }
                        if (-not (Wait-For -Seconds 15 -What 'readySignaled of the child of S3 (run X)' -Condition { @(Get-ChildEntries -ChildPid $c3X -Msg 'readySignaled').Count -ge 1 })) { $found.Add('no readySignaled of the child of S3 within 15 s of its home screen') }
                        if (-not (Wait-For -Seconds 30 -What 'superviseCleanup of S3 (run X)' -Condition { @(Get-SEntries -SupervisorPid $sS3 -Msg 'superviseCleanup').Count -ge 1 })) { $found.Add('S3 logged no superviseCleanup within 30 s of the first ready child') }
                        # Measured and only reported, as in run K: whether the window on top after the rollback is the child.
                        Start-Sleep -Milliseconds 500
                        $front = Get-ForegroundPid
                        $who = if ($front -eq $c3X) { 'child' } else { "other pid $front" }
                        Note "MEASURED rollback: the window on top belongs to the $who"
                        $remarks.Add("Window on top after the rollback (measured, not a gate): the $who")
                        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '15 window on top'; status = 'measured'; detail = @("rollback: the window on top belongs to the $who") })

                        $supervisorCount = @(Get-MediaStationProcessesUnder -Folder $tmp | Where-Object { ([string]$_.CommandLine) -match '--supervise' }).Count
                        Note "run X: $supervisorCount --supervise processes after the child of S3 is ready"
                        foreach ($problem in (Get-SupervisorCountProblems -Actual $supervisorCount -Switches @($handoffX, $rolledX))) { $found.Add($problem) }
                        $presentNames = @(Get-ChildItem -LiteralPath $installRoot -Directory | ForEach-Object { $_.Name })
                        $expectedFolders = @(Get-RollbackFolders -Previous $version -Current $versionNext -Broken $versionBroken -SwitchEntry $rolledX)
                        foreach ($problem in (Get-VersionFolderProblems -Present $presentNames -Expected $expectedFolders)) { $found.Add($problem) }
                        $rejectedFile = Join-Path $dataRoot 'rejected-versions.json'
                        if (-not (Test-Path -LiteralPath $rejectedFile -PathType Leaf)) { $found.Add("no $rejectedFile after the rollback") }
                        else {
                            Copy-Item -LiteralPath $rejectedFile -Destination (Join-Path $evidenceDir 'rejected-versions.json') -Force
                            foreach ($problem in (Get-RejectedFileProblems -Text ([System.IO.File]::ReadAllText($rejectedFile)) -Version $versionBroken)) { $found.Add($problem) }
                        }
                        if (-not $userRejectedBefore -and (Test-Path -LiteralPath $userRejectedFile)) { $found.Add("rejected-versions.json was created in the data of the user ($userRejectedFile)") }
                        foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePathNext -VersionDir $versionDirNext -User $user)) { $found.Add("after the rollback: $problem") }
                        Close-ShellWindow -ChildPid $c3X
                        if (-not (Wait-SupervisorEnded -SupervisorPid $sS3 -Seconds 60)) { $found.Add('S3 did not end within 60 s of the child closing') }
                        # After a refused breakaway the older supervisors end only now, each with the code of the one it waits for.
                        if ((Test-SwitchRefused -SwitchEntry $rolledX) -and -not (Wait-SupervisorEnded -SupervisorPid $sS2 -Seconds 60)) { $found.Add('S2 did not end within 60 s of the end of S3') }
                        if ((Test-SwitchRefused -SwitchEntry $handoffX) -and -not (Wait-SupervisorEnded -SupervisorPid $sS1 -Seconds 60)) { $found.Add('S1 did not end within 60 s of the end of S2') }
                    }
                }
            }
            # What the whole run must have left alone, read when everything has ended: config, data and profiles of the check unchanged, only lines appended to the logs.
            foreach ($name in @('config', 'data', 'profiles')) {
                $hashNow = Get-FolderHash -Folder (Join-Path $dataRoot $name)
                if ($hashNow -cne $hashesBeforeX[$name]) { $found.Add("the files of $name\ of the check's data root changed between the first ready child of N+1 and the end of run X") }
            }
            foreach ($problem in (Get-LogAppendProblems -Before $logSnapshotX -After (Get-LogSnapshot -Dir $checkLogsDir -Prefix $logSnapshotX))) { $found.Add($problem) }
        }
        if ($sS1 -gt 0 -and $sS2 -gt 0 -and $sS3 -gt 0) {
            $runS1 = Get-RunOf -SupervisorPid $sS1
            $runS2 = Get-RunOf -SupervisorPid $sS2
            $runS3 = Get-RunOf -SupervisorPid $sS3
            foreach ($problem in (Get-RollbackRunProblems -S1 $runS1 -S2 $runS2 -S3 $runS3 -VersionOld $versionOld -VersionPrevious $version -VersionCurrent $versionNext -VersionBroken $versionBroken -CrashExitCode $CrashExitCode -NotBefore $notBefore -MaxDelayMs $MaxDelayMs)) { $found.Add($problem) }
            if ($null -ne $runS1) { foreach ($problem in (Get-LevelProblems -Run $runS1 -Allowed $AllowedX)) { $found.Add("S1: $problem") } }
            if ($null -ne $runS2) { foreach ($problem in (Get-LevelProblems -Run $runS2 -Allowed $AllowedX2)) { $found.Add("S2: $problem") } }
            if ($null -ne $runS3) { foreach ($problem in (Get-LevelProblems -Run $runS3 -Allowed $AllowedX)) { $found.Add("S3: $problem") } }
        }
        else { $found.Add("run X did not reach all three supervisors (S1 $sS1, S2 $sS2, S3 $sS3), so its entries were not scored") }
    }
    catch { $found.Add("run X aborted: $($_.Exception.Message)") }
    Complete-Step -Failures $failures -Name '15 run X (rollback after three failed starts, cleanup of older versions)' -Found $found
    Save-StepResult -Id '15' -Found $found
    [void](Stop-AllOfCheck)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'moonlight and windows restart'; status = 'notApplicable'; reason = "a real Moonlight after a restart and the restart of Windows go to the user's batch acceptance on UM760" })
    $remarks.Add("A real Moonlight after a restart and the restart of Windows: not applicable here; they go to the user's batch acceptance on UM760")
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # --- 16. Clean up: only what this run created ---
    Add-StepBegin -Id '16'
    $stepFound = New-Found
    $cleanupState = @{ CheckPids = @() }
    Invoke-RunCleanup -Actions @(
        {
            if ($null -ne $instanceEvent) { $instanceEvent.Dispose() }
        },
        {
            if ($null -ne $mutex) { try { $mutex.ReleaseMutex() } catch { } ; $mutex.Dispose() }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
                try { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false } catch { $stepFound.Add("could not remove the test task: $($_.Exception.Message)") }
            }
        },
        {
            # The shell document of run L, when the run was cut short between the move and the restore (the folder is removed below, so this is for the evidence only).
            try { if ($null -ne $shellOff -and $null -ne $shellIndex -and (Test-Path -LiteralPath $shellOff -PathType Leaf)) { Move-Item -LiteralPath $shellOff -Destination $shellIndex -Force } } catch { }
        },
        {
            # The interceptor of run F is stopped by its own pid, nothing else.
            if ($null -ne $interceptorF) { Stop-FetchInterceptor -InterceptorPid $interceptorF.pid }
        },
        {
            if (-not (Stop-ProcessesUnder -Folder $tmp)) { $stepFound.Add('processes of the temporary folder are still running') }
        },
        {
            try {
                $trust = Get-TrustProblems -Before $trustBefore -After (Get-TrustSnapshot)
                foreach ($problem in @($trust.Problems)) { $stepFound.Add($problem) }
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '16 trust'; problems = @($trust.Problems); notes = @($trust.Notes) })
            }
            catch { $stepFound.Add("the certificate stores and Edge policies could not be compared: $($_.Exception.Message)") }
        },
        {
            # The pids the data root of the check saw and its log, before that folder is removed.
            $cleanupState.CheckPids = @(Get-StartPids -LogsDir $checkLogsDir)
        },
        {
            # Ticket 11.23 (DW-351): how many update checks of the children of this check GitHub refused with 403 or 429 (all runs, also H and X), counted once from the log of the check.
            try {
                $letThrough = 0
                foreach ($loggedRun in @(Split-SupervisorRuns -Entries (Read-CheckLog -Folder $checkLogsDir))) { $letThrough += (Get-LevelCounts -Run $loggedRun).Excepted }
                if ($letThrough -gt 0) { $remarks.Add("$letThrough updateCheckFailed entries (GitHub HTTP 403 or 429, the rate limit) were let through in all runs; the check does not test the updater (check-update.ps1 does)") }
            }
            catch { Note "the updateCheckFailed entries could not be counted: $($_.Exception.Message)" }
        },
        {
            try { if (Test-Path -LiteralPath $checkLogsDir) { Copy-Item -LiteralPath $checkLogsDir -Destination (Join-Path $evidenceDir 'check-data-logs') -Recurse -Force } } catch { Note "the log of the check could not be copied: $($_.Exception.Message)" }
        },
        {
            for ($try = 0; $try -lt 10 -and (Test-Path -LiteralPath $tmp); $try++) {
                try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
            }
        },
        {
            if (Test-Path -LiteralPath $tmp) {
                Note "the temporary folder $tmp could not be removed"
                # With -Netflix it holds a copy of the Netflix profile of the user (sign-in cookies): say so loudly, so that the folder is deleted by hand.
                $remarks.Add("The temporary folder $tmp could not be removed; it may hold a copy of the Netflix profile (sign-in data): delete it")
            }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) { $stepFound.Add('the test task is still registered') }
        },
        {
            try { foreach ($problem in (Get-UserLogStartProblems -LogsDir $LogsDir -Since $notBefore -Pids $cleanupState.CheckPids)) { $stepFound.Add($problem) } }
            catch { $stepFound.Add("the log of the user could not be read after the run: $($_.Exception.Message)") }
        },
        {
            foreach ($name in $userFoldersAbsent) { if (Test-Path -LiteralPath (Join-Path $userDataRoot $name)) { $stepFound.Add("$name\ appeared in the data of the user") } }
        },
        {
            try {
                if ((Get-FolderHash -Folder $configDir) -cne $configHashBefore) { $stepFound.Add('the files of the config folder changed during the run') }
            }
            catch { $stepFound.Add("the config folder could not be hashed after the run: $($_.Exception.Message)") }
        },
        {
            try {
                $profilesManifestAfter = Get-FolderManifest -Folder $profilesDir
                foreach ($problem in (Get-ManifestProblems -Before $profilesManifestBefore -After $profilesManifestAfter -Name 'profiles\ of the user')) { $stepFound.Add($problem) }
                Note ("profiles\ manifest: {0} files before ({1}), {2} files after ({3})" -f $profilesManifestBefore.Files, $profilesManifestBefore.Hash, $profilesManifestAfter.Files, $profilesManifestAfter.Hash)
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '16 profiles manifest'; before = $profilesManifestBefore.Hash; after = $profilesManifestAfter.Hash; filesBefore = $profilesManifestBefore.Files; filesAfter = $profilesManifestAfter.Files })
            }
            catch { $stepFound.Add("the profiles folder could not be listed after the run: $($_.Exception.Message)") }
        },
        {
            if (-not $installRootExisted -and (Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation'))) { $stepFound.Add('Programs\MediaStation was created') }
        }
    ) -OnProblem { param($Message) $stepFound.Add($Message) }
    Complete-Step -Failures $failures -Name '16 cleanup' -Found $stepFound
    Save-StepResult -Id '16' -Found $stepFound
}

Write-RunSteps -Results $stepResults -Reasons $stepReasons -Begun $stepsBegun -NotApplicable $stepsNotApplicable -Ledger $stepLedger
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
foreach ($remark in $remarks) { Write-Host ('REMARK: ' + $remark) -ForegroundColor Yellow }
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}
# Ticket 11.23 (P2): a step that checked nothing is not a pass. The verdict names it and ends as the preflight does (exit 2).
if ($couldNotRunSteps.Count -gt 0) {
    Write-Host ('VERDICT could not run: the step(s) {0} checked nothing (no run was scored)' -f ($couldNotRunSteps -join ', ')) -ForegroundColor Yellow
    exit 2
}
Write-Host 'VERDICT PASS: after each kill the supervisor restarts the child (after 1 s when it had reported readiness; a child that fails before readiness, runs W and L, waits twice as long each time), the child shows the home screen and adopts the running app (same window, same process); a shell that cannot start never shows a dialog under the supervisor; exit 3 and an invalid install.json are not restarted; a renderer that dies is reloaded (the second death within 60 s, and a dead WebView2 browser process, end the child with 11 and the supervisor restarts it, the home screen comes back); the death of an app process in Foreground and in Background is one warn appStateChanged to failed with an info processExited and no restart; a missing shell document ends each child with 5 and no dialog; a version N+1 applied over N with `--apply-version` is taken over by a new supervisor (the task re-pointed, `--rollback-to` N, the running app adopted, a bad target refused with 16); the readiness of a child, not its life time, resets the backoff; nothing reached the log, the folders or the config of the user.' -ForegroundColor Green
exit 0
