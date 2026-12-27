<#
.SYNOPSIS
    Self-test of tools/MediaStation.Checks.psm1 (story 7.30), the one module with the helpers the tools/check-* scripts share.

.DESCRIPTION
    Prints one `CASE PASS|FAIL|SKIP <case>` line per case, through Write-CaseResult of the module (ticket 3.4); the detail of a FAIL is in the lines under it. It starts these processes: one `cmd.exe /c exit` that has exited before it is used
    (the dead pid of the lock and Stop-Profile cases), one `ping.exe -n 600` as the live lock owner, and one
    `ping.exe -n 600` as the live root that Stop-Profile kills; each ping still running is killed in `finally`. The stream-session case (ticket 6.10) binds two UDP sockets on 127.0.0.1 and starts
    one child of the running PowerShell (`-Command Start-Sleep -Seconds 120`, output redirected), which it kills in `finally`. It also
    shows one minimized WinForms window of its own for the Save-Evidence window case. The 7 Edge cases start a headless Edge (`--headless=new`, no window, no account) on a temp profile and one
    interceptor process, and stop both in `finally` (AD-18, AD-19; ticket 4.7: also with -NoDesktop). No app, no real log and no real foreground.lock.

    Here tools/*.ps1 also means every *.ps1 in tools/check-netflix-dpad/, the files that tools/check-netflix-dpad.ps1
    dot-sources (story 7.31; tools/check-dpad-verdict.ps1 checks that it dot-sources each one); they are named
    check-netflix-dpad/<name> in the output.
      - `dpad-files-found`: that folder holds at least one *.ps1, so the cases below do not pass on an empty folder.
      - Every tools/*.ps1 and the module parse without errors in the running edition.
      - No tools/*.ps1 other than the module defines one of the moved names (AST), and the module has no `exit`. The one
        exception is tools/check-self-test-stubs.psd1 (story 7.37): a self-test listed there may define the names listed
        for it as stubs, and no other; each listed name has to be a moved name that its file defines. Both rules are also
        run on four short sources and four short lists.
      - Every call of Wait-ForegroundLock in tools/*.ps1 (outside this self-test) stops the run on the returned reason:
        `$r = Wait-ForegroundLock` followed at once by `if ($r) { ... }`, or the call as an if condition, with a body
        that has return, throw, exit or a call of one of the stop functions, Stop-CouldNotRun and Stop-NotStarted (AST).
        Every tools/*.ps1 definition of a stop function has exit or throw among its own statements (not only inside an
        if, a try or a script block), and each one is defined somewhere. The lock rule is also run on nine short
        sources: the converted shapes pass; a bare call, an unchecked reason and a reason that does not stop fail. The
        stop-function rule is run on seven.
      - Every foreground check of an explicit list (the six of DW-143 and every other script that called it in ticket
        12.10) calls Wait-ForegroundLock, ahead of its first top-level `Get-Process -Name 'MediaStation'` where it has
        one (AST). The rule is also run on four short sources: a missing call and a late call fail.
      - The five checks of DW-143 stop with `VERDICT could not run` and exit 2, not a throw, when MediaStation already runs,
        a browser holds the profile or the CDP port listens (DW-185; rule `preconditions-could-not-run`, run on short
        sources). Since DW-258 the rule also covers the files a run needs: in the listed scripts no top-level `if` anywhere (before
        the lock wait too, and inside a foreach) may throw, exit with another code or return on a condition with Test-Path,
        edgeExe, msedge, MoonlightExe or Test-TcpPort (no MediaStation.exe, no publish asset, no Edge, no Moonlight, no Sunshine).
      - `selftest-runner-*` (ticket 11.18): tools/run-all-check-selftests.ps1 on fixtures in a temp folder. It lists the check-*.ps1 files
        whose script param block declares `[switch]$SelfTest` (not a comment, not `$SelfTestOnly`, not a `[bool]`, not another prefix,
        not a subfolder), ends with 1 and a `FAIL <check> [5.1]` and `[7]` row when one self-test exits 1, with 0 when all pass, and
        with 1 for a folder with no check; a self-test that hangs past -TimeoutMinutes is a FAIL, its process tree is stopped and a
        bystander process of the test stays alive (`selftest-runner-timeout`); on the real tools/ it lists check-smoke, check-netflix-dpad and the browserhost checks
        and not check-dpad-verdict or pause-measure; check-netflix-screens (ticket 13.12) is one of them.
        `selftest-runner-named-live-run` and `selftest-runner-named-live-run-no-switch` (ticket 6.6): the one file `live-run.ps1` of the folder, which is not `check-*`, counts by its name
        when its param block has `[switch]$SelfTest`: `-List` names it after the checks and the run has `PASS live-run [5.1]` and `[7]`; with no such parameter the runner prints
        `FAIL live-run: ...` and ends with 1, with the run and with `-List`; `live-run` is one of the names on the real tools/.
        `selftest-runner-named-register` (ticket 7.8): the second named file `register-drift-probe-task.ps1` counts the same way: `-List` names it after `live-run`, the run has `PASS register-drift-probe-task [5.1]` and
        `[7]`; a file with no `[switch]$SelfTest` is a `FAIL register-drift-probe-task: ...` line and exit 1, with the run and with `-List` (the negative case); it is one of the names on the real tools/.
        `selftest-runner-node-test-pass|fail|list` (DW-368, ticket 13.12): the `*.test.mjs` files of the folder (no subfolder) run once as
        `node --test`: a green file is a `PASS node --test` row and exit 0, a red one a `FAIL node --test` row and exit 1, the summary line
        has ` + node --test (<n> files)`, and `-List` lists only the checks.
      - The module imports and exports exactly Set-CheckContext, the moved helpers and Get-ProfileProcesses.
      - `module-calls-exported` (ticket 11.9): no tools/*.ps1 calls a function that the module defines but does not export
        (AST; a call fails at run time as "not recognized", and a -SelfTest that stops before the preflight never reaches it).
        The rule is also run on five short sources (`module-calls-exported-rule`).
      - Get-ForegroundLockState: free, own, dead pid, pid reused after the lock was written, live foreign owner, an empty
        new file (a writer at work) and an empty file older than 5 s. Ticket 6.12 (AD-21): "own" also for the pid in MS_FOREGROUND_LOCK_OWNER,
        also with -OwnerPid 0. The cases of tools/fixtures/foreground-lock-cases.json (foreground-lock-<name>, the same table runs on lockHolder
        in tools/netflix-probe-common.test.mjs), foreground-lock-table, foreground-lock-table-mutation-is-red and foreground-lock-env-read.
        pid 4, whose StartTime this user cannot read
        (DW-138): held with startedAt now, dead (reused) with startedAt before the boot.
      - Get-RunnerRefusal and Test-UnderRunner (ticket 6.13, AD-21): a live run outside tools/live-run.ps1 is COULD-NOT-RUN not-under-runner. The cases of
        tools/fixtures/runner-refusal-cases.json (runner-refusal-<name>, the same table runs on runnerRefusal in tools/netflix-probe-common.test.mjs),
        runner-refusal-table, runner-refusal-table-mutation-is-red, runner-refusal-env-read, runner-refusal-lines, three runner-refusal-child-* cases (a live check
        as a child with no variable and no -Manual) and runner-refusal-child-with-owner-env; runner-gate-wiring (the AST rule: each live check calls Test-UnderRunner
        right after $Steps) and runner-gate-wiring-rule (copies of one check with one mutation each).
      - early-exit-step-lines and early-exit-step-lines-rule (backlog-42, DW-451, AD-22): the AST rule that the early exits of check-netflix-dpad (each top-level exit 1) and check-browserhost-e2e and
        check-native-tracer (one top-level trap) print their STEP FAIL lines through Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger, with no -Reason and no local copy of a STEP line; and
        the copies of each check with one mutation each (the call removed, replaced by a loop, with -Reason, the trap removed, break replaced by continue).
      - Test-LockOwnerAlive with -StartSource, the seam of this self-test (DW-202): a source that gives no start time for a
        live pid is held ($true, AGENTS.md: an unknown start time is not a proof of reuse), a source with a start before
        the lock is held, one with a start after it is reused ($false), a dead pid is $false whatever the source says.
      - Set-ChecksPSModulePath: PSModulePath becomes the Machine and User values (DW-182). The five scripts that lacked
        it call it after the import (rule `psmodulepath-callers`, also run on two short sources).
      - Wait-ForegroundLock: free, dead pid, pid reuse, an old empty file, `own` and the pid in MS_FOREGROUND_LOCK_OWNER return ''; a held lock with
        LockWaitMinutes 0 returns the reason; the context keeps LockPath when a later Set-CheckContext sets one key.
      - Wait-For: the last check after the deadline, and `timeout: <What>` only with -What.
      - Idle check (ticket 6.10, AD-21): `idle-verdict-<row>` runs Get-IdleVerdict on plain facts and a plain config for each row of the plan's matrix: all-idle; input (below the threshold, at it, $null or a missing key, -InputThresholdS); notification (5 and 6 idle, 2, 3, 4 and 7 busy, 1 locked, 0, 8 and $null unreadable); xinput (no pad, one packet number, a changed number, a pad that came in the window, an unreadable slot, $null, 3 slots); display-required; process (none, listed with another case of the letters, unlisted, unreadable, a stream host with no session, with a session, with an unreadable session, no host and an unreadable session, config busy); lock (free, dead, held, own, unreadable, left out with -BetweenItems); no config; a locked screen beside a busy signal; the fixed order of reasons; facts as an object. `idle-verdict-fields` checks the nine fields and a JSON round trip. `idle-config-real-file` reads the sections ALDER and MEDIASTATION of tools/live-run.config.json (any case of the name, a name that is not in the file, the default path); `idle-config-rules` checks that a bad schemaVersion, inputIdleMinutes, process, session, port or file throws Read-IdleMachineConfig:. `idle-facts-reader` runs Get-IdleFacts on this machine with a 1 s pad window and a lock path in $temp: each field has its type or is $null, DisplayRequired is a bool, nothing throws and the lock file is not made. `idle-facts-stream-session` makes this process the stream host: it binds a UDP socket, a child of the same program binds none, and StreamSession is true only for a configured port of the host (also beside the process with no endpoint). Facts with every key missing, and no facts at all, are busy with each signal `:unreadable`. None of them is on the desktop list.
      - Add-Jsonl: UTF-8 without BOM, under a path with non-ASCII characters.
      - `write-step-result-*` and `step-line-problems` (ticket 3.2, AD-22): Write-StepResult prints the five forms of the STEP line, writes a NOT-APPLICABLE or COULD-NOT-RUN with a bad or a missing reason as FAIL with a PROBLEM line (backlog-50), and throws on a reason with PASS or FAIL, a bad id, a bad result or a second line of one id (-Ledger); Get-StepLineProblems finds a missing, a double, an undeclared and a bad STEP line.
      - Note: the timestamped line, and the same line in -NoteFile when it is set, UTF-8 without BOM (DW-141).
      - Save-Evidence without a window: a record with `screenshot` (or the failure through OnProblem), the PNG on disk,
        `iconic` and `visible` false, no other window fields, and the record returned only with -PassThru. With a
        minimized window of its own: alive, iconic, visible and the Geometry callback's value for that handle; after the
        window is destroyed: not alive, not iconic, not visible.
      - Get-MoonlightClientPath (ticket 10.3): `moonlightExe` of settings.json when it is a non-empty string; the default
        installation under -ProgramFiles for no settings.json, an unreadable one, no field, `null` and a blank value.
      - Get-RunEntriesSince, Get-WindowTitleText and Get-NotepadProcessCount (ticket 10.9, moved from check-native-tracer.ps1): the entries after a mark and of one message, ''
        for the title of no window, and a Notepad count that is a number.
      - Test-FailedStateEntry (ticket 11.4, DW-175): true only for appStateChanged on warn with data.to 'failed' (case-sensitive);
        false for info, for to 'background', for another message name, for an entry without data and for $null.
      - Get-DropEntryProblems and Get-AdoptionWindowProblems (ticket 11.5): the rule of the five `page*Dropped` entries (`result`, `reason: adoptionPending` only for a
        result of "page not reached" and only on info, any other reason is the result) and what an adoption window leaves in a log (no warn from `backTimeout`, `pauseResolved`,
        `closeResolved`, `*Dropped` or `adoptionWindowExpired`, `backTimeout` on info with the reason); the branch of OK (`starting`, `resumed`, `none`) and the counts.
      - The slow start page of a check (ticket 11.5, AD-13 "Wlasne CDP kontroli"): `slow-page-driver-matches-fixture` (the manifest Write-SlowPageDriver writes for the
        service `slow-check` has the keys and values of tools/fixtures/slow-page-driver.manifest.json, which the unit test Check_slow_page_driver_fixture_parses reads with the real
        DriverManifest.Parse; compared after parsing, not byte for byte), `check-browser-arguments-match-source` (Get-CheckBrowserArguments equals the list evaluated from
        BrowserLaunch.BuildArguments in src/), `start-check-browser-refuses-*` (a profile outside the check's folder, a port of the user's apps.json, a listening port: it throws and
        starts nothing; a profile with a `..` segment out of the folder too), `fetch-paused-action-*` (what the interceptor holds and what it continues), `fetch-hold-problems-*`, `other-origin-rule-*` (the rule of the case `lets-another-origin-through`: events, no wall-clock bound; DW-470),
        `trust-problems-*`, `trust-snapshot-shape` (a real snapshot has the roots of LocalMachine\Root, each with a thumbprint and a subject) and `fetch-interceptor-live-*`
        (`holds-its-origin`, `lets-another-origin-through`, `holds-file`, `stopped`, `body-file-answers` (ticket 11.9: `-BodyFile` answers the held page with tools/fixtures/hotfix-standin.html), `cleanup`): Edge `--headless=new` on a port that Edge
        picks itself (`--remote-debugging-port=0`, the port is line 1 of the file DevToolsActivePort in the profile) and a profile under a temp folder of its own, the
        interceptor holding the document of one origin for 1.5 s and letting any other through, then stopped by its pid. The test chooses its page
        target with Select-CdpPageTarget of the module (DW-409, ticket 4.6); the interceptor takes the one page that Select-SinglePageTarget gives (ticket 6.9, DW-467). The 7 cases are the list $edgeHeadlessCases and run in the function Invoke-EdgeHeadlessCases, in every run (with
        -NoDesktop and with -EdgeOnly too, ticket 4.7). Without Edge each one prints `CASE FAIL <case>` with the detail `msedge.exe not found`, never a SKIP (AD-19). `edge-cases-never-skip`
        (always runs): the function Invoke-EdgeHeadlessCases has no call of Write-CaseResult and no variable $NoDesktop (AST), and the same rule on short sources finds a call and a variable.
        `edge-cases-called` (ticket 4.20, always runs, not with -EdgeOnly): the script calls Invoke-EdgeHeadlessCases exactly once in the main block (at its top level or in the body of a try) and exactly
        once in the body of the if ($EdgeOnly) branch, and nowhere else (AST, Get-EdgeCallProblems). The same rule on short sources and on two copies of this script in memory (the main call removed, the main call
        in `if (-not $NoDesktop)`) finds the problems; a call in a catch, a finally, a function, a script block or a loop is one too. The rule reads where the calls stand, not the control flow: an exit, a return or a throw before the main call is not found. `edge-only-runs-the-seven-cases` (ticket 4.20): a child of this edition
        with -EdgeOnly and the real headless Edge ends with 0, prints `CASE PASS <case>` for each of the 7 names (and no other CASE line) and the line `All module cases passed.`; with no msedge.exe it is a FAIL.
        `edge-start-drops-compat-layer` (ticket 4.25, not with -EdgeOnly): the Edge cases start their Edge with the function Start-HeadlessEdgeProcess, which gives the child the environment of this process without
        __COMPAT_LAYER (with it msedge.exe starts itself again and the first process ends with code 0) and does not change the environment of this process. The case sets __COMPAT_LAYER and MS_COMPAT_PROBE,
        starts a script of this edition in place of Edge through that function, and passes when the script sees no __COMPAT_LAYER and sees MS_COMPAT_PROBE, this process still has the value, and Invoke-EdgeHeadlessCases starts
        its Edge with that function and has no other start of a process (AST). No Edge starts. `edge-only-runs-the-seven-cases` fails on a `DevTools listening on` line.
        `edge-start-holds-no-caller-pipe` (ticket 4.25, review, not with -EdgeOnly): a child of this edition with its output in a pipe starts PING.EXE (30 s) through Start-HeadlessEdgeProcess and ends; the pipe
        must close within 20 s while PING still runs. A start that gives the child the handles of the caller (ProcessStartInfo with UseShellExecute = $false) holds the pipe and fails the case.
      - `select-cdp-page-target-*` (ticket 4.6, DW-409; the table since ticket 4.21): Select-CdpPageTarget on each row of tools/fixtures/cdp-targets.json, the table that tools/cdp.test.mjs
        runs on selectPageTarget. `select-cdp-page-target-<name of the row>`: a row with `expect` gives the target of that id, with its webSocketDebuggerUrl; a row with `error` gives no
        target and an error whose message holds that text. `select-cdp-page-target-table`: the file reads, it has a row, the names are unique and match ^[a-z0-9-]+$, each row has `targets`
        (null or a list) and exactly one of `expect` (the id of one target of the row) and `error`, and one row has `targets` null; no file or bad JSON is a FAIL of this case and the script
        runs on. `select-cdp-page-target-from-json`: a list as JSON text after ConvertFrom-Json gives the same target. `edge-cases-list` (always runs): each case of $deferredEdgeCases is in
        $edgeHeadlessCases, and each case of $edgeHeadlessCases has a `Report -Name '<case>'` call (AST).
      - Browser start without __COMPAT_LAYER (ticket 6.9, DW-476; no Edge starts): `check-child-environment-drops-compat-layer` (Get-CheckChildEnvironment on a fake environment with the name in 3 forms and
        on 2 near names that stay, on an environment with no such name and on the environment of this process: the variable is gone in every case of the name, the rest is kept, the input is not changed),
        `check-child-start-drops-compat-layer` (Start-CheckChildProcess with a script of this edition in place of Edge: the child sees no __COMPAT_LAYER and keeps a probe variable, and this process has the
        variable again after the call), `check-child-start-holds-no-caller-pipe` (the pipe that reads the child of the starter closes within 20 s while the PING of the starter still runs),
        `check-child-start-wiring` (AST: Start-CheckBrowser and the whole of check-shell-long-title.ps1 call Start-CheckChildProcess and call no Start-Process, saps, start or static method Start;
        Start-CheckChildProcess calls Get-CheckChildEnvironment) and `check-child-start-wiring-rule` (the rule on short sources, with an expected number of problems).
      - One page target for the interceptor (ticket 6.9, DW-467): `select-single-page-target-<name>` (Select-SinglePageTarget on a table in this script: one page, a service page, `about:blank` and a
        service page is an error, no page, no list, pages that do not count, only `edge://` pages) and `select-single-page-target-from-json` (the same rule on the text of /json/list in this edition).
        `fetch-interceptor-refuses-blank-and-a-service-page`, `fetch-interceptor-refuses-no-page`, `fetch-interceptor-takes-the-one-page` and `fetch-interceptor-waits-for-the-list-to-settle`: Start-FetchInterceptor with -TargetWaitSeconds 1 (5 where the list settles) on a fake
        /json/list of a server of this script on the loopback (a TcpListener): the first two throw `no single page target` in under 9 s (a dropped -TargetWaitSeconds gives 10 s or more), the third passes the choice and fails at the WebSocket of a closed port, the fourth gets two
        pages and then one and does the same; no process of the interceptor stays. -IncludeNewTab (ticket backlog-62, DW-595): `fetch-interceptor-new-tab-takes-the-new-tab` and
        `fetch-interceptor-new-tab-takes-one-service-page` pass the choice, and so does `fetch-interceptor-new-tab-waits-for-the-list-to-settle` (two pages, then the new tab);
        `fetch-interceptor-refuses-the-new-tab-without-the-switch`, `fetch-interceptor-new-tab-refuses-two-pages` and `fetch-interceptor-new-tab-refuses-another-edge-page` throw
        `no single page target` with the count of pages.
        `child-error-text-rule` (ticket backlog-63): Test-ChildErrorText, which compares the error text of a child without colour codes, white space and `|`, on texts written in this script, with colour codes and without.
      - One rule of the page target in the checks (ticket backlog-59, DW-468; no Edge starts): `select-page-targets-<name>` (Select-PageTargets on a table of lists, without and with -IncludeNewTab) and
        `select-page-targets-agrees-with-single` (on each row of the table of Select-SinglePageTarget one page of the list is its choice, and another count is its error). `check-browser-ready-<name>`: the
        -Condition block of the one Wait-For of Start-CheckBrowser, from the AST, with a stand-in Get-CdpJson (a sync dialog and `about:blank` is ready; `waits-for-the-page`: an empty list first, then the
        page). `page-target-site-<site>-<list>`: the function of each check that chooses the page, from the AST of the file, on a fake /json/list (the sync dialog and a page, two pages, only the dialog,
        for check-browserhost-adopt also the new tab); `page-target-site-shell-long-title`: the loop of check-shell-long-title.ps1. `own-page-filter`: the AST rule that no tools/check-*.ps1, no *.ps1 of a
        tools/check-*/ folder and not the module has its own filter of the page target (a `type` field against `page`), other than the three functions of the module and the named exceptions
        check-update.ps1 Get-ShellPage and check-netflix-pause.ps1 Read-ShellTile, which have a positive -match of `.url` on $ShellHost; each exception has exactly one filter. `own-page-filter-rule`:
        the old filter put back into two real scripts, short sources and the exceptions.
      - `write-case-result-*` (ticket 3.4, AD-20): Write-CaseResult prints `CASE PASS <case>`, `CASE FAIL <case>` (the detail in the indented lines under it) and `CASE SKIP <case>: <reason>`; it throws and prints nothing for a SKIP without a reason, a reason with PASS or FAIL or with a colon, a bad name, a bad result, a detail with PASS or SKIP and a second line of one case (-Ledger).
      - Wait-WindowTitle (ticket 10.9, E2E attempt 2): the title once it holds the wanted text (here after a few polls of a reader that
        first returns the bare 'Notepad'), the last title when it never does, and '' for no window.
      - Test-PopupHostClass (ticket 11.7, E2E attempt 1, F6): true for the popup host class of a packaged Notepad (`Microsoft.UI.Content.PopupWindowSiteBridge`, with or
        without a suffix), false for the "Save as" dialog class #32770, the Notepad window class, an empty name and a name that only contains the text.
      - Host check helpers (ticket 11.21, moved from check-moonlight-host, check-moonlight-return, check-audio-tiles, probe-moonlight-quit, check-home-s10, check-browserhost-restart and
        check-native-tracer): `tcp-port-open` and `tcp-port-closed` (Test-TcpPort on a listener of this self-test on 127.0.0.1, after it stopped, and a name that does not resolve),
        `window-class-own-window` and `window-class-zero` (Get-WindowClass of the WinForms window of the Save-Evidence case, of no window and of a window that is gone),
        `standin-events-*` (Read-StandInEvents: valid lines with LF and CRLF and an empty line, a last line cut off, no file, a file that a stream still has open for writing),
        `unexpected-log-*` (Get-UnexpectedLogProblems: an allowed and a not allowed entry with the exact line, -AllowedCommandErrors, -AllowFailedState) and `mark-and-since`
        (Get-Mark and Get-Since on the fixture of `run-entries-since`).
      - Check script helpers (ticket 11.19, moved from check-install, check-supervise, check-audio-tiles, check-smoke, check-hotfix-driver, check-update, check-moonlight-return and
        check-shell-long-title): `file-state` (the SHA-256 of a file, `absent` for no file), `last-rule` (the last `audioRuleApplied` of one root pid, $null for none), `new-found` (an empty
        list that stays a list), `check-edge-exe` (an msedge.exe under a planted place, '' for none and for blank roots), `free-port` (a port nobody listens on),
        `complete-step` (the record, the Note lines and the entry in -Failures for a pass, a fail and a forced status), `check-log-entries` and `check-log-no-folder` (the
        `mediastation-*.jsonl` files in order, a cut-off line and a blank line skipped, a file that a stream holds open for writing, no folder), `run-log-saved` (the lines of a run as
        run-<name>.jsonl without a BOM, written twice) and `start-test-task-missing` (the Note line names the task and a task that does not exist fails; no real task is started).
      - `input-injector-type-compiles` (ticket backlog-43, DW-515; always runs, also with -NoDesktop): the type that injects input for the two input hook desktop cases (Get-InputInjectorType, `MediaStationChecksSelfTest.InputInjector`)
        compiles in this edition (C# 5), has KeyDown, KeyUp, MouseMove, SetCursor and GetCursor, and the size of its INPUT structure is 40 in a 64-bit process and 28 in a 32-bit one; the hook of the live run (New-LiveRunInputHookWatch,
        Get-LiveRunInputHookType of tools/live-run/idle.ps1, dot-sourced at the top) is defined and its type compiles. It calls no SendInput, no SetCursorPos and no Start of the hook.
        The two desktop cases input-hook-sendinput-injected (F24 down and up and a mouse move of 4 px and back by SendInput: the hook must see at least one keyboard and one mouse event, all with Injected = $true) and
        `input-hook-setcursorpos-injected` (the cursor moves 1 px by SetCursorPos: the line `info: SetCursorPos mouse events=<n> injected=<k>` names the measured flag, and the case fails with injected=<k> of <n> or
        `no hook event for SetCursorPos in 2000 ms`) run in -DesktopOnly only.
      - `input-hook-case-verdicts` (ticket backlog-43, review; always runs, also with -NoDesktop): the pass rules of the two desktop cases (Get-InputHookSendInputVerdict, Get-InputHookSetCursorVerdict) on fake events
        of ConvertTo-LiveRunInputEvent: injected events pass; a real event, a missing kind, no event and an `overflow` event fail; the `info:` line and the detail name the counts.
      - Stop-Profile: a dead root pid does not throw, a live root is gone when it returns, no callback throws.
      - BrowserHost scripts on the module (ticket backlog-21, criteria 1 and 3):
        `browserhost-copies`: no tools/check-browserhost-*.ps1 defines any of the 9 functions of the ticket (Wait-For, Stop-Profile, Set-Front, Send-Key, Save-Evidence, Note,
        Get-RunEntries, Get-ProfileProcesses, Add-Jsonl) and the module defines each exactly once (AST; `browserhost-copies-rule` runs the rule on short sources: a copy counts, a
        call and another name do not; a scope prefix such as `function script:Note` counts). `get-profile-processes`: Get-ProfileProcesses on given process rows (a quoted
        path, an unquoted one, another profile, a $null and an empty command line, no rows with `.Count`, an explicit `-Processes $null`, the CIM default for an unused
        profile, an empty, blank or missing -ProfileDir that throws, not prompts, and does not list every browser).
        `browserhost-profile-calls` (and `-rule`): every call of Get-ProfileProcesses in those scripts, also module-qualified, passes the named `-ProfileDir $profileDir`
        (AST; another variable, a literal, no value or a positional call is reported). `get-profile-processes-cim`: the default CIM query finds a copy of cmd.exe named
        msedge.exe and one named chrome.exe by the folder in its command line, and nothing for another folder; an error there is a FAIL row, not a stop of the script.
        `missing-module`: each of check-browserhost-tracer, -reconnect, -errors, -adopt and -restart, copied alone to a new folder in %TEMP% and started from %TEMP% with
        `-SelfTest` by this edition, ends with a code other than 0 and names the full path of the missing MediaStation.Checks.psm1 next to the copy.

      - `nodesktop-cases-in-branch` and `nodesktop-branch-rule` (ticket 3.21, DW-419, ticket 6.14; both always run): the rule `Get-NoDesktopBranchProblems` reads the AST of a script. Each of
        the lists $desktopCases and $deferredEdgeCases is assigned once at the top level, as a literal @(...) of constant strings. $desktopCases is not empty; $deferredEdgeCases is the empty @() since ticket 4.7. No name is in a
        list twice or in both lists. Each name has at least one `Report -Name '<name>'` call. For a name of $deferredEdgeCases each such call is in a branch that -NoDesktop skips: the body of an if or
        elseif clause with the condition `-not $NoDesktop` or `!$NoDesktop`, or the body of an elseif or else clause after a first clause with the condition `$NoDesktop`.
        For a name of $desktopCases (ticket 6.14, AD-22) each such call is in the function Invoke-DesktopCases (one definition, at the top level). Each Report call in that function has a constant name of $desktopCases,
        and the function does not call Invoke-EdgeHeadlessCases. The function has two calls and no other: one in a branch that -NoDesktop skips (outside any function and script block), and one in the body of the top-level
        `if ($DesktopOnly)` (one clause, no else). Each call passes the parameters of the function by name, each with a variable as its value. The last statement of that body is an exit, and the body calls no Report, Write-CaseResult and Invoke-EdgeHeadlessCases. The if stands before the first top-level statement
        that calls one of these three. So -DesktopOnly runs the list $desktopCases and no other case. The rule reads where the calls are, not the flow of control.
        The first case runs the rule on this script. The second runs it on short sources and compares the number of problems with the expected one (0, or 1 or more).
      - `desktop-only-own-source-mutations` (ticket 6.14; always runs): the rule on four copies of this script in memory, each with one change (the exit of the -DesktopOnly branch removed, the main call of Invoke-DesktopCases
        taken out of `if (-not $NoDesktop)`, the call in the -DesktopOnly branch removed, the main call without one of its parameters). Each copy gets at least one problem with the expected word. The file on disk does not change.
      - `desktop-cases-function-variables` and `desktop-cases-function-variables-rule` (ticket 6.14, D7; both always run): each variable that the body of Invoke-DesktopCases reads is a parameter of the function or of a script block
        in it, is assigned in it, or is an automatic variable of a short list (`_`, `PSItem`, `PID`, `null`, `true`, `false`). The build does not run these cases, so this rule finds a variable that stayed behind when the body moved
        out of the main block. The first case runs the rule on this script. The second runs it on short sources.
      - `desktop-only-refuses-nodesktop`, `desktop-only-refuses-edgeonly` and `desktop-only-refuses-three-switches` (ticket 6.14; always run): this script as a child of this edition with -DesktopOnly and -NoDesktop, with -DesktopOnly
        and -EdgeOnly, and with all three. Each child ends with exit code 1 before the whole module is loaded and before any window, prints no CASE line and prints exactly two lines: `edition: ...` and the refusal.
        The child of -DesktopOnly alone is never started.
      - `selftest-runner-output-dir` (ticket 2.6, the deferral of 2.5): the runner on the fixture of two passing checks with `-OutputDir <folder>` ends with 0, the
        folder stays, and it holds `check-a-5.1.out.txt`, `check-a-7.out.txt`, `check-e-5.1.out.txt` and `check-e-7.out.txt`, each with the text `PASS case`.

    -EdgeOnly (ticket 4.6, DW-409): prints the `edition` line, loads the whole module and runs only the 7 Edge headless cases of $edgeHeadlessCases (Invoke-EdgeHeadlessCases), then ends with the usual
    verdict. No desktop case, no AST rule and no other case runs. Each of the 7 names gets exactly one `CASE` line (a name without a result gets `CASE FAIL` with the reason `no result`; since ticket
    4.7 Invoke-EdgeHeadlessCases does this in every run). With no msedge.exe each of the 7 gets `CASE FAIL` with the reason `msedge.exe not found`, not a SKIP. -EdgeOnly with -NoDesktop is refused:
    one line with the reason (-EdgeOnly has no desktop case, so -NoDesktop would change nothing), no `CASE` line, exit code 1. -EdgeOnly with -DesktopOnly is refused the same way (ticket 6.14).
    Headless Edge on a temp profile without an account is a test of layer L4 (AD-18, AD-19), not a live check.
    Since ticket 4.20 the run of -EdgeOnly with the real Edge is a case of every other run too (`edge-only-runs-the-seven-cases`), and the case `edge-cases-called` checks that both the main block and this branch
    call Invoke-EdgeHeadlessCases.

    -NoDesktop (ticket 2.6, split in two lists by ticket 3.21, the second one emptied by ticket 4.7; for tools/run-gates.ps1 and a machine with no desktop): leaves out the list $desktopCases, the
    10 cases that need a desktop: the Save-Evidence cases with a screenshot and a window of their own (`save-evidence-record`, `-passthru`, `-physical-pixels`, `-on-problem`,
    `-window`, `-window-gone`), `window-class-own-window`, `window-class-zero` and the two cases of the input hook of the live run (`input-hook-sendinput-injected` and `input-hook-setcursorpos-injected`, ticket backlog-43: the hook sees what SendInput and SetCursorPos inject). Each one prints `CASE SKIP <case>: -NoDesktop`. No window shows and no screenshot is taken. The 7 Edge headless cases (DW-409,
    `fetch-interceptor-live-holds-its-origin`, `-lets-another-origin-through`, `-holds-file`, `-stopped`, `-body-file-answers`, `-cleanup` and `fetch-interceptor-body-file-is-an-optional-parameter`)
    run as the other cases do: none of them is skipped, and with no msedge.exe each is a `CASE FAIL` (tools/adr-gate-nodesktop-skips-headless-edge-cases.md). The list $deferredEdgeCases is the empty
    literal @(); the AST rule still reads it. The last two lines before the verdict are `NODESKTOP excluded=<n>` (n = the length of $desktopCases) and `DEFERRED excluded=<n>` (n = the length of
    $deferredEdgeCases, so 0). The gate fails the step of a run with -NoDesktop that lacks one of them, and one with `DEFERRED excluded` above 0. Without the switch the script runs as before and
    prints neither line. -DesktopOnly is the opposite of -NoDesktop: it runs only the cases that -NoDesktop leaves out.

    -DesktopOnly (ticket 6.14, AD-22; the opposite of -NoDesktop): prints the `edition` line, loads the whole module and runs only the cases of $desktopCases (Invoke-DesktopCases: a WinForms window, a screenshot, and the real input hook of the live run with SendInput and SetCursorPos). Each
    case that has a result gets its `CASE` line from Report (Write-CaseResult). No Edge case, no AST rule and no other case runs. The line `DESKTOPONLY cases=<n>` (n = the length of $desktopCases) comes before the verdict.
    The verdict is `All module cases passed.` and exit code 0, or `FAILED: <k> problem(s)` and exit code 1. An error that stops the cases gives one line `FAILED: the desktop cases stopped: <message>` and exit code 1, with no `DESKTOPONLY` line.
    The temp folder of the run is removed in every case. A case with no result (`save-evidence-physical-pixels` with no screenshot, or with no display mode from WMI) has no `CASE` line and no `CASE FAIL`: the script that reads
    the run judges the missing line (AD-22: `could-not-run`). -DesktopOnly with -NoDesktop or with -EdgeOnly is refused: one line with the reason, no `CASE` line, exit code 1 (with all three switches the line is the one of
    -NoDesktop). The refusal ends before the whole module is loaded and before any window. This run is the source of the result of the map items `desktop:check-checks-module#<case>` in the live run of an epic (L5).
    It does not run in the build and not in the gate, because it opens a window, takes a screenshot and injects keys and mouse moves; the build checks only the refusals (in a child) and the rules on the AST.

    Ticket backlog-47 (DW-452, AD-22): the step record and the cleanup frame of the module (New-StepRecord, Add-StepBegin, Start-StepPart, Complete-StepPart, Add-StepFailure, Save-StepResult, Get-StepPartResult, Invoke-RunCleanup).
    The cases step-record, step-begin, step-part, step-failure, save-step-result (the order of the result rules), step-part-result, step-record-missing, run-cleanup, run-cleanup-on-problem, run-cleanup-handler-throws, run-cleanup-step-part, run-cleanup-scope, run-cleanup-break and run-cleanup-fixed-list run the functions on their own.
    run-cleanup-exit and run-cleanup-throw run a child of the same edition whose try leaves with exit 2 or with a throw: the finally cleans up through the frame and the exit code stays. step-seam-copies is a rule on the AST of every check:
    no local copy of the seam, no counter rule, no write to the data of a step outside the module, no Invoke-RunCleanup outside a finally and no finally that cleans up outside the frame. step-seam-copies-rule mutates
    check-netflix-screens.ps1 thirteen times (C1-C13) and demands that the rule finds each one, with a control text that it must not flag. step-part-ids is a rule on the AST: a Get-StepPartResult -Id with a literal id needs a Start-StepPart or Add-StepBegin with that id and a place in $Steps, and is the id of the step whose result it gives; step-part-ids-rule mutates check-browserhost-reload.ps1 four times (I1-I4).

    Ticket backlog-49 (DW-562, DW-433, AD-22): cleanup-frame-in-step is a rule on the AST of every check: the end frame of the cleanup (Invoke-RunCleanup in the finally of a top-level try, outside every function) is inside the window of a step, so a problem of the cleanup gives a STEP FAIL line. In the mark shape, a Write-MissingSteps between the frame and the line of that step passes -Except with its id.
    cleanup-frame-in-step-rule mutates check-browserhost-reload.ps1, check-moonlight-host.ps1, check-browserhost-e2e.ps1 and check-browserhost-tracer.ps1 (F1-F6), with a control text that it must not flag.

    Ticket backlog-50 (DW-497, DW-564, DW-565, AD-22): a fault of a check or of its cleanup does not lose a fact.
    write-step-result-reason-fail: a bad or a missing reason of NOT-APPLICABLE or COULD-NOT-RUN gives `STEP <id> FAIL`, a PROBLEM line and one entry in the list of the step record, and the next steps get their lines.
    run-cleanup-problem-line (the frame writes the PROBLEM line of a problem it adds itself, also when the log cannot be written), run-cleanup-handler-added (no second entry after a handler that added one and threw),
    run-cleanup-record-shape (a List[object] gets a record that Get-DpadVerdict and Get-DpadStepResults of check-netflix-dpad/verdict.ps1 read), save-step-result-again (the reason belongs to the last save).
    cleanup-problem-wiring is a rule on the AST of the checks of the ticket: no action and no handler of Invoke-RunCleanup adds a problem without a PROBLEM line, and a handler calls Problem; cleanup-problem-wiring-rule mutates check-netflix-playback.ps1 and check-netflix-dpad.ps1.

    Ticket backlog-54 (DW-500, AD-22): miss-branch-fail is a rule on the AST of check-browserhost-action.ps1 (step 3) and check-browserhost-reload.ps1 (steps 2 and 3): the one
    step result of the step gives FAIL with no reason when the run had no hit, and no Stop-CouldNotRun or Stop-NotApplicable depends on a miss. miss-branch-fail-rule mutates both scripts, six times per step.

    Exit code 0 only when every case passes, else 1.

.PARAMETER NoDesktop
    Leave out the 10 cases that need a desktop (see the description). Print `CASE SKIP <case>: -NoDesktop` for each, then `NODESKTOP excluded=<n>` and `DEFERRED excluded=0` at the end.
    The 7 Edge headless cases still run.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1

.EXAMPLE
    pwsh -NoProfile -File tools/check-checks-module.ps1

.PARAMETER EdgeOnly
    Run only the 7 Edge headless cases (see the description). Cannot be used with -NoDesktop or -DesktopOnly.

.PARAMETER DesktopOnly
    Run only the cases of $desktopCases (a WinForms window, a screenshot, the input hook with SendInput and SetCursorPos), print `DESKTOPONLY cases=<n>` and the verdict (see the description). Cannot be used with -NoDesktop or -EdgeOnly.
    Not for the build and not for the gate: it opens a window, takes a screenshot and injects input.

.EXAMPLE
    pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop

.EXAMPLE
    pwsh -NoProfile -File tools/check-checks-module.ps1 -EdgeOnly

.EXAMPLE
    pwsh -NoProfile -File tools/check-checks-module.ps1 -DesktopOnly
#>
param([switch]$NoDesktop, [switch]$EdgeOnly, [switch]$DesktopOnly)

$ErrorActionPreference = 'Stop'
$modulePath = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
$moved = @('Note', 'Wait-For', 'Get-RunEntries', 'Add-Jsonl', 'Send-Key', 'Set-Front', 'Stop-Profile', 'Save-Evidence', 'Wait-ForegroundLock', 'Get-ForegroundLockState', 'Get-ForegroundLockEnvOwner', 'Set-ForegroundLockEnvOwner', 'Test-LockOwnerAlive', 'Set-ChecksPSModulePath', 'Get-OskReplayText', 'Get-OskShowLeaks', 'Get-ShellAfterOskClose', 'Get-ShellAfterBackBudgetMs', 'Read-ForegroundSettleMs', 'Resolve-CursorLanding', 'Get-MaxClipInset', 'Test-ClipInsetOfWindow', 'Get-MoonlightClientPath', 'Get-NotepadProcessCount', 'Get-WindowTitleText', 'Test-PopupHostClass', 'Wait-WindowTitle', 'Get-ManagedShellHandle', 'Send-ShellTileKey', 'Send-AppMenuKey', 'Get-RunEntriesSince', 'Test-FailedStateEntry', 'Get-SlowPageOrigin', 'Write-SlowPageDriver', 'Get-CheckBrowserArguments', 'Start-CheckBrowser', 'Get-FetchPausedAction', 'Start-FetchInterceptor', 'Stop-FetchInterceptor', 'Read-FetchHolds', 'Get-FetchHoldProblems', 'Get-TrustSnapshot', 'Get-TrustProblems', 'Get-DropEntryProblems', 'Get-AdoptionWindowProblems', 'Test-TcpPortListening', 'Get-UserCdpPorts', 'ConvertTo-UtcOffset', 'ConvertTo-Entries', 'Test-PathUnderFolder', 'Get-PreflightReason', 'Get-FolderHash', 'Invoke-ToolScript', 'Get-ProcessesUnder', 'Stop-ProcessesUnder', 'Get-MediaStationProcessesUnder', 'Find-SupervisorPair', 'Get-ParentageProblems', 'Get-TaskFacts', 'Get-TaskProblems', 'Get-SupervisorPidSince', 'Write-CheckConfig', 'Get-InstallJsonProblems', 'Get-UserLogStartProblems', 'Copy-NetflixProfile', 'Get-StartPids', 'Test-TcpPort', 'Get-WindowClass', 'Read-StandInEvents', 'Get-UnexpectedLogProblems', 'Get-Mark', 'Get-Since', 'Get-FileState', 'Get-LastRule', 'New-Found', 'Get-CheckEdgeExe', 'Select-CdpPageTarget', 'Select-SinglePageTarget', 'Select-PageTargets', 'Get-CheckChildEnvironment', 'Start-CheckChildProcess', 'Get-FreePort', 'Complete-Step', 'Write-StepResult', 'Get-StepReasonResult', 'Get-StepLineProblems', 'Get-StopReason', 'Write-UnfinishedSteps', 'New-StepRecord', 'Add-StepBegin', 'Start-StepPart', 'Complete-StepPart', 'Add-StepFailure', 'Save-StepResult', 'Get-StepPartResult', 'Invoke-RunCleanup', 'Get-RunnerRefusal', 'Test-UnderRunner', 'Write-CaseResult', 'Read-CheckLog', 'Save-RunLog', 'Start-TestTask', 'Read-IdleMachineConfig', 'Get-IdleFacts', 'Get-IdleVerdict')
# Moved for the check-browserhost-* scripts only (ticket backlog-21). Not in $moved: the scripts of other epics define their own Get-ProfileProcesses, so the
# rule "no tools/*.ps1 defines a moved name" does not hold for it (`browserhost-copies` guards the BrowserHost scripts instead).
$browserHostMoved = @('Get-ProfileProcesses')
$failures = 0
# Ticket 3.4: Report prints through Write-CaseResult, and Report runs before the case import loads the whole module (Import-Module -Force below),
# so this one function is imported first. One ledger for the whole run: a second CASE line for the same case name throws.
Import-Module $modulePath -Function Write-CaseResult -DisableNameChecking
$caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
# Ticket 2.6, split by ticket 3.21 (DW-419, AD-20, tools/adr-gate-nodesktop-skips-headless-edge-cases.md): two lists of the cases that -NoDesktop leaves out.
# $desktopCases: the cases that need a desktop (a WinForms window, a screenshot). Each one gets `CASE SKIP <name>: -NoDesktop` and the line `NODESKTOP excluded=<n>` counts them.
# tools/test-coverage-map.ps1 reads this list from the AST and wants an item `desktop:check-checks-module#<name>` in the map for each name.
$desktopCases = @(
    'save-evidence-record', 'save-evidence-passthru', 'save-evidence-physical-pixels', 'save-evidence-on-problem', 'save-evidence-window',
    'window-class-own-window', 'window-class-zero', 'save-evidence-window-gone',
    'input-hook-sendinput-injected', 'input-hook-setcursorpos-injected'
)
# $deferredEdgeCases (ticket 3.21 gave it the 7 Edge names of DW-409; ticket 4.7 emptied it, DW-409 is closed): the cases that -NoDesktop would defer. It stays as the one literal @() on one line:
# the AST rule (Get-NoDesktopBranchProblems) and the test of the gate text (RunGatesScriptTests) read this one assignment, and the line `DEFERRED excluded=<n>` counts it. The gate fails a
# step with n above 0 and a `CASE SKIP <name>: deferred DW-409` line. Do not put a case back: the 7 Edge cases are in $edgeHeadlessCases and always run.
$deferredEdgeCases = @()
# $edgeHeadlessCases (ticket 4.6, DW-409): the 7 Edge headless cases that Invoke-EdgeHeadlessCases runs in every run, also with -NoDesktop (ticket 4.7). -EdgeOnly runs them alone, and a run
# without msedge.exe prints a CASE FAIL for each of them. It is the only source of their names. The case `edge-cases-list` checks that each name of $deferredEdgeCases is here and that each
# name here has a Report -Name call.
$edgeHeadlessCases = @(
    'fetch-interceptor-live-holds-its-origin', 'fetch-interceptor-live-lets-another-origin-through', 'fetch-interceptor-live-holds-file', 'fetch-interceptor-live-stopped',
    'fetch-interceptor-live-body-file-answers', 'fetch-interceptor-body-file-is-an-optional-parameter', 'fetch-interceptor-live-cleanup'
)
# The origin of the slow start page of the checks (the interceptor cases and the Edge cases use it).
$slowOrigin = 'https://slow-check.mediastation.invalid'

# Ticket backlog-43 (DW-515): the two desktop cases `input-hook-sendinput-injected` and `input-hook-setcursorpos-injected` start the real low-level hook of the live run (New-LiveRunInputHookWatch of
# tools/live-run/idle.ps1) and inject input into it. The file only defines functions and two script variables: nothing is compiled and no hook starts until a case calls Get-LiveRunInputHookType.
. (Join-Path $PSScriptRoot 'live-run\idle.ps1')

function Get-InputInjectorType {
    # The type that injects one key or one mouse move with SendInput and moves the cursor with SetCursorPos (C# 5 syntax, compiled once per process; Add-Type installs nothing and sends nothing).
    # Only Invoke-DesktopCases calls its methods. KeyDown and KeyUp send one key event of a virtual key and return the number of events that SendInput accepted; MouseMove sends one relative move
    # (MOUSEEVENTF_MOVE) and returns the same number; SetCursor is SetCursorPos; GetCursor is GetCursorPos as @(x, y); InputSize is the size of the INPUT structure (40 in a 64-bit process, 28 in a 32-bit one).
    if (-not ('MediaStationChecksSelfTest.InputInjector' -as [type])) {
        Add-Type -Language CSharp -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace MediaStationChecksSelfTest
{
    public static class InputInjector
    {
        private const uint INPUT_MOUSE = 0;
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint MOUSEEVENTF_MOVE = 0x0001;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public UIntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public UIntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT { public uint type; public INPUTUNION u; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);

        public static int InputSize { get { return Marshal.SizeOf(typeof(INPUT)); } }

        private static uint Send(INPUT input)
        {
            INPUT[] inputs = new INPUT[] { input };
            return SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static uint KeyDown(ushort virtualKey)
        {
            INPUT input = new INPUT();
            input.type = INPUT_KEYBOARD;
            input.u.ki.wVk = virtualKey;
            return Send(input);
        }

        public static uint KeyUp(ushort virtualKey)
        {
            INPUT input = new INPUT();
            input.type = INPUT_KEYBOARD;
            input.u.ki.wVk = virtualKey;
            input.u.ki.dwFlags = KEYEVENTF_KEYUP;
            return Send(input);
        }

        public static uint MouseMove(int dx, int dy)
        {
            INPUT input = new INPUT();
            input.type = INPUT_MOUSE;
            input.u.mi.dx = dx;
            input.u.mi.dy = dy;
            input.u.mi.dwFlags = MOUSEEVENTF_MOVE;
            return Send(input);
        }

        public static bool SetCursor(int x, int y) { return SetCursorPos(x, y); }

        public static int[] GetCursor()
        {
            POINT point;
            if (!GetCursorPos(out point)) { throw new InvalidOperationException("GetCursorPos failed, error " + Marshal.GetLastWin32Error()); }
            return new int[] { point.x, point.y };
        }
    }
}
'@
    }
    return ('MediaStationChecksSelfTest.InputInjector' -as [type])
}

function Get-InputHookSendInputVerdict {
    # Pure (ticket backlog-43, review). The rule of input-hook-sendinput-injected on the events of Stop (ConvertTo-LiveRunInputEvent): at least one keyboard and one mouse event, and every event
    # injected (an `overflow` event is not injected). Returns @{ Ok; Detail }. The case input-hook-case-verdicts tests it with no desktop.
    param([object[]]$Events = @())
    $all = @($Events | Where-Object { $null -ne $_ })
    $keyboard = @($all | Where-Object { $_.Kind -ceq 'keyboard' })
    $mouse = @($all | Where-Object { $_.Kind -ceq 'mouse' })
    $notInjected = @($all | Where-Object { $_.Injected -ne $true })
    $flags = (@($all | ForEach-Object { '{0}:0x{1:X}' -f $_.Kind, $_.Flags })) -join ' '
    return @{
        Ok = ($keyboard.Count -ge 1 -and $mouse.Count -ge 1 -and $notInjected.Count -eq 0)
        Detail = "keyboard events=$($keyboard.Count) mouse events=$($mouse.Count) not injected=$($notInjected.Count) events [$flags]"
    }
}

function Get-InputHookSetCursorVerdict {
    # Pure (ticket backlog-43, review). The rule of input-hook-setcursorpos-injected on the events of Stop: pass only when there is at least one `mouse` event, every `mouse` event is injected and the
    # hook lost no event (`overflow`). Returns @{ Ok; Detail; Info }; Info is the line `info: SetCursorPos mouse events=<n> injected=<k>`. The case input-hook-case-verdicts tests it with no desktop.
    param([object[]]$Events = @())
    $all = @($Events | Where-Object { $null -ne $_ })
    $mouse = @($all | Where-Object { $_.Kind -ceq 'mouse' })
    $injected = @($mouse | Where-Object { $_.Injected -eq $true })
    $overflow = @($all | Where-Object { $_.Kind -ceq 'overflow' })
    $flags = (@($all | ForEach-Object { '{0}:0x{1:X}' -f $_.Kind, $_.Flags })) -join ' '
    $info = 'info: SetCursorPos mouse events={0} injected={1}' -f $mouse.Count, $injected.Count
    if ($overflow.Count -gt 0) { return @{ Ok = $false; Detail = "the hook lost events (overflow), injected=$($injected.Count) of $($mouse.Count), events [$flags]"; Info = $info } }
    if ($mouse.Count -eq 0) { return @{ Ok = $false; Detail = 'no hook event for SetCursorPos in 2000 ms'; Info = $info } }
    if ($injected.Count -ne $mouse.Count) { return @{ Ok = $false; Detail = "injected=$($injected.Count) of $($mouse.Count), events [$flags]"; Info = $info } }
    return @{ Ok = $true; Detail = ''; Info = $info }
}

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger }
    else { $script:failures++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger }
}

function Get-OtherOriginProblems {
    # The rule of the case `fetch-interceptor-live-lets-another-origin-through` (DW-470): a navigation to an origin the interceptor does not watch ends with an answer of the browser that carries an
    # error (the host does not exist), and the interceptor holds nothing of that origin (no line of -Holds with its url). It looks at events, never at the wall clock: a slow name lookup (NXDOMAIN)
    # is no problem, a request that the interceptor held is (it ends with no error or with no answer at all). Pure: -Reply is the reply to Page.navigate (or $null), -Holds the lines of the holds file.
    param([object]$Reply, [object[]]$Holds, [string]$Origin)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $Reply) { $problems.Add("no answer to the navigation to $Origin") }
    elseif ($null -ne $Reply.PSObject.Properties['error']) { $problems.Add("the navigation to $Origin was answered with a CDP error: $($Reply.error.message)") }
    elseif ([string]::IsNullOrEmpty([string]$Reply.result.errorText)) { $problems.Add("the navigation to $Origin ended with no error: the request was answered, not let through to a missing host") }
    $wanted = $null
    if (-not [Uri]::TryCreate($Origin, [UriKind]::Absolute, [ref]$wanted)) { $problems.Add("the origin $Origin is not an absolute URL, so no record can be compared with it") }
    foreach ($hold in @($Holds | Where-Object { $null -ne $_ })) {
        $uri = $null
        if ($null -ne $wanted -and [Uri]::TryCreate([string]$hold.url, [UriKind]::Absolute, [ref]$uri) -and $uri.Scheme -ieq $wanted.Scheme -and $uri.Host -ieq $wanted.Host -and $uri.Port -eq $wanted.Port) {
            $problems.Add(("the interceptor recorded {0} {1} ({2}) for {3}" -f $hold.action, $hold.url, $hold.result, $Origin))
        }
    }
    return $problems.ToArray()
}

function Get-HostText {
    # What a call wrote with Write-Host (stream 6), as lines; always an array, also for one line.
    param([object[]]$Output)
    return , [string[]]@($Output | Where-Object { $_ -is [System.Management.Automation.InformationRecord] } | ForEach-Object { [string]$_.MessageData })
}

function Remove-AnsiCode {
    # The text without the ANSI colour codes. pwsh 7 colours the error of a child, also in a redirected stderr, and can put the codes at the wrap of a line, inside the wanted reason.
    param([string]$Text)
    return ($Text -replace '\x1b\[[0-9;]*m', '')
}

function Test-ChildErrorText {
    # $true when the error text of a child holds $Reason. The error view of a child wraps long lines, so colour codes, white space and `|` do not count, in the text and in the reason.
    param([string]$Text, [string]$Reason)
    return ((Remove-AnsiCode -Text $Text) -replace '[\s|]', '').Contains(($Reason -replace '[\s|]', ''))
}

function Get-NoDesktopCondition {
    # The kind of the condition of an if clause: 'plain' for `$NoDesktop`, 'not' for `-not $NoDesktop` and `!$NoDesktop`, '' for any other (the variable name has no case, as in PowerShell).
    param([System.Management.Automation.Language.Ast]$Condition)
    if ($Condition -isnot [System.Management.Automation.Language.PipelineAst] -or $Condition.PipelineElements.Count -ne 1 -or $Condition.PipelineElements[0] -isnot [System.Management.Automation.Language.CommandExpressionAst]) { return '' }
    $expression = $Condition.PipelineElements[0].Expression
    if ($expression -is [System.Management.Automation.Language.VariableExpressionAst]) { if ($expression.VariablePath.UserPath -ieq 'NoDesktop') { return 'plain' } else { return '' } }
    if ($expression -is [System.Management.Automation.Language.UnaryExpressionAst] -and ($expression.TokenKind -eq [System.Management.Automation.Language.TokenKind]::Not -or $expression.TokenKind -eq [System.Management.Automation.Language.TokenKind]::Exclaim) -and
        $expression.Child -is [System.Management.Automation.Language.VariableExpressionAst] -and $expression.Child.VariablePath.UserPath -ieq 'NoDesktop') { return 'not' }
    return ''
}

function Test-InNoDesktopBranch {
    # $true when a clause of an if above $Node is a branch that -NoDesktop skips: the body of a clause with the condition `-not $NoDesktop`, or the body of an elseif (index 1 or more)
    # or the else of an if whose first clause has the condition `$NoDesktop`. One such ancestor is enough.
    param([System.Management.Automation.Language.Ast]$Node)
    $child = $Node
    $parent = $Node.Parent
    while ($null -ne $parent) {
        if ($parent -is [System.Management.Automation.Language.IfStatementAst]) {
            $first = Get-NoDesktopCondition -Condition $parent.Clauses[0].Item1
            for ($i = 0; $i -lt $parent.Clauses.Count; $i++) {
                if ([object]::ReferenceEquals($parent.Clauses[$i].Item2, $child)) {
                    if ((Get-NoDesktopCondition -Condition $parent.Clauses[$i].Item1) -eq 'not') { return $true }
                    if ($i -ge 1 -and $first -eq 'plain') { return $true }
                }
            }
            if ($null -ne $parent.ElseClause -and [object]::ReferenceEquals($parent.ElseClause, $child) -and $first -eq 'plain') { return $true }
        }
        $child = $parent
        $parent = $parent.Parent
    }
    return $false
}

function Get-ConstantStringList {
    # The strings of the literal @('a', 'b') that $Right (the right side of an assignment) is, as a string array (empty for @()); $null when it is not such a literal (a variable or an expression inside, or no @(...)).
    param($Right)
    if ($Right -is [System.Management.Automation.Language.PipelineAst] -and $Right.PipelineElements.Count -eq 1) { $Right = $Right.PipelineElements[0] }
    if ($Right -isnot [System.Management.Automation.Language.CommandExpressionAst] -or $Right.Expression -isnot [System.Management.Automation.Language.ArrayExpressionAst]) { return $null }
    $names = New-Object System.Collections.Generic.List[string]
    foreach ($statement in @($Right.Expression.SubExpression.Statements)) {
        if ($statement -isnot [System.Management.Automation.Language.PipelineAst] -or $statement.PipelineElements.Count -ne 1 -or $statement.PipelineElements[0] -isnot [System.Management.Automation.Language.CommandExpressionAst]) { return $null }
        $expression = $statement.PipelineElements[0].Expression
        $items = if ($expression -is [System.Management.Automation.Language.ArrayLiteralAst]) { @($expression.Elements) } else { @($expression) }
        foreach ($item in $items) {
            if ($item -isnot [System.Management.Automation.Language.StringConstantExpressionAst] -or $item.StringConstantType -eq [System.Management.Automation.Language.StringConstantType]::BareWord) { return $null }
            $names.Add($item.Value)
        }
    }
    return , $names.ToArray()
}

function Test-VariableNamed {
    # $true when $Node is the variable expression $Name (a scope prefix script:, global: or local: is allowed; the name has no case, as in PowerShell).
    param($Node, [string]$Name)
    return ($Node -is [System.Management.Automation.Language.VariableExpressionAst]) -and (($Node.VariablePath.UserPath -replace '^(script|global|local):', '') -ieq $Name)
}

function Test-PlainSwitchCondition {
    # $true when the condition of an if clause is the plain variable $Name (`if ($DesktopOnly)`).
    param([System.Management.Automation.Language.Ast]$Condition, [string]$Name)
    if ($Condition -isnot [System.Management.Automation.Language.PipelineAst] -or $Condition.PipelineElements.Count -ne 1 -or $Condition.PipelineElements[0] -isnot [System.Management.Automation.Language.CommandExpressionAst]) { return $false }
    return (Test-VariableNamed -Node $Condition.PipelineElements[0].Expression -Name $Name)
}

function Get-CallsOf {
    # The calls (command ASTs) under $Root whose command name is one of $Names (the name has no case). A call with a name that is not a constant has no name and is not found.
    param([System.Management.Automation.Language.Ast]$Root, [string[]]$Names)
    return @($Root.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $null -ne $n.GetCommandName() -and $Names -icontains $n.GetCommandName() }, $true))
}

function Get-ReportCallName {
    # The constant name of a `Report -Name '<name>'` call; $null for a call with no -Name or with a name that is not a constant string.
    param([System.Management.Automation.Language.CommandAst]$Command)
    for ($i = 1; $i -lt $Command.CommandElements.Count; $i++) {
        $element = $Command.CommandElements[$i]
        if ($element -is [System.Management.Automation.Language.CommandParameterAst] -and $element.ParameterName -ieq 'Name') {
            $value = if ($null -ne $element.Argument) { $element.Argument } elseif ($i + 1 -lt $Command.CommandElements.Count) { $Command.CommandElements[$i + 1] } else { $null }
            if ($value -is [System.Management.Automation.Language.StringConstantExpressionAst]) { return $value.Value }
            return $null
        }
    }
    return $null
}

function Test-InsideNode {
    # $true when $Container is one of the parents above $Node.
    param([System.Management.Automation.Language.Ast]$Node, [System.Management.Automation.Language.Ast]$Container)
    for ($up = $Node.Parent; $null -ne $up; $up = $up.Parent) { if ([object]::ReferenceEquals($up, $Container)) { return $true } }
    return $false
}

function Get-DesktopOnlyBranchProblems {
    # Ticket 6.14 (AD-22), the rules D3 and D4 on the AST of a script; an empty list is good. The function Invoke-DesktopCases has two calls and no other:
    #  - the main call: in a branch that -NoDesktop skips (Test-InNoDesktopBranch), outside a function and a script block, and exactly one;
    #  - the call of -DesktopOnly: in the body of an if at the top level of the script with the plain condition $DesktopOnly, one clause and no else, and exactly one. The last statement of that body is an exit,
    #    and the body calls no Report, Write-CaseResult and Invoke-EdgeHeadlessCases. The if stands before the first top-level statement (not a function definition) that calls one of these three.
    # Together they say: -DesktopOnly runs the list $desktopCases and no other case. The rule reads where the calls are, not the flow of control (as the rule of Invoke-EdgeHeadlessCases does).
    param([System.Management.Automation.Language.ScriptBlockAst]$Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    $topLevel = @(foreach ($block in @($Ast.BeginBlock, $Ast.ProcessBlock, $Ast.EndBlock)) { if ($null -ne $block) { @($block.Statements) } })
    $caseCommands = @('Report', 'Write-CaseResult', 'Invoke-EdgeHeadlessCases')
    $branches = @($topLevel | Where-Object { $_ -is [System.Management.Automation.Language.IfStatementAst] -and (Test-PlainSwitchCondition -Condition $_.Clauses[0].Item1 -Name 'DesktopOnly') })
    $branchBody = $null
    if ($branches.Count -ne 1) { $problems.Add(('the script has {0} top-level if ($DesktopOnly) branch(es), expected 1' -f $branches.Count)) }
    if ($branches.Count -ge 1) {
        $branch = $branches[0]
        if ($branch.Clauses.Count -ne 1 -or $null -ne $branch.ElseClause) { $problems.Add('the branch if ($DesktopOnly) must have one clause and no else') }
        else {
            $branchBody = $branch.Clauses[0].Item2
            $statements = @($branchBody.Statements)
            if ($statements.Count -eq 0 -or $statements[$statements.Count - 1] -isnot [System.Management.Automation.Language.ExitStatementAst]) { $problems.Add('the last statement of the branch if ($DesktopOnly) must be an exit') }
            foreach ($other in @(Get-CallsOf -Root $branchBody -Names $caseCommands)) { $problems.Add(('the branch if ($DesktopOnly) calls {0} at line {1}; it may run only Invoke-DesktopCases' -f $other.GetCommandName(), $other.Extent.StartLineNumber)) }
        }
        $firstCaseStatement = @($topLevel | Where-Object { $_ -isnot [System.Management.Automation.Language.FunctionDefinitionAst] -and @(Get-CallsOf -Root $_ -Names $caseCommands).Count -gt 0 }) | Select-Object -First 1
        if ($null -ne $firstCaseStatement -and $firstCaseStatement.Extent.StartOffset -lt $branch.Extent.StartOffset) {
            $problems.Add(('the branch if ($DesktopOnly) stands after the statement at line {0}, which calls Report, Write-CaseResult or Invoke-EdgeHeadlessCases' -f $firstCaseStatement.Extent.StartLineNumber))
        }
    }
    $mainCount = 0
    $branchCount = 0
    # The parameters of the function (the names of its param block); each call passes exactly these, each with a variable as its value.
    $definitions = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ieq 'Invoke-DesktopCases' }, $true))
    $wanted = @()
    if ($definitions.Count -eq 1 -and $null -ne $definitions[0].Body.ParamBlock) { $wanted = @($definitions[0].Body.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath }) }
    foreach ($call in @(Get-CallsOf -Root $Ast -Names @('Invoke-DesktopCases'))) {
        $line = $call.Extent.StartLineNumber
        $why = ''
        for ($up = $call.Parent; $null -ne $up; $up = $up.Parent) {
            if ($up -is [System.Management.Automation.Language.FunctionDefinitionAst]) { $why = 'it is in a function'; break }
            if ($up -is [System.Management.Automation.Language.ScriptBlockExpressionAst]) { $why = 'it is in a script block'; break }
        }
        if ($why -ne '') { $problems.Add(('Invoke-DesktopCases is called at line {0}, but {1}' -f $line, $why)); continue }
        $given = New-Object System.Collections.Generic.List[string]
        $badValue = $false
        $elements = @($call.CommandElements)
        for ($k = 1; $k -lt $elements.Count; $k++) {
            if ($elements[$k] -isnot [System.Management.Automation.Language.CommandParameterAst]) { $badValue = $true; continue }
            $given.Add($elements[$k].ParameterName)
            $value = $elements[$k].Argument
            if ($null -eq $value -and $k + 1 -lt $elements.Count) { $k++; $value = $elements[$k] }
            if ($value -isnot [System.Management.Automation.Language.VariableExpressionAst]) { $badValue = $true }
        }
        $differs = @($wanted | Where-Object { $given -inotcontains $_ }).Count -gt 0 -or @($given | Where-Object { $wanted -inotcontains $_ }).Count -gt 0
        if ($differs -or $badValue) { $problems.Add(('Invoke-DesktopCases is called at line {0} with the parameters [{1}], expected [{2}], each with a variable as its value' -f $line, ($given -join ', '), ($wanted -join ', '))) }
        if ($null -ne $branchBody -and $call.Extent.StartOffset -ge $branchBody.Extent.StartOffset -and $call.Extent.EndOffset -le $branchBody.Extent.EndOffset) { $branchCount++; continue }
        if (Test-InNoDesktopBranch -Node $call) { $mainCount++; continue }
        $problems.Add(('Invoke-DesktopCases is called at line {0}, but it is neither in the body of if ($DesktopOnly) nor in a branch that -NoDesktop skips' -f $line))
    }
    if ($mainCount -ne 1) { $problems.Add(('the main block has {0} call(s) of Invoke-DesktopCases in a branch that -NoDesktop skips, expected 1' -f $mainCount)) }
    if ($branchCount -ne 1) { $problems.Add(('the branch if ($DesktopOnly) has {0} call(s) of Invoke-DesktopCases, expected 1' -f $branchCount)) }
    return $problems.ToArray()
}

function Get-DesktopFunctionVariableProblems {
    # Ticket 6.14 (D7): every variable that the body of Invoke-DesktopCases reads is a parameter of the function, a parameter of a script block in it, a variable that it assigns (an assignment or the variable of a foreach),
    # or an automatic variable of the short list below. The build does not run these cases (a window, a screenshot), so a variable that stayed behind when the body moved out of the main block (`$temp`) would show only in a live run.
    # Returns the problems as text, each name once; an empty list is good.
    param([System.Management.Automation.Language.ScriptBlockAst]$Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    $functions = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ieq 'Invoke-DesktopCases' }, $true))
    if ($functions.Count -ne 1) { $problems.Add(('the script has {0} definition(s) of the function Invoke-DesktopCases, expected 1' -f $functions.Count)); return $problems.ToArray() }
    $function = $functions[0]
    $automatic = @('_', 'PSItem', 'PID', 'null', 'true', 'false')
    $defined = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($parameter in $function.FindAll({ param($n) $n -is [System.Management.Automation.Language.ParameterAst] }, $true)) { [void]$defined.Add($parameter.Name.VariablePath.UserPath) }
    foreach ($assignment in $function.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] }, $true)) {
        $targets = @($assignment.Left)
        if ($assignment.Left -is [System.Management.Automation.Language.ArrayLiteralAst]) { $targets = @($assignment.Left.Elements) }
        foreach ($target in $targets) {
            if ($target -is [System.Management.Automation.Language.ConvertExpressionAst]) { $target = $target.Child }
            if ($target -is [System.Management.Automation.Language.VariableExpressionAst]) { [void]$defined.Add($target.VariablePath.UserPath) }
        }
    }
    foreach ($loop in $function.FindAll({ param($n) $n -is [System.Management.Automation.Language.ForEachStatementAst] }, $true)) { [void]$defined.Add($loop.Variable.VariablePath.UserPath) }
    $reported = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($variable in $function.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] }, $true)) {
        $name = $variable.VariablePath.UserPath
        if ($defined.Contains($name) -or $automatic -icontains $name) { continue }
        if ($reported.Add($name)) { $problems.Add(('the function Invoke-DesktopCases reads ${0} at line {1}; it is no parameter, is not assigned in the function and is no automatic variable of the list' -f $name, $variable.Extent.StartLineNumber)) }
    }
    return $problems.ToArray()
}
function Get-NoDesktopBranchProblems {
    # The rule of ticket 3.21 (DW-419) on the AST of a script: the lists $desktopCases and $deferredEdgeCases and the Report calls of their cases. Returns the problems as text; an empty list is good.
    param([System.Management.Automation.Language.ScriptBlockAst]$Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    # The begin, process and end blocks are all top level (as in tools/test-coverage-map.ps1).
    $topLevel = @(foreach ($block in @($Ast.BeginBlock, $Ast.ProcessBlock, $Ast.EndBlock)) { if ($null -ne $block) { @($block.Statements) } })
    $listNames = @('desktopCases', 'deferredEdgeCases')
    $lists = @{}
    foreach ($listName in $listNames) {
        # The same declaration as tools/test-coverage-map.ps1 reads: a type before the variable is allowed, a scope prefix is script, global or local, the name has no case.
        $assignments = @($topLevel | Where-Object {
                $left = if ($_ -is [System.Management.Automation.Language.AssignmentStatementAst]) { $_.Left } else { $null }
                if ($left -is [System.Management.Automation.Language.ConvertExpressionAst]) { $left = $left.Child }
                $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Operator -eq [System.Management.Automation.Language.TokenKind]::Equals -and
                $left -is [System.Management.Automation.Language.VariableExpressionAst] -and (($left.VariablePath.UserPath -replace '^(script|global|local):', '') -ieq $listName)
            })
        if ($assignments.Count -ne 1) { $problems.Add(('the script assigns ${0} {1} times at the top level; it must do it once' -f $listName, $assignments.Count)); continue }
        $names = Get-ConstantStringList -Right $assignments[0].Right
        if ($null -eq $names) { $problems.Add(('${0} must be a literal @(...) of strings (an array of constant strings, no variable and no expression)' -f $listName)); continue }
        $lists[$listName] = $names
    }
    if ($lists.ContainsKey('desktopCases') -and $lists['desktopCases'].Count -eq 0) { $problems.Add('$desktopCases is empty') }
    # Ticket 6.14: the function Invoke-DesktopCases is defined once, at the top level (D1).
    $desktopFunctions = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ieq 'Invoke-DesktopCases' }, $true))
    $topDesktopFunctions = @($topLevel | Where-Object { $_ -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -ieq 'Invoke-DesktopCases' })
    $desktopFunction = $null
    if ($desktopFunctions.Count -eq 1 -and $topDesktopFunctions.Count -eq 1) { $desktopFunction = $topDesktopFunctions[0] }
    else { $problems.Add(('the script has {0} definition(s) of the function Invoke-DesktopCases, {1} of them at the top level; it needs exactly one, at the top level' -f $desktopFunctions.Count, $topDesktopFunctions.Count)) }
    $listOf = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($listName in $listNames) {
        if (-not $lists.ContainsKey($listName)) { continue }
        foreach ($name in $lists[$listName]) {
            if (-not $listOf.ContainsKey($name)) { $listOf[$name] = $listName }
            elseif ($listOf[$name] -ceq $listName) { $problems.Add(('the case "{0}" is in ${1} twice' -f $name, $listName)) }
            else { $problems.Add(('the case "{0}" is in ${1} and in ${2}' -f $name, $listOf[$name], $listName)) }
        }
    }
    $calls = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    foreach ($command in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true)) {
        if ($command.GetCommandName() -ine 'Report') { continue }
        $callName = Get-ReportCallName -Command $command
        if ($null -eq $callName) { continue }
        if (-not $calls.ContainsKey($callName)) { $calls[$callName] = New-Object System.Collections.Generic.List[object] }
        $calls[$callName].Add($command)
    }
    foreach ($listName in $listNames) {
        if (-not $lists.ContainsKey($listName)) { continue }
        foreach ($name in @($lists[$listName] | Select-Object -Unique)) {
            if (-not $calls.ContainsKey($name)) { $problems.Add(('the case "{0}" of ${1} has no Report -Name call' -f $name, $listName)); continue }
            foreach ($call in $calls[$name]) {
                if ($listName -ceq 'desktopCases') {
                    # Ticket 6.14 (D1): a case of $desktopCases is reported in the function Invoke-DesktopCases, which both runs of these cases call.
                    if ($null -eq $desktopFunction -or -not (Test-InsideNode -Node $call -Container $desktopFunction)) { $problems.Add(('the Report call of the case "{0}" of ${1} at line {2} is not in the function Invoke-DesktopCases' -f $name, $listName, $call.Extent.StartLineNumber)) }
                }
                elseif (-not (Test-InNoDesktopBranch -Node $call)) { $problems.Add(('the Report call of the case "{0}" of ${1} at line {2} is not in a branch that -NoDesktop skips' -f $name, $listName, $call.Extent.StartLineNumber)) }
            }
        }
    }
    if ($null -ne $desktopFunction) {
        # Ticket 6.14 (D2): the function reports only the cases of $desktopCases, each with a constant name, and runs no Edge case.
        $allowedCases = if ($lists.ContainsKey('desktopCases')) { @($lists['desktopCases']) } else { @() }
        foreach ($report in @(Get-CallsOf -Root $desktopFunction -Names @('Report'))) {
            $reportName = Get-ReportCallName -Command $report
            if ($null -eq $reportName) { $problems.Add(('the function Invoke-DesktopCases has a Report call at line {0} with no constant name' -f $report.Extent.StartLineNumber)) }
            elseif ($allowedCases -cnotcontains $reportName) { $problems.Add(('the function Invoke-DesktopCases reports the case "{0}" at line {1}, which is not in $desktopCases' -f $reportName, $report.Extent.StartLineNumber)) }
        }
        foreach ($edgeCall in @(Get-CallsOf -Root $desktopFunction -Names @('Invoke-EdgeHeadlessCases'))) { $problems.Add(('the function Invoke-DesktopCases calls Invoke-EdgeHeadlessCases at line {0}' -f $edgeCall.Extent.StartLineNumber)) }
    }
    foreach ($branchProblem in Get-DesktopOnlyBranchProblems -Ast $Ast) { $problems.Add($branchProblem) }
    return $problems.ToArray()
}

function Get-LiveEdgeTargets {
    # The parsed `/json/list` of the headless Edge of the Edge cases on -Port (loopback, no proxy): a list in both editions (see Select-CdpPageTarget).
    param([int]$Port)
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { return ($client.DownloadString("http://127.0.0.1:$Port/json/list") | ConvertFrom-Json) } finally { $client.Dispose() }
}

function Wait-DevToolsActivePort {
    # The port that Edge picked for --remote-debugging-port=0: line 1 of the file DevToolsActivePort in the profile (line 2 is the browser path). A file that is still being
    # written (no second line, no number, a port of 0) is not there yet. Returns the port, or 0 when the file does not give one within -Seconds.
    param([string]$ProfileDir, [double]$Seconds = 20)
    $portFile = Join-Path $ProfileDir 'DevToolsActivePort'
    $found = @{ port = 0 }
    [void](Wait-For -Seconds $Seconds -Condition {
            try {
                $portLines = @(Get-Content -LiteralPath $portFile -ErrorAction Stop)
                $portNumber = 0
                if ($portLines.Count -ge 2 -and [int]::TryParse(([string]$portLines[0]).Trim(), [ref]$portNumber) -and $portNumber -gt 0) { $found.port = $portNumber; $true } else { $false }
            }
            catch { $false }
        })
    return [int]$found.port
}

function Start-HeadlessEdgeProcess {
    # Starts the headless Edge of the Edge cases and returns its process. The child gets the environment of this process without __COMPAT_LAYER (ticket 4.25): with that variable
    # msedge.exe starts itself again and the first process ends with code 0. The variable is removed from this process only for the start and is put back in finally, so after the
    # call the environment of this process is as before (the script has one thread: no other start sees the gap).
    # Start-Process and not ProcessStartInfo with UseShellExecute = $false (review of 4.25): that start gives the child every handle of this process that can be inherited, so an Edge
    # that survives the cleanup holds open the pipe that the caller of this script reads (the -EdgeOnly child, the log of the gate), and the read waits. Start-Process gives the
    # child none of them, and so no output of Edge reaches the output of this script. Case `edge-start-holds-no-caller-pipe`.
    param([string]$FilePath, [string[]]$ArgumentList)
    $saved = [Environment]::GetEnvironmentVariable('__COMPAT_LAYER')
    try {
        # Names of variables have no case in Windows: this removes the variable in any case of its name. Not [Environment]::SetEnvironmentVariable with $null: PowerShell passes
        # $null to a string parameter as an empty string, and in pwsh 7 (.NET) that sets the variable to an empty value and does not remove it.
        Remove-Item -LiteralPath 'Env:\__COMPAT_LAYER' -ErrorAction SilentlyContinue
        return Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -PassThru -WindowStyle Hidden
    }
    finally {
        if ($null -ne $saved) { [Environment]::SetEnvironmentVariable('__COMPAT_LAYER', $saved) }
    }
}

function Invoke-EdgeHeadlessCases {    # The interceptor against a real browser (the 7 cases of $edgeHeadlessCases): Edge without a window on a port of its own choice (--remote-debugging-port=0, read from
    # DevToolsActivePort of the profile) and a profile under a temp folder, the page held for 1.5 s, any other origin let through. The target of the test comes
    # from Select-CdpPageTarget (DW-409), the one of the interceptor from Select-SinglePageTarget (DW-467). It runs in every run, with -NoDesktop and -EdgeOnly too (ticket 4.7): no branch for -NoDesktop and no SKIP (the case
    # `edge-cases-never-skip` reads this function in the AST). With no msedge.exe each case is a FAIL. At the end each name of $edgeHeadlessCases without a line in $caseLedger gets a FAIL.
    $liveEdge = Get-CheckEdgeExe
    if ($liveEdge -eq '') {
        foreach ($edgeCase in $edgeHeadlessCases) { Report -Name $edgeCase -Ok $false -Detail 'msedge.exe not found' }
    }
    else {
        # An ASCII folder of its own: the temp folder of this test has non-ASCII characters in its name on purpose.
        $liveDir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-fetch-live-' + [Guid]::NewGuid().ToString('N'))
        $liveProfile = Join-Path $liveDir 'profile'
        $liveEdgeProcess = $null
        $liveInterceptor = $null
        $liveSocket = $null
        try {

            [void](New-Item -ItemType Directory -Path $liveProfile -Force)
            $liveArguments = @('--headless=new', '--remote-debugging-port=0', ('--user-data-dir=' + $liveProfile), '--no-first-run', '--no-default-browser-check', 'about:blank')
            $liveEdgeProcess = Start-HeadlessEdgeProcess -FilePath $liveEdge -ArgumentList $liveArguments
            $livePort = Wait-DevToolsActivePort -ProfileDir $liveProfile -Seconds 20
            if ($livePort -le 0) { throw "the headless Edge of the test wrote no DevToolsActivePort within 20 s (profile $liveProfile)" }
            $edgeUp = Wait-For -Seconds 20 -Condition { try { [void](Select-CdpPageTarget -Targets (Get-LiveEdgeTargets -Port $livePort)); $true } catch { $false } }
            if (-not $edgeUp) { throw "the headless Edge of the test shows no page target within 20 s (port $livePort)" }
            $holdsFile = Join-Path $liveDir 'holds.jsonl'
            $liveInterceptor = Start-FetchInterceptor -Port $livePort -Origin $slowOrigin -DelayMs 1500 -ScriptDir (Join-Path $liveDir 'fetch') -HoldsFile $holdsFile -ModulePath $modulePath
            $liveTarget = Select-CdpPageTarget -Targets (Get-LiveEdgeTargets -Port $livePort)
            $liveSocket = New-Object System.Net.WebSockets.ClientWebSocket
            $liveSocket.Options.Proxy = $null
            $liveCts = New-Object System.Threading.CancellationTokenSource 30000
            [void]$liveSocket.ConnectAsync([Uri][string]$liveTarget.webSocketDebuggerUrl, $liveCts.Token).GetAwaiter().GetResult()
            $script:liveId = 0
            function Invoke-LiveCdp {
                # One command on the test's own connection and the reply to it (the test enables no domain, so no event comes in between).
                param([string]$Method, [hashtable]$Params = @{})
                $script:liveId++
                $bytes = [System.Text.Encoding]::UTF8.GetBytes((@{ id = $script:liveId; method = $Method; params = $Params } | ConvertTo-Json -Compress -Depth 6))
                [void]$liveSocket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $liveCts.Token).GetAwaiter().GetResult()
                $buffer = New-Object byte[] 65536
                while ($true) {
                    $builder = New-Object System.Text.StringBuilder
                    do {
                        $received = $liveSocket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $liveCts.Token).GetAwaiter().GetResult()
                        [void]$builder.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
                    } while (-not $received.EndOfMessage)
                    $reply = $builder.ToString() | ConvertFrom-Json
                    if ($null -ne $reply.id -and [int]$reply.id -eq $script:liveId) { return $reply }
                }
            }
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $heldReply = Invoke-LiveCdp -Method 'Page.navigate' -Params @{ url = ($slowOrigin + '/x') }
            $heldMs = $clock.ElapsedMilliseconds
            $title = (Invoke-LiveCdp -Method 'Runtime.evaluate' -Params @{ expression = 'document.title'; returnByValue = $true }).result.result.value
            Report -Name 'fetch-interceptor-live-holds-its-origin' -Ok ($heldMs -ge 1400 -and $null -eq $heldReply.result.errorText -and $title -ceq 'slow page') -Detail "answered after $heldMs ms, errorText '$($heldReply.result.errorText)', title '$title'"
            # DW-470: the other origin is judged by what happened (an answer with an error, no hold record), not by how long a name lookup that fails takes on a loaded machine.
            $clock.Restart()
            $otherReply = Invoke-LiveCdp -Method 'Page.navigate' -Params @{ url = 'https://other.mediastation.invalid/' }
            $otherMs = $clock.ElapsedMilliseconds
            $otherProblems = @(Get-OtherOriginProblems -Reply $otherReply -Holds @(Read-FetchHolds -HoldsFile $holdsFile) -Origin 'https://other.mediastation.invalid/')
            Report -Name 'fetch-interceptor-live-lets-another-origin-through' -Ok ($otherProblems.Count -eq 0) -Detail ("problems [" + ($otherProblems -join '; ') + "], answered after $otherMs ms, errorText '$($otherReply.result.errorText)'")
            $liveHolds = @(Read-FetchHolds -HoldsFile $holdsFile)
            $liveProblems = @(Get-FetchHoldProblems -Holds $liveHolds -Origin $slowOrigin -Expected 1 -MinHeldMs 1500)
            Report -Name 'fetch-interceptor-live-holds-file' -Ok ($liveProblems.Count -eq 0) -Detail ("problems [" + ($liveProblems -join '; ') + "], lines " + ($liveHolds | ConvertTo-Json -Compress -Depth 3))
            Stop-FetchInterceptor -InterceptorPid $liveInterceptor.pid
            $interceptorGone = Wait-For -Seconds 5 -Condition { $null -eq (Get-Process -Id $liveInterceptor.pid -ErrorAction SilentlyContinue) }
            Report -Name 'fetch-interceptor-live-stopped' -Ok $interceptorGone -Detail 'the interceptor process is still alive 5 s after Stop-FetchInterceptor'
            # -BodyFile (ticket 11.9): a second interceptor on the same page answers with the file instead of the default `slow page`; the process of the first one is gone, so its Fetch patterns are gone too.
            # The page is no longer on about:blank here (and the browser may show edge://sync-confirmation-dialog/ too): the interceptor takes it as the one page outside edge:// (Select-SinglePageTarget).
            $standInFile = Join-Path $PSScriptRoot 'fixtures\hotfix-standin.html'
            $bodyHoldsFile = Join-Path $liveDir 'holds-body.jsonl'
            $liveInterceptor = Start-FetchInterceptor -Port $livePort -Origin $slowOrigin -DelayMs 300 -ScriptDir (Join-Path $liveDir 'fetch-body') -HoldsFile $bodyHoldsFile -ModulePath $modulePath -BodyFile $standInFile
            $bodyReply = Invoke-LiveCdp -Method 'Page.navigate' -Params @{ url = ($slowOrigin + '/y') }
            $bodyTitle = (Invoke-LiveCdp -Method 'Runtime.evaluate' -Params @{ expression = 'document.title'; returnByValue = $true }).result.result.value
            Report -Name 'fetch-interceptor-live-body-file-answers' -Ok ($null -eq $bodyReply.result.errorText -and $bodyTitle -ceq 'hotfix stand-in') -Detail "errorText '$($bodyReply.result.errorText)', title '$bodyTitle'"
            $bodyScript = [System.IO.File]::ReadAllText((Join-Path $liveDir 'fetch-body\fetch-interceptor.ps1'))
            Report -Name 'fetch-interceptor-body-file-is-an-optional-parameter' -Ok ($bodyScript -match '\[string\]\$BodyFile = ''''') -Detail 'the interceptor script has no optional $BodyFile parameter'
        }
        catch { Report -Name 'fetch-interceptor-live' -Ok $false -Detail $_.Exception.Message }
        finally {
            if ($null -ne $liveSocket) { $liveSocket.Abort(); $liveSocket.Dispose() }
            if ($null -ne $liveInterceptor) { Stop-FetchInterceptor -InterceptorPid $liveInterceptor.pid }
            # Only what runs on the profile under this test's folder.
            [void](Stop-ProcessesUnder -Folder $liveDir)
            Remove-Item -LiteralPath $liveDir -Recurse -Force -ErrorAction SilentlyContinue
        }
        Report -Name 'fetch-interceptor-live-cleanup' -Ok (@(Get-ProcessesUnder -Folder $liveDir).Count -eq 0) -Detail 'a process of the live case is still alive'
    }
    # Each of the 7 names has exactly one CASE line: a name that the run did not reach (the Edge died in the middle) is a FAIL, not a silence.
    foreach ($edgeCase in $edgeHeadlessCases) { if (-not $caseLedger.Contains($edgeCase)) { Report -Name $edgeCase -Ok $false -Detail 'no result' } }
}
function Invoke-DesktopCases {    # The cases of $desktopCases (ticket 6.14, AD-22): the Save-Evidence cases with a screenshot and a window of their own, and the cases of Get-WindowClass. They open a WinForms window and take a
    # screenshot, so no build and no gate runs them. Two callers only: the main block (in a branch that -NoDesktop skips) and the branch of -DesktopOnly (a run of these cases alone, the source of the result of the
    # items `desktop:check-checks-module#<case>` in the live run of an epic). The rule Get-NoDesktopBranchProblems reads this function in the AST: every Report call of a name of $desktopCases is here, and none of another name.
    # The rule Get-DesktopFunctionVariableProblems wants each variable of the body to be a parameter or to be assigned here. -Root is the temp folder of the run, -EvidenceDir and -EvidenceJsonl are the evidence folder and its
    # measurements file, -Found is the list that the OnProblem callback of Set-CheckContext (set by the caller) fills.
    param([string]$Root, [string]$EvidenceDir, [string]$EvidenceJsonl, [System.Collections.Generic.List[string]]$Found)
    $returned = @(Save-Evidence -Stage 'no-window' -Extra @{ extra = 'x' })
    $record = Save-Evidence -Stage 'passthru' -Shot 'passthru-shot' -PassThru
    $rows = @([System.IO.File]::ReadAllLines($evidenceJsonl) | ForEach-Object { $_ | ConvertFrom-Json })
    $first = $rows[0]
    $shotOk = if ($null -ne $first.screenshot) { (Test-Path -LiteralPath $first.screenshot) -and $found.Count -eq 0 } else { $found.Count -eq 2 -and $found[0] -like 'no-window: screenshot failed: *' }
    Report -Name 'save-evidence-record' -Ok ($rows.Count -eq 2 -and $first.stage -ceq 'no-window' -and $first.extra -ceq 'x' -and $first.foreground.pid -eq $PID -and $shotOk -and $first.iconic -eq $false -and $first.visible -eq $false -and $null -eq $first.PSObject.Properties['browserWindowAlive'] -and $null -eq $first.PSObject.Properties['browserWindow'] -and $null -eq $first.PSObject.Properties['geometry']) -Detail ("rows=$($rows.Count) screenshot=$($first.screenshot) problems=" + ($found -join '|'))
    Report -Name 'save-evidence-passthru' -Ok ($returned.Count -eq 0 -and $null -ne $record -and $record.stage -ceq 'passthru' -and ($null -eq $record.screenshot -or ([string]$record.screenshot).EndsWith('passthru-shot.png'))) -Detail "without: $($returned.Count) value(s); with: $($record.stage) $($record.screenshot)"
    if ($null -ne $first.screenshot) {
        Add-Type -AssemblyName System.Drawing
        $image = [System.Drawing.Image]::FromFile($first.screenshot)
        try { $shotWidth = $image.Width; $shotHeight = $image.Height } finally { $image.Dispose() }
        Write-Host ("info: screenshot {0}x{1} ({2})" -f $shotWidth, $shotHeight, $first.screenshot)
        # Physical pixels (DW-76, DW-120): the display mode from WMI does not depend on this process's DPI awareness, and
        # the virtual screen covers every monitor, so a DPI-unaware capture at 200% (a quarter) is smaller than it.
        $modes = @(Get-CimInstance Win32_VideoController | Where-Object { $_.CurrentHorizontalResolution -gt 0 })
        if ($modes.Count -eq 0) { Write-Host 'info: no display mode from Win32_VideoController; physical size not checked' }
        else {
            $modeWidth = ($modes | Measure-Object -Property CurrentHorizontalResolution -Maximum).Maximum
            $modeHeight = ($modes | Measure-Object -Property CurrentVerticalResolution -Maximum).Maximum
            Report -Name 'save-evidence-physical-pixels' -Ok ($shotWidth -ge $modeWidth -and $shotHeight -ge $modeHeight) -Detail "screenshot ${shotWidth}x${shotHeight}, display mode ${modeWidth}x${modeHeight}"
        }
    }
    Set-CheckContext -EvidenceDir (Join-Path $Root 'missing-dir') -EvidenceJsonl $evidenceJsonl
    $found.Clear()
    Save-Evidence -Stage 'bad-dir'
    Report -Name 'save-evidence-on-problem' -Ok ($found.Count -eq 1 -and $found[0] -like 'bad-dir: screenshot failed: *') -Detail ($found -join '|')

    # A real window: a minimized form of this process, then the same handle after the form is gone.
    Add-Type -AssemblyName System.Windows.Forms
    $geometrySeen = New-Object System.Collections.Generic.List[object]
    Set-CheckContext -EvidenceDir $evidenceDir -Geometry { param($Window) $geometrySeen.Add($Window); [ordered]@{ left = 7; coversMonitor = $true } }
    $form = New-Object System.Windows.Forms.Form
    $form.ShowInTaskbar = $false
    $form.WindowState = [System.Windows.Forms.FormWindowState]::Minimized
    $form.Show()
    [System.Windows.Forms.Application]::DoEvents()
    $handle = $form.Handle
    $ownWindowClass = Get-WindowClass -Handle $handle
    try { $shown = Save-Evidence -Stage 'window' -Window $handle -PassThru }
    finally { $form.Dispose() }
    [System.Windows.Forms.Application]::DoEvents()
    Report -Name 'save-evidence-window' -Ok ($shown.browserWindowAlive -eq $true -and $shown.iconic -eq $true -and $shown.visible -eq $true -and $shown.browserWindow -eq $handle.ToInt64() -and $shown.geometry.left -eq 7 -and $geometrySeen.Count -eq 1 -and [IntPtr]$geometrySeen[0] -eq $handle) -Detail ("alive=$($shown.browserWindowAlive) iconic=$($shown.iconic) visible=$($shown.visible) geometry=$($shown.geometry.left) callback=" + ($geometrySeen -join ','))
    # Ticket 11.21: Get-WindowClass of the window above (read while it was alive), of no window and of the handle after the window is gone.
    Report -Name 'window-class-own-window' -Ok ($ownWindowClass -like 'WindowsForms10.*') -Detail "class '$ownWindowClass'"
    Report -Name 'window-class-zero' -Ok ((Get-WindowClass -Handle ([IntPtr]::Zero)) -ceq '' -and (Get-WindowClass -Handle $handle) -ceq '') -Detail "zero '$(Get-WindowClass -Handle ([IntPtr]::Zero))', gone '$(Get-WindowClass -Handle $handle)'"
    $gone = Save-Evidence -Stage 'window-gone' -Window $handle -PassThru
    Report -Name 'save-evidence-window-gone' -Ok ($gone.browserWindowAlive -eq $false -and $gone.iconic -eq $false -and $gone.visible -eq $false) -Detail "alive=$($gone.browserWindowAlive) iconic=$($gone.iconic) visible=$($gone.visible)"

    # Ticket backlog-43 (DW-515): the real low-level hook of the live run (New-LiveRunInputHookWatch of tools/live-run/idle.ps1, started and stopped as the live run does) sees what SendInput and SetCursorPos
    # inject. Each case has its own hook session and its own CASE line; an exception of a session (the hook does not start, the type does not compile) is the FAIL of that case with the text of the exception.
    # The first case moves the cursor 4 px and back and does not set it with SetCursorPos, so a SetCursorPos without the injected flag cannot end the call before its CASE line. SetCursorPos is the last case: when its move has no injected flag,
    # the hook of the live run sees a real `mouse` event and stops the call of L5 (Peek every 250 ms), maybe before the `info:` and CASE lines of this case; the live run then judges every item of the call
    # `could-not-run user-returned` and stops (D6 of the plan of backlog-43). The pass rules are the pure functions Get-InputHookSendInputVerdict and Get-InputHookSetCursorVerdict (case input-hook-case-verdicts).
    # The cursor goes back to its place before the first case only after the last CASE line. The wait for the events is at most 2000 ms, polled by Peek every 50 ms.
    $hookWatch = New-LiveRunInputHookWatch
    $sendInputOk = $false
    $sendInputDetail = ''
    $sendOrigin = $null
    try {
        $sendInjector = Get-InputInjectorType
        $sendOrigin = $sendInjector::GetCursor()
        & $hookWatch.Start 'input-hook-sendinput-injected'
        try {
            # F24 (0x87) is a key that a keyboard rarely has, so an application rarely reacts to it (a tool that remaps keys may); the mouse moves 4 px and back (a relative move of 1 px can round to no move at all with pointer acceleration).
            $sendResults = @($sendInjector::KeyDown(0x87), $sendInjector::KeyUp(0x87), $sendInjector::MouseMove(4, 0), $sendInjector::MouseMove(-4, 0))
            for ($sendWaited = 0; $sendWaited -lt 2000; $sendWaited += 50) {
                $sendSeen = @(& $hookWatch.Peek 'input-hook-sendinput-injected')
                if (@($sendSeen | Where-Object { $_.Kind -ceq 'keyboard' }).Count -ge 2 -and @($sendSeen | Where-Object { $_.Kind -ceq 'mouse' }).Count -ge 2) { break }
                Start-Sleep -Milliseconds 50
            }
        }
        finally { $sendEvents = @(& $hookWatch.Stop 'input-hook-sendinput-injected') }
        $sendVerdict = Get-InputHookSendInputVerdict -Events $sendEvents
        $sendInputOk = $sendVerdict.Ok
        $sendInputDetail = "$($sendVerdict.Detail) SendInput accepted [$($sendResults -join ',')] size of INPUT $($sendInjector::InputSize)"
    }
    catch { $sendInputDetail = 'exception: ' + $_.Exception.Message }
    Report -Name 'input-hook-sendinput-injected' -Ok $sendInputOk -Detail $sendInputDetail

    $cursorOk = $false
    $cursorDetail = ''
    $cursorOrigin = $null
    try {
        $cursorInjector = Get-InputInjectorType
        $cursorOrigin = $cursorInjector::GetCursor()
        $cursorTargetX = $(if ($cursorOrigin[0] -gt 0) { $cursorOrigin[0] - 1 } else { $cursorOrigin[0] + 1 })
        & $hookWatch.Start 'input-hook-setcursorpos-injected'
        try {
            $cursorMoved = $cursorInjector::SetCursor($cursorTargetX, $cursorOrigin[1])
            for ($cursorWaited = 0; $cursorWaited -lt 2000; $cursorWaited += 50) {
                $cursorSeen = @(& $hookWatch.Peek 'input-hook-setcursorpos-injected')
                if (@($cursorSeen | Where-Object { $_.Kind -ceq 'mouse' }).Count -ge 1) { break }
                Start-Sleep -Milliseconds 50
            }
        }
        finally { $cursorEvents = @(& $hookWatch.Stop 'input-hook-setcursorpos-injected') }
        $cursorVerdict = Get-InputHookSetCursorVerdict -Events $cursorEvents
        Write-Host $cursorVerdict.Info
        $cursorOk = $cursorVerdict.Ok
        $cursorDetail = $cursorVerdict.Detail
        if ($cursorDetail.StartsWith('no hook event')) { $cursorDetail += " (SetCursorPos returned $cursorMoved)" }
    }
    catch {
        Write-Host 'info: SetCursorPos mouse events=unknown injected=unknown'
        $cursorDetail = 'exception: ' + $_.Exception.Message
    }
    Report -Name 'input-hook-setcursorpos-injected' -Ok $cursorOk -Detail $cursorDetail
    # After the last CASE line: the cursor goes back to its place before the first case (the relative moves of the first case can end a few px away with pointer acceleration).
    $cursorHome = $(if ($null -ne $sendOrigin) { $sendOrigin } else { $cursorOrigin })
    if ($null -ne $cursorHome) {
        $cursorBack = $false
        try { $cursorBack = (Get-InputInjectorType)::SetCursor($cursorHome[0], $cursorHome[1]) } catch { $cursorBack = $false }
        if (-not $cursorBack) { Write-Host ('info: the cursor could not go back to {0},{1}' -f $cursorHome[0], $cursorHome[1]) }
    }
}
function Get-OwnChildRun {
    # Ticket 6.14: this script, started as a child of this edition with $Switches (a refused call ends before any window); the exit code and the lines of its output (stdout and stderr, as text).
    param([string[]]$Switches)
    $childLines = @(& {
            $ErrorActionPreference = 'Continue'
            & (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath @Switches 2>&1 | ForEach-Object { [string]$_ }
        })
    return [pscustomobject]@{ Code = $LASTEXITCODE; Lines = $childLines }
}

function Get-DesktopOnlyRefusalProblems {
    # The contract of a refused -DesktopOnly (ticket 6.14): exit code 1, no CASE line, exactly two lines (the first `edition: ...`, the second a refusal that matches $Pattern). An empty list is good.
    param([object]$Run, [string]$Pattern)
    $refusalProblems = New-Object System.Collections.Generic.List[string]
    $refusalLines = @($Run.Lines)
    if ($Run.Code -ne 1) { $refusalProblems.Add("exit $($Run.Code), expected 1") }
    if (@($refusalLines | Where-Object { $_ -like 'CASE *' }).Count -ne 0) { $refusalProblems.Add('a CASE line') }
    if ($refusalLines.Count -ne 2) { $refusalProblems.Add("$($refusalLines.Count) line(s), expected 2") }
    elseif ($refusalLines[0] -notlike 'edition: *' -or $refusalLines[1] -notlike $Pattern) { $refusalProblems.Add('the lines are not the line edition and the refusal') }
    if ($refusalProblems.Count -gt 0) { $refusalProblems.Add("output [$($refusalLines -join ' | ')]") }
    return $refusalProblems.ToArray()
}

Write-Host ("edition: PowerShell {0} ({1})" -f $PSVersionTable.PSVersion, $PSVersionTable.PSEdition)
# Ticket 6.14 (AD-22): -DesktopOnly is the opposite of -NoDesktop. It runs only the cases of $desktopCases (Invoke-DesktopCases), so no build and no gate runs it: it opens a window and takes a screenshot.
# It is the source of the result of the items `desktop:check-checks-module#<case>` in the live run of an epic. With -NoDesktop (which leaves exactly these cases out) or with -EdgeOnly (which runs other cases only) nothing would
# run, so it is refused with one line and no CASE line, before the whole module is loaded and before any window; with all three switches the line is the one of -NoDesktop.
if ($DesktopOnly -and ($NoDesktop -or $EdgeOnly)) {
    if ($NoDesktop) { Write-Host 'FAILED: -DesktopOnly and -NoDesktop cannot be used together: -DesktopOnly runs only the desktop cases and -NoDesktop leaves them out, so nothing would run.' }
    else { Write-Host 'FAILED: -DesktopOnly and -EdgeOnly cannot be used together: -DesktopOnly runs only the desktop cases and -EdgeOnly runs only the Edge cases, so nothing would run.' }
    exit 1
}
if ($DesktopOnly) {
    Import-Module $modulePath -Force -DisableNameChecking
    $desktopOnlyTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-' + [char]0x0105 + [char]0x017C + '-' + [Guid]::NewGuid().ToString('N'))
    $desktopOnlyStopped = $false
    try {
        [void](New-Item -ItemType Directory -Path $desktopOnlyTemp)
        $desktopOnlyEvidenceDir = Join-Path $desktopOnlyTemp 'evidence'
        [void](New-Item -ItemType Directory -Path $desktopOnlyEvidenceDir)
        $desktopOnlyEvidenceJsonl = Join-Path $desktopOnlyEvidenceDir 'measurements.jsonl'
        $desktopOnlyFound = New-Object System.Collections.Generic.List[string]
        Set-CheckContext -EvidenceDir $desktopOnlyEvidenceDir -EvidenceJsonl $desktopOnlyEvidenceJsonl -OnProblem { param($Message) $desktopOnlyFound.Add($Message) } -Foreground { [ordered]@{ hwnd = 0; pid = $PID } }
        Invoke-DesktopCases -Root $desktopOnlyTemp -EvidenceDir $desktopOnlyEvidenceDir -EvidenceJsonl $desktopOnlyEvidenceJsonl -Found $desktopOnlyFound
    }
    catch { Write-Host ('FAILED: the desktop cases stopped: ' + $_.Exception.Message); $desktopOnlyStopped = $true }
    finally { Remove-Item -LiteralPath $desktopOnlyTemp -Recurse -Force -ErrorAction SilentlyContinue }
    if ($desktopOnlyStopped) { exit 1 }
    Write-Host ('DESKTOPONLY cases={0}' -f $desktopCases.Count)
    if ($failures -gt 0) { Write-Host "FAILED: $failures problem(s)"; exit 1 }
    Write-Host 'All module cases passed.'
    exit 0
}
# Ticket 4.6 (DW-409): -EdgeOnly runs the 7 Edge headless cases alone. Ticket 4.7: it cannot go with -NoDesktop, because -EdgeOnly has no desktop case, so -NoDesktop would change nothing.
if ($EdgeOnly -and $NoDesktop) {
    Write-Host 'FAILED: -EdgeOnly and -NoDesktop cannot be used together: -EdgeOnly runs no desktop case, so -NoDesktop would change nothing.'
    exit 1
}
if ($EdgeOnly) {
    Import-Module $modulePath -Force -DisableNameChecking
    Invoke-EdgeHeadlessCases
    if ($failures -gt 0) { Write-Host "FAILED: $failures problem(s)"; exit 1 }
    Write-Host 'All module cases passed.'
    exit 0
}
if ($NoDesktop) {
    foreach ($desktopCase in $desktopCases) { Write-CaseResult -Name $desktopCase -Result SKIP -Reason '-NoDesktop' -Ledger $caseLedger }
}

# Ticket 3.21 (DW-419): every name of the two lists has a Report call, and each call is in a branch that -NoDesktop skips (AST of this script). Runs always.
$ownErrors = $null
$ownAst = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$ownErrors)
$ownBranchProblems = @(Get-NoDesktopBranchProblems -Ast $ownAst)
Report -Name 'nodesktop-cases-in-branch' -Ok ($ownErrors.Count -eq 0 -and $ownBranchProblems.Count -eq 0) -Detail ("parse errors: $($ownErrors.Count); problems:`n" + ($ownBranchProblems -join "`n"))

# Ticket 4.6 (DW-409): the list of the 7 Edge cases and the list of the deferred ones agree, and each case of $edgeHeadlessCases has a Report -Name call (AST of this script). Runs always.
$edgeListProblems = New-Object System.Collections.Generic.List[string]
$edgeReported = @($ownAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Report' }, $true) | ForEach-Object {
        $edgeCommand = $_
        for ($edgeIndex = 1; $edgeIndex -lt $edgeCommand.CommandElements.Count - 1; $edgeIndex++) {
            $edgeElement = $edgeCommand.CommandElements[$edgeIndex]
            $edgeValue = $edgeCommand.CommandElements[$edgeIndex + 1]
            if ($edgeElement -is [System.Management.Automation.Language.CommandParameterAst] -and $edgeElement.ParameterName -ieq 'Name' -and $edgeValue -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $edgeValue.Value }
        }
    })
if ($edgeHeadlessCases.Count -eq 0 -or @($edgeHeadlessCases | Select-Object -Unique).Count -ne $edgeHeadlessCases.Count) { $edgeListProblems.Add('$edgeHeadlessCases is empty or has a name twice') }
foreach ($edgeCase in $deferredEdgeCases) { if ($edgeHeadlessCases -cnotcontains $edgeCase) { $edgeListProblems.Add("the deferred case `"$edgeCase`" is not in `$edgeHeadlessCases") } }
foreach ($edgeCase in $edgeHeadlessCases) { if ($edgeReported -cnotcontains $edgeCase) { $edgeListProblems.Add("the case `"$edgeCase`" of `$edgeHeadlessCases has no Report -Name call") } }
Report -Name 'edge-cases-list' -Ok ($edgeListProblems.Count -eq 0) -Detail ($edgeListProblems -join "`n")

# Ticket 4.7 (DW-409, AD-19): the function Invoke-EdgeHeadlessCases has no SKIP and no branch for -NoDesktop: no call of Write-CaseResult and no variable $NoDesktop in its AST. Runs always.
function Get-EdgeFunctionSkipProblems {
    # The problems of the function Invoke-EdgeHeadlessCases in $Ast: a call of Write-CaseResult (the only way to print a SKIP) and a variable $NoDesktop (a branch for the switch), with the line of each.
    param([System.Management.Automation.Language.ScriptBlockAst]$Ast)
    $skipProblems = New-Object System.Collections.Generic.List[string]
    $edgeFunction = $Ast.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Invoke-EdgeHeadlessCases' }, $true)
    if ($null -eq $edgeFunction) { $skipProblems.Add('the function Invoke-EdgeHeadlessCases is not in the script'); return $skipProblems.ToArray() }
    foreach ($node in $edgeFunction.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -or $n -is [System.Management.Automation.Language.VariableExpressionAst] }, $true)) {
        if ($node -is [System.Management.Automation.Language.CommandAst] -and $node.GetCommandName() -ieq 'Write-CaseResult') { $skipProblems.Add(('Invoke-EdgeHeadlessCases calls Write-CaseResult at line {0}' -f $node.Extent.StartLineNumber)) }
        if ($node -is [System.Management.Automation.Language.VariableExpressionAst] -and (($node.VariablePath.UserPath -replace '^(script|global|local):', '') -ieq 'NoDesktop')) { $skipProblems.Add(('Invoke-EdgeHeadlessCases reads $NoDesktop at line {0}' -f $node.Extent.StartLineNumber)) }
    }
    return $skipProblems.ToArray()
}
$neverSkipErrors = $null
$neverSkipAst = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$neverSkipErrors)
$neverSkipProblems = @(Get-EdgeFunctionSkipProblems -Ast $neverSkipAst)
# The rule on short sources: a clean function, a SKIP, a branch for the switch and no function at all.
$neverSkipProbes = @(
    @{ name = 'clean'; expect = 0; source = 'function Invoke-EdgeHeadlessCases { Report -Name ''a'' -Ok $false }' },
    @{ name = 'skip-call'; expect = 1; source = 'function Invoke-EdgeHeadlessCases { Write-CaseResult -Name ''a'' -Result SKIP -Reason ''x'' }' },
    @{ name = 'nodesktop-branch'; expect = 1; source = 'function Invoke-EdgeHeadlessCases { if ($NoDesktop) { } else { Report -Name ''a'' -Ok $true } }' },
    @{ name = 'no-function'; expect = 1; source = 'function Other { }' }
)
$neverSkipWrong = New-Object System.Collections.Generic.List[string]
foreach ($neverSkipProbe in $neverSkipProbes) {
    $probeAstErrors = $null
    $probeAst = [System.Management.Automation.Language.Parser]::ParseInput($neverSkipProbe.source, [ref]$null, [ref]$probeAstErrors)
    $probeCount = @(Get-EdgeFunctionSkipProblems -Ast $probeAst).Count
    if ($probeAstErrors.Count -ne 0 -or $probeCount -ne $neverSkipProbe.expect) { $neverSkipWrong.Add(('{0}: {1} problem(s), expected {2}, syntax errors {3}' -f $neverSkipProbe.name, $probeCount, $neverSkipProbe.expect, $probeAstErrors.Count)) }
}
Report -Name 'edge-cases-never-skip' -Ok ($neverSkipErrors.Count -eq 0 -and $neverSkipProblems.Count -eq 0 -and $neverSkipWrong.Count -eq 0) -Detail ("parse errors: $($neverSkipErrors.Count); problems:`n" + ($neverSkipProblems -join "`n") + "`nmisjudged sources:`n" + ($neverSkipWrong -join "`n"))

# Ticket 4.20 (DW-409, retro of epic-kontrakt-strony-headless R1, D1): Invoke-EdgeHeadlessCases is called exactly once in the main block and exactly once in the branch of -EdgeOnly, and nowhere else.
# Runs always (not with -EdgeOnly: that branch ends before the AST rules). Without it a call that is removed, or wrapped in if (-not $NoDesktop), leaves the run with -NoDesktop green and with no line of the 7 cases.
function Get-EdgeCallProblems {
    # The problems of the calls of Invoke-EdgeHeadlessCases in $Ast, as texts with the line of the call (an empty list is good). A call is allowed in two places only:
    #  - the main call: at the top level of the EndBlock, also in the body of a try (a body always runs; a catch runs only after an error and a finally after the clean-up), and exactly one;
    #  - the call of -EdgeOnly: in the body of an if at the top level of the EndBlock, with one clause, no else and the plain condition $EdgeOnly, and exactly one.
    # Any other call (in an if, a loop, a switch, a catch, a finally, a function or a script block) is a problem; when an if above it reads $NoDesktop, the text names $NoDesktop.
    param([System.Management.Automation.Language.ScriptBlockAst]$Ast)
    $callProblems = New-Object System.Collections.Generic.List[string]
    $edgeCalls = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Invoke-EdgeHeadlessCases' }, $true))
    $mainLines = New-Object System.Collections.Generic.List[int]
    $edgeOnlyLines = New-Object System.Collections.Generic.List[int]
    foreach ($edgeCall in $edgeCalls) {
        $callLine = $edgeCall.Extent.StartLineNumber
        $kind = 'main'
        $why = ''
        $walk = $edgeCall.Parent
        while (-not [object]::ReferenceEquals($walk, $Ast.EndBlock)) {
            if ($null -eq $walk) { $kind = 'other'; $why = 'it is not in the main block'; break }
            if ($walk -is [System.Management.Automation.Language.PipelineAst] -or $walk -is [System.Management.Automation.Language.TryStatementAst]) { $walk = $walk.Parent; continue }
            if ($walk -isnot [System.Management.Automation.Language.StatementBlockAst]) { $kind = 'other'; $why = ('it is in a {0}' -f $walk.GetType().Name); break }
            $owner = $walk.Parent
            if ($owner -is [System.Management.Automation.Language.TryStatementAst] -and [object]::ReferenceEquals($owner.Body, $walk)) { $walk = $owner; continue }
            if ($owner -is [System.Management.Automation.Language.TryStatementAst]) { $kind = 'other'; $why = 'it is in a finally block'; break }
            if ($owner -is [System.Management.Automation.Language.CatchClauseAst]) { $kind = 'other'; $why = 'it is in a catch block'; break }
            $edgeOnlyCondition = $null
            if ($owner -is [System.Management.Automation.Language.IfStatementAst] -and [object]::ReferenceEquals($owner.Parent, $Ast.EndBlock) -and $owner.Clauses.Count -eq 1 -and $null -eq $owner.ElseClause) { $edgeOnlyCondition = $owner.Clauses[0].Item1 }
            if ($edgeOnlyCondition -is [System.Management.Automation.Language.PipelineAst] -and $edgeOnlyCondition.PipelineElements.Count -eq 1 -and $edgeOnlyCondition.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst] -and
                $edgeOnlyCondition.PipelineElements[0].Expression -is [System.Management.Automation.Language.VariableExpressionAst] -and ($edgeOnlyCondition.PipelineElements[0].Expression.VariablePath.UserPath -replace '^(script|global|local):', '') -ieq 'EdgeOnly') { $kind = 'edgeonly'; break }
            $kind = 'other'
            $why = ('it is in the body of a {0}' -f $owner.GetType().Name)
            break
        }
        if ($kind -eq 'main') { $mainLines.Add($callLine); continue }
        if ($kind -eq 'edgeonly') { $edgeOnlyLines.Add($callLine); continue }
        $readsNoDesktop = $false
        for ($above = $edgeCall.Parent; $null -ne $above; $above = $above.Parent) {
            if ($above -isnot [System.Management.Automation.Language.IfStatementAst]) { continue }
            foreach ($clause in $above.Clauses) {
                if (@($clause.Item1.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and (($n.VariablePath.UserPath -replace '^(script|global|local):', '') -ieq 'NoDesktop') }, $true)).Count -gt 0) { $readsNoDesktop = $true }
            }
        }
        $callProblems.Add(('Invoke-EdgeHeadlessCases is called at line {0}, but {1}{2}' -f $callLine, $why, $(if ($readsNoDesktop) { ' and an if above it reads $NoDesktop' } else { '' })))
    }
    if ($mainLines.Count -ne 1) { $callProblems.Add(('the main block has {0} call(s) of Invoke-EdgeHeadlessCases{1}, expected 1 (at its top level or in the body of a try)' -f $mainLines.Count, $(if ($mainLines.Count -gt 0) { ' (lines ' + ($mainLines -join ', ') + ')' } else { '' }))) }
    if ($edgeOnlyLines.Count -ne 1) { $callProblems.Add(('the branch if ($EdgeOnly) has {0} call(s) of Invoke-EdgeHeadlessCases{1}, expected 1' -f $edgeOnlyLines.Count, $(if ($edgeOnlyLines.Count -gt 0) { ' (lines ' + ($edgeOnlyLines -join ', ') + ')' } else { '' }))) }
    return $callProblems.ToArray()
}
$edgeCallProblems = @(Get-EdgeCallProblems -Ast $ownAst)
# The rule on short sources (an expected count of problems: 0, or 1 or more with the text that the problem has to show).
$edgeCallBranch = 'if ($EdgeOnly) { Invoke-EdgeHeadlessCases; exit 0 }'
$edgeCallTry = 'try { Invoke-EdgeHeadlessCases } finally { }'
$edgeCallProbes = @(
    @{ name = 'clean'; expect = 0; mention = ''; lines = @($edgeCallBranch, $edgeCallTry) },
    @{ name = 'clean-bare-top-level'; expect = 0; mention = ''; lines = @($edgeCallBranch, 'Invoke-EdgeHeadlessCases') },
    @{ name = 'clean-scoped-edge-only'; expect = 0; mention = ''; lines = @('if ($script:EdgeOnly) { Invoke-EdgeHeadlessCases; exit 0 }', $edgeCallTry) },
    @{ name = 'clean-lower-case'; expect = 0; mention = ''; lines = @('if ($EdgeOnly) { invoke-edgeheadlesscases }', 'try { INVOKE-EDGEHEADLESSCASES } finally { }') },
    @{ name = 'removed'; expect = 1; mention = 'the main block has 0 call(s)'; lines = @($edgeCallBranch, 'try { Write-Host a } finally { }') },
    @{ name = 'in-not-nodesktop'; expect = 1; mention = '$NoDesktop'; lines = @($edgeCallBranch, 'try { if (-not $NoDesktop) { Invoke-EdgeHeadlessCases } } finally { }') },
    @{ name = 'in-nodesktop-else'; expect = 1; mention = '$NoDesktop'; lines = @($edgeCallBranch, 'try { if ($NoDesktop) { } else { Invoke-EdgeHeadlessCases } } finally { }') },
    @{ name = 'two-calls'; expect = 1; mention = 'the main block has 2 call(s)'; lines = @($edgeCallBranch, 'try { Invoke-EdgeHeadlessCases; Invoke-EdgeHeadlessCases } finally { }') },
    @{ name = 'in-catch'; expect = 1; mention = 'catch'; lines = @($edgeCallBranch, 'try { Write-Host a } catch { Invoke-EdgeHeadlessCases }') },
    @{ name = 'in-finally'; expect = 1; mention = 'finally'; lines = @($edgeCallBranch, 'try { Write-Host a } finally { Invoke-EdgeHeadlessCases }') },
    @{ name = 'in-function'; expect = 1; mention = 'line 3'; lines = @($edgeCallBranch, $edgeCallTry, 'function Run { Invoke-EdgeHeadlessCases }') },
    @{ name = 'in-script-block'; expect = 1; mention = 'line 3'; lines = @($edgeCallBranch, $edgeCallTry, '& { Invoke-EdgeHeadlessCases }') },
    @{ name = 'in-loop'; expect = 1; mention = 'line 2'; lines = @($edgeCallBranch, 'foreach ($i in 1..2) { Invoke-EdgeHeadlessCases }') },
    @{ name = 'in-switch'; expect = 1; mention = 'SwitchStatementAst'; lines = @($edgeCallBranch, 'switch ($x) { 1 { Invoke-EdgeHeadlessCases } }') },
    @{ name = 'two-edge-only-calls'; expect = 1; mention = 'the branch if ($EdgeOnly) has 2 call(s)'; lines = @('if ($EdgeOnly) { Invoke-EdgeHeadlessCases; Invoke-EdgeHeadlessCases; exit 0 }', $edgeCallTry) },
    @{ name = 'edge-only-negated'; expect = 1; mention = 'line 1'; lines = @('if (-not $EdgeOnly) { Invoke-EdgeHeadlessCases }', $edgeCallTry) },
    @{ name = 'no-edge-only-call'; expect = 1; mention = 'the branch if ($EdgeOnly) has 0 call(s)'; lines = @($edgeCallTry) },
    @{ name = 'edge-only-with-else'; expect = 1; mention = 'line 1'; lines = @('if ($EdgeOnly) { Invoke-EdgeHeadlessCases } else { Write-Host a }', $edgeCallTry) },
    @{ name = 'edge-only-other-condition'; expect = 1; mention = 'line 1'; lines = @('if ($Other) { Invoke-EdgeHeadlessCases }', $edgeCallTry) }
)
$edgeCallWrong = New-Object System.Collections.Generic.List[string]
foreach ($edgeCallProbe in $edgeCallProbes) {
    $edgeCallProbeErrors = $null
    $edgeCallProbeAst = [System.Management.Automation.Language.Parser]::ParseInput(($edgeCallProbe.lines -join "`n"), [ref]$null, [ref]$edgeCallProbeErrors)
    $edgeCallProbeProblems = @(Get-EdgeCallProblems -Ast $edgeCallProbeAst)
    $edgeCallProbeText = $edgeCallProbeProblems -join ' / '
    $edgeCallProbeCount = $edgeCallProbeProblems.Count
    $edgeCallProbeOk = $edgeCallProbeErrors.Count -eq 0 -and $(if ($edgeCallProbe.expect -eq 0) { $edgeCallProbeCount -eq 0 } else { $edgeCallProbeCount -ge 1 -and $edgeCallProbeText.Contains($edgeCallProbe.mention) })
    if (-not $edgeCallProbeOk) { $edgeCallWrong.Add(('{0} (expected {1}, mention [{2}], syntax errors {3}): [{4}]' -f $edgeCallProbe.name, $(if ($edgeCallProbe.expect -eq 0) { '0 problems' } else { '1 or more' }), $edgeCallProbe.mention, $edgeCallProbeErrors.Count, $edgeCallProbeText)) }
}
# The rule on two copies of this script in memory: the main call (the last call of the text) removed, and wrapped in if (-not $NoDesktop). The file on disk does not change.
$edgeCallOwnText = [System.IO.File]::ReadAllText($PSCommandPath)
$edgeCallOwnCalls = @($ownAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ieq 'Invoke-EdgeHeadlessCases' }, $true) | Sort-Object { $_.Extent.StartOffset })
if ($edgeCallOwnCalls.Count -eq 0) { $edgeCallWrong.Add('own source: no call of Invoke-EdgeHeadlessCases to remove or wrap') }
else {
    $edgeCallMain = $edgeCallOwnCalls[$edgeCallOwnCalls.Count - 1]
    $edgeCallStart = $edgeCallMain.Extent.StartOffset
    $edgeCallLength = $edgeCallMain.Extent.EndOffset - $edgeCallStart
    if ($edgeCallOwnText.Substring($edgeCallStart, $edgeCallLength) -cne $edgeCallMain.Extent.Text) { $edgeCallWrong.Add('own source: the offsets of the call do not match the text of the file') }
    else {
        foreach ($edgeCallCopy in @(@{ name = 'own-source-removed'; replacement = ''; mention = 'the main block has 0 call(s)' }, @{ name = 'own-source-in-nodesktop'; replacement = 'if (-not $NoDesktop) { Invoke-EdgeHeadlessCases }'; mention = '$NoDesktop' })) {
            $edgeCallCopyErrors = $null
            $edgeCallCopyAst = [System.Management.Automation.Language.Parser]::ParseInput($edgeCallOwnText.Substring(0, $edgeCallStart) + $edgeCallCopy.replacement + $edgeCallOwnText.Substring($edgeCallStart + $edgeCallLength), [ref]$null, [ref]$edgeCallCopyErrors)
            $edgeCallCopyText = @(Get-EdgeCallProblems -Ast $edgeCallCopyAst) -join ' / '
            if ($edgeCallCopyErrors.Count -ne 0 -or $edgeCallCopyText -eq '' -or -not $edgeCallCopyText.Contains($edgeCallCopy.mention)) { $edgeCallWrong.Add(('{0} (expected 1 or more problems with [{1}], syntax errors {2}): [{3}]' -f $edgeCallCopy.name, $edgeCallCopy.mention, $edgeCallCopyErrors.Count, $edgeCallCopyText)) }
        }
    }
}
Report -Name 'edge-cases-called' -Ok ($ownErrors.Count -eq 0 -and $edgeCallProblems.Count -eq 0 -and $edgeCallWrong.Count -eq 0) -Detail ("parse errors: $($ownErrors.Count); problems:`n" + ($edgeCallProblems -join "`n") + "`nmisjudged sources:`n" + ($edgeCallWrong -join "`n"))

# The same rule on short sources (an expected count of problems: 0, or 1 or more with the name that the problem has to show). Ticket 6.14: the base of a clean source is the list a (a desktop case, reported in
# Invoke-DesktopCases, which has a call in the branch of -DesktopOnly and a call in the main block) and the list b (a case that is reported in a branch that -NoDesktop skips).
$branchLists = @("`$desktopCases = @('a')", "`$deferredEdgeCases = @('b')")
$callA = "Report -Name 'a' -Ok `$true"
$callB = "Report -Name 'b' -Ok `$true"
$aFunction = "function Invoke-DesktopCases { $callA }"
$aBranch = 'if ($DesktopOnly) { Invoke-DesktopCases; exit 0 }'
$aMainCall = 'if (-not $NoDesktop) { Invoke-DesktopCases }'
$aInBranch = @($aFunction, $aBranch, $aMainCall)
$bInBranch = @('if ($NoDesktop) { } else {', $callB, '}')
$branchProbes = @(
    @{ name = 'not-branch'; expect = 0; mention = ''; lines = $branchLists + $aInBranch + $bInBranch },
    @{ name = 'bang-and-elseif'; expect = 0; mention = ''; lines = $branchLists + @($aFunction, $aBranch, 'if (!$NoDesktop) { Invoke-DesktopCases }', 'if ($NoDesktop) { } elseif ($x) {', $callB, '}') },
    @{ name = 'scoped-desktop-only'; expect = 0; mention = ''; lines = $branchLists + @($aFunction, 'if ($script:DesktopOnly) { Invoke-DesktopCases; exit 0 }', $aMainCall) + $bInBranch },
    @{ name = 'lower-case'; expect = 0; mention = ''; lines = $branchLists + @(('function invoke-desktopcases { ' + $callA + ' }'), 'if ($desktoponly) { invoke-desktopcases; exit 0 }', 'if (-not $nodesktop) { invoke-desktopcases }') + $bInBranch },
    @{ name = 'top-level-call'; expect = 1; mention = '"a"'; lines = $branchLists + $aInBranch + $bInBranch + @($callA) },
    @{ name = 'call-in-nodesktop-body'; expect = 1; mention = '"a"'; lines = $branchLists + $aInBranch + @('if ($NoDesktop) {', $callA, '}') + $bInBranch },
    @{ name = 'else-of-not'; expect = 1; mention = 'Invoke-DesktopCases'; lines = $branchLists + @($aFunction, $aBranch, 'if (-not $NoDesktop) { } else { Invoke-DesktopCases }') + @('if (-not $NoDesktop) {', $callB, '}') },
    @{ name = 'deferred-outside'; expect = 1; mention = '"b"'; lines = $branchLists + $aInBranch + @($callB) },
    @{ name = 'no-call'; expect = 1; mention = '"b"'; lines = $branchLists + $aInBranch },
    @{ name = 'name-in-both-lists'; expect = 1; mention = '"a"'; lines = @("`$desktopCases = @('a')", "`$deferredEdgeCases = @('a')") + $aInBranch },
    @{ name = 'double-in-list'; expect = 1; mention = '"a"'; lines = @("`$desktopCases = @('a', 'a')", "`$deferredEdgeCases = @('b')") + $aInBranch + $bInBranch },
    @{ name = 'not-literal'; expect = 1; mention = '$desktopCases'; lines = @("`$desktopCases = @('a', `$x)", "`$deferredEdgeCases = @('b')") + $aInBranch + $bInBranch },
    @{ name = 'missing-list'; expect = 1; mention = '$deferredEdgeCases'; lines = @("`$desktopCases = @('a')") + $aInBranch },
    @{ name = 'empty-desktop-list'; expect = 1; mention = '$desktopCases is empty'; lines = @('$desktopCases = @()', "`$deferredEdgeCases = @('b')") + $bInBranch },
    @{ name = 'typed-and-scoped'; expect = 0; mention = ''; lines = @("[string[]]`$script:desktopCases = @('a')", "`$deferredEdgeCases = @('b')") + $aInBranch + $bInBranch },
    @{ name = 'empty-deferred-list'; expect = 0; mention = ''; lines = @("`$desktopCases = @('a')", '$deferredEdgeCases = @()') + $aInBranch },
    # Ticket 6.14, D1 and D2: where the case of a desktop list is reported, and what the function reports.
    @{ name = 'desktop-case-outside-function'; expect = 1; mention = '"a"'; lines = $branchLists + $aInBranch + $bInBranch + @("function Other { $callA }") },
    @{ name = 'other-case-in-function'; expect = 1; mention = '"c"'; lines = $branchLists + @("function Invoke-DesktopCases { $callA; Report -Name 'c' -Ok `$true }", $aBranch, $aMainCall) + $bInBranch },
    @{ name = 'variable-name-in-function'; expect = 1; mention = 'Invoke-DesktopCases'; lines = $branchLists + @("function Invoke-DesktopCases { $callA; Report -Name `$x -Ok `$true }", $aBranch, $aMainCall) + $bInBranch },
    @{ name = 'edge-cases-in-function'; expect = 1; mention = 'Invoke-EdgeHeadlessCases'; lines = $branchLists + @("function Invoke-DesktopCases { $callA; Invoke-EdgeHeadlessCases }", $aBranch, $aMainCall) + $bInBranch },
    # D3: the calls of Invoke-DesktopCases and the branch of -DesktopOnly.
    @{ name = 'no-desktop-only-branch'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, $aMainCall) + $bInBranch },
    @{ name = 'desktop-only-without-exit'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, 'if ($DesktopOnly) { Invoke-DesktopCases }', $aMainCall) + $bInBranch },
    @{ name = 'desktop-only-with-else'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, 'if ($DesktopOnly) { Invoke-DesktopCases; exit 0 } else { Write-Host a }', $aMainCall) + $bInBranch },
    @{ name = 'desktop-only-calls-report'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, 'if ($DesktopOnly) { Invoke-DesktopCases; Report -Name ''b'' -Ok $true; exit 0 }', $aMainCall) + $bInBranch },
    @{ name = 'desktop-only-after-cases'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, $aMainCall) + $bInBranch + @($aBranch) },
    @{ name = 'desktop-only-calls-write-case-result'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, 'if ($DesktopOnly) { Invoke-DesktopCases; Write-CaseResult -Name ''a'' -Result PASS; exit 0 }', $aMainCall) + $bInBranch },
    @{ name = 'two-desktop-only-branches'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, $aBranch, $aBranch, $aMainCall) + $bInBranch },
    @{ name = 'desktop-only-not-plain-condition'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, 'if ($DesktopOnly -and $x) { Invoke-DesktopCases; exit 0 }', $aMainCall) + $bInBranch },
    @{ name = 'desktop-only-in-try'; expect = 1; mention = '$DesktopOnly'; lines = $branchLists + @($aFunction, 'try { if ($DesktopOnly) { Invoke-DesktopCases; exit 0 } } finally { }', $aMainCall) + $bInBranch },
    # The arguments of the two calls: the parameters of the function, each with a variable as its value (a wrong name would show only in a live run).
    @{ name = 'calls-with-parameters'; expect = 0; mention = ''; lines = $branchLists + @("function Invoke-DesktopCases { param([string]`$Root, `$Found) $callA }", 'if ($DesktopOnly) { Invoke-DesktopCases -Root $r -Found $f; exit 0 }', 'if (-not $NoDesktop) { Invoke-DesktopCases -Root $temp -Found $found }') + $bInBranch },
    @{ name = 'call-missing-parameter'; expect = 1; mention = 'with the parameters'; lines = $branchLists + @("function Invoke-DesktopCases { param([string]`$Root, `$Found) $callA }", 'if ($DesktopOnly) { Invoke-DesktopCases -Root $r -Found $f; exit 0 }', 'if (-not $NoDesktop) { Invoke-DesktopCases -Root $temp }') + $bInBranch },
    @{ name = 'call-extra-parameter'; expect = 1; mention = 'with the parameters'; lines = $branchLists + @("function Invoke-DesktopCases { param([string]`$Root, `$Found) $callA }", 'if ($DesktopOnly) { Invoke-DesktopCases -Root $r -Found $f -Other $o; exit 0 }', 'if (-not $NoDesktop) { Invoke-DesktopCases -Root $temp -Found $found }') + $bInBranch },
    @{ name = 'call-value-not-a-variable'; expect = 1; mention = 'with the parameters'; lines = $branchLists + @("function Invoke-DesktopCases { param([string]`$Root, `$Found) $callA }", 'if ($DesktopOnly) { Invoke-DesktopCases -Root $r -Found $f; exit 0 }', 'if (-not $NoDesktop) { Invoke-DesktopCases -Root ''x'' -Found $found }') + $bInBranch },
    @{ name = 'call-positional-value'; expect = 1; mention = 'with the parameters'; lines = $branchLists + @("function Invoke-DesktopCases { param([string]`$Root, `$Found) $callA }", 'if ($DesktopOnly) { Invoke-DesktopCases -Root $r -Found $f; exit 0 }', 'if (-not $NoDesktop) { Invoke-DesktopCases $temp -Found $found }') + $bInBranch },
    @{ name = 'main-call-outside-nodesktop'; expect = 1; mention = 'Invoke-DesktopCases'; lines = $branchLists + @($aFunction, $aBranch, 'Invoke-DesktopCases') + $bInBranch },
    @{ name = 'main-call-in-nodesktop-body'; expect = 1; mention = 'Invoke-DesktopCases'; lines = $branchLists + @($aFunction, $aBranch, 'if ($NoDesktop) { Invoke-DesktopCases }') + $bInBranch },
    @{ name = 'no-main-call'; expect = 1; mention = 'Invoke-DesktopCases'; lines = $branchLists + @($aFunction, $aBranch) + $bInBranch },
    @{ name = 'call-in-other-function'; expect = 1; mention = 'Invoke-DesktopCases'; lines = $branchLists + $aInBranch + $bInBranch + @('function Run { Invoke-DesktopCases }') },
    @{ name = 'two-definitions'; expect = 1; mention = 'Invoke-DesktopCases'; lines = $branchLists + @($aFunction, $aFunction, $aBranch, $aMainCall) + $bInBranch }
)
$branchWrong = New-Object System.Collections.Generic.List[string]
foreach ($probe in $branchProbes) {
    $probeErrors = $null
    $probeAst = [System.Management.Automation.Language.Parser]::ParseInput(($probe.lines -join "`n"), [ref]$null, [ref]$probeErrors)
    $probeProblems = @(Get-NoDesktopBranchProblems -Ast $probeAst)
    $probeText = $probeProblems -join ' / '
    # A source with a syntax error is a wrong source, not a probe of the rule.
    $probeOk = $probeErrors.Count -eq 0 -and $(if ($probe.expect -eq 0) { $probeProblems.Count -eq 0 } else { $probeProblems.Count -ge 1 -and $probeText.Contains($probe.mention) })
    if (-not $probeOk) { $branchWrong.Add(('{0} (expected {1}, mention [{2}], syntax errors {3}): [{4}]' -f $probe.name, $(if ($probe.expect -eq 0) { '0 problems' } else { '1 or more' }), $probe.mention, $probeErrors.Count, $probeText)) }
}
Report -Name 'nodesktop-branch-rule' -Ok ($branchWrong.Count -eq 0) -Detail ("misjudged sources:`n" + ($branchWrong -join "`n"))

# Ticket 6.14 (AD-22): the rule on four copies of this script in memory, each with the one change that a bad edit could make: the exit of the branch of -DesktopOnly removed (the run would go on to the other cases),
# the main call taken out of `if (-not $NoDesktop)` (the run with -NoDesktop would open a window), the call in the branch of -DesktopOnly removed (the run would run no case), and the main call without one of its parameters (the run would stop at its first use). The file on disk does not change.
$desktopMutationText = [System.IO.File]::ReadAllText($PSCommandPath)
$desktopMutationWrong = New-Object System.Collections.Generic.List[string]
$desktopMutationBranches = @($ownAst.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.IfStatementAst] -and (Test-PlainSwitchCondition -Condition $_.Clauses[0].Item1 -Name 'DesktopOnly') })
if ($desktopMutationBranches.Count -ne 1) { $desktopMutationWrong.Add(('own source: {0} branches if ($DesktopOnly), expected 1' -f $desktopMutationBranches.Count)) }
else {
    $desktopMutationBody = $desktopMutationBranches[0].Clauses[0].Item2
    $desktopMutationStatements = @($desktopMutationBody.Statements)
    $desktopMutationExit = if ($desktopMutationStatements.Count -gt 0) { $desktopMutationStatements[$desktopMutationStatements.Count - 1] } else { $null }
    $desktopMutationCalls = @(Get-CallsOf -Root $ownAst -Names @('Invoke-DesktopCases'))
    $desktopMutationInBranch = @($desktopMutationCalls | Where-Object { $_.Extent.StartOffset -ge $desktopMutationBody.Extent.StartOffset -and $_.Extent.EndOffset -le $desktopMutationBody.Extent.EndOffset })
    $desktopMutationMain = @($desktopMutationCalls | Where-Object { $_.Extent.StartOffset -lt $desktopMutationBody.Extent.StartOffset -or $_.Extent.EndOffset -gt $desktopMutationBody.Extent.EndOffset })
    $desktopMutationMainIf = $null
    if ($desktopMutationMain.Count -eq 1) { for ($desktopMutationUp = $desktopMutationMain[0].Parent; $null -ne $desktopMutationUp -and $null -eq $desktopMutationMainIf; $desktopMutationUp = $desktopMutationUp.Parent) { if ($desktopMutationUp -is [System.Management.Automation.Language.IfStatementAst]) { $desktopMutationMainIf = $desktopMutationUp } } }
    if ($null -eq $desktopMutationExit -or $desktopMutationExit -isnot [System.Management.Automation.Language.ExitStatementAst] -or $desktopMutationInBranch.Count -ne 1 -or $desktopMutationMain.Count -ne 1 -or $null -eq $desktopMutationMainIf) {
        $desktopMutationWrong.Add(('own source: the exit, the call in the branch and the main call with its if were not found (exit {0}, calls in the branch {1}, main calls {2})' -f ($null -ne $desktopMutationExit), $desktopMutationInBranch.Count, $desktopMutationMain.Count))
    }
    else {
        $desktopMutations = @(
            @{ name = 'own-source-exit-removed'; node = $desktopMutationExit; replacement = ''; mention = '$DesktopOnly' },
            @{ name = 'own-source-main-call-unwrapped'; node = $desktopMutationMainIf; replacement = $desktopMutationMain[0].Extent.Text; mention = 'Invoke-DesktopCases' },
            @{ name = 'own-source-branch-call-removed'; node = $desktopMutationInBranch[0]; replacement = ''; mention = 'Invoke-DesktopCases' },
            @{ name = 'own-source-main-call-loses-a-parameter'; node = $desktopMutationMain[0]; replacement = $desktopMutationMain[0].Extent.Text.Replace(' -Found $found', ''); mention = 'with the parameters' }
        )
        foreach ($desktopMutation in $desktopMutations) {
            $desktopMutationStart = $desktopMutation.node.Extent.StartOffset
            $desktopMutationLength = $desktopMutation.node.Extent.EndOffset - $desktopMutationStart
            if ($desktopMutationText.Substring($desktopMutationStart, $desktopMutationLength) -cne $desktopMutation.node.Extent.Text) { $desktopMutationWrong.Add(('{0}: the offsets of the node do not match the text of the file' -f $desktopMutation.name)); continue }
            $desktopMutationErrors = $null
            $desktopMutationAst = [System.Management.Automation.Language.Parser]::ParseInput($desktopMutationText.Substring(0, $desktopMutationStart) + $desktopMutation.replacement + $desktopMutationText.Substring($desktopMutationStart + $desktopMutationLength), [ref]$null, [ref]$desktopMutationErrors)
            $desktopMutationProblems = @(Get-NoDesktopBranchProblems -Ast $desktopMutationAst) -join ' / '
            if ($desktopMutationErrors.Count -ne 0 -or $desktopMutationProblems -eq '' -or -not $desktopMutationProblems.Contains($desktopMutation.mention)) { $desktopMutationWrong.Add(('{0} (expected 1 or more problems with [{1}], syntax errors {2}): [{3}]' -f $desktopMutation.name, $desktopMutation.mention, $desktopMutationErrors.Count, $desktopMutationProblems)) }
        }
    }
}
Report -Name 'desktop-only-own-source-mutations' -Ok ($desktopMutationWrong.Count -eq 0) -Detail ("misjudged copies:`n" + ($desktopMutationWrong -join "`n"))

# Ticket 6.14 (D7): the body of Invoke-DesktopCases reads only its parameters and what it assigns. The build does not run it (a window, a screenshot), so the rule is the only check of the move out of the main block.
$desktopVariableProblems = @(Get-DesktopFunctionVariableProblems -Ast $ownAst)
Report -Name 'desktop-cases-function-variables' -Ok ($ownErrors.Count -eq 0 -and $desktopVariableProblems.Count -eq 0) -Detail ("parse errors: $($ownErrors.Count); problems:`n" + ($desktopVariableProblems -join "`n"))
$desktopVariableProbes = @(
    @{ name = 'reads-outside-variable'; expect = 1; mention = '$temp'; source = 'function Invoke-DesktopCases { param($Root) Join-Path $temp ''x'' }' },
    @{ name = 'reads-outside-variable-in-string'; expect = 1; mention = '$temp'; source = 'function Invoke-DesktopCases { param($Root) Write-Host "in $temp" }' },
    @{ name = 'reads-outside-variable-in-script-block'; expect = 1; mention = '$temp'; source = 'function Invoke-DesktopCases { param($Root) Set-X -Geometry { param($Window) $temp } }' },
    @{ name = 'reads-scoped-variable'; expect = 1; mention = 'script:caseLedger'; source = 'function Invoke-DesktopCases { param($Root) $script:caseLedger.Add(''x'') }' },
    @{ name = 'own-variables-and-automatic'; expect = 0; mention = ''; source = 'function Invoke-DesktopCases { param([string]$Root, $Found) $x = 1; [int]$y = 2; $a, $b = 1, 2; $z = $Root + $x + $y + $a + $b; Set-X -OnProblem { param($Message) $Found.Add($Message); $_; $PID }; $Found | ForEach-Object { $_ }; foreach ($i in 1..2) { $i }; $true; $false; $null; "$z ${x}" }' },
    @{ name = 'no-function'; expect = 1; mention = 'Invoke-DesktopCases'; source = 'function Other { param($Root) $Root }' },
    @{ name = 'two-functions'; expect = 1; mention = 'Invoke-DesktopCases'; source = "function Invoke-DesktopCases { param(`$Root) `$Root }`nfunction Invoke-DesktopCases { param(`$Root) `$Root }" }
)
$desktopVariableWrong = New-Object System.Collections.Generic.List[string]
foreach ($desktopVariableProbe in $desktopVariableProbes) {
    $desktopVariableErrors = $null
    $desktopVariableAst = [System.Management.Automation.Language.Parser]::ParseInput($desktopVariableProbe.source, [ref]$null, [ref]$desktopVariableErrors)
    $desktopVariableText = @(Get-DesktopFunctionVariableProblems -Ast $desktopVariableAst) -join ' / '
    $desktopVariableOk = $desktopVariableErrors.Count -eq 0 -and $(if ($desktopVariableProbe.expect -eq 0) { $desktopVariableText -eq '' } else { $desktopVariableText -ne '' -and $desktopVariableText.Contains($desktopVariableProbe.mention) })
    if (-not $desktopVariableOk) { $desktopVariableWrong.Add(('{0} (expected {1}, mention [{2}], syntax errors {3}): [{4}]' -f $desktopVariableProbe.name, $(if ($desktopVariableProbe.expect -eq 0) { '0 problems' } else { '1 or more' }), $desktopVariableProbe.mention, $desktopVariableErrors.Count, $desktopVariableText)) }
}
Report -Name 'desktop-cases-function-variables-rule' -Ok ($desktopVariableWrong.Count -eq 0) -Detail ("misjudged sources:`n" + ($desktopVariableWrong -join "`n"))

# --- Parse and single source. ---

$parseErrors = New-Object System.Collections.Generic.List[string]
$parseSkipped = New-Object System.Collections.Generic.List[string]
$definers = New-Object System.Collections.Generic.List[string]
# The self-tests that stub module names, file name -> the names it may define (story 7.37).
$selfTestStubs = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'check-self-test-stubs.psd1')
$definedIn = @{}

function Get-ModuleCopies {
    # file:line name of every function in $Ast with a moved name, other than the stubs in $Allowed.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [string[]]$Allowed = @())
    $copies = New-Object System.Collections.Generic.List[string]
    foreach ($fn in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true)) {
        if ($moved -contains $fn.Name -and -not ($Allowed -contains $fn.Name)) { $copies.Add(('{0}:{1} {2}' -f $Label, $fn.Extent.StartLineNumber, $fn.Name)) }
    }
    return $copies.ToArray()
}
# tools/*.ps1, then every *.ps1 of tools/check-netflix-dpad/ (story 7.31), labelled check-netflix-dpad/<name>.
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
function Get-ToolScripts {
    $scripts = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.ps1' | ForEach-Object { [pscustomobject]@{ FullName = $_.FullName; Name = $_.Name; Extension = $_.Extension } })
    if (Test-Path -LiteralPath $dpadDir) { $scripts += @(Get-ChildItem -LiteralPath $dpadDir -Filter '*.ps1' | ForEach-Object { [pscustomobject]@{ FullName = $_.FullName; Name = 'check-netflix-dpad/' + $_.Name; Extension = $_.Extension } }) }
    return $scripts
}
$toolScripts = @(Get-ToolScripts)
$dpadCount = @($toolScripts | Where-Object { $_.Name -like 'check-netflix-dpad/*' }).Count
Report -Name "dpad-files-found ($dpadCount check-netflix-dpad/*.ps1)" -Ok ($dpadCount -gt 0) -Detail "no *.ps1 in $dpadDir"
foreach ($file in $toolScripts + @(Get-Item -LiteralPath $modulePath)) {
    $tokens = $null
    $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$tokens, [ref]$errors)
    # A script that requires a newer edition (pause-measure.ps1: 7.0, with 7-only literals) is parsed only where it can run.
    $required = Select-String -LiteralPath $file.FullName -Pattern '^#Requires -Version (\d+)' | Select-Object -First 1
    if ($null -ne $required -and [int]$required.Matches[0].Groups[1].Value -gt $PSVersionTable.PSVersion.Major) { $parseSkipped.Add($file.Name) }
    elseif ($errors.Count -gt 0) { $parseErrors.Add(('{0}:{1} {2}' -f $file.Name, $errors[0].Extent.StartLineNumber, $errors[0].Message)) }
    if ($file.Extension -eq '.ps1') {
        $definedIn[$file.Name] = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | ForEach-Object { $_.Name })
        foreach ($entry in @(Get-ModuleCopies -Ast $ast -Label $file.Name -Allowed $selfTestStubs[$file.Name])) { $definers.Add($entry) }
    }
    else {
        $exits = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.ExitStatementAst] }, $true))
        Report -Name 'module-has-no-exit' -Ok ($exits.Count -eq 0) -Detail "$($exits.Count) exit statement(s)"
    }
}
if ($parseSkipped.Count -gt 0) { Write-Host ('info: not parsed in this edition (#Requires a newer one): {0}' -f ($parseSkipped -join ', ')) }
Report -Name 'parse' -Ok ($parseErrors.Count -eq 0) -Detail ($parseErrors -join '; ')
Report -Name 'single-source' -Ok ($definers.Count -eq 0) -Detail ("defined outside the module: " + ($definers -join ', '))
# A listed stub that is not a moved name or that its file no longer defines would leave an exception nobody uses.
function Get-StaleStubs {
    # "file: name" of every stub in $Stubs (file -> names) that is not a moved name or that $DefinedIn[file] lacks.
    param([hashtable]$Stubs, [hashtable]$DefinedIn)
    return @(foreach ($name in $Stubs.Keys) { foreach ($stub in @($Stubs[$name])) { if (-not ($moved -contains $stub) -or -not (@($DefinedIn[$name]) -contains $stub)) { "${name}: $stub" } } })
}
$staleStubs = @(Get-StaleStubs -Stubs $selfTestStubs -DefinedIn $definedIn)
Report -Name 'self-test-stubs' -Ok ($staleStubs.Count -eq 0) -Detail ('listed but not a moved name defined in that file: ' + ($staleStubs -join ', '))
$stubProbes = @(
    @{ stubs = @{ 'a.ps1' = @('Note') }; defined = @{ 'a.ps1' = @('Note', 'Problem') }; expect = 0 },
    @{ stubs = @{ 'a.ps1' = @('Problem') }; defined = @{ 'a.ps1' = @('Problem') }; expect = 1 },
    @{ stubs = @{ 'a.ps1' = @('Note', 'Send-Key') }; defined = @{ 'a.ps1' = @('Note') }; expect = 1 },
    @{ stubs = @{ 'gone.ps1' = @('Note') }; defined = @{ 'a.ps1' = @('Note') }; expect = 1 }
)
$wrong = @($stubProbes | Where-Object { @(Get-StaleStubs -Stubs $_.stubs -DefinedIn $_.defined).Count -ne $_.expect } | ForEach-Object { 'stubs [{0} = {1}]' -f (@($_.stubs.Keys) -join ','), (@($_.stubs.Values | ForEach-Object { $_ }) -join ',') })
Report -Name 'self-test-stubs-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))
# The rule itself on short sources: a copy counts, the listed stubs do not, a name beyond them does.
$copyProbes = @(
    @{ source = "function Note { }"; allowed = @(); expect = 1 },
    @{ source = "function Note { }`nfunction Add-Jsonl { }"; allowed = @('Note', 'Add-Jsonl'); expect = 0 },
    @{ source = "function Note { }`nfunction Send-Key { }"; allowed = @('Note'); expect = 1 },
    @{ source = "function Problem { }"; allowed = @(); expect = 0 }
)
$wrong = @($copyProbes | Where-Object { @(Get-ModuleCopies -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_.source, [ref]$null, [ref]$null)) -Label 'probe' -Allowed $_.allowed).Count -ne $_.expect } | ForEach-Object { ($_.source -replace "`n", ' / ') + " allowed [$($_.allowed -join ',')]" })
Report -Name 'single-source-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# A Wait-ForegroundLock whose reason does not stop the run would carry on while the lock is held. A caller either
# assigns the reason and tests it in the very next statement, `$r = Wait-ForegroundLock` then `if ($r) { <stop> }`, or
# calls it as the condition of an if whose body stops; a stop is return, throw, exit or a call of a stop function.
# Stop-NotStarted is bug23-monitor.ps1's stop: it records the trial as not started, then exits (story 7.37).
$stopCommands = @('Stop-CouldNotRun', 'Stop-NotStarted')
function Test-StopsRun {
    param([System.Management.Automation.Language.Ast]$Body)
    return @($Body.FindAll({ param($n) ($n -is [System.Management.Automation.Language.CommandAst] -and $script:stopCommands -contains $n.GetCommandName()) -or $n -is [System.Management.Automation.Language.ReturnStatementAst] -or $n -is [System.Management.Automation.Language.ThrowStatementAst] -or $n -is [System.Management.Automation.Language.ExitStatementAst] }, $true)).Count -gt 0
}

function Test-ReasonStopsRun {
    # The statement right after the assignment is an if on the assigned variable whose first body stops the run.
    param([System.Management.Automation.Language.AssignmentStatementAst]$Assignment)
    $left = $Assignment.Left
    if ($left -is [System.Management.Automation.Language.ConvertExpressionAst]) { $left = $left.Child }
    if ($left -isnot [System.Management.Automation.Language.VariableExpressionAst]) { return $false }
    $name = $left.VariablePath.UserPath
    $statements = @($Assignment.Parent.Statements)
    for ($i = 0; $i -lt $statements.Count - 1; $i++) {
        if (-not [object]::ReferenceEquals($statements[$i], $Assignment)) { continue }
        $next = $statements[$i + 1]
        if ($next -isnot [System.Management.Automation.Language.IfStatementAst]) { return $false }
        $clause = $next.Clauses[0]
        $tested = @($clause.Item1.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -eq $name }, $true)).Count -gt 0
        return ($tested -and (Test-StopsRun -Body $clause.Item2))
    }
    return $false
}

function Get-LooseLockCalls {
    # file:line of every Wait-ForegroundLock call in $Ast whose reason does not stop the run.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $loose = New-Object System.Collections.Generic.List[string]
    foreach ($call in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true)) {
        $used = $false
        $node = $call
        while ($null -ne $node.Parent) {
            $parent = $node.Parent
            if ($parent -is [System.Management.Automation.Language.AssignmentStatementAst]) { $used = [object]::ReferenceEquals($parent.Right, $node) -and (Test-ReasonStopsRun -Assignment $parent); break }
            if ($parent -is [System.Management.Automation.Language.IfStatementAst]) {
                $clause = @($parent.Clauses | Where-Object { [object]::ReferenceEquals($_.Item1, $node) })
                $used = $clause.Count -gt 0 -and (Test-StopsRun -Body $clause[0].Item2)
                break
            }
            # @(...) and $(...) hold a statement block that is still an expression; any other block makes it a statement.
            if ($parent -is [System.Management.Automation.Language.StatementBlockAst] -and -not ($parent.Parent -is [System.Management.Automation.Language.ArrayExpressionAst] -or $parent.Parent -is [System.Management.Automation.Language.SubExpressionAst])) { break }
            if ($parent -is [System.Management.Automation.Language.NamedBlockAst] -or $parent -is [System.Management.Automation.Language.ScriptBlockAst]) { break }
            $node = $parent
        }
        if (-not $used) { $loose.Add(('{0}:{1}' -f $Label, $call.Extent.StartLineNumber)) }
    }
    return $loose.ToArray()
}

$looseLocks = New-Object System.Collections.Generic.List[string]
$lockCalls = 0
foreach ($file in $toolScripts) {
    # This self-test calls Wait-ForegroundLock to read what it returns, not to guard a run.
    if ($file.Name -eq 'check-checks-module.ps1') { continue }
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    $lockCalls += @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true)).Count
    foreach ($entry in @(Get-LooseLockCalls -Ast $ast -Label $file.Name)) { $looseLocks.Add($entry) }
}
Report -Name 'lock-callers' -Ok ($looseLocks.Count -eq 0 -and $lockCalls -gt 0) -Detail ("$lockCalls call(s); not stopping on the reason: " + ($looseLocks -join ', '))
# A stop function counts as a stop only while every definition of it leaves the run: an exit or throw among the
# statements of its body itself, not one inside an if, a try or a script block, which may not run.
function Get-LooseStopDefinitions {
    # file:line name of every definition of a stop function in $Ast whose own statements have no exit or throw.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $loose = New-Object System.Collections.Generic.List[string]
    foreach ($fn in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $script:stopCommands -contains $n.Name }, $true)) {
        $leaves = @($fn.Body.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.ExitStatementAst] -or $_ -is [System.Management.Automation.Language.ThrowStatementAst] }).Count -gt 0
        if (-not $leaves) { $loose.Add(('{0}:{1} {2}' -f $Label, $fn.Extent.StartLineNumber, $fn.Name)) }
    }
    return $loose.ToArray()
}
$stopDefinitions = @{}
$looseStops = New-Object System.Collections.Generic.List[string]
foreach ($file in $toolScripts) {
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    foreach ($fn in $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $script:stopCommands -contains $n.Name }, $true)) { $stopDefinitions[$fn.Name] = 1 + [int]$stopDefinitions[$fn.Name] }
    foreach ($entry in @(Get-LooseStopDefinitions -Ast $ast -Label $file.Name)) { $looseStops.Add($entry) }
}
$undefinedStops = @($stopCommands | Where-Object { -not $stopDefinitions.ContainsKey($_) })
Report -Name 'stop-functions' -Ok ($looseStops.Count -eq 0 -and $undefinedStops.Count -eq 0) -Detail ("without exit or throw: " + ($looseStops -join ', ') + "; defined nowhere: " + ($undefinedStops -join ', '))
$stopProbes = [ordered]@{
    "function Stop-NotStarted { param([string]`$Reason) try { Write-Host x } catch { }; Write-Host `$Reason; exit 2 }" = 0
    "function Stop-CouldNotRun { throw 'stop' }" = 0
    "function Stop-NotStarted { return }" = 1
    "function Stop-CouldNotRun { Write-Host x }" = 1
    "function Stop-NotStarted { if (`$x) { exit 2 } }" = 1
    "function Stop-CouldNotRun { try { exit 2 } catch { } }" = 1
    "function Stop-Other { Write-Host x }" = 0
}
$wrong = @($stopProbes.Keys | Where-Object { @(Get-LooseStopDefinitions -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null)) -Label 'probe').Count -ne $stopProbes[$_] })
Report -Name 'stop-functions-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))
# The rule itself on short sources: the converted shapes pass; a bare call, an unchecked or a non-stopping reason fail.
$probe = { param([string]$Source) @(Get-LooseLockCalls -Ast ([System.Management.Automation.Language.Parser]::ParseInput($Source, [ref]$null, [ref]$null)) -Label 'probe').Count }
$probes = [ordered]@{
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 0
    "function F { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }" = 0
    "if (Wait-ForegroundLock) { throw 'held' }" = 0
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-NotStarted -Reason `$r }" = 0
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-Other `$r }" = 1
    "Wait-ForegroundLock`nWrite-Host go" = 1
    "`$r = Wait-ForegroundLock`nWrite-Host go" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { Write-Host `$r }" = 1
    "`$r = Wait-ForegroundLock`nif (`$other) { Stop-CouldNotRun `$r }" = 1
}
$wrong = @($probes.Keys | Where-Object { (& $probe $_) -ne $probes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'lock-callers-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# The rule above only judges the calls that exist, so a foreground check that drops its call would still pass (DW-143).
# Every check below takes the foreground and has to call Wait-ForegroundLock, ahead of its first top-level
# `Get-Process -Name 'MediaStation'` (the "already running" test; one inside a function definition does not count) where
# it has one. The six of DW-143 first, then every other script that called it when the list was made (ticket 12.10).
$foregroundChecks = @(
    'check-browserhost-errors.ps1', 'check-browserhost-reconnect.ps1', 'check-browserhost-restart.ps1', 'check-browserhost-tracer.ps1',
    'check-home-s10.ps1', 'check-moonlight-host.ps1', 'check-moonlight-return.ps1', 'check-native-tracer.ps1',
    'check-browserhost-action.ps1', 'check-browserhost-adopt.ps1', 'check-browserhost-reload.ps1', 'check-foreground-report.ps1',
    'check-netflix-dpad.ps1', 'check-netflix-pause.ps1', 'check-netflix-playback.ps1', 'check-netflix-screens.ps1', 'check-smoke.ps1',
    'bug23-monitor.ps1', 'check-audio-tiles.ps1'
)
function Get-LockGaps {
    # Why $Ast is no guarded foreground check: no Wait-ForegroundLock call, or its first call after the first top-level
    # `Get-Process -Name 'MediaStation'`; empty when it is one.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $calls = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true) | Sort-Object { $_.Extent.StartOffset })
    if ($calls.Count -eq 0) { return @("${Label}: no Wait-ForegroundLock call") }
    $running = @($Ast.FindAll({ param($n)
                if ($n -isnot [System.Management.Automation.Language.CommandAst] -or $n.GetCommandName() -ne 'Get-Process' -or $n.Extent.Text -notmatch "(?<![\w`$.-])['`"]?MediaStation['`"]?(?![\w.-])") { return $false }
                for ($p = $n.Parent; $null -ne $p; $p = $p.Parent) { if ($p -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $false } }
                return $true
            }, $true) | Sort-Object { $_.Extent.StartOffset })
    # The order is judged on the first top-level call: a call inside a function (check-smoke's Get-LiveBlocker) runs when the
    # function is called, which this rule does not follow, so it does not stand before the top-level test (DW-184).
    $topCalls = @($calls | Where-Object {
            $nested = $false
            for ($q = $_.Parent; $null -ne $q; $q = $q.Parent) { if ($q -is [System.Management.Automation.Language.FunctionDefinitionAst]) { $nested = $true; break } }
            -not $nested })
    if ($running.Count -gt 0 -and ($topCalls.Count -eq 0 -or $topCalls[0].Extent.StartOffset -gt $running[0].Extent.StartOffset)) {
        $at = if ($topCalls.Count -eq 0) { 'no top-level Wait-ForegroundLock' } else { "Wait-ForegroundLock at line $($topCalls[0].Extent.StartLineNumber)" }
        return @("${Label}: $at after Get-Process -Name 'MediaStation' at line $($running[0].Extent.StartLineNumber)")
    }
    # A held lock is could-not-run, exit 2, never a FAIL: a top-level call's stop is `exit 2` or a stop function whose own
    # statements end in `exit 2`. A call inside a function returns its reason to a caller this rule does not follow.
    foreach ($call in $calls) {
        $nested = $false
        for ($p = $call.Parent; $null -ne $p; $p = $p.Parent) { if ($p -is [System.Management.Automation.Language.FunctionDefinitionAst]) { $nested = $true; break } }
        if ($nested) { continue }
        $body = Get-LockStopBody -Call $call
        if ($null -eq $body -or -not (Test-StopsWithTwo -Body $body -Ast $Ast)) { return @("${Label}:$($call.Extent.StartLineNumber) a held lock does not stop with exit 2") }
    }
    return @()
}

function Get-LockStopBody {
    # The body that runs on a held lock: the if right after `$r = Wait-ForegroundLock`, or the if whose condition is the call.
    param([System.Management.Automation.Language.CommandAst]$Call)
    $node = $Call
    while ($null -ne $node.Parent) {
        $parent = $node.Parent
        if ($parent -is [System.Management.Automation.Language.AssignmentStatementAst]) {
            $statements = @($parent.Parent.Statements)
            for ($i = 0; $i -lt $statements.Count - 1; $i++) {
                if ([object]::ReferenceEquals($statements[$i], $parent) -and $statements[$i + 1] -is [System.Management.Automation.Language.IfStatementAst]) { return $statements[$i + 1].Clauses[0].Item2 }
            }
            return $null
        }
        if ($parent -is [System.Management.Automation.Language.IfStatementAst]) {
            $clause = @($parent.Clauses | Where-Object { [object]::ReferenceEquals($_.Item1, $node) })
            if ($clause.Count -gt 0) { return $clause[0].Item2 }
            return $null
        }
        $node = $parent
    }
    return $null
}

function Test-StopsWithTwo {
    # $Body exits 2 among its own statements, or calls a stop function every definition of which in $Ast does.
    param([System.Management.Automation.Language.Ast]$Body, [System.Management.Automation.Language.Ast]$Ast)
    $exitsTwo = { param($Statements) @($Statements | Where-Object { $_ -is [System.Management.Automation.Language.ExitStatementAst] -and $null -ne $_.Pipeline -and $_.Pipeline.Extent.Text.Trim() -eq '2' }).Count -gt 0 }
    if (& $exitsTwo $Body.Statements) { return $true }
    foreach ($stop in @($Body.Statements | ForEach-Object { $_.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $script:stopCommands -contains $n.GetCommandName() }, $true) })) {
        $definitions = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $stop.GetCommandName() }, $true))
        if ($definitions.Count -gt 0 -and @($definitions | Where-Object { -not (& $exitsTwo $_.Body.EndBlock.Statements) }).Count -eq 0) { return $true }
    }
    return $false
}
$lockGaps = New-Object System.Collections.Generic.List[string]
foreach ($name in $foregroundChecks) {
    $path = Join-Path $PSScriptRoot $name
    if (-not (Test-Path -LiteralPath $path)) { $lockGaps.Add("${name}: listed but missing"); continue }
    foreach ($gap in @(Get-LockGaps -Ast ([System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$null)) -Label $name)) { $lockGaps.Add($gap) }
}
Report -Name 'lock-required' -Ok ($lockGaps.Count -eq 0) -Detail ($lockGaps -join '; ')
# The rule itself: a missing call and a call after the "already running" test are caught; a test inside a function is not one.
$requiredProbes = [ordered]@{
    "if (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 0
    "if (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 1
    "function F { Get-Process -Name 'MediaStation' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    # A held lock stops with exit 2 (could not run), not a throw or exit 1 (FAIL).
    "`$r = Wait-ForegroundLock`nif (`$r) { throw `$r }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { Write-Host x; exit 1 }" = 1
    "if (Wait-ForegroundLock) { Write-Host x; exit 2 }" = 0
    "function Stop-CouldNotRun { param(`$R) Write-Host `$R; exit 2 }`n`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 0
    "function Stop-CouldNotRun { param(`$R) throw `$R }`n`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 1
    "function G { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }`nG" = 0
    # A call inside a function does not stand before the top-level test (DW-184): the first top-level call decides.
    "function G { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "function G { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 0
    # The "already running" test in the other shapes a check can write it (DW-184): positional, quoted either way.
    "if (@(Get-Process MediaStation).Count -gt 0) { throw 'running' }" = 1
    "if (@(Get-Process 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "if (@(Get-Process -Name `"MediaStation`").Count -gt 0) { throw 'running' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process MediaStation).Count -gt 0) { throw 'running' }" = 0
    # Another process name is not the test, on either side of the name, and neither is a variable that holds the exe path.
    "if (@(Get-Process -Name 'MediaStation.Other').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    "if (@(Get-Process -Name 'OldMediaStation').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    "if (@(Get-Process -Id `$MediaStation).Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
}
$wrong = @($requiredProbes.Keys | Where-Object { @(Get-LockGaps -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null)) -Label 'probe').Count -ne $requiredProbes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'lock-required-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# DW-182: a check that calls Get-NetTCPConnection or Get-FileHash from a PowerShell 7 parent needs the PSModulePath of Windows
# PowerShell. The scripts that lacked the line call the module's helper (check-audio-tiles.ps1 since ticket 10.11 too); the list is explicit, like the foreground checks.
$psModulePathScripts = @('check-browserhost-errors.ps1', 'check-browserhost-reconnect.ps1', 'check-browserhost-tracer.ps1', 'check-smoke.ps1', 'bug23-monitor.ps1', 'check-audio-tiles.ps1')
function Test-CallsPSModulePathHelper {
    param([System.Management.Automation.Language.Ast]$Ast)
    return @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Set-ChecksPSModulePath' }, $true)).Count -gt 0
}
$noPath = @(foreach ($name in $psModulePathScripts) {
        $path = Join-Path $PSScriptRoot $name
        if (-not (Test-Path -LiteralPath $path)) { "${name}: listed but missing" }
        elseif (-not (Test-CallsPSModulePathHelper -Ast ([System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$null)))) { "${name}: no Set-ChecksPSModulePath call" }
    })
Report -Name 'psmodulepath-callers' -Ok ($noPath.Count -eq 0) -Detail ($noPath -join '; ')
$pathProbes = [ordered]@{ "Import-Module x`nSet-ChecksPSModulePath`nGet-NetTCPConnection" = $true; "Import-Module x`nGet-NetTCPConnection" = $false }
$wrong = @($pathProbes.Keys | Where-Object { (Test-CallsPSModulePathHelper -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null))) -ne $pathProbes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'psmodulepath-callers-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# DW-185: the preconditions after the lock wait (MediaStation already running, a browser on the profile, a listening CDP port)
# are could-not-run (exit 2), as in the other checks of the first plan, not a throw (exit 1, which reads as FAIL). In the
# scripts of this list (the five of DW-143, check-moonlight-return.ps1 and check-audio-tiles.ps1) no top-level `if` after the first Wait-ForegroundLock may throw on one of those tests.
# DW-258: the same for the files a run needs (MediaStation.exe, the publish assets, msedge.exe, the Moonlight client, a Sunshine port): a top-level
# `if` with such a condition (Test-Path, edgeExe, msedge, MoonlightExe, Test-TcpPort) is judged anywhere in the script, before the lock wait too.
# The rule reads the text of the condition and the body only: a test kept in a variable first, an `if` inside a function, a try or another `if`, and a
# terminating error with no `throw` (Get-Content of a missing file under 'Stop') are not seen. The -SelfTest cases of each check are the proof of its exit 2 (DW-345).
$preconditionScripts = @('check-browserhost-errors.ps1', 'check-browserhost-reconnect.ps1', 'check-browserhost-restart.ps1', 'check-browserhost-tracer.ps1', 'check-moonlight-return.ps1', 'check-audio-tiles.ps1')
function Get-PreconditionThrows {
    # file:line of every top-level if with a clause (if or elseif) whose condition asks for a process, a profile browser or a listening
    # port (only after the first Wait-ForegroundLock call) or for a file or program the run needs (anywhere in the script) and whose body
    # stops another way than exit 2: a throw, an exit with another code, or a return (which ends a -File script with 0, a check that never
    # ran read as PASS).
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $call = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true) | Sort-Object { $_.Extent.StartOffset }) | Select-Object -First 1
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($if in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.IfStatementAst] }, $true)) {
        $afterLock = $null -ne $call -and $if.Extent.StartOffset -gt $call.Extent.StartOffset
        $inside = $false
        for ($p = $if.Parent; $null -ne $p; $p = $p.Parent) { if ($p -is [System.Management.Automation.Language.FunctionDefinitionAst] -or $p -is [System.Management.Automation.Language.TryStatementAst] -or $p -is [System.Management.Automation.Language.IfStatementAst]) { $inside = $true; break } }
        if ($inside) { continue }
        foreach ($clause in $if.Clauses) {
            $asksFile = $clause.Item1.Extent.Text -match 'Test-Path|edgeExe|msedge|MoonlightExe|Test-TcpPort'
            $asksState = $afterLock -and $clause.Item1.Extent.Text -match 'Get-Process|Get-ProfileProcesses|Get-NetTCPConnection'
            if (-not ($asksFile -or $asksState)) { continue }
            $body = $clause.Item2
            $throws = @($body.FindAll({ param($n) $n -is [System.Management.Automation.Language.ThrowStatementAst] }, $true)).Count -gt 0
            $otherExit = @($body.FindAll({ param($n) $n -is [System.Management.Automation.Language.ExitStatementAst] -and ($null -eq $n.Pipeline -or $n.Pipeline.Extent.Text.Trim() -ne '2') }, $true)).Count -gt 0
            $returns = @($body.Statements | Where-Object { $_ -is [System.Management.Automation.Language.ReturnStatementAst] }).Count -gt 0
            if ($throws -or $otherExit -or $returns) { $found.Add(('{0}:{1}' -f $Label, $clause.Item1.Extent.StartLineNumber)) }
        }
    }
    return $found.ToArray()
}
$precondThrows = @(foreach ($name in $preconditionScripts) {
        $path = Join-Path $PSScriptRoot $name
        if (-not (Test-Path -LiteralPath $path)) { "${name}: listed but missing" }
        else { Get-PreconditionThrows -Ast ([System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$null)) -Label $name }
    })
Report -Name 'preconditions-could-not-run' -Ok ($precondThrows.Count -eq 0) -Detail ('throw instead of could not run: ' + ($precondThrows -join ', '))
$precondProbes = [ordered]@{
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-NetTCPConnection -LocalPort 1).Count -gt 0) { throw 'port' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif ((Get-ProfileProcesses).Count -gt 0) { throw 'profile' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { Write-Host 'VERDICT could not run: running'; exit 2 }" = 0
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (-not (Test-Path x)) { throw 'missing' }" = 1
    "if (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    # The other ways a precondition stop can go wrong: exit 1 (FAIL), a bare return (exit 0, PASS), a throw in an elseif.
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { Write-Host 'VERDICT could not run: running'; exit 1 }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { Write-Host 'VERDICT could not run: running'; return }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (`$x) { Write-Host x }`nelseif ((Get-ProfileProcesses).Count -gt 0) { throw 'profile' }" = 1
    # DW-258: the files a run needs, judged before the lock wait too and inside a foreach.
    "if (-not (Test-Path -LiteralPath `$MediaStation)) { throw 'MediaStation.exe not found' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 1
    "foreach (`$asset in @('a')) {`n    if (-not (Test-Path -LiteralPath `$asset)) { throw 'no asset' }`n}" = 1
    "if (`$null -eq `$edgeExe) { throw 'msedge.exe not found' }" = 1
    "if (-not (Test-TcpPort -HostName h -Port 1)) { throw 'Sunshine' }" = 1
    "if (-not (Test-Path `$MoonlightExe)) { exit 1 }" = 1
    "if (-not (Test-Path -LiteralPath `$MediaStation)) { Write-Host 'VERDICT could not run: x'; exit 2 }" = 0
    "if (Test-Path `$b) { Move-Item `$b `$a }" = 0
    "function Get-X { if (-not (Test-Path x)) { throw 'inside a function' } }" = 0
}
$wrong = @($precondProbes.Keys | Where-Object { @(Get-PreconditionThrows -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null)) -Label 'probe').Count -ne $precondProbes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'preconditions-could-not-run-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# The rule of tools/run-all-check-selftests.ps1 (ticket 11.18): a check has a -SelfTest when the param block of its script declares a [switch]$SelfTest
# parameter (AST, not a hand list, so a new check joins by itself). The runner runs on fixtures in a temp folder: -List names the checks, a run ends
# with 1 when one self-test exits 1, 0 when all pass, and 1 for a folder with no check; on the real tools/ the known checks are listed, the others not.
function Invoke-SelfTestRunner {
    param([string[]]$Arguments)
    $ErrorActionPreference = 'Continue'
    $lines = @(& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'run-all-check-selftests.ps1') @Arguments 2>&1 | ForEach-Object { [string]$_ })
    return [pscustomobject]@{ Code = $LASTEXITCODE; Lines = $lines }
}
$runnerTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-runner-' + [Guid]::NewGuid().ToString('N'))
try {
    $fixtures = Join-Path $runnerTemp 'all'
    $okOnly = Join-Path $runnerTemp 'ok'
    $none = Join-Path $runnerTemp 'none'
    foreach ($dir in @($fixtures, (Join-Path $fixtures 'sub'), $okOnly, $none)) { [void](New-Item -ItemType Directory -Path $dir -Force) }
    $pass = "param([switch]`$SelfTest)`nif (`$SelfTest) { Write-Host 'PASS case'; exit 0 }`nexit 0"
    $fixtureFiles = [ordered]@{
        'check-a.ps1' = $pass
        'check-b.ps1' = "param([string]`$X)`n# -SelfTest is only named here: [switch]`$SelfTest`nexit 0"
        'check-c.ps1' = "param([switch]`$SelfTestOnly)`nexit 0"
        'check-e.ps1' = "param([string]`$X = 'y', [switch] `$SelfTest)`nif (`$SelfTest) { Write-Host 'PASS case'; exit 0 }`nexit 0"
        'check-h.ps1' = "param([bool]`$SelfTest)`nexit 0"
        'check-i.ps1' = "Write-Host 'no param block'`nexit 0"
        'other-d.ps1' = $pass
        'sub\check-f.ps1' = $pass
        'check-g.ps1' = "param([switch]`$SelfTest)`nif (`$SelfTest) { Write-Host 'FAIL case'; exit 1 }`nexit 0"
    }
    foreach ($name in $fixtureFiles.Keys) { [System.IO.File]::WriteAllText((Join-Path $fixtures $name), $fixtureFiles[$name]) }
    foreach ($name in @('check-a.ps1', 'check-e.ps1')) { [System.IO.File]::WriteAllText((Join-Path $okOnly $name), $fixtureFiles[$name]) }
    [System.IO.File]::WriteAllText((Join-Path $none 'check-b.ps1'), $fixtureFiles['check-b.ps1'])
    [System.IO.File]::WriteAllText((Join-Path $none 'check-c.ps1'), $fixtureFiles['check-c.ps1'])

    $listed = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $fixtures, '-List')
    Report -Name 'selftest-runner-discovery' -Ok ($listed.Code -eq 0 -and ($listed.Lines -join ',') -ceq 'check-a,check-e,check-g') -Detail "exit $($listed.Code), listed [$($listed.Lines -join ',')], expected check-a,check-e,check-g"
    $failing = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $fixtures)
    $failingText = $failing.Lines -join "`n"
    Report -Name 'selftest-runner-failing-check' -Ok ($failing.Code -eq 1 -and $failingText -match '(?m)^FAIL check-g \[5\.1\]' -and $failingText -match '(?m)^FAIL check-g \[7\]' -and $failingText -match '(?m)^PASS check-a \[5\.1\]' -and $failingText -match '(?m)^PASS check-e \[7\]' -and $failingText -match 'SELFTESTS FAIL: 3 checks x 2 editions') -Detail "exit $($failing.Code), output [$($failing.Lines -join ' | ')]"
    $passing = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $okOnly)
    Report -Name 'selftest-runner-all-pass' -Ok ($passing.Code -eq 0 -and ($passing.Lines -join "`n") -match 'SELFTESTS PASS: 2 checks x 2 editions') -Detail "exit $($passing.Code), output [$($passing.Lines -join ' | ')]"
    # Ticket 2.6 (the deferral of 2.5): -OutputDir keeps the output file of every run in the folder it names, `<check>-<5.1|7>.out.txt`, and the run ends with 0.
    $outputDir = Join-Path $runnerTemp 'output-dir'
    $outputRun = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $okOnly, '-OutputDir', $outputDir)
    $outputWrong = New-Object System.Collections.Generic.List[string]
    foreach ($outputName in @('check-a-5.1.out.txt', 'check-a-7.out.txt', 'check-e-5.1.out.txt', 'check-e-7.out.txt')) {
        $outputPath = Join-Path $outputDir $outputName
        if (-not (Test-Path -LiteralPath $outputPath)) { $outputWrong.Add('no file ' + $outputName) }
        elseif (-not ([System.IO.File]::ReadAllText($outputPath)).Contains('PASS case')) { $outputWrong.Add($outputName + ' has no text "PASS case"') }
    }
    Report -Name 'selftest-runner-output-dir' -Ok ($outputRun.Code -eq 0 -and (Test-Path -LiteralPath $outputDir -PathType Container) -and $outputWrong.Count -eq 0) -Detail "exit $($outputRun.Code), problems [$($outputWrong -join '; ')], output [$($outputRun.Lines -join ' | ')]"
    # Ticket 6.6: tools/live-run.ps1 is not a `check-*` file, and the runner takes it by its name, after the checks. One with a [switch]$SelfTest runs in both editions;
    # one without it is a FAIL line and exit 1, with the run and with -List (a live run that no gate tests is a failure, not a skip).
    $liveDir = Join-Path $runnerTemp 'live'
    $liveBadDir = Join-Path $runnerTemp 'live-bad'
    foreach ($dir in @($liveDir, $liveBadDir)) {
        [void](New-Item -ItemType Directory -Path $dir -Force)
        [System.IO.File]::WriteAllText((Join-Path $dir 'check-a.ps1'), $fixtureFiles['check-a.ps1'])
    }
    [System.IO.File]::WriteAllText((Join-Path $liveDir 'live-run.ps1'), $pass)
    [System.IO.File]::WriteAllText((Join-Path $liveBadDir 'live-run.ps1'), "param([string]`$X)`nexit 0")
    $liveListed = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $liveDir, '-List')
    $liveRun = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $liveDir)
    $liveRunText = $liveRun.Lines -join "`n"
    Report -Name 'selftest-runner-named-live-run' -Ok ($liveListed.Code -eq 0 -and ($liveListed.Lines -join ',') -ceq 'check-a,live-run' -and $liveRun.Code -eq 0 -and $liveRunText -match '(?m)^PASS live-run \[5\.1\]' -and $liveRunText -match '(?m)^PASS live-run \[7\]' -and $liveRunText -match 'SELFTESTS PASS: 2 checks x 2 editions') -Detail "list exit $($liveListed.Code) [$($liveListed.Lines -join ',')], run exit $($liveRun.Code), output [$($liveRun.Lines -join ' | ')]"
    $liveBadListed = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $liveBadDir, '-List')
    $liveBadRun = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $liveBadDir)
    $liveFailLine = '(?m)^FAIL live-run: tools/live-run\.ps1 has no \[switch\]\$SelfTest parameter'
    Report -Name 'selftest-runner-named-live-run-no-switch' -Ok ($liveBadListed.Code -eq 1 -and ($liveBadListed.Lines -join "`n") -match $liveFailLine -and ($liveBadListed.Lines -join "`n") -match 'SELFTESTS FAIL' -and $liveBadRun.Code -eq 1 -and ($liveBadRun.Lines -join "`n") -match $liveFailLine -and ($liveBadRun.Lines -join "`n") -match 'SELFTESTS FAIL') -Detail "list exit $($liveBadListed.Code) [$($liveBadListed.Lines -join ' | ')], run exit $($liveBadRun.Code) [$($liveBadRun.Lines -join ' | ')]"
    # Ticket 7.8: tools/register-drift-probe-task.ps1 is the second file that the runner takes by its name, after live-run. With a [switch]$SelfTest it is listed and runs in both editions; without it, it is a FAIL line and exit 1,
    # with the run and with -List, and the line of live-run does not change.
    $registerDir = Join-Path $runnerTemp 'register'
    $registerBadDir = Join-Path $runnerTemp 'register-bad'
    foreach ($dir in @($registerDir, $registerBadDir)) {
        [void](New-Item -ItemType Directory -Path $dir -Force)
        [System.IO.File]::WriteAllText((Join-Path $dir 'check-a.ps1'), $fixtureFiles['check-a.ps1'])
        [System.IO.File]::WriteAllText((Join-Path $dir 'live-run.ps1'), $pass)
    }
    [System.IO.File]::WriteAllText((Join-Path $registerDir 'register-drift-probe-task.ps1'), $pass)
    [System.IO.File]::WriteAllText((Join-Path $registerBadDir 'register-drift-probe-task.ps1'), "param([string]`$X)`nexit 0")
    $registerListed = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $registerDir, '-List')
    $registerRun = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $registerDir)
    $registerRunText = $registerRun.Lines -join "`n"
    Report -Name 'selftest-runner-named-register' -Ok ($registerListed.Code -eq 0 -and ($registerListed.Lines -join ',') -ceq 'check-a,live-run,register-drift-probe-task' -and $registerRun.Code -eq 0 -and $registerRunText -match '(?m)^PASS register-drift-probe-task \[5\.1\]' -and $registerRunText -match '(?m)^PASS register-drift-probe-task \[7\]' -and $registerRunText -match 'SELFTESTS PASS: 3 checks x 2 editions') -Detail "list exit $($registerListed.Code) [$($registerListed.Lines -join ',')], run exit $($registerRun.Code), output [$($registerRun.Lines -join ' | ')]"
    $registerBadListed = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $registerBadDir, '-List')
    $registerBadRun = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $registerBadDir)
    $registerFailLine = '(?m)^FAIL register-drift-probe-task: tools/register-drift-probe-task\.ps1 has no \[switch\]\$SelfTest parameter'
    Report -Name 'selftest-runner-named-register-no-switch' -Ok ($registerBadListed.Code -eq 1 -and ($registerBadListed.Lines -join "`n") -match $registerFailLine -and ($registerBadListed.Lines -join "`n") -match 'SELFTESTS FAIL' -and ($registerBadListed.Lines -join "`n") -notmatch '(?m)^FAIL live-run' -and $registerBadRun.Code -eq 1 -and ($registerBadRun.Lines -join "`n") -match $registerFailLine -and ($registerBadRun.Lines -join "`n") -match 'SELFTESTS FAIL') -Detail "list exit $($registerBadListed.Code) [$($registerBadListed.Lines -join ' | ')], run exit $($registerBadRun.Code) [$($registerBadRun.Lines -join ' | ')]"
    $empty = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $none)
    Report -Name 'selftest-runner-empty-folder' -Ok ($empty.Code -eq 1 -and ($empty.Lines -join "`n") -match 'SELFTESTS FAIL: no check') -Detail "exit $($empty.Code), output [$($empty.Lines -join ' | ')]"
    # A self-test that hangs: the run past -TimeoutMinutes is a FAIL, the tree of the hung child is stopped, and a process of the test that is not under the runner stays alive.
    $hangDir = Join-Path $runnerTemp 'hang'
    [void](New-Item -ItemType Directory -Path $hangDir -Force)
    [System.IO.File]::WriteAllText((Join-Path $hangDir 'check-hang.ps1'), "param([switch]`$SelfTest)`nif (`$SelfTest) { Start-Sleep -Seconds 120 }`nexit 0")
    $bystander = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\PING.EXE') -ArgumentList '-n', '120', '127.0.0.1' -PassThru -WindowStyle Hidden
    try {
        $hung = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $hangDir, '-TimeoutMinutes', '0.05')
        $hungText = $hung.Lines -join "`n"
        $leftover = @(Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -and $_.CommandLine.Contains('check-hang.ps1') -and $_.CommandLine.Contains($hangDir) })
        $bystander.Refresh()
        Report -Name 'selftest-runner-timeout' -Ok ($hung.Code -eq 1 -and $hungText -match '(?m)^FAIL check-hang \[5\.1\]' -and $hungText -match '(?m)^FAIL check-hang \[7\]' -and $hungText -match 'timed out after' -and $leftover.Count -eq 0 -and -not $bystander.HasExited) -Detail "exit $($hung.Code), hung processes left $($leftover.Count), bystander exited $($bystander.HasExited), output [$($hung.Lines -join ' | ')]"
    }
    finally {
        if ($null -ne $bystander -and -not $bystander.HasExited) { Stop-Process -Id $bystander.Id -Force -ErrorAction SilentlyContinue }
    }
    # DW-368 (ticket 13.12): the `*.test.mjs` files of the folder run once as `node --test`: a green file is a PASS row and exit 0, a red one a FAIL row and exit 1,
    # a file in a subfolder is not run, and `-List` still lists only the checks. The node files are the fixtures' own, so no real test runs here.
    $nodeOk = Join-Path $runnerTemp 'node-ok'
    $nodeRed = Join-Path $runnerTemp 'node-red'
    foreach ($dir in @($nodeOk, (Join-Path $nodeOk 'sub'), $nodeRed)) { [void](New-Item -ItemType Directory -Path $dir -Force) }
    $greenTest = "import { test } from 'node:test';`ntest('green', () => {});`n"
    $redTest = "import assert from 'node:assert/strict';`nimport { test } from 'node:test';`ntest('red', () => { assert.equal(1, 2); });`n"
    foreach ($dir in @($nodeOk, $nodeRed)) { [System.IO.File]::WriteAllText((Join-Path $dir 'check-a.ps1'), $fixtureFiles['check-a.ps1']) }
    [System.IO.File]::WriteAllText((Join-Path $nodeOk 'a.test.mjs'), $greenTest)
    [System.IO.File]::WriteAllText((Join-Path $nodeOk 'sub\skipped.test.mjs'), $redTest)
    [System.IO.File]::WriteAllText((Join-Path $nodeRed 'a.test.mjs'), $greenTest)
    [System.IO.File]::WriteAllText((Join-Path $nodeRed 'b.test.mjs'), $redTest)
    $nodePassing = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $nodeOk)
    $nodePassingText = $nodePassing.Lines -join "`n"
    Report -Name 'selftest-runner-node-test-pass' -Ok ($nodePassing.Code -eq 0 -and $nodePassingText -match '(?m)^PASS node --test [0-9.]+ s' -and $nodePassingText -match 'SELFTESTS PASS: 1 checks x 2 editions \+ node --test \(1 files\)' -and $nodePassingText -notmatch 'skipped') -Detail "exit $($nodePassing.Code), output [$($nodePassing.Lines -join ' | ')]"
    $nodeFailing = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $nodeRed)
    $nodeFailingText = $nodeFailing.Lines -join "`n"
    Report -Name 'selftest-runner-node-test-fail' -Ok ($nodeFailing.Code -eq 1 -and $nodeFailingText -match '(?m)^FAIL node --test [0-9.]+ s' -and $nodeFailingText -match '(?m)^PASS check-a \[5\.1\]' -and $nodeFailingText -match 'SELFTESTS FAIL: 1 checks x 2 editions \+ node --test \(2 files\)') -Detail "exit $($nodeFailing.Code), output [$($nodeFailing.Lines -join ' | ')]"
    $nodeListed = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $nodeRed, '-List')
    Report -Name 'selftest-runner-node-test-list' -Ok ($nodeListed.Code -eq 0 -and ($nodeListed.Lines -join ',') -ceq 'check-a') -Detail "exit $($nodeListed.Code), listed [$($nodeListed.Lines -join ',')]"
    # No node.exe on the PATH: the node run is a FAIL with the reason, never a skip that turns the gate green with no test run. The editions start by
    # their full path, so the check of the fixture still runs with the short PATH.
    $savedPath = $env:PATH
    try {
        # The runner needs pwsh.exe (its folder stays) and not node.exe.
        $env:PATH = (Join-Path $env:SystemRoot 'System32') + ';' + (Split-Path -Parent (Get-Command pwsh.exe -CommandType Application | Select-Object -First 1).Source)
        $noNode = Invoke-SelfTestRunner -Arguments @('-ToolsDir', $nodeOk)
    }
    finally { $env:PATH = $savedPath }
    $noNodeText = $noNode.Lines -join "`n"
    Report -Name 'selftest-runner-node-test-no-node' -Ok ($noNode.Code -eq 1 -and $noNodeText -match '(?m)^FAIL node --test ' -and $noNodeText -match 'node\.exe not found' -and $noNodeText -match '(?m)^PASS check-a \[7\]') -Detail "exit $($noNode.Code), output [$($noNode.Lines -join ' | ')]"
    $real = Invoke-SelfTestRunner -Arguments @('-List')
    $mustList = @('check-smoke', 'check-netflix-dpad', 'check-browserhost-errors', 'check-browserhost-tracer', 'check-moonlight-return', 'check-netflix-screens', 'live-run', 'register-drift-probe-task')
    $mustNot = @('check-dpad-verdict', 'pause-measure', 'check-checks-module', 'check-run-entries')
    $missing = @($mustList | Where-Object { $real.Lines -cnotcontains $_ })
    $extra = @($mustNot | Where-Object { $real.Lines -ccontains $_ })
    Report -Name 'selftest-runner-real-tools' -Ok ($real.Code -eq 0 -and $missing.Count -eq 0 -and $extra.Count -eq 0) -Detail "exit $($real.Code), missing [$($missing -join ',')], listed but not a check with -SelfTest [$($extra -join ',')]"
}
finally { Remove-Item -LiteralPath $runnerTemp -Recurse -Force -ErrorAction SilentlyContinue }

# The entry point of check-home-s10.ps1 (DW-75): -InjectHome over a foreign window is refused before the lock and the foreground,
# with exit 2 and the reason on the console and in the run log. A child of this edition, with LOCALAPPDATA in a temp folder, so
# nothing real is read or touched; the refusal comes before any app, window or lock.
$s10Temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-s10-' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $s10Temp -Force)
$s10Log = Join-Path $s10Temp 's10.log'
$savedLocalAppData = $env:LOCALAPPDATA
try {
    $env:LOCALAPPDATA = $s10Temp
    $s10Out = @(& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'check-home-s10.ps1') -Manual -InjectHome -Targets edge -LogsDir $s10Temp -Out $s10Log -MediaStation (Join-Path $s10Temp 'missing.exe') 2>&1 | ForEach-Object { [string]$_ })
    $s10Code = $LASTEXITCODE
}
finally { $env:LOCALAPPDATA = $savedLocalAppData }
$s10Verdict = @($s10Out | Where-Object { $_ -like 'VERDICT could not run: -InjectHome over edge:*(DW-75)*' })
$s10Logged = (Test-Path -LiteralPath $s10Log) -and @(Get-Content -LiteralPath $s10Log -Encoding UTF8 | Where-Object { $_ -like 'VERDICT could not run: -InjectHome over edge:*' }).Count -eq 1
Report -Name 'home-s10-inject-refusal' -Ok ($s10Code -eq 2 -and $s10Verdict.Count -eq 1 -and $s10Logged -and -not (Test-Path -LiteralPath (Join-Path $s10Temp 'MediaStation\pause-measure'))) -Detail "exit $s10Code, logged $s10Logged, output [$($s10Out -join ' | ')]"
Remove-Item -LiteralPath $s10Temp -Recurse -Force -ErrorAction SilentlyContinue

# --- Import. ---

try {
    Import-Module $modulePath -Force -DisableNameChecking
    $exported = @((Get-Module MediaStation.Checks).ExportedFunctions.Keys | Sort-Object)
    $expected = @(@('Set-CheckContext') + $moved + $browserHostMoved | Sort-Object)
    Report -Name 'import' -Ok (($exported -join ',') -ceq ($expected -join ',')) -Detail ("exports " + ($exported -join ','))
}
catch {
    Report -Name 'import' -Ok $false -Detail $_.Exception.Message
    Write-Host "FAILED: $failures problem(s)"
    exit 1
}

# A module function that a script calls but the module does not export fails only at run time, as "not recognized",
# and a -SelfTest that stops before the preflight never reaches the call (ticket 11.9, E2E attempt 1:
# Test-TcpPortListening). A call of a function the module defines, outside the exports, in a script that does not
# define it itself, is a defect (AST).
function Get-UnexportedModuleCalls {
    # "name:line" of every call in $Ast of a name in $ModuleDefined that is not in $Exported and not defined in $Ast.
    param([System.Management.Automation.Language.Ast]$Ast, [string[]]$ModuleDefined, [string[]]$Exported)
    $own = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | ForEach-Object { $_.Name })
    $calls = New-Object System.Collections.Generic.List[string]
    foreach ($call in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true)) {
        $name = $call.GetCommandName()
        if ($name -and ($ModuleDefined -contains $name) -and -not ($Exported -contains $name) -and -not ($own -contains $name)) { $calls.Add(('{0}:{1}' -f $name, $call.Extent.StartLineNumber)) }
    }
    return $calls.ToArray()
}
$moduleAst = [System.Management.Automation.Language.Parser]::ParseFile($modulePath, [ref]$null, [ref]$null)
$moduleDefined = @($moduleAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | ForEach-Object { $_.Name })
$unexported = New-Object System.Collections.Generic.List[string]
foreach ($file in $toolScripts) {
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    foreach ($entry in @(Get-UnexportedModuleCalls -Ast $ast -ModuleDefined $moduleDefined -Exported $exported)) { $unexported.Add(('{0}: {1}' -f $file.Name, $entry)) }
}
Report -Name 'module-calls-exported' -Ok ($unexported.Count -eq 0) -Detail ('called but not exported by the module: ' + ($unexported -join ', '))
$exportProbes = @(
    @{ source = "Test-Port -Port 1"; expect = 1 },
    @{ source = "Test-Port -Port 1`nTest-Port -Port 2"; expect = 2 },
    @{ source = "Note 'x'"; expect = 0 },
    @{ source = "function Test-Port { }`nTest-Port -Port 1"; expect = 0 },
    @{ source = "Get-Process -Name x"; expect = 0 }
)
$wrong = @($exportProbes | Where-Object { @(Get-UnexportedModuleCalls -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_.source, [ref]$null, [ref]$null)) -ModuleDefined @('Test-Port', 'Note') -Exported @('Note')).Count -ne $_.expect } | ForEach-Object { $_.source -replace "`n", ' / ' })
Report -Name 'module-calls-exported-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-' + [char]0x0105 + [char]0x017C + '-' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $temp)
$sleeper = $null
$liveRoot = $null
try {
    # --- The foreground lock. ---

    $lock = Join-Path $temp 'foreground.lock'
    $finished = New-Object System.Diagnostics.ProcessStartInfo 'cmd.exe', '/c exit'
    $finished.CreateNoWindow = $true
    $finished.UseShellExecute = $false
    $done = [System.Diagnostics.Process]::Start($finished)
    $done.WaitForExit()
    $deadPid = $done.Id
    # ping itself, with its own output pipe: a child of cmd.exe would outlive Kill and hold this script's stdout open.
    $info = New-Object System.Diagnostics.ProcessStartInfo 'ping.exe', '-n 600 127.0.0.1'
    $info.CreateNoWindow = $true
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $sleeper = [System.Diagnostics.Process]::Start($info)
    Start-Sleep -Milliseconds 300
    $lockOf = { param([int]$OwnerPid, [DateTimeOffset]$StartedAt) [System.IO.File]::WriteAllText($lock, (@{ pid = $OwnerPid; variant = 's8a'; phase = 'open'; startedAt = $StartedAt.ToString('o') } | ConvertTo-Json -Compress)) }
    $state = { Get-ForegroundLockState -Path $lock -OwnerPid $PID }

    Report -Name 'state-free' -Ok ((& $state) -eq 'free') -Detail (& $state)
    & $lockOf $PID ([DateTimeOffset]::UtcNow)
    Report -Name 'state-own' -Ok ((& $state) -eq 'own') -Detail (& $state)
    & $lockOf $deadPid ([DateTimeOffset]::UtcNow)
    Report -Name 'state-dead-pid' -Ok ((& $state) -eq 'dead') -Detail (& $state)
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow)
    Report -Name 'state-held' -Ok ((& $state) -eq 'held') -Detail (& $state)
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow.AddHours(-1))
    Report -Name 'state-pid-reuse' -Ok ((& $state) -eq 'dead') -Detail (& $state)
    Report -Name 'owner-alive' -Ok ((Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow)) -and -not (Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow.AddHours(-1))) -and -not (Test-LockOwnerAlive -OwnerPid $deadPid -StartedAt ([DateTimeOffset]::UtcNow))) -Detail 'alive/reused/dead'
    # DW-202: no start time from any source is not a proof of reuse, so a live pid holds the lock (AGENTS.md). -StartSource
    # stands in for StartTime and CIM; the process itself (the sleeper, the dead pid) is still looked up.
    $noStart = { param([int]$ProcessId) $null }
    $startEarlier = { param([int]$ProcessId) [DateTimeOffset]::UtcNow.AddHours(-2) }
    $startNow = { param([int]$ProcessId) [DateTimeOffset]::UtcNow }
    $unknownHeld = Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow) -StartSource $noStart
    $earlierHeld = Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow) -StartSource $startEarlier
    $laterReused = Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow.AddHours(-1)) -StartSource $startNow
    $deadWithSource = Test-LockOwnerAlive -OwnerPid $deadPid -StartedAt ([DateTimeOffset]::UtcNow) -StartSource $noStart
    Report -Name 'owner-alive-no-start-source' -Ok ($unknownHeld -eq $true -and $earlierHeld -eq $true -and $laterReused -eq $false -and $deadWithSource -eq $false) -Detail "unknown $unknownHeld, earlier $earlierHeld, later $laterReused, dead $deadWithSource"

    # --- Ticket 6.12 (AD-21): the foreground.lock reader on the table tools/fixtures/foreground-lock-cases.json. ---
    # The same table runs on lockHolder in tools/netflix-probe-common.test.mjs. The rows write their lock file into $temp and set MS_FOREGROUND_LOCK_OWNER
    # for the row only (restored in finally): no row touches the real foreground.lock (guard 5.10). Get-ForegroundLockState gets -OwnerPid 0, as the checks give it.
    $lockTableKinds = @('no-file', 'unreadable-young', 'unreadable-old', 'live', 'dead', 'reused', 'env')
    $lockTableFile = Join-Path $temp 'foreground-lock-table.lock'
    $lockTableRun = {
        param([string]$TablePath)
        $problems = New-Object System.Collections.Generic.List[string]
        $results = New-Object System.Collections.Generic.List[object]
        $rows = @()
        try {
            $table = Get-Content -LiteralPath $TablePath -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
            if ($table.schemaVersion -ne 1) { $problems.Add('schemaVersion is not 1') }
            if ($null -ne $table.cases) { $rows = @($table.cases) }
        }
        catch { $problems.Add("the table cannot be read: $($_.Exception.Message)") }
        if ($rows.Count -eq 0) { $problems.Add('the table has no case') }
        $seen = @{}
        $kindsSeen = @{}
        $psSet = @('free', 'own', 'dead', 'held')
        $nodeSet = @('free', 'held', 'unreadable')
        foreach ($row in $rows) {
            $name = [string]$row.name
            if ($name -cnotmatch '^[a-z0-9-]+$') { $problems.Add("bad name '$name'"); continue }
            if ($seen.ContainsKey($name)) { $problems.Add("the name '$name' is twice"); continue }
            $seen[$name] = $true
            $kind = [string]$row.kind
            if ($lockTableKinds -cnotcontains $kind) { $problems.Add("${name}: unknown kind '$kind'") } else { $kindsSeen[$kind] = $true }
            $ps = [string]$row.expect.ps
            $node = [string]$row.expect.node
            if ($psSet -cnotcontains $ps) { $problems.Add("${name}: expect.ps '$ps' is not free|own|dead|held") }
            if ($nodeSet -cnotcontains $node) { $problems.Add("${name}: expect.node '$node' is not free|held|unreadable") }
            $differs = if ($null -ne $row.PSObject.Properties['differs']) { $row.differs } else { $null }
            $goesOnDiffer = (@('free', 'own', 'dead') -ccontains $ps) -ne ($node -ceq 'free')
            if ($goesOnDiffer -and ($differs -isnot [string] -or $differs -eq '')) { $problems.Add("${name}: the sides do not go on alike and 'differs' is not text") }
            if (-not $goesOnDiffer -and $null -ne $differs) { $problems.Add("${name}: the sides go on alike and 'differs' is set") }
            # The run: write the file, set the variable, ask, put it all back.
            $envBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
            $actual = ''
            try {
                if (Test-Path -LiteralPath $lockTableFile) { Remove-Item -LiteralPath $lockTableFile -Force }
                if ($null -ne $row.file) {
                    $text = ([string]$row.file.text).Replace('{live}', [string]$PID)
                    if ($row.file.bom -eq $true) { $text = [string][char]0xFEFF + $text }
                    [System.IO.File]::WriteAllBytes($lockTableFile, (New-Object System.Text.UTF8Encoding $false).GetBytes($text))
                    [System.IO.File]::SetLastWriteTimeUtc($lockTableFile, [DateTime]::UtcNow.AddSeconds(-[double]$row.file.ageS))
                }
                $envValue = if ($null -eq $row.env) { $null } else { ([string]$row.env).Replace('{live}', [string]$PID) }
                Set-ForegroundLockEnvOwner -Value $envValue
                $actual = Get-ForegroundLockState -Path $lockTableFile -OwnerPid 0
            }
            catch { $actual = "error: $($_.Exception.Message)" }
            finally {
                Set-ForegroundLockEnvOwner -Value $envBefore
                if (Test-Path -LiteralPath $lockTableFile) { Remove-Item -LiteralPath $lockTableFile -Force -ErrorAction SilentlyContinue }
            }
            $results.Add([pscustomobject]@{ Name = $name; Ok = ($actual -ceq $ps); Detail = "got '$actual', expected '$ps'" })
        }
        foreach ($kind in $lockTableKinds) { if (-not $kindsSeen.ContainsKey($kind)) { $problems.Add("no row of the kind '$kind'") } }
        return [pscustomobject]@{ Problems = $problems.ToArray(); Results = $results.ToArray() }
    }
    $lockTablePath = Join-Path $PSScriptRoot 'fixtures\foreground-lock-cases.json'
    $lockTableResult = & $lockTableRun $lockTablePath
    Report -Name 'foreground-lock-table' -Ok ($lockTableResult.Problems.Count -eq 0) -Detail ($lockTableResult.Problems -join '; ')
    foreach ($row in $lockTableResult.Results) { Report -Name "foreground-lock-$($row.Name)" -Ok $row.Ok -Detail $row.Detail }
    # A copy of the table with one expectation of this side changed, and no change of code: this side is red for that row and for no other.
    $lockMutantPath = Join-Path $temp 'foreground-lock-cases-mutant.json'
    $lockMutantProblem = ''
    try {
        $mutant = Get-Content -LiteralPath $lockTablePath -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
        $changed = @($mutant.cases | Where-Object { $_.name -ceq 'dead' })
        if ($changed.Count -ne 1) { throw "the table has $($changed.Count) rows named 'dead'" }
        $changed[0].expect.ps = 'free'
        [System.IO.File]::WriteAllText($lockMutantPath, ($mutant | ConvertTo-Json -Depth 10), (New-Object System.Text.UTF8Encoding $false))
        $mutantResult = & $lockTableRun $lockMutantPath
        $red = @($mutantResult.Results | Where-Object { -not $_.Ok } | ForEach-Object { $_.Name })
        if ($mutantResult.Problems.Count -ne 0) { $lockMutantProblem = 'the changed table breaks the guard: ' + ($mutantResult.Problems -join '; ') }
        elseif ($red.Count -ne 1 -or $red[0] -cne 'dead') { $lockMutantProblem = "red rows: [$($red -join ', ')], expected exactly [dead]" }
    }
    catch { $lockMutantProblem = $_.Exception.Message }
    Report -Name 'foreground-lock-table-mutation-is-red' -Ok ($lockMutantProblem -eq '') -Detail $lockMutantProblem
    # The reader looks at the variable of the process itself: no parameter carries it. The sleeper (a live process that is not this one) is the pid the lock names.
    $envBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    $envReadDetail = ''
    try {
        & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow)
        Set-ForegroundLockEnvOwner -Value $sleeper.Id
        $withVariable = Get-ForegroundLockState -Path $lock -OwnerPid 0
        $waitReason = Wait-ForegroundLock -LockPath $lock -LockWaitMinutes 0
        $envOwner = Get-ForegroundLockEnvOwner
        Set-ForegroundLockEnvOwner -Value $null
        $withoutVariable = Get-ForegroundLockState -Path $lock -OwnerPid 0
        $envReadDetail = "with the variable '$withVariable' (owner $envOwner, wait '$waitReason'), without it '$withoutVariable'"
        $envReadOk = ($withVariable -ceq 'own' -and $waitReason -eq '' -and $envOwner -eq $sleeper.Id -and $withoutVariable -ceq 'held')
    }
    catch { $envReadOk = $false; $envReadDetail = $_.Exception.Message }
    finally { Set-ForegroundLockEnvOwner -Value $envBefore }
    Report -Name 'foreground-lock-env-read' -Ok $envReadOk -Detail $envReadDetail
    # --- The idle check (ticket 6.10, AD-21): Get-IdleVerdict on plain facts and a plain config, one case per row of the matrix of the plan. ---
    # No row reads Win32, a process or the real foreground.lock: the facts come from the table, the lock path of `idle-facts-reader` is in $temp (guard 5.10).
    $noPad = @(@(-1, -1, -1), @(-1, -1, -1), @(-1, -1, -1), @(-1, -1, -1))
    $idleConfig = [pscustomobject]@{ InputIdleMinutes = 30; Process = 'list'; Processes = [string[]]@('MediaStation', 'Moonlight'); StreamHost = [pscustomobject]@{ Process = 'sunshine'; Session = 'udp-bound'; UdpPorts = [int[]]@(47998, 47999, 48000) } }
    $idleConfigBusy = [pscustomobject]@{ InputIdleMinutes = 30; Process = 'busy'; Processes = [string[]]@(); StreamHost = $null }
    $idleConfigHostListed = [pscustomobject]@{ InputIdleMinutes = 30; Process = 'list'; Processes = [string[]]@('MediaStation', 'sunshine'); StreamHost = $idleConfig.StreamHost }
    # Configs that did not come from Read-IdleMachineConfig (independent review of 6.10): a value outside the table is busy, never idle and never an exception.
    $idleConfigOther = @{
        'unknown' = [pscustomobject]@{ InputIdleMinutes = 30; Process = 'Busy'; Processes = [string[]]@('MediaStation'); StreamHost = $null }
        'names-bad' = [pscustomobject]@{ InputIdleMinutes = 30; Process = 'list'; Processes = 5; StreamHost = $null }
        'bad-minutes' = [pscustomobject]@{ InputIdleMinutes = 'abc'; Process = 'list'; Processes = [string[]]@('MediaStation'); StreamHost = $null }
    }
    $idleFactsOf = {
        param([hashtable]$Patch, [string[]]$Drop)
        $facts = @{ InputIdleS = 3600; NotificationState = 5; XInput = $noPad; DisplayRequired = $false; Processes = [string[]]@('explorer', 'chrome'); StreamSession = $null; LockState = 'free' }
        if ($null -ne $Patch) { foreach ($key in @($Patch.Keys)) { $facts[$key] = $Patch[$key] } }
        foreach ($key in @($Drop)) { if ($key) { $facts.Remove($key) } }
        return $facts
    }
    $idleText = { param($Value) if ($null -eq $Value) { '<null>' } else { (@($Value) | ForEach-Object { [string]$_ }) -join ',' } }
    $idleRows = [ordered]@{
        'all-idle' = @{ want = 'idle'; reasons = ''; xin = 'none,none,none,none'; proc = '<null>' }
        'input-below-threshold-busy' = @{ patch = @{ InputIdleS = 1799 }; want = 'busy'; reasons = 'input' }
        'input-at-threshold-idle' = @{ patch = @{ InputIdleS = 1800 }; want = 'idle'; reasons = '' }
        'input-unreadable-busy' = @{ patch = @{ InputIdleS = $null }; want = 'busy'; reasons = 'input:unreadable'; alsoDrop = $true }
        'input-threshold-parameter' = @{ patch = @{ InputIdleS = 150 }; threshold = 120; want = 'idle'; reasons = ''; alsoBelow = $true; alsoNoThreshold = $true }
        'notification-5-idle' = @{ patch = @{ NotificationState = 5 }; want = 'idle'; reasons = '' }
        'notification-6-idle' = @{ patch = @{ NotificationState = 6 }; want = 'idle'; reasons = '' }
        'notification-2-busy' = @{ patch = @{ NotificationState = 2 }; want = 'busy'; reasons = 'notification' }
        'notification-3-busy' = @{ patch = @{ NotificationState = 3 }; want = 'busy'; reasons = 'notification' }
        'notification-4-busy' = @{ patch = @{ NotificationState = 4 }; want = 'busy'; reasons = 'notification' }
        'notification-7-busy' = @{ patch = @{ NotificationState = 7 }; want = 'busy'; reasons = 'notification' }
        'notification-1-locked' = @{ patch = @{ NotificationState = 1 }; want = 'locked'; reasons = 'notification:locked' }
        'notification-unknown-busy' = @{ patch = @{ NotificationState = 8 }; want = 'busy'; reasons = 'notification:unreadable'; alsoZero = $true }
        'notification-unreadable-busy' = @{ patch = @{ NotificationState = $null }; want = 'busy'; reasons = 'notification:unreadable' }
        'xinput-no-pad-idle' = @{ patch = @{ XInput = $noPad }; want = 'idle'; reasons = ''; xin = 'none,none,none,none' }
        'xinput-same-packet-idle' = @{ patch = @{ XInput = @(@(7, 7, 7), @(-1, -1, -1), @(-1, -1, -1), @(-1, -1, -1)) }; want = 'idle'; reasons = ''; xin = 'idle,none,none,none' }
        'xinput-packet-changed-busy' = @{ patch = @{ XInput = @(@(7, 8, 8), @(-1, -1, -1), @(-1, -1, -1), @(-1, -1, -1)) }; want = 'busy'; reasons = 'xinput'; xin = 'changed,none,none,none' }
        'xinput-pad-connected-in-window-busy' = @{ patch = @{ XInput = @(@(-1, -1, -1), @(-1, -1, -1), @(-1, -1, 5), @(-1, -1, -1)) }; want = 'busy'; reasons = 'xinput'; xin = 'none,none,changed,none' }
        'xinput-slot-unreadable-busy' = @{ patch = @{ XInput = @(@(-1, -1), $null, @(-1, -1), @(-1, -1)) }; want = 'busy'; reasons = 'xinput:unreadable'; xin = 'none,unreadable,none,none' }
        'xinput-unreadable-busy' = @{ patch = @{ XInput = $null }; want = 'busy'; reasons = 'xinput:unreadable'; xin = '<null>' }
        'xinput-three-slots-busy' = @{ patch = @{ XInput = @(@(-1, -1), @(-1, -1), @(-1, -1)) }; want = 'busy'; reasons = 'xinput:unreadable'; xin = '<null>' }
        'display-required-off-idle' = @{ patch = @{ DisplayRequired = $false }; want = 'idle'; reasons = '' }
        'display-required-on-busy' = @{ patch = @{ DisplayRequired = $true }; want = 'busy'; reasons = 'display-required' }
        'display-required-unreadable-busy' = @{ patch = @{ DisplayRequired = $null }; want = 'busy'; reasons = 'display-required:unreadable' }
        'process-none-idle' = @{ patch = @{ Processes = [string[]]@('explorer') }; want = 'idle'; reasons = ''; proc = '<null>' }
        'process-listed-busy' = @{ patch = @{ Processes = [string[]]@('mediastation', 'explorer') }; want = 'busy'; reasons = 'process'; proc = 'MediaStation' }
        'process-unlisted-idle' = @{ patch = @{ Processes = [string[]]@('notepad', 'MediaStation.Tools') }; want = 'idle'; reasons = ''; proc = '<null>' }
        'process-unreadable-busy' = @{ patch = @{ Processes = $null }; want = 'busy'; reasons = 'process:unreadable' }
        'process-stream-host-no-session-idle' = @{ patch = @{ Processes = [string[]]@('sunshine', 'explorer'); StreamSession = $false }; want = 'idle'; reasons = ''; proc = '<null>' }
        'process-stream-host-session-busy' = @{ patch = @{ Processes = [string[]]@('sunshine', 'explorer'); StreamSession = $true }; want = 'busy'; reasons = 'process'; proc = 'sunshine' }
        'process-stream-host-session-unreadable-busy' = @{ patch = @{ Processes = [string[]]@('sunshine', 'explorer'); StreamSession = $null }; want = 'busy'; reasons = 'process:unreadable' }
        'process-no-stream-host-session-unreadable-idle' = @{ patch = @{ Processes = [string[]]@('explorer'); StreamSession = $null }; want = 'idle'; reasons = '' }
        'process-config-busy' = @{ config = 'busy'; patch = @{ Processes = [string[]]@('explorer') }; want = 'busy'; reasons = 'process:config' }
        'lock-free-idle' = @{ patch = @{ LockState = 'free' }; want = 'idle'; reasons = '' }
        'lock-dead-idle' = @{ patch = @{ LockState = 'dead' }; want = 'idle'; reasons = '' }
        'lock-held-busy' = @{ patch = @{ LockState = 'held' }; want = 'busy'; reasons = 'lock' }
        'lock-own-busy' = @{ patch = @{ LockState = 'own' }; want = 'busy'; reasons = 'lock' }
        'lock-unreadable-busy' = @{ patch = @{ LockState = $null }; want = 'busy'; reasons = 'lock:unreadable'; alsoUnknown = $true }
        'lock-skipped-between-items' = @{ patch = @{ LockState = 'held' }; between = $true; want = 'idle'; reasons = ''; alsoNull = $true }
        'no-config-busy' = @{ config = 'none'; want = 'busy'; reasons = 'config' }
        'locked-beats-busy' = @{ patch = @{ NotificationState = 1; DisplayRequired = $true }; want = 'locked'; reasons = 'notification:locked,display-required' }
        'reasons-order' = @{ patch = @{ InputIdleS = 10; XInput = @(@(7, 8), @(-1, -1), @(-1, -1), @(-1, -1)); LockState = 'held' }; want = 'busy'; reasons = 'input,xinput,lock'; alsoAllSix = $true }
        'facts-as-object' = @{ asObject = $true; want = 'idle'; reasons = '' }
        'facts-missing-all-busy' = @{ drop = @('InputIdleS', 'NotificationState', 'XInput', 'DisplayRequired', 'Processes', 'StreamSession', 'LockState'); want = 'busy'; reasons = 'input:unreadable,notification:unreadable,xinput:unreadable,display-required:unreadable,process:unreadable,lock:unreadable'; xin = '<null>'; proc = '<null>' }
        'facts-null-busy' = @{ nullFacts = $true; want = 'busy'; reasons = 'input:unreadable,notification:unreadable,xinput:unreadable,display-required:unreadable,process:unreadable,lock:unreadable'; xin = '<null>'; proc = '<null>' }
        'process-host-listed-once' = @{ config = 'host-listed'; patch = @{ Processes = [string[]]@('sunshine'); StreamSession = $true }; want = 'busy'; reasons = 'process'; proc = 'sunshine' }
        'process-config-unknown-busy' = @{ config = 'unknown'; patch = @{ Processes = [string[]]@('explorer') }; want = 'busy'; reasons = 'process:unreadable' }
        'process-config-names-not-list-busy' = @{ config = 'names-bad'; patch = @{ Processes = [string[]]@('explorer') }; want = 'busy'; reasons = 'process:unreadable' }
        'input-config-minutes-not-number-busy' = @{ config = 'bad-minutes'; want = 'busy'; reasons = 'input:unreadable' }
        'facts-as-object-one-process' = @{ asObject = $true; patch = @{ Processes = [string[]]@('MediaStation') }; want = 'busy'; reasons = 'process'; proc = 'MediaStation' }
    }
    $idleProblemsOf = {
        param($Verdict, [hashtable]$Row)
        $problems = New-Object System.Collections.Generic.List[string]
        $wantIdle = $Row.want -ceq 'idle'
        $wantResult = if ($Row.want -ceq 'locked') { 'could-not-run' } elseif ($wantIdle) { 'idle' } else { 'busy' }
        $wantReason = if ($Row.want -ceq 'locked') { 'locked' } elseif ($wantIdle) { '' } else { 'busy' }
        if ($null -eq $Verdict) { return @('no verdict') }
        if ($Verdict.idle -isnot [bool] -or $Verdict.idle -ne $wantIdle) { $problems.Add("idle $($Verdict.idle), expected $wantIdle") }
        if ($Verdict.result -cne $wantResult) { $problems.Add("result '$($Verdict.result)', expected '$wantResult'") }
        if ($Verdict.reason -cne $wantReason) { $problems.Add("reason '$($Verdict.reason)', expected '$wantReason'") }
        $gotReasons = (@($Verdict.reasons) -join ',')
        if ($gotReasons -cne $Row.reasons) { $problems.Add("reasons '$gotReasons', expected '$($Row.reasons)'") }
        if ($Row.ContainsKey('xin') -and (& $idleText $Verdict.xinput) -cne $Row.xin) { $problems.Add("xinput '$(& $idleText $Verdict.xinput)', expected '$($Row.xin)'") }
        if ($Row.ContainsKey('proc') -and (& $idleText $Verdict.processes) -cne $Row.proc) { $problems.Add("processes '$(& $idleText $Verdict.processes)', expected '$($Row.proc)'") }
        return $problems.ToArray()
    }
    foreach ($name in $idleRows.Keys) {
        $row = $idleRows[$name]
        $config = $idleConfig
        if ($row.ContainsKey('config') -and $row.config -ceq 'busy') { $config = $idleConfigBusy }
        if ($row.ContainsKey('config') -and $row.config -ceq 'host-listed') { $config = $idleConfigHostListed }
        if ($row.ContainsKey('config') -and $row.config -ceq 'none') { $config = $null }
        if ($row.ContainsKey('config') -and $idleConfigOther.ContainsKey([string]$row.config)) { $config = $idleConfigOther[[string]$row.config] }
        $patch = if ($row.ContainsKey('patch')) { $row.patch } else { @{} }
        $variants = New-Object System.Collections.Generic.List[object]
        $variants.Add(@{ patch = $patch; drop = $(if ($row.ContainsKey('drop')) { $row.drop } else { @() }); row = $row; label = '' })
        # The same branch from a second input: a missing key for a $null fact, 0 beside 8, an unknown lock word, the lock fact $null between items, the parameter below the threshold, all six busy.
        if ($row.ContainsKey('alsoDrop')) { $variants.Add(@{ patch = @{}; drop = @('InputIdleS'); row = $row; label = ' (key missing)' }) }
        if ($row.ContainsKey('alsoZero')) { $variants.Add(@{ patch = @{ NotificationState = 0 }; drop = @(); row = $row; label = ' (0)' }) }
        if ($row.ContainsKey('alsoUnknown')) { $variants.Add(@{ patch = @{ LockState = 'weird' }; drop = @(); row = $row; label = ' (unknown word)' }) }
        if ($row.ContainsKey('alsoNull')) { $variants.Add(@{ patch = @{ LockState = $null }; drop = @(); row = $row; label = ' (null)' }) }
        if ($row.ContainsKey('alsoNoThreshold')) { $variants.Add(@{ patch = @{ InputIdleS = 150 }; drop = @(); row = @{ threshold = 0; want = 'busy'; reasons = 'input:unreadable' }; label = ' (parameter 0)' }) }
        if ($row.ContainsKey('alsoBelow')) { $variants.Add(@{ patch = @{ InputIdleS = 100 }; drop = @(); row = @{ threshold = 120; want = 'busy'; reasons = 'input' }; label = ' (below the parameter)' }) }
        if ($row.ContainsKey('alsoAllSix')) {
            $variants.Add(@{ patch = @{ InputIdleS = 10; NotificationState = 2; XInput = @(@(7, 8), @(-1, -1), @(-1, -1), @(-1, -1)); DisplayRequired = $true; Processes = [string[]]@('MediaStation'); LockState = 'own' }; drop = @(); row = @{ want = 'busy'; reasons = 'input,notification,xinput,display-required,process,lock' }; label = ' (all six)' })
        }
        $allProblems = New-Object System.Collections.Generic.List[string]
        foreach ($variant in $variants) {
            $facts = & $idleFactsOf $variant.patch $variant.drop
            if ($row.ContainsKey('asObject')) { $facts = [pscustomobject]$facts }
            if ($row.ContainsKey('nullFacts')) { $facts = $null }
            $verdictArgs = @{ Facts = $facts; Config = $config }
            if ($variant.row.ContainsKey('threshold')) { $verdictArgs.InputThresholdS = [int]$variant.row.threshold }
            if ($row.ContainsKey('between') -and $row.between) { $verdictArgs.BetweenItems = $true }
            $verdict = $null
            $verdictError = ''
            try { $verdict = Get-IdleVerdict @verdictArgs } catch { $verdictError = $_.Exception.Message }
            foreach ($problem in @(& $idleProblemsOf $verdict $variant.row)) { $allProblems.Add("$problem$($variant.label)") }
            if ($verdictError) { $allProblems.Add("threw: $verdictError") }
        }
        Report -Name "idle-verdict-$name" -Ok ($allProblems.Count -eq 0) -Detail ($allProblems -join '; ')
    }
    # The fields: the object has the nine fields of the plan in their order, and a round trip through JSON keeps them (the live run writes the verdict into run.jsonl, entry 11).
    $fieldVerdict = Get-IdleVerdict -Facts (& $idleFactsOf @{ InputIdleS = 10; XInput = @(@(7, 8), @(-1, -1), @(-1, -1), @(-1, -1)); Processes = [string[]]@('MediaStation') } @()) -Config $idleConfig
    $fieldNames = @($fieldVerdict.PSObject.Properties | ForEach-Object { $_.Name }) -join ','
    $fieldBack = $fieldVerdict | ConvertTo-Json -Depth 4 | ConvertFrom-Json
    $fieldBackNames = @($fieldBack.PSObject.Properties | ForEach-Object { $_.Name }) -join ','
    $fieldIdle = Get-IdleVerdict -Facts (& $idleFactsOf @{} @()) -Config $idleConfig
    $fieldIdleBack = $fieldIdle | ConvertTo-Json -Depth 4 | ConvertFrom-Json
    Report -Name 'idle-verdict-fields' -Ok ($fieldNames -ceq 'idle,result,reason,reasons,inputIdleS,notificationState,xinput,displayRequired,processes' -and $fieldBackNames -ceq $fieldNames -and (@($fieldBack.reasons) -join ',') -ceq 'input,xinput,process' -and (@($fieldBack.xinput) -join ',') -ceq 'changed,none,none,none' -and (@($fieldBack.processes) -join ',') -ceq 'MediaStation' -and $fieldBack.inputIdleS -eq 10 -and $fieldBack.notificationState -eq 5 -and $fieldBack.displayRequired -eq $false -and $fieldIdleBack.idle -eq $true -and @($fieldIdleBack.reasons).Count -eq 0) -Detail "fields [$fieldNames], after JSON [$fieldBackNames], reasons [$(@($fieldBack.reasons) -join ',')], idle verdict [$($fieldIdleBack | ConvertTo-Json -Compress)]"
    # The config: the real file (the two sections of the plan), and the rules on short files in $temp.
    $realConfigPath = Join-Path $PSScriptRoot 'live-run.config.json'
    $realAlder = Read-IdleMachineConfig -Path $realConfigPath -ComputerName 'ALDER'
    $realLower = Read-IdleMachineConfig -Path $realConfigPath -ComputerName 'alder'
    $realMediaStation = Read-IdleMachineConfig -Path $realConfigPath -ComputerName 'MEDIASTATION'
    $realOther = Read-IdleMachineConfig -Path $realConfigPath -ComputerName 'NO-SUCH-PC'
    $realDefault = Read-IdleMachineConfig -ComputerName 'ALDER'
    $realProblems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $realAlder -or $realAlder.InputIdleMinutes -ne 30 -or $realAlder.Process -cne 'list' -or (@($realAlder.Processes) -join ',') -cne 'MediaStation,Moonlight') { $realProblems.Add('ALDER section') }
    if ($null -eq $realAlder -or $null -eq $realAlder.StreamHost -or $realAlder.StreamHost.Process -cne 'sunshine' -or $realAlder.StreamHost.Session -cne 'udp-bound' -or (@($realAlder.StreamHost.UdpPorts) -join ',') -cne '47998,47999,48000') { $realProblems.Add('ALDER streamHost') }
    if ($null -eq $realLower -or (ConvertTo-Json -InputObject $realLower -Depth 4 -Compress) -cne (ConvertTo-Json -InputObject $realAlder -Depth 4 -Compress)) { $realProblems.Add('alder in lower case is another section') }
    if ($null -eq $realMediaStation -or $realMediaStation.InputIdleMinutes -ne 30 -or $realMediaStation.Process -cne 'busy' -or $null -ne $realMediaStation.StreamHost -or @($realMediaStation.Processes).Count -ne 0) { $realProblems.Add('MEDIASTATION section') }
    if ($null -ne $realOther) { $realProblems.Add('a machine that is not in the file gives a section') }
    if ($null -eq $realDefault -or (ConvertTo-Json -InputObject $realDefault -Depth 4 -Compress) -cne (ConvertTo-Json -InputObject $realAlder -Depth 4 -Compress)) { $realProblems.Add('the default path is not tools/live-run.config.json') }
    Report -Name 'idle-config-real-file' -Ok ($realProblems.Count -eq 0) -Detail ($realProblems -join '; ')
    $idleConfigDir = Join-Path $temp 'idle-config'
    [void](New-Item -ItemType Directory -Path $idleConfigDir -Force)
    $goodConfigText = '{"schemaVersion":1,"machines":{"T-1":{"inputIdleMinutes":30,"process":"list","processes":["A"],"streamHost":{"process":"h","session":"udp-bound","udpPorts":[1,2]}}}}'
    $ruleFiles = [ordered]@{
        'schema-2' = $goodConfigText.Replace('"schemaVersion":1', '"schemaVersion":2')
        'no-schema' = $goodConfigText.Replace('"schemaVersion":1,', '')
        'minutes-zero' = $goodConfigText.Replace('"inputIdleMinutes":30', '"inputIdleMinutes":0')
        'minutes-negative' = $goodConfigText.Replace('"inputIdleMinutes":30', '"inputIdleMinutes":-5')
        'minutes-fraction' = $goodConfigText.Replace('"inputIdleMinutes":30', '"inputIdleMinutes":1.5')
        'minutes-too-big' = $goodConfigText.Replace('"inputIdleMinutes":30', '"inputIdleMinutes":3000000000')
        'minutes-text' = $goodConfigText.Replace('"inputIdleMinutes":30', '"inputIdleMinutes":"30"')
        'minutes-missing' = $goodConfigText.Replace('"inputIdleMinutes":30,', '')
        'process-maybe' = $goodConfigText.Replace('"process":"list"', '"process":"maybe"')
        'process-missing' = $goodConfigText.Replace('"process":"list",', '')
        'processes-not-names' = $goodConfigText.Replace('"processes":["A"]', '"processes":[1]')
        'processes-exe' = $goodConfigText.Replace('"processes":["A"]', '"processes":["A.exe"]')
        'processes-wildcard' = $goodConfigText.Replace('"processes":["A"]', '"processes":["A*"]')
        'host-exe' = $goodConfigText.Replace('"process":"h"', '"process":"h.EXE"')
        'host-wildcard' = $goodConfigText.Replace('"process":"h"', '"process":"?"')
        'processes-bracket' = $goodConfigText.Replace('"processes":["A"]', '"processes":["[A]"]')
        'host-bracket' = $goodConfigText.Replace('"process":"h"', '"process":"h[1]"')
        'session-other' = $goodConfigText.Replace('"session":"udp-bound"', '"session":"tcp"')
        'ports-empty' = $goodConfigText.Replace('"udpPorts":[1,2]', '"udpPorts":[]')
        'port-too-big' = $goodConfigText.Replace('"udpPorts":[1,2]', '"udpPorts":[70000]')
        'not-json' = 'schemaVersion 1'
    }
    $ruleProblems = New-Object System.Collections.Generic.List[string]
    foreach ($ruleName in $ruleFiles.Keys) {
        $ruleFile = Join-Path $idleConfigDir "$ruleName.json"
        [System.IO.File]::WriteAllText($ruleFile, [string]$ruleFiles[$ruleName], (New-Object System.Text.UTF8Encoding $false))
        $ruleGot = $null
        $ruleError = ''
        try { $ruleGot = Read-IdleMachineConfig -Path $ruleFile -ComputerName 'T-1' } catch { $ruleError = $_.Exception.Message }
        if (-not $ruleError.StartsWith('Read-IdleMachineConfig:', [System.StringComparison]::Ordinal)) { $ruleProblems.Add("$ruleName gave [$ruleError]") }
    }
    $goodFile = Join-Path $idleConfigDir 'good.json'
    [System.IO.File]::WriteAllText($goodFile, $goodConfigText, (New-Object System.Text.UTF8Encoding $false))
    $goodGot = Read-IdleMachineConfig -Path $goodFile -ComputerName 't-1'
    if ($null -eq $goodGot -or $goodGot.InputIdleMinutes -ne 30 -or $goodGot.Process -cne 'list' -or $goodGot.StreamHost.Process -cne 'h') { $ruleProblems.Add('a good file is not read') }
    $noMachinesFile = Join-Path $idleConfigDir 'no-machines.json'
    [System.IO.File]::WriteAllText($noMachinesFile, '{"schemaVersion":1}', (New-Object System.Text.UTF8Encoding $false))
    if ($null -ne (Read-IdleMachineConfig -Path $noMachinesFile -ComputerName 'T-1')) { $ruleProblems.Add('a file with no machines gives a section') }
    $missingError = ''
    try { [void](Read-IdleMachineConfig -Path (Join-Path $idleConfigDir 'no-such-file.json') -ComputerName 'T-1') } catch { $missingError = $_.Exception.Message }
    if (-not $missingError.StartsWith('Read-IdleMachineConfig:', [System.StringComparison]::Ordinal)) { $ruleProblems.Add("a missing file gave [$missingError]") }
    Report -Name 'idle-config-rules' -Ok ($ruleProblems.Count -eq 0) -Detail ($ruleProblems -join '; ')
    # The reader on this machine (no admin right, no write): each field has its type or is $null, nothing throws, foreground.lock is only read (the path is in $temp).
    $idleLockPath = Join-Path $temp 'idle-facts-reader.lock'
    $readFacts = $null
    $readError = ''
    try { $readFacts = Get-IdleFacts -Config $realAlder -XInputWindowS 1 -LockPath $idleLockPath } catch { $readError = $_.Exception.Message }
    $readProblems = New-Object System.Collections.Generic.List[string]
    if ($readError) { $readProblems.Add("threw: $readError") }
    if ($null -ne $readFacts) {
        if ($null -ne $readFacts.InputIdleS -and ($readFacts.InputIdleS -isnot [int] -or $readFacts.InputIdleS -lt 0)) { $readProblems.Add("InputIdleS $($readFacts.InputIdleS)") }
        if ($null -ne $readFacts.NotificationState -and $readFacts.NotificationState -isnot [int]) { $readProblems.Add("NotificationState $($readFacts.NotificationState)") }
        if ($readFacts.DisplayRequired -isnot [bool]) { $readProblems.Add("DisplayRequired is not a bool: [$($readFacts.DisplayRequired)]") }
        if ($readFacts.Processes -isnot [string[]] -or @($readFacts.Processes).Count -eq 0) { $readProblems.Add('Processes is not a list of names') }
        # A session with a desktop gives these two; a service session may not, so they are only required when the session is interactive.
        if ([Environment]::UserInteractive -and ($readFacts.InputIdleS -isnot [int] -or $readFacts.NotificationState -isnot [int])) { $readProblems.Add("InputIdleS [$($readFacts.InputIdleS)] and NotificationState [$($readFacts.NotificationState)] are not read in an interactive session") }
        if ($null -ne $readFacts.StreamSession -and $readFacts.StreamSession -isnot [bool]) { $readProblems.Add("StreamSession [$($readFacts.StreamSession)]") }
        if ($readFacts.LockState -cne 'free') { $readProblems.Add("LockState [$($readFacts.LockState)] for a path that does not exist") }
        if ($null -ne $readFacts.InputIdleS -and $readFacts.InputReadAt -isnot [DateTimeOffset]) { $readProblems.Add("InputReadAt [$($readFacts.InputReadAt)] is not a DateTimeOffset beside InputIdleS") }
        # xinput1_4.dll is part of Windows 10 and 11: a $null XInput here is a broken read, not a missing pad (independent review of 6.10).
        if ($null -eq $readFacts.XInput) { $readProblems.Add('XInput is $null') }
        else {
            if ($readFacts.XInput -isnot [System.Collections.IList] -or $readFacts.XInput.Count -ne 4) { $readProblems.Add('XInput is not 4 slots') }
            else {
                # No slot is $null: "no pad" (error 1167) is -1, and only another error code gives $null.
                foreach ($slotList in $readFacts.XInput) {
                    if ($null -eq $slotList -or @($slotList).Count -lt 2 -or @($slotList | Where-Object { $_ -isnot [long] -and $_ -isnot [int] }).Count -gt 0) { $readProblems.Add("an XInput slot [$(@($slotList) -join ',')]") }
                }
            }
        }
        $readVerdict = $null
        try { $readVerdict = Get-IdleVerdict -Facts $readFacts -Config $realAlder } catch { $readProblems.Add("the verdict of the read facts threw: $($_.Exception.Message)") }
        if ($null -ne $readVerdict -and $readVerdict.idle -isnot [bool]) { $readProblems.Add('the verdict of the read facts has no bool idle') }
        # The producer and the consumer together: no signal of the real facts is unreadable. input and notification may be unreadable only outside an interactive session.
        if ($null -ne $readVerdict) {
            $readUnreadable = @($readVerdict.reasons | Where-Object { $_ -like '*:unreadable' -and ([Environment]::UserInteractive -or ($_ -cne 'input:unreadable' -and $_ -cne 'notification:unreadable')) })
            if ($readUnreadable.Count -gt 0) { $readProblems.Add("the verdict of the read facts has unreadable signals: $($readUnreadable -join ',')") }
        }
        $readNoConfig = $null
        try { $readNoConfig = Get-IdleFacts -XInputWindowS 1 -LockPath $idleLockPath } catch { $readProblems.Add("with no config: $($_.Exception.Message)") }
        if ($null -ne $readNoConfig -and $null -ne $readNoConfig.StreamSession) { $readProblems.Add('StreamSession is not $null with no streamHost') }
    }
    else { $readProblems.Add('no facts') }
    if (Test-Path -LiteralPath $idleLockPath) { $readProblems.Add('the reader created the lock file') }
    Report -Name 'idle-facts-reader' -Ok ($readProblems.Count -eq 0) -Detail ($readProblems -join '; ')
    # The order of the reads (independent review of 6.10): InputIdleS is read after the pad window. With no input during the call, InputIdleS is then at least the idle time before the call
    # plus the window (2 s, less 0.5 s of slack); a read before the window gives about the idle time before the call. Input during the call (a person at ALDER) makes the case inconclusive, not red.
    $orderBefore = [MediaStationChecks.IdleNative]::InputIdleMs()
    $orderFacts = Get-IdleFacts -XInputWindowS 2 -LockPath $idleLockPath
    $orderAfter = [MediaStationChecks.IdleNative]::InputIdleMs()
    if ($orderBefore -lt 0 -or $orderAfter -lt 0 -or $null -eq $orderFacts.InputIdleS) {
        Report -Name 'idle-facts-reads-after-window' -Ok (-not [Environment]::UserInteractive) -Detail "no input time in this session (before $orderBefore, after $orderAfter, fact [$($orderFacts.InputIdleS)])"
    }
    elseif ($orderAfter -lt $orderBefore) {
        Report -Name 'idle-facts-reads-after-window' -Ok $true -Detail "inconclusive: input during the call (before $orderBefore ms, after $orderAfter ms)"
    }
    else {
        Report -Name 'idle-facts-reads-after-window' -Ok ([long]$orderFacts.InputIdleS * 1000 + 999 -ge $orderBefore + 1500) -Detail "InputIdleS $($orderFacts.InputIdleS) s, idle before the call $orderBefore ms"
    }
    # The stream session (AD-21): the host process owns a UDP endpoint on a configured port. This process plays the host and binds a socket of its own; a child of the same program owns no endpoint,
    # which is the mix that made Get-NetUDPEndpoint fail for the whole list of pids (CmdletizationQuery_NotFound). The 1 s of the pad window is cut to 10 ms steps.
    # Both sockets are on 127.0.0.1: a bind on all interfaces can show the firewall dialog, a window (independent review of 6.10).
    $sessionClient = New-Object System.Net.Sockets.UdpClient (New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Loopback), 0)
    $sessionSpare = New-Object System.Net.Sockets.UdpClient (New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Loopback), 0)
    $sessionPort = ([System.Net.IPEndPoint]$sessionClient.Client.LocalEndPoint).Port
    $sparePort = ([System.Net.IPEndPoint]$sessionSpare.Client.LocalEndPoint).Port
    $sessionSpare.Close()
    $sessionChild = $null
    try {
        $sessionProgram = (Get-Process -Id $PID).Path
        $childInfo = New-Object System.Diagnostics.ProcessStartInfo $sessionProgram, '-NoProfile -Command Start-Sleep -Seconds 120'
        $childInfo.CreateNoWindow = $true
        $childInfo.UseShellExecute = $false
        # Its own output pipes: the child must not hold the gate's stdout open if this script stops early (ticket 4.25).
        $childInfo.RedirectStandardOutput = $true
        $childInfo.RedirectStandardError = $true
        $sessionChild = [System.Diagnostics.Process]::Start($childInfo)
        Start-Sleep -Milliseconds 300
        $sessionHost = (Get-Process -Id $PID).ProcessName
        $sessionOf = { param([string]$Name, [int[]]$Ports) (Get-IdleFacts -Config ([pscustomobject]@{ StreamHost = [pscustomobject]@{ Process = $Name; Session = 'udp-bound'; UdpPorts = $Ports } }) -XInputWindowS 0 -XInputIntervalMs 10 -LockPath $idleLockPath).StreamSession }
        $sessionProblems = New-Object System.Collections.Generic.List[string]
        # The ping row is "the host runs and each of its pids owns no endpoint" only while $sleeper (the live lock owner above, a ping.exe) runs.
        if ($null -eq $sleeper -or $sleeper.HasExited) { $sessionProblems.Add('the ping sleeper does not run, so the ping row is not a running host with no endpoint') }
        $sessionGot = [ordered]@{
            'host with the port, beside a process with no endpoint' = (& $sessionOf $sessionHost @($sessionPort))
            'host with another port' = (& $sessionOf $sessionHost @($sparePort))
            'host with the port among others' = (& $sessionOf $sessionHost @($sparePort, $sessionPort))
            'process with no UDP endpoint' = (& $sessionOf 'ping' @($sessionPort))
            'no such process' = (& $sessionOf 'no-such-process-6-10' @($sessionPort))
        }
        $sessionWant = @($true, $false, $true, $false, $false)
        # An error of the UDP read other than CmdletizationQuery_NotFound is no answer: StreamSession is $null (process:unreadable), never $false (independent review of 6.10).
        # A global function wins over the cmdlet in the lookup of the module, so it stands in for Get-NetUDPEndpoint here.
        $udpFailures = [ordered]@{
            'the UDP cmdlet is missing' = { throw (New-Object System.Management.Automation.CommandNotFoundException 'Get-NetUDPEndpoint stand-in: no such command') }
            'the UDP read is refused' = { throw (New-Object System.UnauthorizedAccessException 'Get-NetUDPEndpoint stand-in: access denied') }
        }
        foreach ($udpFailure in $udpFailures.Keys) {
            try {
                Set-Item -Path Function:\global:Get-NetUDPEndpoint -Value $udpFailures[$udpFailure]
                $udpGot = & $sessionOf $sessionHost @($sessionPort)
                if ($null -ne $udpGot) { $sessionProblems.Add("$udpFailure gave [$udpGot], expected `$null") }
            }
            finally { Remove-Item -Path Function:\global:Get-NetUDPEndpoint -ErrorAction SilentlyContinue }
        }
        $sessionIndex = 0
        foreach ($sessionKey in $sessionGot.Keys) {
            if ($sessionGot[$sessionKey] -isnot [bool] -or $sessionGot[$sessionKey] -ne $sessionWant[$sessionIndex]) { $sessionProblems.Add("$sessionKey gave [$($sessionGot[$sessionKey])], expected $($sessionWant[$sessionIndex])") }
            $sessionIndex++
        }
        Report -Name 'idle-facts-stream-session' -Ok ($sessionProblems.Count -eq 0) -Detail ($sessionProblems -join '; ')
    }
    finally {
        $sessionClient.Close()
        if ($null -ne $sessionChild) { try { $sessionChild.Kill() } catch { } }
    }
    # Set-ChecksPSModulePath (DW-182): the process value becomes the Machine and User values, in that order, and an empty
    # one is left out; the value this run started with comes back after the case.
    $pathBefore = $env:PSModulePath
    try {
        $env:PSModulePath = 'C:\only-pwsh-modules'
        Set-ChecksPSModulePath
        $wantPath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
        Report -Name 'set-checks-psmodulepath' -Ok ($env:PSModulePath -ceq $wantPath -and $wantPath.Length -gt 0 -and $env:PSModulePath -notlike '*only-pwsh-modules*') -Detail "PSModulePath [$env:PSModulePath], expected [$wantPath]"
    }
    finally { $env:PSModulePath = $pathBefore }
    # pid 4 (System) has no readable StartTime for this user (DW-138): Win32_Process.CreationDate decides, the boot time.
    # An elevated session reads its StartTime, so the case would not reach that fallback there.
    $startUnreadable = try { $null -eq (Get-Process -Id 4).StartTime } catch { $true }
    if ($startUnreadable) {
        $boot = [DateTimeOffset](Get-CimInstance -ClassName Win32_OperatingSystem).LastBootUpTime
        & $lockOf 4 ([DateTimeOffset]::UtcNow)
        $systemHeld = & $state
        & $lockOf 4 ($boot.AddHours(-1))
        $systemReused = & $state
        Report -Name 'state-protected-pid' -Ok ($systemHeld -eq 'held' -and $systemReused -eq 'dead') -Detail "startedAt now: $systemHeld, before boot: $systemReused"
    }
    else {
        # Report prints a detail only on FAIL, so the reason also goes out as an info line.
        Report -Name 'state-protected-pid' -Ok $true -Detail 'not applicable: StartTime of pid 4 is readable (elevated)'
        Write-Host 'info: state-protected-pid not applicable: StartTime of pid 4 is readable (elevated)'
    }
    [System.IO.File]::WriteAllText($lock, '')
    Report -Name 'state-empty-new' -Ok ((& $state) -eq 'held') -Detail (& $state)
    (Get-Item -LiteralPath $lock).LastWriteTimeUtc = [DateTime]::UtcNow.AddMinutes(-1)
    Report -Name 'state-empty-old' -Ok ((& $state) -eq 'dead') -Detail (& $state)

    Set-CheckContext -LockPath $lock -LockWaitMinutes 240
    Remove-Item -LiteralPath $lock -Force
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    Report -Name 'wait-free' -Ok ($result.Count -eq 1 -and $result[0] -eq '') -Detail ($result -join '|')
    & $lockOf $deadPid ([DateTimeOffset]::UtcNow)
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    $text = (Get-HostText $out) -join '|'
    Report -Name 'wait-dead-pid' -Ok ($result[0] -eq '' -and $text -like "*foreground.lock names the dead pid $deadPid*") -Detail "$($result -join '|') / $text"
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow.AddHours(-1))
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    $text = (Get-HostText $out) -join '|'
    Report -Name 'wait-pid-reuse' -Ok ($result[0] -eq '' -and $text -like "*$($sleeper.Id)*started after the lock*") -Detail "$($result -join '|') / $text"
    [System.IO.File]::WriteAllText($lock, '')
    (Get-Item -LiteralPath $lock).LastWriteTimeUtc = [DateTime]::UtcNow.AddSeconds(-10)
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    Report -Name 'wait-empty-old' -Ok ($result[0] -eq '') -Detail ($result -join '|')
    & $lockOf $PID ([DateTimeOffset]::UtcNow)
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    Report -Name 'wait-own' -Ok ($result[0] -eq '' -and (Test-Path -LiteralPath $lock)) -Detail ($result -join '|')
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow)
    # Only the one key: LockPath stays from the call before.
    Set-CheckContext -LockWaitMinutes 0
    $started = [DateTimeOffset]::UtcNow
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    $text = (Get-HostText $out) -join '|'
    Report -Name 'wait-held' -Ok ($result[0] -eq 'foreground.lock still held after 0 minutes' -and $text -like '*held by the live run; waiting*' -and ([DateTimeOffset]::UtcNow - $started).TotalSeconds -lt 10) -Detail "$($result -join '|') / $text"
    $result = Wait-ForegroundLock -LockPath (Join-Path $temp 'absent.lock') -LockWaitMinutes 0 6>$null
    Report -Name 'wait-parameters' -Ok ($result -eq '') -Detail $result

    # --- Wait-For. ---

    $calls = 0
    $got = Wait-For -Seconds 0 -Condition { $script:calls++; $true }
    Report -Name 'wait-for-last-check' -Ok ($got -eq $true -and $calls -eq 1) -Detail "got $got after $calls call(s)"
    $out = @(Wait-For -Seconds 0.2 -Condition { $false } -What 'the thing' 6>&1)
    $value = @($out | Where-Object { $_ -is [bool] })
    Report -Name 'wait-for-timeout-what' -Ok ($value.Count -eq 1 -and $value[0] -eq $false -and ((Get-HostText $out) -join '|') -ceq 'timeout: the thing') -Detail ((Get-HostText $out) -join '|')
    $out = @(Wait-For -Seconds 0.2 -Condition { $false } 6>&1)
    Report -Name 'wait-for-timeout-silent' -Ok ((Get-HostText $out).Count -eq 0) -Detail ((Get-HostText $out) -join '|')
    # A condition sees the local variables of the function that called Wait-For, as with the copies before.
    function Test-CallerScope { $local = 'caller'; return (Wait-For -Seconds 1 -Condition { $local -eq 'caller' }) }
    Report -Name 'wait-for-caller-scope' -Ok (Test-CallerScope) -Detail 'the condition does not see the local variable of its caller'

    # --- Add-Jsonl. ---

    $jsonl = Join-Path $temp 'measurements.jsonl'
    $value = 'z' + [char]0x00F3 + [char]0x0142 + 'w'
    Add-Jsonl -Record ([ordered]@{ stage = 'one'; text = $value }) -Path $jsonl
    Set-CheckContext -EvidenceJsonl $jsonl
    Add-Jsonl -Record ([ordered]@{ stage = 'two'; nested = @{ list = @(1, 2) } })
    $bytes = [System.IO.File]::ReadAllBytes($jsonl)
    $noBom = -not ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    $rows = @([System.Text.Encoding]::UTF8.GetString($bytes) -split "`n" | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
    Report -Name 'add-jsonl' -Ok ($noBom -and $rows.Count -eq 2 -and $rows[0].text -ceq $value -and $rows[1].stage -ceq 'two' -and @($rows[1].nested.list).Count -eq 2) -Detail "noBom=$noBom rows=$($rows.Count)"

    # --- Note. ---

    $out = @(Note 'plain' 6>&1)
    Report -Name 'note' -Ok ((Get-HostText $out).Count -eq 1 -and (Get-HostText $out)[0] -cmatch '^\d{2}:\d{2}:\d{2}\.\d{3} plain$') -Detail ((Get-HostText $out) -join '|')
    $noteFile = Join-Path $temp 'note.log'
    Set-CheckContext -NoteFile $noteFile
    $out = @(Note ('with file ' + $value) 6>&1)
    $line = (Get-HostText $out)[0]
    $written = @(Get-Content -LiteralPath $noteFile -Encoding UTF8)
    # UTF-8 without BOM in both editions (DW-141).
    $bytes = [System.IO.File]::ReadAllBytes($noteFile)
    $noBom = -not ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    Report -Name 'note-file' -Ok ($noBom -and $written.Count -eq 1 -and $written[0] -ceq $line -and $line -cmatch ('^\d{2}:\d{2}:\d{2}\.\d{3} with file ' + $value + '$')) -Detail "noBom=$noBom $line / $($written -join '|')"
    Set-CheckContext -NoteFile ''
    [void](Note 'no file again' 6>$null)
    Report -Name 'note-file-off' -Ok (@(Get-Content -LiteralPath $noteFile -Encoding UTF8).Count -eq 1) -Detail 'the line went to the file after NoteFile was cleared'
    # A relative NoteFile is resolved against the PowerShell location, not the process directory (DW-141, as Add-Content did).
    $relativeName = 'note-relative-' + [Guid]::NewGuid().ToString('N') + '.log'
    Push-Location -LiteralPath $temp
    try { Set-CheckContext -NoteFile $relativeName; [void](Note 'relative' 6>$null) }
    finally { Set-CheckContext -NoteFile ''; Pop-Location }
    $inProcessDir = Join-Path ([Environment]::CurrentDirectory) $relativeName
    $relativeOk = (Test-Path -LiteralPath (Join-Path $temp $relativeName)) -and ($inProcessDir -eq (Join-Path $temp $relativeName) -or -not (Test-Path -LiteralPath $inProcessDir))
    if (Test-Path -LiteralPath $inProcessDir) { Remove-Item -LiteralPath $inProcessDir -Force -ErrorAction SilentlyContinue }
    Report -Name 'note-file-relative' -Ok $relativeOk -Detail "the line did not go to $relativeName under the PowerShell location"

    # --- Save-Evidence. ---

    $evidenceDir = Join-Path $temp 'evidence'
    [void](New-Item -ItemType Directory -Path $evidenceDir)
    $evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
    $found = New-Object System.Collections.Generic.List[string]
    Set-CheckContext -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -OnProblem { param($Message) $found.Add($Message) } -Foreground { [ordered]@{ hwnd = 0; pid = $PID } }
    if (-not $NoDesktop) { Invoke-DesktopCases -Root $temp -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -Found $found }

    # --- The injector type of the two input hook cases (ticket backlog-43, DW-515). Runs with -NoDesktop too: it only compiles the type and reads its members. ---

    # Not Invoke-DesktopCases: the type compiles in this edition (C# 5 in Windows PowerShell 5.1), the size of INPUT is the one of this process, and the hook of the live run is there to call. It calls no SendInput, no SetCursorPos
    # and no Start of the hook: those three run only in the two desktop cases.
    $injectorProblems = New-Object System.Collections.Generic.List[string]
    try {
        $injectorType = Get-InputInjectorType
        $injectorMethods = @($injectorType.GetMethods() | ForEach-Object { $_.Name })
        foreach ($injectorMethod in @('KeyDown', 'KeyUp', 'MouseMove', 'SetCursor', 'GetCursor')) { if ($injectorMethods -cnotcontains $injectorMethod) { $injectorProblems.Add("the injector type has no $injectorMethod") } }
        $wantedInputSize = $(if ([IntPtr]::Size -eq 8) { 40 } else { 28 })
        if ($injectorType::InputSize -ne $wantedInputSize) { $injectorProblems.Add("the size of INPUT is $($injectorType::InputSize), expected $wantedInputSize") }
        foreach ($hookCommand in @('New-LiveRunInputHookWatch', 'Get-LiveRunInputHookType')) { if ($null -eq (Get-Command -Name $hookCommand -CommandType Function -ErrorAction SilentlyContinue)) { $injectorProblems.Add("$hookCommand is not defined") } }
        if ($null -eq (Get-LiveRunInputHookType)) { $injectorProblems.Add('the type of the hook did not compile') }
    }
    catch { $injectorProblems.Add('exception: ' + $_.Exception.Message) }
    Report -Name 'input-injector-type-compiles' -Ok ($injectorProblems.Count -eq 0) -Detail ($injectorProblems -join '; ')

    # The pass rules of the two input hook desktop cases (Get-InputHookSendInputVerdict, Get-InputHookSetCursorVerdict; ticket backlog-43, review) on fake events of ConvertTo-LiveRunInputEvent,
    # with no desktop: the desktop cases run only in L5, so a rule turned wrong would otherwise show first in a live run.
    $verdictProblems = New-Object System.Collections.Generic.List[string]
    try {
        $ev = { param([string]$Kind, $Flags) ConvertTo-LiveRunInputEvent -Kind $Kind -Flags $Flags }
        $sendRows = @(
            @('kb and mouse injected', @((& $ev 'keyboard' 0x10), (& $ev 'mouse' 0x01)), $true),
            @('no mouse event', @((& $ev 'keyboard' 0x10), (& $ev 'keyboard' 0x10)), $false),
            @('no keyboard event', @((& $ev 'mouse' 0x01)), $false),
            @('a real mouse event', @((& $ev 'keyboard' 0x10), (& $ev 'mouse' 0x01), (& $ev 'mouse' 0x00)), $false),
            @('a real keyboard event', @((& $ev 'keyboard' 0x00), (& $ev 'mouse' 0x01)), $false),
            @('overflow', @((& $ev 'keyboard' 0x10), (& $ev 'mouse' 0x01), (& $ev 'overflow' $null)), $false),
            @('no event', @(), $false)
        )
        foreach ($row in $sendRows) {
            $v = Get-InputHookSendInputVerdict -Events $row[1]
            if ($v.Ok -isnot [bool] -or $v.Ok -ne $row[2]) { $verdictProblems.Add("sendinput [$($row[0])]: Ok [$($v.Ok)], expected $($row[2]) ($($v.Detail))") }
        }
        # Each row: name, events, Ok, a text the Detail must contain, the Info line.
        $cursorRows = @(
            @('one injected move', @((& $ev 'mouse' 0x01)), $true, '', 'info: SetCursorPos mouse events=1 injected=1'),
            @('one real move', @((& $ev 'mouse' 0x00)), $false, 'injected=0 of 1', 'info: SetCursorPos mouse events=1 injected=0'),
            @('mixed', @((& $ev 'mouse' 0x01), (& $ev 'mouse' 0x00)), $false, 'injected=1 of 2', 'info: SetCursorPos mouse events=2 injected=1'),
            @('no event', @(), $false, 'no hook event for SetCursorPos', 'info: SetCursorPos mouse events=0 injected=0'),
            @('keyboard only', @((& $ev 'keyboard' 0x10)), $false, 'no hook event for SetCursorPos', 'info: SetCursorPos mouse events=0 injected=0'),
            @('overflow', @((& $ev 'mouse' 0x01), (& $ev 'overflow' $null)), $false, 'overflow', 'info: SetCursorPos mouse events=1 injected=1')
        )
        foreach ($row in $cursorRows) {
            $v = Get-InputHookSetCursorVerdict -Events $row[1]
            if ($v.Ok -isnot [bool] -or $v.Ok -ne $row[2]) { $verdictProblems.Add("setcursorpos [$($row[0])]: Ok [$($v.Ok)], expected $($row[2]) ($($v.Detail))") }
            if ($row[3].Length -gt 0 -and -not ([string]$v.Detail).Contains($row[3])) { $verdictProblems.Add("setcursorpos [$($row[0])]: detail [$($v.Detail)] has no [$($row[3])]") }
            if ($v.Info -cne $row[4]) { $verdictProblems.Add("setcursorpos [$($row[0])]: info [$($v.Info)], expected [$($row[4])]") }
        }
    }
    catch { $verdictProblems.Add('exception: ' + $_.Exception.Message) }
    Report -Name 'input-hook-case-verdicts' -Ok ($verdictProblems.Count -eq 0) -Detail ($verdictProblems -join '; ')

    # --- Get-MoonlightClientPath (ticket 10.3). ---

    $moonDefault = Join-Path 'C:\Program Files' 'Moonlight Game Streaming\Moonlight.exe'
    $moonCases = [ordered]@{
        'no settings.json'   = @{ json = $null; expected = $moonDefault }
        'unreadable'         = @{ json = '{ not json'; expected = $moonDefault }
        'no field'           = @{ json = '{}'; expected = $moonDefault }
        'null'               = @{ json = '{ "moonlightExe": null }'; expected = $moonDefault }
        'blank'              = @{ json = '{ "moonlightExe": "  " }'; expected = $moonDefault }
        'configured'         = @{ json = '{ "moonlightExe": "D:\\Games\\Moonlight.exe" }'; expected = 'D:\Games\Moonlight.exe' }
    }
    foreach ($name in $moonCases.Keys) {
        $moonDir = Join-Path $temp ('moon-' + ($name -replace '\W', '-'))
        [void](New-Item -ItemType Directory -Path $moonDir)
        if ($null -ne $moonCases[$name].json) { [System.IO.File]::WriteAllText((Join-Path $moonDir 'settings.json'), $moonCases[$name].json, (New-Object System.Text.UTF8Encoding $false)) }
        $moonGot = Get-MoonlightClientPath -ConfigDir $moonDir -ProgramFiles 'C:\Program Files'
        Report -Name "moonlight-client-path ($name)" -Ok ($moonGot -ceq $moonCases[$name].expected) -Detail "got '$moonGot', expected '$($moonCases[$name].expected)'"
    }

    # --- Helpers moved from check-native-tracer.ps1 (ticket 10.9). ---

    $sinceLog = Join-Path $temp 'since-log'
    [void](New-Item -ItemType Directory -Path $sinceLog)
    $sinceLines = @('{"msg":"start","pid":4242}', '{"msg":"a","n":1}', '{"msg":"b","n":2}', '{"msg":"a","n":3}')
    [System.IO.File]::WriteAllText((Join-Path $sinceLog 'mediastation-20260101.jsonl'), ($sinceLines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding $false))
    Set-CheckContext -LogsDir $sinceLog
    $sinceAll = @(Get-RunEntriesSince -ProcessId 4242 -Mark 2)
    $sinceOne = @(Get-RunEntriesSince -ProcessId 4242 -Mark 1 -Msg 'a')
    Report -Name 'run-entries-since' -Ok ($sinceAll.Count -eq 2 -and $sinceAll[0].n -eq 2 -and $sinceOne.Count -eq 2 -and $sinceOne[1].n -eq 3 -and @(Get-RunEntriesSince -ProcessId 4242 -Mark 9).Count -eq 0) -Detail "all $($sinceAll.Count), one $($sinceOne.Count)"
    $failedWarn = '{"msg":"appStateChanged","level":"warn","data":{"from":"foreground","to":"failed"}}' | ConvertFrom-Json
    $failedInfo = '{"msg":"appStateChanged","level":"info","data":{"to":"failed"}}' | ConvertFrom-Json
    $toBackground = '{"msg":"appStateChanged","level":"warn","data":{"to":"background"}}' | ConvertFrom-Json
    $otherName = '{"msg":"commandFailed","level":"warn","data":{"to":"failed"}}' | ConvertFrom-Json
    $noData = '{"msg":"appStateChanged","level":"warn"}' | ConvertFrom-Json
    $upperTo = '{"msg":"appStateChanged","level":"warn","data":{"to":"Failed"}}' | ConvertFrom-Json
    Report -Name 'failed-state-entry' -Ok ((Test-FailedStateEntry -Entry $failedWarn) -and -not (Test-FailedStateEntry -Entry $failedInfo) -and -not (Test-FailedStateEntry -Entry $toBackground) -and -not (Test-FailedStateEntry -Entry $otherName) -and -not (Test-FailedStateEntry -Entry $noData) -and -not (Test-FailedStateEntry -Entry $upperTo) -and -not (Test-FailedStateEntry -Entry $null)) -Detail 'the rule let a wrong entry through or refused the right one'

    # --- Host check helpers (ticket 11.21): Test-TcpPort, Read-StandInEvents, Get-UnexpectedLogProblems, Get-Mark and Get-Since. ---

    $listener = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback), 0
    $listener.Start()
    $listenPort = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port
    try { $tcpOpen = Test-TcpPort -HostName '127.0.0.1' -Port $listenPort } finally { $listener.Stop() }
    Report -Name 'tcp-port-open' -Ok ($tcpOpen -eq $true) -Detail "port $listenPort gave $tcpOpen"
    $tcpClosed = Test-TcpPort -HostName '127.0.0.1' -Port $listenPort
    $tcpNoHost = Test-TcpPort -HostName 'no-such-host.invalid' -Port 80 -TimeoutMilliseconds 3000
    Report -Name 'tcp-port-closed' -Ok ($tcpClosed -eq $false -and $tcpNoHost -eq $false) -Detail "closed port $tcpClosed, no such host $tcpNoHost"

    $standInLines = @('{"event":"start","n":1}', '{"event":"key","code":"Enter"}')
    $standInDir = Join-Path $temp 'standin'
    [void](New-Item -ItemType Directory -Path $standInDir)
    $standInUtf8 = New-Object System.Text.UTF8Encoding $false
    $standInLf = Join-Path $standInDir 'lf.jsonl'
    [System.IO.File]::WriteAllText($standInLf, ($standInLines -join "`n") + "`n`n", $standInUtf8)
    $standInCrlf = Join-Path $standInDir 'crlf.jsonl'
    [System.IO.File]::WriteAllText($standInCrlf, ($standInLines -join "`r`n") + "`r`n", $standInUtf8)
    $eventsLf = @(Read-StandInEvents -Path $standInLf)
    $eventsCrlf = @(Read-StandInEvents -Path $standInCrlf)
    Report -Name 'standin-events-valid' -Ok ($eventsLf.Count -eq 2 -and $eventsLf[0].event -ceq 'start' -and $eventsLf[1].code -ceq 'Enter' -and $eventsCrlf.Count -eq 2 -and $eventsCrlf[1].event -ceq 'key') -Detail "lf $($eventsLf.Count), crlf $($eventsCrlf.Count)"
    $standInCut = Join-Path $standInDir 'cut.jsonl'
    [System.IO.File]::WriteAllText($standInCut, ($standInLines -join "`n") + "`n" + '{"event":"key"', $standInUtf8)
    $eventsCut = $null
    $cutThrown = $null
    try { $eventsCut = @(Read-StandInEvents -Path $standInCut) } catch { $cutThrown = $_.Exception.Message }
    Report -Name 'standin-events-truncated' -Ok ($null -eq $cutThrown -and @($eventsCut).Count -eq 2) -Detail "threw '$cutThrown', events $(@($eventsCut).Count)"
    Report -Name 'standin-events-missing' -Ok (@(Read-StandInEvents -Path (Join-Path $standInDir 'no-such-file.jsonl')).Count -eq 0) -Detail 'a path without a file gave events'
    $standInOpen = Join-Path $standInDir 'open.jsonl'
    $writer = [System.IO.File]::Open($standInOpen, 'Create', 'Write', 'ReadWrite')
    try {
        $bytes = $standInUtf8.GetBytes(($standInLines -join "`n") + "`n")
        $writer.Write($bytes, 0, $bytes.Length)
        $writer.Flush()
        $eventsOpen = @(Read-StandInEvents -Path $standInOpen)
    }
    finally { $writer.Dispose() }
    Report -Name 'standin-events-shared-write' -Ok ($eventsOpen.Count -eq 2) -Detail "events of a file a stream holds open for writing: $($eventsOpen.Count)"

    $logWarnKnown = '{"msg":"known","level":"warn","data":{"x":1}}' | ConvertFrom-Json
    $logInfoOther = '{"msg":"other","level":"info"}' | ConvertFrom-Json
    $logWarnBoom = '{"msg":"boom","level":"warn","data":{"a":1}}' | ConvertFrom-Json
    $logErrorBad = '{"msg":"bad","level":"error","data":{"b":"c"}}' | ConvertFrom-Json
    $logAllowed = @(Get-UnexpectedLogProblems -Entries @($logWarnKnown, $logInfoOther) -Allowed @('known'))
    Report -Name 'unexpected-log-allowed' -Ok ($logAllowed.Count -eq 0) -Detail ($logAllowed -join '; ')
    $logNotAllowed = @(Get-UnexpectedLogProblems -Entries @($logWarnKnown, $logWarnBoom, $logInfoOther, $logErrorBad) -Allowed @('known'))
    Report -Name 'unexpected-log-not-allowed' -Ok ($logNotAllowed.Count -eq 2 -and $logNotAllowed[0] -ceq 'unexpected log warn: boom {"a":1}' -and $logNotAllowed[1] -ceq 'unexpected log error: bad {"b":"c"}') -Detail ($logNotAllowed -join '; ')
    $logCommandOk = '{"msg":"commandFailed","level":"warn","data":{"errorCode":"WindowNotFound"}}' | ConvertFrom-Json
    $logCommandOther = '{"msg":"commandFailed","level":"warn","data":{"errorCode":"Other"}}' | ConvertFrom-Json
    $commandAllowed = @(Get-UnexpectedLogProblems -Entries @($logCommandOk, $logCommandOther) -Allowed @() -AllowedCommandErrors @('WindowNotFound'))
    $commandNone = @(Get-UnexpectedLogProblems -Entries @($logCommandOk) -Allowed @())
    Report -Name 'unexpected-log-command-errors' -Ok ($commandAllowed.Count -eq 1 -and $commandAllowed[0] -ceq 'unexpected log warn: commandFailed {"errorCode":"Other"}' -and $commandNone.Count -eq 1) -Detail "allowed [$($commandAllowed -join '; ')], none [$($commandNone -join '; ')]"
    $failedWith = @(Get-UnexpectedLogProblems -Entries @($failedWarn, $toBackground) -Allowed @() -AllowFailedState)
    $failedWithout = @(Get-UnexpectedLogProblems -Entries @($failedWarn) -Allowed @())
    Report -Name 'unexpected-log-failed-state' -Ok ($failedWith.Count -eq 1 -and $failedWith[0] -ceq 'unexpected log warn: appStateChanged {"to":"background"}' -and $failedWithout.Count -eq 1) -Detail "with [$($failedWith -join '; ')], without [$($failedWithout -join '; ')]"

    # The fixture of `run-entries-since` above is still the log of the context.
    $markApp = [pscustomobject]@{ Id = 4242 }
    $markNow = Get-Mark -App $markApp
    $sinceViaApp = @(Get-Since -App $markApp -Mark 2)
    $sinceViaAppOne = @(Get-Since -App $markApp -Mark 1 -Msg 'a')
    Report -Name 'mark-and-since' -Ok ($markNow -eq @(Get-RunEntries -ProcessId 4242).Count -and $markNow -eq 4 -and $sinceViaApp.Count -eq $sinceAll.Count -and $sinceViaApp[0].n -eq 2 -and $sinceViaAppOne.Count -eq $sinceOne.Count -and $sinceViaAppOne[1].n -eq 3 -and @(Get-Since -App $markApp -Mark $markNow).Count -eq 0) -Detail "mark $markNow, since $($sinceViaApp.Count), one message $($sinceViaAppOne.Count)"
    # --- Helpers moved from the check scripts (ticket 11.19): Get-FileState, Get-LastRule, New-Found, Get-CheckEdgeExe, Get-FreePort, Complete-Step, Read-CheckLog, Save-RunLog and Start-TestTask. ---

    $stateFile = Join-Path $temp 'state.bin'
    [System.IO.File]::WriteAllBytes($stateFile, [byte[]](1, 2, 3))
    $stateHash = Get-FileState -Path $stateFile
    $stateAbsent = Get-FileState -Path (Join-Path $temp 'no-such-state.bin')
    Report -Name 'file-state' -Ok ($stateHash -ceq (Get-FileHash -LiteralPath $stateFile -Algorithm SHA256).Hash -and $stateAbsent -ceq 'absent') -Detail "hash $stateHash, absent $stateAbsent"

    $ruleEntries = @(
        ('{"msg":"audioRuleApplied","data":{"rootPid":5,"muted":true}}' | ConvertFrom-Json),
        ('{"msg":"audioRuleApplied","data":{"rootPid":6,"muted":true}}' | ConvertFrom-Json),
        ('{"msg":"other","data":{"rootPid":5}}' | ConvertFrom-Json),
        ('{"msg":"audioRuleApplied","data":{"rootPid":5,"muted":false}}' | ConvertFrom-Json)
    )
    $lastFive = Get-LastRule -Entries $ruleEntries -RootPid 5
    $lastSix = Get-LastRule -Entries $ruleEntries -RootPid 6
    $lastNone = Get-LastRule -Entries $ruleEntries -RootPid 7
    Report -Name 'last-rule' -Ok ($lastFive.data.muted -eq $false -and $lastSix.data.muted -eq $true -and $null -eq $lastNone) -Detail "root 5 muted $($lastFive.data.muted), root 6 muted $($lastSix.data.muted), root 7 $lastNone"

    $newFound = New-Found
    $newFound.Add('one')
    $emptyFound = New-Found
    Report -Name 'new-found' -Ok ($newFound -is [System.Collections.Generic.List[string]] -and $newFound.Count -eq 1 -and $null -ne $emptyFound -and $emptyFound.Count -eq 0) -Detail "type $($newFound.GetType().Name), count $($newFound.Count), empty list $($null -eq $emptyFound)"

    $edgePlaces = Join-Path $temp 'edge-places'
    $edgeLocal = Join-Path $edgePlaces 'local'
    $edgeEmpty = Join-Path $edgePlaces 'empty'
    $edgePlanted = Join-Path $edgeLocal 'Microsoft\Edge\Application\msedge.exe'
    [void](New-Item -ItemType Directory -Path (Split-Path -Parent $edgePlanted))
    [void](New-Item -ItemType Directory -Path $edgeEmpty)
    [System.IO.File]::WriteAllBytes($edgePlanted, [byte[]](0))
    $savedProgramFiles = $env:ProgramFiles
    $savedProgramFilesX86 = ${env:ProgramFiles(x86)}
    $savedLocalAppDataEdge = $env:LOCALAPPDATA
    try {
        $env:ProgramFiles = $edgeEmpty
        ${env:ProgramFiles(x86)} = $edgeEmpty
        $env:LOCALAPPDATA = $edgeLocal
        $edgeFound = Get-CheckEdgeExe
        $env:LOCALAPPDATA = $edgeEmpty
        $edgeNone = Get-CheckEdgeExe
        $env:ProgramFiles = ''
        ${env:ProgramFiles(x86)} = ''
        $env:LOCALAPPDATA = ''
        $edgeBlankRoots = Get-CheckEdgeExe
    }
    finally {
        $env:ProgramFiles = $savedProgramFiles
        ${env:ProgramFiles(x86)} = $savedProgramFilesX86
        $env:LOCALAPPDATA = $savedLocalAppDataEdge
    }
    Report -Name 'check-edge-exe' -Ok ($edgeFound -ceq $edgePlanted -and $edgeNone -ceq '' -and $edgeBlankRoots -ceq '') -Detail "found '$edgeFound', none '$edgeNone', blank roots '$edgeBlankRoots'"

    $freePort = Get-FreePort
    Report -Name 'free-port' -Ok ($freePort -is [int] -and $freePort -ge 1 -and $freePort -le 65535 -and -not (Test-TcpPortListening -Port $freePort)) -Detail "port $freePort"

    $stepJsonl = Join-Path $temp 'complete-step.jsonl'
    Set-CheckContext -EvidenceJsonl $stepJsonl
    $stepFailures = New-Object System.Collections.Generic.List[string]
    $stepFound = New-Found
    $stepFound.Add('boom')
    $passText = Get-HostText -Output @(Complete-Step -Name 'a pass' -Found (New-Found) -Detail 'd1' -Failures $stepFailures 6>&1)
    $failText = Get-HostText -Output @(Complete-Step -Name 'a fail' -Found $stepFound -Failures $stepFailures 6>&1)
    $forcedText = Get-HostText -Output @(Complete-Step -Name 'forced' -Found (New-Found) -Status 'skipped' -Failures $stepFailures 6>&1)
    Set-CheckContext -EvidenceJsonl $evidenceJsonl
    $stepRecords = @(Get-Content -LiteralPath $stepJsonl -Encoding UTF8 | ForEach-Object { $_ | ConvertFrom-Json })
    Report -Name 'complete-step' -Ok ($stepRecords.Count -eq 3 -and $stepRecords[0].step -ceq 'a pass' -and $stepRecords[0].status -ceq 'pass' -and $stepRecords[0].detail -ceq 'd1' -and @($stepRecords[0].problems).Count -eq 0 -and $stepRecords[1].status -ceq 'fail' -and @($stepRecords[1].problems)[0] -ceq 'boom' -and $stepRecords[2].status -ceq 'skipped' -and $stepFailures.Count -eq 1 -and $stepFailures[0] -ceq 'a fail: boom' -and $passText.Count -eq 1 -and $passText[0] -like '* a pass: pass' -and $failText.Count -eq 2 -and $failText[0] -like '* a fail: fail' -and $failText[1] -like '*  PROBLEM: boom' -and $forcedText[0] -like '* forced: skipped') -Detail "records $($stepRecords.Count), failures [$($stepFailures -join '; ')], pass [$($passText -join ' | ')], fail [$($failText -join ' | ')]"

    # Ticket 6.22 (AD-22): the default of the mode "reason required" is on (ticket 6.1 added it, off). This case and the two cases `*-reason-default-on` run before the first call of Set-StepReasonRequired on purpose: they read the real default.
    $reasonModeDefault = & (Get-Module MediaStation.Checks) { $script:StepReasonRequired }
    Report -Name 'step-reason-mode-default' -Ok ($reasonModeDefault -is [bool] -and $reasonModeDefault -eq $true) -Detail "the default of StepReasonRequired is '$reasonModeDefault' ($(if ($null -eq $reasonModeDefault) { 'null' } else { $reasonModeDefault.GetType().Name })), expected the bool True"

    function Get-StepFailProblem {
        # Ticket backlog-50 (DW-497): what is wrong with the lines of a call of Write-StepResult whose NOT-APPLICABLE or COULD-NOT-RUN had a bad or a missing reason; '' when they are right:
        # one line 'STEP <Id> FAIL', then one PROBLEM line that names the step, the old result and the cause.
        param([string[]]$Lines, [string]$Id, [string]$Result, [string]$Cause)
        if ($Lines.Count -eq 2 -and $Lines[0] -ceq "STEP $Id FAIL" -and $Lines[1] -clike "* PROBLEM: step '$Id': $Result is written as FAIL: *" -and $Lines[1].Contains($Cause)) { return '' }
        return "lines [$($Lines -join ' | ')], expected 'STEP $Id FAIL' and a PROBLEM line with '$Cause'"
    }

    # Ticket 3.2 (AD-22): Write-StepResult and Get-StepLineProblems, the one home of the STEP line.
    $stepForms = Get-HostText -Output @(
        Write-StepResult -Id '1' -Result 'PASS' 6>&1
        Write-StepResult -Id '2' -Result 'FAIL' 6>&1
        Write-StepResult -Id '3' -Result 'NOT-APPLICABLE' -Reason 'no-hardware:hdcp' 6>&1
        Write-StepResult -Id '4b' -Result 'NOT-APPLICABLE' -Reason 'needs-person' 6>&1
        Write-StepResult -Id '5' -Result 'COULD-NOT-RUN' -Reason 'limit' 6>&1)
    # Every reason of the closed list is printed with the one result that goes with it (ticket 6.23, AD-22: one result for each reason), is written as FAIL with the other
    # result of the two (backlog-50), and is refused with PASS and FAIL. The result of each reason is written out here, not read from the module.
    $listedReasons = [ordered]@{
        'limit' = 'COULD-NOT-RUN'; 'no-session' = 'COULD-NOT-RUN'; 'no-profile' = 'COULD-NOT-RUN'; 'lock' = 'COULD-NOT-RUN'; 'busy' = 'COULD-NOT-RUN'
        'locked' = 'COULD-NOT-RUN'; 'user-returned' = 'COULD-NOT-RUN'; 'foreground-refused' = 'COULD-NOT-RUN'; 'no-build' = 'COULD-NOT-RUN'; 'not-under-runner' = 'COULD-NOT-RUN'
        'needs-person' = 'NOT-APPLICABLE'; 'not-selected' = 'NOT-APPLICABLE'; 'no-content' = 'NOT-APPLICABLE'
        'no-hardware:hdcp' = 'NOT-APPLICABLE'; 'no-hardware:moonlight-client' = 'NOT-APPLICABLE'; 'no-hardware:edge' = 'NOT-APPLICABLE'
    }
    $reasonWrong = New-Object System.Collections.Generic.List[string]
    foreach ($listedReason in $listedReasons.Keys) {
        $goodResult = $listedReasons[$listedReason]
        $otherResult = if ($goodResult -ceq 'NOT-APPLICABLE') { 'COULD-NOT-RUN' } else { 'NOT-APPLICABLE' }
        $reasonText = Get-HostText -Output @(Write-StepResult -Id '1' -Result $goodResult -Reason $listedReason 6>&1)
        if ($reasonText.Count -ne 1 -or $reasonText[0] -cne "STEP 1 $goodResult $listedReason") { $reasonWrong.Add("$goodResult $listedReason -> [$($reasonText -join ' | ')]") }
        $otherThrew = $false
        $otherLines = [string[]]@()
        try { $otherLines = Get-HostText -Output @(Write-StepResult -Id '1' -Result $otherResult -Reason $listedReason 6>&1) } catch { $otherThrew = $true }
        $otherWrong = Get-StepFailProblem -Lines $otherLines -Id '1' -Result $otherResult -Cause "the reason '$listedReason' goes with $goodResult"
        if ($otherThrew -or $otherWrong.Length -gt 0) { $reasonWrong.Add("$otherResult ${listedReason}: threw=$otherThrew, $otherWrong") }
        foreach ($noReason in @('PASS', 'FAIL')) {
            $noReasonThrew = $false
            try { Write-StepResult -Id '1' -Result $noReason -Reason $listedReason 6>&1 | Out-Null } catch { $noReasonThrew = $true }
            if (-not $noReasonThrew) { $reasonWrong.Add("$noReason $listedReason did not throw") }
        }
    }
    Report -Name 'write-step-result-forms' -Ok ($reasonWrong.Count -eq 0 -and $stepForms.Count -eq 5 -and $stepForms[0] -ceq 'STEP 1 PASS' -and $stepForms[1] -ceq 'STEP 2 FAIL' -and $stepForms[2] -ceq 'STEP 3 NOT-APPLICABLE no-hardware:hdcp' -and $stepForms[3] -ceq 'STEP 4b NOT-APPLICABLE needs-person' -and $stepForms[4] -ceq 'STEP 5 COULD-NOT-RUN limit') -Detail ("lines [$($stepForms -join ' | ')], reasons [$($reasonWrong -join '; ')]")

    $badReasons = New-Object System.Collections.Generic.List[string]
    foreach ($badReason in @(@('NOT-APPLICABLE', 'dark'), @('NOT-APPLICABLE', 'no-hardware:'), @('COULD-NOT-RUN', 'No-Hardware:hdcp'), @('NOT-APPLICABLE', "no-hardware:hdcp`n"), @('PASS', 'limit'), @('FAIL', 'lock'))) {
        $badThrew = $false
        $badOutput = [string[]]@()
        try { $badOutput = Get-HostText -Output @(Write-StepResult -Id '1' -Result $badReason[0] -Reason $badReason[1] 6>&1) } catch { $badThrew = $true }
        if ($badReason[0] -ceq 'PASS' -or $badReason[0] -ceq 'FAIL') {
            if (-not $badThrew -or $badOutput.Count -gt 0) { $badReasons.Add("$($badReason[0]) $($badReason[1]): threw=$badThrew, printed $($badOutput.Count)") }
        }
        else {
            $badWrong = Get-StepFailProblem -Lines $badOutput -Id '1' -Result $badReason[0] -Cause 'is not on the list'
            if ($badThrew -or $badWrong.Length -gt 0) { $badReasons.Add("$($badReason[0]) $($badReason[1]): threw=$badThrew, $badWrong") }
        }
    }
    # A lower-case result name is not a bad reason: it throws and prints nothing, also for the two results that a bad reason turns into FAIL.
    $badResultThrew = $true
    foreach ($badResult in 'pass', 'not-applicable', 'could-not-run') {
        $badResultOutput = @()
        $threw = $false
        try { $badResultOutput = @(Write-StepResult -Id '1' -Result $badResult 6>&1) } catch { $threw = $true }
        if (-not $threw -or $badResultOutput.Count -gt 0) { $badResultThrew = $false }
    }
    Report -Name 'write-step-result-bad-reason' -Ok ($badReasons.Count -eq 0 -and $badResultThrew) -Detail ("wrong: [$($badReasons -join '; ')], lower-case result rejected: $badResultThrew")

    $badIds = New-Object System.Collections.Generic.List[string]
    foreach ($badId in @('', '1 2', '-1', '1_2', "1`n")) {
        # NOT-APPLICABLE with no reason too: a bad id is not turned into a FAIL line.
        foreach ($badIdResult in 'PASS', 'NOT-APPLICABLE') {
            $badIdThrew = $false
            $badIdOutput = @()
            try { $badIdOutput = @(Write-StepResult -Id $badId -Result $badIdResult 6>&1) } catch { $badIdThrew = $true }
            if (-not $badIdThrew -or $badIdOutput.Count -gt 0) { $badIds.Add("'$badId' ${badIdResult}: threw=$badIdThrew, printed $($badIdOutput.Count)") }
        }
    }
    Report -Name 'write-step-result-bad-id' -Ok ($badIds.Count -eq 0) -Detail ("not rejected: [$($badIds -join '; ')]")

    $stepLedger = New-Object 'System.Collections.Generic.HashSet[string]'
    $ledgerFirst = Get-HostText -Output @(Write-StepResult -Id '1' -Result 'PASS' -Ledger $stepLedger 6>&1)
    $ledgerOther = Get-HostText -Output @(Write-StepResult -Id '2' -Result 'PASS' -Ledger $stepLedger 6>&1)
    $ledgerThrew = $false
    $ledgerOutput = @()
    try { $ledgerOutput = @(Write-StepResult -Id '1' -Result 'FAIL' -Ledger $stepLedger 6>&1) } catch { $ledgerThrew = $true }
    Report -Name 'write-step-result-ledger' -Ok ($ledgerFirst.Count -eq 1 -and $ledgerOther.Count -eq 1 -and $ledgerThrew -and $ledgerOutput.Count -eq 0 -and $stepLedger.Count -eq 2) -Detail "first $($ledgerFirst.Count), other $($ledgerOther.Count), second threw $ledgerThrew, printed $($ledgerOutput.Count), ledger $($stepLedger.Count)"

    # Ticket 3.4 (AD-20, "Self-testy"): Write-CaseResult, the one home of the CASE line. -Splat is one call; a call that is refused throws with the prefix and prints nothing.
    function Get-CaseAttempt {
        param([hashtable]$Splat, [System.Collections.Generic.HashSet[string]]$Ledger = $null)
        $attempt = [ordered]@{ Threw = $false; Message = ''; Lines = @() }
        try {
            if ($null -ne $Ledger) { $attempt.Lines = [string[]](Get-HostText -Output @(Write-CaseResult @Splat -Ledger $Ledger 6>&1)) }
            else { $attempt.Lines = [string[]](Get-HostText -Output @(Write-CaseResult @Splat 6>&1)) }
        }
        catch { $attempt.Threw = $true; $attempt.Message = $_.Exception.Message }
        return [pscustomobject]$attempt
    }
    function Get-CaseRefusals {
        # The calls of -Calls that were not refused with the prefix of the function and no output.
        param([hashtable[]]$Calls)
        $notRefused = New-Object System.Collections.Generic.List[string]
        foreach ($call in $Calls) {
            $attempt = Get-CaseAttempt -Splat $call
            if (-not $attempt.Threw -or $attempt.Lines.Count -gt 0 -or -not $attempt.Message.StartsWith('Write-CaseResult:', [StringComparison]::Ordinal)) {
                $notRefused.Add((($call.GetEnumerator() | Sort-Object Name | ForEach-Object { '{0}={1}' -f $_.Name, ([string]$_.Value -replace "`r", '\r' -replace "`n", '\n') }) -join ',') + ": threw=$($attempt.Threw), printed $($attempt.Lines.Count), message '$($attempt.Message)'")
            }
        }
        return , $notRefused.ToArray()
    }

    $caseFormLines = New-Object System.Collections.Generic.List[string]
    foreach ($formCall in @(
            @{ Name = 'a-case'; Result = 'PASS' },
            @{ Name = 'a-case'; Result = 'FAIL' },
            @{ Name = 'a-case'; Result = 'FAIL'; Detail = "one`ntwo" },
            @{ Name = 'a-case'; Result = 'SKIP'; Reason = '-NoDesktop' },
            @{ Name = 'a-case'; Result = 'SKIP'; Reason = 'some reason' },
            @{ Name = 'sha256: a case with spaces'; Result = 'PASS' })) {
        $formAttempt = Get-CaseAttempt -Splat $formCall
        if ($formAttempt.Threw) { $caseFormLines.Add("THREW: $($formAttempt.Message)") } else { foreach ($formLine in $formAttempt.Lines) { $caseFormLines.Add($formLine) } }
    }
    $caseFormExpect = @('CASE PASS a-case', 'CASE FAIL a-case', 'CASE FAIL a-case', '    one', '    two', 'CASE SKIP a-case: -NoDesktop', 'CASE SKIP a-case: some reason', 'CASE PASS sha256: a case with spaces')
    Report -Name 'write-case-result-forms' -Ok (($caseFormLines -join '|') -ceq ($caseFormExpect -join '|')) -Detail ("lines [$($caseFormLines -join ' | ')]")

    $skipNoReason = Get-CaseRefusals -Calls @(@{ Name = 'a-case'; Result = 'SKIP' }, @{ Name = 'a-case'; Result = 'SKIP'; Reason = '' }, @{ Name = 'a-case'; Result = 'SKIP'; Reason = '  ' })
    Report -Name 'write-case-result-skip-needs-reason' -Ok ($skipNoReason.Count -eq 0) -Detail ("not refused: [$($skipNoReason -join '; ')]")

    $badCaseReasons = Get-CaseRefusals -Calls @(@{ Name = 'a-case'; Result = 'PASS'; Reason = 'limit' }, @{ Name = 'a-case'; Result = 'FAIL'; Reason = 'x' }, @{ Name = 'a-case'; Result = 'SKIP'; Reason = 'a: b' },
        @{ Name = 'a-case'; Result = 'SKIP'; Reason = "x`n" }, @{ Name = 'a-case'; Result = 'SKIP'; Reason = ' x' })
    Report -Name 'write-case-result-bad-reason' -Ok ($badCaseReasons.Count -eq 0) -Detail ("not refused: [$($badCaseReasons -join '; ')]")

    $badCaseNames = Get-CaseRefusals -Calls @(@{ Name = ''; Result = 'PASS' }, @{ Name = ' x'; Result = 'PASS' }, @{ Name = 'x '; Result = 'PASS' }, @{ Name = "a`nb"; Result = 'PASS' }, @{ Name = "x`r"; Result = 'PASS' })
    Report -Name 'write-case-result-bad-name' -Ok ($badCaseNames.Count -eq 0) -Detail ("not refused: [$($badCaseNames -join '; ')]")

    $badCaseResults = Get-CaseRefusals -Calls @(@{ Name = 'a-case'; Result = 'pass' }, @{ Name = 'a-case'; Result = 'OK' }, @{ Name = 'a-case'; Result = 'SKIPPED' })
    Report -Name 'write-case-result-bad-result' -Ok ($badCaseResults.Count -eq 0) -Detail ("not refused: [$($badCaseResults -join '; ')]")

    $badCaseDetails = Get-CaseRefusals -Calls @(@{ Name = 'a-case'; Result = 'PASS'; Detail = 'x' }, @{ Name = 'a-case'; Result = 'SKIP'; Reason = '-NoDesktop'; Detail = 'x' })
    Report -Name 'write-case-result-detail' -Ok ($badCaseDetails.Count -eq 0) -Detail ("not refused: [$($badCaseDetails -join '; ')]")

    $caseLedgerOwn = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $caseLedgerLines = New-Object System.Collections.Generic.List[string]
    foreach ($ledgerName in @('a', 'b', 'A')) { foreach ($ledgerLine in @((Get-CaseAttempt -Splat @{ Name = $ledgerName; Result = 'PASS' } -Ledger $caseLedgerOwn).Lines)) { $caseLedgerLines.Add($ledgerLine) } }
    $caseLedgerSecond = Get-CaseAttempt -Splat @{ Name = 'a'; Result = 'PASS' } -Ledger $caseLedgerOwn
    Report -Name 'write-case-result-ledger' -Ok (($caseLedgerLines -join '|') -ceq 'CASE PASS a|CASE PASS b|CASE PASS A' -and $caseLedgerSecond.Threw -and $caseLedgerSecond.Lines.Count -eq 0 -and $caseLedgerSecond.Message.StartsWith('Write-CaseResult:', [StringComparison]::Ordinal)) -Detail "lines [$($caseLedgerLines -join ' | ')], second threw $($caseLedgerSecond.Threw), printed $($caseLedgerSecond.Lines.Count), message '$($caseLedgerSecond.Message)'"
    $goodLines = @('some other line', 'STEP 1 PASS', 'PASS case', 'STEP 2 FAIL', 'STEP 3 NOT-APPLICABLE no-hardware:hdcp', 'STEP 4 COULD-NOT-RUN limit')
    $lineSteps = @('1', '2', '3', '4')
    $lineCases = [ordered]@{
        'good output'        = @{ Lines = $goodLines; Expect = 0 }
        'no line of a step'  = @{ Lines = @($goodLines | Where-Object { $_ -ne 'STEP 4 COULD-NOT-RUN limit' }); Expect = 1 }
        'a double line'      = @{ Lines = $goodLines + @('STEP 2 PASS'); Expect = 1 }
        'an undeclared step' = @{ Lines = $goodLines + @('STEP 7 PASS'); Expect = 1 }
        'a bad line'         = @{ Lines = @($goodLines | ForEach-Object { if ($_ -ceq 'STEP 1 PASS') { 'STEP 1 NOT-APPLICABLE dark' } else { $_ } }); Expect = 1 }
    }
    $lineWrong = New-Object System.Collections.Generic.List[string]
    foreach ($lineCase in $lineCases.Keys) {
        $lineProblems = @(Get-StepLineProblems -Lines $lineCases[$lineCase].Lines -Steps $lineSteps)
        if ($lineProblems.Count -ne $lineCases[$lineCase].Expect) { $lineWrong.Add("${lineCase}: $($lineProblems.Count) problems [$($lineProblems -join ' | ')]") }
    }
    # A step id is compared with its case: `STEP 1B` is not the declared step `1b` (a missing line and an undeclared line).
    $caseProblems = @(Get-StepLineProblems -Lines @('STEP 1B PASS') -Steps @('1b'))
    if ($caseProblems.Count -ne 2) { $lineWrong.Add("a wrong-cased id: $($caseProblems.Count) problems [$($caseProblems -join ' | ')]") }
    Report -Name 'step-line-problems' -Ok ($lineWrong.Count -eq 0) -Detail ($lineWrong -join '; ')

    # Ticket 6.1 (AD-22): the mode "reason required" of the STEP line, Get-StopReason and Write-UnfinishedSteps. The mode is off by default (ticket 22 turns it on);
    # a case that turns the setting on turns it off again in a finally, because the module is imported once for all cases.
    function Get-StepAttempt {
        # One call: whether it threw, the message, and the lines it wrote with Write-Host (also the lines written before a throw).
        param([scriptblock]$Call)
        $collected = New-Object System.Collections.Generic.List[object]
        $attempt = [ordered]@{ Threw = $false; Message = ''; Lines = [string[]]@() }
        try { & $Call 6>&1 | ForEach-Object { $collected.Add($_) } } catch { $attempt.Threw = $true; $attempt.Message = $_.Exception.Message }
        $attempt.Lines = [string[]](Get-HostText -Output $collected.ToArray())
        return [pscustomobject]$attempt
    }
    function Set-StepReasonRequired {
        param([bool]$Value)
        & (Get-Module MediaStation.Checks) { param($v) $script:StepReasonRequired = $v } $Value
    }

    # Ticket 6.22: with the default mode (on; no call of Set-StepReasonRequired has run yet, so these two cases read the real default) a NOT-APPLICABLE or COULD-NOT-RUN with no reason is written as FAIL
    # with a PROBLEM line (backlog-50), and a line with no reason is a problem of Get-StepLineProblems. A line with a reason is no problem.
    $defaultWrong = New-Object System.Collections.Generic.List[string]
    $defaultLineWrong = New-Object System.Collections.Generic.List[string]
    foreach ($defaultResult in @('NOT-APPLICABLE', 'COULD-NOT-RUN')) {
        $defaultCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $defaultResult }
        $defaultFail = Get-StepFailProblem -Lines $defaultCall.Lines -Id '1' -Result $defaultResult -Cause 'needs a reason'
        if ($defaultCall.Threw -or $defaultFail.Length -gt 0) { $defaultWrong.Add("$defaultResult with no reason: threw=$($defaultCall.Threw) '$($defaultCall.Message)', $defaultFail") }
        $defaultFound = @(Get-StepLineProblems -Lines @("STEP 1 $defaultResult") -Steps @('1'))
        if ($defaultFound.Count -ne 1 -or $defaultFound[0] -notlike '*needs a reason*') { $defaultLineWrong.Add("line 'STEP 1 $defaultResult': $($defaultFound.Count) problems [$($defaultFound -join ' | ')], expected 1 that says 'needs a reason'") }
    }
    $defaultGood = Get-StepAttempt { Write-StepResult -Id '1' -Result 'NOT-APPLICABLE' -Reason 'not-selected' }
    if ($defaultGood.Threw -or ($defaultGood.Lines -join '|') -cne 'STEP 1 NOT-APPLICABLE not-selected') { $defaultWrong.Add("a reason from the list: threw=$($defaultGood.Threw), lines [$($defaultGood.Lines -join ' | ')]") }
    $defaultGoodFound = @(Get-StepLineProblems -Lines @('STEP 1 NOT-APPLICABLE not-selected', 'STEP 2 FAIL') -Steps @('1', '2'))
    if ($defaultGoodFound.Count -ne 0) { $defaultLineWrong.Add("lines with a reason or without one: problems [$($defaultGoodFound -join '; ')], expected none") }
    Report -Name 'write-step-result-reason-default-on' -Ok ($defaultWrong.Count -eq 0) -Detail ($defaultWrong -join '; ')
    Report -Name 'step-line-problems-reason-default-on' -Ok ($defaultLineWrong.Count -eq 0) -Detail ($defaultLineWrong -join '; ')

    # With the mode off (a test only; the finally block puts the default back) a line with no reason is accepted, as in ticket 6.1.
    try {
        Set-StepReasonRequired -Value $false
        $optionalNa = Get-StepAttempt { Write-StepResult -Id '1' -Result 'NOT-APPLICABLE' }
        $optionalCnr = Get-StepAttempt { Write-StepResult -Id '2' -Result 'COULD-NOT-RUN' }
        $optionalLines = @($optionalNa.Lines) + @($optionalCnr.Lines)
        $optionalProblems = @(Get-StepLineProblems -Lines $optionalLines -Steps @('1', '2'))
        $optionalRequired = @(Get-StepLineProblems -Lines $optionalLines -Steps @('1', '2') -RequireReason)
    }
    finally { Set-StepReasonRequired -Value $true }
    Report -Name 'write-step-result-reason-optional' -Ok (-not $optionalNa.Threw -and -not $optionalCnr.Threw -and ($optionalLines -join '|') -ceq 'STEP 1 NOT-APPLICABLE|STEP 2 COULD-NOT-RUN' -and $optionalProblems.Count -eq 0 -and $optionalRequired.Count -eq 2) -Detail "lines [$($optionalLines -join ' | ')], threw $($optionalNa.Threw)/$($optionalCnr.Threw), problems with the mode off $($optionalProblems.Count) (expected 0), with -RequireReason $($optionalRequired.Count) (expected 2)"

    # Ticket 6.23 (AD-22): one result for each reason. A line with a pair that is not in the table is a problem of Get-StepLineProblems with the mode on and off, and
    # Write-StepResult writes it as FAIL with a PROBLEM line, with the mode on and off (backlog-50). So does a reason that is not on the list (elevation-refused). The reasons
    # no-hardware:moonlight-client and no-hardware:edge go with NOT-APPLICABLE only.
    $pairWrong = New-Object System.Collections.Generic.List[string]
    $pairBad = @(
        , @('COULD-NOT-RUN', 'no-content')
        , @('NOT-APPLICABLE', 'busy')
        , @('NOT-APPLICABLE', 'no-build')
        , @('COULD-NOT-RUN', 'no-hardware:edge')
        , @('COULD-NOT-RUN', 'no-hardware:moonlight-client')
        , @('NOT-APPLICABLE', 'foreground-refused')
        , @('COULD-NOT-RUN', 'needs-person')
        , @('COULD-NOT-RUN', 'not-selected')
        , @('NOT-APPLICABLE', 'limit')
        , @('NOT-APPLICABLE', 'lock')
    )
    foreach ($pair in $pairBad) {
        foreach ($pairMode in @($true, $false)) {
            try {
                Set-StepReasonRequired -Value $pairMode
                $pairCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $pair[0] -Reason $pair[1] }
                $pairLine = @(Get-StepLineProblems -Lines @("STEP 1 $($pair[0]) $($pair[1])") -Steps @('1'))
            }
            finally { Set-StepReasonRequired -Value $true }
            $pairFail = Get-StepFailProblem -Lines $pairCall.Lines -Id '1' -Result $pair[0] -Cause "the reason '$($pair[1])' goes with "
            if ($pairCall.Threw -or $pairFail.Length -gt 0) { $pairWrong.Add("$($pair[0]) $($pair[1]), mode ${pairMode}: threw=$($pairCall.Threw) '$($pairCall.Message)', $pairFail") }
            if ($pairLine.Count -ne 1 -or -not $pairLine[0].Contains($pair[1])) { $pairWrong.Add("line '$($pair[0]) $($pair[1])', mode ${pairMode}: $($pairLine.Count) problems [$($pairLine -join ' | ')], expected 1 that names the reason") }
        }
    }
    $pairLiteral = Get-StepAttempt { Write-StepResult -Id '1' -Result 'NOT-APPLICABLE' -Reason 'elevation-refused' }
    $pairLiteralFail = Get-StepFailProblem -Lines $pairLiteral.Lines -Id '1' -Result 'NOT-APPLICABLE' -Cause 'not on the list'
    if ($pairLiteral.Threw -or $pairLiteralFail.Length -gt 0) { $pairWrong.Add("elevation-refused: threw=$($pairLiteral.Threw), $pairLiteralFail") }
    $pairLiteralLine = @(Get-StepLineProblems -Lines @('STEP 1 NOT-APPLICABLE elevation-refused') -Steps @('1'))
    if ($pairLiteralLine.Count -ne 1) { $pairWrong.Add("the line with elevation-refused: $($pairLiteralLine.Count) problems, expected 1") }
    $pairGoodList = @(
        , @('NOT-APPLICABLE', 'no-content')
        , @('COULD-NOT-RUN', 'foreground-refused')
        , @('COULD-NOT-RUN', 'no-build')
        , @('NOT-APPLICABLE', 'no-hardware:moonlight-client')
        , @('NOT-APPLICABLE', 'no-hardware:edge')
    )
    foreach ($pairGood in $pairGoodList) {
        $pairCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $pairGood[0] -Reason $pairGood[1] }
        $pairLine = @(Get-StepLineProblems -Lines $pairCall.Lines -Steps @('1'))
        if ($pairCall.Threw -or ($pairCall.Lines -join '|') -cne "STEP 1 $($pairGood[0]) $($pairGood[1])" -or $pairLine.Count -ne 0) { $pairWrong.Add("$($pairGood[0]) $($pairGood[1]): threw=$($pairCall.Threw), lines [$($pairCall.Lines -join ' | ')], problems $($pairLine.Count)") }
    }
    Report -Name 'step-reason-pairs' -Ok ($pairWrong.Count -eq 0) -Detail ($pairWrong -join '; ')

    # Get-StepReasonResult: the table, one result for each reason; a reason that is not on the list, an empty reason and a spelling that is not exact give ''.
    $tableWrong = New-Object System.Collections.Generic.List[string]
    $tableExpected = [ordered]@{
        'limit' = 'COULD-NOT-RUN'; 'no-session' = 'COULD-NOT-RUN'; 'no-profile' = 'COULD-NOT-RUN'; 'lock' = 'COULD-NOT-RUN'; 'busy' = 'COULD-NOT-RUN'
        'locked' = 'COULD-NOT-RUN'; 'user-returned' = 'COULD-NOT-RUN'; 'foreground-refused' = 'COULD-NOT-RUN'; 'no-build' = 'COULD-NOT-RUN'; 'not-under-runner' = 'COULD-NOT-RUN'
        'needs-person' = 'NOT-APPLICABLE'; 'not-selected' = 'NOT-APPLICABLE'; 'no-content' = 'NOT-APPLICABLE'
        'no-hardware:hdcp' = 'NOT-APPLICABLE'; 'no-hardware:moonlight-client' = 'NOT-APPLICABLE'; 'no-hardware:edge' = 'NOT-APPLICABLE'
    }
    foreach ($tableReason in $tableExpected.Keys) {
        $tableGot = Get-StepReasonResult -Reason $tableReason
        if ($tableGot -cne $tableExpected[$tableReason]) { $tableWrong.Add("'$tableReason' -> '$tableGot', expected '$($tableExpected[$tableReason])'") }
    }
    # A hashtable ignores case, so the spellings that are not exact are a list.
    foreach ($tableBad in @('dark', '', 'elevation-refused', 'No-Content', 'no-hardware:', 'No-Hardware:hdcp', "no-hardware:hdcp`n", 'busy ', 'LIMIT')) {
        $tableGot = Get-StepReasonResult -Reason $tableBad
        if ($tableGot -cne '') { $tableWrong.Add("'$tableBad' -> '$tableGot', expected ''") }
    }
    if ((Get-StepReasonResult) -cne '') { $tableWrong.Add('no argument -> not an empty string') }
    Report -Name 'get-step-reason-result' -Ok ($tableWrong.Count -eq 0) -Detail ($tableWrong -join '; ')

    $requireWrong = New-Object System.Collections.Generic.List[string]
    foreach ($requireResult in @('NOT-APPLICABLE', 'COULD-NOT-RUN')) {
        foreach ($requireBad in @($null, 'dark')) {
            $requireCall = if ($null -eq $requireBad) { Get-StepAttempt { Write-StepResult -Id '1' -Result $requireResult -RequireReason } } else { Get-StepAttempt { Write-StepResult -Id '1' -Result $requireResult -Reason $requireBad -RequireReason } }
            $requireCause = if ($null -eq $requireBad) { 'needs a reason' } else { 'is not on the list' }
            $requireFail = Get-StepFailProblem -Lines $requireCall.Lines -Id '1' -Result $requireResult -Cause $requireCause
            if ($requireCall.Threw -or $requireFail.Length -gt 0) { $requireWrong.Add("$requireResult reason '$requireBad': threw=$($requireCall.Threw), $requireFail") }
        }
        # Ticket 6.23: one result for each reason, so each result has its own good reasons, and the reason of the other result is refused with -RequireReason too.
        $requireGoodReasons = if ($requireResult -ceq 'NOT-APPLICABLE') { @('needs-person', 'no-hardware:hdcp', 'no-content') } else { @('limit', 'foreground-refused', 'no-build') }
        $requireOtherReasons = if ($requireResult -ceq 'NOT-APPLICABLE') { @('limit', 'busy', 'no-build') } else { @('needs-person', 'no-hardware:hdcp', 'no-content') }
        foreach ($requireOther in $requireOtherReasons) {
            $requireCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $requireResult -Reason $requireOther -RequireReason }
            $requireFail = Get-StepFailProblem -Lines $requireCall.Lines -Id '1' -Result $requireResult -Cause "the reason '$requireOther' goes with "
            if ($requireCall.Threw -or $requireFail.Length -gt 0) { $requireWrong.Add("$requireResult reason '$requireOther' (the other result's reason): threw=$($requireCall.Threw), $requireFail") }
        }
        foreach ($requireGood in $requireGoodReasons) {
            $requireCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $requireResult -Reason $requireGood -RequireReason }
            $requireProblems = @(Get-StepLineProblems -Lines $requireCall.Lines -Steps @('1') -RequireReason)
            if ($requireCall.Threw -or ($requireCall.Lines -join '|') -cne "STEP 1 $requireResult $requireGood" -or $requireProblems.Count -ne 0) { $requireWrong.Add("$requireResult $requireGood : threw=$($requireCall.Threw), lines [$($requireCall.Lines -join ' | ')], problems $($requireProblems.Count)") }
        }
    }
    foreach ($noReasonResult in @('PASS', 'FAIL')) {
        $requireCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $noReasonResult -RequireReason }
        if ($requireCall.Threw -or ($requireCall.Lines -join '|') -cne "STEP 1 $noReasonResult") { $requireWrong.Add("$noReasonResult with -RequireReason: threw=$($requireCall.Threw), lines [$($requireCall.Lines -join ' | ')]") }
    }
    Report -Name 'write-step-result-require-reason' -Ok ($requireWrong.Count -eq 0) -Detail ($requireWrong -join '; ')

    $settingWrong = New-Object System.Collections.Generic.List[string]
    try {
        Set-StepReasonRequired -Value $false
        foreach ($settingResult in @('NOT-APPLICABLE', 'COULD-NOT-RUN')) {
            $settingCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $settingResult }
            if ($settingCall.Threw -or ($settingCall.Lines -join '|') -cne "STEP 1 $settingResult") { $settingWrong.Add("setting off, $settingResult with no reason: threw=$($settingCall.Threw), lines [$($settingCall.Lines -join ' | ')]") }
            $settingProblems = @(Get-StepLineProblems -Lines @("STEP 1 $settingResult") -Steps @('1'))
            if ($settingProblems.Count -ne 0) { $settingWrong.Add("setting off, line 'STEP 1 $settingResult': $($settingProblems.Count) problems, expected 0") }
        }
        $settingGood = Get-StepAttempt { Write-StepResult -Id '1' -Result 'COULD-NOT-RUN' -Reason 'limit' }
        if ($settingGood.Threw -or ($settingGood.Lines -join '|') -cne 'STEP 1 COULD-NOT-RUN limit') { $settingWrong.Add("setting off, a reason from the list: threw=$($settingGood.Threw), lines [$($settingGood.Lines -join ' | ')]") }
    }
    finally { Set-StepReasonRequired -Value $true }
    $settingAfter = Get-StepAttempt { Write-StepResult -Id '1' -Result 'NOT-APPLICABLE' }
    $settingFail = Get-StepFailProblem -Lines $settingAfter.Lines -Id '1' -Result 'NOT-APPLICABLE' -Cause 'needs a reason'
    if ($settingAfter.Threw -or $settingFail.Length -gt 0) { $settingWrong.Add("after the finally: threw=$($settingAfter.Threw), $settingFail (the mode must be on again)") }
    if (@(Get-StepLineProblems -Lines @('STEP 1 NOT-APPLICABLE') -Steps @('1')).Count -ne 1) { $settingWrong.Add('after the finally: Get-StepLineProblems does not report a line with no reason') }
    Report -Name 'write-step-result-require-reason-setting' -Ok ($settingWrong.Count -eq 0) -Detail ($settingWrong -join '; ')

    $badRequired = New-Object System.Collections.Generic.List[string]
    foreach ($badRequiredReason in @('dark', 'no-hardware:', 'No-Hardware:hdcp')) {
        foreach ($badRequiredMode in @($true, $false)) {
            $badRequiredCall = if ($badRequiredMode) { Get-StepAttempt { Write-StepResult -Id '1' -Result 'NOT-APPLICABLE' -Reason $badRequiredReason -RequireReason } } else { Get-StepAttempt { Write-StepResult -Id '1' -Result 'COULD-NOT-RUN' -Reason $badRequiredReason } }
            $badRequiredResult = if ($badRequiredMode) { 'NOT-APPLICABLE' } else { 'COULD-NOT-RUN' }
            $badRequiredFail = Get-StepFailProblem -Lines $badRequiredCall.Lines -Id '1' -Result $badRequiredResult -Cause 'is not on the list'
            if ($badRequiredCall.Threw -or $badRequiredFail.Length -gt 0) { $badRequired.Add("'$badRequiredReason' with -RequireReason=${badRequiredMode}: threw=$($badRequiredCall.Threw), $badRequiredFail") }
        }
    }
    Report -Name 'write-step-result-bad-reason-required' -Ok ($badRequired.Count -eq 0) -Detail ("wrong: [$($badRequired -join '; ')]")

    # Ticket 6.22 (AD-22): not-selected is on the list. It comes from the parameters of the call, so it is a valid reason with NOT-APPLICABLE,
    # with and without -RequireReason. It is refused with PASS and FAIL. Ticket 6.23: it does not go with COULD-NOT-RUN (one result for each reason).
    # Backlog-50: with COULD-NOT-RUN, and with a spelling that is not exact, the step is written as FAIL with a PROBLEM line.
    $selectedWrong = New-Object System.Collections.Generic.List[string]
    foreach ($selectedResult in @('NOT-APPLICABLE', 'COULD-NOT-RUN')) {
        $selectedPlain = Get-StepAttempt { Write-StepResult -Id '1' -Result $selectedResult -Reason 'not-selected' }
        $selectedStrict = Get-StepAttempt { Write-StepResult -Id '1' -Result $selectedResult -Reason 'not-selected' -RequireReason }
        foreach ($selectedCall in @($selectedPlain, $selectedStrict)) {
            if ($selectedResult -ceq 'COULD-NOT-RUN') {
                # Ticket 6.23: not-selected goes with NOT-APPLICABLE only.
                $selectedFail = Get-StepFailProblem -Lines $selectedCall.Lines -Id '1' -Result $selectedResult -Cause "the reason 'not-selected' goes with NOT-APPLICABLE"
                if ($selectedCall.Threw -or $selectedFail.Length -gt 0) { $selectedWrong.Add("COULD-NOT-RUN not-selected: threw=$($selectedCall.Threw), $selectedFail") }
                continue
            }
            $selectedProblems = @(Get-StepLineProblems -Lines $selectedCall.Lines -Steps @('1') -RequireReason)
            if ($selectedCall.Threw -or ($selectedCall.Lines -join '|') -cne "STEP 1 $selectedResult not-selected" -or $selectedProblems.Count -ne 0) { $selectedWrong.Add("$selectedResult not-selected : threw=$($selectedCall.Threw), lines [$($selectedCall.Lines -join ' | ')], problems $($selectedProblems.Count)") }
        }
        foreach ($selectedBad in @('Not-Selected', 'not-selected ', 'not selected', 'notselected')) {
            $selectedBadCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $selectedResult -Reason $selectedBad }
            $selectedBadFail = Get-StepFailProblem -Lines $selectedBadCall.Lines -Id '1' -Result $selectedResult -Cause "the reason '$selectedBad' is not on the list"
            if ($selectedBadCall.Threw -or $selectedBadFail.Length -gt 0) { $selectedWrong.Add("$selectedResult '$selectedBad': threw=$($selectedBadCall.Threw), $selectedBadFail") }
        }
    }
    foreach ($selectedNoReasonResult in @('PASS', 'FAIL')) {
        $selectedBadCall = Get-StepAttempt { Write-StepResult -Id '1' -Result $selectedNoReasonResult -Reason 'not-selected' }
        if (-not $selectedBadCall.Threw -or $selectedBadCall.Lines.Count -gt 0) { $selectedWrong.Add("$selectedNoReasonResult not-selected: threw=$($selectedBadCall.Threw), printed $($selectedBadCall.Lines.Count)") }
    }
    Report -Name 'write-step-result-not-selected' -Ok ($selectedWrong.Count -eq 0) -Detail ($selectedWrong -join '; ')

    # Get-StopReason: real texts for the 27 rows of the table (32 texts: the gate row, the foreground lock row and the process count row have more than one),
    # then the texts that have no row. Ticket 6.23 changed four rows of ticket 6.22 and added eight rows.
    $stopRows = @(
        , @('the Netflix limit screen is showing: too many screens in use', 'COULD-NOT-RUN', 'limit')
        , @('limit was seen at the start: too many screens in use', 'COULD-NOT-RUN', 'limit')
        , @('no Netflix session in profiles\netflix: the copy shows the login page', 'COULD-NOT-RUN', 'no-session')
        , @('no profiles\netflix to copy: the folder is missing', 'COULD-NOT-RUN', 'no-profile')
        , @('there is no Netflix profile to copy: the folder is missing', 'COULD-NOT-RUN', 'no-profile')
        , @('foreground.lock still held after 30 minutes', 'COULD-NOT-RUN', 'lock')
        , @('port 9222 is already listening; free it and retry', 'COULD-NOT-RUN', 'busy')
        , @('a browser already holds the profile folder', 'COULD-NOT-RUN', 'busy')
        , @('the stream host does not answer on port 47989', 'NOT-APPLICABLE', 'no-hardware:moonlight-host')
        , @('no pageHello within 30s: the page state is unreadable', 'FAIL', '')
        , @('restart: no pageHello within 30s: the page state is unreadable', 'FAIL', '')
        , @('no cdpConnected within 30s: the page did not connect', 'FAIL', '')
        , @('restart: no cdpConnected within 30s: the page did not connect', 'FAIL', '')
        , @('no cards within 20s (last screen: gate)', 'FAIL', '')
        , @('no gate and no cards within 20s (last screen: gate)', 'FAIL', '')
        , @('the gate has 2 tiles, so no tile 3', 'NOT-APPLICABLE', 'no-content')
        , @('the gate has 1 tile, so no tile 2', 'NOT-APPLICABLE', 'no-content')
        , @('a skip or next-episode button is showing at 12 s: the page cannot be read', 'NOT-APPLICABLE', 'no-content')
        , @('no title with 30 s left in the first 10 titles', 'NOT-APPLICABLE', 'no-content')
        , @('F1: the window did not come to the front (foreground lock)', 'COULD-NOT-RUN', 'foreground-refused')
        , @('F4: the keyboard did not open (foreground lock)', 'COULD-NOT-RUN', 'foreground-refused')
        , @('F5: the second window did not come to the front (foreground lock)', 'COULD-NOT-RUN', 'foreground-refused')
        , @('M1: Moonlight did not come to the front (foreground lock)', 'COULD-NOT-RUN', 'foreground-refused')
        , @('MediaStation.exe not found at C:\x\MediaStation.exe; build the app first', 'COULD-NOT-RUN', 'no-build')
        , @('Moonlight.exe not found under C:\Program Files\Moonlight Game Streaming', 'NOT-APPLICABLE', 'no-hardware:moonlight-client')
        , @('no moonlight entry in the real apps.json, so the check cannot start the client', 'NOT-APPLICABLE', 'no-hardware:moonlight-client')
        , @('the Moonlight client was not found: C:\x\Moonlight.exe', 'NOT-APPLICABLE', 'no-hardware:moonlight-client')
        , @('msedge.exe not found, so the page cannot be driven', 'NOT-APPLICABLE', 'no-hardware:edge')
        , @('Edge is not installed on this machine', 'NOT-APPLICABLE', 'no-hardware:edge')
        , @('elevation refused: the user did not accept the prompt', 'NOT-APPLICABLE', 'needs-person')
        , @('expected one MediaStation process, found 2.', 'COULD-NOT-RUN', 'busy')
        , @('expected one MediaStation process, found 12. Stop the others first', 'COULD-NOT-RUN', 'busy')
    )
    $stopWrong = New-Object System.Collections.Generic.List[string]
    foreach ($stopRow in $stopRows) {
        $stopGot = Get-StopReason -Text $stopRow[0]
        if ($stopGot.Result -cne $stopRow[1] -or $stopGot.Reason -cne $stopRow[2] -or $stopGot.Message -cne '') { $stopWrong.Add("'$($stopRow[0])' -> $($stopGot.Result) '$($stopGot.Reason)' message '$($stopGot.Message)', expected $($stopRow[1]) '$($stopRow[2])' and no message") }
        if ($stopRow[1] -cne 'FAIL') {
            $stopPrint = Get-StepAttempt { Write-StepResult -Id '1' -Result $stopGot.Result -Reason $stopGot.Reason -RequireReason }
            if ($stopPrint.Threw -or $stopPrint.Lines.Count -ne 1) { $stopWrong.Add("'$($stopRow[0])': Write-StepResult -RequireReason refused the pair: $($stopPrint.Message)") }
        }
    }
    if ($stopRows.Count -ne 32) { $stopWrong.Add("the case has $($stopRows.Count) texts, expected 32") }
    # Each row of the table has a text that does not fit it: no tile count, a foreground lock text of a step that is not F1, F4, F5 or M1, a count that is not a number.
    foreach ($stopUnknown in @('stand-in requested', '', $null, 'The Netflix limit screen is showing', 'Port 9222 is already listening', 'the gate has many tiles, so no tile 3', 'F2: x (foreground lock)', 'M1: x (foreground lock held)', 'no title with room', 'A skip or next-episode button is showing', 'MediaStation.exe was found', 'the MediaStation.exe not found', 'Moonlight.exe was found', 'Edge is installed', 'elevation was granted', 'expected one MediaStation process, found 0.', 'expected one MediaStation process, found 1.', 'expected one MediaStation process, found 02.', 'expected one MediaStation process, found many.')) {
        $stopGot = Get-StopReason -Text $stopUnknown
        if ($stopGot.Result -cne 'FAIL' -or $stopGot.Reason -cne '' -or $stopGot.Message.Length -eq 0 -or -not $stopGot.Message.Contains("'$stopUnknown'")) { $stopWrong.Add("'$stopUnknown' (no row) -> $($stopGot.Result) '$($stopGot.Reason)' message '$($stopGot.Message)'") }
    }
    Report -Name 'get-stop-reason-table' -Ok ($stopWrong.Count -eq 0) -Detail ($stopWrong -join '; ')

    # Write-UnfinishedSteps: the lines it prints, the ledger, and the refusals (a refusal prints nothing and leaves the ledger as it was).
    $unfinishedWrong = New-Object System.Collections.Generic.List[string]
    $unfinishedLedger = New-Object 'System.Collections.Generic.HashSet[string]'
    $unfinishedFirst = Get-StepAttempt { Write-StepResult -Id 'a' -Result 'PASS' -Ledger $unfinishedLedger }
    $unfinishedCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b', 'c', 'd') -Ledger $unfinishedLedger -InProgress 'b' -Reason 'limit' }
    $unfinishedProblems = @(Get-StepLineProblems -Lines (@($unfinishedFirst.Lines) + @($unfinishedCall.Lines)) -Steps @('a', 'b', 'c', 'd') -RequireReason)
    if ($unfinishedCall.Threw -or ($unfinishedCall.Lines -join '|') -cne 'STEP b FAIL|STEP c COULD-NOT-RUN limit|STEP d COULD-NOT-RUN limit' -or $unfinishedLedger.Count -ne 4 -or $unfinishedProblems.Count -ne 0) { $unfinishedWrong.Add("a step in progress and a reason: threw=$($unfinishedCall.Threw), lines [$($unfinishedCall.Lines -join ' | ')], ledger $($unfinishedLedger.Count), problems $($unfinishedProblems.Count)") }
    $unfinishedAgain = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b', 'c', 'd') -Ledger $unfinishedLedger -InProgress 'b' -Reason 'limit' }
    if ($unfinishedAgain.Threw -or $unfinishedAgain.Lines.Count -ne 0) { $unfinishedWrong.Add("a second call with a full ledger: threw=$($unfinishedAgain.Threw), printed $($unfinishedAgain.Lines.Count)") }

    $unfinishedLedger = New-Object 'System.Collections.Generic.HashSet[string]'
    $unfinishedCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b') -Ledger $unfinishedLedger -InProgress '' -Reason 'busy' }
    if ($unfinishedCall.Threw -or ($unfinishedCall.Lines -join '|') -cne 'STEP a COULD-NOT-RUN busy|STEP b COULD-NOT-RUN busy' -or $unfinishedLedger.Count -ne 2) { $unfinishedWrong.Add("no step in progress: threw=$($unfinishedCall.Threw), lines [$($unfinishedCall.Lines -join ' | ')], ledger $($unfinishedLedger.Count)") }

    foreach ($noReasonCall in @(@('b', ''), @('', ''))) {
        $unfinishedLedger = New-Object 'System.Collections.Generic.HashSet[string]'
        $unfinishedCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b', 'c') -Ledger $unfinishedLedger -InProgress $noReasonCall[0] -Reason $noReasonCall[1] }
        if ($unfinishedCall.Threw -or ($unfinishedCall.Lines -join '|') -cne 'STEP a FAIL|STEP b FAIL|STEP c FAIL' -or $unfinishedLedger.Count -ne 3) { $unfinishedWrong.Add("no reason, in progress '$($noReasonCall[0])': threw=$($unfinishedCall.Threw), lines [$($unfinishedCall.Lines -join ' | ')] (never COULD-NOT-RUN with no reason)") }
    }

    $unfinishedRefusals = [ordered]@{
        'a reason that is not on the list' = { Write-UnfinishedSteps -Steps @('a', 'b') -Ledger $unfinishedLedger -InProgress 'a' -Reason 'dark' }
        'a step in progress that is not a step' = { Write-UnfinishedSteps -Steps @('a', 'b') -Ledger $unfinishedLedger -InProgress 'z' -Reason 'limit' }
        'a step that is not a step id' = { Write-UnfinishedSteps -Steps @('a', 'b c') -Ledger $unfinishedLedger -InProgress 'a' -Reason 'limit' }
    }
    foreach ($refusalName in $unfinishedRefusals.Keys) {
        $unfinishedLedger = New-Object 'System.Collections.Generic.HashSet[string]'
        $unfinishedCall = Get-StepAttempt $unfinishedRefusals[$refusalName]
        if (-not $unfinishedCall.Threw -or $unfinishedCall.Lines.Count -gt 0 -or $unfinishedLedger.Count -ne 0 -or -not $unfinishedCall.Message.StartsWith('Write-UnfinishedSteps:', [StringComparison]::Ordinal)) { $unfinishedWrong.Add("${refusalName}: threw=$($unfinishedCall.Threw), printed $($unfinishedCall.Lines.Count), ledger $($unfinishedLedger.Count), message '$($unfinishedCall.Message)'") }
    }

    try {
        Set-StepReasonRequired -Value $true # the default; stated here so that this block reads as a case with the mode on
        $unfinishedLedger = New-Object 'System.Collections.Generic.HashSet[string]'
        $unfinishedFirst = Get-StepAttempt { Write-StepResult -Id 'a' -Result 'PASS' -Ledger $unfinishedLedger }
        $unfinishedCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b', 'c', 'd') -Ledger $unfinishedLedger -InProgress 'b' -Reason 'limit' }
        if ($unfinishedCall.Threw -or ($unfinishedCall.Lines -join '|') -cne 'STEP b FAIL|STEP c COULD-NOT-RUN limit|STEP d COULD-NOT-RUN limit') { $unfinishedWrong.Add("setting on: threw=$($unfinishedCall.Threw) '$($unfinishedCall.Message)', lines [$($unfinishedCall.Lines -join ' | ')]") }
        $unfinishedLedger = New-Object 'System.Collections.Generic.HashSet[string]'
        $unfinishedCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b') -Ledger $unfinishedLedger -InProgress 'a' -Reason '' }
        if ($unfinishedCall.Threw -or ($unfinishedCall.Lines -join '|') -cne 'STEP a FAIL|STEP b FAIL') { $unfinishedWrong.Add("setting on, no reason: threw=$($unfinishedCall.Threw) '$($unfinishedCall.Message)', lines [$($unfinishedCall.Lines -join ' | ')]") }
    }
    finally { Set-StepReasonRequired -Value $true }
    Report -Name 'write-unfinished-steps' -Ok ($unfinishedWrong.Count -eq 0) -Detail ($unfinishedWrong -join '; ')

    # Ticket 6.23 (AD-22, DW-496): the steps with no line after a stop get the result that goes with the reason of the stop. A reason of NOT-APPLICABLE
    # (no-content, needs-person, no-hardware:<kind>) gives NOT-APPLICABLE lines, a reason of COULD-NOT-RUN gives COULD-NOT-RUN lines, the step in progress
    # is FAIL, and not-selected is refused with the prefix and prints nothing.
    $naWrong = New-Object System.Collections.Generic.List[string]
    $naExpected = [ordered]@{
        'no-content' = @('', 'STEP a NOT-APPLICABLE no-content|STEP b NOT-APPLICABLE no-content|STEP c NOT-APPLICABLE no-content')
        'needs-person' = @('b', 'STEP a NOT-APPLICABLE needs-person|STEP b FAIL|STEP c NOT-APPLICABLE needs-person')
        'no-hardware:edge' = @('', 'STEP a NOT-APPLICABLE no-hardware:edge|STEP b NOT-APPLICABLE no-hardware:edge|STEP c NOT-APPLICABLE no-hardware:edge')
        'foreground-refused' = @('b', 'STEP a COULD-NOT-RUN foreground-refused|STEP b FAIL|STEP c COULD-NOT-RUN foreground-refused')
        'no-build' = @('', 'STEP a COULD-NOT-RUN no-build|STEP b COULD-NOT-RUN no-build|STEP c COULD-NOT-RUN no-build')
    }
    foreach ($naReason in $naExpected.Keys) {
        $naInProgress = $naExpected[$naReason][0]
        $naLedger = New-Object 'System.Collections.Generic.HashSet[string]'
        $naCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b', 'c') -Ledger $naLedger -InProgress $naInProgress -Reason $naReason }
        $naProblems = @(Get-StepLineProblems -Lines $naCall.Lines -Steps @('a', 'b', 'c') -RequireReason)
        if ($naCall.Threw -or ($naCall.Lines -join '|') -cne $naExpected[$naReason][1] -or $naLedger.Count -ne 3 -or $naProblems.Count -ne 0) { $naWrong.Add("reason '$naReason': threw=$($naCall.Threw) '$($naCall.Message)', lines [$($naCall.Lines -join ' | ')], ledger $($naLedger.Count), problems $($naProblems.Count)") }
    }
    # A step that has a line already keeps it: the lines before the stop stay, and the steps after it get the result of the reason.
    $naLedger = New-Object 'System.Collections.Generic.HashSet[string]'
    $naFirst = Get-StepAttempt { Write-StepResult -Id 'a' -Result 'PASS' -Ledger $naLedger }
    $naCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b', 'c') -Ledger $naLedger -InProgress '' -Reason 'no-content' }
    if ($naCall.Threw -or ($naCall.Lines -join '|') -cne 'STEP b NOT-APPLICABLE no-content|STEP c NOT-APPLICABLE no-content' -or $naLedger.Count -ne 3) { $naWrong.Add("a step with a line before the stop: threw=$($naCall.Threw), lines [$($naCall.Lines -join ' | ')], ledger $($naLedger.Count)") }
    # not-selected and a reason that is not on the list are refused: the exception has the prefix, nothing is printed, the ledger is as it was.
    foreach ($naRefusal in @('not-selected', 'elevation-refused', 'dark')) {
        $naLedger = New-Object 'System.Collections.Generic.HashSet[string]'
        $naCall = Get-StepAttempt { Write-UnfinishedSteps -Steps @('a', 'b') -Ledger $naLedger -InProgress '' -Reason $naRefusal }
        if (-not $naCall.Threw -or $naCall.Lines.Count -gt 0 -or $naLedger.Count -ne 0 -or -not $naCall.Message.StartsWith('Write-UnfinishedSteps:', [StringComparison]::Ordinal) -or -not $naCall.Message.Contains($naRefusal)) { $naWrong.Add("reason '$naRefusal': threw=$($naCall.Threw), printed $($naCall.Lines.Count), ledger $($naLedger.Count), message '$($naCall.Message)'") }
    }
    Report -Name 'write-unfinished-steps-not-applicable' -Ok ($naWrong.Count -eq 0) -Detail ($naWrong -join '; ')
    $checkLogFolder = Join-Path $temp 'check-log'
    [void](New-Item -ItemType Directory -Path $checkLogFolder)
    $checkLogUtf8 = New-Object System.Text.UTF8Encoding $false
    [System.IO.File]::WriteAllText((Join-Path $checkLogFolder 'mediastation-20260102.jsonl'), '{"msg":"third"}' + "`n" + '{ cut off' + "`n", $checkLogUtf8)
    [System.IO.File]::WriteAllText((Join-Path $checkLogFolder 'mediastation-20260101.jsonl'), '{"msg":"first"}' + "`n`n" + '{"msg":"second"}' + "`n", $checkLogUtf8)
    [System.IO.File]::WriteAllText((Join-Path $checkLogFolder 'other.jsonl'), '{"msg":"not a log"}' + "`n", $checkLogUtf8)
    $checkLogHeld = [System.IO.File]::Open((Join-Path $checkLogFolder 'mediastation-20260103.jsonl'), 'Create', 'Write', 'ReadWrite')
    try {
        $heldBytes = $checkLogUtf8.GetBytes('{"msg":"held"}' + "`n")
        $checkLogHeld.Write($heldBytes, 0, $heldBytes.Length)
        $checkLogHeld.Flush()
        $checkLogEntries = @(Read-CheckLog -Folder $checkLogFolder)
    }
    finally { $checkLogHeld.Dispose() }
    $checkLogNone = @(Read-CheckLog -Folder (Join-Path $temp 'no-such-log-folder'))
    Report -Name 'check-log-entries' -Ok (($checkLogEntries | ForEach-Object { $_.msg }) -join ',' -ceq 'first,second,third,held') -Detail ("messages: " + (($checkLogEntries | ForEach-Object { $_.msg }) -join ','))
    Report -Name 'check-log-no-folder' -Ok ($checkLogNone.Count -eq 0) -Detail "a folder that does not exist gave $($checkLogNone.Count) entries"

    $runLogDir = Join-Path $temp 'run-log-evidence'
    [void](New-Item -ItemType Directory -Path $runLogDir)
    Save-RunLog -Name 'k' -ProcessId 4242 -EvidenceDir $runLogDir
    Save-RunLog -Name 'k' -ProcessId 4242 -EvidenceDir $runLogDir
    $runLogFile = Join-Path $runLogDir 'run-k.jsonl'
    $runLogBytes = [System.IO.File]::ReadAllBytes($runLogFile)
    $runLogLines = @([System.IO.File]::ReadAllLines($runLogFile))
    Report -Name 'run-log-saved' -Ok ($runLogLines.Count -eq @(Get-RunEntries -ProcessId 4242 -ThroughOtherStarts -Raw).Count -and $runLogLines.Count -eq 4 -and $runLogLines[0] -ceq $sinceLines[0] -and -not ($runLogBytes[0] -eq 0xEF -and $runLogBytes[1] -eq 0xBB)) -Detail "lines $($runLogLines.Count), first byte $($runLogBytes[0])"

    # A task that does not exist: the Note line names it and the start fails; the cases do not start a real scheduled task.
    $missingTask = 'MediaStation-Check-NoSuchTask-' + [Guid]::NewGuid().ToString('N')
    $startTaskThrown = $null
    $startTaskText = Get-HostText -Output @(& { try { Start-TestTask -TaskName $missingTask } catch { $script:startTaskThrown = $_.Exception.Message } } 6>&1)
    Report -Name 'start-test-task-missing' -Ok ($null -ne $startTaskThrown -and $startTaskText.Count -eq 1 -and $startTaskText[0] -like "* Start-ScheduledTask $missingTask") -Detail "threw '$startTaskThrown', note [$($startTaskText -join ' | ')]"

    # Ticket 11.5: the rule of the five *Dropped entries and what an adoption window leaves in a log.
    function New-Entry { param([string]$Msg, [string]$Level, [hashtable]$Data) return ([ordered]@{ msg = $Msg; level = $Level; data = $Data } | ConvertTo-Json -Depth 4 | ConvertFrom-Json) }
    $dropOk = @(
        (New-Entry 'pageActionDropped' 'info' @{ appId = 'a'; result = 'noRuntime'; reason = 'adoptionPending' }),
        (New-Entry 'pageBackDropped' 'warn' @{ appId = 'a'; result = 'version'; reason = 'version' }),
        (New-Entry 'pagePrepareCloseDropped' 'info' @{ appId = 'a'; result = 'noChannel'; reason = 'noChannel' }),
        (New-Entry 'pagePauseDropped' 'warn' @{ appId = 'a'; result = 'sendFailed'; reason = 'sendFailed' }),
        (New-Entry 'appStateChanged' 'info' @{ appId = 'a'; to = 'foreground' })
    )
    Report -Name 'drop-entry-rule-accepts' -Ok (@(Get-DropEntryProblems -Entries $dropOk).Count -eq 0) -Detail ((Get-DropEntryProblems -Entries $dropOk) -join '; ')
    $dropBad = @{
        'no-result' = (New-Entry 'pageOskDropped' 'info' @{ appId = 'a'; reason = 'adoptionPending' })
        'warn-with-adoption' = (New-Entry 'pageActionDropped' 'warn' @{ appId = 'a'; result = 'noSession'; reason = 'adoptionPending' })
        'adoption-for-a-live-page' = (New-Entry 'pageBackDropped' 'info' @{ appId = 'a'; result = 'version'; reason = 'adoptionPending' })
        'reason-is-not-the-result' = (New-Entry 'pagePauseDropped' 'warn' @{ appId = 'a'; result = 'noChannel'; reason = 'sendFailed' })
        'empty-result' = (New-Entry 'pagePrepareCloseDropped' 'warn' @{ appId = 'a'; result = ''; reason = 'noSession' })
    }
    foreach ($name in $dropBad.Keys) {
        Report -Name "drop-entry-rule-refuses-$name" -Ok (@(Get-DropEntryProblems -Entries @($dropBad[$name])).Count -eq 1) -Detail "problems: $(@(Get-DropEntryProblems -Entries @($dropBad[$name])) -join '; ')"
    }
    $windowClean = @(
        (New-Entry 'appStateChanged' 'info' @{ appId = 'a'; from = 'starting'; to = 'foreground' }),
        (New-Entry 'backTimeout' 'info' @{ appId = 'a'; cmdId = 4; reason = 'adoptionPending' }),
        (New-Entry 'pageActionDropped' 'info' @{ appId = 'a'; result = 'noRuntime'; reason = 'adoptionPending' }),
        (New-Entry 'pauseResolved' 'info' @{ appId = 'a'; outcome = 'dropped'; reason = 'adoptionPending' }),
        (New-Entry 'backTimeout' 'warn' @{ appId = 'other'; cmdId = 5 })
    )
    $clean = Get-AdoptionWindowProblems -Entries $windowClean -AppId 'a'
    Report -Name 'adoption-window-clean' -Ok (@($clean.Problems).Count -eq 0 -and $clean.Branch -ceq 'starting' -and $clean.BackTimeouts -eq 1 -and $clean.Dropped -eq 1) -Detail ("problems [{0}] branch {1} back {2} dropped {3}" -f (@($clean.Problems) -join '; '), $clean.Branch, $clean.BackTimeouts, $clean.Dropped)
    $resumed = Get-AdoptionWindowProblems -Entries @((New-Entry 'appStateChanged' 'info' @{ appId = 'a'; from = 'background'; to = 'foreground' })) -AppId 'a'
    $none = Get-AdoptionWindowProblems -Entries @((New-Entry 'appStateChanged' 'info' @{ appId = 'a'; from = 'notRunning'; to = 'background' })) -AppId 'a'
    Report -Name 'adoption-window-branches' -Ok ($resumed.Branch -ceq 'resumed' -and $none.Branch -ceq 'none') -Detail "resumed $($resumed.Branch), none $($none.Branch)"
    $windowBad = @{
        'warn-back-timeout' = @((New-Entry 'backTimeout' 'warn' @{ appId = 'a'; cmdId = 4 }))
        'info-back-timeout-without-reason' = @((New-Entry 'backTimeout' 'info' @{ appId = 'a'; cmdId = 4 }))
        'warn-pause-resolved' = @((New-Entry 'pauseResolved' 'warn' @{ appId = 'a'; outcome = 'timeout' }))
        'warn-close-resolved' = @((New-Entry 'closeResolved' 'warn' @{ appId = 'a'; outcome = 'timeout' }))
        'warn-dropped' = @((New-Entry 'pageBackDropped' 'warn' @{ appId = 'a'; result = 'noRuntime'; reason = 'noRuntime' }))
        'window-expired' = @((New-Entry 'adoptionWindowExpired' 'warn' @{ appId = 'a' }))
    }
    foreach ($name in $windowBad.Keys) {
        $found = Get-AdoptionWindowProblems -Entries $windowBad[$name] -AppId 'a'
        Report -Name "adoption-window-refuses-$name" -Ok (@($found.Problems).Count -ge 1) -Detail 'the rule let the entry through'
    }
    # Ticket 11.5 (AD-13 "Wlasne CDP kontroli"): the slow start page of a check is a document held by an interceptor in the check's own browser.
    $driverApp = Join-Path $temp 'slow-app'
    $manifestPath = Write-SlowPageDriver -AppDir $driverApp -Service 'slow-check'
    $written = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $fixture = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures\slow-page-driver.manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    # Compared after parsing, not byte for byte: ConvertTo-Json of Windows PowerShell 5.1 and of 7 indent differently.
    $sameKeys = ((@($written.PSObject.Properties.Name) | Sort-Object) -join ',') -ceq ((@($fixture.PSObject.Properties.Name) | Sort-Object) -join ',')
    $sameValues = ($written.service -ceq $fixture.service) -and ($written.startUrl -ceq $fixture.startUrl) -and ($written.driverVersion -ceq $fixture.driverVersion) -and ((@($written.matches) -join '|') -ceq (@($fixture.matches) -join '|'))
    Report -Name 'slow-page-driver-matches-fixture' -Ok ($manifestPath -like '*page\drivers\slow-check\manifest.json' -and $sameKeys -and $sameValues -and $written.startUrl -ceq ((Get-SlowPageOrigin -Service 'slow-check') + '/')) -Detail ("written " + ($written | ConvertTo-Json -Compress) + ", fixture " + ($fixture | ConvertTo-Json -Compress))

    function Get-SourceBrowserArguments {
        # BrowserLaunch.BuildArguments evaluated from its source (the way tools/bug23-monitor.ps1 does): each item of the collection expression is a string
        # literal, ProfileArgument(profileDir), DebuggingPortArgument(cdpPort) or InitialUrl. An item of another form gives `?<item>`, so a change there fails the case.
        param([string]$SourcePath, [string]$ProfileDir, [int]$Port)
        if (-not (Test-Path -LiteralPath $SourcePath)) { return $null }
        $source = [System.IO.File]::ReadAllText($SourcePath)
        $initial = [regex]::Match($source, 'const string InitialUrl = "([^"]*)";')
        $build = [regex]::Match($source, 'BuildArguments\(string profileDir, int cdpPort\)[\s\S]*?return\s*\[([\s\S]*?)\];')
        if (-not $build.Success) { return , @('?no BuildArguments') }
        $items = New-Object System.Collections.Generic.List[string]
        foreach ($raw in ($build.Groups[1].Value -split ',')) {
            $item = $raw.Trim()
            if ($item.Length -eq 0) { continue }
            if ($item -match '^"([^"]*)"$') { $items.Add($Matches[1]) }
            elseif ($item -eq 'ProfileArgument(profileDir)') { $items.Add("--user-data-dir=$ProfileDir") }
            elseif ($item -eq 'DebuggingPortArgument(cdpPort)') { $items.Add("--remote-debugging-port=$Port") }
            elseif ($item -eq 'InitialUrl' -and $initial.Success) { $items.Add($initial.Groups[1].Value) }
            else { $items.Add("?$item") }
        }
        return , $items.ToArray()
    }
    $launchSource = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\MediaStation.App\Hosts\Browser\BrowserLaunch.cs'
    $fromSource = Get-SourceBrowserArguments -SourcePath $launchSource -ProfileDir 'C:\p\x' -Port 9228
    if ($null -eq $fromSource) { $fromSource = @() }
    $checkArguments = @(Get-CheckBrowserArguments -ProfileDir 'C:\p\x' -Port 9228)
    Report -Name 'check-browser-arguments-match-source' -Ok ($fromSource.Count -gt 0 -and $fromSource.Count -eq $checkArguments.Count -and ($fromSource -join "`n") -ceq ($checkArguments -join "`n")) -Detail ("source [" + ($fromSource -join ' ') + "], check [" + ($checkArguments -join ' ') + "]")

    # A browser the check starts is refused, with nothing started, outside the check's folder, on a port of the user's apps.json and on a listening port.
    $browserFolder = Join-Path $temp 'browser-check'
    $userConfig = Join-Path $temp 'user-config'
    [void](New-Item -ItemType Directory -Path $userConfig)
    [System.IO.File]::WriteAllText((Join-Path $userConfig 'apps.json'), '{"apps":[{"id":"user-tile","cdpPort":9399},{"id":"no-port"}]}', (New-Object System.Text.UTF8Encoding $false))
    $portListener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
    $portListener.Start()
    try {
        $listeningPort = ([System.Net.IPEndPoint]$portListener.LocalEndpoint).Port
        $refusals = [ordered]@{
            'profile-outside-the-folder' = @{ profile = (Join-Path $temp 'elsewhere\profile'); port = 9228; message = '*outside the check*' }
            'profile-with-a-dotdot-segment' = @{ profile = (Join-Path $browserFolder '..\elsewhere\profile'); port = 9228; message = '*outside the check*' }
            'port-of-the-user-apps' = @{ profile = (Join-Path $browserFolder 'profile'); port = 9399; message = '*apps.json*' }
            'listening-port' = @{ profile = (Join-Path $browserFolder 'profile'); port = $listeningPort; message = '*already listening*' }
        }
        foreach ($name in $refusals.Keys) {
            $case = $refusals[$name]
            $thrown = ''
            try { [void](Start-CheckBrowser -EdgeExe 'C:\no-such-folder\msedge.exe' -ProfileDir $case.profile -Port $case.port -CheckFolder $browserFolder -UserConfigDir $userConfig) } catch { $thrown = $_.Exception.Message }
            Report -Name "start-check-browser-refuses-$name" -Ok ($thrown -like $case.message -and -not (Test-Path -LiteralPath $case.profile)) -Detail "thrown '$thrown', profile created $(Test-Path -LiteralPath $case.profile)"
        }
    }
    finally { $portListener.Stop() }

    # What the interceptor holds: a document of its origin on any path, in any case; everything else it lets through.
    $pausedCases = [ordered]@{
        'hold-the-start-page' = @('https://slow-check.mediastation.invalid/', 'Document', 'hold')
        'hold-another-path' = @('https://slow-check.mediastation.invalid/a/b?c=1', 'Document', 'hold')
        'hold-another-case' = @('HTTPS://Slow-Check.MediaStation.Invalid/X', 'Document', 'hold')
        'continue-another-origin' = @('https://other.mediastation.invalid/', 'Document', 'continue')
        'continue-http-of-the-host' = @('http://slow-check.mediastation.invalid/', 'Document', 'continue')
        'continue-another-port' = @('https://slow-check.mediastation.invalid:8443/', 'Document', 'continue')
        'continue-a-host-with-a-suffix' = @('https://slow-check.mediastation.invalid.example/', 'Document', 'continue')
        'continue-an-image' = @('https://slow-check.mediastation.invalid/x.png', 'Image', 'continue')
        'continue-a-bad-url' = @('not a url', 'Document', 'continue')
    }
    foreach ($name in $pausedCases.Keys) {
        $case = $pausedCases[$name]
        $action = Get-FetchPausedAction -Url $case[0] -ResourceType $case[1] -Origin $slowOrigin
        Report -Name "fetch-paused-action-$name" -Ok ($action -ceq $case[2]) -Detail "$($case[0]) as $($case[1]): $action, expected $($case[2])"
    }

    # Ticket 4.6 (DW-409), ticket 4.21: the one choice of the page target. The cases are the table tools/fixtures/cdp-targets.json, the same one that
    # tools/cdp.test.mjs runs on selectPageTarget of tools/cdp.mjs. ConvertFrom-Json gives $null for "targets": null and an empty array for [] in both editions.
    $targetRows = @()
    $tableProblems = @()
    try {
        $table = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures\cdp-targets.json') -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
        if ($null -ne $table.cases) { $targetRows = @($table.cases) }
    }
    catch { $tableProblems += "the table cannot be read: $($_.Exception.Message)" }
    if ($targetRows.Count -eq 0) { $tableProblems += 'the table has no case' }
    $seenNames = @{}
    $nullRows = 0
    $runRows = @()
    foreach ($row in $targetRows) {
        $name = [string]$row.name
        $fields = @($row.PSObject.Properties.Name)
        if ($name -cnotmatch '^[a-z0-9-]+$') { $tableProblems += "bad name '$name'"; continue }
        if ($seenNames.ContainsKey($name)) { $tableProblems += "the name '$name' is twice"; continue }
        $seenNames[$name] = $true
        $runRows += $row
        if ($fields -cnotcontains 'targets' -or ($null -ne $row.targets -and $row.targets -isnot [array])) { $tableProblems += "${name}: 'targets' is neither null nor a list" }
        elseif ($null -eq $row.targets) { $nullRows++ }
        if (($fields -ccontains 'expect') -eq ($fields -ccontains 'error')) { $tableProblems += "${name}: not exactly one of 'expect' and 'error'" }
        elseif ($fields -ccontains 'expect') {
            if (@($row.targets | Where-Object { $null -ne $_ -and $_.id -ceq $row.expect }).Count -ne 1) { $tableProblems += "${name}: 'expect' is not the id of one target" }
        }
        elseif ($row.error -isnot [string] -or $row.error -eq '') { $tableProblems += "${name}: 'error' is no text" }
    }
    if ($targetRows.Count -gt 0 -and $nullRows -eq 0) { $tableProblems += "no row with 'targets': null" }
    Report -Name 'select-cdp-page-target-table' -Ok ($tableProblems.Count -eq 0) -Detail ($tableProblems -join '; ')
    foreach ($row in $runRows) {
        $picked = $null
        $pickError = ''
        try { $picked = Select-CdpPageTarget -Targets $row.targets } catch { $pickError = $_.Exception.Message }
        if (@($row.PSObject.Properties.Name) -ccontains 'expect') {
            $wanted = @($row.targets | Where-Object { $null -ne $_ -and $_.id -ceq $row.expect })
            $ok = $null -ne $picked -and $wanted.Count -eq 1 -and $picked.id -ceq $row.expect -and $picked.webSocketDebuggerUrl -ceq $wanted[0].webSocketDebuggerUrl
            $detail = "picked '$($picked.id)', expected '$($row.expect)', error '$pickError'"
        }
        else {
            $ok = $null -eq $picked -and $row.error -is [string] -and $row.error -ne '' -and $pickError.Contains($row.error)
            $detail = "picked '$($picked.id)', error '$pickError', expected an error with '$($row.error)'"
        }
        Report -Name "select-cdp-page-target-$($row.name)" -Ok $ok -Detail $detail
    }
    # The list as the text of /json/list, parsed in this edition: the same target as for the objects (Windows PowerShell 5.1 gives the array as one object).
    $listText = '[{"id":"sync","type":"page","title":"","url":"edge://sync-confirmation-dialog/","webSocketDebuggerUrl":"ws://127.0.0.1:1/devtools/page/sync"},{"id":"bg","type":"background_page","title":"","url":"chrome-extension://abc/bg.html","webSocketDebuggerUrl":"ws://127.0.0.1:1/devtools/page/bg"},{"id":"blank","type":"page","title":"","url":"about:blank","webSocketDebuggerUrl":"ws://127.0.0.1:1/devtools/page/blank"}]'
    $fromJson = $null
    $fromJsonError = ''
    try { $fromJson = Select-CdpPageTarget -Targets ($listText | ConvertFrom-Json) } catch { $fromJsonError = $_.Exception.Message }
    Report -Name 'select-cdp-page-target-from-json' -Ok ($null -ne $fromJson -and $fromJson.id -ceq 'blank' -and $fromJson.webSocketDebuggerUrl -ceq 'ws://127.0.0.1:1/devtools/page/blank') -Detail "picked '$($fromJson.id)', error '$fromJsonError'"

    # Ticket 6.9 (DW-467): the rule of the interceptor, Select-SinglePageTarget. Exactly one page that is not edge:// or devtools://, else an error. The table is here and not in
    # tools/fixtures/cdp-targets.json: that table is the rule of Select-CdpPageTarget, which does not change.
    function New-CdpTarget {
        param([string]$Id, [string]$Type = 'page', $Url)
        return [pscustomobject]@{ id = $Id; type = $Type; title = ''; url = $Url; webSocketDebuggerUrl = "ws://127.0.0.1:1/devtools/page/$Id" }
    }
    $singleBlank = New-CdpTarget -Id 'blank' -Url 'about:blank'
    $singleService = New-CdpTarget -Id 'service' -Url 'https://www.netflix.com/browse'
    $singleRows = [ordered]@{
        'one-blank-page' = @{ targets = @($singleBlank); expect = 'blank' }
        'one-service-page' = @{ targets = @($singleService); expect = 'service' }
        'blank-and-a-service-page' = @{ targets = @($singleBlank, $singleService); error = 'no single page target among 2 targets (2 pages' }
        'two-service-pages' = @{ targets = @($singleService, (New-CdpTarget -Id 'second' -Url 'https://www.netflix.com/title/1')); error = 'no single page target among 2 targets (2 pages' }
        'empty-list' = @{ targets = @(); error = 'no single page target among 0 targets (0 pages' }
        'null-list' = @{ targets = $null; error = 'no single page target among 0 targets (0 pages' }
        'no-page-type' = @{ targets = @((New-CdpTarget -Id 'worker' -Type 'service_worker' -Url 'https://www.netflix.com/sw.js'), (New-CdpTarget -Id 'bg' -Type 'background_page' -Url 'chrome-extension://abc/bg.html')); error = 'no single page target among 2 targets (0 pages' }
        'pages-that-do-not-count' = @{
            targets = @((New-CdpTarget -Id 'sync' -Url 'edge://sync-confirmation-dialog/'), (New-CdpTarget -Id 'tools' -Url 'devtools://devtools/bundled/inspector.html'), (New-CdpTarget -Id 'upper' -Type 'Page' -Url 'about:blank'),
                (New-CdpTarget -Id 'nourl' -Url $null), (New-CdpTarget -Id 'frame' -Type 'iframe' -Url 'about:blank'), $null, $singleBlank)
            expect = 'blank'
        }
        'only-edge-pages' = @{ targets = @((New-CdpTarget -Id 'newtab' -Url 'edge://newtab/')); error = 'no single page target among 1 targets (0 pages' }
    }
    foreach ($name in $singleRows.Keys) {
        $row = $singleRows[$name]
        $picked = $null
        $pickError = ''
        try { $picked = Select-SinglePageTarget -Targets $row.targets } catch { $pickError = $_.Exception.Message }
        if ($row.ContainsKey('expect')) {
            $ok = $null -ne $picked -and $picked.id -ceq $row.expect -and $picked.webSocketDebuggerUrl -ceq "ws://127.0.0.1:1/devtools/page/$($row.expect)"
            $detail = "picked '$($picked.id)', expected '$($row.expect)', error '$pickError'"
        }
        else {
            $ok = $null -eq $picked -and $pickError.Contains($row.error)
            $detail = "picked '$($picked.id)', error '$pickError', expected an error with '$($row.error)'"
        }
        Report -Name "select-single-page-target-$name" -Ok $ok -Detail $detail
    }
    # The list as the text of /json/list ($listText above: the sync dialog, a background page and one `about:blank`), parsed in this edition: the same target as for the objects.
    $singleFromJson = $null
    $singleFromJsonError = ''
    try { $singleFromJson = Select-SinglePageTarget -Targets ($listText | ConvertFrom-Json) } catch { $singleFromJsonError = $_.Exception.Message }
    Report -Name 'select-single-page-target-from-json' -Ok ($null -ne $singleFromJson -and $singleFromJson.id -ceq 'blank' -and $singleFromJson.webSocketDebuggerUrl -ceq 'ws://127.0.0.1:1/devtools/page/blank') -Detail "picked '$($singleFromJson.id)', error '$singleFromJsonError'"
    # Ticket 4.6 (DW-409): the port of --remote-debugging-port=0 is line 1 of DevToolsActivePort; a file that is absent or still being written gives no port.
    $portProfile = Join-Path $temp 'devtools-port'
    [void](New-Item -ItemType Directory -Path $portProfile -Force)
    $portFileCases = [ordered]@{
        'file-with-two-lines' = @{ content = "51234`n/devtools/browser/abc-123"; expect = 51234 }
        'file-with-crlf-lines' = @{ content = "51235`r`n/devtools/browser/abc-123`r`n"; expect = 51235 }
        'only-the-first-line' = @{ content = "51236"; expect = 0 }
        'an-empty-file' = @{ content = ''; expect = 0 }
        'no-number' = @{ content = "port`n/devtools/browser/abc-123"; expect = 0 }
        'a-port-of-zero' = @{ content = "0`n/devtools/browser/abc-123"; expect = 0 }
        'no-file' = @{ content = $null; expect = 0 }
    }
    foreach ($name in $portFileCases.Keys) {
        $case = $portFileCases[$name]
        $portFile = Join-Path $portProfile 'DevToolsActivePort'
        Remove-Item -LiteralPath $portFile -Force -ErrorAction SilentlyContinue
        if ($null -ne $case.content) { [System.IO.File]::WriteAllText($portFile, $case.content, (New-Object System.Text.UTF8Encoding $false)) }
        $port = Wait-DevToolsActivePort -ProfileDir $portProfile -Seconds 0.3
        Report -Name "devtools-active-port-$name" -Ok ($port -eq $case.expect) -Detail "port $port, expected $($case.expect)"
    }

    # Ticket 4.6 (DW-409): the contract of -EdgeOnly, run as a child of this edition (a child that refuses or finds no Edge starts nothing). -EdgeOnly with -NoDesktop is refused
    # with a reason and no CASE line; with no msedge.exe each of the 7 cases is a CASE FAIL, never a SKIP. Ticket 4.20 (D15): the run with an Edge is a case of the gate too
    # (`edge-only-runs-the-seven-cases`, below): it starts a headless Edge on a temp profile (layer L4, AD-18, AD-19), not a live check.
    $edgeOnlyHost = (Get-Process -Id $PID).Path
    $edgeOnlyBothOut = @(& {
            $ErrorActionPreference = 'Continue'
            & $edgeOnlyHost -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -EdgeOnly -NoDesktop 2>&1 | ForEach-Object { [string]$_ }
        })
    $edgeOnlyBothCode = $LASTEXITCODE
    Report -Name 'edge-only-refuses-nodesktop' -Ok ($edgeOnlyBothCode -eq 1 -and @($edgeOnlyBothOut | Where-Object { $_ -like 'CASE *' }).Count -eq 0 -and @($edgeOnlyBothOut | Where-Object { $_ -like 'FAILED: -EdgeOnly and -NoDesktop*' }).Count -eq 1) -Detail "exit $edgeOnlyBothCode, output [$($edgeOnlyBothOut -join ' | ')]"
    # Ticket 6.14 (AD-22): the refusals of -DesktopOnly, run as a child of this edition. A refused child ends before the whole module is loaded and before any case, so no window shows and no screenshot is taken.
    # The child prints the line `edition:` and one line of the refusal, with no CASE line, and ends with 1. With all three switches the line is the one of -NoDesktop. The child of -DesktopOnly alone is never started here.
    $desktopOnlyNoDesktopRun = Get-OwnChildRun -Switches @('-DesktopOnly', '-NoDesktop')
    $desktopOnlyNoDesktopProblems = @(Get-DesktopOnlyRefusalProblems -Run $desktopOnlyNoDesktopRun -Pattern 'FAILED: -DesktopOnly and -NoDesktop cannot be used together*')
    Report -Name 'desktop-only-refuses-nodesktop' -Ok ($desktopOnlyNoDesktopProblems.Count -eq 0) -Detail ($desktopOnlyNoDesktopProblems -join '; ')
    $desktopOnlyEdgeOnlyRun = Get-OwnChildRun -Switches @('-DesktopOnly', '-EdgeOnly')
    $desktopOnlyEdgeOnlyProblems = @(Get-DesktopOnlyRefusalProblems -Run $desktopOnlyEdgeOnlyRun -Pattern 'FAILED: -DesktopOnly and -EdgeOnly cannot be used together*')
    Report -Name 'desktop-only-refuses-edgeonly' -Ok ($desktopOnlyEdgeOnlyProblems.Count -eq 0) -Detail ($desktopOnlyEdgeOnlyProblems -join '; ')
    $desktopOnlyThreeRun = Get-OwnChildRun -Switches @('-DesktopOnly', '-NoDesktop', '-EdgeOnly')
    $desktopOnlyThreeProblems = @(Get-DesktopOnlyRefusalProblems -Run $desktopOnlyThreeRun -Pattern 'FAILED: -DesktopOnly and -NoDesktop cannot be used together*')
    Report -Name 'desktop-only-refuses-three-switches' -Ok ($desktopOnlyThreeProblems.Count -eq 0) -Detail ($desktopOnlyThreeProblems -join '; ')
    $noEdgeDir = Join-Path $temp 'no-edge'
    [void](New-Item -ItemType Directory -Path $noEdgeDir -Force)
    $savedProgramFiles = $env:ProgramFiles
    $savedProgramFilesX86 = ${env:ProgramFiles(x86)}
    $savedLocalAppDataEdgeOnly = $env:LOCALAPPDATA
    try {
        $env:ProgramFiles = $noEdgeDir
        ${env:ProgramFiles(x86)} = $noEdgeDir
        $env:LOCALAPPDATA = $noEdgeDir
        $edgeOnlyNoEdgeOut = @(& {
                $ErrorActionPreference = 'Continue'
                & $edgeOnlyHost -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -EdgeOnly 2>&1 | ForEach-Object { [string]$_ }
            })
        $edgeOnlyNoEdgeCode = $LASTEXITCODE
    }
    finally {
        $env:ProgramFiles = $savedProgramFiles
        ${env:ProgramFiles(x86)} = $savedProgramFilesX86
        $env:LOCALAPPDATA = $savedLocalAppDataEdgeOnly
    }
    $edgeOnlyMissing = @($edgeHeadlessCases | Where-Object { $edgeOnlyNoEdgeOut -cnotcontains "CASE FAIL $_" })
    Report -Name 'edge-only-without-edge-fails' -Ok ($edgeOnlyNoEdgeCode -eq 1 -and $edgeOnlyMissing.Count -eq 0 -and @($edgeOnlyNoEdgeOut | Where-Object { $_ -like 'CASE *' }).Count -eq $edgeHeadlessCases.Count -and @($edgeOnlyNoEdgeOut | Where-Object { $_.Trim() -ceq 'msedge.exe not found' }).Count -eq $edgeHeadlessCases.Count) -Detail "exit $edgeOnlyNoEdgeCode, no FAIL line for [$($edgeOnlyMissing -join ', ')], output [$($edgeOnlyNoEdgeOut -join ' | ')]"
    # Ticket 4.20 (D15): the run of -EdgeOnly with the Edge of this machine, as a child of this edition. It has to end with 0, print one `CASE PASS <name>` for each name of $edgeHeadlessCases and no other CASE line,
    # and print `All module cases passed.`. With no msedge.exe this case fails (AD-19), it is never a SKIP. The environment is the usual one here (the no-Edge environment above is restored).
    # Ticket 4.25: no line of the Edge itself (`DevTools listening on ...`) is in the output, see Start-HeadlessEdgeProcess.
    $edgeOnlyRealOut = @(& {
            $ErrorActionPreference = 'Continue'
            & $edgeOnlyHost -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -EdgeOnly 2>&1 | ForEach-Object { [string]$_ }
        })
    $edgeOnlyRealCode = $LASTEXITCODE
    $edgeOnlyRealMissing = @($edgeHeadlessCases | Where-Object { $edgeOnlyRealOut -cnotcontains "CASE PASS $_" })
    Report -Name 'edge-only-runs-the-seven-cases' -Ok ($edgeOnlyRealCode -eq 0 -and $edgeOnlyRealMissing.Count -eq 0 -and @($edgeOnlyRealOut | Where-Object { $_ -like 'CASE *' }).Count -eq $edgeHeadlessCases.Count -and @($edgeOnlyRealOut | Where-Object { $_ -ceq 'All module cases passed.' }).Count -eq 1 -and @($edgeOnlyRealOut | Where-Object { $_ -like 'DevTools listening on *' }).Count -eq 0) -Detail "exit $edgeOnlyRealCode, no PASS line for [$($edgeOnlyRealMissing -join ', ')], output [$($edgeOnlyRealOut -join ' | ')]"

    # Ticket 4.25: with __COMPAT_LAYER in its environment msedge.exe starts itself again and the first process ends with code 0, so Start-HeadlessEdgeProcess must give its child the
    # environment of this process without that variable, and must not change the environment of this process. A script of this edition stands in for Edge and writes what it sees.
    # The case also reads the AST: Invoke-EdgeHeadlessCases starts its Edge with that function, with no Start-Process (or its aliases) and with no call of a method Start. No Edge starts. Not with -EdgeOnly.
    $compatDir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-compat-' + [Guid]::NewGuid().ToString('N'))
    $compatProcess = $null
    $compatSaved = $env:__COMPAT_LAYER
    $compatProbeSaved = $env:MS_COMPAT_PROBE
    try {
        [void](New-Item -ItemType Directory -Path $compatDir -Force)
        $compatScript = Join-Path $compatDir 'stand-in.ps1'
        $compatResult = Join-Path $compatDir 'seen.txt'
        [System.IO.File]::WriteAllText($compatScript, @'
param([string]$ResultFile)
$seen = foreach ($name in '__COMPAT_LAYER', 'MS_COMPAT_PROBE') { $value = [Environment]::GetEnvironmentVariable($name); if ($null -eq $value) { "$name <absent>" } else { "$name=$value" } }
[System.IO.File]::WriteAllLines($ResultFile, [string[]]$seen)
'@, (New-Object System.Text.UTF8Encoding $false))
        # A name in mixed case: names of variables have no case in Windows.
        $env:__COMPAT_LAYER = $null
        $env:__Compat_Layer = 'DetectorsAppHealth'
        $env:MS_COMPAT_PROBE = 'reached'
        $compatProcess = Start-HeadlessEdgeProcess -FilePath $edgeOnlyHost -ArgumentList @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $compatScript + '"'), ('"' + $compatResult + '"'))
        $compatCallerAfter = $env:__COMPAT_LAYER
        $compatExited = $compatProcess.WaitForExit(30000)
        $compatSeen = if (Test-Path -LiteralPath $compatResult) { @([System.IO.File]::ReadAllLines($compatResult)) } else { @() }
        if (-not $compatExited) { Stop-Process -Id $compatProcess.Id -Force -ErrorAction SilentlyContinue }
        $compatEdgeFunction = $ownAst.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Invoke-EdgeHeadlessCases' }, $true)
        $compatStarts = @($compatEdgeFunction.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true) | ForEach-Object { $_.GetCommandName() } | Where-Object { $_ -in 'Start-HeadlessEdgeProcess', 'Start-Process', 'saps', 'start' })
        $compatStarts += @($compatEdgeFunction.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $n.Member.Extent.Text -ieq 'Start' }, $true) | ForEach-Object { $_.Extent.Text })
        Report -Name 'edge-start-drops-compat-layer' -Ok ($compatSeen -ccontains '__COMPAT_LAYER <absent>' -and $compatSeen -ccontains 'MS_COMPAT_PROBE=reached' -and $compatCallerAfter -ceq 'DetectorsAppHealth' -and ($compatStarts -join ',') -ieq 'Start-HeadlessEdgeProcess') -Detail "the child saw [$($compatSeen -join '; ')] (exited within 30 s: $compatExited), the caller has __COMPAT_LAYER=$compatCallerAfter after the call, Invoke-EdgeHeadlessCases starts with [$($compatStarts -join ', ')]"
    }
    catch { Report -Name 'edge-start-drops-compat-layer' -Ok $false -Detail $_.Exception.Message }
    finally {
        if ($null -ne $compatProcess) { $compatProcess.Dispose() }
        # $null removes the variable, and with it the mixed-case name.
        $env:__COMPAT_LAYER = $null
        $env:__COMPAT_LAYER = $compatSaved
        $env:MS_COMPAT_PROBE = $compatProbeSaved
        Remove-Item -LiteralPath $compatDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    # Review of 4.25: the child that Start-HeadlessEdgeProcess starts must not hold the pipe that reads the output of this script. A child of this edition, its output in a pipe of this
    # process, defines Start-HeadlessEdgeProcess (its text from the AST of this script), starts PING.EXE for about 30 s through it, writes the pid of PING and ends. The pipe must close
    # within 20 s while PING still runs. No Edge starts. Not with -EdgeOnly.
    $pipeDir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-pipe-' + [Guid]::NewGuid().ToString('N'))
    $pipeOuter = $null
    $pipeStandIn = 0
    try {
        [void](New-Item -ItemType Directory -Path $pipeDir -Force)
        $pipeScript = Join-Path $pipeDir 'starter.ps1'
        $pipePidFile = Join-Path $pipeDir 'pid.txt'
        $pipeFunction = $ownAst.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Start-HeadlessEdgeProcess' }, $true).Extent.Text
        $pipeBody = (@('param([string]$PidFile)', $pipeFunction,
                '$standIn = Start-HeadlessEdgeProcess -FilePath (Join-Path $env:SystemRoot ''System32\PING.EXE'') -ArgumentList @(''-n'', ''31'', ''127.0.0.1'')',
                '[System.IO.File]::WriteAllText($PidFile, [string]$standIn.Id)',
                '''starter done''') -join "`r`n")
        [System.IO.File]::WriteAllText($pipeScript, $pipeBody, (New-Object System.Text.UTF8Encoding $false))
        $pipeInfo = New-Object System.Diagnostics.ProcessStartInfo
        $pipeInfo.FileName = $edgeOnlyHost
        $pipeInfo.Arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + $pipeScript + '" "' + $pipePidFile + '"'
        $pipeInfo.UseShellExecute = $false
        $pipeInfo.CreateNoWindow = $true
        $pipeInfo.RedirectStandardOutput = $true
        $pipeInfo.RedirectStandardError = $true
        $pipeOuter = [System.Diagnostics.Process]::Start($pipeInfo)
        $pipeOut = $pipeOuter.StandardOutput.ReadToEndAsync()
        $pipeErr = $pipeOuter.StandardError.ReadToEndAsync()
        $pipeClosed = [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]@($pipeOut, $pipeErr), 20000)
        if (Test-Path -LiteralPath $pipePidFile) { $pipeStandIn = [int]([System.IO.File]::ReadAllText($pipePidFile).Trim()) }
        $pipeStandInAlive = $pipeStandIn -gt 0 -and $null -ne (Get-Process -Id $pipeStandIn -ErrorAction SilentlyContinue)
        $pipeText = if ($pipeClosed) { $pipeOut.Result.Trim() } else { '<pipe still open>' }
        Report -Name 'edge-start-holds-no-caller-pipe' -Ok ($pipeClosed -and $pipeStandInAlive -and $pipeText -ceq 'starter done') -Detail "the pipe closed within 20 s: $pipeClosed, the stand-in (PING pid $pipeStandIn) still ran: $pipeStandInAlive, output [$pipeText]"
    }
    catch { Report -Name 'edge-start-holds-no-caller-pipe' -Ok $false -Detail $_.Exception.Message }
    finally {
        if ($pipeStandIn -gt 0) { Stop-Process -Id $pipeStandIn -Force -ErrorAction SilentlyContinue }
        if ($null -ne $pipeOuter) {
            if (-not $pipeOuter.HasExited) { Stop-Process -Id $pipeOuter.Id -Force -ErrorAction SilentlyContinue }
            $pipeOuter.Dispose()
        }
        Remove-Item -LiteralPath $pipeDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    # Ticket 6.9 (DW-476): the environment of the child of a check has no __COMPAT_LAYER (a whole name, any case), and Start-CheckChildProcess gives that environment to its child and puts the
    # variable back in this process. The first case runs on fake environments, the next two on a script of this edition that stands in for Edge, as the two cases of ticket 4.25 do.
    # No Edge starts. Not with -EdgeOnly.
    function New-EnvironmentCopy {
        param([object[]]$Pairs)
        $copy = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($pair in $Pairs) { $copy[[string]$pair[0]] = [string]$pair[1] }
        return , $copy
    }
    function Get-EnvironmentText {
        param([System.Collections.IDictionary]$Environment)
        $items = [string[]]@($Environment.Keys | ForEach-Object { "$_=$($Environment[$_])" })
        [Array]::Sort($items, [System.StringComparer]::Ordinal)
        return ($items -join '|')
    }
    $envProblems = New-Object System.Collections.Generic.List[string]
    try {
        $mixedEnvironment = New-EnvironmentCopy -Pairs @(@('PATH', 'p'), @('__COMPAT_LAYER', 'DetectorsAppHealth'), @('__compat_layer', 'a'), @('__Compat_Layer', 'b'), @('MS_COMPAT_PROBE', 'reached'), @('__COMPAT_LAYER_X', 'keep'), @('X__COMPAT_LAYER', 'keep'))
        $mixedBefore = Get-EnvironmentText -Environment $mixedEnvironment
        $mixedChild = Get-CheckChildEnvironment -Environment $mixedEnvironment
        if ((Get-EnvironmentText -Environment $mixedChild) -cne 'MS_COMPAT_PROBE=reached|PATH=p|X__COMPAT_LAYER=keep|__COMPAT_LAYER_X=keep') { $envProblems.Add("mixed forms: the child has [$(Get-EnvironmentText -Environment $mixedChild)]") }
        if ($mixedChild.Count -ne 4) { $envProblems.Add("mixed forms: $($mixedChild.Count) entries, expected 4") }
        if ($mixedEnvironment.Count -ne 7 -or (Get-EnvironmentText -Environment $mixedEnvironment) -cne $mixedBefore) { $envProblems.Add('mixed forms: the input changed') }
        $plainEnvironment = New-EnvironmentCopy -Pairs @(@('PATH', 'p'), @('TEMP', 't'))
        $plainChild = Get-CheckChildEnvironment -Environment $plainEnvironment
        if ($plainChild.Count -ne 2 -or (Get-EnvironmentText -Environment $plainChild) -cne (Get-EnvironmentText -Environment $plainEnvironment)) { $envProblems.Add("no variable: the child has [$(Get-EnvironmentText -Environment $plainChild)]") }
        if ([object]::ReferenceEquals($plainChild, $plainEnvironment)) { $envProblems.Add('no variable: the child is the input') }
        $processEnvironment = [Environment]::GetEnvironmentVariables()
        $processChild = Get-CheckChildEnvironment -Environment $processEnvironment
        $processHas = @($processEnvironment.Keys | Where-Object { [string]::Equals([string]$_, '__COMPAT_LAYER', [System.StringComparison]::OrdinalIgnoreCase) }).Count
        $processKept = @($processChild.Keys | Where-Object { [string]::Equals([string]$_, '__COMPAT_LAYER', [System.StringComparison]::OrdinalIgnoreCase) }).Count
        if ($processKept -ne 0 -or $processChild.Count -ne ($processEnvironment.Count - $processHas)) { $envProblems.Add("process environment: $($processEnvironment.Count) entries, $processHas of the name, the child has $($processChild.Count) and $processKept of the name") }
    }
    catch { $envProblems.Add($_.Exception.Message) }
    Report -Name 'check-child-environment-drops-compat-layer' -Ok ($envProblems.Count -eq 0) -Detail ($envProblems -join '; ')

    $childDir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-child-' + [Guid]::NewGuid().ToString('N'))
    $childProcess = $null
    $childSaved = $env:__COMPAT_LAYER
    $childProbeSaved = $env:MS_COMPAT_PROBE
    try {
        [void](New-Item -ItemType Directory -Path $childDir -Force)
        $childScript = Join-Path $childDir 'stand-in.ps1'
        $childResult = Join-Path $childDir 'seen.txt'
        $childStandIn = @('param([string]$ResultFile)',
            '$seen = foreach ($name in ''__COMPAT_LAYER'', ''MS_COMPAT_PROBE'') { $value = [Environment]::GetEnvironmentVariable($name); if ($null -eq $value) { "$name <absent>" } else { "$name=$value" } }',
            '[System.IO.File]::WriteAllLines($ResultFile, [string[]]$seen)') -join "`r`n"
        [System.IO.File]::WriteAllText($childScript, $childStandIn, (New-Object System.Text.UTF8Encoding $false))
        # A name in mixed case: names of variables have no case in Windows.
        $env:__COMPAT_LAYER = $null
        $env:__Compat_Layer = 'DetectorsAppHealth'
        $env:MS_COMPAT_PROBE = 'reached'
        $childProcess = Start-CheckChildProcess -FilePath $edgeOnlyHost -WindowStyle Hidden -ArgumentList @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $childScript + '"'), ('"' + $childResult + '"'))
        $childCallerAfter = $env:__COMPAT_LAYER
        $childProbeAfter = $env:MS_COMPAT_PROBE
        $childExited = $childProcess.WaitForExit(30000)
        $childSeen = if (Test-Path -LiteralPath $childResult) { @([System.IO.File]::ReadAllLines($childResult)) } else { @() }
        if (-not $childExited) { Stop-Process -Id $childProcess.Id -Force -ErrorAction SilentlyContinue }
        Report -Name 'check-child-start-drops-compat-layer' -Ok ($childSeen -ccontains '__COMPAT_LAYER <absent>' -and $childSeen -ccontains 'MS_COMPAT_PROBE=reached' -and $childCallerAfter -ceq 'DetectorsAppHealth' -and $childProbeAfter -ceq 'reached') -Detail "the child saw [$($childSeen -join '; ')] (exited within 30 s: $childExited), this process has __COMPAT_LAYER=$childCallerAfter and MS_COMPAT_PROBE=$childProbeAfter after the call"
    }
    catch { Report -Name 'check-child-start-drops-compat-layer' -Ok $false -Detail $_.Exception.Message }
    finally {
        if ($null -ne $childProcess) { $childProcess.Dispose() }
        # $null removes the variable, and with it the mixed-case name.
        $env:__COMPAT_LAYER = $null
        $env:__COMPAT_LAYER = $childSaved
        $env:MS_COMPAT_PROBE = $childProbeSaved
        Remove-Item -LiteralPath $childDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    # The child that Start-CheckChildProcess starts must not hold the pipe that reads the output of its caller (review of 4.25, DW-478). A child of this edition, its output in a pipe of this
    # process, imports the module, starts PING.EXE for about 30 s through Start-CheckChildProcess, writes the pid of PING and ends. The pipe must close within 20 s while PING still runs.
    $childPipeDir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-child-pipe-' + [Guid]::NewGuid().ToString('N'))
    $childPipeOuter = $null
    $childPipeStandIn = 0
    try {
        [void](New-Item -ItemType Directory -Path $childPipeDir -Force)
        $childPipeScript = Join-Path $childPipeDir 'starter.ps1'
        $childPipePidFile = Join-Path $childPipeDir 'pid.txt'
        $childPipeBody = (@('param([string]$PidFile, [string]$ModulePath)', 'Import-Module -Name $ModulePath -Force -DisableNameChecking',
                '$standIn = Start-CheckChildProcess -FilePath (Join-Path $env:SystemRoot ''System32\PING.EXE'') -WindowStyle Hidden -ArgumentList @(''-n'', ''31'', ''127.0.0.1'')',
                '[System.IO.File]::WriteAllText($PidFile, [string]$standIn.Id)',
                '''starter done''') -join "`r`n")
        [System.IO.File]::WriteAllText($childPipeScript, $childPipeBody, (New-Object System.Text.UTF8Encoding $false))
        $childPipeInfo = New-Object System.Diagnostics.ProcessStartInfo
        $childPipeInfo.FileName = $edgeOnlyHost
        $childPipeInfo.Arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + $childPipeScript + '" "' + $childPipePidFile + '" "' + $modulePath + '"'
        $childPipeInfo.UseShellExecute = $false
        $childPipeInfo.CreateNoWindow = $true
        $childPipeInfo.RedirectStandardOutput = $true
        $childPipeInfo.RedirectStandardError = $true
        $childPipeOuter = [System.Diagnostics.Process]::Start($childPipeInfo)
        $childPipeOut = $childPipeOuter.StandardOutput.ReadToEndAsync()
        $childPipeErr = $childPipeOuter.StandardError.ReadToEndAsync()
        $childPipeClosed = [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]@($childPipeOut, $childPipeErr), 20000)
        if (Test-Path -LiteralPath $childPipePidFile) { $childPipeStandIn = [int]([System.IO.File]::ReadAllText($childPipePidFile).Trim()) }
        $childPipeStandInAlive = $childPipeStandIn -gt 0 -and $null -ne (Get-Process -Id $childPipeStandIn -ErrorAction SilentlyContinue)
        $childPipeText = if ($childPipeClosed) { $childPipeOut.Result.Trim() } else { '<pipe still open>' }
        Report -Name 'check-child-start-holds-no-caller-pipe' -Ok ($childPipeClosed -and $childPipeStandInAlive -and $childPipeText -ceq 'starter done') -Detail "the pipe closed within 20 s: $childPipeClosed, the stand-in (PING pid $childPipeStandIn) still ran: $childPipeStandInAlive, output [$childPipeText]"
    }
    catch { Report -Name 'check-child-start-holds-no-caller-pipe' -Ok $false -Detail $_.Exception.Message }
    finally {
        if ($childPipeStandIn -gt 0) { Stop-Process -Id $childPipeStandIn -Force -ErrorAction SilentlyContinue }
        if ($null -ne $childPipeOuter) {
            if (-not $childPipeOuter.HasExited) { Stop-Process -Id $childPipeOuter.Id -Force -ErrorAction SilentlyContinue }
            $childPipeOuter.Dispose()
        }
        Remove-Item -LiteralPath $childPipeDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    # The wiring (AST). The rule Get-ChildStartProblems: a function (or a whole script, with an empty name) starts its process only through Start-CheckChildProcess: it has a call of it
    # and no call of Start-Process, saps or start and no call of a static method Start (such as [System.Diagnostics.Process]::Start). A method Start of an object, such as the one of a listener, is
    # not a start of a process and does not count. Each of those is one problem, a missing call is one more. The rule Get-StartFunctionProblems: Start-CheckChildProcess exists and calls
    # Get-CheckChildEnvironment (1 problem for no function, 1 for no call).
    function Get-ChildStartProblems {
        param([System.Management.Automation.Language.Ast]$Ast, [string]$FunctionName = '')
        $scope = $Ast
        if ($FunctionName -ne '') {
            $scope = $Ast.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $FunctionName }, $true)
            if ($null -eq $scope) { return @("the function $FunctionName is not there") }
        }
        $problems = New-Object System.Collections.Generic.List[string]
        $calls = @($scope.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true) | ForEach-Object { $_.GetCommandName() } | Where-Object { $_ })
        foreach ($call in $calls) { if ($call -in 'Start-Process', 'saps', 'start') { $problems.Add("calls $call") } }
        foreach ($member in @($scope.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $n.Static -and $n.Member.Extent.Text -ieq 'Start' }, $true))) { $problems.Add("calls $($member.Extent.Text)") }
        if (@($calls | Where-Object { $_ -ceq 'Start-CheckChildProcess' }).Count -eq 0) { $problems.Add('no call of Start-CheckChildProcess') }
        return $problems.ToArray()
    }
    function Get-StartFunctionProblems {
        param([System.Management.Automation.Language.Ast]$Ast)
        $function = $Ast.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Start-CheckChildProcess' }, $true)
        if ($null -eq $function) { return @('Start-CheckChildProcess is not there') }
        $calls = @($function.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true) | ForEach-Object { $_.GetCommandName() })
        if ($calls -cnotcontains 'Get-CheckChildEnvironment') { return @('Start-CheckChildProcess does not call Get-CheckChildEnvironment') }
        return @()
    }
    $longTitlePath = Join-Path $PSScriptRoot 'check-shell-long-title.ps1'
    $longTitleAst = [System.Management.Automation.Language.Parser]::ParseFile($longTitlePath, [ref]$null, [ref]$null)
    $wiringProblems = @()
    foreach ($problem in @(Get-ChildStartProblems -Ast $moduleAst -FunctionName 'Start-CheckBrowser')) { $wiringProblems += "Start-CheckBrowser: $problem" }
    foreach ($problem in @(Get-ChildStartProblems -Ast $longTitleAst)) { $wiringProblems += "check-shell-long-title.ps1: $problem" }
    foreach ($problem in @(Get-StartFunctionProblems -Ast $moduleAst)) { $wiringProblems += $problem }
    Report -Name 'check-child-start-wiring' -Ok ($wiringProblems.Count -eq 0) -Detail ($wiringProblems -join '; ')
    $wiringProbes = @(
        @{ source = 'function F { Start-CheckChildProcess -FilePath x }'; expect = 0 },
        @{ source = 'function F { Start-Process -FilePath x }'; expect = 2 },
        @{ source = 'function F { saps x; Start-CheckChildProcess -FilePath x }'; expect = 1 },
        @{ source = 'function F { [System.Diagnostics.Process]::Start(''x'') }'; expect = 2 },
        @{ source = 'function F { $listener.Start(); Start-CheckChildProcess -FilePath x }'; expect = 0 },
        @{ source = 'function G { Start-CheckChildProcess -FilePath x }'; expect = 1 },
        @{ source = 'Start-Process x'; name = ''; expect = 2 },
        @{ source = 'Start-CheckChildProcess -FilePath x'; name = ''; expect = 0 }
    )
    $wiringWrong = @($wiringProbes | Where-Object {
            $probeName = if ($_.ContainsKey('name')) { $_.name } else { 'F' }
            @(Get-ChildStartProblems -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_.source, [ref]$null, [ref]$null)) -FunctionName $probeName).Count -ne $_.expect
        } | ForEach-Object { $_.source })
    $startFunctionProbes = @(
        @{ source = 'function Start-CheckChildProcess { $c = Get-CheckChildEnvironment -Environment $e; Start-Process x }'; expect = 0 },
        @{ source = 'function Start-CheckChildProcess { Start-Process x }'; expect = 1 },
        @{ source = 'function Other { Get-CheckChildEnvironment }'; expect = 1 }
    )
    $startFunctionWrong = @($startFunctionProbes | Where-Object { @(Get-StartFunctionProblems -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_.source, [ref]$null, [ref]$null))).Count -ne $_.expect } | ForEach-Object { $_.source })
    Report -Name 'check-child-start-wiring-rule' -Ok ($wiringWrong.Count -eq 0 -and $startFunctionWrong.Count -eq 0) -Detail ('misjudged: ' + (@($wiringWrong) + @($startFunctionWrong) -join ' | '))
    function New-Hold { param([string]$Url = 'https://slow-check.mediastation.invalid/', [string]$Action = 'hold', [string]$Result = 'fulfilled', [int]$HeldMs = 8100) return [pscustomobject]@{ url = $Url; resourceType = 'Document'; action = $Action; result = $Result; heldMs = $HeldMs; error = '' } }
    $goodHolds = @((New-Hold), (New-Hold -HeldMs 8400))
    Report -Name 'fetch-hold-problems-accepts' -Ok (@(Get-FetchHoldProblems -Holds $goodHolds -Origin $slowOrigin -Expected 2 -MinHeldMs 8000).Count -eq 0) -Detail ((Get-FetchHoldProblems -Holds $goodHolds -Origin $slowOrigin -Expected 2 -MinHeldMs 8000) -join '; ')
    $badHolds = [ordered]@{
        'too-few' = @{ holds = @((New-Hold)); expected = 2 }
        'too-many' = @{ holds = $goodHolds; expected = 1 }
        'none' = @{ holds = @(); expected = 1 }
        'held-too-short' = @{ holds = @((New-Hold -HeldMs 7000)); expected = 1 }
        'an-error' = @{ holds = @((New-Hold -Result 'error')); expected = 1 }
        'a-continued-request' = @{ holds = @((New-Hold), (New-Hold -Action 'continue' -Result 'continued' -HeldMs 3)); expected = 1 }
        'another-origin' = @{ holds = @((New-Hold -Url 'https://other.mediastation.invalid/')); expected = 1 }
    }
    foreach ($name in $badHolds.Keys) {
        $found = @(Get-FetchHoldProblems -Holds $badHolds[$name].holds -Origin $slowOrigin -Expected $badHolds[$name].expected -MinHeldMs 8000)
        Report -Name "fetch-hold-problems-refuses-$name" -Ok ($found.Count -ge 1) -Detail 'the rule let the holds through'
    }

    # DW-470: the rule of the live case `fetch-interceptor-live-lets-another-origin-through` has no wall-clock bound; a held request, an answer with no error and no answer at all still give a problem.
    $otherOrigin = 'https://other.mediastation.invalid/'
    $otherLetThrough = [pscustomobject]@{ result = [pscustomobject]@{ frameId = 'F1'; errorText = 'net::ERR_NAME_NOT_RESOLVED' } }
    $otherAnsweredPage = [pscustomobject]@{ result = [pscustomobject]@{ frameId = 'F1' } }
    Report -Name 'other-origin-rule-accepts-an-error-reply-and-no-record-of-the-origin' -Ok (@(Get-OtherOriginProblems -Reply $otherLetThrough -Holds @((New-Hold)) -Origin $otherOrigin).Count -eq 0) -Detail ((Get-OtherOriginProblems -Reply $otherLetThrough -Holds @((New-Hold)) -Origin $otherOrigin) -join '; ')
    $badOther = [ordered]@{
        'a-held-request' = @{ reply = $otherLetThrough; holds = @((New-Hold -Url $otherOrigin)) }
        'a-continued-request' = @{ reply = $otherLetThrough; holds = @((New-Hold -Url $otherOrigin -Action 'continue' -Result 'continued' -HeldMs 3)) }
        'an-empty-error-text' = @{ reply = $otherAnsweredPage; holds = @() }
        'no-answer' = @{ reply = $null; holds = @() }
        'a-cdp-error' = @{ reply = [pscustomobject]@{ error = [pscustomobject]@{ message = 'Cannot navigate' } }; holds = @() }
    }
    foreach ($name in $badOther.Keys) {
        $found = @(Get-OtherOriginProblems -Reply $badOther[$name].reply -Holds $badOther[$name].holds -Origin $otherOrigin)
        Report -Name "other-origin-rule-refuses-$name" -Ok ($found.Count -ge 1) -Detail 'the rule let the other origin through'
    }

    # The proof of "no certificate, no policy".
    function New-Certificate { param([string]$Thumbprint, [string]$Subject, [string[]]$Dns = @()) return [pscustomobject]@{ Store = 'Cert:\CurrentUser\Root'; Thumbprint = $Thumbprint; Subject = $Subject; Dns = $Dns } }
    $trustBefore = [pscustomobject]@{ Certificates = @((New-Certificate 'AA' 'CN=Some Root CA')); Policies = @{ 'HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Edge|HomepageLocation' = 'https://a.example/' } }
    $unchanged = Get-TrustProblems -Before $trustBefore -After $trustBefore
    Report -Name 'trust-problems-clean' -Ok (@($unchanged.Problems).Count -eq 0 -and @($unchanged.Notes).Count -eq 0) -Detail "problems [$(@($unchanged.Problems) -join '; ')] notes [$(@($unchanged.Notes) -join '; ')]"
    $trustAfter = [ordered]@{
        'policy-added' = [pscustomobject]@{ Certificates = $trustBefore.Certificates; Policies = @{ 'HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Edge|HomepageLocation' = 'https://a.example/'; 'HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Edge|ExtraPolicy' = '1' } }
        'policy-changed' = [pscustomobject]@{ Certificates = $trustBefore.Certificates; Policies = @{ 'HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Edge|HomepageLocation' = 'https://b.example/' } }
        'policy-removed' = [pscustomobject]@{ Certificates = $trustBefore.Certificates; Policies = @{} }
        'certificate-of-the-check' = [pscustomobject]@{ Certificates = @($trustBefore.Certificates) + @((New-Certificate 'BB' 'CN=mediastation check')); Policies = $trustBefore.Policies }
        'certificate-for-the-loopback' = [pscustomobject]@{ Certificates = @($trustBefore.Certificates) + @((New-Certificate 'CC' 'CN=Check' @('127.0.0.1'))); Policies = $trustBefore.Policies }
        'certificate-for-an-invalid-name' = [pscustomobject]@{ Certificates = @($trustBefore.Certificates) + @((New-Certificate 'DD' 'CN=x' @('slow.mediastation.invalid'))); Policies = $trustBefore.Policies }
    }
    foreach ($name in $trustAfter.Keys) {
        $verdict = Get-TrustProblems -Before $trustBefore -After $trustAfter[$name]
        Report -Name "trust-problems-$name" -Ok (@($verdict.Problems).Count -eq 1) -Detail "problems [$(@($verdict.Problems) -join '; ')]"
    }
    $otherCertificate = Get-TrustProblems -Before $trustBefore -After ([pscustomobject]@{ Certificates = @($trustBefore.Certificates) + @((New-Certificate 'EE' 'CN=Windows Update Root')); Policies = $trustBefore.Policies })
    Report -Name 'trust-problems-another-certificate-is-a-note' -Ok (@($otherCertificate.Problems).Count -eq 0 -and @($otherCertificate.Notes).Count -eq 1) -Detail "problems [$(@($otherCertificate.Problems) -join '; ')] notes [$(@($otherCertificate.Notes) -join '; ')]"
    $snapshot = Get-TrustSnapshot
    # A real snapshot is not empty (every Windows has roots in LocalMachine\Root, each with a thumbprint and a subject): errors swallowed while reading a store must not leave a vacuous proof.
    $machineRoots = @($snapshot.Certificates | Where-Object { $_.Store -ceq 'Cert:\LocalMachine\Root' })
    $unnamedRoots = @($snapshot.Certificates | Where-Object { [string]::IsNullOrEmpty([string]$_.Thumbprint) -or [string]::IsNullOrEmpty([string]$_.Subject) })
    Report -Name 'trust-snapshot-shape' -Ok ($machineRoots.Count -gt 0 -and $unnamedRoots.Count -eq 0 -and $snapshot.Policies -is [hashtable] -and @((Get-TrustProblems -Before $snapshot -After $snapshot).Problems).Count -eq 0) -Detail "LocalMachine\Root $($machineRoots.Count), certificates without a thumbprint or subject $($unnamedRoots.Count), policies $($snapshot.Policies.GetType().Name)"

    # -BodyFile with no file throws in the caller's process, before a script or a process of the interceptor exists (ticket 11.9, review).
    $missingBodyDir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-bodyfile-' + [Guid]::NewGuid().ToString('N'))
    $missingBodyMessage = ''
    try { [void](Start-FetchInterceptor -Port 9 -Origin 'https://x.mediastation.invalid' -ScriptDir $missingBodyDir -HoldsFile (Join-Path $missingBodyDir 'holds.jsonl') -BodyFile (Join-Path $missingBodyDir 'no-such-file.html')) } catch { $missingBodyMessage = Remove-AnsiCode -Text $_.Exception.Message }
    Report -Name 'fetch-interceptor-missing-body-file-throws-at-once' -Ok ($missingBodyMessage -like '*does not exist*' -and -not (Test-Path -LiteralPath (Join-Path $missingBodyDir 'fetch-interceptor.ps1'))) -Detail "message '$missingBodyMessage'"

    # Ticket backlog-63 (MED-224): the rows of Test-ChildErrorText are texts written here, so the case does not depend on the shell or on NO_COLOR. The last two rows: a text with
    # another count of pages does not hold the reason.
    $ansiEsc = [string][char]27
    # The wrap of a line in the stderr of a child in pwsh 7: colour codes and the margin `|`.
    $ansiCut = "$ansiEsc[0m`r`n$ansiEsc[36;1m$ansiEsc[31;1m$ansiEsc[31;1m$ansiEsc[36;1m$ansiEsc[31;1m$ansiEsc[36;1m     | $ansiEsc[31;1m"
    $ansiHead = "$ansiEsc[31;1mException: $ansiEsc[0mC:\x\fetch-interceptor.ps1:23`r`n$ansiEsc[36;1mLine |$ansiEsc[0m`r`n$ansiEsc[36;1m     | $ansiEsc[31;1m"
    $ansiRows = [ordered]@{
        'colour codes in the reason' = @{ text = "${ansiHead}no single page target among 1 targets (0 pages${ansiCut}outside edge:// and devtools://)$ansiEsc[0m"; reason = '(0pagesoutsideedge://'; want = $true }
        'colour codes in a path' = @{ text = "${ansiHead}The specified module 'C:\Users\Jan${ansiCut}Nowak\MediaStation.Checks.psm1' was not loaded$ansiEsc[0m"; reason = 'C:\Users\Jan Nowak\MediaStation.Checks.psm1'; want = $true }
        'no colour codes' = @{ text = "     | no single page target among 1 targets (0 pages`r`n     | outside edge:// and devtools://)"; reason = '(0pagesoutsideedge://'; want = $true }
        'colour codes, another count' = @{ text = "${ansiHead}no single page target among 3 targets (2 pages${ansiCut}outside edge:// and devtools://)$ansiEsc[0m"; reason = '(0pagesoutsideedge://'; want = $false }
        'no colour codes, another count' = @{ text = "     | no single page target among 3 targets (2 pages`r`n     | outside edge:// and devtools://)"; reason = '(0pagesoutsideedge://'; want = $false }
    }
    $ansiWrong = @($ansiRows.Keys | Where-Object { (Test-ChildErrorText -Text $ansiRows[$_].text -Reason $ansiRows[$_].reason) -ne $ansiRows[$_].want })
    Report -Name 'child-error-text-rule' -Ok ($ansiWrong.Count -eq 0) -Detail "misjudged: $($ansiWrong -join ' | ')"

    # Ticket 6.9 (DW-467): Start-FetchInterceptor takes the one page of /json/list or throws with `no single page target`. A server of this script on the loopback (a TcpListener in a runspace)
    # answers the k-th request with the k-th text of a list of texts (the last text for every later request). -TargetWaitSeconds 1 keeps the case short: the child reads the list again for 1 s
    # and then throws; the refusal cases check that this takes well under the 10 s of the default, so a dropped -TargetWaitSeconds is red. No Edge starts. No process of the interceptor stays:
    # none has the folder of the case in its command line.
    function Start-FakeTargetList {
        param([string[]]$ListTexts)
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
        $listener.Start()
        $runspace = [System.Management.Automation.Runspaces.RunspaceFactory]::CreateRunspace()
        $runspace.Open()
        $shell = [System.Management.Automation.PowerShell]::Create()
        $shell.Runspace = $runspace
        [void]$shell.AddScript({
                param($Listener, $Texts)
                $bodies = @($Texts | ForEach-Object { , [System.Text.Encoding]::UTF8.GetBytes([string]$_) })
                $served = 0
                while ($true) {
                    try { $client = $Listener.AcceptTcpClient() } catch { break }
                    $body = $bodies[[Math]::Min($served, $bodies.Count - 1)]
                    $served++
                    try {
                        $stream = $client.GetStream()
                        $reader = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::ASCII)
                        while ($true) { $line = $reader.ReadLine(); if ($null -eq $line -or $line -eq '') { break } }
                        $head = [System.Text.Encoding]::ASCII.GetBytes("HTTP/1.1 200 OK`r`nContent-Type: application/json`r`nContent-Length: $($body.Length)`r`nConnection: close`r`n`r`n")
                        $stream.Write($head, 0, $head.Length)
                        $stream.Write($body, 0, $body.Length)
                        $stream.Flush()
                    }
                    catch { }
                    finally { $client.Close() }
                }
            }).AddArgument($listener).AddArgument($ListTexts)
        $handle = $shell.BeginInvoke()
        return [pscustomobject]@{ Port = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port; Listener = $listener; Shell = $shell; Runspace = $runspace; Handle = $handle }
    }
    function Stop-FakeTargetList {
        param($Server)
        try { $Server.Listener.Stop() } catch { }
        try { [void]$Server.Handle.AsyncWaitHandle.WaitOne(5000) } catch { }
        try { $Server.Shell.Dispose() } catch { }
        try { $Server.Runspace.Dispose() } catch { }
    }
    function Invoke-ListInterceptor {
        param([string[]]$ListTexts, [switch]$IncludeNewTab, [int]$TargetWaitSeconds = 1)
        $server = Start-FakeTargetList -ListTexts $ListTexts
        $caseDir = Join-Path ([System.IO.Path]::GetTempPath()) ('check-single-page-' + [Guid]::NewGuid().ToString('N'))
        $thrown = ''
        $left = @()
        $seconds = 0.0
        try {
            $clock = [System.Diagnostics.Stopwatch]::StartNew()
            try { [void](Start-FetchInterceptor -Port $server.Port -Origin $slowOrigin -ScriptDir $caseDir -HoldsFile (Join-Path $caseDir 'holds.jsonl') -TargetWaitSeconds $TargetWaitSeconds -IncludeNewTab:$IncludeNewTab) } catch { $thrown = Remove-AnsiCode -Text $_.Exception.Message }
            $seconds = $clock.Elapsed.TotalSeconds
            $left = @(Get-CimInstance Win32_Process -Filter "Name='powershell.exe' OR Name='pwsh.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($caseDir) })
        }
        finally {
            foreach ($stray in $left) { Stop-Process -Id $stray.ProcessId -Force -ErrorAction SilentlyContinue }
            Stop-FakeTargetList -Server $server
            Remove-Item -LiteralPath $caseDir -Recurse -Force -ErrorAction SilentlyContinue
        }
        return [pscustomobject]@{ Thrown = $thrown; Left = $left.Count; Seconds = $seconds }
    }
    $blankAndService = '[{"id":"blank","type":"page","title":"","url":"about:blank","webSocketDebuggerUrl":"ws://127.0.0.1:1/devtools/page/blank"},{"id":"service","type":"page","title":"","url":"https://www.netflix.com/browse","webSocketDebuggerUrl":"ws://127.0.0.1:1/devtools/page/service"}]'
    $blankAndServiceRun = Invoke-ListInterceptor -ListTexts @($blankAndService)
    Report -Name 'fetch-interceptor-refuses-blank-and-a-service-page' -Ok ($blankAndServiceRun.Thrown -like '*no single page target*' -and $blankAndServiceRun.Left -eq 0 -and $blankAndServiceRun.Seconds -lt 9) -Detail "thrown '$($blankAndServiceRun.Thrown)', processes left $($blankAndServiceRun.Left), $([int]$blankAndServiceRun.Seconds) s (under 9 s with -TargetWaitSeconds 1; the default wait is 10 s)"
    $noPageRun = Invoke-ListInterceptor -ListTexts @('[]')
    Report -Name 'fetch-interceptor-refuses-no-page' -Ok ($noPageRun.Thrown -like '*no single page target*' -and $noPageRun.Left -eq 0 -and $noPageRun.Seconds -lt 9) -Detail "thrown '$($noPageRun.Thrown)', processes left $($noPageRun.Left), $([int]$noPageRun.Seconds) s (under 9 s with -TargetWaitSeconds 1; the default wait is 10 s)"
    $closedPort = Get-FreePort
    $onePage = '[{"id":"one","type":"page","title":"","url":"https://www.netflix.com/browse","webSocketDebuggerUrl":"ws://127.0.0.1:' + $closedPort + '/devtools/page/one"}]'
    # The choice passed when the child fails at the WebSocket of the closed port: the error holds ConnectAsync, so a child that crashed for another reason is not taken for a pass.
    $onePageRun = Invoke-ListInterceptor -ListTexts @($onePage)
    Report -Name 'fetch-interceptor-takes-the-one-page' -Ok ($onePageRun.Thrown -like '*not ready*' -and $onePageRun.Thrown -like '*ConnectAsync*' -and $onePageRun.Thrown -notlike '*no single page target*' -and $onePageRun.Left -eq 0) -Detail "thrown '$($onePageRun.Thrown)', processes left $($onePageRun.Left)"
    # The list of a browser that is starting changes: the first answer has two pages, the next one has one. The interceptor reads the list again and takes the one page, so it passes the choice.
    # 5 s and not 1 s: on a loaded machine the first read can use up 1 s, and the second read never comes. A run that passes does not wait longer.
    $settleRun = Invoke-ListInterceptor -ListTexts @($blankAndService, $onePage) -TargetWaitSeconds 5
    Report -Name 'fetch-interceptor-waits-for-the-list-to-settle' -Ok ($settleRun.Thrown -like '*not ready*' -and $settleRun.Thrown -like '*ConnectAsync*' -and $settleRun.Thrown -notlike '*no single page target*' -and $settleRun.Left -eq 0) -Detail "thrown '$($settleRun.Thrown)', processes left $($settleRun.Left)"
    # Ticket backlog-62 (DW-595): -IncludeNewTab, for case 9a of check-browserhost-adopt.ps1, counts `edge://newtab/` too. The count stays one, and no other edge:// page counts.
    $newTab = '{"id":"newtab","type":"page","title":"","url":"edge://newtab/","webSocketDebuggerUrl":"ws://127.0.0.1:' + $closedPort + '/devtools/page/newtab"}'
    $settingsPage = '[{"id":"settings","type":"page","title":"","url":"edge://settings/","webSocketDebuggerUrl":"ws://127.0.0.1:' + $closedPort + '/devtools/page/settings"}]'
    $newTabRows = [ordered]@{
        'new-tab-takes-the-new-tab' = @{ list = "[$newTab]"; switch = $true; takes = $true }
        'new-tab-takes-one-service-page' = @{ list = $onePage; switch = $true; takes = $true }
        'new-tab-waits-for-the-list-to-settle' = @{ list = @(("[$newTab," + $onePage.Substring(1)), "[$newTab]"); switch = $true; takes = $true; wait = 5 }
        'refuses-the-new-tab-without-the-switch' = @{ list = "[$newTab]"; switch = $false; takes = $false; why = '(0pagesoutsideedge://' }
        'new-tab-refuses-two-pages' = @{ list = "[$newTab," + $onePage.Substring(1); switch = $true; takes = $false; why = ':2pageswithedge://newtab/counted' }
        'new-tab-refuses-another-edge-page' = @{ list = $settingsPage; switch = $true; takes = $false; why = ':0pageswithedge://newtab/counted' }
    }
    foreach ($name in $newTabRows.Keys) {
        $row = $newTabRows[$name]
        $run = Invoke-ListInterceptor -ListTexts @($row.list) -IncludeNewTab:$row.switch -TargetWaitSeconds $(if ($row.wait) { $row.wait } else { 1 })
        # The error view of the child wraps the message and pwsh 7 colours it, so Test-ChildErrorText compares the reason.
        $ok = if ($row.takes) { $run.Thrown -like '*not ready*' -and $run.Thrown -like '*ConnectAsync*' -and $run.Thrown -notlike '*no single page target*' }
        else { $run.Thrown -like '*no single page target*' -and (Test-ChildErrorText -Text $run.Thrown -Reason $row.why) -and $run.Seconds -lt 9 }
        Report -Name "fetch-interceptor-$name" -Ok ($ok -and $run.Left -eq 0) -Detail "thrown '$($run.Thrown)', processes left $($run.Left), $([int]$run.Seconds) s"
    }

    # Ticket backlog-59 (DW-468): the checks choose the page target with a function of the module, so the sync dialog of a fresh profile in Edge 158 (DW-409) is not a second page.
    # Select-PageTargets gives the list of the pages: the rule of Select-SinglePageTarget with no count, and `edge://newtab/` also with -IncludeNewTab (check-browserhost-adopt.ps1).
    $pagesSync = New-CdpTarget -Id 'sync' -Url 'edge://sync-confirmation-dialog/'
    # A socket that is not ws://: a check that connects to the dialog fails in ConnectAsync, not in GetResult as on the closed port of the good page.
    $pagesSync.webSocketDebuggerUrl = 'http://127.0.0.1:1/the-sync-dialog'
    $pagesNewTab = New-CdpTarget -Id 'newtab' -Url 'edge://newtab/'
    $pageRows = [ordered]@{
        'sync-dialog-and-blank' = @{ targets = @($pagesSync, $singleBlank); plain = 'blank'; newTab = 'blank' }
        'sync-dialog-only' = @{ targets = @($pagesSync); plain = ''; newTab = '' }
        'sync-dialog-and-two-pages' = @{ targets = @($pagesSync, $singleBlank, $singleService); plain = 'blank,service'; newTab = 'blank,service' }
        'sync-dialog-and-new-tab' = @{ targets = @($pagesSync, $pagesNewTab); plain = ''; newTab = 'newtab' }
        'new-tab-and-a-service-page' = @{ targets = @($pagesNewTab, $singleService); plain = 'service'; newTab = 'newtab,service' }
        'other-edge-and-devtools-pages' = @{ targets = @((New-CdpTarget -Id 'settings' -Url 'edge://settings/'), (New-CdpTarget -Id 'tools' -Url 'devtools://devtools/bundled/inspector.html')); plain = ''; newTab = '' }
        'targets-that-do-not-count' = @{ targets = $singleRows['pages-that-do-not-count'].targets; plain = 'blank'; newTab = 'blank' }
        'empty-list' = @{ targets = @(); plain = ''; newTab = '' }
        'null-list' = @{ targets = $null; plain = ''; newTab = '' }
        'from-json' = @{ targets = ($listText | ConvertFrom-Json); plain = 'blank'; newTab = 'blank' }
    }
    foreach ($name in $pageRows.Keys) {
        $row = $pageRows[$name]
        $plain = '<not read>'
        $newTab = '<not read>'
        $pageError = ''
        try {
            $plain = (@(Select-PageTargets -Targets $row.targets) | ForEach-Object { $_.id }) -join ','
            $newTab = (@(Select-PageTargets -Targets $row.targets -IncludeNewTab) | ForEach-Object { $_.id }) -join ','
        }
        catch { $pageError = $_.Exception.Message }
        Report -Name "select-page-targets-$name" -Ok ($pageError -eq '' -and $plain -ceq $row.plain -and $newTab -ceq $row.newTab) -Detail "got [$plain], with -IncludeNewTab [$newTab], expected [$($row.plain)] and [$($row.newTab)], error '$pageError'"
    }
    # The list and the single page follow one rule: on each row of $singleRows one page of the list is the choice of Select-SinglePageTarget, and another count is its error.
    $agreeProblems = @()
    foreach ($name in $singleRows.Keys) {
        $row = $singleRows[$name]
        $single = $null
        $singleError = ''
        try { $single = Select-SinglePageTarget -Targets $row.targets } catch { $singleError = $_.Exception.Message }
        try { $list = @(Select-PageTargets -Targets $row.targets) } catch { $agreeProblems += "${name}: $($_.Exception.Message)"; continue }
        if ($null -ne $single) { if ($list.Count -ne 1 -or $list[0].id -cne $single.id) { $agreeProblems += "${name}: the list has [$(($list | ForEach-Object { $_.id }) -join ',')], the choice is $($single.id)" } }
        elseif ($list.Count -eq 1 -or -not $singleError.Contains("($($list.Count) pages")) { $agreeProblems += "${name}: the list has $($list.Count) pages, the error is '$singleError'" }
    }
    Report -Name 'select-page-targets-agrees-with-single' -Ok ($agreeProblems.Count -eq 0) -Detail ($agreeProblems -join '; ')

    # The readiness of Start-CheckBrowser: the -Condition block of its one Wait-For, taken from the AST and run with a stand-in Get-CdpJson, which gives the k-th list to the k-th read.
    function Get-ListText {
        param([object[]]$Targets)
        return (ConvertTo-Json -InputObject @($Targets) -Compress -Depth 3)
    }
    function Invoke-ReadyCondition {
        param([scriptblock]$Condition, [string[]]$ListTexts, [switch]$Wait)
        $reads = @{ count = 0 }
        function Get-CdpJson {
            param([string]$Url)
            if ($Url -like '*/json/version') { return [pscustomobject]@{ Browser = 'stand-in' } }
            $text = $ListTexts[[Math]::Min($reads.count, $ListTexts.Count - 1)]
            $reads.count++
            $parsed = $text | ConvertFrom-Json
            return $parsed
        }
        $Port = 1
        # The literal block is bound to this script, so the stand-in is found also when Wait-For of the module runs it.
        if ($Wait) { return (Wait-For -Seconds 5 -Condition { & $Condition }) }
        return (& $Condition)
    }
    $readyRows = [ordered]@{
        'sync-dialog-and-blank' = @{ lists = @((Get-ListText -Targets @($pagesSync, $singleBlank))); ready = $true }
        'one-blank-page' = @{ lists = @((Get-ListText -Targets @($singleBlank))); ready = $true }
        'blank-and-a-service-page' = @{ lists = @((Get-ListText -Targets @($singleBlank, $singleService))); ready = $false }
        'one-service-page' = @{ lists = @((Get-ListText -Targets @($singleService))); ready = $false }
        'sync-dialog-only' = @{ lists = @((Get-ListText -Targets @($pagesSync))); ready = $false }
        'empty-list' = @{ lists = @('[]'); ready = $false }
        'waits-for-the-page' = @{ lists = @('[]', (Get-ListText -Targets @($pagesSync, $singleBlank))); ready = $true; wait = $true }
    }
    foreach ($name in $readyRows.Keys) {
        $row = $readyRows[$name]
        $ready = $null
        $readyError = ''
        try {
            $startBrowser = $moduleAst.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Start-CheckBrowser' }, $true)
            $waits = @($startBrowser.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Wait-For' }, $true))
            if ($waits.Count -ne 1) { throw "Start-CheckBrowser calls Wait-For $($waits.Count) times, expected 1" }
            $conditionAst = @($waits[0].CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.ScriptBlockExpressionAst] })[0]
            $condition = [scriptblock]::Create($conditionAst.ScriptBlock.EndBlock.Extent.Text)
            $ready = Invoke-ReadyCondition -Condition $condition -ListTexts $row.lists -Wait:([bool]$row.wait)
        }
        catch { $readyError = $_.Exception.Message }
        Report -Name "check-browser-ready-$name" -Ok ($readyError -eq '' -and $ready -is [bool] -and $ready -eq $row.ready) -Detail "ready '$ready', expected '$($row.ready)', error '$readyError'"
    }

    # The page choice of each check: its function, taken from the AST of the file and run on a stand-in /json/list.
    function Invoke-CheckSite {
        param([string]$File, [string[]]$Functions, [scriptblock]$Call, [string]$ListText)
        $value = ''
        $thrown = ''
        $server = $null
        try {
            $siteAst = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $File), [ref]$null, [ref]$null)
            $definitions = foreach ($functionName in $Functions) {
                $found = $siteAst.Find({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq $functionName }, $true)
                if ($null -eq $found) { throw "the function $functionName is not in $File" }
                $found.Extent.Text
            }
            $server = Start-FakeTargetList -ListTexts @($ListText)
            $value = (@(& {
                        $CdpPort = $server.Port
                        $cdpBase = "http://127.0.0.1:$CdpPort"
                        . ([scriptblock]::Create($definitions -join "`n"))
                        & $Call
                    })) -join ','
        }
        catch { $thrown = $_.Exception.Message }
        finally { if ($null -ne $server) { Stop-FakeTargetList -Server $server } }
        return [pscustomobject]@{ Value = $value; Thrown = $thrown }
    }
    $siteLists = @{
        'sync-dialog-and-a-page' = Get-ListText -Targets @($pagesSync, $singleService)
        'sync-dialog-and-two-pages' = Get-ListText -Targets @($pagesSync, $singleBlank, $singleService)
        'sync-dialog-only' = Get-ListText -Targets @($pagesSync)
        'sync-dialog-and-new-tab' = Get-ListText -Targets @($pagesSync, $pagesNewTab)
        'new-tab-and-a-page' = Get-ListText -Targets @($pagesNewTab, $singleService)
    }
    $pageError = '*page target*'
    $oneSocket = [ordered]@{
        'sync-dialog-and-a-page' = @{ value = $singleService.webSocketDebuggerUrl }
        'sync-dialog-and-two-pages' = @{ error = $pageError }
        'sync-dialog-only' = @{ error = $pageError }
    }
    $pageList = [ordered]@{
        'sync-dialog-and-a-page' = @{ value = $singleService.url }
        'sync-dialog-and-two-pages' = @{ value = "$($singleBlank.url),$($singleService.url)" }
        'sync-dialog-only' = @{ value = '' }
    }
    $sites = @(
        @{ name = 'browserhost-action'; file = 'check-browserhost-action.ps1'; functions = @('Get-PageWebSocket'); call = { Get-PageWebSocket }; rows = $oneSocket },
        @{ name = 'browserhost-adopt'; file = 'check-browserhost-adopt.ps1'; functions = @('Get-PageTarget'); call = { (Get-PageTarget).url }; rows = [ordered]@{
                'sync-dialog-and-a-page' = @{ value = $singleService.url }
                'sync-dialog-and-two-pages' = @{ error = '*expected one page target*found 2*' }
                'sync-dialog-only' = @{ error = '*expected one page target*found 0*' }
                'sync-dialog-and-new-tab' = @{ value = $pagesNewTab.url }
                'new-tab-and-a-page' = @{ error = '*expected one page target*found 2*' }
            }
        },
        @{ name = 'browserhost-cdp-reset'; file = 'check-browserhost-cdp-reset.ps1'; functions = @('Get-PageTargets'); call = { Get-PageTargets | ForEach-Object { $_.url } }; rows = $pageList },
        @{ name = 'browserhost-reconnect'; file = 'check-browserhost-reconnect.ps1'; functions = @('New-CdpClient', 'Get-PageTargets'); call = { Get-PageTargets | ForEach-Object { $_.url } }; rows = $pageList },
        @{ name = 'browserhost-reload'; file = 'check-browserhost-reload.ps1'; functions = @('Get-PageWebSocket'); call = { Get-PageWebSocket }; rows = $oneSocket },
        @{ name = 'netflix-dpad'; file = 'check-netflix-dpad/helpers.ps1'; functions = @('Get-PageWebSocket'); call = { Get-PageWebSocket }; rows = $oneSocket },
        @{ name = 'netflix-pause'; file = 'check-netflix-pause.ps1'; functions = @('Get-PageWebSocket'); call = { Get-PageWebSocket }; rows = $oneSocket },
        @{ name = 'netflix-playback'; file = 'check-netflix-playback.ps1'; functions = @('Get-PageWebSocket'); call = { Get-PageWebSocket }; rows = $oneSocket },
        @{ name = 'netflix-screens'; file = 'check-netflix-screens.ps1'; functions = @('Get-PageWebSocket'); call = { Get-PageWebSocket }; rows = $oneSocket },
        @{ name = 'supervise-url'; file = 'check-supervise.ps1'; functions = @('Get-CheckPageUrl'); call = { Get-CheckPageUrl -Port $CdpPort }; rows = [ordered]@{
                'sync-dialog-and-a-page' = @{ value = $singleService.url }
                'sync-dialog-and-two-pages' = @{ error = $pageError }
                'sync-dialog-only' = @{ error = $pageError }
            }
        },
        # The webSocketDebuggerUrl of the list points to a closed port: a good choice ends with the error of the connection (GetResult), not with the error of the rule.
        @{ name = 'supervise-evaluate'; file = 'check-supervise.ps1'; functions = @('Invoke-CheckPageEvaluate'); call = { Invoke-CheckPageEvaluate -Port $CdpPort -Expression '1' }; rows = [ordered]@{
                'sync-dialog-and-a-page' = @{ error = '*GetResult*' }
                'sync-dialog-and-two-pages' = @{ error = $pageError }
                'sync-dialog-only' = @{ error = $pageError }
            }
        }
    )
    foreach ($site in $sites) {
        foreach ($name in $site.rows.Keys) {
            $expected = $site.rows[$name]
            $run = Invoke-CheckSite -File $site.file -Functions $site.functions -Call $site.call -ListText $siteLists[$name]
            $ok = if ($expected.ContainsKey('value')) { $run.Thrown -eq '' -and $run.Value -ceq $expected.value } else { $run.Thrown -like $expected.error }
            Report -Name "page-target-site-$($site.name)-$name" -Ok $ok -Detail "value '$($run.Value)', thrown '$($run.Thrown)', expected $(if ($expected.ContainsKey('value')) { "value '$($expected.value)'" } else { "an error like '$($expected.error)'" })"
        }
    }
    # check-shell-long-title has its choice in a loop of the script: the loop of the AST, with an empty list first and then the sync dialog ahead of `about:blank`.
    $titleServer = $null
    $titleTarget = $null
    $titleError = ''
    try {
        $titleLoop = $longTitleAst.Find({ param($n) $n -is [System.Management.Automation.Language.WhileStatementAst] -and $n.Condition.Extent.Text -match '\$target\b' }, $true)
        if ($null -eq $titleLoop) { throw 'no loop on $target in check-shell-long-title.ps1' }
        $titleServer = Start-FakeTargetList -ListTexts @('[]', (Get-ListText -Targets @($pagesSync, $singleBlank)))
        $titleTarget = & {
            $cdpPort = $titleServer.Port
            $target = $null
            $deadline = [DateTimeOffset]::UtcNow.AddSeconds(5)
            . ([scriptblock]::Create($titleLoop.Extent.Text))
            $target
        }
    }
    catch { $titleError = $_.Exception.Message }
    finally { if ($null -ne $titleServer) { Stop-FakeTargetList -Server $titleServer } }
    Report -Name 'page-target-site-shell-long-title' -Ok ($titleError -eq '' -and $null -ne $titleTarget -and $titleTarget.id -ceq 'blank') -Detail "target '$($titleTarget.url)', error '$titleError'"
    # The interceptor against a real browser: the 7 cases of $edgeHeadlessCases (Invoke-EdgeHeadlessCases, defined above; ticket 4.6). It runs in every run, with -NoDesktop too (ticket 4.7).
    Invoke-EdgeHeadlessCases
    Report -Name 'window-title-text-no-window' -Ok ((Get-WindowTitleText -Handle ([IntPtr]::Zero)) -ceq '') -Detail 'a zero handle has a title'
    $shellLines = @('{"msg":"start","pid":4243}', '{"msg":"managedShell","data":{"hwnd":1234}}')
    [System.IO.File]::WriteAllText((Join-Path $sinceLog 'mediastation-20260102.jsonl'), ($shellLines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding $false))
    $shellApp = [pscustomobject]@{ Id = 4243; MainWindowHandle = [IntPtr]77 }
    $noShellApp = [pscustomobject]@{ Id = 9999; MainWindowHandle = [IntPtr]88 }
    Report -Name 'managed-shell-handle' -Ok ((Get-ManagedShellHandle -App $shellApp) -eq [IntPtr]1234) -Detail 'the managedShell entry did not win'
    Report -Name 'managed-shell-handle-fallback' -Ok ((Get-ManagedShellHandle -App $noShellApp) -eq [IntPtr]88) -Detail 'no managedShell entry did not fall back to the main window'
    $script:titleReads = 0
    $lateTitle = Wait-WindowTitle -Handle ([IntPtr]1) -Contains 'check-file' -Seconds 5 -TitleReader { $script:titleReads++; if ($script:titleReads -lt 4) { 'Notepad' } else { 'check-file.txt - Notepad' } }
    Report -Name 'wait-window-title-late' -Ok ($lateTitle -ceq 'check-file.txt - Notepad' -and $script:titleReads -eq 4) -Detail "title '$lateTitle' after $($script:titleReads) reads"
    $neverTitle = Wait-WindowTitle -Handle ([IntPtr]1) -Contains 'check-file' -Seconds 0.3 -TitleReader { 'Notepad' }
    Report -Name 'wait-window-title-never' -Ok ($neverTitle -ceq 'Notepad') -Detail "title '$neverTitle'"
    Report -Name 'wait-window-title-no-window' -Ok ((Wait-WindowTitle -Handle ([IntPtr]::Zero) -Contains 'x' -Seconds 0.3) -ceq '') -Detail 'a zero handle has a title'
    Report -Name 'popup-host-class' -Ok ((Test-PopupHostClass -ClassName 'Microsoft.UI.Content.PopupWindowSiteBridge') -and (Test-PopupHostClass -ClassName 'Microsoft.UI.Content.PopupWindowSiteBridge2') -and -not (Test-PopupHostClass -ClassName '#32770') -and -not (Test-PopupHostClass -ClassName 'Notepad') -and -not (Test-PopupHostClass -ClassName '') -and -not (Test-PopupHostClass -ClassName 'My.Microsoft.UI.Content.PopupWindowSiteBridge')) -Detail 'the popup host of a packaged Notepad was taken for a dialog, or a dialog for a popup host'
    Report -Name 'notepad-process-count' -Ok ((Get-NotepadProcessCount) -is [int]) -Detail 'not an int'
    # --- Stop-Profile. ---

    $script:profileCalls = 0
    $roots = @([pscustomobject]@{ ProcessId = $deadPid; CommandLine = 'msedge.exe --user-data-dir=C:\x' })
    # The first call lists the roots; later ones only those still alive, as a real process list would.
    $listing = { $script:profileCalls++; if ($script:profileCalls -eq 1) { return $roots }; @($roots | Where-Object { $null -ne (Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue) }) }
    $thrown = $null
    try { Stop-Profile -ProfileProcesses $listing } catch { $thrown = $_.Exception.Message }
    Report -Name 'stop-profile-dead-root' -Ok ($null -eq $thrown -and $script:profileCalls -ge 2) -Detail "thrown: $thrown; calls $($script:profileCalls)"
    $rootInfo = New-Object System.Diagnostics.ProcessStartInfo 'ping.exe', '-n 600 127.0.0.1'
    $rootInfo.CreateNoWindow = $true
    $rootInfo.UseShellExecute = $false
    $rootInfo.RedirectStandardOutput = $true
    $liveRoot = [System.Diagnostics.Process]::Start($rootInfo)
    $script:profileCalls = 0
    $roots = @([pscustomobject]@{ ProcessId = $liveRoot.Id; CommandLine = 'msedge.exe --user-data-dir=C:\x' })
    Set-CheckContext -ProfileProcesses $listing
    $thrown = $null
    try { Stop-Profile } catch { $thrown = $_.Exception.Message }
    Report -Name 'stop-profile-live-root' -Ok ($null -eq $thrown -and $liveRoot.WaitForExit(0) -and $null -eq (Get-Process -Id $liveRoot.Id -ErrorAction SilentlyContinue)) -Detail "thrown: $thrown; exited $($liveRoot.HasExited)"
    Set-CheckContext -ProfileProcesses $null
    $thrown = $null
    try { Stop-Profile } catch { $thrown = $_.Exception.Message }
    Report -Name 'stop-profile-no-callback' -Ok ($thrown -like 'Stop-Profile: no ProfileProcesses callback*') -Detail "thrown: $thrown"

    # --- BrowserHost scripts on the module (ticket backlog-21). ---

    # Criterion 1: each of the 9 functions has one definition, in the module (AST).
    $ticketNames = @('Wait-For', 'Stop-Profile', 'Set-Front', 'Send-Key', 'Save-Evidence', 'Note', 'Get-RunEntries', 'Get-ProfileProcesses', 'Add-Jsonl')
    function Get-NamedDefinitions {
        # The name of every function of $Ast that is one of $Names, one entry per definition. A scope prefix (`function script:Note`) is removed first.
        param([System.Management.Automation.Language.Ast]$Ast, [string[]]$Names)
        $all = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true))
        return @($all | ForEach-Object { $_.Name -replace '^(global|script|local|private):', '' } | Where-Object { $Names -contains $_ })
    }
    $bhScripts = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'check-browserhost-*.ps1')
    $bhCopies = New-Object System.Collections.Generic.List[string]
    foreach ($bhScript in $bhScripts) {
        $bhAst = [System.Management.Automation.Language.Parser]::ParseFile($bhScript.FullName, [ref]$null, [ref]$null)
        foreach ($name in @(Get-NamedDefinitions -Ast $bhAst -Names $ticketNames)) { $bhCopies.Add(('{0} defines {1}' -f $bhScript.Name, $name)) }
    }
    $moduleCounts = @($ticketNames | Where-Object { @(Get-NamedDefinitions -Ast $moduleAst -Names @($_)).Count -ne 1 })
    Report -Name 'browserhost-copies' -Ok ($bhScripts.Count -gt 0 -and $bhCopies.Count -eq 0 -and $moduleCounts.Count -eq 0) -Detail ("scripts found $($bhScripts.Count); defined in a script: [$($bhCopies -join '; ')]; not exactly once in the module: [$($moduleCounts -join ', ')]")
    $copyProbes = @(
        @{ source = 'function Wait-For { }'; expect = 1 },
        @{ source = "function Get-ProfileProcesses { 1 }`nfunction Other { }"; expect = 1 },
        @{ source = "function Note { }`nfunction Add-Jsonl { }"; expect = 2 },
        @{ source = 'function Get-ProfileProcessesX { }'; expect = 0 },
        @{ source = 'Get-ProfileProcesses -ProfileDir $x'; expect = 0 },
        @{ source = 'function Problem { }'; expect = 0 },
        @{ source = 'function script:Note { }'; expect = 1 },
        @{ source = 'function global:Get-ProfileProcesses { }'; expect = 1 }
    )
    $wrong = @($copyProbes | Where-Object { @(Get-NamedDefinitions -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_.source, [ref]$null, [ref]$null)) -Names $ticketNames).Count -ne $_.expect } | ForEach-Object { $_.source })
    Report -Name 'browserhost-copies-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

    # Every call of Get-ProfileProcesses in a BrowserHost script passes `-ProfileDir $profileDir`: a bare call (a copy from a check-netflix-* script) or another
    # argument (a typo such as $profilDir, a parent folder such as $profilesRoot, which matches every profile under it) would show only when the callback runs,
    # in the middle of a live run. The named form is required: a positional or splatted call is reported too.
    function Get-BareProfileCalls {
        # "line" of every call of Get-ProfileProcesses in $Ast (also module-qualified) whose -ProfileDir argument is not the variable $profileDir.
        param([System.Management.Automation.Language.Ast]$Ast)
        $bare = New-Object System.Collections.Generic.List[string]
        foreach ($call in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true)) {
            $commandName = $call.GetCommandName()
            if ($null -eq $commandName -or ($commandName -replace '^.*\\', '') -ne 'Get-ProfileProcesses') { continue }
            $elements = @($call.CommandElements)
            $argumentOk = $false
            for ($i = 1; $i -lt $elements.Count; $i++) {
                $element = $elements[$i]
                if (-not ($element -is [System.Management.Automation.Language.CommandParameterAst] -and $element.ParameterName -eq 'ProfileDir')) { continue }
                $value = $element.Argument
                if ($null -eq $value -and $i + 1 -lt $elements.Count -and -not ($elements[$i + 1] -is [System.Management.Automation.Language.CommandParameterAst])) { $value = $elements[$i + 1] }
                $argumentOk = $value -is [System.Management.Automation.Language.VariableExpressionAst] -and $value.VariablePath.UserPath -eq 'profileDir'
            }
            if (-not $argumentOk) { $bare.Add([string]$call.Extent.StartLineNumber) }
        }
        return $bare.ToArray()
    }
    $bareCalls = New-Object System.Collections.Generic.List[string]
    foreach ($bhScript in $bhScripts) {
        $bhAst = [System.Management.Automation.Language.Parser]::ParseFile($bhScript.FullName, [ref]$null, [ref]$null)
        foreach ($line in @(Get-BareProfileCalls -Ast $bhAst)) { $bareCalls.Add(('{0}:{1}' -f $bhScript.Name, $line)) }
    }
    Report -Name 'browserhost-profile-calls' -Ok ($bhScripts.Count -gt 0 -and $bareCalls.Count -eq 0) -Detail ("scripts found $($bhScripts.Count); Get-ProfileProcesses without -ProfileDir `$profileDir: " + ($bareCalls -join ', '))
    $callProbes = @(
        @{ source = '$a = Get-ProfileProcesses'; expect = 1 },
        @{ source = 'Set-CheckContext -ProfileProcesses { Get-ProfileProcesses }'; expect = 1 },
        @{ source = 'if ((Get-ProfileProcesses).Count -gt 0) { }'; expect = 1 },
        @{ source = 'Set-CheckContext -ProfileProcesses { Get-ProfileProcesses -ProfileDir $profileDir }'; expect = 0 },
        @{ source = '"left: $(@(Get-ProfileProcesses -ProfileDir $profileDir | ForEach-Object { $_.ProcessId }) -join '','')"'; expect = 0 },
        @{ source = '"left: $(@(Get-ProfileProcesses | ForEach-Object { $_.ProcessId }) -join '','')"'; expect = 1 },
        @{ source = 'function Get-ProfileProcesses { }'; expect = 0 },
        @{ source = 'Get-ProfileProcesses -ProfileDir:$profileDir'; expect = 0 },
        @{ source = 'MediaStation.Checks\Get-ProfileProcesses'; expect = 1 },
        @{ source = 'MediaStation.Checks\Get-ProfileProcesses -ProfileDir $profileDir'; expect = 0 },
        @{ source = 'Get-ProfileProcesses -ProfileDir $profilesRoot'; expect = 1 },
        @{ source = 'Get-ProfileProcesses -ProfileDir $profilDir'; expect = 1 },
        @{ source = "Get-ProfileProcesses -ProfileDir ''"; expect = 1 },
        @{ source = 'Get-ProfileProcesses -ProfileDir'; expect = 1 },
        @{ source = 'Get-ProfileProcesses -ProfileDir -Processes $p'; expect = 1 },
        @{ source = 'Get-ProfileProcesses $profileDir'; expect = 1 }
    )
    $wrong = @($callProbes | Where-Object { @(Get-BareProfileCalls -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_.source, [ref]$null, [ref]$null))).Count -ne $_.expect } | ForEach-Object { $_.source })
    Report -Name 'browserhost-profile-calls-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

    # Get-ProfileProcesses on process rows (the I/O matrix of the plan).
    # [object], not [string]: a [string] parameter turns $null into '', and the "no command line" row must hold a real $null (a CIM row that cannot be read).
    function New-ProcessRow { param([object]$CommandLine) return [pscustomobject]@{ ProcessId = 1; CommandLine = $CommandLine } }
    $profileA = 'C:\p\a'
    $profileProbes = @(
        @{ name = 'quoted path'; line = 'msedge.exe "--user-data-dir=C:\p\a" --x'; expect = 1 },
        @{ name = 'no quotes'; line = 'msedge.exe --user-data-dir=C:\p\a --x'; expect = 1 },
        @{ name = 'other profile'; line = 'msedge.exe --user-data-dir=C:\q\b --x'; expect = 0 },
        @{ name = 'no command line'; line = $null; expect = 0 },
        @{ name = 'empty command line'; line = ''; expect = 0 }
    )
    $profileWrong = New-Object System.Collections.Generic.List[string]
    foreach ($probe in $profileProbes) {
        $listed = @(Get-ProfileProcesses -ProfileDir $profileA -Processes @(New-ProcessRow -CommandLine $probe.line))
        if ($listed.Count -ne $probe.expect) { $profileWrong.Add("$($probe.name): found $($listed.Count), expected $($probe.expect)") }
    }
    $oneRow = New-ProcessRow -CommandLine 'msedge.exe --user-data-dir=C:\p\a'
    # The callers read `.Count` of the call itself: no rows still counts 0.
    $noneCount = (Get-ProfileProcesses -ProfileDir $profileA -Processes @()).Count
    if ($noneCount -ne 0) { $profileWrong.Add("no rows .Count $noneCount, expected 0") }
    # No -Processes: the CIM query for msedge.exe and chrome.exe, for a profile nobody uses.
    $unusedProfile = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-unused-profile-' + [Guid]::NewGuid().ToString('N'))
    $defaultCount = (Get-ProfileProcesses -ProfileDir $unusedProfile).Count
    if ($defaultCount -ne 0) { $profileWrong.Add("default source, unused profile: found $defaultCount, expected 0") }
    # An empty, blank or missing directory must be refused with an exception (not a prompt): "*--user-data-dir=*" would match every Edge.
    foreach ($emptyCase in @(@{ name = 'empty'; args = @{ ProfileDir = '' } }, @{ name = 'blank'; args = @{ ProfileDir = '  ' } }, @{ name = 'missing'; args = @{} })) {
        $emptyThrown = $null
        $emptyResult = @()
        $emptyArgs = $emptyCase.args
        try { $emptyResult = @(Get-ProfileProcesses @emptyArgs -Processes @($oneRow)) } catch { $emptyThrown = $_.Exception.Message }
        if ($emptyThrown -notlike 'Get-ProfileProcesses: -ProfileDir is required*' -or $emptyResult.Count -ne 0) { $profileWrong.Add("$($emptyCase.name) -ProfileDir: threw [$emptyThrown], returned $($emptyResult.Count)") }
    }
    # An explicit -Processes $null is a given source (no rows), not the CIM query.
    $nullSourceCount = @(Get-ProfileProcesses -ProfileDir $profileA -Processes $null).Count
    if ($nullSourceCount -ne 0) { $profileWrong.Add("-Processes `$null: found $nullSourceCount, expected 0") }
    Report -Name 'get-profile-processes' -Ok ($profileWrong.Count -eq 0) -Detail ($profileWrong -join '; ')

    # The CIM default finds a real process by name and command line, for both names of its filter: a copy of cmd.exe named msedge.exe and one named
    # chrome.exe (not a browser), each with its own folder in its command line. The copies live only until they are counted; an error (a blocked copy or
    # start, a WMI fault) is a FAIL row with the reason, and the cases below still run.
    $cimTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-cim-' + [Guid]::NewGuid().ToString('N'))
    $cimOther = Join-Path $cimTemp 'other'
    $cimProcesses = New-Object System.Collections.Generic.List[System.Diagnostics.Process]
    $cimProblems = New-Object System.Collections.Generic.List[string]
    try {
        [void](New-Item -ItemType Directory -Path $cimTemp -Force)
        foreach ($cimName in @('msedge.exe', 'chrome.exe')) {
            $cimProfile = Join-Path $cimTemp ('profile-' + $cimName)
            $cimExeDir = Join-Path $cimTemp ('bin-' + $cimName)
            [void](New-Item -ItemType Directory -Path $cimExeDir -Force)
            $cimExe = Join-Path $cimExeDir $cimName
            Copy-Item -LiteralPath (Join-Path $env:SystemRoot 'System32\cmd.exe') -Destination $cimExe
            $cimProcess = Start-Process -FilePath $cimExe -ArgumentList "/c ping -n 30 127.0.0.1 >nul & rem --user-data-dir=$cimProfile" -WindowStyle Hidden -PassThru
            $cimProcesses.Add($cimProcess)
            [void](Wait-For -Seconds 10 -Condition { @(Get-ProfileProcesses -ProfileDir $cimProfile).Count -eq 1 })
            $cimFound = @(Get-ProfileProcesses -ProfileDir $cimProfile).Count
            try { & taskkill.exe /PID $cimProcess.Id /T /F 2>&1 | Out-Null } catch { }
            [void]$cimProcess.WaitForExit(5000)
            if ($cimFound -ne 1) { $cimProblems.Add("${cimName}: found $cimFound for its folder, expected 1") }
        }
        $cimFoundOther = @(Get-ProfileProcesses -ProfileDir $cimOther).Count
        if ($cimFoundOther -ne 0) { $cimProblems.Add("another folder: found $cimFoundOther, expected 0") }
    }
    catch { $cimProblems.Add("could not run: $($_.Exception.Message)") }
    finally {
        foreach ($cimProcess in $cimProcesses) {
            if (-not $cimProcess.HasExited) { try { & taskkill.exe /PID $cimProcess.Id /T /F 2>&1 | Out-Null; [void]$cimProcess.WaitForExit(5000) } catch { } }
        }
        Remove-Item -LiteralPath $cimTemp -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $cimTemp) { $cimProblems.Add("left behind: $cimTemp") }
    }
    Report -Name 'get-profile-processes-cim' -Ok ($cimProblems.Count -eq 0) -Detail ('default source (msedge.exe and chrome.exe copies of cmd.exe): ' + ($cimProblems -join '; '))

    # Criterion 3: a script without its module ends with a code other than 0 and names the module. Each script alone in a new folder, started from %TEMP%.
    $missingNames = @('tracer', 'reconnect', 'errors', 'adopt', 'restart')
    $missingTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-missing-' + [Guid]::NewGuid().ToString('N'))
    $missingWrong = New-Object System.Collections.Generic.List[string]
    $hostExe = (Get-Process -Id $PID).Path
    Push-Location -LiteralPath ([System.IO.Path]::GetTempPath())
    try {
        foreach ($missingName in $missingNames) {
            try {
                $missingDir = Join-Path $missingTemp $missingName
                [void](New-Item -ItemType Directory -Path $missingDir -Force)
                $missingCopy = Join-Path $missingDir "check-browserhost-$missingName.ps1"
                Copy-Item -LiteralPath (Join-Path $PSScriptRoot "check-browserhost-$missingName.ps1") -Destination $missingCopy
                # Windows PowerShell turns native stderr into a terminating error under 'Stop'; the child's error text is what is read here.
                $missingOut = @(& {
                        $ErrorActionPreference = 'Continue'
                        & $hostExe -NoProfile -ExecutionPolicy Bypass -File $missingCopy -SelfTest 2>&1 | ForEach-Object { [string]$_ }
                    })
                $missingCode = $LASTEXITCODE
                # The error must name the full path of the missing module next to the copy. Both editions wrap long lines (5.1 inside the path, 7 with a
                # "| " margin) and pwsh 7 colours them, so Test-ChildErrorText compares the output with the path.
                $missingExpected = Join-Path $missingDir 'MediaStation.Checks.psm1'
                if ($missingCode -eq 0 -or -not (Test-ChildErrorText -Text ($missingOut -join '') -Reason $missingExpected)) { $missingWrong.Add("${missingName}: exit $missingCode, output [$($missingOut -join ' | ')]") }
            }
            catch { $missingWrong.Add("${missingName}: could not run: $($_.Exception.Message)") }
        }
    }
    finally {
        Pop-Location
        Remove-Item -LiteralPath $missingTemp -Recurse -Force -ErrorAction SilentlyContinue
    }
    Report -Name 'missing-module' -Ok ($missingWrong.Count -eq 0) -Detail ($missingWrong -join '; ')
}
finally {
    if ($null -ne $sleeper -and -not $sleeper.HasExited) { try { $sleeper.Kill() } catch { } }
    if ($null -ne $liveRoot -and -not $liveRoot.HasExited) { try { $liveRoot.Kill() } catch { } }
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}

# --- Ticket 5.7 (DW-455; the deferrals D2, D4 and D5 of plans 3.8, 3.11 and 3.14): the could-not-run exit of two live checks and the wiring of the STEP lines of four others. ---
# No window, no app, no Edge and no Netflix: a child of this edition that stops at "no MediaStation.exe", and rules that read the real scripts (AST) and their own mutations.
$quoteChars = [char[]]@([char]39, [char]34)

function Get-CommandArgText {
    # The text of the argument after -<Param> in a command (quotes removed), or $null when the command has no such parameter.
    param([System.Management.Automation.Language.CommandAst]$Command, [string]$Param)
    $elements = @($Command.CommandElements)
    for ($i = 0; $i -lt $elements.Count - 1; $i++) {
        if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ceq $Param) { return $elements[$i + 1].Extent.Text.Trim($quoteChars) }
    }
    return $null
}

function Get-StepsLiteral {
    # The ids of the `$Steps = @(...)` literal of a script, in order (the string constants of the one assignment at its top level), or $null when there is not exactly one such assignment.
    param([System.Management.Automation.Language.Ast]$Ast)
    $assignments = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -ceq '$Steps' }, $false))
    if ($assignments.Count -ne 1) { return $null }
    return @($assignments[0].Right.FindAll({ param($n) $n -is [System.Management.Automation.Language.StringConstantExpressionAst] }, $true) | ForEach-Object { [string]$_.Value })
}

function Invoke-NoExeChild {
    # A live check as a child of this edition with no MediaStation.exe: LOCALAPPDATA is a temp folder (restored at the end), -MediaStation is a file that is not there and -LogsDir is a folder of the temp
    # folder. The check stops at its first preflight line, before the foreground lock, so no app, no Edge and no file is made. Returns the exit code, the output lines and the files that were made.
    # -Manual passes -Manual to the child (ticket 6.13, AD-21: a live check refuses without the variable of the live-run script or -Manual). -OwnerEnv: not given = the variable
    # MS_FOREGROUND_LOCK_OWNER of this process as it is; '' = removed for the child; text = that value for the child. The value of this process is put back at the end.
    param([string]$Script, [switch]$Manual, [string]$OwnerEnv)
    $ownerGiven = $PSBoundParameters.ContainsKey('OwnerEnv')
    $ownerBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    $manualArguments = [string[]]@(if ($Manual) { '-Manual' })
    $childTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-noexe-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $childTemp -Force)
    $savedAppData = $env:LOCALAPPDATA
    $savedErrorPreference = $ErrorActionPreference
    try {
        $env:LOCALAPPDATA = $childTemp
        # Windows PowerShell turns native stderr into a terminating error under 'Stop'; the text of the child is what is read here.
        $ErrorActionPreference = 'Continue'
        if ($ownerGiven) { Set-ForegroundLockEnvOwner -Value $(if ($OwnerEnv.Length -eq 0) { $null } else { $OwnerEnv }) }
        $childOut = @(& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $Script) @manualArguments -MediaStation (Join-Path $childTemp 'missing.exe') -LogsDir (Join-Path $childTemp 'logs') 2>&1 | ForEach-Object { [string]$_ })
        $childCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $savedErrorPreference
        $env:LOCALAPPDATA = $savedAppData
        if ($ownerGiven) { Set-ForegroundLockEnvOwner -Value $ownerBefore }
    }
    $made = @(Get-ChildItem -LiteralPath $childTemp -Recurse -Force -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName.Substring($childTemp.Length) })
    Remove-Item -LiteralPath $childTemp -Recurse -Force -ErrorAction SilentlyContinue
    return [pscustomobject]@{ Code = $childCode; Lines = $childOut; Made = $made }
}

function Get-NoExeProblems {
    # What the case must find in a run with no exe: exit 2, one `STEP <id> COULD-NOT-RUN no-build` for each id of $Steps of the script (a missing exe is the reason no-build, ticket 6.23, AD-22) (in its order, no other STEP line), a clean count (Get-StepLineProblems),
    # exactly one `VERDICT could not run: MediaStation.exe not found:` line after the last STEP line, and no file made.
    param([string]$Script, [object]$Run)
    $problems = New-Object System.Collections.Generic.List[string]
    $ids = @(Get-StepsLiteral -Ast ([System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $Script), [ref]$null, [ref]$null)))
    if ($ids.Count -eq 0) { $problems.Add("${Script}: no `$Steps literal"); return $problems.ToArray() }
    if ($Run.Code -ne 2) { $problems.Add("exit code $($Run.Code), expected 2") }
    $want = @($ids | ForEach-Object { "STEP $_ COULD-NOT-RUN no-build" })
    $got = @($Run.Lines | Where-Object { $_.StartsWith('STEP ') })
    if (($got -join ' | ') -cne ($want -join ' | ')) { $problems.Add("STEP lines [$($got -join ' | ')], expected [$($want -join ' | ')]") }
    foreach ($counted in @(Get-StepLineProblems -Lines $Run.Lines -Steps $ids)) { $problems.Add("STEP line count: $counted") }
    $verdictAt = @(for ($k = 0; $k -lt $Run.Lines.Count; $k++) { if ($Run.Lines[$k].StartsWith('VERDICT could not run: MediaStation.exe not found:')) { $k } })
    $lastStepAt = [array]::FindLastIndex([string[]]$Run.Lines, [Predicate[string]]{ param($l) $l.StartsWith('STEP ') })
    if ($verdictAt.Count -ne 1) { $problems.Add("$($verdictAt.Count) lines 'VERDICT could not run: MediaStation.exe not found:', expected 1") }
    elseif ($verdictAt[0] -lt $lastStepAt) { $problems.Add('the VERDICT line comes before the last STEP line') }
    if ($Run.Made.Count -gt 0) { $problems.Add("files made in LOCALAPPDATA: $($Run.Made -join ', ')") }
    return $problems.ToArray()
}

foreach ($noExeScript in @('check-browserhost-action.ps1', 'check-browserhost-reload.ps1', 'check-moonlight-host.ps1')) {
    $noExeRun = Invoke-NoExeChild -Script $noExeScript -Manual
    $noExeProblems = @(Get-NoExeProblems -Script $noExeScript -Run $noExeRun)
    Report -Name ($noExeScript -replace '^check-', '' -replace '\.ps1$', '-could-not-run') -Ok ($noExeProblems.Count -eq 0) -Detail ("$($noExeProblems -join '; '); output [$($noExeRun.Lines -join ' | ')]")
}

# D4 (plan 3.11; rule 4 changed in ticket 6.23 for no-hardware:<kind>): the wiring of the steps of check-install, check-hotfix-driver and check-update. A step 1.. of `$Steps` has one `Add-StepBegin -Id '<id>'`, one `Complete-Step` named '<id> ...' and one
# `Save-StepResult -Id '<id>'` right after it with the same -Found; the reason of a stop is on the list of the module or is no-hardware:<kind>, and the lock and the preflight give 'lock' and 'busy'. Step 0 has only its `Save-StepResult -Id '0'` (the module writes the result; since backlog-47 the check does not).
$stepReasonList = @(& (Get-Module MediaStation.Checks) { $script:StepReasons })
function Get-StepWiringProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [string[]]$Reasons)
    $problems = New-Object System.Collections.Generic.List[string]
    $steps = Get-StepsLiteral -Ast $Ast
    if ($null -eq $steps) { $problems.Add("${Label}: there is not exactly one `$Steps literal"); return $problems.ToArray() }
    $commands = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true))
    $begun = @($commands | Where-Object { $_.GetCommandName() -ceq 'Add-StepBegin' } | ForEach-Object { [string](Get-CommandArgText -Command $_ -Param 'Id') })
    $saves = @($commands | Where-Object { $_.GetCommandName() -ceq 'Save-StepResult' })
    $completes = @($commands | Where-Object { $_.GetCommandName() -ceq 'Complete-Step' })
    $saveIds = @($saves | ForEach-Object { [string](Get-CommandArgText -Command $_ -Param 'Id') })
    $completeIds = @($completes | ForEach-Object { ([string](Get-CommandArgText -Command $_ -Param 'Name') -split ' ')[0] })
    # R1: every step but 0 has exactly one of the three; step 0 has exactly one Save-StepResult (the preflight) and no begin and no Complete-Step.
    $zeroSaves = @($saveIds | Where-Object { $_ -ceq '0' }).Count
    if ($zeroSaves -ne 1) { $problems.Add("${Label}: Save-StepResult -Id '0' found $zeroSaves times, expected 1") }
    foreach ($id in @($steps | Where-Object { $_ -cne '0' })) {
        $counts = @{ "Add-StepBegin -Id '$id'" = @($begun | Where-Object { $_ -ceq $id }).Count; "Save-StepResult -Id '$id'" = @($saveIds | Where-Object { $_ -ceq $id }).Count; "Complete-Step -Name '$id ...'" = @($completeIds | Where-Object { $_ -ceq $id }).Count }
        foreach ($what in @($counts.Keys | Sort-Object)) { if ($counts[$what] -ne 1) { $problems.Add("${Label}: $what found $($counts[$what]) times, expected 1") } }
    }
    # R2: no id outside $Steps, and none for step 0.
    foreach ($pair in @(@('Add-StepBegin', $begun), @('Save-StepResult', $saveIds), @('Complete-Step', $completeIds))) {
        foreach ($id in @($pair[1] | Where-Object { $steps -cnotcontains $_ -or ($_ -ceq '0' -and $pair[0] -cne 'Save-StepResult') })) { $problems.Add("${Label}: $($pair[0]) has the id '$id', which is not a step of `$Steps or is step 0") }
    }
    # R3: the statement right after a Complete-Step is its own Save-StepResult (same id, same -Found).
    foreach ($complete in $completes) {
        $statement = $complete.Parent
        while ($null -ne $statement -and $statement -isnot [System.Management.Automation.Language.PipelineAst]) { $statement = $statement.Parent }
        $id = ([string](Get-CommandArgText -Command $complete -Param 'Name') -split ' ')[0]
        $line = $complete.Extent.StartLineNumber
        if ($null -eq $statement -or $null -eq $statement.Parent -or $null -eq $statement.Parent.Statements) { $problems.Add("${Label}:${line}: Complete-Step of '$id' is not a statement of a block"); continue }
        $list = @($statement.Parent.Statements)
        $at = [array]::IndexOf($list, $statement)
        $next = if ($at + 1 -lt $list.Count) { $list[$at + 1] } else { $null }
        $nextCommand = if ($next -is [System.Management.Automation.Language.PipelineAst] -and $next.PipelineElements.Count -eq 1) { $next.PipelineElements[0] } else { $null }
        if ($nextCommand -isnot [System.Management.Automation.Language.CommandAst] -or $nextCommand.GetCommandName() -cne 'Save-StepResult') { $problems.Add("${Label}:${line}: the statement after Complete-Step of '$id' is not Save-StepResult"); continue }
        if ((Get-CommandArgText -Command $nextCommand -Param 'Id') -cne $id) { $problems.Add("${Label}:${line}: the Save-StepResult after Complete-Step of '$id' has -Id '$(Get-CommandArgText -Command $nextCommand -Param 'Id')'") }
        if ((Get-CommandArgText -Command $nextCommand -Param 'Found') -cne (Get-CommandArgText -Command $complete -Param 'Found')) { $problems.Add("${Label}:${line}: the Save-StepResult after Complete-Step of '$id' has another -Found") }
    }
    # R4 and R5: the -StepReason of Stop-CouldNotRun is a literal of the list of the module (or no-hardware:<kind>); the lock gives 'lock' and the preflight 'busy'.
    foreach ($stop in @($commands | Where-Object { $_.GetCommandName() -ceq 'Stop-CouldNotRun' })) {
        $line = $stop.Extent.StartLineNumber
        $elements = @($stop.CommandElements)
        $reasonAt = -1
        for ($i = 1; $i -lt $elements.Count - 1; $i++) { if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ceq 'StepReason') { $reasonAt = $i + 1 } }
        $reason = $null
        if ($reasonAt -ge 0) {
            if ($elements[$reasonAt] -isnot [System.Management.Automation.Language.StringConstantExpressionAst]) { $problems.Add("${Label}:${line}: -StepReason is not a literal") }
            else {
                $reason = $elements[$reasonAt].Value
                if ($Reasons -cnotcontains $reason -and $reason -cnotmatch '^no-hardware:[a-z0-9][a-z0-9-]*\z') { $problems.Add("${Label}:${line}: -StepReason '$reason' is not on the list of the module") }
            }
        }
        $first = if ($elements.Count -gt 1 -and $elements[1] -isnot [System.Management.Automation.Language.CommandParameterAst]) { $elements[1].Extent.Text } else { '' }
        if ($first -ceq '$lockReason' -and $reason -cne 'lock') { $problems.Add("${Label}:${line}: the stop for `$lockReason has -StepReason '$reason', expected 'lock'") }
        if ($first -ceq '$preflight' -and $reason -cne 'busy') { $problems.Add("${Label}:${line}: the stop for `$preflight has -StepReason '$reason', expected 'busy'") }
    }
    return $problems.ToArray()
}

# D5 (plan 3.14): the wiring of check-audio-tiles (the rules of the one-off script of the plan, now a case): the begin and end marks of its steps and parts, and a `Write-RunSteps` before each VERDICT.
function Get-AudioTilesWiringProblems {
    param([System.Management.Automation.Language.Ast]$Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    $commands = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true))
    $countCalls = { param([string]$Name, [string]$Id) @($commands | Where-Object { $_.GetCommandName() -ceq $Name -and (Get-CommandArgText -Command $_ -Param 'Id') -ceq $Id }).Count }
    $expectCount = { param([string]$What, [int]$Got, [int]$Want) if ($Got -ne $Want) { $problems.Add("${What}: got $Got, expected $Want") } }
    # Begun: one Add-StepBegin -Id '<step>' for install, K, D, T and isolation; Save-StepResult: install twice, the others once.
    foreach ($id in 'install', 'K', 'D', 'T', 'isolation') { & $expectCount "Add-StepBegin -Id '$id'" (& $countCalls 'Add-StepBegin' $id) 1 }
    & $expectCount "Save-StepResult install" (& $countCalls 'Save-StepResult' 'install') 2
    foreach ($id in 'K', 'D', 'T', 'isolation') { & $expectCount "Save-StepResult $id" (& $countCalls 'Save-StepResult' $id) 1 }
    # The parts: Start-StepPart and Complete-StepPart of start, home, moonlight, web and end.
    $partWant = [ordered]@{ start = @(1, 1); home = @(2, 2); moonlight = @(1, 1); web = @(1, 1); end = @(3, 2) }
    foreach ($id in $partWant.Keys) {
        & $expectCount "Start-StepPart $id" (& $countCalls 'Start-StepPart' $id) $partWant[$id][0]
        & $expectCount "Complete-StepPart $id" (& $countCalls 'Complete-StepPart' $id) $partWant[$id][1]
    }
    foreach ($endCall in @($commands | Where-Object { $_.GetCommandName() -ceq 'Complete-StepPart' -and (Get-CommandArgText -Command $_ -Param 'Id') -ceq 'end' })) {
        $up = $endCall.Parent
        while ($null -ne $up -and $up -isnot [System.Management.Automation.Language.TryStatementAst]) { $up = $up.Parent }
        if ($null -eq $up) { $problems.Add("Complete-StepPart end at line $($endCall.Extent.StartLineNumber) is outside every try") }
    }
    # Each top-level `VERDICT could not run` of a precondition has one Write-RunSteps before it in its block, with the reason of the table, and its own exit 2.
    $verdicts = @($commands | Where-Object { $_.GetCommandName() -ceq 'Write-Host' -and $_.Extent.Text -like '*VERDICT could not run*' })
    $wantReasons = [ordered]@{ 'missing' = ''; 'does not exist' = ''; 'lockReason' = 'lock'; 'preflight' = 'busy'; 'Moonlight is already running' = 'busy'; 'port 9230' = 'busy' }
    $seen = 0
    foreach ($verdict in $verdicts) {
        $block = $verdict.Parent
        while ($null -ne $block -and $block -isnot [System.Management.Automation.Language.StatementBlockAst] -and $block -isnot [System.Management.Automation.Language.NamedBlockAst]) { $block = $block.Parent }
        if ($null -eq $block -or $block -is [System.Management.Automation.Language.NamedBlockAst]) { continue }
        $inFunction = $false
        for ($x = $block.Parent; $null -ne $x; $x = $x.Parent) { if ($x -is [System.Management.Automation.Language.FunctionDefinitionAst]) { $inFunction = $true } }
        if ($inFunction) { continue }
        $text = $verdict.Extent.Text
        if ($text -like '*couldNotRun)*' -or $text -like '*tone page pass*') { continue }
        $seen++
        $runSteps = @($block.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-RunSteps' }, $false))
        if ($runSteps.Count -ne 1) { $problems.Add("the block of '$text' has $($runSteps.Count) Write-RunSteps, expected 1"); continue }
        if ($runSteps[0].Extent.StartOffset -gt $verdict.Extent.StartOffset) { $problems.Add("Write-RunSteps comes after the VERDICT line in the block of '$text'") }
        $reason = Get-CommandArgText -Command $runSteps[0] -Param 'Reason'
        $key = @($wantReasons.Keys | Where-Object { $text -like "*$_*" } | Select-Object -First 1)[0]
        if ($null -eq $key) { if ($text -like '*$preflight*') { $key = 'preflight' } elseif ($text -like '*$lockReason*') { $key = 'lockReason' } }
        if ($null -eq $key) { $problems.Add("no expected reason for '$text'") }
        elseif ($reason -cne $wantReasons[$key]) { $problems.Add("reason '$reason' for '$text', expected '$($wantReasons[$key])'") }
        if (-not ($block.Statements[$block.Statements.Count - 1].Extent.Text -like 'exit 2*')) { $problems.Add("the block of '$text' does not end with its own exit 2") }
    }
    & $expectCount 'top-level VERDICT could not run blocks' $seen 6
    # The final Write-RunSteps: at the top level, before the first final VERDICT line.
    $final = @($commands | Where-Object { $_.GetCommandName() -ceq 'Write-RunSteps' -and (Get-CommandArgText -Command $_ -Param 'Results') -ceq '$stepResults' })
    & $expectCount 'final Write-RunSteps' $final.Count 1
    if ($final.Count -eq 1) {
        $firstFinal = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.IfStatementAst] -and $n.Extent.Text -like 'if ($script:couldNotRun.Length -gt 0*' }, $true))[0]
        if ($null -eq $firstFinal) { $problems.Add('no final VERDICT could not run line (if ($script:couldNotRun.Length -gt 0 ...))') }
        elseif ($final[0].Extent.StartOffset -gt $firstFinal.Extent.StartOffset) { $problems.Add('the final Write-RunSteps is after the first final VERDICT line') }
        if ($final[0].Parent.Parent -isnot [System.Management.Automation.Language.NamedBlockAst]) { $problems.Add('the final Write-RunSteps is not at the top level') }
    }
    return $problems.ToArray()
}

function Get-WiringRuleProblems {
    # The rule case of a wiring lint: the text of the real check gives no problem, and each mutation (the text -Old replaced by -New, its first place, found -Count times) gives at least one.
    # A mutation that finds its text another number of times, or leaves the text as it was, is a problem of the case and names the mutation.
    # A mutation that needs a second change (a line that moves) gives it in -Also (-Old, -New, -Count), made on the text of the first one.
    param([string]$Script, [scriptblock]$Rule, [object[]]$Mutations)
    $wrong = New-Object System.Collections.Generic.List[string]
    $text = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot $Script))
    $parse = { param([string]$Source) [System.Management.Automation.Language.Parser]::ParseInput($Source, [ref]$null, [ref]$null) }
    $clean = @(& $Rule (& $parse $text)).Count
    if ($clean -ne 0) { $wrong.Add("the text of $Script as it is has $clean problems") }
    foreach ($mutation in $Mutations) {
        $mutated = $text
        $edits = @($mutation) + @($mutation.Also | Where-Object { $null -ne $_ })
        $missed = $false
        foreach ($edit in $edits) {
            $found = [regex]::Matches($mutated, [regex]::Escape($edit.Old)).Count
            if ($found -ne $edit.Count) { $wrong.Add("$($mutation.Name): '$($edit.Old)' found $found times, expected $($edit.Count)"); $missed = $true; break }
            $at = $mutated.IndexOf($edit.Old, [System.StringComparison]::Ordinal)
            $mutated = $mutated.Substring(0, $at) + $edit.New + $mutated.Substring($at + $edit.Old.Length)
        }
        if ($missed) { continue }
        if ($mutated -ceq $text) { $wrong.Add("$($mutation.Name): the text did not change"); continue }
        if (@(& $Rule (& $parse $mutated)).Count -lt 1) { $wrong.Add("$($mutation.Name): no problem found") }
    }
    return $wrong.ToArray()
}

$wiringFiles = @('check-install.ps1', 'check-hotfix-driver.ps1', 'check-update.ps1')
$wiringProblems = @(foreach ($wiringFile in $wiringFiles) {
        $wiringPath = Join-Path $PSScriptRoot $wiringFile
        if (-not (Test-Path -LiteralPath $wiringPath)) { "${wiringFile}: missing" }
        else { Get-StepWiringProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($wiringPath, [ref]$null, [ref]$null)) -Label $wiringFile -Reasons $stepReasonList }
    })
Report -Name 'step-wiring' -Ok ($wiringProblems.Count -eq 0) -Detail ($wiringProblems -join '; ')
$wiringMutations = @(
    @{ Name = 'W1 a begin mark removed'; Old = "Add-StepBegin -Id '3'"; New = ''; Count = 1 },
    @{ Name = 'W2 a Save-StepResult with another id'; Old = "Save-StepResult -Id '4' -Found `$found"; New = "Save-StepResult -Id '5' -Found `$found"; Count = 1 },
    @{ Name = 'W3 a statement between Complete-Step and Save-StepResult'; Old = "Save-StepResult -Id '2' -Found `$found"; New = "`$null = 0; Save-StepResult -Id '2' -Found `$found"; Count = 1 },
    @{ Name = 'W4 a reason that is not on the list'; Old = "`$preflight -StepReason 'busy'"; New = "`$preflight -StepReason 'busier'"; Count = 1 },
    @{ Name = 'W5 the lock with the reason of the preflight'; Old = "`$lockReason -StepReason 'lock'"; New = "`$lockReason -StepReason 'busy'"; Count = 1 },
    @{ Name = 'W6 the result of step 0 removed'; Old = "Save-StepResult -Id '0'"; New = ''; Count = 1 }
)
$wrong = @(Get-WiringRuleProblems -Script 'check-install.ps1' -Mutations $wiringMutations -Rule { param($Ast) Get-StepWiringProblems -Ast $Ast -Label 'check-install.ps1' -Reasons $stepReasonList })
Report -Name 'step-wiring-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# --- Ticket 6.13 (AD-21): a live check outside tools/live-run.ps1 refuses with COULD-NOT-RUN not-under-runner. ---
# The table tools/fixtures/runner-refusal-cases.json is the one source of the cases of Get-RunnerRefusal here and of runnerRefusal in tools/netflix-probe-common.test.mjs
# (the rows with selfTest true have no Node side). A row sets MS_FOREGROUND_LOCK_OWNER of this process for the row only (put back in finally); no row touches the real
# foreground.lock or %LOCALAPPDATA%\MediaStation (guard 5.10).
$refusalTableKinds = @('no-variable', 'variable', 'manual', 'self-test', 'bad-variable', 'bad-variable-and-exception')
$refusalTableRun = {
    param([string]$TablePath)
    $problems = New-Object System.Collections.Generic.List[string]
    $results = New-Object System.Collections.Generic.List[object]
    $rows = @()
    try {
        $table = Get-Content -LiteralPath $TablePath -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
        if ($table.schemaVersion -ne 1) { $problems.Add('schemaVersion is not 1') }
        if ($null -ne $table.cases) { $rows = @($table.cases) }
    }
    catch { $problems.Add("the table cannot be read: $($_.Exception.Message)") }
    if ($rows.Count -eq 0) { $problems.Add('the table has no case') }
    $seen = @{}
    $kindsSeen = @{}
    foreach ($row in $rows) {
        $name = [string]$row.name
        if ($name -cnotmatch '^[a-z0-9-]+\z') { $problems.Add("bad name '$name'"); continue }
        if ($seen.ContainsKey($name)) { $problems.Add("the name '$name' is twice"); continue }
        $seen[$name] = $true
        $kind = [string]$row.kind
        if ($refusalTableKinds -cnotcontains $kind) { $problems.Add("${name}: unknown kind '$kind'") } else { $kindsSeen[$kind] = $true }
        $expect = [string]$row.expect
        if (@('go', 'not-under-runner') -cnotcontains $expect) { $problems.Add("${name}: expect '$expect' is not go|not-under-runner") }
        if ($row.manual -isnot [bool]) { $problems.Add("${name}: manual is not a boolean") }
        if ($row.selfTest -isnot [bool]) { $problems.Add("${name}: selfTest is not a boolean") }
        if ($null -ne $row.env -and $row.env -isnot [string]) { $problems.Add("${name}: env is not null or text") }
        # The run: set the variable, ask, put it back.
        $envBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
        $actual = ''
        try {
            Set-ForegroundLockEnvOwner -Value $row.env
            $got = Get-RunnerRefusal -SelfTest:([bool]$row.selfTest) -Manual:([bool]$row.manual)
            $actual = if ($got -ceq '') { 'go' } else { $got }
        }
        catch { $actual = "error: $($_.Exception.Message)" }
        finally { Set-ForegroundLockEnvOwner -Value $envBefore }
        $results.Add([pscustomobject]@{ Name = $name; Ok = ($actual -ceq $expect); Detail = "got '$actual', expected '$expect'" })
    }
    foreach ($kind in $refusalTableKinds) { if (-not $kindsSeen.ContainsKey($kind)) { $problems.Add("no row of the kind '$kind'") } }
    return [pscustomobject]@{ Problems = $problems.ToArray(); Results = $results.ToArray() }
}
$refusalTablePath = Join-Path $PSScriptRoot 'fixtures\runner-refusal-cases.json'
$refusalResult = & $refusalTableRun $refusalTablePath
Report -Name 'runner-refusal-table' -Ok ($refusalResult.Problems.Count -eq 0) -Detail ($refusalResult.Problems -join '; ')
foreach ($row in $refusalResult.Results) { Report -Name "runner-refusal-$($row.Name)" -Ok $row.Ok -Detail $row.Detail }
# A copy of the table with one expectation changed, and no change of code: this side is red for that row and for no other.
$refusalMutantPath = Join-Path ([System.IO.Path]::GetTempPath()) ('runner-refusal-cases-mutant-' + [Guid]::NewGuid().ToString('N') + '.json')
$refusalMutantProblem = ''
try {
    $refusalMutant = Get-Content -LiteralPath $refusalTablePath -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    $refusalChanged = @($refusalMutant.cases | Where-Object { $_.name -ceq 'no-variable' })
    if ($refusalChanged.Count -ne 1) { throw "the table has $($refusalChanged.Count) rows named 'no-variable'" }
    $refusalChanged[0].expect = 'go'
    [System.IO.File]::WriteAllText($refusalMutantPath, ($refusalMutant | ConvertTo-Json -Depth 10), (New-Object System.Text.UTF8Encoding $false))
    $refusalMutantResult = & $refusalTableRun $refusalMutantPath
    $refusalRed = @($refusalMutantResult.Results | Where-Object { -not $_.Ok } | ForEach-Object { $_.Name })
    if ($refusalMutantResult.Problems.Count -ne 0) { $refusalMutantProblem = 'the changed table breaks the guard: ' + ($refusalMutantResult.Problems -join '; ') }
    elseif ($refusalRed.Count -ne 1 -or $refusalRed[0] -cne 'no-variable') { $refusalMutantProblem = "red rows: [$($refusalRed -join ', ')], expected exactly [no-variable]" }
}
catch { $refusalMutantProblem = $_.Exception.Message }
finally { Remove-Item -LiteralPath $refusalMutantPath -Force -ErrorAction SilentlyContinue }
Report -Name 'runner-refusal-table-mutation-is-red' -Ok ($refusalMutantProblem -eq '') -Detail $refusalMutantProblem
# The function reads the variable of the process itself, with no parameter for it: set for real it lets the run go on, removed it refuses, and the value from before comes back.
$envBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
$refusalEnvOk = $false
$refusalEnvDetail = ''
try {
    Set-ForegroundLockEnvOwner -Value 4242
    $refusalWithVariable = Get-RunnerRefusal
    Set-ForegroundLockEnvOwner -Value $null
    $refusalWithout = Get-RunnerRefusal
    $refusalEnvDetail = "with the variable '$refusalWithVariable', without it '$refusalWithout'"
    $refusalEnvOk = ($refusalWithVariable -ceq '' -and $refusalWithout -ceq 'not-under-runner')
}
catch { $refusalEnvDetail = $_.Exception.Message }
finally { Set-ForegroundLockEnvOwner -Value $envBefore }
if ([Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER') -cne $envBefore) { $refusalEnvOk = $false; $refusalEnvDetail += '; the value from before did not come back' }
Report -Name 'runner-refusal-env-read' -Ok $refusalEnvOk -Detail $refusalEnvDetail
# The lines of a refusal: a STEP line for each step in the order of -Steps, then one VERDICT line, and $false. A run that may go on prints nothing and gives $true.
$refusalLinesWrong = New-Object System.Collections.Generic.List[string]
try {
    Set-ForegroundLockEnvOwner -Value $null
    $refusedAll = @(Test-UnderRunner -Steps @('a', 'b', 'c') 6>&1)
    $refusedReturn = @($refusedAll | Where-Object { $_ -is [bool] })
    $refusedLines = @([string[]](Get-HostText -Output $refusedAll))
    $wantLines = @('STEP a COULD-NOT-RUN not-under-runner', 'STEP b COULD-NOT-RUN not-under-runner', 'STEP c COULD-NOT-RUN not-under-runner')
    if ($refusedReturn.Count -ne 1 -or $refusedReturn[0] -ne $false) { $refusalLinesWrong.Add("returned [$($refusedReturn -join ', ')], expected one `$false") }
    if ($refusedLines.Count -ne 4) { $refusalLinesWrong.Add("$($refusedLines.Count) lines [$($refusedLines -join ' | ')], expected 4") }
    else {
        if ((@($refusedLines[0..2]) -join ' | ') -cne ($wantLines -join ' | ')) { $refusalLinesWrong.Add("STEP lines [$(@($refusedLines[0..2]) -join ' | ')]") }
        if (-not $refusedLines[3].StartsWith('VERDICT could not run: not-under-runner:', [StringComparison]::Ordinal)) { $refusalLinesWrong.Add("the last line is '$($refusedLines[3])'") }
    }
    $refusalLineProblems = @(Get-StepLineProblems -Lines $refusedLines -Steps @('a', 'b', 'c') -RequireReason)
    if ($refusalLineProblems.Count -ne 0) { $refusalLinesWrong.Add("Get-StepLineProblems: $($refusalLineProblems -join '; ')") }
    foreach ($goOn in @(@{ Name = '-Manual'; Manual = $true; SelfTest = $false; Env = $null }, @{ Name = '-SelfTest'; Manual = $false; SelfTest = $true; Env = $null }, @{ Name = 'the variable'; Manual = $false; SelfTest = $false; Env = '4242' })) {
        Set-ForegroundLockEnvOwner -Value $goOn.Env
        $goOnAll = @(Test-UnderRunner -Steps @('a', 'b', 'c') -SelfTest:$goOn.SelfTest -Manual:$goOn.Manual 6>&1)
        if ($goOnAll.Count -ne 1 -or $goOnAll[0] -isnot [bool] -or $goOnAll[0] -ne $true) { $refusalLinesWrong.Add("$($goOn.Name): printed or returned [$(@($goOnAll | ForEach-Object { [string]$_ }) -join ' | ')], expected only `$true") }
    }
}
catch { $refusalLinesWrong.Add($_.Exception.Message) }
finally { Set-ForegroundLockEnvOwner -Value $envBefore }
Report -Name 'runner-refusal-lines' -Ok ($refusalLinesWrong.Count -eq 0) -Detail ($refusalLinesWrong -join '; ')

function Get-RunnerRefusalChildProblems {
    # What the case must find in a run with no variable and no -Manual (ticket 6.13): exit 2, one `STEP <id> COULD-NOT-RUN not-under-runner` for each id of $Steps of the script (in its order, no other line but the VERDICT line),
    # a clean count (Get-StepLineProblems -RequireReason), exactly one `VERDICT could not run: not-under-runner:` line after the last STEP line, and no file made.
    param([string]$Script, [object]$Run)
    $problems = New-Object System.Collections.Generic.List[string]
    $ids = @(Get-StepsLiteral -Ast ([System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $Script), [ref]$null, [ref]$null)))
    if ($ids.Count -eq 0) { $problems.Add("${Script}: no `$Steps literal"); return $problems.ToArray() }
    if ($Run.Code -ne 2) { $problems.Add("exit code $($Run.Code), expected 2") }
    $want = @($ids | ForEach-Object { "STEP $_ COULD-NOT-RUN not-under-runner" })
    $got = @($Run.Lines | Where-Object { $_.StartsWith('STEP ') })
    if (($got -join ' | ') -cne ($want -join ' | ')) { $problems.Add("STEP lines [$($got -join ' | ')], expected [$($want -join ' | ')]") }
    foreach ($counted in @(Get-StepLineProblems -Lines $Run.Lines -Steps $ids -RequireReason)) { $problems.Add("STEP line count: $counted") }
    $verdictAt = @(for ($k = 0; $k -lt $Run.Lines.Count; $k++) { if ($Run.Lines[$k].StartsWith('VERDICT could not run: not-under-runner:')) { $k } })
    $lastStepAt = [array]::FindLastIndex([string[]]$Run.Lines, [Predicate[string]]{ param($l) $l.StartsWith('STEP ') })
    if ($verdictAt.Count -ne 1) { $problems.Add("$($verdictAt.Count) lines 'VERDICT could not run: not-under-runner:', expected 1") }
    elseif ($verdictAt[0] -lt $lastStepAt) { $problems.Add('the VERDICT line comes before the last STEP line') }
    $others = @($Run.Lines | Where-Object { $_.Trim().Length -gt 0 -and -not $_.StartsWith('STEP ') -and -not $_.StartsWith('VERDICT ') })
    if ($others.Count -gt 0) { $problems.Add("other lines: [$($others -join ' | ')]") }
    if ($Run.Made.Count -gt 0) { $problems.Add("files made in LOCALAPPDATA: $($Run.Made -join ', ')") }
    return $problems.ToArray()
}

# Three live checks as a child with no variable of the live-run script and no -Manual: the refusal comes first, so the check stops before its first preflight line (a broken refusal would stop it on no-build, before the lock).
foreach ($refusalScript in @('check-browserhost-action.ps1', 'check-browserhost-reload.ps1', 'check-moonlight-host.ps1')) {
    $refusalRun = Invoke-NoExeChild -Script $refusalScript -OwnerEnv ''
    $refusalChildProblems = @(Get-RunnerRefusalChildProblems -Script $refusalScript -Run $refusalRun)
    Report -Name ('runner-refusal-child-' + ($refusalScript -replace '^check-', '' -replace '\.ps1$', '')) -Ok ($refusalChildProblems.Count -eq 0) -Detail ("$($refusalChildProblems -join '; '); output [$($refusalRun.Lines -join ' | ')]")
}
# The same run with the variable (a pid of the live-run script that is not alive does not matter): no refusal, the check goes on as before and stops on no-build.
$ownerRun = Invoke-NoExeChild -Script 'check-browserhost-action.ps1' -OwnerEnv '2000000001'
$ownerProblems = @(Get-NoExeProblems -Script 'check-browserhost-action.ps1' -Run $ownerRun)
Report -Name 'runner-refusal-child-with-owner-env' -Ok ($ownerProblems.Count -eq 0) -Detail ("$($ownerProblems -join '; '); output [$($ownerRun.Lines -join ' | ')]")

# The gate of every live check (ticket 6.13, AD-21): each tools/check-*.ps1 with one `$Steps` literal has (R1) [switch]$Manual in its param block; (R2) exactly one call of Test-UnderRunner, not in a function or a script block;
# (R3) that call as `if (-not (Test-UnderRunner ...)) { exit 2 }` at the top level, with one branch and no else; (R4) right after the `$Steps` assignment; (R5) with the arguments -Steps $Steps, -Manual:$Manual and, when the param block
# declares SelfTest, -SelfTest:$SelfTest, no others; (R6) with a .PARAMETER Manual in its help. A check with no such call would run outside the live-run script, so the case is red for it.
function Get-RunnerGateProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $paramNames = @()
    if ($null -ne $Ast.ParamBlock) { $paramNames = @($Ast.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath }) }
    # R1
    $manualParam = @($Ast.ParamBlock.Parameters | Where-Object { $_.Name.VariablePath.UserPath -ceq 'Manual' })
    if ($manualParam.Count -ne 1 -or $manualParam[0].StaticType -ne [System.Management.Automation.SwitchParameter]) { $problems.Add("${Label}: R1 the param block has no [switch]`$Manual") }
    # R2
    $calls = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Test-UnderRunner' }, $true))
    if ($calls.Count -ne 1) { $problems.Add("${Label}: R2 $($calls.Count) calls of Test-UnderRunner, expected 1"); return $problems.ToArray() }
    $call = $calls[0]
    for ($up = $call.Parent; $null -ne $up; $up = $up.Parent) {
        if ($up -is [System.Management.Automation.Language.FunctionDefinitionAst] -or $up -is [System.Management.Automation.Language.ScriptBlockExpressionAst]) { $problems.Add("${Label}: R2 the call is in a function or a script block"); break }
    }
    # R3
    $statements = @($Ast.EndBlock.Statements)
    $stepsIndex = -1
    $callIndex = -1
    for ($k = 0; $k -lt $statements.Count; $k++) {
        $isSteps = @($statements[$k].FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -ceq '$Steps' }, $false)).Count -gt 0
        if ($isSteps -and $statements[$k] -is [System.Management.Automation.Language.AssignmentStatementAst]) { $stepsIndex = $k }
        if ($statements[$k].Extent.StartOffset -le $call.Extent.StartOffset -and $statements[$k].Extent.EndOffset -ge $call.Extent.EndOffset) { $callIndex = $k }
    }
    if ($callIndex -lt 0) { $problems.Add("${Label}: R3 the call is not in a statement at the top level") }
    else {
        $statement = $statements[$callIndex]
        $shapeOk = $statement -is [System.Management.Automation.Language.IfStatementAst] -and $statement.Clauses.Count -eq 1 -and $null -eq $statement.ElseClause
        if ($shapeOk) {
            $body = @($statement.Clauses[0].Item2.Statements)
            $shapeOk = $body.Count -eq 1 -and $body[0] -is [System.Management.Automation.Language.ExitStatementAst] -and $body[0].Pipeline.Extent.Text -ceq '2' -and $statement.Clauses[0].Item1.Extent.Text -cmatch '^-not \(Test-UnderRunner\b'
        }
        if (-not $shapeOk) { $problems.Add("${Label}: R3 the statement of the call is not 'if (-not (Test-UnderRunner ...)) { exit 2 }'") }
        # R4
        if ($stepsIndex -lt 0) { $problems.Add("${Label}: R4 no top-level assignment of `$Steps") }
        elseif ($callIndex -ne $stepsIndex + 1) { $problems.Add("${Label}: R4 the call is not the statement right after the `$Steps assignment") }
    }
    # R5
    $given = New-Object System.Collections.Generic.List[string]
    $elements = @($call.CommandElements)
    for ($k = 1; $k -lt $elements.Count; $k++) {
        $element = $elements[$k]
        if ($element -isnot [System.Management.Automation.Language.CommandParameterAst]) { $given.Add("positional $($element.Extent.Text)"); continue }
        if ($null -ne $element.Argument) { $given.Add("$($element.ParameterName)=$($element.Argument.Extent.Text)") }
        elseif ($k + 1 -lt $elements.Count) { $given.Add("$($element.ParameterName)=$($elements[$k + 1].Extent.Text)"); $k++ }
        else { $given.Add("$($element.ParameterName)=") }
    }
    $wantGiven = @('Steps=$Steps', 'Manual=$Manual')
    if ($paramNames -ccontains 'SelfTest') { $wantGiven += 'SelfTest=$SelfTest' }
    if ((@($given | Sort-Object) -join ' ') -cne (@($wantGiven | Sort-Object) -join ' ')) { $problems.Add("${Label}: R5 the arguments are [$($given -join ' ')], expected [$($wantGiven -join ' ')]") }
    # R6
    $help = $Ast.GetHelpContent()
    if ($null -eq $help -or -not $help.Parameters.ContainsKey('MANUAL')) { $problems.Add("${Label}: R6 the help has no .PARAMETER Manual") }
    return $problems.ToArray()
}

$runnerGateFiles = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'check-*.ps1' | Sort-Object Name | Where-Object { $null -ne (Get-StepsLiteral -Ast ([System.Management.Automation.Language.Parser]::ParseFile($_.FullName, [ref]$null, [ref]$null))) })
$runnerGateProblems = @(foreach ($runnerGateFile in $runnerGateFiles) { Get-RunnerGateProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($runnerGateFile.FullName, [ref]$null, [ref]$null)) -Label $runnerGateFile.Name })
# A guard that found nothing to check must fail, not pass: 28 live checks on the base of this ticket.
if ($runnerGateFiles.Count -lt 28) { $runnerGateProblems += "only $($runnerGateFiles.Count) live checks found, expected at least 28" }
Report -Name 'runner-gate-wiring' -Ok ($runnerGateProblems.Count -eq 0) -Detail ("$($runnerGateFiles.Count) live checks; " + ($runnerGateProblems -join '; '))
$runnerGateCall = 'if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }'
$runnerGateMutations = @(
    @{ Name = 'G1 the call removed'; Old = $runnerGateCall; New = ''; Count = 1 },
    @{ Name = 'G2 the call moved into a function'; Old = $runnerGateCall; New = "function Test-Moved { $runnerGateCall }"; Count = 1 },
    @{ Name = 'G3 the call without -Manual'; Old = ' -Manual:$Manual)) { exit 2 }'; New = ')) { exit 2 }'; Count = 1 },
    @{ Name = 'G4 the parameter [switch]$Manual removed'; Old = '[switch]$Manual'; New = '[switch]$Other'; Count = 1 },
    @{ Name = 'G5 a statement between $Steps and the call'; Old = $runnerGateCall; New = "`$null = 0`r`n$runnerGateCall"; Count = 1 },
    @{ Name = 'G6 the .PARAMETER Manual removed'; Old = '.PARAMETER Manual'; New = '.PARAMETER Manuals'; Count = 1 },
    @{ Name = 'G7 the call without -SelfTest'; Old = ' -SelfTest:$SelfTest -Manual:$Manual'; New = ' -Manual:$Manual'; Count = 1 }
)
$runnerGateWrong = @(Get-WiringRuleProblems -Script 'check-native-tracer.ps1' -Mutations $runnerGateMutations -Rule { param($Ast) Get-RunnerGateProblems -Ast $Ast -Label 'check-native-tracer.ps1' })
Report -Name 'runner-gate-wiring-rule' -Ok ($runnerGateWrong.Count -eq 0) -Detail ('misjudged: ' + ($runnerGateWrong -join ' | '))

# Ticket backlog-42 (DW-451, AD-22): a live check that stops early still prints one STEP FAIL line for each step, from the function of the module, never from a copy.
# (E1) check-netflix-dpad.ps1: each `exit 1` of the top level (not in a function, a script block or the `if ($SelfTest)` block) has, before it in the same block, a call
# `Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger` (no -Reason: the result is FAIL), and there are at least 3 such exits. (E2) check-browserhost-e2e.ps1 and check-native-tracer.ps1:
# exactly one trap at the top level, whose body calls Write-UnfinishedSteps with exactly those arguments once and ends with `break` (the error and the exit code stay).
# (E3) In all three, no `Write-Host 'STEP ...'` outside Invoke-SelfTest: a local copy of the rule.
function Get-UnfinishedCallArgs {
    param([System.Management.Automation.Language.CommandAst]$Call)
    $given = New-Object System.Collections.Generic.List[string]
    $elements = @($Call.CommandElements)
    for ($k = 1; $k -lt $elements.Count; $k++) {
        $element = $elements[$k]
        if ($element -isnot [System.Management.Automation.Language.CommandParameterAst]) { $given.Add("positional $($element.Extent.Text)"); continue }
        if ($null -ne $element.Argument) { $given.Add("$($element.ParameterName)=$($element.Argument.Extent.Text)") }
        elseif ($k + 1 -lt $elements.Count) { $given.Add("$($element.ParameterName)=$($elements[$k + 1].Extent.Text)"); $k++ }
        else { $given.Add("$($element.ParameterName)=") }
    }
    return (@($given | Sort-Object) -join ' ')
}

function Get-EarlyExitStepLineProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [ValidateSet('exits', 'trap')][string]$Kind)
    $problems = New-Object System.Collections.Generic.List[string]
    $wantArgs = 'Ledger=$stepLedger Steps=$Steps'
    $isCall = { param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-UnfinishedSteps' }
    if ($Kind -ceq 'exits') {
        $counted = 0
        foreach ($exit in @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.ExitStatementAst] -and $null -ne $n.Pipeline -and $n.Pipeline.Extent.Text -ceq '1' }, $true))) {
            $skip = $false
            for ($up = $exit.Parent; $null -ne $up; $up = $up.Parent) {
                if ($up -is [System.Management.Automation.Language.FunctionDefinitionAst] -or $up -is [System.Management.Automation.Language.ScriptBlockExpressionAst]) { $skip = $true; break }
                if ($up -is [System.Management.Automation.Language.IfStatementAst] -and @($up.Clauses | Where-Object { $_.Item1.Extent.Text -ceq '$SelfTest' }).Count -gt 0) { $skip = $true; break }
            }
            if ($skip) { continue }
            $counted++
            # The statement block that holds the exit, and the statement of it that holds the exit.
            $inner = $exit
            while ($null -ne $inner.Parent -and $inner.Parent -isnot [System.Management.Automation.Language.StatementBlockAst] -and $inner.Parent -isnot [System.Management.Automation.Language.NamedBlockAst]) { $inner = $inner.Parent }
            $statements = @($inner.Parent.Statements)
            $before = @($statements | Where-Object { $_.Extent.EndOffset -le $inner.Extent.StartOffset })
            $calls = @($before | ForEach-Object { $_.FindAll($isCall, $true) })
            if ($calls.Count -ne 1) { $problems.Add("${Label}: E1 the exit 1 at line $($exit.Extent.StartLineNumber) has $($calls.Count) calls of Write-UnfinishedSteps before it in its block, expected 1"); continue }
            $callArgs = Get-UnfinishedCallArgs -Call $calls[0]
            if ($callArgs -cne $wantArgs) { $problems.Add("${Label}: E1 the call before the exit 1 at line $($exit.Extent.StartLineNumber) has the arguments [$callArgs], expected [$wantArgs]") }
        }
        if ($counted -lt 3) { $problems.Add("${Label}: E1 only $counted exits 1 at the top level, expected at least 3") }
    }
    else {
        $traps = @($Ast.EndBlock.Traps | Where-Object { $null -ne $_ })
        if ($traps.Count -ne 1) { $problems.Add("${Label}: E2 $($traps.Count) traps at the top level, expected 1") }
        else {
            $calls = @($traps[0].Body.FindAll($isCall, $true))
            if ($calls.Count -ne 1) { $problems.Add("${Label}: E2 the trap calls Write-UnfinishedSteps $($calls.Count) times, expected 1") }
            else {
                $callArgs = Get-UnfinishedCallArgs -Call $calls[0]
                if ($callArgs -cne $wantArgs) { $problems.Add("${Label}: E2 the call of the trap has the arguments [$callArgs], expected [$wantArgs]") }
            }
            $last = @($traps[0].Body.Statements | Select-Object -Last 1)
            if ($last.Count -eq 0 -or $last[0] -isnot [System.Management.Automation.Language.BreakStatementAst]) { $problems.Add("${Label}: E2 the last statement of the trap is not break") }
        }
    }
    foreach ($copy in @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-Host' -and $n.Extent.Text -cmatch '^Write-Host\s+\(?\s*["'']STEP ' }, $true))) {
        $inSelfTest = $false
        for ($up = $copy.Parent; $null -ne $up; $up = $up.Parent) { if ($up -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $up.Name -ceq 'Invoke-SelfTest') { $inSelfTest = $true; break } }
        if (-not $inSelfTest) { $problems.Add("${Label}: E3 line $($copy.Extent.StartLineNumber) prints a STEP line itself: $($copy.Extent.Text)") }
    }
    return $problems.ToArray()
}

$earlyExitFiles = @(@{ Name = 'check-netflix-dpad.ps1'; Kind = 'exits' }, @{ Name = 'check-browserhost-e2e.ps1'; Kind = 'trap' }, @{ Name = 'check-native-tracer.ps1'; Kind = 'trap' })
$earlyExitProblems = @(foreach ($earlyExitFile in $earlyExitFiles) {
        $earlyExitPath = Join-Path $PSScriptRoot $earlyExitFile.Name
        if (-not (Test-Path -LiteralPath $earlyExitPath)) { "$($earlyExitFile.Name): missing" }
        else { Get-EarlyExitStepLineProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($earlyExitPath, [ref]$null, [ref]$null)) -Label $earlyExitFile.Name -Kind $earlyExitFile.Kind }
    })
Report -Name 'early-exit-step-lines' -Ok ($earlyExitProblems.Count -eq 0) -Detail ("$($earlyExitFiles.Count) live checks; " + ($earlyExitProblems -join '; '))
$earlyExitCall = 'Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger'
$earlyExitTrap = 'trap { if (-not $SelfTest -and $null -ne $stepLedger) { ' + $earlyExitCall + ' }; break }'
$dpadMutations = @(
    @{ Name = 'D1 the call before missing removed'; Old = '{ ' + $earlyExitCall + '; Write-Host "missing $dpadPath"; exit 1 }'; New = '{ Write-Host "missing $dpadPath"; exit 1 }'; Count = 1 },
    @{ Name = 'D2 the call before map replaced by a loop'; Old = $earlyExitCall + '; Write-Host (''map: '''; New = 'foreach ($s in $Steps) { Write-Host "STEP $s FAIL" }; Write-Host (''map: '''; Count = 1 },
    @{ Name = 'D3 -Reason added before parse errors'; Old = $earlyExitCall + '; Write-Host ("parse errors'; New = $earlyExitCall + ' -Reason ''lock''; Write-Host ("parse errors'; Count = 1 }
)
$trapMutations = @(
    @{ Name = 'T1 the trap removed'; Old = $earlyExitTrap; New = ''; Count = 1 },
    @{ Name = 'T2 the call replaced by a loop'; Old = '{ ' + $earlyExitCall + ' }; break }'; New = '{ foreach ($s in $Steps) { Write-Host "STEP $s FAIL" } }; break }'; Count = 1 },
    @{ Name = 'T3 break replaced by continue'; Old = $earlyExitCall + ' }; break }'; New = $earlyExitCall + ' }; continue }'; Count = 1 },
    @{ Name = 'T4 -Reason added'; Old = $earlyExitCall + ' }; break }'; New = $earlyExitCall + ' -Reason ''lock'' }; break }'; Count = 1 }
)
$earlyExitWrong = @(
    @(Get-WiringRuleProblems -Script 'check-netflix-dpad.ps1' -Mutations $dpadMutations -Rule { param($Ast) Get-EarlyExitStepLineProblems -Ast $Ast -Label 'check-netflix-dpad.ps1' -Kind 'exits' })
    @(Get-WiringRuleProblems -Script 'check-native-tracer.ps1' -Mutations $trapMutations -Rule { param($Ast) Get-EarlyExitStepLineProblems -Ast $Ast -Label 'check-native-tracer.ps1' -Kind 'trap' })
    @(Get-WiringRuleProblems -Script 'check-browserhost-e2e.ps1' -Mutations $trapMutations -Rule { param($Ast) Get-EarlyExitStepLineProblems -Ast $Ast -Label 'check-browserhost-e2e.ps1' -Kind 'trap' })
)
Report -Name 'early-exit-step-lines-rule' -Ok ($earlyExitWrong.Count -eq 0) -Detail ('misjudged: ' + ($earlyExitWrong -join ' | '))
# R6 (ticket 6.22): a stop whose text names a resource in use (MediaStation running, a port or a browser profile held, the instance mutex) has -StepReason 'busy'.
# Without it the steps print FAIL for a busy machine. The texts are the ones of the Stop-CouldNotRun calls of the live checks.
function Get-BusyStopProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($stop in @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Stop-CouldNotRun' }, $true))) {
        $elements = @($stop.CommandElements)
        $text = $null; $reason = $null
        for ($i = 1; $i -lt $elements.Count; $i++) {
            if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst]) {
                if ($i + 1 -lt $elements.Count -and $elements[$i].ParameterName -ceq 'StepReason') { $reason = if ($elements[$i + 1] -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $elements[$i + 1].Value } else { $elements[$i + 1].Extent.Text } }
                if ($i + 1 -lt $elements.Count -and $elements[$i].ParameterName -ceq 'Reason') { $text = $elements[$i + 1].Extent.Text }
            }
            elseif ($i -eq 1) { $text = $elements[$i].Extent.Text }
        }
        if ($null -ne $text -and $text -cmatch '(?i)already running|already listening|already holds|something listens|is running; |is busy|instance mutex|is in use;|is a cdpPort') {
            if ($reason -cne 'busy') { $problems.Add("${Label}:$($stop.Extent.StartLineNumber): a stop for a resource in use has -StepReason '$reason', expected 'busy'") }
        }
    }
    return $problems.ToArray()
}
# The checks at the top of tools/ and the scripts of the two checks that were split into folders (their preflights are in foreground.ps1 and moonlight-ui.ps1).
$busyFiles = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'check-*.ps1' | Where-Object { $_.Name -cne 'check-checks-module.ps1' }) + @(foreach ($busyFolder in 'check-netflix-dpad', 'check-osk-netflix') { if (Test-Path -LiteralPath (Join-Path $PSScriptRoot $busyFolder)) { Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $busyFolder) -Filter '*.ps1' } })
$busyProblems = @(foreach ($busyFile in $busyFiles) {
        Get-BusyStopProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($busyFile.FullName, [ref]$null, [ref]$null)) -Label $busyFile.Name
    })
if ($busyFiles.Count -lt 30) { $busyProblems += "the rule read $($busyFiles.Count) files, expected 30 or more" }
Report -Name 'busy-stop-wiring' -Ok ($busyProblems.Count -eq 0) -Detail ($busyProblems -join '; ')
$busyMutations = @(
    @{ Name = 'B1 the busy reason of a running MediaStation removed'; Old = "Stop-CouldNotRun 'MediaStation is already running; close it and retry.' -StepReason 'busy'"; New = "Stop-CouldNotRun 'MediaStation is already running; close it and retry.'"; Count = 1 },
    @{ Name = 'B2 a busy profile stop with no reason'; Old = 'function Invoke-SelfTest {'; New = "function Stop-Held { Stop-CouldNotRun ""`$sourceProfile is in use; close its browser and retry"" }`nfunction Invoke-SelfTest {"; Count = 1 }
)
$busyWrong = @(Get-WiringRuleProblems -Script 'check-native-tracer.ps1' -Mutations $busyMutations -Rule { param($Ast) Get-BusyStopProblems -Ast $Ast -Label 'check-native-tracer.ps1' })
Report -Name 'busy-stop-wiring-rule' -Ok ($busyWrong.Count -eq 0) -Detail ('misjudged: ' + ($busyWrong -join ' | '))

# R7 (ticket 6.23, DW-499): a stop whose text names a missing MediaStation.exe has -StepReason 'no-build'; a missing Edge (`msedge.exe not found`, `Edge is not installed`) has
# 'no-hardware:edge'; a missing Moonlight client (`Moonlight.exe not found`, `no moonlight entry`, `Moonlight client was not found`) has 'no-hardware:moonlight-client', in -StepReason or
# in -NotApplicableReason. Without the reason the steps print FAIL for a machine that lacks the build or the hardware. The texts are the ones of the Stop-CouldNotRun calls of the live checks.
function Get-ReasonStopProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($stop in @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Stop-CouldNotRun' }, $true))) {
        $elements = @($stop.CommandElements)
        $text = $null; $given = New-Object System.Collections.Generic.List[string]
        for ($i = 1; $i -lt $elements.Count; $i++) {
            if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst]) {
                if ($i + 1 -lt $elements.Count -and @('StepReason', 'NotApplicableReason') -ccontains $elements[$i].ParameterName) { $given.Add($(if ($elements[$i + 1] -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $elements[$i + 1].Value } else { $elements[$i + 1].Extent.Text })) }
                if ($i + 1 -lt $elements.Count -and $elements[$i].ParameterName -ceq 'Reason') { $text = $elements[$i + 1].Extent.Text }
            }
            elseif ($i -eq 1) { $text = $elements[$i].Extent.Text }
        }
        if ($null -eq $text) { continue }
        $expected = ''
        if ($text -cmatch 'MediaStation\.exe not found') { $expected = 'no-build' }
        elseif ($text -cmatch 'msedge\.exe not found|Edge is not installed') { $expected = 'no-hardware:edge' }
        elseif ($text -cmatch 'Moonlight\.exe not found|no moonlight entry|Moonlight client was not found') { $expected = 'no-hardware:moonlight-client' }
        elseif ($text -cmatch 'elevation refused') { $expected = 'needs-person' }
        elseif ($text -cmatch 'expected one MediaStation process') { $expected = 'busy' }
        # The process count stop gives `busy` only for two processes or more, so its reason is the row of Get-StopReason for the same text (review of 6.23: an expression
        # of its own could change the condition); the other reasons are constants.
        $hasExpected = ($given -ccontains $expected) -or ($expected -ceq 'busy' -and @($given | Where-Object { $_ -clike '(Get-StopReason -Text "expected one MediaStation process, found *").Reason' }).Count -gt 0)
        if ($expected.Length -gt 0 -and -not $hasExpected) { $problems.Add("${Label}:$($stop.Extent.StartLineNumber): a stop for a missing build or hardware has the reason '$($given -join ',')', expected '$expected'") }
    }
    return $problems.ToArray()
}
$reasonProblems = @(foreach ($busyFile in $busyFiles) {
        Get-ReasonStopProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($busyFile.FullName, [ref]$null, [ref]$null)) -Label $busyFile.Name
    })
if ($busyFiles.Count -lt 30) { $reasonProblems += "the rule read $($busyFiles.Count) files, expected 30 or more" }
Report -Name 'reason-stop-wiring' -Ok ($reasonProblems.Count -eq 0) -Detail ($reasonProblems -join '; ')
$reasonMutations = @(
    @{ Name = 'R1 the no-build reason of a missing MediaStation.exe removed'; Old = "Stop-CouldNotRun ""MediaStation.exe not found: `$MediaStation - publish Release first."" -StepReason 'no-build'"; New = "Stop-CouldNotRun ""MediaStation.exe not found: `$MediaStation - publish Release first."""; Count = 1 },
    @{ Name = 'R2 a missing Edge with no reason'; Old = 'function Invoke-SelfTest {'; New = "function Stop-NoEdge { Stop-CouldNotRun 'msedge.exe not found' }`nfunction Invoke-SelfTest {"; Count = 1 },
    @{ Name = 'R3 a missing Edge with the reason of the Moonlight client'; Old = 'function Invoke-SelfTest {'; New = "function Stop-NoEdge { Stop-CouldNotRun 'Edge is not installed' -StepReason 'no-hardware:moonlight-client' }`nfunction Invoke-SelfTest {"; Count = 1 }
)
$reasonWrong = @(Get-WiringRuleProblems -Script 'check-native-tracer.ps1' -Mutations $reasonMutations -Rule { param($Ast) Get-ReasonStopProblems -Ast $Ast -Label 'check-native-tracer.ps1' })
$resetMutations = @(
    @{ Name = 'R4 the needs-person reason of a refused UAC prompt removed'; Old = ' -StepReason ''needs-person'' }'; New = ' }'; Count = 1 },
    @{ Name = 'R5 the busy reason of the process count removed'; Old = ' -StepReason (Get-StopReason -Text "expected one MediaStation process, found $($apps.Count).").Reason }'; New = ' }'; Count = 1 },
    @{ Name = 'R6 the busy reason of the process count with a condition of its own'; Old = ' -StepReason (Get-StopReason -Text "expected one MediaStation process, found $($apps.Count).").Reason }'; New = ' -StepReason $(if ($apps.Count -ge 0) { ''busy'' } else { '''' }) }'; Count = 1 }
)
$reasonWrong += @(Get-WiringRuleProblems -Script 'check-browserhost-cdp-reset.ps1' -Mutations $resetMutations -Rule { param($Ast) Get-ReasonStopProblems -Ast $Ast -Label 'check-browserhost-cdp-reset.ps1' })
Report -Name 'reason-stop-wiring-rule' -Ok ($reasonWrong.Count -eq 0) -Detail ('misjudged: ' + ($reasonWrong -join ' | '))

# R8 (ticket 6.23, review): playback and screens pass a part that did not run to Write-RunSteps as `$stepResults[<id>] = 'RESULT:reason'`. A bare 'NOT-APPLICABLE', a reason that is not on the
# list and a reason with the other result all make Write-StepResult write the step as FAIL at the end of a live run (backlog-50), so a part that did not run is reported as a failed step. Every assignment of a constant
# NOT-APPLICABLE or COULD-NOT-RUN string must be that string with a reason whose result (Get-StepReasonResult) is the same.
function Get-ResultStringProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $assignments = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Save-StepResult' -and $null -ne (Get-CommandArgText -Command $n -Param 'Result') }, $true))
    $seen = 0
    foreach ($assignment in $assignments) {
        $elements = @($assignment.CommandElements)
        $right = ''
        for ($k = 0; $k -lt $elements.Count - 1; $k++) { if ($elements[$k] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$k].ParameterName -ceq 'Result') { $right = $elements[$k + 1].Extent.Text } }
        $seen++
        if ($right -cnotmatch '^''(NOT-APPLICABLE|COULD-NOT-RUN)(:[^'']*)?''$') { continue }
        $result = $Matches[1]; $reason = if ($Matches[2]) { $Matches[2].Substring(1) } else { '' }
        if ((Get-StepReasonResult -Reason $reason) -cne $result) { $problems.Add("${Label}:$($assignment.Extent.StartLineNumber): '$result' with the reason '$reason' (expected the result of the reason: '$(Get-StepReasonResult -Reason $reason)')") }
    }
    if ($seen -lt 1) { $problems.Add("${Label}: no Save-StepResult with -Result found") }
    return $problems.ToArray()
}
$resultProblems = @(foreach ($resultScript in 'check-netflix-playback.ps1', 'check-netflix-screens.ps1') {
        $resultPath = Join-Path $PSScriptRoot $resultScript
        if (-not (Test-Path -LiteralPath $resultPath)) { "${resultScript}: missing" }
        else { Get-ResultStringProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($resultPath, [ref]$null, [ref]$null)) -Label $resultScript }
    })
Report -Name 'result-string-wiring' -Ok ($resultProblems.Count -eq 0) -Detail ($resultProblems -join '; ')
$resultMutations = @(
    @{ Name = 'S1 a bare NOT-APPLICABLE'; Old = "Save-StepResult -Id '5' -Result 'NOT-APPLICABLE:no-content'"; New = "Save-StepResult -Id '5' -Result 'NOT-APPLICABLE'"; Count = 1 },
    @{ Name = 'S2 a reason that is not on the list'; Old = "Save-StepResult -Id '5' -Result 'NOT-APPLICABLE:no-content'"; New = "Save-StepResult -Id '5' -Result 'NOT-APPLICABLE:no-contnet'"; Count = 1 },
    @{ Name = 'S3 a reason with the other result'; Old = "Save-StepResult -Id '5' -Result 'NOT-APPLICABLE:no-content'"; New = "Save-StepResult -Id '5' -Result 'COULD-NOT-RUN:no-content'"; Count = 1 }
)
$resultWrong = @(Get-WiringRuleProblems -Script 'check-netflix-playback.ps1' -Mutations $resultMutations -Rule { param($Ast) Get-ResultStringProblems -Ast $Ast -Label 'check-netflix-playback.ps1' })
Report -Name 'result-string-wiring-rule' -Ok ($resultWrong.Count -eq 0) -Detail ('misjudged: ' + ($resultWrong -join ' | '))

# Backlog-54 (DW-500): a run with no hit of the window (action step 3, reload steps 2 and 3) is FAIL with no reason (AD-22; it was COULD-NOT-RUN busy before ticket 6.23).
function Get-MissBranchProblems {
    # Outside every function, one Write-StepResult or Save-StepResult has the constant -Id of the step; its parameters are -Id, -Result and -Ledger only, and its -Result is the
    # step part result of PASS for a hit and FAIL for none.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [object[]]$Steps)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($step in $Steps) {
        $writes = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and @('Write-StepResult', 'Save-StepResult') -ccontains $n.GetCommandName() }, $true) | Where-Object {
                if ((Get-CommandArgText -Command $_ -Param 'Id') -cne $step.Id) { return $false }
                for ($parent = $_.Parent; $null -ne $parent; $parent = $parent.Parent) { if ($parent -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $false } }
                return $true
            })
        # A stop on no hit ends the run before or after the step result, so the miss is not FAIL. Only the branch `if ($<variable>)` is the hit side.
        $variable = $step.Variable
        foreach ($stop in @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and @('Stop-CouldNotRun', 'Stop-NotApplicable') -ccontains $n.GetCommandName() }, $true))) {
            for ($node = $stop; $null -ne $node.Parent; $node = $node.Parent) {
                $branch = $node.Parent
                if ($branch -isnot [System.Management.Automation.Language.IfStatementAst]) { continue }
                $uses = @($branch.Clauses | ForEach-Object { $_.Item1.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -eq $variable }, $true) })
                if ($uses.Count -eq 0) { continue }
                $hitSide = @($branch.Clauses | Where-Object { [object]::ReferenceEquals($_.Item2, $node) -and $_.Item1.Extent.Text -eq "`$$variable" })
                if ($hitSide.Count -eq 0) { $problems.Add("${Label}:$($stop.Extent.StartLineNumber): step $($step.Id): $($stop.GetCommandName()) depends on `$$variable, so no hit is not FAIL"); break }
            }
        }
        if ($writes.Count -ne 1) { $problems.Add("${Label}: step $($step.Id): $($writes.Count) step results, expected 1$(if ($writes.Count -gt 0) { ' (lines ' + (($writes | ForEach-Object { $_.Extent.StartLineNumber }) -join ', ') + ')' })"); continue }
        $write = $writes[0]
        $where = "${Label}:$($write.Extent.StartLineNumber): step $($step.Id)"
        $other = @($write.CommandElements | Where-Object { ($_ -is [System.Management.Automation.Language.CommandParameterAst] -and @('Id', 'Result', 'Ledger') -cnotcontains $_.ParameterName) -or ($_ -is [System.Management.Automation.Language.VariableExpressionAst] -and $_.Splatted) })
        if ($other.Count -gt 0) { $problems.Add("$where has [$(($other | ForEach-Object { $_.Extent.Text }) -join ' ')], expected -Id, -Result and -Ledger only, so no -Reason") }
        $result = [string](Get-CommandArgText -Command $write -Param 'Result') -replace '\s+', ' '
        $expected = "(Get-StepPartResult -Id '$($step.Id)' -Result `$(if (`$$($step.Variable)) { 'PASS' } else { 'FAIL' }))"
        if ($result -cne $expected) { $problems.Add("$where has the result [$result], expected [$expected]: no hit is FAIL") }
    }
    return $problems.ToArray()
}
$missBranches = [ordered]@{
    'check-browserhost-action.ps1' = @(@{ Id = '3'; Variable = 'minimizedHit' })
    'check-browserhost-reload.ps1' = @(@{ Id = '2'; Variable = 'hit' }, @{ Id = '3'; Variable = 'silentHit' })
}
$missProblems = @(foreach ($missScript in $missBranches.Keys) {
        $missPath = Join-Path $PSScriptRoot $missScript
        if (-not (Test-Path -LiteralPath $missPath)) { "${missScript}: missing" }
        else { Get-MissBranchProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($missPath, [ref]$null, [ref]$null)) -Label $missScript -Steps $missBranches[$missScript] }
    })
Report -Name 'miss-branch-fail' -Ok ($missProblems.Count -eq 0) -Detail ($missProblems -join '; ')
# Each branch: the miss as COULD-NOT-RUN busy, the form of before ticket 6.23, a FAIL with a reason, no miss at all, and a stop on no hit (two forms).
$missWrong = @(foreach ($missScript in $missBranches.Keys) {
        $missMutations = @(foreach ($step in $missBranches[$missScript]) {
                $id = $step.Id
                $hit = "-Result `$(if (`$$($step.Variable)) { 'PASS' } else { 'FAIL' })) -Ledger"
                $line = "Write-StepResult -Id '$id' -Result (Get-StepPartResult -Id '$id' $hit `$stepLedger"
                @{ Name = "$id busy in the else"; Old = $hit; New = $hit.Replace("'FAIL' })) -Ledger", "'COULD-NOT-RUN' })) -Reason 'busy' -Ledger"); Count = 1 }
                @{ Name = "$id the form of before 6.23"; Old = $line; New = "if (-not `$$($step.Variable)) { Write-StepResult -Id '$id' -Result 'COULD-NOT-RUN' -Reason 'busy' -Ledger `$stepLedger } else { Write-StepResult -Id '$id' -Result (Get-StepPartResult -Id '$id') -Ledger `$stepLedger }"; Count = 1 }
                @{ Name = "$id a FAIL with a reason"; Old = $hit; New = $hit.Replace('-Ledger', "-Reason 'busy' -Ledger"); Count = 1 }
                @{ Name = "$id the miss removed"; Old = $hit; New = "-Result 'PASS') -Ledger"; Count = 1 }
                @{ Name = "$id a busy stop on no hit"; Old = $line; New = "if (-not `$$($step.Variable)) { Stop-CouldNotRun 'no hit' -StepReason 'busy' }; $line"; Count = 1 }
                @{ Name = "$id a stop in the else of the hit"; Old = $line; New = "if (`$$($step.Variable)) { Note 'hit' } else { Stop-NotApplicable 'no hit' }; $line"; Count = 1 }
            })
        Get-WiringRuleProblems -Script $missScript -Mutations $missMutations -Rule { param($Ast) Get-MissBranchProblems -Ast $Ast -Label $missScript -Steps $missBranches[$missScript] }
    })
Report -Name 'miss-branch-fail-rule' -Ok ($missWrong.Count -eq 0) -Detail ('misjudged: ' + ($missWrong -join ' | '))

$audioPath = Join-Path $PSScriptRoot 'check-audio-tiles.ps1'
$audioProblems = @(if (-not (Test-Path -LiteralPath $audioPath)) { 'check-audio-tiles.ps1: missing' } else { Get-AudioTilesWiringProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($audioPath, [ref]$null, [ref]$null)) })
Report -Name 'audio-tiles-wiring' -Ok ($audioProblems.Count -eq 0) -Detail ($audioProblems -join '; ')
$audioWriteRunSteps = "Write-RunSteps -Results `$stepResults -Reasons `$stepReasons -Begun `$stepsBegun -NotApplicable `$stepsNotApplicable -Reason `$script:couldNotRunStep -Ledger `$stepLedger"
$audioMutations = @(
    @{ Name = 'A1 Save-StepResult of K removed'; Old = "Save-StepResult -Id 'K' -Since `$crashAtK"; New = ''; Count = 1 },
    @{ Name = 'A2 one Complete-StepPart of home removed'; Old = "Complete-StepPart -Id 'home'"; New = ''; Count = 2 },
    @{ Name = 'A3 the lock without its reason'; Old = "-Reason 'lock' -Ledger"; New = "-Reason '' -Ledger"; Count = 1 },
    @{ Name = 'A4 the final Write-RunSteps removed'; Old = $audioWriteRunSteps; New = ''; Count = 1 }
)
$wrong = @(Get-WiringRuleProblems -Script 'check-audio-tiles.ps1' -Mutations $audioMutations -Rule { param($Ast) Get-AudioTilesWiringProblems -Ast $Ast })
Report -Name 'audio-tiles-wiring-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# --- Ticket 6.3 (DW-450, DW-452): the rule "stop text -> result and reason" lives in Get-StopReason of the module only, and no check keeps a copy of it. ---
# No window, no app, no Edge and no Netflix. The playback check has no -SelfTest, so its Write-RunSteps and its `$Steps` are read from its AST here and run on fake facts;
# the other checks run their own self-tests. `stop-reason-copies` reads the AST of every check that prints STEP lines.
$playbackPath = Join-Path $PSScriptRoot 'check-netflix-playback.ps1'
$playbackAst = [System.Management.Automation.Language.Parser]::ParseFile($playbackPath, [ref]$null, [ref]$null)
$playbackFunction = @($playbackAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Write-RunSteps' }, $true))
$playbackAssignment = @($playbackAst.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$Steps' })
$playbackIds = @(Get-StepsLiteral -Ast $playbackAst)
$playbackReady = $playbackFunction.Count -eq 1 -and $playbackAssignment.Count -eq 1 -and $playbackIds.Count -gt 0

function Get-PlaybackStepLines {
    # The lines that Write-RunSteps of the playback check prints for the facts of a run, read back from its output (`6>&1`). The function and `$Steps` are defined in a child scope, so
    # nothing of the check stays in this script. -Done, -Failed and -Open are the facts of the run, -Results is step -> result, -StopText the text of the stop, -Why the reason of a run that did not start.
    param([string[]]$Done = @(), [string[]]$Failed = @(), [string]$Open = '', [hashtable]$Results = @{}, [string]$StopText = '', [string]$Why = '')
    $functionText = $playbackFunction[0].Extent.Text
    $stepsText = $playbackAssignment[0].Extent.Text
    return @(& {
            . ([ScriptBlock]::Create($functionText))
            . ([ScriptBlock]::Create($stepsText))
            $resultMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
            foreach ($key in $Results.Keys) { $resultMap[[string]$key] = [string]$Results[$key] }
            $doneSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
            foreach ($id in $Done) { [void]$doneSet.Add($id) }
            $failedSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
            foreach ($id in $Failed) { [void]$failedSet.Add($id) }
            $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
            & { Write-RunSteps -Results $resultMap -Failed $failedSet -Done $doneSet -Open $Open -StopText $StopText -Reason $Why -Ledger $ledger } 6>&1
        } | ForEach-Object { [string]$_ })
}

function Test-PlaybackStepsCase {
    # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
    param([string]$Name, [hashtable]$Facts, [string]$Default, [hashtable]$Tail = @{})
    if (-not $playbackReady) { Report -Name "playback-steps: $Name" -Ok $false -Detail 'Write-RunSteps or the $Steps assignment of check-netflix-playback.ps1 was not found exactly once'; return }
    $want = @(foreach ($id in $playbackIds) { if ($Tail.ContainsKey($id)) { "STEP $id $($Tail[$id])" } else { "STEP $id $Default" } })
    try {
        $got = @(Get-PlaybackStepLines @Facts)
        $found = @(Get-StepLineProblems -Lines $got -Steps $playbackIds)
    }
    catch { Report -Name "playback-steps: $Name" -Ok $false -Detail ('THROW: ' + $_.Exception.Message); return }
    Report -Name "playback-steps: $Name" -Ok ($found.Count -eq 0 -and ($got -join "`n") -ceq ($want -join "`n")) -Detail "STEP lines [$($got -join ' | ')], expected [$($want -join ' | ')], problems [$($found -join ' | ')]"
}

function Get-TailMap {
    # The same tail for each step of -Ids, with -Over on top.
    param([string[]]$Ids, [string]$Tail, [hashtable]$Over = @{})
    $map = @{}
    foreach ($id in $Ids) { $map[$id] = $Tail }
    foreach ($key in $Over.Keys) { $map[$key] = $Over[$key] }
    return $map
}

$playbackLimit = 'the Netflix limit screen is showing: too many screens in use'
$playbackSession = 'no Netflix session in profiles\netflix: the copy shows the login page'
$playbackAll = @('1', '2', '3', '4', '5', '6')
Test-PlaybackStepsCase 'a full run' @{ Done = $playbackAll; Results = @{ cleanup = 'PASS' } } 'PASS'
Test-PlaybackStepsCase 'no episode and no film' @{ Done = @('1', '6'); Results = @{ '2' = 'NOT-APPLICABLE:no-content'; '3' = 'NOT-APPLICABLE:no-content'; '4' = 'NOT-APPLICABLE:no-content'; '5' = 'NOT-APPLICABLE:no-content'; cleanup = 'PASS' } } 'PASS' (Get-TailMap @('2', '3', '4', '5') 'NOT-APPLICABLE no-content')
Test-PlaybackStepsCase 'run aborted in step 3' @{ Done = @('1', '2'); Open = '3'; Results = @{ cleanup = 'PASS' } } 'PASS' (Get-TailMap @('3', '4', '5', '6') 'FAIL')
Test-PlaybackStepsCase 'the limit screen in step 1' @{ Open = '1'; StopText = $playbackLimit; Results = @{ cleanup = 'PASS' } } 'PASS' (Get-TailMap $playbackAll 'COULD-NOT-RUN limit')
Test-PlaybackStepsCase 'no session in step 1' @{ Open = '1'; StopText = $playbackSession; Results = @{ cleanup = 'PASS' } } 'PASS' (Get-TailMap $playbackAll 'COULD-NOT-RUN no-session')
Test-PlaybackStepsCase 'no cards within the wait' @{ Open = '1'; StopText = 'no cards within 60s (last screen: other)'; Results = @{ cleanup = 'PASS' } } 'PASS' (Get-TailMap $playbackAll 'FAIL')
Test-PlaybackStepsCase 'the gate has too few tiles' @{ Open = '1'; StopText = 'the gate has 2 tiles, so no tile 3'; Results = @{ cleanup = 'PASS' } } 'PASS' (Get-TailMap $playbackAll 'NOT-APPLICABLE no-content')
Test-PlaybackStepsCase 'a stop for the missing build' @{ Open = '1'; StopText = 'MediaStation.exe not found: C:\x\MediaStation.exe - publish Release first.'; Results = @{ cleanup = 'PASS' } } 'PASS' (Get-TailMap $playbackAll 'COULD-NOT-RUN no-build')
Test-PlaybackStepsCase 'lock' @{ Why = 'lock' } 'COULD-NOT-RUN lock'
Test-PlaybackStepsCase 'a missing file' @{} 'FAIL'
$playbackWiring = @(if (-not $playbackReady) { 'Write-RunSteps or the $Steps assignment of check-netflix-playback.ps1 was not found exactly once' }
    else {
        $calls = @($playbackAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-RunSteps' }, $true) | Where-Object {
                $inside = $false
                for ($up = $_.Parent; $null -ne $up; $up = $up.Parent) { if ($up -is [System.Management.Automation.Language.FunctionDefinitionAst]) { $inside = $true } }
                -not $inside
            })
        if ($calls.Count -ne 1) { "$($calls.Count) Write-RunSteps calls outside functions, expected 1" }
        else {
            $stopText = Get-CommandArgText -Command $calls[0] -Param 'StopText'
            if ($stopText -cne '$(if ($stoppedNotApplicable) { $script:notApplicable } else { '''' })') { "the -StopText of the call is [$stopText]" }
            if ($null -ne (Get-CommandArgText -Command $calls[0] -Param 'StoppedNotApplicable')) { 'the call still has the parameter -StoppedNotApplicable' }
        }
    })
Report -Name 'playback-steps: wiring: the run passes its stop text to Write-RunSteps' -Ok ($playbackWiring.Count -eq 0) -Detail ($playbackWiring -join '; ')

# The rule: no check keeps a copy of the rule "stop text -> result and reason". -Prefixes are the prefixes of the rows of Get-StopReason (read from the module). A problem is a function with
# the name of a copy (Get-<Kind>StepReason for Netflix, Audio and Smoke), a `.StartsWith(<constant>)` of a text that starts with such a prefix, and a `Write-StepResult` with the constant
# result NOT-APPLICABLE and no reason (a stop is COULD-NOT-RUN with a reason, FAIL, or NOT-APPLICABLE with a reason of Get-StopReason). Each problem is `<file>:<line> <what>`.
function Get-StopRuleCopies {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [string[]]$Prefixes)
    $problems = New-Object System.Collections.Generic.List[string]
    # Built from parts: the text of this rule must not hold a copy itself (the git grep of ticket 6.3 reads this file too).
    $copyNames = @(foreach ($kind in 'Netflix', 'Audio', 'Smoke') { "Get-${kind}StepReason" })
    foreach ($fn in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true)) {
        if ($copyNames -ccontains $fn.Name) { $problems.Add(('{0}:{1} the function {2} is a copy of the rule of Get-StopReason' -f $Label, $fn.Extent.StartLineNumber, $fn.Name)) }
    }
    foreach ($call in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $n.Member.Extent.Text -ceq 'StartsWith' -and $n.Arguments.Count -gt 0 -and $n.Arguments[0] -is [System.Management.Automation.Language.StringConstantExpressionAst] }, $true)) {
        $value = [string]$call.Arguments[0].Value
        foreach ($prefix in $Prefixes) {
            if ($value.StartsWith($prefix, [System.StringComparison]::Ordinal)) { $problems.Add(('{0}:{1} StartsWith(''{2}'') reads a stop text that has a row in Get-StopReason' -f $Label, $call.Extent.StartLineNumber, $value)); break }
        }
    }
    foreach ($command in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Write-StepResult' }, $true)) {
        $elements = @($command.CommandElements)
        $resultAt = -1
        $reasonAt = -1
        for ($i = 1; $i -lt $elements.Count - 1; $i++) {
            if ($elements[$i] -isnot [System.Management.Automation.Language.CommandParameterAst]) { continue }
            if ($elements[$i].ParameterName -ceq 'Result') { $resultAt = $i + 1 }
            if ($elements[$i].ParameterName -ceq 'Reason') { $reasonAt = $i + 1 }
        }
        if ($resultAt -lt 0 -or $elements[$resultAt] -isnot [System.Management.Automation.Language.StringConstantExpressionAst] -or @('NOT-APPLICABLE', 'COULD-NOT-RUN') -cnotcontains $elements[$resultAt].Value) { continue }
        $noReason = $reasonAt -lt 0 -or ($elements[$reasonAt] -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $elements[$reasonAt].Value.Length -eq 0)
        if ($noReason) { $problems.Add(('{0}:{1} Write-StepResult prints {2} with no reason' -f $Label, $command.Extent.StartLineNumber, $elements[$resultAt].Value)) }
    }
    return $problems.ToArray()
}

$moduleStopAst = [System.Management.Automation.Language.Parser]::ParseFile($modulePath, [ref]$null, [ref]$null)
$stopFunction = @($moduleStopAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -ceq 'Get-StopReason' }, $true))
$stopPrefixes = @(if ($stopFunction.Count -eq 1) {
        foreach ($table in $stopFunction[0].FindAll({ param($n) $n -is [System.Management.Automation.Language.HashtableAst] }, $true)) {
            foreach ($pair in $table.KeyValuePairs) {
                if ($pair.Item1.Extent.Text -ceq 'Prefix') { @($pair.Item2.FindAll({ param($n) $n -is [System.Management.Automation.Language.StringConstantExpressionAst] }, $true))[0].Value }
            }
        }
    })
# The scripts of the rule: each tools/check-*.ps1 with a `$Steps` assignment at its top level, and every script of the two folders of the checks that were split into files.
$stopScopeFiles = New-Object System.Collections.Generic.List[object]
foreach ($file in @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'check-*.ps1')) {
    $fileAst = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    if (@($fileAst.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$Steps' }).Count -gt 0) { $stopScopeFiles.Add(@{ Label = $file.Name; Ast = $fileAst }) }
}
foreach ($folder in 'check-netflix-dpad', 'check-osk-netflix') {
    $folderPath = Join-Path $PSScriptRoot $folder
    if (Test-Path -LiteralPath $folderPath) {
        foreach ($file in @(Get-ChildItem -LiteralPath $folderPath -Filter '*.ps1')) { $stopScopeFiles.Add(@{ Label = "$folder/$($file.Name)"; Ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null) }) }
    }
}
$stopCopies = @(foreach ($scoped in $stopScopeFiles) { Get-StopRuleCopies -Ast $scoped.Ast -Label $scoped.Label -Prefixes $stopPrefixes })
if ($stopPrefixes.Count -lt 10) { $stopCopies += "the table of Get-StopReason gave $($stopPrefixes.Count) prefixes, expected 10 or more" }
if ($stopScopeFiles.Count -lt 20) { $stopCopies += "the rule read $($stopScopeFiles.Count) files, expected 20 or more" }
Report -Name 'stop-reason-copies' -Ok ($stopCopies.Count -eq 0) -Detail ($stopCopies -join '; ')
# The texts of the mutations are built from parts, for the same reason.
$copyKind = 'Netflix'
$probeText = 'no Netflix ' + 'session'
$stopMutations = @(
    @{ Name = 'R1 the old function of a copy'; Old = 'function Write-RunSteps {'; New = "function Get-${copyKind}StepReason { param([string]`$Text) return '' }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'R2 a StartsWith of a text of the table'; Old = 'function Write-RunSteps {'; New = "function Get-ScreenWhy { param([string]`$Text) return `$Text.StartsWith('$probeText', [StringComparison]::Ordinal) }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'R3 a NOT-APPLICABLE line with no reason'; Old = 'function Write-RunSteps {'; New = "function Show-Late { Write-StepResult -Id '1' -Result 'NOT-APPLICABLE' }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'R4 a COULD-NOT-RUN line with no reason'; Old = 'function Write-RunSteps {'; New = "function Show-Late { Write-StepResult -Id '1' -Result 'COULD-NOT-RUN' -Reason '' }`nfunction Write-RunSteps {"; Count = 1 }
)
$wrong = @(Get-WiringRuleProblems -Script 'check-netflix-screens.ps1' -Mutations $stopMutations -Rule { param($Ast) Get-StopRuleCopies -Ast $Ast -Label 'check-netflix-screens.ps1' -Prefixes $stopPrefixes })
Report -Name 'stop-reason-copies-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))
# --- Ticket backlog-47 (DW-452, AD-22): the step record and the cleanup frame of the module, and the rule that no check keeps a copy of them. ---
# The module keeps one record of the steps of a run (New-StepRecord) and one frame for the cleanup of a run (Invoke-RunCleanup). The cases below run the functions on their own
# (no window, no app, no Edge, no Netflix): the order of the result rules, the throw of a missing record, and, in a child of this edition, the exit code and the cleanup of a `finally`.
$stepList = { , (New-Object System.Collections.Generic.List[string]) }
$stepThrown = { param([scriptblock]$Block) try { $null = & $Block; return '' } catch { return $_.Exception.Message } }
$stepModule = Get-Module MediaStation.Checks

$stepProblems = & $stepList
$stepRecordA = New-StepRecord -Problems $stepProblems
$stepRecordB = New-StepRecord -Problems $stepProblems
$stepOrdinalOk = $true
foreach ($set in @($stepRecordB.Begun, $stepRecordB.Done, $stepRecordB.Failed)) { [void]$set.Add('a'); [void]$set.Add('A'); if ($set.Count -ne 2) { $stepOrdinalOk = $false } }
foreach ($table in @($stepRecordB.Results, $stepRecordB.Reasons)) { $table['a'] = '1'; $table['A'] = '2'; if ($table.Count -ne 2) { $stepOrdinalOk = $false } }
$stepFieldsOk = (@($stepRecordB.PSObject.Properties.Name) -join ',') -ceq 'Problems,Results,Reasons,Begun,Done,Failed,Marks,Open,At' -and [object]::ReferenceEquals($stepRecordB.Problems, $stepProblems) -and $stepRecordB.Open -ceq '' -and $stepRecordB.At -eq 0 -and $stepRecordB.Marks -is [System.Collections.Specialized.OrderedDictionary] -and $stepRecordB.Marks.Count -eq 0
Report -Name 'step-record' -Ok ($stepFieldsOk -and $stepOrdinalOk -and -not [object]::ReferenceEquals($stepRecordA, $stepRecordB)) -Detail "fields $stepFieldsOk, ordinal sets and tables $stepOrdinalOk, a second call gives its own record $(-not [object]::ReferenceEquals($stepRecordA, $stepRecordB))"

$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepProblems.Add('a'); $stepProblems.Add('b')
Add-StepBegin -Id '1'
$stepProblems.Add('c')
Add-StepBegin -Id '1'
Add-StepBegin -Id '2'
$stepBeginOk = $stepRecord.Begun.Contains('1') -and $stepRecord.Begun.Contains('2') -and $stepRecord.Marks['1'] -eq 2 -and $stepRecord.Marks['2'] -eq 3 -and (@($stepRecord.Marks.Keys) -join ',') -ceq '1,2' -and $stepRecord.Open -ceq '' -and $stepRecord.At -eq 0
Report -Name 'step-begin' -Ok $stepBeginOk -Detail "begun [$(@($stepRecord.Begun) -join ',')], marks [$(@($stepRecord.Marks.Keys | ForEach-Object { "$_=$($stepRecord.Marks[$_])" }) -join ',')], open '$($stepRecord.Open)' at $($stepRecord.At)"

$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepProblems.Add('a')
Start-StepPart -Id 'p'
$stepOpened = $stepRecord.Open -ceq 'p' -and $stepRecord.At -eq 1 -and $stepRecord.Marks['p'] -eq 1 -and $stepRecord.Begun.Contains('p')
Complete-StepPart -Id 'p'
$stepQuiet = $stepRecord.Done.Contains('p') -and -not $stepRecord.Failed.Contains('p') -and $stepRecord.Open -ceq ''
Start-StepPart -Id 'q'
$stepProblems.Add('b')
Complete-StepPart -Id 'q'
$stepGrown = $stepRecord.Done.Contains('q') -and $stepRecord.Failed.Contains('q') -and $stepRecord.Open -ceq ''
Start-StepPart -Id 'r'
$stepProblems.Add('c')
Complete-StepPart -Id 'r' -Since 3
$stepSinceAbove = $stepRecord.Done.Contains('r') -and -not $stepRecord.Failed.Contains('r')
Start-StepPart -Id 's'
Complete-StepPart -Id 's' -Since 0
$stepSinceBelow = $stepRecord.Failed.Contains('s')
Complete-StepPart -Id 'never-opened'
$stepNotOpen = $stepRecord.Done.Contains('never-opened') -and -not $stepRecord.Failed.Contains('never-opened')
Start-StepPart -Id 't'
Start-StepPart -Id 'u'
$stepStillOpen = $stepRecord.Open -ceq 'u'
Report -Name 'step-part' -Ok ($stepOpened -and $stepQuiet -and $stepGrown -and $stepSinceAbove -and $stepSinceBelow -and $stepNotOpen -and $stepStillOpen) -Detail "opened $stepOpened, quiet $stepQuiet, grown $stepGrown, -Since above $stepSinceAbove, -Since below $stepSinceBelow, not open $stepNotOpen, the last start is the open one $stepStillOpen"

$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepProblems.Add('a')
Add-StepFailure -Id ''
Add-StepFailure -Id 'x'
Add-StepFailure -Id 'y' -Since 1
Add-StepFailure -Id 'z' -Since 0
$stepFailureOk = $stepRecord.Failed.Contains('x') -and -not $stepRecord.Failed.Contains('y') -and $stepRecord.Failed.Contains('z') -and $stepRecord.Failed.Count -eq 2
Report -Name 'step-failure' -Ok $stepFailureOk -Detail "failed [$(@($stepRecord.Failed) -join ',')], expected [x,z]"

# The order of the rules of Save-StepResult: 1 -Since and growth: FAIL; 2 the step is in Failed: FAIL; 3 a -Result that is not empty, as it is (-Reason with it when not empty);
# 4 -Found with an item: FAIL; 5 PASS. The rows are the calls of the checks: install (-Found), supervise (-Found and -Result), audio-tiles (-Since, -Result, -Reason), moonlight and the pass parts.
$stepRows = @(
    @{ Name = 'plain'; Args = @{}; Want = 'PASS'; Reason = $null },
    @{ Name = 'empty found'; Args = @{ Found = (& $stepList) }; Want = 'PASS'; Reason = $null },
    @{ Name = 'found with an item'; Args = @{ Found = 'x' }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'since below the count'; Args = @{ Since = 1 }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'since at the count'; Args = @{ Since = 2 }; Want = 'PASS'; Reason = $null },
    @{ Name = 'since beats result and reason'; Args = @{ Since = 1; Result = 'NOT-APPLICABLE'; Reason = 'not-selected' }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'result and reason'; Args = @{ Result = 'NOT-APPLICABLE'; Reason = 'no-content' }; Want = 'NOT-APPLICABLE'; Reason = 'no-content' },
    @{ Name = 'result and no reason'; Args = @{ Result = 'COULD-NOT-RUN' }; Want = 'COULD-NOT-RUN'; Reason = $null },
    @{ Name = 'result with a result of a part'; Args = @{ Result = 'NOT-APPLICABLE:no-content' }; Want = 'NOT-APPLICABLE:no-content'; Reason = $null },
    @{ Name = 'result beats found (supervise)'; Args = @{ Found = 'x'; Result = 'NOT-APPLICABLE'; Reason = 'not-selected' }; Want = 'NOT-APPLICABLE'; Reason = 'not-selected' },
    @{ Name = 'result FAIL with found (supervise)'; Args = @{ Found = 'x'; Result = 'FAIL' }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'since below with found and result'; Args = @{ Found = 'x'; Since = 0; Result = 'PASS' }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'since at the count with a result (audio-tiles)'; Args = @{ Since = 2; Result = 'NOT-APPLICABLE'; Reason = 'no-hardware:moonlight-host' }; Want = 'NOT-APPLICABLE'; Reason = 'no-hardware:moonlight-host' },
    @{ Name = 'failed beats result'; Args = @{ Result = 'NOT-APPLICABLE'; Reason = 'r'; Failed = $true }; Want = 'FAIL'; Reason = $null }
)
$stepRowProblems = New-Object System.Collections.Generic.List[string]
foreach ($row in $stepRows) {
    $stepProblems = & $stepList
    $stepRecord = New-StepRecord -Problems $stepProblems
    $stepProblems.Add('a'); $stepProblems.Add('b')
    $saveArgs = @{} + $row.Args
    if ($saveArgs.ContainsKey('Failed')) { Add-StepFailure -Id 'row'; $saveArgs.Remove('Failed') }
    Save-StepResult -Id 'row' @saveArgs
    $gotResult = $stepRecord.Results['row']
    $gotReason = if ($stepRecord.Reasons.ContainsKey('row')) { $stepRecord.Reasons['row'] } else { $null }
    if ($gotResult -cne $row.Want -or $gotReason -cne $row.Reason) { $stepRowProblems.Add("$($row.Name): result [$gotResult] reason [$gotReason], expected [$($row.Want)] [$($row.Reason)]") }
}
Report -Name 'save-step-result' -Ok ($stepRowProblems.Count -eq 0) -Detail ($stepRowProblems -join '; ')

$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepProblems.Add('a')
Start-StepPart -Id 'o'
$stepQuietOpen = Get-StepPartResult -Id 'o'
$stepResultOpen = Get-StepPartResult -Id 'o' -Result 'NOT-APPLICABLE:no-content'
$stepProblems.Add('b')
$stepGrownOpen = Get-StepPartResult -Id 'o' -Result 'NOT-APPLICABLE:no-content'
Add-StepBegin -Id 'm'
$stepQuietMark = Get-StepPartResult -Id 'm'
$stepProblems.Add('c')
$stepGrownMark = Get-StepPartResult -Id 'm'
$stepUnknown = & $stepThrown { Get-StepPartResult -Id 'nope' }
Report -Name 'step-part-result' -Ok ($stepQuietOpen -ceq 'PASS' -and $stepResultOpen -ceq 'NOT-APPLICABLE:no-content' -and $stepGrownOpen -ceq 'FAIL' -and $stepQuietMark -ceq 'PASS' -and $stepGrownMark -ceq 'FAIL' -and $stepUnknown.StartsWith('Get-StepPartResult:')) -Detail "open [$stepQuietOpen] [$stepResultOpen] [$stepGrownOpen], mark [$stepQuietMark] [$stepGrownMark], unknown [$stepUnknown]"

# No record: every function that needs it throws with its own name (the record is the state of the module, so the case clears it inside the module).
& $stepModule { $script:StepRecord = $null }
$stepMissing = New-Object System.Collections.Generic.List[string]
foreach ($call in @(
        @{ Name = 'Add-StepBegin'; Block = { Add-StepBegin -Id 'x' } }, @{ Name = 'Start-StepPart'; Block = { Start-StepPart -Id 'x' } }, @{ Name = 'Complete-StepPart'; Block = { Complete-StepPart -Id 'x' } },
        @{ Name = 'Add-StepFailure'; Block = { Add-StepFailure -Id 'x' } }, @{ Name = 'Save-StepResult'; Block = { Save-StepResult -Id 'x' } }, @{ Name = 'Get-StepPartResult'; Block = { Get-StepPartResult -Id 'x' } })) {
    $text = & $stepThrown $call.Block
    if ($text -cne "$($call.Name): no step record; call New-StepRecord first") { $stepMissing.Add("$($call.Name): [$text]") }
}
$stepRan = New-Object System.Collections.Generic.List[string]
$stepMissingCleanup = & $stepThrown { Invoke-RunCleanup -Actions @({ $stepRan.Add('first'); throw 'boom' }, { $stepRan.Add('second') }) }
if ($stepMissingCleanup -cne 'Invoke-RunCleanup: cleanup: boom' -or ($stepRan -join ',') -cne 'first,second') { $stepMissing.Add("Invoke-RunCleanup: [$stepMissingCleanup] ran [$($stepRan -join ',')]") }
Report -Name 'step-record-missing' -Ok ($stepMissing.Count -eq 0) -Detail ($stepMissing -join '; ')

$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepRan = New-Object System.Collections.Generic.List[string]
$stepReturned = Invoke-RunCleanup -Actions @({ $stepRan.Add('one'); 'output that must not come back' }, { $stepRan.Add('two'); throw 'first problem' }, { $stepRan.Add('three') }, { $stepRan.Add('four'); throw 'second problem' })
$stepEmpty = & $stepThrown { Invoke-RunCleanup -Actions @() }
Report -Name 'run-cleanup' -Ok (($stepRan -join ',') -ceq 'one,two,three,four' -and $null -eq $stepReturned -and $stepEmpty -ceq '' -and ($stepProblems -join '|') -ceq 'cleanup: first problem|cleanup: second problem') -Detail "ran [$($stepRan -join ',')], returned [$stepReturned], empty list [$stepEmpty], problems [$($stepProblems -join '|')]"

$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepCaught = New-Object System.Collections.Generic.List[string]
$stepLocal = 'seen'
Invoke-RunCleanup -Actions @({ $stepCaught.Add("action sees $stepLocal") }, { throw 'one' }, { throw 'two' }) -OnProblem { param($Message) $stepCaught.Add("$Message / $stepLocal") }
Report -Name 'run-cleanup-on-problem' -Ok (($stepCaught -join '|') -ceq 'action sees seen|cleanup: one / seen|cleanup: two / seen' -and $stepProblems.Count -eq 0) -Detail "got [$($stepCaught -join '|')], problems of the record [$($stepProblems -join '|')]"

# A handler that throws does not stop the frame, and a problem of an action is in the list before the next action runs (so the end of a step sees it).
$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepRan = New-Object System.Collections.Generic.List[string]
Invoke-RunCleanup -Actions @({ $stepRan.Add('one'); throw 'first problem' }, { $stepRan.Add('two') }) -OnProblem { param($Message) throw 'the handler failed' }
Report -Name 'run-cleanup-handler-throws' -Ok (($stepRan -join ',') -ceq 'one,two' -and ($stepProblems -join '|') -ceq 'cleanup: first problem') -Detail "ran [$($stepRan -join ',')], problems [$($stepProblems -join '|')]"
$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
Start-StepPart -Id 'end'
Invoke-RunCleanup -Actions @({ throw 'a late action failed' }, { Complete-StepPart -Id 'end' })
Report -Name 'run-cleanup-step-part' -Ok ($stepRecord.Failed.Contains('end') -and $stepRecord.Done.Contains('end') -and ($stepProblems -join '|') -ceq 'cleanup: a late action failed') -Detail "failed [$(@($stepRecord.Failed) -join ',')], done [$(@($stepRecord.Done) -join ',')], problems [$($stepProblems -join '|')]"

# The scope of an action: it reads the locals of the function that calls the frame, a `$script:` write from it stays, and so does a change of a table of the caller (the cases above read a script-level variable only).
$script:stepScopeOut = ''
function Test-RunCleanupScope {
    $local = 'L'
    $table = @{ Value = 'before' }
    $hit = $false
    Invoke-RunCleanup -Actions @({ $script:stepScopeOut = "saw $local"; $table.Value = 'after'; $hit = $true }, { throw 'x' }) -OnProblem { param($Message) $table.Handler = "$Message with $local" }
    return "$script:stepScopeOut / $($table.Value) / $($table.Handler) / local write kept: $hit"
}
$stepScope = Test-RunCleanupScope
Report -Name 'run-cleanup-scope' -Ok ($stepScope -ceq 'saw L / after / cleanup: x with L / local write kept: False') -Detail "got [$stepScope]"
# A break or a continue in an action with no loop of its own ends only that action: the next actions and the loop of the caller go on (review of backlog-47).
$stepProblems = & $stepList
$stepRecord = New-StepRecord -Problems $stepProblems
$stepRan = New-Object System.Collections.Generic.List[string]
foreach ($stepLoop in 1..2) { Invoke-RunCleanup -Actions @({ $stepRan.Add('one'); break }, { $stepRan.Add('two'); continue }, { $stepRan.Add('three') }); $stepRan.Add("loop $stepLoop") }
Report -Name 'run-cleanup-break' -Ok (($stepRan -join ',') -ceq 'one,two,three,loop 1,one,two,three,loop 2' -and $stepProblems.Count -eq 0) -Detail "ran [$($stepRan -join ',')], problems [$($stepProblems -join '|')]"
# A list of the record that refuses Add (a fixed array): the next actions run, and the frame throws with the problem after them (review of backlog-47).
$stepRecord = New-StepRecord -Problems @()
$stepRan = New-Object System.Collections.Generic.List[string]
$stepFixed = & $stepThrown { Invoke-RunCleanup -Actions @({ throw 'x' }, { $stepRan.Add('two') }) }
Report -Name 'run-cleanup-fixed-list' -Ok (($stepRan -join ',') -ceq 'two' -and $stepFixed -ceq 'Invoke-RunCleanup: cleanup: x') -Detail "ran [$($stepRan -join ',')], thrown [$stepFixed]"

# The frame calls no `exit` and keeps none from the run: a child of this edition runs a `try` that leaves with `exit 2` or with a throw, and its `finally` cleans up through the frame.
$stepChildTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-cleanup-' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $stepChildTemp -Force)
try {
    foreach ($childCase in @(@{ Name = 'run-cleanup-exit'; Body = 'exit 2'; Code = 2 }, @{ Name = 'run-cleanup-throw'; Body = "throw 'run stopped'"; Code = 1 })) {
        $marker = Join-Path $stepChildTemp "$($childCase.Name).marker"
        $childScript = Join-Path $stepChildTemp "$($childCase.Name).ps1"
        $childLines = @(
            '$ErrorActionPreference = ''Stop''',
            "Import-Module '$modulePath' -Force -DisableNameChecking",
            '$list = New-Object System.Collections.Generic.List[string]',
            '$null = New-StepRecord -Problems $list',
            "`$marker = '$marker'",
            'try {',
            "    $($childCase.Body)",
            '}',
            'finally {',
            '    Invoke-RunCleanup -Actions @({ Set-Content -LiteralPath $marker -Value ''cleaned'' }, { throw ''an action failed'' }, { Add-Content -LiteralPath $marker -Value ''after the throw'' })',
            '}'
        )
        [System.IO.File]::WriteAllLines($childScript, $childLines, (New-Object System.Text.UTF8Encoding $false))
        $savedPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try { $null = & (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File $childScript 2>&1 } finally { $ErrorActionPreference = $savedPreference }
        $childCode = $LASTEXITCODE
        $markerText = if (Test-Path -LiteralPath $marker) { @(Get-Content -LiteralPath $marker) -join ',' } else { '' }
        Report -Name $childCase.Name -Ok ($childCode -eq $childCase.Code -and $markerText -ceq 'cleaned,after the throw') -Detail "exit code $childCode (expected $($childCase.Code)), marker [$markerText]"
    }
}
finally { Remove-Item -LiteralPath $stepChildTemp -Recurse -Force -ErrorAction SilentlyContinue }

# --- Ticket backlog-50 (DW-497, DW-564, DW-565, AD-22): a fault of a check or of its cleanup does not lose a fact. ---
# A bad or a missing reason of NOT-APPLICABLE or COULD-NOT-RUN is written as FAIL with a PROBLEM line, the problem is in the list of the record, and the steps after it get their lines.
$failProblems = & $stepList
$null = New-StepRecord -Problems $failProblems
$failLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$failSteps = @(
    @{ Id = '1'; Splat = @{ Result = 'PASS' } },
    @{ Id = '2'; Splat = @{ Result = 'NOT-APPLICABLE' } },
    @{ Id = '3'; Splat = @{ Result = 'COULD-NOT-RUN'; Reason = 'no-content' } },
    @{ Id = '4'; Splat = @{ Result = 'NOT-APPLICABLE'; Reason = "x`nSTEP 9 PASS" } },
    @{ Id = '5'; Splat = @{ Result = 'PASS' } }
)
$failWrong = New-Object System.Collections.Generic.List[string]
$failRun = Get-StepAttempt { foreach ($failStep in $failSteps) { $failSplat = $failStep.Splat; Write-StepResult -Id $failStep.Id @failSplat -Ledger $failLedger } }
if ($failRun.Threw) { $failWrong.Add("threw: $($failRun.Message)") }
$failStepLines = @($failRun.Lines | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
$failNotes = @($failRun.Lines | Where-Object { $_ -clike '* PROBLEM: *' })
if (($failStepLines -join '|') -cne 'STEP 1 PASS|STEP 2 FAIL|STEP 3 FAIL|STEP 4 FAIL|STEP 5 PASS' -or $failRun.Lines.Count -ne 8) { $failWrong.Add("lines [$($failRun.Lines -join ' | ')]") }
$failLineProblems = @(Get-StepLineProblems -Lines $failRun.Lines -Steps @('1', '2', '3', '4', '5'))
if ($failLineProblems.Count -ne 0) { $failWrong.Add("Get-StepLineProblems [$($failLineProblems -join ' | ')]") }
$failCauses = @(
    @{ Id = '2'; Result = 'NOT-APPLICABLE'; Cause = 'the result NOT-APPLICABLE needs a reason' },
    @{ Id = '3'; Result = 'COULD-NOT-RUN'; Cause = "the reason 'no-content' goes with NOT-APPLICABLE" },
    @{ Id = '4'; Result = 'NOT-APPLICABLE'; Cause = "the reason 'x STEP 9 PASS' is not on the list" }
)
if ($failNotes.Count -ne 3 -or $failProblems.Count -ne 3) { $failWrong.Add("$($failNotes.Count) PROBLEM lines and $($failProblems.Count) entries in the list, expected 3 and 3") }
else {
    for ($i = 0; $i -lt 3; $i++) {
        $failHead = "step '$($failCauses[$i].Id)': $($failCauses[$i].Result) is written as FAIL: "
        if ($failNotes[$i] -cnotlike "* PROBLEM: $failHead*" -or -not $failNotes[$i].Contains($failCauses[$i].Cause)) { $failWrong.Add("line [$($failNotes[$i])]") }
        if (-not $failProblems[$i].StartsWith($failHead, [StringComparison]::Ordinal) -or -not $failProblems[$i].Contains($failCauses[$i].Cause) -or $failProblems[$i] -cmatch '[\r\n]') { $failWrong.Add("entry [$($failProblems[$i])]") }
    }
}
# A second line of one id still throws and prints nothing, also with a bad reason.
$failAgain = Get-StepAttempt { Write-StepResult -Id '2' -Result 'NOT-APPLICABLE' -Ledger $failLedger }
if (-not $failAgain.Threw -or $failAgain.Lines.Count -gt 0 -or -not $failAgain.Message.StartsWith('Write-StepResult:', [StringComparison]::Ordinal) -or $failProblems.Count -ne 3) { $failWrong.Add("second line of one id: threw=$($failAgain.Threw), printed $($failAgain.Lines.Count), entries $($failProblems.Count), message '$($failAgain.Message)'") }
# A List[object] (check-netflix-dpad) gets a record with the step id.
$failObjects = New-Object System.Collections.Generic.List[object]
$null = New-StepRecord -Problems $failObjects
$failRecorded = Get-StepAttempt { Write-StepResult -Id '7' -Result 'COULD-NOT-RUN' }
if ($failRecorded.Threw -or $failObjects.Count -ne 1 -or $failObjects[0].step -cne '7' -or -not ([string]$failObjects[0].message).StartsWith("step '7': ", [StringComparison]::Ordinal) -or $failObjects[0].abort -ne $false) { $failWrong.Add("record list: threw=$($failRecorded.Threw), entries $($failObjects.Count) [$($failObjects | ForEach-Object { "$($_.step) $($_.message) $($_.abort)" })]") }
# A list that refuses Add (a fixed array) and a run with no step record keep the STEP line and the PROBLEM line, with no throw.
foreach ($failList in 'fixed', 'none') {
    if ($failList -ceq 'fixed') { $null = New-StepRecord -Problems @() } else { & $stepModule { $script:StepRecord = $null } }
    $failAlone = Get-StepAttempt { Write-StepResult -Id '2' -Result 'NOT-APPLICABLE' }
    $failAloneWrong = Get-StepFailProblem -Lines $failAlone.Lines -Id '2' -Result 'NOT-APPLICABLE' -Cause 'needs a reason'
    if ($failAlone.Threw -or $failAloneWrong.Length -gt 0) { $failWrong.Add("list '$failList': threw=$($failAlone.Threw) '$($failAlone.Message)', $failAloneWrong") }
}
# The PROBLEM line of a bad reason is also in the evidence log.
$failNote = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-note-' + [Guid]::NewGuid().ToString('N') + '.log')
try {
    Set-CheckContext -NoteFile $failNote
    $null = Get-StepAttempt { Write-StepResult -Id '2' -Result 'NOT-APPLICABLE' }
    $failWritten = @(if (Test-Path -LiteralPath $failNote) { Get-Content -LiteralPath $failNote -Encoding UTF8 })
    if ($failWritten.Count -ne 1 -or $failWritten[0] -cnotlike "*   PROBLEM: step '2': NOT-APPLICABLE is written as FAIL: *") { $failWrong.Add("NoteFile [$($failWritten -join ' | ')]") }
}
finally {
    Set-CheckContext -NoteFile ''
    Remove-Item -LiteralPath $failNote -Force -ErrorAction SilentlyContinue
}
Report -Name 'write-step-result-reason-fail' -Ok ($failWrong.Count -eq 0) -Detail ($failWrong -join '; ')

# The frame with no handler writes the PROBLEM line of its problem: once on the console and once in the evidence log, also when the log cannot be written.
$lineTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-problem-' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $lineTemp -Force)
$lineNote = Join-Path $lineTemp 'evidence.log'
$lineWrong = New-Object System.Collections.Generic.List[string]
$lineRan = New-Object System.Collections.Generic.List[string]
try {
    $lineProblems = & $stepList
    $null = New-StepRecord -Problems $lineProblems
    Set-CheckContext -NoteFile $lineNote
    $lineFirst = Get-StepAttempt { Invoke-RunCleanup -Actions @({ throw "first`r`nSTEP 9 PASS" }, { $lineRan.Add('next') }) }
    $lineWritten = @(if (Test-Path -LiteralPath $lineNote) { Get-Content -LiteralPath $lineNote -Encoding UTF8 })
    if ($lineFirst.Threw -or $lineFirst.Lines.Count -ne 1 -or $lineFirst.Lines[0] -cnotmatch '^\d{2}:\d{2}:\d{2}\.\d{3}   PROBLEM: cleanup: first STEP 9 PASS$') { $lineWrong.Add("console: threw=$($lineFirst.Threw), lines [$($lineFirst.Lines -join ' | ')]") }
    if ($lineWritten.Count -ne 1 -or $lineFirst.Lines.Count -ne 1 -or $lineWritten[0] -cne $lineFirst.Lines[0]) { $lineWrong.Add("NoteFile [$($lineWritten -join ' | ')]") }
    if ($lineProblems.Count -ne 1 -or $lineProblems[0] -cne "cleanup: first`r`nSTEP 9 PASS") { $lineWrong.Add("list [$($lineProblems -join ' | ')]") }
    # A handler that works writes its own line: the frame adds none.
    $lineHandled = Get-StepAttempt { Invoke-RunCleanup -Actions @({ throw 'handled' }) -OnProblem { param($Message) } }
    if ($lineHandled.Threw -or $lineHandled.Lines.Count -ne 0 -or $lineProblems.Count -ne 1) { $lineWrong.Add("a handler that works: lines [$($lineHandled.Lines -join ' | ')], entries $($lineProblems.Count)") }
    # A log that cannot be written (a folder): the line goes to the console only, and every action runs.
    Set-CheckContext -NoteFile $lineTemp
    $lineNoLog = Get-StepAttempt { Invoke-RunCleanup -Actions @({ throw 'no log' }, { $lineRan.Add('after') }) }
    if ($lineNoLog.Threw -or ($lineNoLog.Lines -join '|') -cne '  PROBLEM: cleanup: no log' -or $lineProblems.Count -ne 2) { $lineWrong.Add("no log: threw=$($lineNoLog.Threw) '$($lineNoLog.Message)', lines [$($lineNoLog.Lines -join ' | ')], entries $($lineProblems.Count)") }
    # A list that refuses Add: the problem goes out in the exception of the frame, with no PROBLEM line.
    Set-CheckContext -NoteFile ''
    $null = New-StepRecord -Problems @()
    $lineRefused = Get-StepAttempt { Invoke-RunCleanup -Actions @({ throw 'refused' }) }
    if (-not $lineRefused.Threw -or $lineRefused.Message -cne 'Invoke-RunCleanup: cleanup: refused' -or $lineRefused.Lines.Count -ne 0) { $lineWrong.Add("refused: threw=$($lineRefused.Threw) '$($lineRefused.Message)', lines [$($lineRefused.Lines -join ' | ')]") }
    if (($lineRan -join ',') -cne 'next,after') { $lineWrong.Add("ran [$($lineRan -join ',')]") }
}
finally { Set-CheckContext -NoteFile ''; Remove-Item -LiteralPath $lineTemp -Recurse -Force -ErrorAction SilentlyContinue }
Report -Name 'run-cleanup-problem-line' -Ok ($lineWrong.Count -eq 0) -Detail ($lineWrong -join '; ')

# A handler that added its problem and then threw: no second entry, and the PROBLEM line of the frame. A handler that threw before it added: the frame adds it.
$addedProblems = & $stepList
$null = New-StepRecord -Problems $addedProblems
$addedRan = New-Object System.Collections.Generic.List[string]
$added = Get-StepAttempt { Invoke-RunCleanup -Actions @({ throw 'x' }, { $addedRan.Add('two') }) -OnProblem { param($Message) $addedProblems.Add($Message); throw 'the log failed' } }
$addedEntries = $addedProblems -join '|'
$notAdded = Get-StepAttempt { Invoke-RunCleanup -Actions @({ throw 'y' }) -OnProblem { param($Message) throw 'the handler failed' } }
$addedOk = -not $added.Threw -and -not $notAdded.Threw -and ($addedRan -join ',') -ceq 'two' -and $addedEntries -ceq 'cleanup: x' -and ($addedProblems -join '|') -ceq 'cleanup: x|cleanup: y' -and $added.Lines.Count -eq 1 -and $added.Lines[0] -clike '* PROBLEM: cleanup: x' -and $notAdded.Lines.Count -eq 1 -and $notAdded.Lines[0] -clike '* PROBLEM: cleanup: y'
Report -Name 'run-cleanup-handler-added' -Ok $addedOk -Detail "threw $($added.Threw)/$($notAdded.Threw), ran [$($addedRan -join ',')], entries [$addedEntries] then [$($addedProblems -join '|')], lines [$($added.Lines -join ' | ')] [$($notAdded.Lines -join ' | ')]"

# A List[object] gets a record when the handler of the check threw, and the real verdict functions of check-netflix-dpad read it: FAIL for the step `cleanup` only.
$shapeProblems = New-Object System.Collections.Generic.List[object]
$null = New-StepRecord -Problems $shapeProblems
$shape = Get-StepAttempt { Invoke-RunCleanup -Actions @({ throw 'x' }) -OnProblem { param($Message) throw 'the handler failed' } }
$shapeRead = ''
$shapeVerdict = $null
$shapeResults = $null
try {
    & {
        . (Join-Path $PSScriptRoot 'check-netflix-dpad\verdict.ps1')
        $script:shapeVerdict = Get-DpadVerdict -Problems $shapeProblems.ToArray()
        $script:shapeResults = Get-DpadStepResults -Steps @('1', 'cleanup') -Problems $shapeProblems.ToArray() -Entered @('1')
    }
}
catch { $shapeRead = $_.Exception.Message }
$shapeOk = -not $shape.Threw -and $shapeRead -eq '' -and $shapeProblems.Count -eq 1 -and $shapeProblems[0].step -ceq 'cleanup' -and $shapeProblems[0].message -ceq 'cleanup: x' -and $shapeProblems[0].abort -eq $false -and $shapeVerdict.code -eq 1 -and ($shapeVerdict.counted -join '|') -ceq '[cleanup] cleanup: x' -and $shapeResults['cleanup'].result -ceq 'FAIL' -and $shapeResults['1'].result -ceq 'PASS'
Report -Name 'run-cleanup-record-shape' -Ok $shapeOk -Detail "threw $($shape.Threw), read error '$shapeRead', entries $($shapeProblems.Count) [$($shapeProblems | ForEach-Object { "$($_.step)/$($_.message)/$($_.abort)" })], code $($shapeVerdict.code), counted [$($shapeVerdict.counted -join '|')], results cleanup=$(if ($shapeResults) { $shapeResults['cleanup'].result }) 1=$(if ($shapeResults) { $shapeResults['1'].result })"

# The reason belongs to the last save of a step (DW-565). Each row saves NOT-APPLICABLE no-content, then saves the step again.
$againRows = @(
    @{ Name = 'FAIL'; Grow = $false; Failed = $false; Args = @{ Result = 'FAIL' }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'PASS'; Grow = $false; Failed = $false; Args = @{}; Want = 'PASS'; Reason = $null },
    @{ Name = 'since with growth'; Grow = $true; Failed = $false; Args = @{ Since = 0 }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'found'; Grow = $false; Failed = $false; Args = @{ Found = 'x' }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'failed'; Grow = $false; Failed = $true; Args = @{ Result = 'NOT-APPLICABLE'; Reason = 'no-content' }; Want = 'FAIL'; Reason = $null },
    @{ Name = 'a result of a part'; Grow = $false; Failed = $false; Args = @{ Result = 'NOT-APPLICABLE:no-content' }; Want = 'NOT-APPLICABLE:no-content'; Reason = $null },
    @{ Name = 'another reason'; Grow = $false; Failed = $false; Args = @{ Result = 'COULD-NOT-RUN'; Reason = 'limit' }; Want = 'COULD-NOT-RUN'; Reason = 'limit' }
)
$againProblems = New-Object System.Collections.Generic.List[string]
foreach ($row in $againRows) {
    $stepProblems = & $stepList
    $stepRecord = New-StepRecord -Problems $stepProblems
    Save-StepResult -Id 'row' -Result 'NOT-APPLICABLE' -Reason 'no-content'
    if ($row.Grow) { $stepProblems.Add('a') }
    if ($row.Failed) { Add-StepFailure -Id 'row' }
    $againArgs = $row.Args
    Save-StepResult -Id 'row' @againArgs
    $gotResult = $stepRecord.Results['row']
    $gotReason = if ($stepRecord.Reasons.ContainsKey('row')) { $stepRecord.Reasons['row'] } else { $null }
    if ($gotResult -cne $row.Want -or $gotReason -cne $row.Reason) { $againProblems.Add("$($row.Name): result [$gotResult] reason [$gotReason], expected [$($row.Want)] [$($row.Reason)]") }
}
Report -Name 'save-step-result-again' -Ok ($againProblems.Count -eq 0) -Detail ($againProblems -join '; ')

# The rule of the seam: no check keeps a copy of the step record or of the cleanup frame (DW-452, backlog-47). It reads the scripts of the stop rule above ($stopScopeFiles), outside their
# `Invoke-SelfTest` and `if ($SelfTest)` blocks, which build artificial facts. Kinds: K1 a local function with a name of the module (or of a copy that the module replaced), K2 the counter rule
# `if (<list>.Count -gt <x>) { 'FAIL' } else { 'PASS' }`, K3 a write of the data of a step outside the module ($stepsBegun.Add, $stepResults[...] =, $script:stepOpen =), K4 `Invoke-RunCleanup` outside a
# `finally` block, K5 a `finally` block that cleans up (Stop-Process, Remove-Item, Move-Item, CloseMainWindow, ...) outside the actions of `Invoke-RunCleanup`.
function Get-StepSeamCopies {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [string[]]$SelfTestFunctions = @())
    $problems = New-Object System.Collections.Generic.List[string]
    $inSelfTest = {
        param($Node)
        for ($up = $Node.Parent; $null -ne $up; $up = $up.Parent) {
            if ($up -is [System.Management.Automation.Language.FunctionDefinitionAst] -and (@('Invoke-SelfTest') + $SelfTestFunctions) -ccontains $up.Name) { return $true }
            if ($up -is [System.Management.Automation.Language.IfStatementAst] -and $up.Clauses[0].Item1.Extent.Text -ceq '$SelfTest') {
                $body = $up.Clauses[0].Item2
                if ($Node.Extent.StartOffset -ge $body.Extent.StartOffset -and $Node.Extent.EndOffset -le $body.Extent.EndOffset) { return $true }
            }
        }
        return $false
    }
    $add = { param($Node, [string]$What) if (-not (& $inSelfTest $Node)) { $problems.Add(('{0}:{1} {2}' -f $Label, $Node.Extent.StartLineNumber, $What)) } }
    # K1: the names of the module and of the copies that the module replaced.
    $copyNames = @('New-StepRecord', 'Add-StepBegin', 'Start-StepPart', 'Complete-StepPart', 'Add-StepFailure', 'Save-StepResult', 'Get-StepPartResult', 'Invoke-RunCleanup', 'Start-PassPart', 'Complete-PassPart', 'Update-StepFailure')
    foreach ($fn in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $copyNames -ccontains $n.Name }, $true)) {
        & $add $fn "the function $($fn.Name) is a local copy of the step seam of the module"
    }
    # K2: a copy of the counter rule.
    $constOf = {
        param($Block)
        if ($null -eq $Block -or @($Block.Statements).Count -ne 1) { return '' }
        $statement = $Block.Statements[0]
        if ($statement -is [System.Management.Automation.Language.PipelineAst] -and $statement.PipelineElements.Count -eq 1 -and $statement.PipelineElements[0] -is [System.Management.Automation.Language.CommandExpressionAst] -and $statement.PipelineElements[0].Expression -is [System.Management.Automation.Language.StringConstantExpressionAst]) { return [string]$statement.PipelineElements[0].Expression.Value }
        return ''
    }
    foreach ($if in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.IfStatementAst] -and $null -ne $n.ElseClause -and $n.Clauses.Count -eq 1 }, $true)) {
        $condition = $if.Clauses[0].Item1.Extent.Text
        if ($condition -notmatch '^\$(problems|failures|found)\.Count\s+-gt\s+\S+$') { continue }
        $branches = @((& $constOf $if.Clauses[0].Item2), (& $constOf $if.ElseClause))
        if (($branches -ccontains 'FAIL') -and ($branches -ccontains 'PASS')) { & $add $if "an if on $($Matches[0].Split(' ')[0]) with the constants FAIL and PASS is a copy of the counter rule of the step record" }
    }
    # K3: the data of a step written outside the module.
    $setNames = @('$stepsBegun', '$stepBegun', '$stepsDone', '$stepsEnded', '$stepEnded', '$stepsFailed', '$enteredSteps', '$stepRecord.Begun', '$stepRecord.Done', '$stepRecord.Failed')
    $tableNames = @('$stepResults', '$stepReasons', '$stepMarks', '$stepRecord.Results', '$stepRecord.Reasons', '$stepRecord.Marks')
    $strip = { param([string]$Text) $Text -replace '^\$script:', '$' }
    foreach ($call in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and @('Add', 'Remove', 'Clear') -ccontains $n.Member.Extent.Text -and (($setNames + $tableNames) -ccontains (& $strip $n.Expression.Extent.Text)) }, $true)) {
        & $add $call "$($call.Expression.Extent.Text).Add writes the data of a step outside the module"
    }
    foreach ($assign in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] }, $true)) {
        $left = $assign.Left
        if ($left -is [System.Management.Automation.Language.IndexExpressionAst] -and $tableNames -ccontains (& $strip $left.Target.Extent.Text)) { & $add $assign "$($left.Target.Extent.Text)[...] = writes the data of a step outside the module" }
        elseif ($left -is [System.Management.Automation.Language.VariableExpressionAst] -and @('script:stepOpen', 'script:partAt') -ccontains $left.VariablePath.UserPath) { & $add $assign "`$$($left.VariablePath.UserPath) = writes the open step outside the module" }
        elseif ($left -is [System.Management.Automation.Language.MemberExpressionAst] -and @('$stepRecord.Open', '$stepRecord.At') -ccontains (& $strip $left.Extent.Text)) { & $add $assign "$($left.Extent.Text) = writes the open step outside the module" }
    }
    # K4: Invoke-RunCleanup outside a finally block.
    foreach ($call in @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Invoke-RunCleanup' }, $true))) {
        $inFinally = $false
        for ($up = $call.Parent; $null -ne $up; $up = $up.Parent) {
            if ($up.Parent -is [System.Management.Automation.Language.TryStatementAst] -and [object]::ReferenceEquals($up.Parent.Finally, $up)) { $inFinally = $true; break }
        }
        if (-not $inFinally) { & $add $call 'Invoke-RunCleanup is called outside a finally block' }
    }
    # K5: a finally block that cleans up outside the actions of Invoke-RunCleanup (a hit inside an inner try or finally belongs to that one).
    $removers = @('Stop-Process', 'Stop-Profile', 'Stop-ProcessesUnder', 'Remove-TestProfile', 'Remove-Item', 'Move-Item', 'Unregister-ScheduledTask', 'Stop-FetchInterceptor',
        'Stop-Run', 'Stop-MediaStation', 'Stop-RunClients', 'Restore-AppsJson', 'Restore-Position', 'Remove-CheckProfile', 'Close-LeftoverMoonlight',
        'Restore-Runtime', 'Restore-NetflixPosition', 'Close-Client', 'Stop-InstallProcesses', 'Stop-RestoreProcesses', 'Stop-Main', 'Close-CheckedApp', 'Stop-StandInServer', 'Remove-StandInQuitLogs')
    $methods = @('CloseMainWindow', 'Kill')
    $inAction = {
        param($Node)
        for ($up = $Node.Parent; $null -ne $up; $up = $up.Parent) {
            if ($up -isnot [System.Management.Automation.Language.ScriptBlockExpressionAst]) { continue }
            for ($owner = $up.Parent; $null -ne $owner; $owner = $owner.Parent) {
                if ($owner -is [System.Management.Automation.Language.CommandAst]) { if ($owner.GetCommandName() -ceq 'Invoke-RunCleanup') { return $true }; break }
            }
        }
        return $false
    }
    $nearestFinally = {
        param($Node)
        for ($up = $Node.Parent; $null -ne $up; $up = $up.Parent) {
            if ($up.Parent -is [System.Management.Automation.Language.TryStatementAst] -and [object]::ReferenceEquals($up.Parent.Finally, $up)) { return $up }
        }
        return $null
    }
    foreach ($try in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.TryStatementAst] -and $null -ne $n.Finally }, $true)) {
        $hits = $try.Finally.FindAll({ param($n) ($n -is [System.Management.Automation.Language.CommandAst] -and $removers -ccontains $n.GetCommandName()) -or ($n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $methods -ccontains $n.Member.Extent.Text) }, $true)
        foreach ($hit in $hits) {
            if (-not [object]::ReferenceEquals((& $nearestFinally $hit), $try.Finally)) { continue }
            if (& $inAction $hit) { continue }
            $name = if ($hit -is [System.Management.Automation.Language.CommandAst]) { $hit.GetCommandName() } else { $hit.Member.Extent.Text }
            & $add $hit "a finally block cleans up with $name outside Invoke-RunCleanup (finally at line $($try.Finally.Extent.StartLineNumber))"
        }
    }
    return $problems.ToArray()
}
$seamCopies = @(foreach ($scoped in $stopScopeFiles) { Get-StepSeamCopies -Ast $scoped.Ast -Label $scoped.Label })
# The scope is not empty: the rule reads the files, the calls of the seam and the frames that the tree has now (the numbers of backlog-47; a later change may raise them).
$seamCommands = @(foreach ($scoped in $stopScopeFiles) { $scoped.Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true) })
$seamBegins = @($seamCommands | Where-Object { @('Start-StepPart', 'Add-StepBegin') -ccontains $_.GetCommandName() }).Count
$seamCleanupFiles = @($stopScopeFiles | Where-Object { @($_.Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Invoke-RunCleanup' }, $true)).Count -gt 0 }).Count
$seamRecordFiles = @($stopScopeFiles | Where-Object { @($_.Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'New-StepRecord' }, $true)).Count -gt 0 }).Count
if ($stopScopeFiles.Count -lt 43) { $seamCopies += "the rule read $($stopScopeFiles.Count) files, expected 43 or more" }
if ($seamBegins -lt 188) { $seamCopies += "the files have $seamBegins calls of Start-StepPart or Add-StepBegin, expected 188 or more" }
if ($seamCleanupFiles -lt 28) { $seamCopies += "$seamCleanupFiles files call Invoke-RunCleanup, expected 28 or more" }
if ($seamRecordFiles -lt 26) { $seamCopies += "$seamRecordFiles files call New-StepRecord, expected 26 or more" }
Report -Name 'step-seam-copies' -Ok ($seamCopies.Count -eq 0) -Detail ($seamCopies -join '; ')
# Each mutation puts a function in front of Write-RunSteps of check-netflix-screens.ps1 that the rule must find. The texts are built from parts, like those of the stop rule.
$seamIf = 'if ($problems.Count -gt 0) { ''FA' + 'IL'' } else { ''PA' + 'SS'' }'
$seamMutations = @(
    @{ Name = 'C1 a local function of the module'; Old = 'function Write-RunSteps {'; New = "function Start-StepPart { param([string]`$Id) }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C2 the counter rule'; Old = 'function Write-RunSteps {'; New = "function Get-PartWhy { $seamIf }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C3 a write of the data of a step'; Old = 'function Write-RunSteps {'; New = "function Set-PartWhy { `$stepResults['1'] = 'PASS' }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C4 a finally that cleans up by itself'; Old = 'function Write-RunSteps {'; New = "function Clear-Late { try { } finally { Remove-Item -LiteralPath `$installRoot -Recurse -Force } }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C5 the frame outside a finally'; Old = 'function Write-RunSteps {'; New = "function Clear-Early { Invoke-RunCleanup -Actions @({ }) }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C6 a finally with the helper of a check'; Old = 'function Write-RunSteps {'; New = "function Clear-Helper { try { } finally { Stop-Run -App `$app } }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C7 a finally with a method'; Old = 'function Write-RunSteps {'; New = "function Clear-Method { try { } finally { `$process.Kill() } }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C8 a write to a set of the step data'; Old = 'function Write-RunSteps {'; New = "function Mark-Late { [void]`$stepsBegun.Add('1') }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C9 a write to a table of the record'; Old = 'function Write-RunSteps {'; New = "function Set-Late { `$stepRecord.Results['1'] = 'PASS' }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C10 the open step set outside the module'; Old = 'function Write-RunSteps {'; New = "function Open-Late { `$script:stepOpen = '1' }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C11 the counter rule on a list of found'; Old = 'function Write-RunSteps {'; New = "function Get-FoundWhy { if (`$found.Count -gt 0) { 'FAIL' } else { 'PASS' } }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C12 the open step of the record closed outside the module'; Old = 'function Write-RunSteps {'; New = "function Close-Late { `$stepRecord.Open = '' }`nfunction Write-RunSteps {"; Count = 1 },
    @{ Name = 'C13 a finally with a cleanup helper of a check'; Old = 'function Write-RunSteps {'; New = "function Clear-Runtime { try { } finally { Restore-Runtime } }`nfunction Write-RunSteps {"; Count = 1 }
)
$wrong = @(Get-WiringRuleProblems -Script 'check-netflix-screens.ps1' -Mutations $seamMutations -Rule { param($Ast) Get-StepSeamCopies -Ast $Ast -Label 'check-netflix-screens.ps1' })
# The control: a finally that goes through the frame, a read of the step data and a counter rule with another result are no problem.
$seamControlText = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'check-netflix-screens.ps1'))
$seamControlAt = $seamControlText.IndexOf('function Write-RunSteps {', [System.StringComparison]::Ordinal)
$seamControlFunction = "function Clear-Ok { try { } finally { Invoke-RunCleanup -Actions @({ Remove-Item -LiteralPath `$installRoot -Recurse -Force }, { `$process.Kill() }) } }`nfunction Read-Ok { return @(`$stepRecord.Results['1'], `$stepsBegun.Count, `$stepResults['1']) }`nfunction Get-OtherWhy { if (`$problems.Count -gt 0) { 'FAIL' } else { 'NOT-APPLICABLE' } }`n"
$seamControl = @(Get-StepSeamCopies -Ast ([System.Management.Automation.Language.Parser]::ParseInput($seamControlText.Insert($seamControlAt, $seamControlFunction), [ref]$null, [ref]$null)) -Label 'control')
if ($seamControl.Count -gt 0) { $wrong += "the control text gave $($seamControl.Count) problems: $($seamControl -join ' / ')" }
Report -Name 'step-seam-copies-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# The ids of the steps (backlog-47): a `Get-StepPartResult -Id '<id>'` with a literal id needs a `Start-StepPart` or `Add-StepBegin` with the same id in the script (else it throws in the live run, where no self-test
# reaches it), the id is one of the `$Steps` of the script, and it is the literal -Id of the command around it (`Write-StepResult -Id '<id>'`). An id that is not a literal (`"restore-$target"`) is not read.
function Get-StepPartIdProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $literalId = {
        param($Command)
        $elements = @($Command.CommandElements)
        for ($i = 1; $i -lt $elements.Count - 1; $i++) {
            if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ceq 'Id' -and $elements[$i + 1] -is [System.Management.Automation.Language.StringConstantExpressionAst]) { return [string]$elements[$i + 1].Value }
        }
        return $null
    }
    $commands = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true))
    $begun = @($commands | Where-Object { @('Start-StepPart', 'Add-StepBegin') -ccontains $_.GetCommandName() } | ForEach-Object { & $literalId $_ } | Where-Object { $null -ne $_ })
    $steps = @()
    foreach ($statement in @($Ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -ceq '$Steps' })) {
        $steps += @($statement.Right.FindAll({ param($n) $n -is [System.Management.Automation.Language.StringConstantExpressionAst] }, $true) | ForEach-Object { [string]$_.Value })
    }
    foreach ($command in @($commands | Where-Object { $_.GetCommandName() -ceq 'Get-StepPartResult' })) {
        $id = & $literalId $command
        if ($null -eq $id) { continue }
        if ($begun -cnotcontains $id) { $problems.Add(('{0}:{1} Get-StepPartResult -Id ''{2}'' has no Start-StepPart or Add-StepBegin with that id' -f $Label, $command.Extent.StartLineNumber, $id)) }
        if ($steps.Count -gt 0 -and $steps -cnotcontains $id) { $problems.Add(('{0}:{1} Get-StepPartResult -Id ''{2}'' is not one of the $Steps of the script' -f $Label, $command.Extent.StartLineNumber, $id)) }
        for ($up = $command.Parent; $null -ne $up; $up = $up.Parent) {
            if ($up -isnot [System.Management.Automation.Language.CommandAst]) { continue }
            $outerId = & $literalId $up
            if ($null -ne $outerId -and $outerId -cne $id) { $problems.Add(('{0}:{1} Get-StepPartResult -Id ''{2}'' gives the result of the step ''{3}''' -f $Label, $command.Extent.StartLineNumber, $id, $outerId)) }
            break
        }
    }
    return $problems.ToArray()
}
$partIdProblems = @(foreach ($scoped in $stopScopeFiles) { Get-StepPartIdProblems -Ast $scoped.Ast -Label $scoped.Label })
$partIdCalls = @($stopScopeFiles | ForEach-Object { $_.Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Get-StepPartResult' }, $true) }).Count
if ($partIdCalls -lt 20) { $partIdProblems += "the rule read $partIdCalls calls of Get-StepPartResult, expected 20 or more" }
Report -Name 'step-part-ids' -Ok ($partIdProblems.Count -eq 0) -Detail ($partIdProblems -join '; ')
$partIdMutations = @(
    @{ Name = 'I1 a result for a step that never began'; Old = "Get-StepPartResult -Id '2' -Result"; New = "Get-StepPartResult -Id '9' -Result"; Count = 1 },
    @{ Name = 'I2 a begin with another id'; Old = "    Start-StepPart -Id '3'"; New = "    Start-StepPart -Id '4'"; Count = 1 },
    @{ Name = 'I3 a begin with a typo'; Old = "Start-StepPart -Id 'log'"; New = "Start-StepPart -Id 'logs'"; Count = 1 },
    @{ Name = 'I4 the result of another step that began'; Old = "Write-StepResult -Id '1' -Result (Get-StepPartResult -Id '1')"; New = "Write-StepResult -Id '1' -Result (Get-StepPartResult -Id '3')"; Count = 1 }
)
$wrong = @(Get-WiringRuleProblems -Script 'check-browserhost-reload.ps1' -Mutations $partIdMutations -Rule { param($Ast) Get-StepPartIdProblems -Ast $Ast -Label 'check-browserhost-reload.ps1' })
Report -Name 'step-part-ids-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# --- Ticket backlog-49 (DW-562, DW-433, AD-22): the end frame of the cleanup is inside the window of a step. ---
# The live run scores a check by its STEP lines only. A cleanup after the window of the last step gives exit code 1 with only PASS lines.
# The run path of a script is what is outside every function and outside `if ($SelfTest)`. An end frame is an `Invoke-RunCleanup` of the run path
# in the `finally` of a `try` that no other `try` holds. It is in the window of a step when one of these shapes is there ("before" and "after": by the
# position in the run path):
#   counter: after it, Save-StepResult or Add-StepFailure with -Since $v, and the last assignment of $v before that call is before the frame;
#   list:    after it, Save-StepResult -Found $f, and $f is in the -OnProblem block of the frame;
#   mark:    after it, Get-StepPartResult -Id '<id>', and Add-StepBegin or Start-StepPart with that id is before the frame; a Write-MissingSteps between the frame
#            and that call passes -Except '<id>', else the step gets a second line;
#   facts:   after it, a call of a function of the script that calls Write-StepResult, with an argument that reads a list of the problems
#            (a variable of the -OnProblem block, or the -Problems list of New-StepRecord).
function Test-RunPathNode {
    param([System.Management.Automation.Language.Ast]$Node)
    for ($up = $Node.Parent; $null -ne $up; $up = $up.Parent) {
        if ($up -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $false }
        if ($up -is [System.Management.Automation.Language.IfStatementAst] -and $up.Clauses[0].Item1.Extent.Text -ceq '$SelfTest') {
            $body = $up.Clauses[0].Item2
            if ($Node.Extent.StartOffset -ge $body.Extent.StartOffset -and $Node.Extent.EndOffset -le $body.Extent.EndOffset) { return $false }
        }
    }
    return $true
}

function Get-EndCleanupFrames {
    param([System.Management.Automation.Language.Ast]$Ast)
    foreach ($call in @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Invoke-RunCleanup' }, $true))) {
        if (-not (Test-RunPathNode -Node $call)) { continue }
        $frameTry = $null
        for ($up = $call; $null -ne $up.Parent; $up = $up.Parent) {
            if ($up.Parent -is [System.Management.Automation.Language.TryStatementAst] -and [object]::ReferenceEquals($up.Parent.Finally, $up)) { $frameTry = $up.Parent; break }
        }
        if ($null -eq $frameTry) { continue }
        $held = $false
        for ($up = $frameTry.Parent; $null -ne $up; $up = $up.Parent) { if ($up -is [System.Management.Automation.Language.TryStatementAst]) { $held = $true; break } }
        if (-not $held) { $call }
    }
}

function Get-CleanupFrameProblems {
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $commands = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true) | Where-Object { Test-RunPathNode -Node $_ })
    $assignments = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left -is [System.Management.Automation.Language.VariableExpressionAst] }, $true) | Where-Object { Test-RunPathNode -Node $_ })
    $bare = { param($Variable) $Variable.VariablePath.UserPath -replace '^(script|global|local):', '' }
    $argOf = {
        param($Command, [string]$Name)
        $elements = @($Command.CommandElements)
        for ($i = 1; $i -lt $elements.Count; $i++) {
            if ($elements[$i] -isnot [System.Management.Automation.Language.CommandParameterAst] -or $elements[$i].ParameterName -cne $Name) { continue }
            if ($null -ne $elements[$i].Argument) { return $elements[$i].Argument }
            if ($i + 1 -lt $elements.Count) { return $elements[$i + 1] }
        }
        return $null
    }
    $recordLists = @(foreach ($command in @($commands | Where-Object { $_.GetCommandName() -ceq 'New-StepRecord' })) {
            $value = & $argOf $command 'Problems'
            if ($value -is [System.Management.Automation.Language.VariableExpressionAst]) { & $bare $value }
        })
    $writers = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | Where-Object {
            @($_.Body.FindAll({ param($c) $c -is [System.Management.Automation.Language.CommandAst] -and $c.GetCommandName() -ceq 'Write-StepResult' }, $true)).Count -gt 0
        } | ForEach-Object { $_.Name })
    foreach ($frame in @(Get-EndCleanupFrames -Ast $Ast)) {
        $handlerNames = @()
        $handler = & $argOf $frame 'OnProblem'
        if ($handler -is [System.Management.Automation.Language.ScriptBlockExpressionAst]) {
            $own = @('_', 'null', 'true', 'false')
            if ($null -ne $handler.ScriptBlock.ParamBlock) { $own += @($handler.ScriptBlock.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath }) }
            $handlerNames = @($handler.ScriptBlock.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] }, $true) | ForEach-Object { & $bare $_ } | Where-Object { $own -notcontains $_ })
        }
        $problemLists = @($recordLists) + $handlerNames
        $begun = @(foreach ($command in $commands) {
                if (@('Add-StepBegin', 'Start-StepPart') -cnotcontains $command.GetCommandName() -or $command.Extent.EndOffset -gt $frame.Extent.StartOffset) { continue }
                $id = & $argOf $command 'Id'
                if ($id -is [System.Management.Automation.Language.StringConstantExpressionAst]) { [string]$id.Value }
            })
        $inWindow = $false
        foreach ($call in @($commands | Where-Object { $_.Extent.StartOffset -ge $frame.Extent.EndOffset })) {
            $name = $call.GetCommandName()
            if (@('Save-StepResult', 'Add-StepFailure') -ccontains $name) {
                $since = & $argOf $call 'Since'
                if ($since -is [System.Management.Automation.Language.VariableExpressionAst]) {
                    $last = @($assignments | Where-Object { (& $bare $_.Left) -eq (& $bare $since) -and $_.Extent.StartOffset -lt $call.Extent.StartOffset } | Sort-Object { $_.Extent.StartOffset }) | Select-Object -Last 1
                    if ($null -ne $last -and $last.Extent.EndOffset -le $frame.Extent.StartOffset) { $inWindow = $true }
                }
                $found = & $argOf $call 'Found'
                if ($name -ceq 'Save-StepResult' -and $found -is [System.Management.Automation.Language.VariableExpressionAst] -and $handlerNames -contains (& $bare $found)) { $inWindow = $true }
            }
            elseif ($name -ceq 'Get-StepPartResult') {
                $id = & $argOf $call 'Id'
                if ($id -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $begun -ccontains [string]$id.Value) {
                    $inWindow = $true
                    foreach ($missing in @($commands | Where-Object { $_.GetCommandName() -ceq 'Write-MissingSteps' -and $_.Extent.StartOffset -ge $frame.Extent.EndOffset -and $_.Extent.StartOffset -lt $call.Extent.StartOffset })) {
                        $except = & $argOf $missing 'Except'
                        if ($except -isnot [System.Management.Automation.Language.StringConstantExpressionAst] -or [string]$except.Value -cne [string]$id.Value) {
                            $problems.Add(('{0}:{1} the step ''{2}'' gets a second line: the call does not pass -Except ''{2}''' -f $Label, $missing.Extent.StartLineNumber, $id.Value))
                        }
                    }
                }
            }
            elseif ($writers -contains $name) {
                foreach ($element in @($call.CommandElements | Select-Object -Skip 1)) {
                    if (@($element.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] }, $true) | Where-Object { $problemLists -contains (& $bare $_) }).Count -gt 0) { $inWindow = $true }
                }
            }
        }
        if (-not $inWindow) { $problems.Add(('{0}:{1} the end frame of the cleanup is outside the window of every step' -f $Label, $frame.Extent.StartLineNumber)) }
    }
    return $problems.ToArray()
}
$frameProblems = @(foreach ($scoped in $stopScopeFiles) { Get-CleanupFrameProblems -Ast $scoped.Ast -Label $scoped.Label })
$frameFiles = @($stopScopeFiles | Where-Object { @(Get-EndCleanupFrames -Ast $_.Ast).Count -gt 0 }).Count
if ($frameFiles -lt 20) { $frameProblems += "the rule found an end frame in $frameFiles files, expected 20 or more" }
Report -Name 'cleanup-frame-in-step' -Ok ($frameProblems.Count -eq 0) -Detail ($frameProblems -join '; ')
# Each mutation breaks the shape of one check: the mark after the frame or not read (reload), the counter after the frame or not given (moonlight-host), the fact of
# the cleanup not given to the writer of the lines (e2e), the step of the frame not left out of the missing lines (tracer). The texts are built from parts, like those of the rules above.
$frameStep = 'clean' + 'up'
$frameBegin = "Add-StepBegin -Id '$frameStep'"
$frameAfter = "Write-MissingSteps -InProgress `$stepRecord.Open -Except '$frameStep'"
$frameCounter = "`$${frameStep}At = `$problems.Count"
$frameSave = "Save-StepResult -Id '$frameStep' -Since `$${frameStep}At"
$frameMutations = @(
    @{ Script = 'check-browserhost-reload.ps1'; Mutations = @(
            @{ Name = 'F1 the mark of the step after the frame'; Old = $frameBegin; New = ''; Count = 1; Also = @{ Old = $frameAfter; New = "$frameBegin`n$frameAfter"; Count = 1 } },
            @{ Name = 'F2 no line of the step after the frame'; Old = "Write-StepResult -Id '$frameStep' -Result (Get-StepPartResult -Id '$frameStep') -Ledger `$stepLedger"; New = ''; Count = 1 }
        )
    },
    @{ Script = 'check-moonlight-host.ps1'; Mutations = @(
            @{ Name = 'F3 the counter taken after the frame'; Old = $frameCounter; New = ''; Count = 1; Also = @{ Old = $frameSave; New = "$frameCounter`n$frameSave"; Count = 1 } },
            @{ Name = 'F4 a result of the step with no counter'; Old = $frameSave; New = "Save-StepResult -Id '$frameStep'"; Count = 1 }
        )
    },
    @{ Script = 'check-browserhost-e2e.ps1'; Mutations = @(
            @{ Name = 'F5 the lines of the suite without the problems of the cleanup'; Old = " -CleanupProblems `$${frameStep}Problems"; New = ''; Count = 1 }
        )
    },
    @{ Script = 'check-browserhost-tracer.ps1'; Mutations = @(
            @{ Name = 'F6 the missing lines include the step of the frame'; Old = $frameAfter; New = 'Write-MissingSteps -InProgress $stepRecord.Open'; Count = 1 }
        )
    }
)
$wrong = @(foreach ($group in $frameMutations) {
        $frameScript = $group.Script
        Get-WiringRuleProblems -Script $frameScript -Mutations $group.Mutations -Rule { param($Ast) Get-CleanupFrameProblems -Ast $Ast -Label $frameScript }
    })
# The control: a frame in a function, in `if ($SelfTest)` and in an inner `try` (like step E of check-browserhost-errors) needs no window of its own; only the last one is an end frame.
$frameControlAst = [System.Management.Automation.Language.Parser]::ParseInput((@(
            "`$Steps = @('a')",
            'function Clear-Inner { try { } finally { Invoke-RunCleanup -Actions @({ }) } }',
            'if ($SelfTest) { try { } finally { Invoke-RunCleanup -Actions @({ }) }; exit 0 }',
            'try { try { } finally { Invoke-RunCleanup -Actions @({ }) } }',
            "finally { Add-StepBegin -Id 'a'; Invoke-RunCleanup -Actions @({ }) }",
            "Write-StepResult -Id 'a' -Result (Get-StepPartResult -Id 'a')"
        ) -join "`n"), [ref]$null, [ref]$null)
$frameControl = @(Get-CleanupFrameProblems -Ast $frameControlAst -Label 'control')
$frameControlEnds = @(Get-EndCleanupFrames -Ast $frameControlAst).Count
if ($frameControl.Count -gt 0 -or $frameControlEnds -ne 1) { $wrong += "the control text gave $($frameControl.Count) problems and $frameControlEnds end frames: $($frameControl -join ' / ')" }
Report -Name 'cleanup-frame-in-step-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))
# Ticket backlog-50 (DW-564): in the checks of the ticket, a problem of a cleanup action goes through `Problem` of the check (the list and the PROBLEM line), or is thrown to the frame, which does the same.
function Get-CleanupProblemWiring {
    # The frames of one script: no Invoke-RunCleanup call holds `$problems.Add(...)` or `Add-ProblemRecord` (both add with no PROBLEM line), and a handler (-OnProblem) calls `Problem`.
    # Returns the frames, the frames with no handler and the problems.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $frames = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Invoke-RunCleanup' }, $true))
    $bare = 0
    foreach ($frame in $frames) {
        foreach ($add in @($frame.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $n.Expression -is [System.Management.Automation.Language.VariableExpressionAst] -and ($n.Expression.VariablePath.UserPath -replace '^script:', '') -ieq 'problems' -and $n.Member.Extent.Text -ieq 'Add' }, $true))) {
            $problems.Add("${Label}:$($add.Extent.StartLineNumber): a cleanup action adds to the list of problems with no PROBLEM line")
        }
        foreach ($record in @($frame.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Add-ProblemRecord' }, $true))) {
            $problems.Add("${Label}:$($record.Extent.StartLineNumber): a cleanup action calls Add-ProblemRecord, which writes no PROBLEM line")
        }
        $elements = @($frame.CommandElements)
        $handler = $null
        for ($i = 1; $i -lt $elements.Count; $i++) {
            if ($elements[$i] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -ieq 'OnProblem') { $handler = if ($null -ne $elements[$i].Argument) { $elements[$i].Argument } else { $elements[$i + 1] } }
        }
        if ($null -eq $handler) { $bare++ }
        elseif (@($handler.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -ceq 'Problem' }, $true)).Count -eq 0) {
            $problems.Add("${Label}:$($frame.Extent.StartLineNumber): the handler of the frame does not call Problem")
        }
    }
    return [pscustomobject]@{ Frames = $frames.Count; Bare = $bare; Problems = $problems.ToArray() }
}
$cleanupWiringProblems = New-Object System.Collections.Generic.List[string]
$cleanupChecks = 0; $cleanupFrames = 0; $cleanupBare = 0
foreach ($cleanupScript in 'check-audio-tiles.ps1', 'check-moonlight-host.ps1', 'check-moonlight-return.ps1', 'check-browserhost-cdp-reset.ps1', 'check-netflix-pause.ps1', 'check-netflix-playback.ps1', 'check-netflix-screens.ps1', 'check-netflix-dpad.ps1') {
    $cleanupPath = Join-Path $PSScriptRoot $cleanupScript
    if (-not (Test-Path -LiteralPath $cleanupPath)) { $cleanupWiringProblems.Add("${cleanupScript}: missing"); continue }
    $wiring = Get-CleanupProblemWiring -Ast ([System.Management.Automation.Language.Parser]::ParseFile($cleanupPath, [ref]$null, [ref]$null)) -Label $cleanupScript
    if ($wiring.Frames -gt 0) { $cleanupChecks++ }
    $cleanupFrames += $wiring.Frames
    $cleanupBare += $wiring.Bare
    foreach ($found in $wiring.Problems) { $cleanupWiringProblems.Add($found) }
}
# check-browserhost-cdp-reset has no frame, so 7 checks of the 8 have one.
if ($cleanupChecks -lt 7 -or $cleanupFrames -lt 17 -or $cleanupBare -lt 16) { $cleanupWiringProblems.Add("the rule read $cleanupChecks checks with a frame, $cleanupFrames frames, $cleanupBare of them with no handler; expected 7, 17 and 16 or more") }
Report -Name 'cleanup-problem-wiring' -Ok ($cleanupWiringProblems.Count -eq 0) -Detail ($cleanupWiringProblems -join '; ')
$wrong = @(Get-WiringRuleProblems -Script 'check-netflix-playback.ps1' -Mutations @(
        @{ Name = 'P1 a catch of an action adds to the list'; Old = 'catch { Problem (''cleanup: '' + $_.Exception.Message) }'; New = 'catch { $problems.Add(''cleanup: '' + $_.Exception.Message) }'; Count = 2 }
    ) -Rule { param($Ast) (Get-CleanupProblemWiring -Ast $Ast -Label 'check-netflix-playback.ps1').Problems })
$wrong += @(Get-WiringRuleProblems -Script 'check-netflix-dpad.ps1' -Mutations @(
        @{ Name = 'D1 the handler adds a record'; Old = '-OnProblem { param($Message) Problem $Message }'; New = '-OnProblem { param($Message) Add-ProblemRecord -Message $Message }'; Count = 1 }
    ) -Rule { param($Ast) (Get-CleanupProblemWiring -Ast $Ast -Label 'check-netflix-dpad.ps1').Problems })
Report -Name 'cleanup-problem-wiring-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# Ticket backlog-59 (DW-468): no check and no helper has its own filter of the page target of a CDP list: the rule is in three functions of the module. A filter is a comparison (not -and, -or,
# -xor) with a field `type` on one side and the text `page` on the other, or `Where-Object type -eq page`. Allowed: the three functions of the module, and the named exceptions, which work only with
# a positive -match of `.url` on $ShellHost in the same script block (that filter names its address, so an edge:// page cannot pass).
$pageRuleModuleFunctions = @('Select-CdpPageTarget', 'Select-SinglePageTarget', 'Select-PageTargets')
$pageRuleExceptions = [ordered]@{
    'check-update.ps1|Get-ShellPage' = 'the filter names the Shell address ($ShellHost)'
    'check-netflix-pause.ps1|Read-ShellTile' = 'the filter names the Shell address ($ShellHost)'
}
function Find-PageFilters {
    # The nodes of $Ast that filter targets on the type `page`.
    param([System.Management.Automation.Language.Ast]$Ast)
    $hasType = { param($Side) @($Side.FindAll({ param($n) $n -is [System.Management.Automation.Language.MemberExpressionAst] -and $n.Member -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $n.Member.Value -ieq 'type' }, $true)).Count -gt 0 }
    $isPageText = { param($Node) $Node -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $Node.Value.TrimStart('^').TrimEnd('$') -ieq 'page' }
    $hasPage = { param($Side) @($Side.FindAll({ param($n) (& $isPageText $n) -and -not ($n.Parent -is [System.Management.Automation.Language.MemberExpressionAst] -and [object]::ReferenceEquals($n.Parent.Member, $n)) }, $true)).Count -gt 0 }
    return @($Ast.FindAll({
                param($n)
                if ($n -is [System.Management.Automation.Language.BinaryExpressionAst]) {
                    if ([string]$n.Operator -in 'And', 'Or', 'Xor') { return $false }
                    return (((& $hasType $n.Left) -and (& $hasPage $n.Right)) -or ((& $hasType $n.Right) -and (& $hasPage $n.Left)))
                }
                if ($n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -in 'Where-Object', 'where', '?') {
                    $words = @($n.CommandElements | Select-Object -Skip 1 | Where-Object { $_ -is [System.Management.Automation.Language.StringConstantExpressionAst] })
                    return (@($words | Where-Object { $_.Value -ieq 'type' }).Count -gt 0 -and @($words | Where-Object { & $isPageText $_ }).Count -gt 0)
                }
                return $false
            }, $true))
}
function Test-ShellAddressCondition {
    # True when the script block of $Node has a -match of `.url` on $ShellHost that no -not, -or or -xor turns around.
    param([System.Management.Automation.Language.Ast]$Node)
    $block = $Node.Parent
    while ($null -ne $block -and $block -isnot [System.Management.Automation.Language.ScriptBlockAst]) { $block = $block.Parent }
    if ($null -eq $block) { return $false }
    $matching = @($block.FindAll({
                param($n)
                $n -is [System.Management.Automation.Language.BinaryExpressionAst] -and [string]$n.Operator -in 'Imatch', 'Cmatch' -and
                @($n.Left.FindAll({ param($m) $m -is [System.Management.Automation.Language.MemberExpressionAst] -and $m.Member.Extent.Text -ieq 'url' }, $true)).Count -gt 0 -and
                @($n.Right.FindAll({ param($m) $m -is [System.Management.Automation.Language.VariableExpressionAst] -and $m.VariablePath.UserPath -ieq 'ShellHost' }, $true)).Count -gt 0
            }, $true))
    foreach ($match in $matching) {
        $turned = $false
        for ($parent = $match.Parent; $null -ne $parent -and -not [object]::ReferenceEquals($parent, $block); $parent = $parent.Parent) {
            if ($parent -is [System.Management.Automation.Language.UnaryExpressionAst] -and [string]$parent.TokenKind -in 'Not', 'Exclaim') { $turned = $true }
            if ($parent -is [System.Management.Automation.Language.BinaryExpressionAst] -and [string]$parent.Operator -in 'Or', 'Xor') { $turned = $true }
        }
        if (-not $turned) { return $true }
    }
    return $false
}
function Get-OwnPageFilterProblems {
    # The problems of one file: each filter outside the three functions of the module and the named exceptions, with the file, the line and the function. -Used counts the filters of each exception.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [hashtable]$Used = @{})
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($filter in @(Find-PageFilters -Ast $Ast)) {
        $owner = $filter.Parent
        while ($null -ne $owner -and $owner -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) { $owner = $owner.Parent }
        $functionName = if ($null -ne $owner) { $owner.Name } else { '<script>' }
        if ($Label -ceq 'MediaStation.Checks.psm1' -and $pageRuleModuleFunctions -ccontains $functionName) { continue }
        $key = "$Label|$functionName"
        $where = '{0}:{1} {2}' -f $Label, $filter.Extent.StartLineNumber, $functionName
        if (-not $pageRuleExceptions.Contains($key)) { $problems.Add("$where has its own filter of the page target; call a function of the module") }
        elseif (-not (Test-ShellAddressCondition -Node $filter)) { $problems.Add("$where is a named exception with no positive -match of .url on `$ShellHost in its filter block") }
        else { $Used[$key] = 1 + [int]$Used[$key] }
    }
    return $problems.ToArray()
}
function Get-PageExceptionProblems {
    # Each named exception has exactly one filter; else it is stale or it hides a second one.
    param([hashtable]$Used)
    return @(foreach ($key in $pageRuleExceptions.Keys) { if ([int]$Used[$key] -ne 1) { "the exception $key has $([int]$Used[$key]) filters, expected 1" } })
}
$pageRuleFiles = New-Object System.Collections.Generic.List[object]
foreach ($file in @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'check-*.ps1')) { $pageRuleFiles.Add(@{ Label = $file.Name; Path = $file.FullName }) }
foreach ($folder in @(Get-ChildItem -LiteralPath $PSScriptRoot -Directory -Filter 'check-*')) {
    foreach ($file in @(Get-ChildItem -LiteralPath $folder.FullName -Filter '*.ps1')) { $pageRuleFiles.Add(@{ Label = "$($folder.Name)/$($file.Name)"; Path = $file.FullName }) }
}
$pageRuleFiles.Add(@{ Label = 'MediaStation.Checks.psm1'; Path = $modulePath })
$pageRuleUsed = @{}
$pageRuleProblems = @(foreach ($file in $pageRuleFiles) { Get-OwnPageFilterProblems -Ast ([System.Management.Automation.Language.Parser]::ParseFile($file.Path, [ref]$null, [ref]$null)) -Label $file.Label -Used $pageRuleUsed })
$pageRuleProblems += @(Get-PageExceptionProblems -Used $pageRuleUsed)
if ($pageRuleFiles.Count -lt 45) { $pageRuleProblems += "the rule read $($pageRuleFiles.Count) files, expected 45 or more" }
Report -Name 'own-page-filter' -Ok ($pageRuleProblems.Count -eq 0) -Detail ($pageRuleProblems -join '; ')
# The negative cases: the old filter put back into a check and into a helper file, short sources with each shape of a filter, and the exceptions.
$oldPageFilter = "function Get-OwnPages { param(`$Json) @((`$Json | ConvertFrom-Json) | Where-Object { `$_.type -eq 'page' -and -not ([string]`$_.url).StartsWith('devtools://') }) }`nfunction Get-PageWebSocket {"
$wrong = @(foreach ($pageRuleScript in 'check-browserhost-action.ps1', 'check-netflix-dpad/helpers.ps1') {
        Get-WiringRuleProblems -Script $pageRuleScript -Mutations @(@{ Name = "the old filter in $pageRuleScript"; Old = 'function Get-PageWebSocket {'; New = $oldPageFilter; Count = 1 }) -Rule { param($Ast) Get-OwnPageFilterProblems -Ast $Ast -Label $pageRuleScript }
    })
$shellMatch = "([string]`$_.url) -match ('^https?://' + [regex]::Escape(`$ShellHost) + '(/|`$)')"
$pageRuleProbes = @(
    @{ source = 'function F { $x | Where-Object type -eq page }'; expect = 1 },
    @{ source = 'function F { $x | where type -eq ''page'' }'; expect = 1 },
    @{ source = 'function F { @($x | Where-Object { ''page'' -ceq [string]$_.type }) }'; expect = 1 },
    @{ source = 'function F { $x | Where-Object { $_.type -in @(''page'') } }'; expect = 1 },
    @{ source = 'function F { $x | Where-Object { $_.type -match ''^page$'' } }'; expect = 1 },
    @{ source = 'foreach ($t in $x) { if ($t.type -ceq ''page'') { $t } }'; expect = 1 },
    @{ source = 'function Get-OtherPages { $x | Where-Object { $_.type -eq ''page'' } }'; label = 'MediaStation.Checks.psm1'; expect = 1 },
    @{ source = 'function Select-PageTargets { $x | Where-Object { [string]$_.type -ceq ''page'' } }'; label = 'MediaStation.Checks.psm1'; expect = 0 },
    @{ source = "function Get-ShellPage { `$x | Where-Object { `$_.type -eq 'page' -and $shellMatch } }"; label = 'check-update.ps1'; expect = 0 },
    @{ source = 'function Get-ShellPage { $x | Where-Object { $_.type -eq ''page'' } }'; label = 'check-update.ps1'; expect = 1 },
    @{ source = 'function Get-ShellPage { $x | Where-Object { $_.type -eq ''page'' -and $_.url -notmatch $ShellHost } }'; label = 'check-update.ps1'; expect = 1 },
    @{ source = "function Get-ShellPage { `$x | Where-Object { `$_.type -eq 'page' -and -not ($shellMatch) } }"; label = 'check-update.ps1'; expect = 1 },
    @{ source = "function Get-ShellPage { `$x | Where-Object { `$_.type -eq 'page' -or $shellMatch } }"; label = 'check-update.ps1'; expect = 1 },
    @{ source = "function Get-OtherPage { `$x | Where-Object { `$_.type -eq 'page' -and $shellMatch } }"; label = 'check-update.ps1'; expect = 1 },
    @{ source = '$x | Where-Object { $_.data.type -eq ''ShowShell'' }'; expect = 0 },
    @{ source = 'if ($x.type -eq ''native'' -and $y -eq ''page'') { }'; expect = 0 }
)
foreach ($probe in $pageRuleProbes) {
    $probeLabel = if ($probe.ContainsKey('label')) { $probe.label } else { 'check-probe.ps1' }
    $found = @(Get-OwnPageFilterProblems -Ast ([System.Management.Automation.Language.Parser]::ParseInput($probe.source, [ref]$null, [ref]$null)) -Label $probeLabel)
    if ($found.Count -ne $probe.expect) { $wrong += "$($probe.source) ($probeLabel): $($found.Count) problems, expected $($probe.expect)" }
}
$namedProblem = [string](@(Get-OwnPageFilterProblems -Ast ([System.Management.Automation.Language.Parser]::ParseInput("function F {`n`$x | Where-Object type -eq page`n}", [ref]$null, [ref]$null)) -Label 'check-probe.ps1')[0])
if (-not $namedProblem.StartsWith('check-probe.ps1:2 F ', [StringComparison]::Ordinal)) { $wrong += "the problem does not name the file, the line and the function: '$namedProblem'" }
if (@(Get-PageExceptionProblems -Used @{}).Count -ne 2) { $wrong += 'exceptions with no filter gave no 2 problems' }
if (@(Get-PageExceptionProblems -Used @{ 'check-update.ps1|Get-ShellPage' = 2; 'check-netflix-pause.ps1|Read-ShellTile' = 1 }).Count -ne 1) { $wrong += 'an exception with 2 filters gave no problem' }
Report -Name 'own-page-filter-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# Ticket 2.6, 3.21, 4.7: the run-gates.ps1 gate reads these two lines from the log of each run with -NoDesktop (a run without one of them is a FAIL there, and so is DEFERRED above 0).
if ($NoDesktop) {
    Write-Host ('NODESKTOP excluded={0}' -f $desktopCases.Count)
    Write-Host ('DEFERRED excluded={0}' -f $deferredEdgeCases.Count)
}
if ($failures -gt 0) { Write-Host "FAILED: $failures problem(s)"; exit 1 }
Write-Host 'All module cases passed.'
exit 0
