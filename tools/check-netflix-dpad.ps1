<#
.SYNOPSIS
    Story 7.7, 7.9, 7.10, 7.11, 7.12, 7.13, 7.14 and 7.20 check (AD-1, AD-6, AD-7, AD-8, AD-9): the ring stands on the remembered profile of the gate with no key and
    no click, arrows move the injected focus ring over the rows and cards of /browse on Netflix, scroll the carousel, stay inside
    an open modal, reach the header, the search field and the results of /search, raw keys do nothing, the idle cursor hides, the
    physical mouse still works, the ring stands on the main action of the error screens and of the login page, Back leaves each
    screen the way a TV remote does, on /watch OK pauses and resumes while the side arrows skip 10 s, and with -EpisodePrompts OK
    uses the skip and next-episode buttons of the player, live on this machine, on a copy of the Netflix profile.

.DESCRIPTION
    Windows PowerShell, no elevation. The published app is copied to %TEMP% and runs a throwaway web tile `netflix-dpad-check`
    (service netflix, Edge, cdpPort 9238) with its own profile `profiles\netflix-dpad-check`, a robocopy of `profiles\netflix`
    without caches. The copy and the install copy are deleted and the real `apps.json` is put back in `finally`. The harness
    stays off. While `foreground.lock` of the pause measurement names a live process the script waits.

    The check is strictly separate from the product: CDP connections with `Runtime.evaluate`, for the raw keys of steps 7
    and 8 only `Input.dispatchKeyEvent`, and for the probe only `Input.insertText`, `Page.navigate` and, at the end of step 17,
    `Network.clearBrowserCookies` on the copy; never `Runtime.enable`. In step 11g2 the probe delivers `osk` itself, because nothing in the product sends it before epic-osk. In step 14g the probe calls `__msBridge` the way a foreign page can, and in step 15 the probe alone
    uses `netflix...seek`, watches the player and clicks `watch-credits-seamless-button`. Keys of the remote are injected with `keybd_event`, using the
    codes of the user's `input.json`. The mouse is `SetCursorPos` and `mouse_event`. Outside step 2 a profile on the gate is picked
    by a click of this probe on the tile with the ring, or on the first one without a ring, in the copy only; the product never
    picks one, and only the remote's OK of step 2 picks a profile other than the first. The check starts no title except the one of a
    `progress-card`, which is already in the account's history, by address in steps 13d, 14 and 15, and in step 15 the episode of -IntroEpisodeId. It never clicks `add-to-my-list` or a rating; the
    detail modal plays its own preview while open. Titles, profile names, addresses, the typed
    letter and the identifier in the `data-uia` of a tile are not read into `measurements.jsonl`: the state strips that identifier
    and compares it on the page only, and the end of the run looks for a 26-character identifier in the evidence and in the app's
    log. The screenshots show the names, so they stay outside the repo.

      1. Start: OK on the tile, `pageHello {service: netflix, webdriver: false}`. A login form or the limit screen ends the run
         with code 2.
      2. Gate, when the start gives one; without it steps 2, 12a, the gate of 13e and the gate of 17 do not apply and the exit code is 2.
         First the document the start gave: 3 s with no key, the ring on the tile of the stored key or, without one, on tile 0, the
         same address, 0 tile clicks, 0 cards.
         Then the probe removes the key and opens /profiles, a new document. 3 s later, with no key: the ring on tile 0, the same address,
         0 tile clicks, 0 cards. Screenshot `ring-profile.png`. right along the tiles and left back, the edges stand, down and up
         stand, `add` and `manage` get no ring. right to tile 1. OK, at most 3 times 8 s apart: /browse. /profiles again: the key
         points to tile 1 and the ring stands on it. Screenshot `ring-profile-remembered.png`. `inject-power.ps1 -KeepRunning`:
         code 0, `cdpReconnected {trigger: renewSession}` after its marker, the ring on tile 1, 0 clicks. OK on the shell's tile
         comes back with the ring on tile 1, and OK gives /browse. A gate with fewer than 2 tiles is code 2.
      3. To /browse with cards: up to 8 clicks of the probe, 8 s apart; no cards after 60 s, or no row with a right button, is code 2.
         Recorder on the wrapper of `console.info` (no new global), `keydown` and tile click counters. No ring before a key.
      4. Rows: the first arrow sets the ring on the first row. down to the first row with a right button, up one, down back. Each
         step: one new `pageActionDelivered {key}`, the ring one row further, x close to the previous one, the same size and x of
         the row's cards. Screenshot `ring-row.png`.
      5. Carousel: 8 x right, each one card further in the DOM, the left button appears, on screen after 1200 ms. 8 x left back to
         the previous page, on screen after 1200 ms.
      6. Held right for at least 3 s: repeats match `pageActionDelivered`, one ring, on screen 1200 ms after the release, in the
         same row, further than the eighth card, `scrollWidth` unchanged, no move after 500 ms from the release. Meanwhile the RTT
         of `evaluate` is sampled every 100 ms over its own connection.
      7. Modal: OK, after 2 s the ring is on `play-button`. right over the actions up to `previewModal-closebtn`, left back, down
         into the content (`scrollY` changes, element on screen), up back; after every key one ring, in the modal. Screenshots
         `ring-modal.png`, `ring-modal-content.png`. With a `dropdown-toggle`: OK opens the season menu, down and up return to
         the toggle and OK closes it without a choice; opened again, down puts the ring on a `dropdown-menu-item` (screenshot
         `ring-season-item.png`), OK picks it, the menu is gone, the ring is on the toggle, no title starts. The probe's trusted
         `Escape` and `ArrowDown` change nothing, as do `scrollY`, `activeElement` and the address. right to
         `previewModal-closebtn` and OK close the modal: 1 s later the ring is
         on the clicked card, without another key. OK is pressed only on the toggle, a menu item and the close button.
      8. Raw keys on /browse: trusted `ArrowDown`, `Tab`, `Enter` leave `scrollY`, `activeElement` and the address unchanged and
         the page's `keydown` counter at 0, while a control `Shift` reaches it, which proves these keys arrive.
      9. Cursor: `GetCursorInfo.hCursor` is 0 after 4 s still, not 0 300 ms after a 5 px `mouse_event`, 0 again 4 s later.
     10. Mouse: with the cursor hidden `mouse_event` clicks the ringed card: within 8 s `jbv` and the modal. Screenshot `mouse.png`.
         The probe closes the modal.
     11. Header and search, each key with one ring. The page's `focusin` counter is asserted on the keys of a to d, of f up to the
         OK on a result, and of g. No header target or no card in `gallery` is code 2. Before each `Page.navigate` the page's
         `[MediaStation]` entries and `keydown` are read, because the new document resets the recorder.
         a. up until the ring is in the header, then left when the nearest target was the search icon, because the held right of
            step 6 can end on the last column. On a `nav-*` link, whole inside the sticky header. Screenshot `ring-header.png`.
            No `focusin`.
         b. right up to the search icon. Screenshot `ring-search-icon.png`. No `focusin`, the same `activeElement`.
         c. OK: within 1 s the field is visible with the ring and DOM focus, `focusin` +1. Screenshot `ring-search-field.png`.
         d. down: the field has no focus, the ring left the header. up back onto it: no `focusin`, no focus. OK: focus, `focusin` +1.
         e. Probe: `Input.insertText` of one letter. Within 8 s /search with cards in `gallery`, and `pageScreen` search.
         f. down to a card of `gallery`, the focus leaves the field on the way and the ring stops on the suggestions when the page
            has them. Along the line, a line down, back, a line up.
            Screenshot `ring-results.png`. OK: within 8 s the modal with the ring on `play-button`. right to
            `previewModal-closebtn` and OK: 1 s later the ring is on that card without a key, on /search, with no /watch.
         g. On the same /search: up until the ring is on the field, with no `focusin` and no field focus. OK: field focus, `focusin` +1.
        g2. On that field, with results: the last `pageTextFocus` has `active: true`, each entry only `appId` and `active`, each with its
            `pageTextFocusHandled {ignored: false}`, and the values alternate. The probe delivers `osk {active: true}` with the host's expression and an id of its own:
            `handled`. 1 s later no ring, the field keeps DOM focus, its computed `caret-color` and `box-shadow` are the token. Screenshot `osk-input-active.png`.
            `osk {active: false}`: `handled`, no field focus, the ring on the first card of `gallery`, a new `pageTextFocus {active: false}`. Screenshot
            `osk-closed-results.png`. The `focusin` counter does not move. No OSK window, remote or TV: those are epic-osk's.
         h. Probe: `Page.navigate` to /search with the same letter, a new document, the recorder installed again. 3 s after its first
            `pageScreen` the field has no focus and there is no ring; the first down sets the ring on the first card of
            `gallery`. Then back to /browse.
     12. Error screens, each a new document of the probe.
         a. /profiles: `pageScreen profiles` and the ring on tile 1 with no key. A key that matches no tile: the ring on tile 0; the
            probe then puts tile 1 back in the key, on the page.
         b. /watch/1: `pageScreen error`, the driver's reload of that address (story 7.18), a second `pageScreen error` in the new document, and there the ring on
            `button.color-primary` of `--buttons` with no key. Screenshot `ring-error.png`.
            Arrows leave it there. No OK here.
         c. An unknown address: `pageScreen error`, the same ring. OK: a new document from `/`, then /browse. A `limit` on either is code 2.
     13. Back, the code of `back` in input.json, each screen a new document of the probe.
         a. /browse, the ring, OK on the card: the modal. Back: one new `pageBackDelivered` and `pageBackResult {handled: true}`,
            no ring in the closing modal, `pageScreen browse` within 8 s, the ring on that card with no key, no `jbv` in the address,
            no new `appStateChanged`.
         b. /title/<jbv> of that card: `pageScreen title`. Back: `handled: true`, `pageScreen browse`.
         c. /search with the letter: `pageScreen search`. Back: `handled: true`, `pageScreen browse`, no new `pageHello`. Again with
            the ring walked up to the field and OK into it: after Back the field has no DOM focus and there is no ring.
         d. Only with `a[data-uia="progress-card"]`: /watch/<jbv> of that card, `pageScreen watch`, 3 s later Back: `handled: true`,
            a `pageScreen` other than `watch` within 8 s, no state change. Without the card a "not applicable" entry in the evidence,
            and the exit code stays. A document with `history.length` 1 is `npm test` only: the probe cannot open one in this tab.
         e. /browse, then /profiles when the start gave a gate, then an unknown address (`error`). Back: `handled: false`,
            `backResolved {outcome: notHandled}`, foreground>background, the shell on top, the same address, `keydown` 0. OK on the tile
            of the shell comes back, background>foreground. Screenshot `back-home.png`.
         f. Deadline on /browse: the page's thread is busy for 1500 ms and 100 ms later Back. foreground>background 450-1500 ms after
            the `action` entry of Back, the shell on top, one `backTimeout`. Within 5 s `pageBackResult` and `backResolved {outcome: staleAnswer}`, with
            no further `appStateChanged`. `backTimeout` is an allowed warning, exactly once in the run, and so is `pauseResolved {outcome: timeout}`,
            because the exit sends `pause` to the same busy page. OK on the tile comes back.
     14. Keys on /watch, only with `a[data-uia="progress-card"]`: /watch/<jbv> of that card, `pageScreen watch`. Not through OK on
         `play-button`, because the one run that did started its episode at 0 on the real account (evidence 20261101-000340). Without the
         card a "not applicable" entry in the evidence, the exit code stays, and `summary.watchKeysRan` and the verdict say so. The probe
         reads only `paused`, `t`, `readyState`, the rings and `keydown`, and the evidence gets numbers and booleans. The step ends
         within 10 s of where it started, so the position of the account can move by that much.
         A seek lands on the key frame at or before its target, and key frames can be almost 10 s apart, so a right skip is at most
         about 10 s and a left skip at least about 10 s, up to about 20 s.
         a. Within 30 s: `video`, `readyState` >= 3, `paused` false, `t` grows.
         b. OK: within 3 s `paused` true, `trustedKeyDispatched {key: Space}` +1, `keydown` +1. For 2 s `t` stands (0.5 s). Screenshot
            `watch-keys.png`.
         c. Paused, right: within 5 s from + 0.5 < `t` <= from + 10.5. left, from where the right landed: within 5 s
            from - 21 <= `t` <= from - 9.5. `paused` still true. up and down: `t` and `paused` unchanged, no new `trustedKeyDispatched`, 0 rings.
         d. OK: within 3 s `paused` false, `t` grows, through `video.play()`: no new `trustedKeyDispatched`, `keydown` unchanged.
         e. Playing, over the time passed: right 0 < over <= 11, left -21 <= over <= -9.
         f. right held for 1200 ms: N new `action` of right, `trustedKeyDispatched {key: ArrowRight}` = N, N >= 4, and at least 3 skips
            counted from the jumps of `t` over the time passed, a jump of more than 10 s counting for more. Then back: left while `t` > t0 + 10 and right while `t` < t0 - 10, t0 being
            the paused position of c, waiting for each seek, at most 12 presses, ending within 10 s of t0.
         g. The probe calls `__msBridge` with `trustedKey {key: Escape}`: `trustedKeyRejected` +1, `keydown` unchanged, no new
            `pageScreen`. `trustedKeyRejected` is an allowed warning, exactly once in the run.
         h. `keydown` equals the `trustedKeyDispatched` of this document. The probe zeroes it, because the player's keys are expected
            here and step 16 still checks silence, and /browse with cards leaves the player.
     15. Episode prompts, only with -EpisodePrompts, because the step seeks on the real account; without it a "not applicable" entry
         in the evidence and the exit code stays. With it, a part that cannot run has its reason in the evidence and in the verdict,
         and the exit code is 2. It needs a `progress-card` of a series: `control-episodes` or `control-next` in the player after the
         mouse moves, or `dropdown-toggle` on /title. A film, or no seek API of the player, does not apply. The evidence gets numbers,
         booleans and the `data-uia` of the buttons; the numbers of the episodes stay in variables, and -IntroEpisodeId comes only from
         the command line. Run it at most 3 times per implementation: each run moves the account's position by about 22 s.
         The check runs on the remembered tile of step 2, not necessarily the profile the id of -IntroEpisodeId came from, and that id on
         an episode with no history in the check's profile adds a continue-watching entry there.
         a. /watch/<jbv> of the card: the episode from the address and its start position t0.
         b. Intro, on -IntroEpisodeId or else on the card's episode: seek every 15 s up to 340 s, 2.2 s a step from the landing, up to
            a visible `player-skip-*`, with a sample of each step in the evidence. None: that part does not apply. Found: within 1 s one
            ring on it with no key and no click, its coordinates within 1 px before and after the ring. Screenshot
            `prompt-intro.png`. OK: `pageActionDelivered` +1, `trustedKeyDispatched` +0, `paused` unchanged, `t` grows over the time
            passed, the button goes. Within 1 s 0 rings. OK: `paused` true, `Space` +1. OK: `paused` false. Back to that episode's
            start and 22 s of play.
         c. Next episode, on the card's episode: the probe's capture on `window` stops only clicks on
            `[data-uia^="next-episode-seamless-button"]`, because otherwise the episode would change on the real account. Seek from
            d - 300 every 15 s up to the button; its countdown starts the next episode after 5-10 s, even after `video.pause()`, so from
            there the probe has 4 s. Within 2 s one ring on it with no key, its coordinates within 1 px before and after the ring.
            Screenshot `prompt-next.png`. OK: 1 caught click, `trustedKeyDispatched` +0, the same address. The probe clicks
            `watch-credits-seamless-button` in `finally`, and a timer on the page does it at 3.5 s whatever this script is doing.
            Within 1 s 0 rings. OK: `paused` true. OK: `paused` false.
         d. Back to t0 and 22 s of play: the same episode in the address and `t` within 30 s of t0, or FAIL saying that the account
            needs checking. When the next episode did start: back to the card's episode, t0, 22 s of play and a problem saying that
            the position of the next episode needs checking. Then /browse with cards.
         No physical remote and no TV here, and the next episode itself does not start: the whole-epic acceptance checks those.
     16. Home: foreground>background. No `[MediaStation]` page entry, `keydown` 0, `navigator.webdriver` false, no warn or error
         in the log except `appIconMissing`, that `backTimeout`, its `pauseResolved {outcome: timeout}` and that `trustedKeyRejected`.
     17. Restart on the same copy: the app closes, a second run starts the tile, the gate has the ring on the remembered tile with no
         key; a start that draws no gate gets /profiles, a new document of the probe, for the same check, and the verdict and `summary` say so. Then `Network.clearBrowserCookies` on the copy and /browse: after the deadline `pageScreen error` on the login page, the
         ring on `continue-button`, no click and no focus in a form field. Screenshot `ring-login.png`.

    Evidence (`measurements.jsonl`, screenshots) goes to `logs\netflix-dpad-evidence-<ts>`.

    Known red steps (story 7.26, DW-96): `$ExcludedSteps` below is the one list of steps whose problems are known and tracked
    elsewhere; empty since story 7.27, which fixed DW-94 (steps 5, 6 and 7 count again), and the comment above it says how to
    add an entry (`step`, `name`, `dw`) for a newly known red step. Each step header is an
    `Enter-Step`, and every problem belongs to the step that was current when it was raised; problems before step 1 (setup),
    in `finally` (cleanup) and after it (end, the final identifier search) belong to no step. An exclusion `13` also covers
    `13e`; `1` does not cover `13`. Live, a problem belongs only to an id passed to `Enter-Step` (today 1-17), so a sub-step
    exclusion needs its own `Enter-Step` at that sub-step and at the next one; otherwise it reports `did not run` and its
    problems count. A problem of an excluded step still goes to the evidence and the verdict, as
    `excluded <step> <name> (DW-n): <problem>`, but not into the exit code. An excluded step that ran with no problem is
    `excluded-passed <step> <name> (DW-n)`, one that never started is `excluded <step> <name> (DW-n): did not run`, and one in
    which the run stopped is `excluded ... : the run stopped in this step`. A `run aborted` always counts, also inside an
    excluded step. No verdict line claims an excluded step passed: the PASS line names them and leaves out their claims.
    The verdict is the pure `Get-DpadVerdict`, tested without Netflix by `tools/check-dpad-verdict.ps1`. `summary` in
    `measurements.jsonl` has `problems` (the counted ones, `[<step>] <problem>`) and `excluded` (`step`, `name`, `dw`,
    `result` excluded|excluded-passed|not-run, `problems`).

    Exit code: 0 = every step that is not excluded passed, and nothing outside the steps (setup, cleanup, end) failed.
    1 = FAIL: at least one counted problem. 2 = not applicable, with
    the reason: the run stopped as not applicable (login, `limit`, no page state), or else the start gave no gate or a part
    of step 15 could not run, each reason on its own line. Code 1 wins over 2. Before the run, a held `foreground.lock`
    or a missing build also ends with 2.

.PARAMETER BreakStep
    Test only: when the run enters this step id (for example 8), it raises the problem
    `deliberately broken assertion (-BreakStep <id>)` there, to prove that the exit code still turns 1. An id the run never
    enters (an abort before it, or a sub-step without its own `Enter-Step`) is a counted problem at the end, unless the run
    stopped as not applicable: then it is only a note and the run keeps its code 2. A step in
    `$ExcludedSteps` keeps its deliberate problem out of the exit code like any other of its problems.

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
    [ValidatePattern('(?-i)^(\d+[a-z]?\d*)?$')][string]$BreakStep = ''
)

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'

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
# More than the 7 cards of a measured page, so the ring crosses the edge once.
$CarouselSteps = 8
# Time for the carousel's animation to end, on top of its measured ~810 ms.
$SettleMs = 1200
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
# The one list of known red steps (DW-96): their problems go to the evidence and the verdict, not into the exit code.
# Empty since story 7.27: steps 5-7 were excluded for DW-94 (`right-settled`, `left-1/4/7`, held arrow, `modal-closed` on a
# short `progress-card` row), which 7.27 fixed in the focus engine, so every step counts again. To add an entry for a newly
# known red step, name its DW entry in the ledger and in the ticket's plan, and write
# `[ordered]@{ step = '<id of Enter-Step>'; name = '<short name>'; dw = 'DW-<n>' }` inside `@()`; remove it when the DW is done.
# A sub-step exclusion (`13e`) needs its own `Enter-Step` at that sub-step and at the next one; otherwise it reports
# `did not run` and its problems count, because live only the ids of `Enter-Step` (today 1-17) get problems.
# tools/check-dpad-verdict.ps1 reads this assignment from the AST and checks its shape.
$ExcludedSteps = @()
# Records { step, message, abort }: the step is the one current when the problem was raised (`Enter-Step`).
$problems = New-Object System.Collections.Generic.List[object]
$enteredSteps = New-Object System.Collections.Generic.List[string]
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
$script:notApplicable = ''
# The run goes on without a gate, so this reason gives code 2 only at the very end, and never hides a problem.
$script:noGate = ''
$runIds = New-Object System.Collections.Generic.List[int]
$injectPower = Join-Path $PSScriptRoot 'inject-power.ps1'

# Parts of step 15 that could not run: with -EpisodePrompts they give code 2 at the very end, and never hide a problem.
$promptGaps = New-Object System.Collections.Generic.List[string]

# Guard: this script only ever writes to its own copy of the profile.
if ((Split-Path -Leaf $profileDir) -ne 'netflix-dpad-check' -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT not applicable: $Reason"; exit 2 }

function Stop-NotApplicable {
    # Inside the run: `finally` still has to clean up, so this leaves through the catch.
    param([string]$Reason)
    $script:notApplicable = $Reason
    throw "not applicable: $Reason"
}

function Add-Jsonl {
    param([object]$Record)
    [System.IO.File]::AppendAllText($evidenceJsonl, ($Record | ConvertTo-Json -Compress -Depth 8) + "`n", $utf8)
}

function Note { param([string]$Message) Write-Host ('{0} {1}' -f [DateTimeOffset]::UtcNow.ToString('HH:mm:ss.fff'), $Message) }

function Test-StepCovered {
    # Pure. Exclusion `e` covers step id `i` when they are equal, or `i` starts with `e` and either `e` ends with a letter or
    # the next character of `i` is one: `13` covers `13e`, `11g` covers `11g2`, `1` does not cover `13`. Names such as
    # setup, cleanup and end are no step and never covered.
    param([string]$Id, [string]$Exclusion)
    $pattern = '^\d+[a-z]?\d*$'
    if ($Id -cnotmatch $pattern -or $Exclusion -cnotmatch $pattern) { return $false }
    if ($Id -ceq $Exclusion) { return $true }
    if (-not $Id.StartsWith($Exclusion, [StringComparison]::Ordinal)) { return $false }
    return ($Exclusion -cmatch '[a-z]$') -or ([string]$Id[$Exclusion.Length] -cmatch '^[a-z]$')
}

function Find-StepExclusion {
    # Pure: the first entry of `$Excluded` that covers `$Id`, or $null.
    param([string]$Id, [object[]]$Excluded = @())
    foreach ($entry in $Excluded) { if (Test-StepCovered -Id $Id -Exclusion ([string]$entry.step)) { return $entry } }
    return $null
}

function Get-DpadVerdict {
    # Pure: everything comes in as parameters, so tools/check-dpad-verdict.ps1 runs it without Netflix. `$Problems` are
    # records { step, message, abort }, `$Excluded` the entries of `$ExcludedSteps`, `$Entered` the ids of `Enter-Step`,
    # `$StoppedIn` the step where the run left through its catch ('' when it got to its end).
    param(
        [object[]]$Problems = @(),
        [object[]]$Excluded = @(),
        [string[]]$Entered = @(),
        [string]$StoppedIn = '',
        [string]$NotApplicable = '',
        [string]$NoGate = '',
        [string[]]$PromptGaps = @()
    )
    $counted = New-Object System.Collections.Generic.List[string]
    $stepProblems = @{}
    $stepAborted = @{}
    foreach ($entry in $Excluded) { $stepProblems[[string]$entry.step] = New-Object System.Collections.Generic.List[string]; $stepAborted[[string]$entry.step] = $false }
    foreach ($problem in $Problems) {
        $exclusion = Find-StepExclusion -Id ([string]$problem.step) -Excluded $Excluded
        if ($null -ne $exclusion) {
            $stepProblems[[string]$exclusion.step].Add([string]$problem.message)
            if ($problem.abort -eq $true) { $stepAborted[[string]$exclusion.step] = $true }
        }
        # A run aborted inside an excluded step still counts: the steps after it did not run.
        if ($null -eq $exclusion -or $problem.abort -eq $true) { $counted.Add(('[{0}] {1}' -f $problem.step, $problem.message)) }
    }

    $lines = New-Object System.Collections.Generic.List[string]
    $records = New-Object System.Collections.Generic.List[object]
    $labels = New-Object System.Collections.Generic.List[string]
    foreach ($entry in $Excluded) {
        $id = [string]$entry.step
        $label = '{0} {1} ({2})' -f $id, $entry.name, $entry.dw
        $labels.Add($label)
        $found = $stepProblems[$id]
        if ($StoppedIn.Length -gt 0 -and (Test-StepCovered -Id $StoppedIn -Exclusion $id) -and -not $stepAborted[$id]) { $found.Add('the run stopped in this step') }
        $ran = @($Entered | Where-Object { Test-StepCovered -Id $_ -Exclusion $id }).Count -gt 0
        if ($found.Count -gt 0) {
            $result = 'excluded'
            foreach ($message in $found) { $lines.Add(('excluded {0}: {1}' -f $label, $message)) }
        }
        elseif ($ran) { $result = 'excluded-passed'; $lines.Add(('excluded-passed {0}' -f $label)) }
        else { $result = 'not-run'; $lines.Add(('excluded {0}: did not run' -f $label)) }
        $records.Add([ordered]@{ step = $id; name = [string]$entry.name; dw = [string]$entry.dw; result = $result; problems = @($found) })
    }

    $gaps = @(@($NoGate) + @($PromptGaps) | Where-Object { $_.Length -gt 0 })
    $others = if ($Excluded.Count -gt 0) { 'the other steps that are not excluded passed' } else { 'the other steps passed' }
    if ($counted.Count -gt 0) { $code = 1; $status = 'FAIL'; $headline = 'VERDICT FAIL ({0} problems)' -f $counted.Count; $reasons = @(@($NotApplicable) + $gaps | Where-Object { $_.Length -gt 0 }) }
    elseif ($NotApplicable.Length -gt 0) { $code = 2; $status = 'not applicable'; $headline = 'VERDICT not applicable: {0}' -f $NotApplicable; $reasons = @() }
    elseif ($gaps.Count -gt 0) { $code = 2; $status = 'not applicable'; $headline = 'VERDICT not applicable: {0}' -f $others; $reasons = $gaps }
    else { $code = 0; $status = 'PASS'; $headline = 'VERDICT PASS'; $reasons = @() }

    # Through New-Object: Windows PowerShell 5.1 throws "argument types do not match" on `[pscustomobject]@{ x = @($list) }`.
    return New-Object PSObject -Property ([ordered]@{
        code = $code
        status = $status
        headline = $headline
        counted = [string[]]$counted.ToArray()
        reasons = [string[]]@($reasons)
        excludedLines = [string[]]$lines.ToArray()
        excluded = [object[]]$records.ToArray()
        excludedNames = ($labels -join ', ')
    })
}

function Get-PassClaims {
    # Pure: the texts of the PASS claims { step, text } to keep. A claim goes when its step is excluded or holds an excluded
    # sub-step, so no verdict line claims an excluded step passed.
    param([object[]]$Claims = @(), [object[]]$Excluded = @())
    $kept = New-Object System.Collections.Generic.List[string]
    foreach ($claim in $Claims) {
        $touched = $false
        foreach ($entry in $Excluded) {
            if ((Test-StepCovered -Id ([string]$claim.step) -Exclusion ([string]$entry.step)) -or (Test-StepCovered -Id ([string]$entry.step) -Exclusion ([string]$claim.step))) { $touched = $true }
        }
        if (-not $touched) { $kept.Add([string]$claim.text) }
    }
    return [string[]]$kept.ToArray()
}

function Add-ProblemRecord {
    param([string]$Message, [switch]$Abort)
    $problems.Add([pscustomobject]@{ step = [string]$script:currentStep; message = $Message; abort = [bool]$Abort })
}

function Problem {
    param([string]$Message)
    Add-ProblemRecord -Message $Message
    $exclusion = Find-StepExclusion -Id $script:currentStep -Excluded $ExcludedSteps
    if ($null -ne $exclusion) { Note ('  PROBLEM (excluded {0}, {1}): {2}' -f $exclusion.step, $exclusion.dw, $Message) }
    else { Note "  PROBLEM: $Message" }
}

function Enter-Step {
    # Every step header: the line it always printed, the step its problems belong to, and the record that it ran.
    param([string]$Id, [string]$Title)
    $script:currentStep = $Id
    $enteredSteps.Add($Id)
    Note "=== $Id. $Title ==="
    if ($BreakStep.Length -gt 0 -and $Id -ceq $BreakStep) {
        $script:breakStepEntered = $true
        Problem "deliberately broken assertion (-BreakStep $Id)"
    }
}

function Test-ExtendedKey { param([int]$Vk) return @(0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E) -contains $Vk }

function Send-KeyDown { param([byte]$Vk) $flags = if (Test-ExtendedKey -Vk $Vk) { 1 } else { 0 }; $native::keybd_event($Vk, 0, $flags, [UIntPtr]::Zero) }

function Send-KeyUp { param([byte]$Vk) $flags = if (Test-ExtendedKey -Vk $Vk) { 1 } else { 0 }; $native::keybd_event($Vk, 0, ($flags -bor 2), [UIntPtr]::Zero) }

function Send-Key {
    param([byte]$Vk)
    Send-KeyDown -Vk $Vk
    Start-Sleep -Milliseconds 60
    Send-KeyUp -Vk $Vk
}

function Set-Front {
    param([IntPtr]$Handle)
    if ($native::IsIconic($Handle)) { [void]$native::ShowWindow($Handle, $SW_RESTORE) }
    # No Alt tap when it is already on top: the tap would reach the page as a key.
    if ($native::GetForegroundWindow() -eq $Handle) { return }
    $native::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    $native::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    [void]$native::SetForegroundWindow($Handle)
}

function Wait-For {
    param([scriptblock]$Condition, [double]$Seconds)
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($Seconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 100
    }
    return [bool](& $Condition)
}

function Wait-ForegroundLock {
    # Free when the file is gone or names a dead pid (AGENTS.md); an unreadable file is a writer in progress.
    $deadline = [DateTimeOffset]::UtcNow.AddMinutes($LockWaitMinutes)
    $announced = $false
    while (Test-Path -LiteralPath $lockPath) {
        $record = $null
        try { $record = Get-Content -LiteralPath $lockPath -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop } catch { $record = $null }
        if ($null -ne $record -and $null -ne $record.pid -and $null -eq (Get-Process -Id ([int]$record.pid) -ErrorAction SilentlyContinue)) {
            Note ("foreground.lock names the dead pid {0}" -f $record.pid)
            return
        }
        if (-not $announced) { Note 'foreground.lock is held by the pause measurement; waiting'; $announced = $true }
        if ([DateTimeOffset]::UtcNow -ge $deadline) { Stop-CouldNotRun "foreground.lock still held after $LockWaitMinutes minutes" }
        Start-Sleep -Seconds 15
    }
}

function Get-RunEntries {
    # The run's start line is in the newest log file or, after a UTC midnight, in the one before it (DW-92): then the
    # entries are the older file from the start line on, followed by the whole newest file. At most 2 files are read,
    # because a check run never spans two midnights.
    param([int]$ProcessId, [string]$Msg = '')
    $files = @(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2)
    if ($files.Count -eq 0) { throw "no mediastation-*.jsonl in $LogsDir" }
    $lines = @()
    $startAt = -1
    for ($f = $files.Count - 1; $f -ge 0 -and $startAt -lt 0; $f--) {
        $stream = [System.IO.File]::Open($files[$f].FullName, 'Open', 'Read', 'ReadWrite')
        try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
        $fileLines = $text -split "`n"
        for ($i = $fileLines.Count - 1; $i -ge 0; $i--) {
            if ($fileLines[$i] -match '"msg":"start".*"pid":(\d+)' -and [int]$Matches[1] -eq $ProcessId) { $startAt = $i; break }
        }
        $lines = @($fileLines) + @($lines)
    }
    $entries = @()
    if ($startAt -ge 0) {
        for ($i = $startAt; $i -lt $lines.Count; $i++) {
            if ($i -gt $startAt -and $lines[$i] -match '"msg":"start".*"pid":(\d+)' -and [int]$Matches[1] -ne $ProcessId) { break }
            if ($lines[$i].Trim().Length -gt 0 -and ($Msg.Length -eq 0 -or $lines[$i].Contains('"msg":"' + $Msg + '"'))) {
                try { $entries += ($lines[$i] | ConvertFrom-Json) } catch { }
            }
        }
    }
    return $entries
}

function Get-Count {
    param($App, [string]$Msg)
    return @(Get-RunEntries -ProcessId $App.Id -Msg $Msg).Count
}

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Save-Evidence {
    param([string]$Stage, [IntPtr]$Window, [hashtable]$Extra = @{})
    $png = Join-Path $evidenceDir ('{0}.png' -f $Stage)
    try {
        Add-Type -AssemblyName System.Drawing -ErrorAction Stop
        $left = $native::GetSystemMetrics(76); $top = $native::GetSystemMetrics(77)
        $width = $native::GetSystemMetrics(78); $height = $native::GetSystemMetrics(79)
        $bitmap = New-Object System.Drawing.Bitmap($width, $height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($left, $top, 0, 0, [System.Drawing.Size]::new($width, $height))
        $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        $graphics.Dispose(); $bitmap.Dispose()
    } catch { Add-ProblemRecord -Message "${Stage}: screenshot failed: $($_.Exception.Message)"; $png = $null }
    $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; screenshot = $png; foreground = (Get-Foreground); iconic = $native::IsIconic($Window); visible = $native::IsWindowVisible($Window) }
    foreach ($key in $Extra.Keys) { $record[$key] = $Extra[$key] }
    Add-Jsonl -Record $record
}

function Get-BrowserProcesses {
    return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" | Where-Object { $_.CommandLine })
}

function Test-UsesProfile {
    # An exact directory: `profiles\netflix` must not match `profiles\netflix-dpad-check`.
    param([string]$CommandLine, [string]$Dir)
    return $CommandLine.Replace('"', '') -match ('(?i)--user-data-dir=' + [regex]::Escape($Dir) + '(\s|$)')
}

function Get-ProfileProcesses {
    return @(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $profileDir })
}

function Stop-Profile {
    foreach ($root in @(Get-ProfileProcesses | Where-Object { $_.CommandLine -notmatch '--type=' })) { & { $ErrorActionPreference = 'Continue'; & taskkill.exe /PID $root.ProcessId /T /F 2>&1 | Out-Null } }
    [void](Wait-For -Seconds 10 -Condition { (Get-ProfileProcesses).Count -eq 0 })
}

function Remove-TestProfile {
    Stop-Profile
    if (Test-Path -LiteralPath $profileDir) {
        [void](Wait-For -Seconds 15 -Condition { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $profileDir) })
        if (Test-Path -LiteralPath $profileDir) { throw "Could not delete $profileDir." }
    }
}

function Copy-Profile {
    $arguments = @($sourceProfile, $profileDir, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD') + $ExcludedProfileDirs + @('/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket')
    $null = & robocopy @arguments
    # Robocopy exit codes below 8 mean success.
    if ($LASTEXITCODE -ge 8) { throw "robocopy exit code $LASTEXITCODE" }
    $global:LASTEXITCODE = 0
}

function Start-Run {
    param([string]$Exe)
    # In script scope right away: after a throw below `finally` still has to stop the process, and the path sweep can miss it,
    # because GetTempPath can give an 8.3 path while Process.Path is long.
    $script:app = Start-Process -FilePath $Exe -PassThru
    $runIds.Add($script:app.Id)
    Note ("MediaStation pid {0}" -f $script:app.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $script:app.Id })
    if (-not (Wait-For -Seconds 30 -Condition { $script:app.Refresh(); $script:app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $script:app -Msg 'snapshotPublished') -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if ((Get-Count -App $script:app -Msg 'browserHostEnabled') -ne 1) { throw 'No browserHostEnabled entry: BrowserHost is not wired.' }
    if ((Get-Count -App $script:app -Msg 'devHarnessEnabled') -ne 0) { throw 'The dev harness is enabled.' }
}

function Get-ShellHandle {
    param($App)
    $shell = [IntPtr]$App.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }
    return $shell
}

function Get-PageWebSocket {
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { $json = $client.DownloadString("http://127.0.0.1:$CdpPort/json/list") } finally { $client.Dispose() }
    $pages = @(($json | ConvertFrom-Json) | Where-Object { $_.type -eq 'page' -and -not ([string]$_.url).StartsWith('devtools://') })
    if ($pages.Count -ne 1) { throw "expected one page target on port $CdpPort, found $($pages.Count)" }
    return [string]$pages[0].webSocketDebuggerUrl
}

function Open-CdpSocket {
    param([System.Threading.CancellationToken]$Token)
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    # GetResult on these tasks writes a VoidTaskResult to the pipeline, which would become part of the return value.
    [void]$socket.ConnectAsync([Uri](Get-PageWebSocket), $Token).GetAwaiter().GetResult()
    return $socket
}

function Invoke-OnSocket {
    # One Runtime.evaluate on an open connection; without Runtime.enable the reply with this id is the only message.
    param([System.Net.WebSockets.ClientWebSocket]$Socket, [System.Threading.CancellationToken]$Token, [int]$Id, [string]$Expression)
    $request = @{ id = $Id; method = 'Runtime.evaluate'; params = @{ expression = $Expression; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
    [void]$Socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $Token).GetAwaiter().GetResult()
    $buffer = New-Object byte[] 65536
    $text = New-Object System.Text.StringBuilder
    do {
        $received = $Socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $Token).GetAwaiter().GetResult()
        [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
    } while (-not $received.EndOfMessage)
    $reply = $text.ToString() | ConvertFrom-Json
    if ($null -eq $reply.result -or $null -ne $reply.result.exceptionDetails) { throw 'Runtime.evaluate failed' }
    return $reply.result.result.value
}

function Invoke-PageEvaluate {
    # One short-lived CDP connection and one Runtime.evaluate. A tool of this check, not the product's transport.
    param([string]$Expression)
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        return Invoke-OnSocket -Socket $socket -Token $cts.Token -Id 1 -Expression $Expression
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Send-TrustedKey {
    # A trusted key of the probe through its own CDP connection, the way a keyboard would reach the page; the product never does this.
    param([string]$Key, [int]$Vk, [string]$Text = '')
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        $id = 1
        foreach ($type in 'keyDown', 'keyUp') {
            $parameters = @{ type = $type; key = $Key; code = $Key; windowsVirtualKeyCode = $Vk; nativeVirtualKeyCode = $Vk }
            if ($type -eq 'keyDown' -and $Text.Length -gt 0) { $parameters.text = $Text }
            $request = @{ id = $id; method = 'Input.dispatchKeyEvent'; params = $parameters } | ConvertTo-Json -Compress -Depth 5
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
            [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
            $buffer = New-Object byte[] 65536
            $answer = New-Object System.Text.StringBuilder
            do {
                $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
                [void]$answer.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
            } while (-not $received.EndOfMessage)
            $reply = $answer.ToString() | ConvertFrom-Json
            if ($null -ne $reply.error) { throw "Input.dispatchKeyEvent failed: $($reply.error.message)" }
            $id++
        }
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Invoke-ProbeCommand {
    # One CDP command of the probe over its own connection: Input.insertText and Page.navigate. The product sends neither.
    param([string]$Method, [hashtable]$Parameters)
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = $null
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        $request = @{ id = 1; method = $Method; params = $Parameters } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $answer = New-Object System.Text.StringBuilder
        do {
            $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
            [void]$answer.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
        } while (-not $received.EndOfMessage)
        $reply = $answer.ToString() | ConvertFrom-Json
        # Only the method: the parameters hold the typed letter or an address.
        if ($null -ne $reply.error) { throw "$Method failed" }
    }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

# Facts of the screen; the same selectors and rules as tools/pause-measure.ps1 (Get-ScreenFromFacts). Only the verdict leaves this script.
$ScreenFactsExpression = @'
(function () {
  var path = location.pathname.replace(/^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i, '') || '/';
  var gate = ['[data-uia="profile-gate-screen"]', '[data-uia="profile-selector"]', '.profiles-gate-container', '[data-uia="profile-choices-page"]', '.list-profiles', '[data-uia="profile-link"]', 'button[data-uia^="profile-selector+tile-"]'].some(function (s) { return !!document.querySelector(s); });
  var err = '';
  var errs = document.querySelectorAll('.nfp-fatal-error-view, .error-page, [data-uia*="error"], [class*="ErrorView"]');
  for (var i = 0; i < errs.length && !err; i++) { err = (errs[i].innerText || '').trim().slice(0, 400); }
  return JSON.stringify({
    path: path,
    hasProfileGate: gate,
    profileButtons: document.querySelectorAll('button[data-uia^="profile-selector+tile-"]').length,
    limitText: err,
    hasError: err.length > 0,
    hasLoginForm: !!document.querySelector('input[name="userLoginId"], [data-uia="login-page-container"], [data-uia="header-login-link"]'),
    cards: document.querySelectorAll('a[data-uia$="-card"]').length
  });
})()
'@

function Get-Screen {
    param([object]$Facts)
    # Escapes, not letters: Windows PowerShell reads this BOM-less file in the ANSI code page, and the Polish words would not match.
    $limitPattern = '(?i)too many (people|devices|screens)|more (devices|screens)|in use on (too many|another)|zbyt wiel\w* (os|urz\u0105dz|ekran)|zbyt du\u017co (os|urz\u0105dz|ekran)|limit (ekran\w*|urz\u0105dze\u0144)'
    if ([string]$Facts.limitText -match $limitPattern) { return 'limit' }
    if ([string]$Facts.path -match '(?i)^/login' -or $Facts.hasLoginForm -eq $true) { return 'login' }
    if ($Facts.hasError -eq $true) { return 'error' }
    if ($Facts.hasProfileGate -eq $true) { return 'profiles' }
    if ([string]$Facts.path -match '(?i)^/browse') { return 'browse' }
    return 'other'
}

function Wait-Browse {
    # To /browse with cards: the gate gets the probe's clicks, because its first click right after it appears did nothing when measured.
    # On the tile with the ring, because the driver remembers every click of a tile.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
    $clicks = 0
    $nextClick = [DateTimeOffset]::UtcNow
    $last = 'unread'
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $facts = $null
        try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { $facts = $null }
        if ($null -eq $facts) { $last = 'unread'; Start-Sleep -Seconds 1; continue }
        $last = Get-Screen -Facts $facts
        if ($last -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
        if ($last -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
        if ($last -eq 'browse' -and $facts.cards -gt 0) { Note "browse with $($facts.cards) cards, after $clicks gate clicks"; return $clicks }
        if ($facts.profileButtons -gt 0 -and [DateTimeOffset]::UtcNow -ge $nextClick) {
            if ($clicks -ge $GateClicks) { Stop-NotApplicable "the profile gate is still showing after $GateClicks clicks" }
            try { [void](Invoke-PageEvaluate -Expression "(()=>{const t=[...document.querySelectorAll('$TileSelector')];const b=t.find((c)=>c.style.getPropertyValue('box-shadow')!=='')||t[0];if(b)b.click();return !!b;})()") }
            catch { $last = 'unread'; Start-Sleep -Seconds 1; continue }
            $clicks++
            Note "gate click $clicks"
            $nextClick = [DateTimeOffset]::UtcNow.AddSeconds($GateClickSeconds)
            # Time for the page after the click, on top of the waiting for it.
            $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
        }
        Start-Sleep -Seconds 1
    }
    Stop-NotApplicable "no cards within ${CardsSeconds}s (last screen: $last)"
}

function Stop-IfBlocked {
    # Code 2 when the page says why a step cannot go on; anything else is for the caller.
    $facts = $null
    try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { $facts = $null }
    if ($null -eq $facts) { return }
    $screen = Get-Screen -Facts $facts
    if ($screen -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
    if ($screen -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
}

function Wait-GateOrBrowse {
    # What the start of the tile gives, with no click: `gate` or `browse`. Code 2 for the login form, the limit screen and neither.
    $last = 'unread'
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($CardsSeconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $facts = $null
        try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json } catch { $facts = $null }
        if ($null -eq $facts) { $last = 'unread'; Start-Sleep -Seconds 1; continue }
        $last = Get-Screen -Facts $facts
        if ($last -eq 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
        if ($last -eq 'login') { Stop-NotApplicable 'no Netflix session in profiles\netflix: the copy shows the login page' }
        if ($facts.profileButtons -gt 0) { return 'gate' }
        if ($last -eq 'browse' -and $facts.cards -gt 0) { return 'browse' }
        Start-Sleep -Seconds 1
    }
    Stop-NotApplicable "no gate and no cards within ${CardsSeconds}s (last screen: $last)"
}

# The recorder lives on the wrapper of console.info, so the check adds no key to window. Alt is the check's own tap in Set-Front;
# Shift is the control key of the raw key step. Element references for comparing stay there too, so no title leaves the page.
function Install-Recorder {
    return Invoke-PageEvaluate -Expression "(()=>{const o=console.info;const f=function(...a){f.msEntries.push(a.join(' '));return o.apply(console,a);};f.msEntries=[];f.msKeydown=0;f.msControl=0;f.msFocusin=0;f.msRing=null;f.msMark=null;f.msPage=[];f.msTileClicks=0;console.info=f;window.addEventListener('keydown',(e)=>{if(e.key==='Shift')f.msControl++;else if(e.key!=='Alt')f.msKeydown++;},true);window.addEventListener('focusin',()=>{f.msFocusin++;},true);document.addEventListener('click',(e)=>{if(e.target&&e.target.closest&&e.target.closest('$TileSelector'))f.msTileClicks++;},true);return 'installed';})()"
}

function Get-PageFacts {
    return (Invoke-PageEvaluate -Expression "JSON.stringify({entries:(console.info.msEntries||[]).filter((e)=>String(e).startsWith('[MediaStation]')).length,keydown:console.info.msKeydown,control:console.info.msControl,visibility:document.visibilityState,webdriver:navigator.webdriver,recorder:Array.isArray(console.info.msEntries)})") | ConvertFrom-Json
}

# State of the ring: numbers and data-uia, no title and no identifier of a profile: `bare` cuts it off, and the key is compared on
# the page, so only an index leaves it. The token goes through a detached element, because the browser serializes
# the value itself. `rects` holds the visible cards of the row with the ring, or of the first row with cards when there is no ring.
# Indexes in the DOM shift when the carousel adds cards on both sides, so `fromLast` and `fromMark` are distances counted in the
# DOM of this moment, from the ring of the previous state and from the marked card.
$StateTemplate = @'
(() => {
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = [...document.querySelectorAll('[style*="box-shadow"]')].filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important');
  const foreign = [...document.querySelectorAll(CARD)].filter((c) => c.style.getPropertyValue('box-shadow') !== '' && !ringed.includes(c)).length;
  const visible = (row) => [...row.querySelectorAll(CARD)].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; });
  const rows = [...document.querySelectorAll(ROW)];
  const el = ringed[0] || null;
  const modal = document.querySelector('[data-uia="modal-motion-container-DETAIL_MODAL"]');
  const row = el ? el.closest(ROW) : rows.find((r) => visible(r).length > 0) || null;
  const list = row ? visible(row) : [];
  const all = row ? [...row.querySelectorAll(CARD)] : [];
  const at = el ? all.indexOf(el) : -1;
  const rec = console.info;
  const tiles = [...document.querySelectorAll('button[data-uia^="profile-selector+tile-"]')];
  const bare = (element) => { const value = element ? element.getAttribute('data-uia') : null; return value && value.startsWith('profile-selector+tile-') ? 'profile-selector+tile-' : value; };
  const key = localStorage.getItem('__KEY__');
  const active = document.activeElement;
  const distance = (from) => { const i = from ? all.indexOf(from) : -1; return at < 0 || i < 0 ? null : at - i; };
  const fromLast = distance(rec.msRing);
  const fromMark = distance(rec.msMark);
  const inMarkedPage = !!el && (rec.msPage || []).includes(el);
  const isMark = !!el && el === rec.msMark;
  const markConnected = !!rec.msMark && rec.msMark.isConnected;
  rec.msRing = el;
  const box = el ? el.getBoundingClientRect() : null;
  const side = (name) => { const b = row ? row.querySelector('[data-uia="carousel-hawkins-' + name + '-button"]') : null; return b ? b.getBoundingClientRect().width : null; };
  const nav = document.querySelector('[data-uia="navigation"]');
  const navBox = nav ? nav.getBoundingClientRect() : null;
  const field = document.querySelector('input[data-uia="navigation+actions+search+input"]');
  const icon = document.querySelector('[data-uia="navigation+actions+search+icon"]');
  const shown = (e) => !!e && getComputedStyle(e).visibility !== 'hidden';
  const gallery = [...document.querySelectorAll('[data-uia="gallery"] ' + CARD)];
  const lines = [];
  for (const card of gallery) {
    const top = card.getBoundingClientRect().top;
    const line = lines.find((l) => Math.abs(l.top - top) <= 8);
    if (line) line.cards.push(card); else lines.push({ top: top, cards: [card] });
  }
  lines.sort((a, b) => a.top - b.top);
  const lineIndex = el ? lines.findIndex((l) => l.cards.includes(el)) : -1;
  const hit = box ? document.elementFromPoint((box.left + box.right) / 2, (box.top + box.bottom) / 2) : null;
  return JSON.stringify({
    ringCount: ringed.length,
    foreignShadow: foreign,
    modal: !!modal,
    inModal: !!(el && modal && modal.contains(el)),
    uia: bare(el),
    tileIndex: el ? tiles.indexOf(el) : -1,
    tileCount: tiles.length,
    tileClicks: rec.msTileClicks === undefined ? null : rec.msTileClicks,
    keyStored: key !== null,
    keyIndex: tiles.findIndex((t) => t.getAttribute('data-uia') === key),
    activeUia: bare(active),
    activeInField: !!active && active.matches('input, textarea, select'),
    cards: document.querySelectorAll(CARD).length,
    primaryAction: !!el && el.matches('.error-page--content--buttons button.color-primary'),
    recorder: Array.isArray(rec.msEntries),
    jbv: new URLSearchParams(location.search).has('jbv'),
    watch: /\/watch(\/|$)/i.test(location.pathname),
    row: row ? row.getAttribute('data-uia') : null,
    rowIndex: row ? rows.indexOf(row) : -1,
    visible: list.length,
    index: el ? list.indexOf(el) : -1,
    fromLast: fromLast,
    fromMark: fromMark,
    isMark: isMark,
    markConnected: markConnected,
    inMarkedPage: inMarkedPage,
    leftWidth: side('left'),
    rightWidth: side('right'),
    middleX: box ? (box.left + box.right) / 2 : null,
    onScreen: !!box && box.width > 0 && box.left >= 0 && box.right <= innerWidth && box.bottom > 0 && box.top < innerHeight,
    scrollY: scrollY,
    scrollWidth: document.documentElement.scrollWidth,
    active: document.activeElement ? document.activeElement.localName : null,
    activeIsField: !!field && document.activeElement === field,
    focusin: rec.msFocusin,
    fieldVisible: shown(field),
    iconVisible: shown(icon),
    inNav: !!(el && nav && nav.contains(el)),
    ringInsideNav: !!(box && navBox && box.top - 8 >= navBox.top && box.bottom + 8 <= navBox.bottom && box.left - 8 >= 0 && box.right + 8 <= innerWidth),
    ringOnTop: !!(el && hit && (el === hit || el.contains(hit))),
    inSuggestions: !!el && el.matches('a[data-uia="search-suggestion-item-link"]'),
    suggestions: [...document.querySelectorAll('a[data-uia="search-suggestion-item-link"]')].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; }).length,
    inGallery: lineIndex >= 0,
    line: lineIndex,
    column: lineIndex < 0 ? -1 : lines[lineIndex].cards.indexOf(el),
    lineLength: lineIndex < 0 ? 0 : lines[lineIndex].cards.length,
    galleryCards: gallery.length,
    galleryLines: lines.length,
    onSearch: /^(\/[a-z]{2}(-[a-z]{2})?)?\/search(\/|$)/i.test(location.pathname),
    transform: el ? getComputedStyle(el).transform : null,
    radius: el ? getComputedStyle(el).borderRadius : null,
    rects: list.map((c) => { const b = c.getBoundingClientRect(); return { x: b.x, w: b.width, h: b.height }; })
  });
})()
'@

# Marks the ringed card and the visible cards of its row for later comparing, in the recorder only.
$MarkTemplate = @'
(() => {
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const el = [...document.querySelectorAll(CARD)].find((c) => c.style.getPropertyValue('box-shadow') === want) || null;
  const row = el ? el.closest(ROW) : null;
  console.info.msMark = el;
  console.info.msPage = row ? [...row.querySelectorAll(CARD)].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; }) : [];
  return !!el;
})()
'@

# Where the arrows go: the first row whose right button has a width.
$TargetRowExpression = @'
(() => {
  const rows = [...document.querySelectorAll('[data-uia^="carousel-row-section"]')];
  const index = rows.findIndex((r) => { const b = r.querySelector('[data-uia="carousel-hawkins-right-button"]'); return !!b && b.getBoundingClientRect().width > 0; });
  return JSON.stringify({ index: index, row: index < 0 ? null : rows[index].getAttribute('data-uia'), rows: rows.length });
})()
'@

# Size and x of the visible cards of one row, ring or no ring.
$RowRectsTemplate = @'
(() => {
  const row = document.querySelector('[data-uia="__ROW__"]');
  if (!row) return '[]';
  const list = [...row.querySelectorAll('a[data-uia$="-card"]')].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; });
  return JSON.stringify(list.map((c) => { const b = c.getBoundingClientRect(); return { x: b.x, w: b.width, h: b.height }; }));
})()
'@

# The expected order of the modal's actions, read from the DOM, because a title can lack the rating or the list button.
$ActionsExpression = @'
(() => {
  const modal = document.querySelector('[data-uia="modal-motion-container-DETAIL_MODAL"]');
  if (!modal) return '[]';
  const actions = [...modal.querySelectorAll('[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]')];
  return JSON.stringify(actions.filter((a) => { const b = a.getBoundingClientRect(); return !a.closest('[data-uia="titleCard--container"]') && b.width > 0 && b.left >= 0 && b.right <= innerWidth; }).map((a) => a.getAttribute('data-uia')));
})()
'@

$HasToggleExpression = "!!document.querySelector('[data-uia=""modal-motion-container-DETAIL_MODAL""] [data-uia=""dropdown-toggle""]')"
$MenuFactsExpression = "JSON.stringify({expanded:!!document.querySelector('[data-uia=""dropdown-toggle""][aria-expanded=""true""]'),items:document.querySelectorAll('ul[data-uia=""dropdown-menu""] li[data-uia=""dropdown-menu-item""]').length})"

$HeaderFactsExpression = "JSON.stringify({links:document.querySelectorAll('[data-uia=""navigation""] a[data-uia^=""nav-""]').length,icon:!!document.querySelector('[data-uia=""navigation+actions+search+icon""]'),field:!!document.querySelector('input[data-uia=""navigation+actions+search+input""]')})"
# Built on the page, so the address stays out of this script's output.
$SearchUrlExpression = "location.origin+'/search?q=$ProbeLetter'"
$BrowseUrlExpression = "location.origin+'/browse'"

$CloseModalExpression = "(()=>{const b=document.querySelector('[data-uia=""previewModal-closebtn""]');if(b)b.click();return !!b;})()"

# Raw keys compare the very same active element and address on the page; only the verdict leaves it.
$PageSnapshotExpression = "(()=>{console.info.msActive=document.activeElement;console.info.msHref=location.href;return scrollY;})()"
$PageSnapshotSameExpression = "JSON.stringify({scrollY:scrollY,sameActive:document.activeElement===console.info.msActive,sameHref:location.href===console.info.msHref})"

# The middle of the ringed card, or of the first visible card of the first row that has one, in CSS pixels.
$MouseTargetTemplate = @'
(() => {
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const inX = (c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth && b.top >= 0 && b.bottom <= innerHeight; };
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = [...document.querySelectorAll(CARD)].find((c) => c.style.getPropertyValue('box-shadow') === want);
  let card = ringed && inX(ringed) ? ringed : null;
  if (!card) { for (const row of document.querySelectorAll(ROW)) { card = [...row.querySelectorAll(CARD)].find(inX) || null; if (card) break; } }
  if (!card) return 'null';
  const b = card.getBoundingClientRect();
  return JSON.stringify({ x: (b.left + b.right) / 2, y: (b.top + b.bottom) / 2, dpr: devicePixelRatio });
})()
'@

function Get-State { return (Invoke-PageEvaluate -Expression $StateExpression) | ConvertFrom-Json }

# Step 11g2: only the computed style of the field, no value.
$FieldStyleExpression = "(()=>{const f=document.querySelector('input[data-uia=`"navigation+actions+search+input`"]');if(!f)return 'null';const c=getComputedStyle(f);return JSON.stringify({caret:c.caretColor,shadow:c.boxShadow,outline:c.outlineStyle});})()"

function Send-PageOsk {
    # Step 11g2: the host's expression (AD-7), because nothing in the product sends `osk` before epic-osk. The literal is the envelope's text as a JS string.
    param([string]$Id, [bool]$Active)
    $text = '{{"v":1,"type":"osk","id":"{0}","payload":{{"active":{1}}}}}' -f $Id, $Active.ToString().ToLowerInvariant()
    $literal = $text | ConvertTo-Json -Compress
    return Invoke-PageEvaluate -Expression "(()=>{const d={json:$literal,result:null};window.dispatchEvent(new CustomEvent('__msDeliver',{detail:d}));return d.result;})()"
}

function Assert-TextFocusEntries {
    # All the facts of this run so far: the last one has this value, each only `appId` and `active`, each paired with a handled entry that was not ignored, and the values alternate.
    param($App, [bool]$Active, [string]$Step)
    $arrived = Wait-For -Seconds 5 -Condition {
        $facts = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocus')
        $facts.Count -gt 0 -and $facts[-1].data.active -eq $Active -and @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocusHandled').Count -eq $facts.Count
    }
    $facts = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocus')
    $handled = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageTextFocusHandled')
    Note ("{0}: pageTextFocus x{1} [{2}], handled x{3}, ignored {4}" -f $Step, $facts.Count, (($facts | ForEach-Object { $_.data.active }) -join ', '), $handled.Count, @($handled | Where-Object { $_.data.ignored -eq $true }).Count)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; facts = @($facts | ForEach-Object { $_.data.active }); handled = @($handled | ForEach-Object { [ordered]@{ active = $_.data.active; ignored = $_.data.ignored } }) })
    if (-not $arrived) { Problem "${Step}: within 5 s no pageTextFocus {active: $Active} with its pageTextFocusHandled"; return }
    for ($i = 0; $i -lt $facts.Count; $i++) {
        $keys = (@($facts[$i].data.PSObject.Properties.Name) | Sort-Object) -join ','
        if ($keys -cne 'active,appId') { Problem "${Step}: pageTextFocus $i has the keys $keys" }
        $handledKeys = (@($handled[$i].data.PSObject.Properties.Name) | Sort-Object) -join ','
        if ($handledKeys -cne 'active,appId,ignored') { Problem "${Step}: pageTextFocusHandled $i has the keys $handledKeys" }
        if ($handled[$i].data.active -ne $facts[$i].data.active) { Problem "${Step}: pageTextFocusHandled $i has another value than its fact" }
        if ($handled[$i].data.ignored -ne $false) { Problem "${Step}: pageTextFocusHandled $i was ignored in the foreground" }
        if ($i -gt 0 -and $facts[$i].data.active -eq $facts[$i - 1].data.active) { Problem "${Step}: pageTextFocus $i repeats the value of the one before" }
    }
}

# The player for step 14: numbers and booleans only, so no title leaves the page.
$WatchProbeTemplate = @'
(() => {
  const video = document.querySelector('video');
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const rings = [...document.querySelectorAll('[style*="box-shadow"]')].filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important').length;
  return JSON.stringify({ paused: video ? video.paused : null, t: video ? video.currentTime : null, readyState: video ? video.readyState : null, rings: rings, keydown: console.info.msKeydown });
})()
'@

# Step 15, on the page, because a key press, a log read and a screenshot of this script can take a large part of the 4 s of the
# next-episode button. The state lives on the wrapper of console.info, so the check adds no key to window, and it holds numbers,
# booleans and the data-uia of the buttons. It uses the product's rule for visible, so it sees the moment the product can. `before`
# is the last box with no ring, also of the button still hidden: a tick of the product can come between two ticks of this one.
# `clicks` counts every click on the group, so an automatic click shows up. Only with __GUARDED__ true: the capture stops the click,
# and the timer ends the button at 3.5 s through the credits or, without them, with a seek back to __SEEK_MS__.
$PromptWatchTemplate = @'
(() => {
  const f = console.info;
  if (f.msPromptTimer) clearInterval(f.msPromptTimer);
  const selector = '__SELECTOR__';
  const guarded = __GUARDED__;
  const deadlineMs = 3500;
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = (e) => e.style.getPropertyValue('box-shadow') === want && e.style.getPropertyPriority('box-shadow') === 'important';
  const box = (e) => { const r = e.getBoundingClientRect(); return { x: r.left, y: r.top, w: r.width, h: r.height }; };
  const shown = (e) => { const r = e.getBoundingClientRect(); return r.width > 0 && r.left >= 0 && r.right <= innerWidth && getComputedStyle(e).visibility !== 'hidden'; };
  const buttons = () => { const view = document.querySelector('[data-uia="watch-video"]'); return view ? [...view.querySelectorAll(selector)] : []; };
  const s = { seenAt: null, uia: null, ringAt: null, ringMs: null, before: null, after: null, clicks: 0, intercepted: 0, interceptedUia: null, creditsAt: null, creditsMs: null, creditsAuto: false, seekAuto: false };
  f.msPrompt = s;
  let since = null;
  let lastCredits = -1000;
  f.msCredits = (auto) => {
    const now = performance.now();
    if (now - lastCredits < 1000) return true;
    const credits = document.querySelector('[data-uia="watch-credits-seamless-button"]');
    if (!credits) return false;
    lastCredits = now;
    if (s.creditsAt === null) { s.creditsAt = now; s.creditsMs = s.seenAt === null ? null : now - s.seenAt; s.creditsAuto = !!auto; }
    credits.click();
    return true;
  };
  const seekBack = () => {
    const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = v.getAllPlayerSessionIds();
    v.getVideoPlayerBySessionId(ids.find((i) => i.indexOf('watch') === 0) || ids[0]).seek(__SEEK_MS__);
  };
  f.msPromptTimer = setInterval(() => {
    const all = buttons();
    const button = all.find(shown);
    const now = performance.now();
    if (!button) {
      since = null;
      if (s.ringAt === null && all[0] && all[0].getBoundingClientRect().width > 0) s.before = box(all[0]);
      return;
    }
    if (since === null) since = now;
    if (s.seenAt === null) { s.seenAt = now; s.uia = button.getAttribute('data-uia'); }
    if (s.ringAt === null) {
      if (ringed(button)) { s.ringAt = now; s.ringMs = now - s.seenAt; s.after = box(button); } else s.before = box(button);
    }
    if (guarded && now - since >= deadlineMs && !f.msCredits(true)) {
      try { seekBack(); s.seekAuto = true; since = now; } catch (e) { s.seekAuto = false; }
    }
  }, 40);
  f.msPromptNow = () => {
    const rings = [...document.querySelectorAll('[style*="box-shadow"]')].filter(ringed);
    return { now: performance.now(), visible: buttons().some(shown), inDom: buttons().length, rings: rings.length, ringUia: rings.length === 1 ? rings[0].getAttribute('data-uia') : null };
  };
  if (!f.msPromptClicks) {
    f.msPromptClicks = (e) => {
      const hit = e.target && e.target.closest ? e.target.closest(f.msPromptSelector) : null;
      if (!hit) return;
      f.msPrompt.clicks++;
      if (!f.msPromptGuarded) return;
      e.preventDefault();
      e.stopImmediatePropagation();
      f.msPrompt.intercepted++;
      f.msPrompt.interceptedUia = hit.getAttribute('data-uia');
    };
    window.addEventListener('click', f.msPromptClicks, true);
  }
  f.msPromptSelector = selector;
  f.msPromptGuarded = guarded;
  return true;
})()
'@
$PromptStateExpression = 'JSON.stringify(console.info.msPrompt?Object.assign({},console.info.msPrompt,console.info.msPromptNow()):null)'
$SeriesControlsExpression = @'
[...document.querySelectorAll('[data-uia="control-episodes"], [data-uia="control-next"]')].some((e) => { const r = e.getBoundingClientRect(); return r.width > 0 && getComputedStyle(e).visibility !== 'hidden'; })
'@
$PlayerApiExpression = @'
(() => { try { const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer; return v.getAllPlayerSessionIds().length > 0; } catch (e) { return false; } })()
'@
# The probe's own, never the product's: the undocumented player API, as in tools/pause-measure.ps1, in milliseconds.
$PlayerSeekTemplate = @'
(() => { try { const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer; const ids = v.getAllPlayerSessionIds(); v.getVideoPlayerBySessionId(ids.find((i) => i.indexOf('watch') === 0) || ids[0]).seek(__MS__); return true; } catch (e) { return false; } })()
'@
$EpisodeNumberExpression = "(location.pathname.match(/\/watch\/(\d+)/)||[])[1]||''"
$VideoDurationExpression = "(()=>{const v=document.querySelector('video');return v?v.duration:null;})()"
$ProgressCardJbvExpression = "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"

# The ringed card's jbv, apart from the state, because the state goes to the evidence and this number names a title: compare only.
$RingedJbvTemplate = @'
(() => {
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const el = [...document.querySelectorAll('a[data-uia$="-card"]')].find((c) => c.style.getPropertyValue('box-shadow') === want);
  return el ? new URL(el.href).searchParams.get('jbv') : null;
})()
'@
$OpenedJbvExpression = "new URLSearchParams(location.search).get('jbv')"

function Test-SameRects {
    # Size and horizontal position of the row's cards; y moves with scrollIntoView, on purpose.
    param([object[]]$Before, [object[]]$After)
    if (@($Before).Count -ne @($After).Count) { return $false }
    for ($i = 0; $i -lt @($Before).Count; $i++) {
        foreach ($name in 'x', 'w', 'h') { if ([math]::Abs([double]$Before[$i].$name - [double]$After[$i].$name) -gt 0.5) { return $false } }
    }
    return $true
}

function Press-Arrow {
    # One press: one new pageActionDelivered with the key; returns the state after it.
    param($App, [string]$Key)
    $before = Get-Count -App $App -Msg 'pageActionDelivered'
    Note "injected $Key"
    Send-Key -Vk $vks[$Key]
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageActionDelivered') -gt $before })) { Problem "${Key}: no pageActionDelivered within 5 s" }
    Start-Sleep -Milliseconds 300
    $new = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageActionDelivered' | Select-Object -Skip $before)
    if ($new.Count -ne 1 -or $new[0].data.key -ne $Key) { Problem "${Key}: pageActionDelivered x$($new.Count), keys [$(($new | ForEach-Object { $_.data.key }) -join ', ')]" }
    return Get-State
}

function Assert-Ring {
    # One ring, the token untouched and, on a card, no transform and a radius.
    param([object]$State, [string]$Step)
    Note ("{0}: rings {1}, {2}, index {3}/{4}, row {5}, fromLast {6}, scrollY {7}, on screen {8}" -f $Step, $State.ringCount, $State.uia, $State.index, $State.visible, $State.rowIndex, $State.fromLast, $State.scrollY, $State.onScreen)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; state = $State })
    if ($State.ringCount -ne 1) { Problem "${Step}: $($State.ringCount) elements with the ring, expected 1" }
    if ($State.foreignShadow -ne 0) { Problem "${Step}: $($State.foreignShadow) cards with another inline box-shadow" }
    if ([string]::IsNullOrEmpty($State.radius) -or $State.radius -eq '0px') { Problem "${Step}: radius is '$($State.radius)'" }
    if ([string]$State.uia -like '*-card' -and $State.transform -ne 'none') { Problem "${Step}: transform is $($State.transform)" }
}

function Assert-OneDelivered {
    # After a press that does not go through Press-Arrow: exactly one new pageActionDelivered with this key.
    param($App, [string]$Key, [int]$Before, [string]$Step)
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageActionDelivered') -gt $Before })) { Problem "${Step}: no pageActionDelivered within 5 s" }
    $new = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageActionDelivered' | Select-Object -Skip $Before)
    if ($new.Count -ne 1 -or $new[0].data.key -ne $Key) { Problem "${Step}: pageActionDelivered x$($new.Count)" }
}

function Assert-Focusin {
    param([object]$State, [int]$Expected, [string]$Step)
    if ($State.focusin -ne $Expected) { Problem "${Step}: page focusin count is $($State.focusin), expected $Expected" }
}

function Assert-PageSilent {
    # A new document resets the recorder, so its counters are read before each one.
    param([string]$Step)
    $facts = Get-PageFacts
    if ($facts.entries -ne 0) { Problem "${Step}: console.info got [MediaStation] x$($facts.entries)" }
    if ($facts.keydown -ne 0) { Problem "${Step}: the page saw keydown x$($facts.keydown)" }
}

function Wait-NewDocument {
    # Page.navigate has answered: waits for a document without the recorder and installs it there.
    param([string]$Step)
    $fresh = Wait-For -Seconds 20 -Condition { try { (Get-PageFacts).recorder -eq $false } catch { $false } }
    if (-not $fresh) { throw "${Step}: no new document within 20 s" }
    [void](Install-Recorder)
}

function Confirm-Recorder {
    # A redirect can replace the document right after the recorder went in.
    if ((Get-PageFacts).recorder -ne $true) { [void](Install-Recorder) }
}

function Open-Address {
    # A new document through the probe. The page's silence is read first, because it resets the recorder; without a recorder the
    # new document could not be told from the old one. The address is built on the page, so it stays out of this script's output.
    param([string]$Path, [string]$Step)
    if ((Get-PageFacts).recorder -eq $true) { Assert-PageSilent -Step "before-$Step" } else { [void](Install-Recorder) }
    Note "probe: new document, $Step"
    Invoke-ProbeCommand -Method 'Page.navigate' -Parameters @{ url = (Invoke-PageEvaluate -Expression "location.origin+'$Path'") }
    Wait-NewDocument -Step $Step
}

function Get-ScreensSince {
    param($App, [int]$Before)
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'pageScreen' | Select-Object -Skip $Before | ForEach-Object { [string]$_.data.name })
}

function Wait-PageScreen {
    # A `limit` can show up on any page of this account, and then the step does not apply.
    param($App, [int]$Before, [string]$Name, [string]$Step, [double]$Seconds = $ScreenSeconds)
    $seen = Wait-For -Seconds $Seconds -Condition { $names = @(Get-ScreensSince -App $App -Before $Before); ($names -ccontains $Name) -or ($names -ccontains 'limit') }
    $names = @(Get-ScreensSince -App $App -Before $Before)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-screens"; screens = $names })
    if ($names -ccontains 'limit' -and $Name -cne 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
    if (-not $seen) { throw "${Step}: no pageScreen $Name within $Seconds s" }
}

function Wait-GateTiles {
    # The gate with tiles and the recorder in place.
    param([string]$Step)
    $found = Wait-For -Seconds 20 -Condition { try { Confirm-Recorder; (Get-State).tileCount -gt 0 } catch { $false } }
    if ($found) { return }
    Stop-IfBlocked
    throw "${Step}: no tiles of the gate within 20 s"
}

function Open-Gate {
    # A new document with the gate; returns the state 3 s later, which no key and no click may have changed.
    param([string]$Step)
    Open-Address -Path '/profiles' -Step $Step
    Wait-GateTiles -Step $Step
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    Start-Sleep -Seconds 3
    return Get-State
}

function Assert-GateRing {
    # The one ring on this tile, with no click of a tile in this document.
    param([object]$State, [int]$Index, [string]$Step)
    Assert-Ring -State $State -Step $Step
    if ($State.tileIndex -ne $Index) { Problem "${Step}: the ring is on tile $($State.tileIndex) of $($State.tileCount), on $($State.uia), expected tile $Index" }
    if ($State.tileClicks -ne 0) { Problem "${Step}: $($State.tileClicks) tile clicks, expected 0" }
}

function Invoke-GateOk {
    # OK on the ringed tile, again when a click did nothing. True once /browse has cards.
    param($App, [int]$Index, [string]$Step)
    $browseWithCards = {
        try { $facts = (Invoke-PageEvaluate -Expression $ScreenFactsExpression) | ConvertFrom-Json; (Get-Screen -Facts $facts) -eq 'browse' -and $facts.cards -gt 0 } catch { $false }
    }
    for ($try = 1; $try -le $GateOkTries; $try++) {
        $state = $null
        try { $state = Get-State } catch { $state = $null }
        # The last OK did pick, and only the cards are slower than the wait for them: another OK has nothing to press.
        if ($try -gt 1 -and ($null -eq $state -or $state.tileCount -eq 0)) {
            $picked = Wait-For -Seconds $CardsSeconds -Condition $browseWithCards
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; try = $try; gateGone = $true; picked = $picked })
            if (-not $picked) { Stop-IfBlocked }
            return $picked
        }
        if ($state.tileIndex -ne $Index) { throw "${Step}: the ring is on tile $($state.tileIndex), expected $Index, so OK is not pressed" }
        $deliveredBefore = Get-Count -App $App -Msg 'pageActionDelivered'
        Note "injected ok on tile $Index, try $try"
        Send-Key -Vk $vks['ok']
        Assert-OneDelivered -App $App -Key 'ok' -Before $deliveredBefore -Step $Step
        $picked = Wait-For -Seconds $GateOkSeconds -Condition $browseWithCards
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; try = $try; picked = $picked })
        if ($picked) { return $true }
    }
    Stop-IfBlocked
    return $false
}

function Assert-NoProfileId {
    # Only where it was found: the match itself must not reach the output either.
    param([string]$Text, [string]$Where)
    if ($Text -cmatch $ProfileIdPattern) { Problem "${Where}: a 26-character identifier" }
}

function Get-RowRects {
    param([string]$Row)
    # Through a variable: Windows PowerShell's ConvertFrom-Json puts a JSON array in the pipeline as one object.
    $rects = (Invoke-PageEvaluate -Expression $RowRectsTemplate.Replace('__ROW__', $Row)) | ConvertFrom-Json
    return $rects
}

function Step-Row {
    # One press of up or down from the row $From, whose cards must keep their size and x; returns the state after it.
    param($App, [string]$Key, [object]$From, [string]$Step)
    $rowIndexes = (Invoke-PageEvaluate -Expression "JSON.stringify([...document.querySelectorAll('[data-uia^=""carousel-row-section""]')].map((r)=>r.getAttribute('data-uia')))") | ConvertFrom-Json
    $delta = if ($Key -eq 'down') { 1 } else { -1 }
    $nextRow = [string]$rowIndexes[$From.rowIndex + $delta]
    $before = Get-RowRects -Row $nextRow
    $state = Press-Arrow -App $App -Key $Key
    Assert-Ring -State $state -Step $Step
    if ($state.rowIndex -ne ($From.rowIndex + $delta)) { Problem "${Step}: ring in row $($state.rowIndex), expected $($From.rowIndex + $delta)" }
    if ($null -ne $state.middleX -and [math]::Abs([double]$state.middleX - [double]$From.middleX) -gt $RowStepToleranceX) { Problem "${Step}: x moved from $($From.middleX) to $($state.middleX)" }
    if (-not (Test-SameRects -Before $before -After $state.rects)) { Problem "${Step}: the size or x of the row's cards changed" }
    if ($state.onScreen -ne $true) { Problem "${Step}: the ring is not on the screen" }
    return $state
}

function Get-CursorHandle {
    $info = New-Object 'NetflixDpad.Native+CURSORINFO'
    $info.cbSize = [System.Runtime.InteropServices.Marshal]::SizeOf($info)
    if (-not $native::GetCursorInfo([ref]$info)) { throw 'GetCursorInfo failed' }
    return $info.hCursor.ToInt64()
}

function Get-KeyCode {
    # The code of $Kind in input.json: the keyboard entry ("*") first, because keybd_event has no remote device.
    param([string]$Kind)
    foreach ($device in @($inputConfig.devices | Sort-Object { if ($_.signature -eq '*') { 0 } else { 1 } })) {
        foreach ($property in $device.keys.PSObject.Properties) {
            if ($property.Value -eq $Kind) { return [byte][Convert]::ToInt32($property.Name, 16) }
        }
    }
    return $null
}

function Get-Percentile {
    param([double[]]$Values, [double]$Share)
    if ($Values.Count -eq 0) { return $null }
    $sorted = @($Values | Sort-Object)
    return [math]::Round($sorted[[math]::Min($sorted.Count - 1, [int][math]::Floor($Share * $sorted.Count))], 2)
}

function Get-StateChanges {
    # This app's `appStateChanged` entries after a mark, as `from>to`.
    param($App, [int]$Before)
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'appStateChanged' | Select-Object -Skip $Before | Where-Object { $_.data.appId -eq $AppId } | ForEach-Object { ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() })
}

function Press-Back {
    # One press of Back: exactly one new delivery and one new answer of the page, with this `handled`.
    param($App, [bool]$Handled, [string]$Step)
    $deliveredBefore = Get-Count -App $App -Msg 'pageBackDelivered'
    $resultsBefore = Get-Count -App $App -Msg 'pageBackResult'
    Note "injected back, $Step"
    Send-Key -Vk $vks['back']
    $answered = Wait-For -Seconds 5 -Condition { (Get-Count -App $App -Msg 'pageBackResult') -gt $resultsBefore -and (Get-Count -App $App -Msg 'pageBackDelivered') -gt $deliveredBefore }
    if (-not $answered) { Problem "${Step}: no pageBackResult and pageBackDelivered within 5 s" }
    $results = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageBackResult' | Select-Object -Skip $resultsBefore)
    $delivered = @(Get-RunEntries -ProcessId $App.Id -Msg 'pageBackDelivered' | Select-Object -Skip $deliveredBefore)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-back"; results = @($results | ForEach-Object { $_.data.handled }); delivered = $delivered.Count })
    if ($delivered.Count -ne 1) { Problem "${Step}: pageBackDelivered x$($delivered.Count)" }
    if ($results.Count -ne 1 -or $results[0].data.handled -ne $Handled) { Problem "${Step}: pageBackResult x$($results.Count), handled [$(($results | ForEach-Object { $_.data.handled }) -join ', ')], expected $Handled" }
}

function Assert-BackStayed {
    # The tile stays `foreground` through a Back the page handled.
    param($App, [int]$ChangesMark, [string]$Step)
    $changes = @(Get-StateChanges -App $App -Before $ChangesMark)
    if ($changes.Count -ne 0) { Problem "${Step}: appStateChanged [$($changes -join ', ')], expected none" }
}

function Wait-AppFront {
    param([IntPtr]$Window, [string]$Step)
    Set-Front -Handle $Window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Window.ToInt64() })) { throw "${Step}: the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
}

function Open-BrowseWithCards {
    # /browse with cards, the recorder in place and the window in front: a new document of the probe.
    param([IntPtr]$Window, [string]$Step)
    Open-Address -Path '/browse' -Step $Step
    [void](Wait-Browse)
    if (-not (Wait-For -Seconds 15 -Condition { try { Confirm-Recorder; (Get-State).visible -gt 0 } catch { $false } })) { throw "${Step}: no card inside the screen within 15 s" }
    Wait-AppFront -Window $Window -Step $Step
}

function Assert-BackHome {
    # A Back on a `root` screen: out to the shell, with the address and the page's silence unchanged.
    param($App, [IntPtr]$Shell, [int]$ChangesMark, [int]$ResolvedMark, [string]$Step)
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-StateChanges -App $App -Before $ChangesMark) -contains 'foreground>background' })) { Problem "${Step}: no appStateChanged foreground>background within 5 s" }
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Shell.ToInt64() })) { Problem "${Step}: the shell is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    $resolved = @(Get-RunEntries -ProcessId $App.Id -Msg 'backResolved' | Select-Object -Skip $ResolvedMark)
    if ($resolved.Count -ne 1 -or $resolved[0].data.outcome -cne 'notHandled') { Problem "${Step}: backResolved x$($resolved.Count), outcome [$(($resolved | ForEach-Object { $_.data.outcome }) -join ', ')], expected notHandled" }
    $same = (Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; sameHref = $same.sameHref; foreground = (Get-Foreground); resolved = $resolved.Count })
    if ($same.sameHref -ne $true) { Problem "${Step}: the address changed" }
    Assert-PageSilent -Step $Step
}

function Resume-FromShell {
    # OK on the tile of the shell brings the same document back.
    param($App, [IntPtr]$Shell, [IntPtr]$Window, [string]$Step)
    $changesMark = Get-Count -App $App -Msg 'appStateChanged'
    Set-Front -Handle $Shell
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $Shell.ToInt64() })) { throw "${Step}: the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    Note "injected OK on the tile of the shell, $Step"
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 15 -Condition { @(Get-StateChanges -App $App -Before $changesMark) -contains 'background>foreground' })) { throw "${Step}: OK on the tile of the shell did not bring Netflix back within 15 s" }
    Wait-AppFront -Window $Window -Step $Step
}

function Get-WatchProbe { return (Invoke-PageEvaluate -Expression $WatchProbeExpression) | ConvertFrom-Json }

function Test-Near {
    param([double]$Value, [double]$Target, [double]$Tolerance)
    return [math]::Abs($Value - $Target) -le $Tolerance
}

function Test-TimeGrows {
    # `t` moves on the player's own clock, which a seek can stall for a moment.
    param([double]$From, [double]$Seconds = 5)
    return Wait-For -Seconds $Seconds -Condition { [double](Get-WatchProbe).t -gt ($From + 0.2) }
}

function Get-DispatchedOf {
    # This run's `trustedKeyDispatched` of one key.
    param($App, [string]$Key)
    return @(Get-RunEntries -ProcessId $App.Id -Msg 'trustedKeyDispatched' | Where-Object { $_.data.key -ceq $Key }).Count
}

function Press-WatchKey {
    # One press on /watch: one new delivery and, with $Trusted, one new `trustedKeyDispatched` of that key; without it none.
    param($App, [string]$Key, [string]$Trusted = '', [string]$Step)
    $deliveredBefore = Get-Count -App $App -Msg 'pageActionDelivered'
    $dispatchedBefore = Get-Count -App $App -Msg 'trustedKeyDispatched'
    Note "injected $Key, $Step"
    Send-Key -Vk $vks[$Key]
    Assert-OneDelivered -App $App -Key $Key -Before $deliveredBefore -Step $Step
    if ($Trusted.Length -gt 0) { [void](Wait-For -Seconds 3 -Condition { (Get-Count -App $App -Msg 'trustedKeyDispatched') -gt $dispatchedBefore }) }
    else { Start-Sleep -Milliseconds 500 }
    $new = @(Get-RunEntries -ProcessId $App.Id -Msg 'trustedKeyDispatched' | Select-Object -Skip $dispatchedBefore)
    $expected = if ($Trusted.Length -gt 0) { 1 } else { 0 }
    if ($new.Count -ne $expected -or ($expected -eq 1 -and $new[0].data.key -cne $Trusted)) { Problem "${Step}: trustedKeyDispatched x$($new.Count), keys [$(($new | ForEach-Object { $_.data.key }) -join ', ')], expected $expected of '$Trusted'" }
}

function Get-PromptState { return (Invoke-PageEvaluate -Expression $PromptStateExpression) | ConvertFrom-Json }

function Install-PromptWatch {
    # A second call on the same document replaces the first: the capture stays one listener.
    param([string]$Selector, [bool]$Guarded, [double]$SeekBack)
    $guard = if ($Guarded) { 'true' } else { 'false' }
    [void](Invoke-PageEvaluate -Expression $PromptWatchExpression.Replace('__SELECTOR__', $Selector).Replace('__GUARDED__', $guard).Replace('__SEEK_MS__', [string][long]($SeekBack * 1000)))
}

function Invoke-PlayerSeek {
    param([double]$Seconds)
    return (Invoke-PageEvaluate -Expression $PlayerSeekTemplate.Replace('__MS__', [string][long]($Seconds * 1000))) -eq $true
}

function Get-EpisodeNumber { return [string](Invoke-PageEvaluate -Expression $EpisodeNumberExpression) }

function Clear-PageKeydown {
    # The player's keys are expected on this document, and Open-Address reads its silence.
    [void](Invoke-PageEvaluate -Expression 'if(Array.isArray(console.info.msEntries))console.info.msKeydown=0;true')
}

function Open-PromptEpisode {
    # A new document on /watch, playing, with the window in front; returns its probe. The address stays out of every output.
    param($App, [IntPtr]$Window, [string]$Path, [string]$Step)
    Clear-PageKeydown
    $screensBefore = Get-Count -App $App -Msg 'pageScreen'
    Open-Address -Path $Path -Step $Step
    Wait-PageScreen -App $App -Before $screensBefore -Name 'watch' -Step $Step
    Confirm-Recorder
    Wait-AppFront -Window $Window -Step $Step
    $playing = Wait-For -Seconds 30 -Condition { try { Confirm-Recorder; $probe = Get-WatchProbe; $probe.readyState -ge 3 -and $probe.paused -eq $false } catch { $false } }
    $probe = Get-WatchProbe
    if (-not $playing) {
        Stop-IfBlocked
        throw "${Step}: not playing within 30 s: readyState $($probe.readyState), paused $($probe.paused)"
    }
    if (-not (Test-TimeGrows -From ([double]$probe.t) -Seconds 10)) {
        Stop-IfBlocked
        throw "${Step}: t stands at $($probe.t)"
    }
    return Get-WatchProbe
}

function Test-SeriesControls {
    # The player's controls show after the mouse moves; `control-episodes` and `control-next` exist only on a series.
    param([IntPtr]$Window)
    $rect = New-Object 'NetflixDpad.Native+RECT'
    if (-not $native::GetWindowRect($Window, [ref]$rect)) { throw 'prompts: GetWindowRect failed' }
    [void]$native::SetCursorPos([int](($rect.Left + $rect.Right) / 2), [int](($rect.Top + $rect.Bottom) / 2))
    $found = Wait-For -Seconds 4 -Condition {
        $native::mouse_event($MOUSEEVENTF_MOVE, 5, 0, 0, [UIntPtr]::Zero)
        (Invoke-PageEvaluate -Expression $SeriesControlsExpression) -eq $true
    }
    [void]$native::SetCursorPos($rect.Left + 2, $rect.Top + 2)
    return $found
}

function Wait-PromptSeen {
    # One step of a scan: the watch on the page reports the button. Without its state the document changed under the scan.
    param([double]$Seconds, [string]$Step)
    $seen = Wait-For -Seconds $Seconds -Condition { $null -ne (Get-PromptState).seenAt }
    if ($null -eq (Get-PromptState)) { throw "${Step}: the document changed during the scan" }
    return $seen
}

function Restore-EpisodePosition {
    # Back to the start position and 22 s of play, so the account keeps it. Runs in `finally`, so a failure here is a problem and not a throw.
    param($App, [IntPtr]$Window, [string]$Episode, [double]$Start, [string]$Step)
    try {
        if ((Get-EpisodeNumber) -cne $Episode) {
            Problem "${Step}: another episode started, so the position of the next episode on the account needs checking"
            [void](Open-PromptEpisode -App $App -Window $Window -Path "/watch/$Episode" -Step "$Step-reopen")
        }
        if (-not (Invoke-PlayerSeek -Seconds $Start)) { Problem "${Step}: the seek back failed, so the position on the account needs checking"; return }
        if (-not (Wait-For -Seconds 10 -Condition { Test-Near -Value ([double](Get-WatchProbe).t) -Target $Start -Tolerance 15 })) { Problem "${Step}: t is $((Get-WatchProbe).t) after the seek to $Start, so the position on the account needs checking" }
        if ((Get-WatchProbe).paused -eq $true) { Send-Key -Vk $vks['ok']; [void](Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $false }) }
        Start-Sleep -Seconds $ReturnPlaySeconds
        $probe = Get-WatchProbe
        $offset = [math]::Round([double]$probe.t - $Start, 2)
        $same = (Get-EpisodeNumber) -ceq $Episode
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Step; start = $Start; probe = $probe; offset = $offset; sameEpisode = $same })
        Note ("{0}: {1} s from the start after {2} s of play, same episode {3}" -f $Step, $offset, $ReturnPlaySeconds, $same)
        if (-not $same) { Problem "${Step}: the address is another episode, so the account needs checking" }
        if ([math]::Abs($offset) -gt $ReturnToleranceSeconds) { Problem "${Step}: $offset s from the start, expected within $ReturnToleranceSeconds, so the account needs checking" }
        if ($probe.paused -ne $false) { Problem "${Step}: paused after the way back, so the position on the account needs checking" }
    }
    catch { Problem "${Step}: the way back failed, so the account needs checking: $($_.Exception.Message)" }
}

function Assert-PromptBox {
    # The ring must not move the player: `scrollIntoView` of the ring once moved all of it by 45 px (evidence 20261101-011545).
    param([object]$State, [string]$Step)
    if ($null -eq $State.before -or $null -eq $State.after) { Problem "${Step}: no coordinates of the button before and after the ring"; return }
    foreach ($name in 'x', 'y', 'w', 'h') {
        if (-not (Test-Near -Value ([double]$State.before.$name) -Target ([double]$State.after.$name) -Tolerance 1)) { Problem "${Step}: $name of the button went from $($State.before.$name) to $($State.after.$name) with the ring" }
    }
}

function Assert-PromptEnd {
    # After OK used the button: 0 rings within 1 s, then OK pauses through `Space` and resumes through `video.play()`.
    param($App, [string]$Step)
    if (-not (Wait-For -Seconds 1 -Condition { (Get-WatchProbe).rings -eq 0 })) { Problem "${Step}: $((Get-WatchProbe).rings) rings 1 s after the button went" }
    $keydownBefore = (Get-WatchProbe).keydown
    Press-WatchKey -App $App -Key 'ok' -Trusted 'Space' -Step "$Step-pause"
    if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $true })) { Problem "${Step}: paused is not true within 3 s of OK" }
    Press-WatchKey -App $App -Key 'ok' -Step "$Step-resume"
    if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $false })) { Problem "${Step}: paused is not false within 3 s of OK" }
    $probe = Get-WatchProbe
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-end"; keydownBefore = $keydownBefore; probe = $probe })
    if ($probe.keydown -ne ($keydownBefore + 1)) { Problem "${Step}: keydown went from $keydownBefore to $($probe.keydown), expected +1" }
    if ($probe.rings -ne 0) { Problem "${Step}: $($probe.rings) rings after OK" }
}

function Assert-Levels {
    # The level and name only: `data` can hold an address, and problems go to measurements.jsonl. The full entry is in the app log.
    param([object[]]$Entries)
    foreach ($entry in @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("unexpected log {0}: {1}" -f $entry.level, $entry.msg)
    }
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "page\drivers\$Service\manifest.json"))) { Stop-CouldNotRun "the publish has no manifest of the $Service driver" }
if (-not (Test-Path -LiteralPath $appsPath)) { Stop-CouldNotRun "$appsPath does not exist" }
if (-not (Test-Path -LiteralPath $inputPath)) { Stop-CouldNotRun "$inputPath does not exist" }
if (-not (Test-Path -LiteralPath $focusSource)) { Stop-CouldNotRun "$focusSource does not exist" }
$ringMatch = [regex]::Match((Get-Content -LiteralPath $focusSource -Raw -Encoding UTF8), "FOCUS_RING = '([^']+)'")
if (-not $ringMatch.Success) { Stop-CouldNotRun "no FOCUS_RING in $focusSource" }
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
$WatchProbeExpression = $WatchProbeTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
$PromptWatchExpression = $PromptWatchTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
# The wait can be long, so the checks of what it may overwrite come after it.
Wait-ForegroundLock
if (-not (Test-Path -LiteralPath $sourceProfile)) { Stop-CouldNotRun "no profile to copy: $sourceProfile" }
if (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Stop-CouldNotRun "$sourceProfile is in use; close its browser and retry" }
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" }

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

    # 1. Start.
    Enter-Step -Id '1' -Title 'start'
    Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
    Start-Sleep -Seconds 2
    $shell = Get-ShellHandle -App $app
    Set-Front -Handle $shell
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'no appWindowAttached within 30s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { Stop-NotApplicable "no pageHello within ${HelloSeconds}s: the page state is unreadable" }
    if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { Stop-NotApplicable 'no cdpConnected within 15s: the page state is unreadable' }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)

    # 2. Gate. Before any click of the probe, which would count as the last profile.
    Enter-Step -Id '2' -Title 'gate'
    $startScreen = Wait-GateOrBrowse
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'start-screen'; screen = $startScreen })
    $gateRan = $startScreen -eq 'gate'
    if (-not $gateRan) {
        $script:noGate = 'the start gave no profile gate, so the steps of the gate did not run'
        Note $script:noGate
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'gate'; notApplicable = $script:noGate })
    }
    else {
        Set-Front -Handle $window
        if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Start-Sleep -Milliseconds 800

        # The document the tile really gave, before the probe touches anything. The source profile can hold a key from real use.
        Wait-GateTiles -Step 'gate-start'
        if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'gate-start: no ring within 5 s of the tiles' }
        [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
        Start-Sleep -Seconds 3
        $state = Get-State
        Assert-GateRing -State $state -Index ([math]::Max([int]$state.keyIndex, 0)) -Step 'gate-start'
        if ($state.cards -ne 0) { Problem "gate-start: $($state.cards) cards under the gate" }
        if (((Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json).sameHref -ne $true) { Problem 'gate-start: the address changed with no key' }

        # No key, on a page that has never seen it.
        Note 'probe: the key is removed'
        [void](Invoke-PageEvaluate -Expression "localStorage.removeItem('$LastProfileKey');true")
        $state = Open-Gate -Step 'gate-first'
        Assert-GateRing -State $state -Index 0 -Step 'gate-first'
        if ($state.keyStored -eq $true) { Problem 'gate-first: the key is back, with no click' }
        if ($state.cards -ne 0) { Problem "gate-first: $($state.cards) cards under the gate" }
        if (((Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json).sameHref -ne $true) { Problem 'gate-first: the address changed with no key' }
        Save-Evidence -Stage 'ring-profile' -Window $window
        $tileCount = [int]$state.tileCount
        if ($tileCount -lt 2) { Stop-NotApplicable "the gate has $tileCount tile, so there is no other profile to pick" }

        # Along the tiles, and the edges stand: `add` is the next button in this line.
        for ($i = 1; $i -le $tileCount; $i++) {
            $state = Press-Arrow -App $app -Key 'right'
            Assert-GateRing -State $state -Index ([math]::Min($i, $tileCount - 1)) -Step ('gate-right-{0}' -f $i)
        }
        for ($i = $tileCount - 2; $i -ge -1; $i--) {
            $state = Press-Arrow -App $app -Key 'left'
            Assert-GateRing -State $state -Index ([math]::Max($i, 0)) -Step ('gate-left-{0}' -f $i)
        }
        # `manage` is the next button under this line.
        foreach ($key in 'down', 'up') {
            $state = Press-Arrow -App $app -Key $key
            Assert-GateRing -State $state -Index 0 -Step "gate-$key"
        }
        $state = Press-Arrow -App $app -Key 'right'
        Assert-GateRing -State $state -Index 1 -Step 'gate-second'

        if (-not (Invoke-GateOk -App $app -Index 1 -Step 'gate-ok')) { throw "gate-ok: no /browse with cards after $GateOkTries x OK" }

        # Back on the gate: only this document has the tiles the key can be compared with.
        $state = Open-Gate -Step 'gate-remembered'
        Assert-GateRing -State $state -Index 1 -Step 'gate-remembered'
        if ($state.keyIndex -ne 1) { Problem "gate-remembered: the key points to tile $($state.keyIndex), expected 1" }
        Save-Evidence -Stage 'ring-profile-remembered' -Window $window

        # A synthetic wake with the gate on the screen.
        $changesMark = Get-Count -App $app -Msg 'appStateChanged'
        Note 'inject-power -KeepRunning'
        $injected = & powershell -NoProfile -ExecutionPolicy Bypass -File $injectPower -KeepRunning
        $injectExit = $LASTEXITCODE
        $global:LASTEXITCODE = 0
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'inject-power'; exit = $injectExit })
        if ($injectExit -ne 0) { Problem ("inject-power: exit code {0}: {1}" -f $injectExit, (@($injected | Where-Object { ([string]$_).StartsWith('FAIL') }) -join '; ')) }
        $reconnected = Wait-For -Seconds 15 -Condition {
            $run = @(Get-RunEntries -ProcessId $app.Id)
            $marker = 0..($run.Count - 1) | Where-Object { $run[$_].msg -ceq 'powerSignalInjected' } | Select-Object -First 1
            $null -ne $marker -and @($run | Select-Object -Skip $marker | Where-Object { $_.msg -ceq 'cdpReconnected' -and $_.data.trigger -ceq 'renewSession' }).Count -ge 1
        }
        if (-not $reconnected) { Problem 'wake: no cdpReconnected {trigger: renewSession} after the marker' }
        $state = Get-State
        Assert-GateRing -State $state -Index 1 -Step 'gate-woken'

        # The wake went to the shell; its tile brings the same document back.
        if (@(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -lt 1) { Problem 'wake: no appStateChanged foreground>background' }
        $changesMark = Get-Count -App $app -Msg 'appStateChanged'
        Set-Front -Handle $shell
        if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Start-Sleep -Milliseconds 800
        Note 'injected OK on the tile of the shell'
        Send-Key -Vk $vks['ok']
        if (-not (Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'background>foreground' }).Count -ge 1 })) { throw 'wake: OK on the tile of the shell did not bring Netflix back within 15 s' }
        Set-Front -Handle $window
        if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Start-Sleep -Milliseconds 800
        $state = Get-State
        Assert-GateRing -State $state -Index 1 -Step 'gate-back'
        if (-not (Invoke-GateOk -App $app -Index 1 -Step 'gate-back-ok')) { throw "gate-back-ok: no /browse with cards after $GateOkTries x OK" }
    }

    # 3. To /browse, the recorder and the baseline.
    Enter-Step -Id '3' -Title 'browse and recorder'
    $gateClicksUsed = Wait-Browse
    # The gate's click can bring a new document; hello is read after it.
    $hello = Get-RunEntries -ProcessId $app.Id -Msg 'pageHello' | Select-Object -Last 1
    if ($hello.data.service -ne $Service) { Problem "pageHello.service is $($hello.data.service)" }
    if ($hello.data.webdriver -ne $false) { Problem 'pageHello.webdriver is not false' }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse'; gateClicks = $gateClicksUsed; pageHello = $hello.data })

    if (-not (Wait-For -Seconds 15 -Condition { try { (Get-State).visible -gt 0 } catch { $false } })) { Stop-NotApplicable 'no card inside the screen, or the page state unreadable, within 15 s' }
    # A pick of a profile can keep the document, and then the counters so far are read before they start again.
    if ((Get-PageFacts).recorder -eq $true) { Assert-PageSilent -Step 'after-gate' }
    [void](Install-Recorder)
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    $facts = Get-PageFacts
    if ($facts.visibility -ne 'visible') { Problem "visibilityState is $($facts.visibility), expected visible" }
    if ($facts.recorder -ne $true) { Problem 'the recorder is not on console.info' }
    $baseline = Get-State
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'baseline'; state = $baseline })
    if ($baseline.ringCount -ne 0) { Problem "a ring before any key: $($baseline.ringCount)" }
    $target = (Invoke-PageEvaluate -Expression $TargetRowExpression) | ConvertFrom-Json
    Note ("target row {0} of {1}: {2}" -f $target.index, $target.rows, $target.row)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'target-row'; target = $target })
    if ($target.index -lt 0) { Stop-NotApplicable 'no row with a right button of a width above 0' }

    # 4. Rows.
    Enter-Step -Id '4' -Title 'rows'
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step 'enter'
    if ($state.rowIndex -ne $baseline.rowIndex -or $state.index -ne 0) { Problem "enter: the first arrow set the ring on row $($state.rowIndex), index $($state.index), expected row $($baseline.rowIndex), index 0" }
    $guard = 0
    while ($state.rowIndex -lt $target.index -and $guard -lt 20) {
        $state = Step-Row -App $app -Key 'down' -From $state -Step ('down-to-target-{0}' -f $guard)
        $guard++
    }
    if ($state.rowIndex -ne $target.index) { throw "the ring did not reach the target row: row $($state.rowIndex), expected $($target.index)" }
    # From the first row there is no up, so the walk goes the other way.
    $away = if ($target.index -gt 0) { 'up' } else { 'down' }
    $back = if ($away -eq 'up') { 'down' } else { 'up' }
    $state = Step-Row -App $app -Key $away -From $state -Step 'row-away'
    $state = Step-Row -App $app -Key $back -From $state -Step 'row-back'
    if ($state.rowIndex -ne $target.index) { Problem "row-back: ring in row $($state.rowIndex), expected $($target.index)" }
    Save-Evidence -Stage 'ring-row' -Window $window

    # 5. Carousel.
    Enter-Step -Id '5' -Title 'carousel'
    if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { Problem 'mark: no card with the ring to mark' }
    $state = Get-State
    for ($i = 1; $i -le $CarouselSteps; $i++) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-Ring -State $state -Step ('right-{0}' -f $i)
        if ($state.rowIndex -ne $target.index) { Problem "right-${i}: ring in row $($state.rowIndex), expected $($target.index)" }
        if ($state.fromLast -ne 1) { Problem "right-${i}: the ring moved $($state.fromLast) cards in the DOM, expected 1" }
    }
    Start-Sleep -Milliseconds $SettleMs
    $state = Get-State
    Assert-Ring -State $state -Step 'right-settled'
    if ($state.onScreen -ne $true) { Problem "right-settled: the ring is not on the screen $SettleMs ms after the last key" }
    if ($state.fromLast -ne 0) { Problem "right-settled: the ring moved by itself, $($state.fromLast) cards" }
    if (-not ([double]$state.leftWidth -gt 0)) { Problem "right-settled: the left button has width $($state.leftWidth) after the carousel moved" }
    if ($state.inMarkedPage -eq $true) { Problem 'right-settled: the ring is still on the first page of the row' }
    for ($i = 1; $i -le $CarouselSteps; $i++) {
        $state = Press-Arrow -App $app -Key 'left'
        Assert-Ring -State $state -Step ('left-{0}' -f $i)
        if ($state.rowIndex -ne $target.index) { Problem "left-${i}: ring in row $($state.rowIndex), expected $($target.index)" }
        if ($state.fromLast -ne -1) { Problem "left-${i}: the ring moved $($state.fromLast) cards in the DOM, expected -1" }
    }
    Start-Sleep -Milliseconds $SettleMs
    $state = Get-State
    Assert-Ring -State $state -Step 'left-settled'
    if ($state.onScreen -ne $true) { Problem "left-settled: the ring is not on the screen $SettleMs ms after the last key" }
    if ($state.inMarkedPage -ne $true) { Problem 'left-settled: the ring is not back on the first page of the row' }

    # 6. Held arrow, with the RTT of evaluate over its own connection.
    Enter-Step -Id '6' -Title 'held right'
    if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { Problem 'mark: no card with the ring to mark' }
    $heldFrom = Get-State
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    $repeatsBefore = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count
    $holdMs = 3100
    $samples = New-Object System.Collections.Generic.List[double]
    $cts = New-Object System.Threading.CancellationTokenSource 30000
    $rttSocket = Open-CdpSocket -Token $cts.Token
    try {
        $hold = [System.Diagnostics.Stopwatch]::StartNew()
        Send-KeyDown -Vk $vks['right']
        $id = 1
        while ($hold.ElapsedMilliseconds -lt $holdMs) {
            $sample = [System.Diagnostics.Stopwatch]::StartNew()
            [void](Invoke-OnSocket -Socket $rttSocket -Token $cts.Token -Id $id -Expression '1')
            $samples.Add($sample.Elapsed.TotalMilliseconds)
            $id++
            $wait = [math]::Min(100 - $sample.ElapsedMilliseconds, $holdMs - $hold.ElapsedMilliseconds)
            if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
        }
    }
    finally {
        # In `finally`: a key left down would keep repeating for the rest of the run.
        $released = [DateTimeOffset]::UtcNow
        Send-KeyUp -Vk $vks['right']
        $rttSocket.Abort(); $rttSocket.Dispose()
        $cts.Dispose()
    }
    Start-Sleep -Milliseconds 500
    $at500 = Get-State
    Start-Sleep -Milliseconds ($SettleMs - 500)
    $later = Get-State
    $newDelivered = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
    $repeats = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Where-Object { $_.data.phase -eq 'repeat' }).Count - $repeatsBefore
    $lastDelayMs = $null
    if ($newDelivered.Count -gt 0) {
        $lastDelayMs = [math]::Round(([DateTimeOffset]::Parse([string]$newDelivered[-1].ts, [Globalization.CultureInfo]::InvariantCulture) - $released).TotalMilliseconds, 1)
    }
    $rtt = [ordered]@{ samples = $samples.Count; p50Ms = (Get-Percentile -Values $samples.ToArray() -Share 0.5); maxMs = if ($samples.Count -gt 0) { [math]::Round(($samples | Measure-Object -Maximum).Maximum, 2) } else { $null } }
    Note ("held {0} ms: repeat actions {1}, pageActionDelivered {2}, cards from the start {3}, moved after 500 ms {4}, RTT p50 {5} ms, max {6} ms over {7}, last delivered {8} ms after the release" -f $holdMs, $repeats, $newDelivered.Count, $later.fromMark, $later.fromLast, $rtt.p50Ms, $rtt.maxMs, $rtt.samples, $lastDelayMs)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'held'; holdMs = $holdMs; repeats = $repeats; delivered = $newDelivered.Count; rtt = $rtt; lastDeliveredAfterReleaseMs = $lastDelayMs; fromMark = $later.fromMark; movedAfter500 = $later.fromLast; state = $later })
    if ($repeats -lt 1) { Problem 'held arrow: no action {phase: repeat} in the log' }
    if ($newDelivered.Count -ne (1 + $repeats)) { Problem "held arrow: pageActionDelivered x$($newDelivered.Count), expected one press and $repeats repeats" }
    if (@($newDelivered | Where-Object { $_.data.key -ne 'right' }).Count -gt 0) { Problem 'held arrow: pageActionDelivered with another key' }
    if ($later.fromLast -ne 0) { Problem "held arrow: the ring moved after 500 ms from the release, $($later.fromLast) cards" }
    if ($later.ringCount -ne 1) { Problem "held arrow: $($later.ringCount) elements with the ring" }
    if ($later.onScreen -ne $true) { Problem "held arrow: the ring is not on the screen $SettleMs ms after the release" }
    if ($later.rowIndex -ne $target.index) { Problem "held arrow: ring in row $($later.rowIndex), expected $($target.index)" }
    if ($later.isMark -eq $true) { Problem 'held arrow: the ring is still on the marked card' }
    # No distance only when a page turn took the marked card out of the DOM, which is further than eight cards anyway.
    if ($null -ne $later.fromMark) {
        if ($later.fromMark -lt 8) { Problem "held arrow: the ring is only $($later.fromMark) cards further" }
    }
    elseif ($later.markConnected -ne $false) { Problem 'held arrow: the marked card is still in the DOM, but the distance to it is unknown' }
    if ($later.scrollWidth -ne $heldFrom.scrollWidth) { Problem "held arrow: scrollWidth changed from $($heldFrom.scrollWidth) to $($later.scrollWidth)" }

    # 7. OK and the modal.
    Enter-Step -Id '7' -Title 'modal'
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    $ringedJbv = Invoke-PageEvaluate -Expression $RingedJbvExpression
    if ([string]::IsNullOrEmpty($ringedJbv)) { Problem 'ok: the ringed card has no jbv in its href' }
    Note 'injected ok'
    $okAt = [System.Diagnostics.Stopwatch]::StartNew()
    Send-Key -Vk $vks['ok']
    $opened = Wait-For -Seconds 8 -Condition { $state = Get-State; $state.jbv -and $state.modal }
    $openedMs = $okAt.ElapsedMilliseconds
    $newDelivered = @(Get-RunEntries -ProcessId $app.Id -Msg 'pageActionDelivered' | Select-Object -Skip $deliveredBefore)
    if ($newDelivered.Count -ne 1 -or $newDelivered[0].data.key -ne 'ok') { Problem "ok: pageActionDelivered x$($newDelivered.Count)" }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'ok'; opened = $opened; openedMs = $openedMs })
    if (-not $opened) { throw 'ok: no jbv in location.search and detail modal within 8 s' }
    if ((Invoke-PageEvaluate -Expression $OpenedJbvExpression) -cne $ringedJbv) { Problem 'ok: the jbv in location.search is not the one of the ringed card' }
    $wait = 2000 - $okAt.ElapsedMilliseconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
    # The modal fades in; right after it enters the DOM the screenshot shows little of it.
    Start-Sleep -Milliseconds 1000
    $state = Get-State
    Assert-Ring -State $state -Step 'modal-opened'
    if ($state.uia -cne 'play-button' -or $state.inModal -ne $true) { Problem "modal-opened: the ring is on $($state.uia), in the modal $($state.inModal), expected play-button in the modal" }
    Save-Evidence -Stage 'ring-modal' -Window $window

    # Through a variable: Windows PowerShell's ConvertFrom-Json puts a JSON array in the pipeline as one object.
    $actionList = (Invoke-PageEvaluate -Expression $ActionsExpression) | ConvertFrom-Json
    $actions = @($actionList)
    Note ("actions: {0}" -f ($actions -join ', '))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'modal-actions'; actions = $actions })
    if ($actions.Count -lt 2 -or [string]$actions[0] -cne 'play-button' -or [string]$actions[-1] -cne 'previewModal-closebtn') { Problem "modal: the action row is [$($actions -join ', ')]" }
    for ($i = 1; $i -lt $actions.Count; $i++) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-Ring -State $state -Step ('modal-right-{0}' -f $i)
        if ($state.uia -cne [string]$actions[$i] -or $state.inModal -ne $true) { Problem "modal-right-${i}: the ring is on $($state.uia), in the modal $($state.inModal), expected $($actions[$i])" }
    }
    $state = Press-Arrow -App $app -Key 'right'
    Assert-Ring -State $state -Step 'modal-right-edge'
    if ($state.uia -cne [string]$actions[-1] -or $state.inModal -ne $true) { Problem "modal-right-edge: the ring is on $($state.uia), in the modal $($state.inModal), expected $($actions[-1])" }
    for ($i = $actions.Count - 2; $i -ge 0; $i--) {
        $state = Press-Arrow -App $app -Key 'left'
        Assert-Ring -State $state -Step ('modal-left-{0}' -f $i)
        if ($state.uia -cne [string]$actions[$i] -or $state.inModal -ne $true) { Problem "modal-left-${i}: the ring is on $($state.uia), in the modal $($state.inModal), expected $($actions[$i])" }
    }
    $beforeDown = $state
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step 'modal-down'
    if ($state.inModal -ne $true) { Problem 'modal-down: the ring left the modal' }
    if (@('titleCard--container', 'dropdown-toggle', 'section-expand') -cnotcontains [string]$state.uia) { Problem "modal-down: the ring is on $($state.uia)" }
    if ($state.scrollY -eq $beforeDown.scrollY) { Problem "modal-down: scrollY stayed at $($state.scrollY)" }
    if ($state.onScreen -ne $true) { Problem 'modal-down: the element is not on the screen' }
    Save-Evidence -Stage 'ring-modal-content' -Window $window

    # The season menu of a series. OK only on the toggle and on a menu item, which starts no title.
    if ((Invoke-PageEvaluate -Expression $HasToggleExpression) -eq $true) {
        if ($state.uia -cne 'dropdown-toggle') { Problem "season menu: down put the ring on $($state.uia), not on the toggle, so the step did not run" }
        else {
            $state = Press-Arrow -App $app -Key 'ok'
            Assert-Ring -State $state -Step 'season-toggle-ok'
            if ($state.inModal -ne $true) { Problem 'season menu: OK on the toggle took the ring out of the modal' }
            $menuOpen = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; $menu.expanded -and $menu.items -gt 0 }
            if (-not $menuOpen) { Problem 'season menu: OK on the toggle did not open it within 3 s' }
            else {
                # Out without a choice: down, up back to the toggle, OK closes it and no season changes.
                $state = Press-Arrow -App $app -Key 'down'
                Assert-Ring -State $state -Step 'season-exit-item'
                if ($state.uia -cne 'dropdown-menu-item' -or $state.inModal -ne $true) { throw "season menu: the ring is on $($state.uia), in the modal $($state.inModal), so OK is not pressed" }
                $state = Press-Arrow -App $app -Key 'up'
                Assert-Ring -State $state -Step 'season-exit-toggle'
                if ($state.uia -cne 'dropdown-toggle' -or $state.inModal -ne $true) { throw "season menu: up put the ring on $($state.uia), in the modal $($state.inModal), so OK is not pressed" }
                $state = Press-Arrow -App $app -Key 'ok'
                $menuClosed = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; -not $menu.expanded -and $menu.items -eq 0 }
                $state = Get-State
                Assert-Ring -State $state -Step 'season-exit-closed'
                if (-not $menuClosed) { Problem 'season menu: OK on the open toggle did not close it within 3 s' }
                if ($state.uia -cne 'dropdown-toggle' -or $state.inModal -ne $true) { Problem "season menu: after closing the ring is on $($state.uia), in the modal $($state.inModal), expected the toggle" }

                # Opened again, and this time a season is picked.
                $state = Press-Arrow -App $app -Key 'ok'
                $menuOpen = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; $menu.expanded -and $menu.items -gt 0 }
                if (-not $menuOpen) { throw 'season menu: OK on the toggle did not open it again within 3 s' }
                $state = Press-Arrow -App $app -Key 'down'
                Assert-Ring -State $state -Step 'season-item'
                if ($state.uia -cne 'dropdown-menu-item' -or $state.inModal -ne $true) { throw "season menu: the ring is on $($state.uia), in the modal $($state.inModal), so OK is not pressed" }
                Save-Evidence -Stage 'ring-season-item' -Window $window
                $state = Press-Arrow -App $app -Key 'ok'
                $menuGone = Wait-For -Seconds 3 -Condition { $menu = (Invoke-PageEvaluate -Expression $MenuFactsExpression) | ConvertFrom-Json; -not $menu.expanded -and $menu.items -eq 0 }
                $state = Get-State
                Assert-Ring -State $state -Step 'season-picked'
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'season-menu'; opened = $menuOpen; closedWithoutChoice = $menuClosed; closed = $menuGone; uia = $state.uia; watch = $state.watch })
                if (-not $menuGone) { Problem 'season menu: the menu is still there 3 s after OK on an item' }
                if ($state.uia -cne 'dropdown-toggle' -or $state.inModal -ne $true) { Problem "season menu: after OK the ring is on $($state.uia), in the modal $($state.inModal), expected the toggle" }
                if ($state.watch -eq $true) { throw 'season menu: a title started' }
            }
        }
    }
    else { Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'season-menu'; notApplicable = 'no dropdown-toggle in this modal' }) }

    $state = Press-Arrow -App $app -Key 'up'
    Assert-Ring -State $state -Step 'modal-up'
    if ($state.inModal -ne $true -or $actions -cnotcontains [string]$state.uia) { Problem "modal-up: the ring is on $($state.uia), in the modal $($state.inModal), expected an action" }

    # The probe's own trusted keys with the modal open.
    $beforeRaw = Get-State
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    Note 'trusted Escape and ArrowDown'
    Send-TrustedKey -Key 'Escape' -Vk 27
    Send-TrustedKey -Key 'ArrowDown' -Vk 40
    Start-Sleep -Milliseconds 500
    $afterRaw = Get-State
    $sameRaw = (Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'raw-keys-modal'; modal = $afterRaw.modal; scrollYBefore = $beforeRaw.scrollY; scrollYAfter = $afterRaw.scrollY; sameActive = $sameRaw.sameActive; sameHref = $sameRaw.sameHref; ringCount = $afterRaw.ringCount; uia = $afterRaw.uia })
    if ($afterRaw.modal -ne $true) { throw 'raw keys: the modal closed' }
    if ($afterRaw.scrollY -ne $beforeRaw.scrollY) { Problem "raw keys: scrollY moved from $($beforeRaw.scrollY) to $($afterRaw.scrollY) with the modal open" }
    if ($sameRaw.sameActive -ne $true) { Problem 'raw keys: activeElement changed with the modal open' }
    if ($sameRaw.sameHref -ne $true) { Problem 'raw keys: the address changed with the modal open' }
    if ($afterRaw.uia -cne $beforeRaw.uia) { Problem "raw keys: the ring moved from $($beforeRaw.uia) to $($afterRaw.uia)" }

    # Closed by the D-pad, which is also the one live OK on a modal action. Never OK anywhere else on this row.
    $state = $afterRaw
    $guard = 0
    while ($state.uia -cne 'previewModal-closebtn' -and $guard -lt $actions.Count) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-Ring -State $state -Step ('modal-close-right-{0}' -f $guard)
        if ($state.inModal -ne $true) { throw "modal-close: the ring left the modal for $($state.uia), so OK is not pressed" }
        $guard++
    }
    if ($state.uia -cne 'previewModal-closebtn') { throw "modal-close: the ring is on $($state.uia), so OK is not pressed" }
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the close button'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Count -App $app -Msg 'pageActionDelivered') -gt $deliveredBefore })) { Problem 'modal-close: no pageActionDelivered within 5 s' }
    if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'modal-close: OK on the close button did not close the modal within 8 s' }
    Start-Sleep -Seconds 1
    $state = Get-State
    Assert-Ring -State $state -Step 'modal-closed'
    if ((Invoke-PageEvaluate -Expression $RingedJbvExpression) -cne $ringedJbv) { Problem 'modal-closed: without a key the ring is not on the clicked card' }
    if ((Get-Count -App $app -Msg 'pageActionDelivered') -ne ($deliveredBefore + 1)) { Problem 'modal-closed: another key went out after OK, so this proves nothing' }

    # 8. Raw keys on /browse.
    Enter-Step -Id '8' -Title 'raw keys'
    $keydownBefore = (Get-PageFacts).keydown
    $scrollBefore = Invoke-PageEvaluate -Expression $PageSnapshotExpression
    Send-TrustedKey -Key 'ArrowDown' -Vk 40
    Send-TrustedKey -Key 'Tab' -Vk 9
    Send-TrustedKey -Key 'Enter' -Vk 13 -Text "`r"
    Start-Sleep -Milliseconds 500
    $same = (Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json
    $controlBefore = (Get-PageFacts).control
    Send-TrustedKey -Key 'Shift' -Vk 16
    Start-Sleep -Milliseconds 100
    $rawFacts = Get-PageFacts
    $rawKeydown = $rawFacts.keydown - $keydownBefore
    Note ("raw keys: page keydown {0}, control keydown {1}, scrollY {2} -> {3}, same active element {4}, same address {5}" -f $rawKeydown, ($rawFacts.control - $controlBefore), $scrollBefore, $same.scrollY, $same.sameActive, $same.sameHref)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'raw-keys-browse'; keydown = $rawKeydown; control = ($rawFacts.control - $controlBefore); scrollYBefore = $scrollBefore; scrollYAfter = $same.scrollY; sameActive = $same.sameActive; sameHref = $same.sameHref })
    if ($rawKeydown -ne 0) { Problem "raw keys: the page saw keydown x$rawKeydown" }
    if (($rawFacts.control - $controlBefore) -lt 1) { Problem 'raw keys: the control Shift did not reach the page, so the probe keys prove nothing' }
    if ($same.scrollY -ne $scrollBefore) { Problem "raw keys: scrollY moved from $scrollBefore to $($same.scrollY)" }
    if ($same.sameActive -ne $true) { Problem 'raw keys: activeElement changed' }
    if ($same.sameHref -ne $true) { Problem 'raw keys: the address changed' }

    # 9. Idle cursor.
    Enter-Step -Id '9' -Title 'cursor'
    $rect = New-Object 'NetflixDpad.Native+RECT'
    if (-not $native::GetWindowRect($window, [ref]$rect)) { throw 'GetWindowRect failed' }
    [void]$native::SetCursorPos([int](($rect.Left + $rect.Right) / 2), [int](($rect.Top + $rect.Bottom) / 2))
    Start-Sleep -Seconds $CursorHiddenSeconds
    $stillHandle = Get-CursorHandle
    $native::mouse_event($MOUSEEVENTF_MOVE, 5, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 300
    $movedHandle = Get-CursorHandle
    Start-Sleep -Seconds $CursorHiddenSeconds
    $againHandle = Get-CursorHandle
    Note ("cursor: still {0}, after a move {1}, still again {2}" -f $stillHandle, $movedHandle, $againHandle)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor'; still = $stillHandle; moved = $movedHandle; again = $againHandle })
    if ($stillHandle -ne 0) { Problem "cursor: hCursor is $stillHandle after $CursorHiddenSeconds s still, expected 0" }
    if ($movedHandle -eq 0) { Problem 'cursor: hCursor is 0 right after a move' }
    if ($againHandle -ne 0) { Problem "cursor: hCursor is $againHandle $CursorHiddenSeconds s after the move, expected 0" }

    # 10. The physical mouse. Parked first: step 9 left a real move over a card, which opens Netflix's hover preview over its neighbours.
    Enter-Step -Id '10' -Title 'mouse'
    [void]$native::SetCursorPos($rect.Left + 2, $rect.Top + 2)
    Start-Sleep -Seconds $CursorHiddenSeconds
    $parkedHandle = Get-CursorHandle
    if ($parkedHandle -ne 0) { Problem "mouse: the cursor is not hidden before the click, hCursor $parkedHandle" }
    $mouseTarget = (Invoke-PageEvaluate -Expression $MouseTargetExpression) | ConvertFrom-Json
    if ($null -eq $mouseTarget) { throw 'mouse: no card inside the screen to click' }
    [void]$native::SetCursorPos($rect.Left + [int]([double]$mouseTarget.x * [double]$mouseTarget.dpr), $rect.Top + [int]([double]$mouseTarget.y * [double]$mouseTarget.dpr))
    Start-Sleep -Milliseconds 120
    $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 40
    $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
    $mouseOpened = Wait-For -Seconds 8 -Condition { $state = Get-State; $state.jbv -and $state.modal }
    $state = Get-State
    Note ("mouse: opened {0}, watch {1}" -f $mouseOpened, $state.watch)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mouse'; parked = $parkedHandle; opened = $mouseOpened; watch = $state.watch })
    if (-not $mouseOpened) { Problem 'mouse: no jbv in location.search and detail modal within 8 s of the click' }
    if ($state.watch -eq $true) { throw 'mouse: the click started a title' }
    Start-Sleep -Milliseconds 1500
    if ($mouseOpened) {
        $state = Get-State
        Assert-Ring -State $state -Step 'mouse-opened'
        if ($state.uia -cne 'play-button' -or $state.inModal -ne $true) { Problem "mouse-opened: the ring is on $($state.uia), in the modal $($state.inModal), expected play-button in the modal" }
    }
    # A real click also gives the card DOM focus, which the product never does: the page's own style of it can show under the modal.
    $activeStyle = (Invoke-PageEvaluate -Expression "(()=>{const a=document.activeElement,c=getComputedStyle(a);return JSON.stringify({tag:a.localName,focusVisible:a.matches(':focus-visible'),outline:c.outlineStyle,inlineShadow:a.style.getPropertyValue('box-shadow')!==''});})()") | ConvertFrom-Json
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mouse-active'; active = $activeStyle })
    Note ("mouse: active {0}, focus-visible {1}, outline {2}, inline shadow {3}" -f $activeStyle.tag, $activeStyle.focusVisible, $activeStyle.outline, $activeStyle.inlineShadow)
    Save-Evidence -Stage 'mouse' -Window $window
    if ($mouseOpened) {
        if ((Invoke-PageEvaluate -Expression $CloseModalExpression) -ne $true) { Problem 'mouse: no close button on the modal' }
        if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'mouse: the modal did not close within 8 s' }
    }

    # 11. Header, search field and results.
    Enter-Step -Id '11' -Title 'header and search'
    # The field takes keys that the rest of the page never sees, so the page's silence up to here is read now.
    Assert-PageSilent -Step 'before-search'
    $header = (Invoke-PageEvaluate -Expression $HeaderFactsExpression) | ConvertFrom-Json
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'header-facts'; header = $header })
    if ($header.links -lt 1 -or $header.icon -ne $true -or $header.field -ne $true) { Stop-NotApplicable "no targets in the header: links $($header.links), icon $($header.icon), field $($header.field)" }
    # Step 10 left the cursor over a card, and a card under the cursor opens Netflix's hover preview over its neighbours.
    [void]$native::SetCursorPos($rect.Left + 2, $rect.Top + 2)
    Start-Sleep -Milliseconds 500

    # a. Up to the header.
    $rowsFacts = (Invoke-PageEvaluate -Expression $TargetRowExpression) | ConvertFrom-Json
    $state = Get-State
    $focusin = [int]$state.focusin
    $guard = 0
    while (($state.inNav -ne $true -or $state.ringCount -ne 1) -and $guard -lt ([int]$rowsFacts.rows + 3)) {
        $state = Press-Arrow -App $app -Key 'up'
        Assert-Ring -State $state -Step ('header-up-{0}' -f $guard)
        Assert-Focusin -State $state -Expected $focusin -Step ('header-up-{0}' -f $guard)
        $guard++
    }
    if ($state.inNav -ne $true) { throw "header: the ring is not in the header after $guard x up, on $($state.uia)" }
    # `up` goes to the nearest x (AD-6), and the column left by the held right depends on the timing of its repeats.
    $guard = 0
    while ([string]$state.uia -notlike 'nav-*' -and $guard -lt 3) {
        $state = Press-Arrow -App $app -Key 'left'
        Assert-Ring -State $state -Step ('header-left-{0}' -f $guard)
        Assert-Focusin -State $state -Expected $focusin -Step ('header-left-{0}' -f $guard)
        if ($state.inNav -ne $true) { Problem "header-left-${guard}: the ring left the header for $($state.uia)" }
        $guard++
    }
    if ([string]$state.uia -notlike 'nav-*') { Problem "header: the ring is on $($state.uia), expected a nav-* link" }
    if ($state.ringInsideNav -ne $true) { Problem 'header: the ring does not fit inside the sticky header' }
    if ($state.ringOnTop -ne $true) { Problem 'header: another element covers the ringed link' }
    Save-Evidence -Stage 'ring-header' -Window $window

    # b. Right to the icon.
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    $guard = 0
    while ($state.uia -cne $IconUia -and $guard -lt 10) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-Ring -State $state -Step ('header-right-{0}' -f $guard)
        Assert-Focusin -State $state -Expected $focusin -Step ('header-right-{0}' -f $guard)
        if ($state.inNav -ne $true) { Problem "header-right-${guard}: the ring left the header for $($state.uia)" }
        $guard++
    }
    if ($state.uia -cne $IconUia) { throw "header: the ring did not reach the search icon, it is on $($state.uia), so OK is not pressed" }
    if ($state.ringInsideNav -ne $true) { Problem 'search icon: the ring does not fit inside the sticky header' }
    if ($state.fieldVisible -eq $true) { Problem 'search icon: the field is visible next to the icon' }
    if (((Invoke-PageEvaluate -Expression $PageSnapshotSameExpression) | ConvertFrom-Json).sameActive -ne $true) { Problem 'search icon: activeElement changed under the ring' }
    Save-Evidence -Stage 'ring-search-icon' -Window $window

    # c. OK on the icon: Netflix itself gives the field its focus.
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the search icon'
    $okAt = [System.Diagnostics.Stopwatch]::StartNew()
    Send-Key -Vk $vks['ok']
    $entered = Wait-For -Seconds 1 -Condition { $probe = Get-State; $probe.fieldVisible -eq $true -and $probe.uia -ceq $FieldUia -and $probe.activeIsField -eq $true }
    $fieldMs = $okAt.ElapsedMilliseconds
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'search-icon-ok'
    $state = Get-State
    Assert-Ring -State $state -Step 'search-icon-ok'
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'search-icon-ok'; entered = $entered; ms = $fieldMs })
    if (-not $entered) { Problem "search icon: within 1 s no visible field with the ring and focus: visible $($state.fieldVisible), ring $($state.uia), focus $($state.activeIsField)" }
    $focusin++
    Assert-Focusin -State $state -Expected $focusin -Step 'search-icon-ok'
    if ($state.ringInsideNav -ne $true) { Problem 'search field: the ring does not fit inside the sticky header' }
    if ($state.iconVisible -eq $true) { Problem 'search field: the icon is visible next to the open field' }
    Save-Evidence -Stage 'ring-search-field' -Window $window

    # d. Out of the field and back in.
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step 'field-down'
    if ($state.activeIsField -eq $true) { Problem 'field-down: the field still has focus' }
    if ($state.inNav -eq $true) { Problem "field-down: the ring is still in the header, on $($state.uia)" }
    Assert-Focusin -State $state -Expected $focusin -Step 'field-down'
    $state = Press-Arrow -App $app -Key 'up'
    Assert-Ring -State $state -Step 'field-up'
    $guard = 0
    while ($state.uia -cne $FieldUia -and $guard -lt 10) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-Ring -State $state -Step ('field-right-{0}' -f $guard)
        $guard++
    }
    if ($state.uia -cne $FieldUia) { throw "field: the ring did not come back to the field, it is on $($state.uia)" }
    if ($state.activeIsField -eq $true) { Problem 'field-up: a ring on the field gave it focus' }
    Assert-Focusin -State $state -Expected $focusin -Step 'field-up'
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the search field'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 1 -Condition { (Get-State).activeIsField -eq $true })) { Problem 'field-ok: OK on the field gave it no focus within 1 s' }
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'field-ok'
    $state = Get-State
    Assert-Ring -State $state -Step 'field-ok'
    $focusin++
    Assert-Focusin -State $state -Expected $focusin -Step 'field-ok'

    # e. The probe types, as the OSK of a later epic will. One letter, which stays out of the evidence.
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Note 'probe: one letter into the field'
    Invoke-ProbeCommand -Method 'Input.insertText' -Parameters @{ text = $ProbeLetter }
    $results = Wait-For -Seconds 8 -Condition { $probe = Get-State; $probe.onSearch -eq $true -and $probe.galleryCards -gt 0 }
    $state = Get-State
    # No cards says nothing about the driver, but cards on /search without its screen do.
    $searchScreen = $results -and (Wait-For -Seconds 8 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageScreen' | Select-Object -Skip $screensBefore | Where-Object { $_.data.name -ceq 'search' }).Count -ge 1 })
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'typed'; results = $results; pageScreenSearch = $searchScreen; onSearch = $state.onSearch; galleryCards = $state.galleryCards; galleryLines = $state.galleryLines })
    if (-not $results) { Stop-NotApplicable "no results after typing within 8 s: on /search $($state.onSearch), $($state.galleryCards) cards" }
    if (-not $searchScreen) { Problem 'typed: cards on /search, but no pageScreen search within 8 s' }
    if ($state.galleryLines -lt 2) { Stop-NotApplicable "the results have $($state.galleryLines) line, so the walk between lines cannot run" }

    # f. Over the suggestions into the results.
    $suggestionsOnPage = [int]$state.suggestions
    $stoppedOnSuggestions = $false
    $guard = 0
    while ($state.inGallery -ne $true -and $guard -lt 4) {
        $state = Press-Arrow -App $app -Key 'down'
        Assert-Ring -State $state -Step ('results-down-{0}' -f $guard)
        Assert-Focusin -State $state -Expected $focusin -Step ('results-down-{0}' -f $guard)
        if ($state.activeIsField -eq $true) { Problem "results-down-${guard}: the field still has focus" }
        if ($state.inSuggestions -eq $true) { $stoppedOnSuggestions = $true }
        $guard++
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'results-suggestions'; suggestions = $suggestionsOnPage; stopped = $stoppedOnSuggestions })
    if ($suggestionsOnPage -gt 0 -and -not $stoppedOnSuggestions) { Problem "results: the page has $suggestionsOnPage suggestions, but the ring did not stop on them on the way down" }
    if ($state.inGallery -ne $true) { throw "results: the ring is not on a card of gallery, it is on $($state.uia)" }
    $column = [int]$state.column
    $line = [int]$state.line
    # The ring comes in below the field, near the end of the line, so the walk goes the way that has a card.
    $along = if ($column -ge ([int]$state.lineLength - 1)) { 'left' } else { 'right' }
    $back = if ($along -eq 'right') { 'left' } else { 'right' }
    $alongDelta = if ($along -eq 'right') { 1 } else { -1 }
    $state = Press-Arrow -App $app -Key $along
    Assert-Ring -State $state -Step 'results-along'
    Assert-Focusin -State $state -Expected $focusin -Step 'results-along'
    if ($state.line -ne $line -or $state.column -ne ($column + $alongDelta)) { Problem "results-along: line $($state.line), column $($state.column), expected line $line, column $($column + $alongDelta)" }
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step 'results-line-down'
    Assert-Focusin -State $state -Expected $focusin -Step 'results-line-down'
    if ($state.line -ne ($line + 1) -or $state.column -ne ($column + $alongDelta)) { Problem "results-line-down: line $($state.line), column $($state.column), expected line $($line + 1), column $($column + $alongDelta)" }
    $state = Press-Arrow -App $app -Key $back
    Assert-Ring -State $state -Step 'results-back'
    Assert-Focusin -State $state -Expected $focusin -Step 'results-back'
    if ($state.line -ne ($line + 1) -or $state.column -ne $column) { Problem "results-back: line $($state.line), column $($state.column), expected line $($line + 1), column $column" }
    $state = Press-Arrow -App $app -Key 'up'
    Assert-Ring -State $state -Step 'results-line-up'
    Assert-Focusin -State $state -Expected $focusin -Step 'results-line-up'
    if ($state.line -ne $line -or $state.column -ne $column) { Problem "results-line-up: line $($state.line), column $($state.column), expected line $line, column $column" }
    if ($state.onScreen -ne $true) { Problem 'results-line-up: the ring is not on the screen' }
    Save-Evidence -Stage 'ring-results' -Window $window

    if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { throw 'results: no card with the ring to mark, so OK is not pressed' }
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on a result'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 8 -Condition { $probe = Get-State; $probe.modal -eq $true -and $probe.uia -ceq 'play-button' })) { throw 'result-ok: no modal with the ring on play-button within 8 s' }
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'result-ok'
    $state = Get-State
    Assert-Ring -State $state -Step 'result-modal'
    if ($state.inModal -ne $true) { Problem 'result-modal: the ring is not in the modal' }
    if ($state.watch -eq $true) { throw 'result-ok: a title started' }
    $guard = 0
    while ($state.uia -cne 'previewModal-closebtn' -and $guard -lt 8) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-Ring -State $state -Step ('result-close-right-{0}' -f $guard)
        if ($state.inModal -ne $true) { throw "result-close: the ring left the modal for $($state.uia), so OK is not pressed" }
        $guard++
    }
    if ($state.uia -cne 'previewModal-closebtn') { throw "result-close: the ring is on $($state.uia), so OK is not pressed" }
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the close button'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'result-close: OK on the close button did not close the modal within 8 s' }
    Start-Sleep -Seconds 1
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'result-closed'
    $state = Get-State
    Assert-Ring -State $state -Step 'result-closed'
    if ($state.isMark -ne $true) { Problem 'result-closed: without a key the ring is not on the clicked result' }
    if ($state.onSearch -ne $true) { Problem 'result-closed: the page is not /search any more' }
    if ($state.watch -eq $true) { throw 'result-closed: a title started' }

    # g. Into the field on the real /search. The modal can move the page's focus, so the counter starts here.
    $focusin = [int]$state.focusin
    $guard = 0
    while ($state.inNav -ne $true -and $guard -lt ([int]$state.line + 4)) {
        $state = Press-Arrow -App $app -Key 'up'
        Assert-Ring -State $state -Step ('search-field-up-{0}' -f $guard)
        Assert-Focusin -State $state -Expected $focusin -Step ('search-field-up-{0}' -f $guard)
        $guard++
    }
    $guard = 0
    while ($state.uia -cne $FieldUia -and $guard -lt 10) {
        $state = Press-Arrow -App $app -Key 'right'
        Assert-Ring -State $state -Step ('search-field-right-{0}' -f $guard)
        Assert-Focusin -State $state -Expected $focusin -Step ('search-field-right-{0}' -f $guard)
        $guard++
    }
    if ($state.uia -cne $FieldUia) { throw "search-field: the ring did not reach the field, it is on $($state.uia), so OK is not pressed" }
    if ($state.activeIsField -eq $true) { Problem 'search-field: a ring on the field gave it focus' }
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the search field on /search'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 1 -Condition { (Get-State).activeIsField -eq $true })) { Problem 'search-field-ok: OK on the field gave it no focus within 1 s' }
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'search-field-ok'
    $state = Get-State
    Assert-Ring -State $state -Step 'search-field-ok'
    $focusin++
    Assert-Focusin -State $state -Expected $focusin -Step 'search-field-ok'

    # g2. textFocus and osk{active}, on the field with DOM focus above the results.
    Assert-TextFocusEntries -App $app -Active $true -Step 'textfocus-field'
    $factsBefore = Get-Count -App $app -Msg 'pageTextFocus'
    $deliveredOpen = Send-PageOsk -Id 'dpad-check-osk-1' -Active $true
    Start-Sleep -Seconds 1
    $state = Get-State
    $fieldStyle = (Invoke-PageEvaluate -Expression $FieldStyleExpression) | ConvertFrom-Json
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'osk-open'; delivered = $deliveredOpen; ringCount = $state.ringCount; activeIsField = $state.activeIsField; focusin = $state.focusin; style = $fieldStyle })
    Note ("osk active: {0}, rings {1}, field focus {2}, caret {3}, shadow {4}, outline {5}" -f $deliveredOpen, $state.ringCount, $state.activeIsField, $fieldStyle.caret, $fieldStyle.shadow, $fieldStyle.outline)
    if ($deliveredOpen -cne 'handled') { Problem "osk-open: the delivery gave $deliveredOpen" }
    if ($state.ringCount -ne 0) { Problem "osk-open: $($state.ringCount) rings with the OSK open" }
    if ($state.activeIsField -ne $true) { Problem 'osk-open: the field lost its DOM focus' }
    if ($fieldStyle.caret -cne $InputActiveCaret) { Problem "osk-open: caret-color is $($fieldStyle.caret), expected $InputActiveCaret" }
    if ($fieldStyle.shadow -cne $InputActiveShadow) { Problem "osk-open: box-shadow is $($fieldStyle.shadow), expected $InputActiveShadow" }
    if ($fieldStyle.outline -cne 'none') { Problem "osk-open: outline-style is $($fieldStyle.outline)" }
    Assert-Focusin -State $state -Expected $focusin -Step 'osk-open'
    if ((Get-Count -App $app -Msg 'pageTextFocus') -ne $factsBefore) { Problem 'osk-open: a new pageTextFocus with the OSK open' }
    Save-Evidence -Stage 'osk-input-active' -Window $window

    $deliveredClose = Send-PageOsk -Id 'dpad-check-osk-2' -Active $false
    Start-Sleep -Seconds 1
    $state = Get-State
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'osk-closed'; delivered = $deliveredClose; state = $state })
    Note ("osk closed: {0}, ring on line {1}, column {2}, in gallery {3}, field focus {4}" -f $deliveredClose, $state.line, $state.column, $state.inGallery, $state.activeIsField)
    if ($deliveredClose -cne 'handled') { Problem "osk-closed: the delivery gave $deliveredClose" }
    Assert-Ring -State $state -Step 'osk-closed'
    if ($state.inGallery -ne $true -or $state.line -ne 0 -or $state.column -ne 0) { Problem "osk-closed: the ring is on $($state.uia), line $($state.line), column $($state.column), expected the first card of gallery" }
    if ($state.activeIsField -eq $true) { Problem 'osk-closed: the field still has focus' }
    Assert-Focusin -State $state -Expected $focusin -Step 'osk-closed'
    Assert-TextFocusEntries -App $app -Active $false -Step 'textfocus-closed'
    if ((Get-Count -App $app -Msg 'pageTextFocus') -ne ($factsBefore + 1)) { Problem 'osk-closed: not exactly one new pageTextFocus' }
    Save-Evidence -Stage 'osk-closed-results' -Window $window

    # h. A new document on /search: Netflix focuses the field by itself and the driver takes that back.
    Assert-PageSilent -Step 'before-fresh-search'
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Note 'probe: a new document on /search'
    Invoke-ProbeCommand -Method 'Page.navigate' -Parameters @{ url = (Invoke-PageEvaluate -Expression $SearchUrlExpression) }
    Wait-NewDocument -Step 'fresh-search'
    if (-not (Wait-For -Seconds 20 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageScreen' | Select-Object -Skip $screensBefore | Where-Object { $_.data.name -ceq 'search' }).Count -ge 1 })) { throw 'fresh-search: no pageScreen search within 20 s' }
    Start-Sleep -Seconds 3
    $state = Get-State
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'fresh-search'; activeIsField = $state.activeIsField; ringCount = $state.ringCount; focusin = $state.focusin; galleryCards = $state.galleryCards })
    Note ("fresh /search after 3 s: field focus {0}, rings {1}, focusin since the recorder {2}, cards {3}" -f $state.activeIsField, $state.ringCount, $state.focusin, $state.galleryCards)
    if ($state.activeIsField -eq $true) { Problem 'fresh-search: the field has focus 3 s after the first pageScreen, without a key' }
    if ($state.ringCount -ne 0) { Problem "fresh-search: $($state.ringCount) rings without a key" }
    if ($state.galleryCards -lt 1) { Stop-NotApplicable 'no results on the new /search document' }
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step 'fresh-search-down'
    if ($state.line -ne 0 -or $state.column -ne 0) { Problem "fresh-search-down: the first key put the ring on line $($state.line), column $($state.column), expected the first result" }
    if ($state.activeIsField -eq $true) { Problem 'fresh-search-down: the field has focus' }

    # Back to a page of cards, which Home expects.
    Assert-PageSilent -Step 'before-back-to-browse'
    Note 'probe: back to /browse'
    Invoke-ProbeCommand -Method 'Page.navigate' -Parameters @{ url = (Invoke-PageEvaluate -Expression $BrowseUrlExpression) }
    Wait-NewDocument -Step 'back-to-browse'
    [void](Wait-Browse)

    # 12. Error screens.
    Enter-Step -Id '12' -Title 'error screens'
    if ($gateRan) {
        # a. The gate of a member page after the wake of step 2.
        $screensBefore = Get-Count -App $app -Msg 'pageScreen'
        $state = Open-Gate -Step 'gate-member'
        Wait-PageScreen -App $app -Before $screensBefore -Name 'profiles' -Step 'gate-member'
        Assert-GateRing -State $state -Index 1 -Step 'gate-member'
        if ($state.keyIndex -ne 1) { Problem "gate-member: the key points to tile $($state.keyIndex), expected 1" }

        # A profile that is gone. The next document needs the real key again, and only this page can name it.
        Note 'probe: a key of no tile'
        [void](Invoke-PageEvaluate -Expression "localStorage.setItem('$LastProfileKey','$($BareTileUia)none');true")
        $state = Open-Gate -Step 'gate-unknown-key'
        Assert-GateRing -State $state -Index 0 -Step 'gate-unknown-key'
        if ($state.keyIndex -ne -1) { Problem "gate-unknown-key: the key points to tile $($state.keyIndex), expected none" }
        [void](Invoke-PageEvaluate -Expression "(()=>{localStorage.setItem('$LastProfileKey',document.querySelectorAll('$TileSelector')[1].getAttribute('data-uia'));return true;})()")
    }

    # b. /watch/1: no title has this number. Two actions, and the second one goes out of Netflix, so no OK.
    Set-Front -Handle $window
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    $hellosBefore = Get-Count -App $app -Msg 'pageHello'
    Open-Address -Path '/watch/1' -Step 'error-watch'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'error' -Step 'error-watch'
    # The first document reloads this address (story 7.18) and goes away, so the ring is read in the second one, where the guard keeps the page on the error.
    $reloaded = Wait-For -Seconds $ScreenSeconds -Condition { @(Get-ScreensSince -App $app -Before $screensBefore | Where-Object { $_ -ceq 'error' }).Count -ge 2 -and (Get-Count -App $app -Msg 'pageHello') -ge ($hellosBefore + 2) }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'error-watch-reload'; reloaded = $reloaded; screens = @(Get-ScreensSince -App $app -Before $screensBefore); hellos = (Get-Count -App $app -Msg 'pageHello') - $hellosBefore })
    if (-not $reloaded) { Problem 'error-watch: no second pageScreen error and pageHello after the reload' }
    if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'error-watch: no ring within 5 s of pageScreen error' }
    $state = Get-State
    Assert-Ring -State $state -Step 'error-watch'
    if ($state.primaryAction -ne $true) { Problem 'error-watch: the ring is not on button.color-primary of --buttons' }
    if ($state.watch -ne $true) { Problem 'error-watch: the page left /watch' }
    Save-Evidence -Stage 'ring-error' -Window $window
    foreach ($key in 'right', 'left', 'up', 'down') {
        $state = Press-Arrow -App $app -Key $key
        Assert-Ring -State $state -Step "error-watch-$key"
        if ($state.primaryAction -ne $true) { Problem "error-watch-${key}: the ring left button.color-primary, for $($state.uia)" }
    }

    # c. An unknown address: one action, and OK on it goes to `/`.
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Open-Address -Path $UnknownPath -Step 'error-unknown'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'error' -Step 'error-unknown'
    if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'error-unknown: no ring within 5 s of pageScreen error' }
    $state = Get-State
    Assert-Ring -State $state -Step 'error-unknown'
    if ($state.primaryAction -ne $true) { throw 'error-unknown: the ring is not on button.color-primary of --buttons, so OK is not pressed' }
    Assert-PageSilent -Step 'before-error-ok'
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the main action'
    Send-Key -Vk $vks['ok']
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'error-ok'
    Wait-NewDocument -Step 'error-ok'
    [void](Wait-Browse)
    [void](Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; $true } catch { $false } })

    # 13. Back. The key of input.json, so the hook has to swallow it: the page's `keydown` stays at 0.
    Enter-Step -Id '13' -Title 'back'

    # a. The modal closes and the ring goes back to its card with no key.
    Open-BrowseWithCards -Window $window -Step 'back-modal-browse'
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $state = Press-Arrow -App $app -Key 'down'
    Assert-Ring -State $state -Step 'back-modal-ring'
    $backJbv = Invoke-PageEvaluate -Expression $RingedJbvExpression
    if ([string]::IsNullOrEmpty($backJbv)) { throw 'back-modal: the ring is not on a card, so OK is not pressed' }
    if ((Invoke-PageEvaluate -Expression $MarkExpression) -ne $true) { Problem 'back-modal: no card with the ring to mark' }
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the card'
    Send-Key -Vk $vks['ok']
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'back-modal-ok'
    if (-not (Wait-For -Seconds 8 -Condition { $probe = Get-State; $probe.modal -eq $true -and $probe.uia -ceq 'play-button' })) { Stop-IfBlocked; throw 'back-modal: no modal with the ring on play-button within 8 s' }
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Press-Back -App $app -Handled $true -Step 'back-modal'
    # The modal stays in the DOM for about 1 s, and a ring left in it would let OK click `play-button`.
    $state = Get-State
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-modal-closing'; modal = $state.modal; rings = $state.ringCount; inModal = $state.inModal })
    if ($state.inModal -eq $true) { Problem "back-modal: a ring on $($state.uia) in the closing modal" }
    Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-modal' -Seconds 8
    if (-not (Wait-For -Seconds 8 -Condition { -not (Get-State).modal })) { Problem 'back-modal: the modal did not close within 8 s' }
    Start-Sleep -Milliseconds 1000
    $state = Get-State
    Assert-Ring -State $state -Step 'back-modal-closed'
    if ($state.isMark -ne $true) { Problem 'back-modal-closed: without a key the ring is not on the clicked card' }
    if ($state.jbv -eq $true) { Problem 'back-modal-closed: the address still has jbv' }
    Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-modal'

    # b. A title page: the same close button, and then /browse.
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Open-Address -Path "/title/$backJbv" -Step 'back-title'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'title' -Step 'back-title'
    if (-not (Wait-For -Seconds 15 -Condition { try { Confirm-Recorder; (Invoke-PageEvaluate -Expression "!!document.querySelector('[data-uia=""previewModal-closebtn""]')") -eq $true } catch { $false } })) { throw 'back-title: no close button within 15 s' }
    Start-Sleep -Milliseconds 1500
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Press-Back -App $app -Handled $true -Step 'back-title'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-title' -Seconds 8
    Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-title'

    # c. Search: the header's own link, inside one document.
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Open-Address -Path "/search?q=$ProbeLetter" -Step 'back-search'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'search' -Step 'back-search'
    Confirm-Recorder
    Start-Sleep -Milliseconds 1500
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    $hellosBefore = Get-Count -App $app -Msg 'pageHello'
    Press-Back -App $app -Handled $true -Step 'back-search'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-search' -Seconds 8
    if ((Get-Count -App $app -Msg 'pageHello') -ne $hellosBefore) { Problem 'back-search: a new pageHello, so the link left the document' }
    Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-search'

    # The field with DOM focus from OK, the way the remote gets there: a fresh /search has already blurred it.
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Open-Address -Path "/search?q=$ProbeLetter" -Step 'back-search-field'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'search' -Step 'back-search-field'
    Confirm-Recorder
    Start-Sleep -Milliseconds 1500
    $state = Press-Arrow -App $app -Key 'up'
    $guard = 0
    while ($state.inNav -ne $true -and $guard -lt 8) {
        $state = Press-Arrow -App $app -Key 'up'
        $guard++
    }
    $guard = 0
    while ($state.uia -cne $FieldUia -and $guard -lt 10) {
        $state = Press-Arrow -App $app -Key 'right'
        $guard++
    }
    if ($state.uia -cne $FieldUia) { throw "back-search-field: the ring did not reach the field, it is on $($state.uia), so OK is not pressed" }
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note 'injected ok on the search field'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 1 -Condition { (Get-State).activeIsField -eq $true })) { throw 'back-search-field: OK on the field gave it no focus within 1 s' }
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step 'back-search-field-ok'
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    $hellosBefore = Get-Count -App $app -Msg 'pageHello'
    Press-Back -App $app -Handled $true -Step 'back-search-field'
    $state = Get-State
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-search-field-after'; activeIsField = $state.activeIsField; rings = $state.ringCount })
    if ($state.activeIsField -eq $true) { Problem 'back-search-field: the field kept DOM focus after Back' }
    if ($state.ringCount -ne 0) { Problem "back-search-field: a ring on $($state.uia) after Back" }
    Wait-PageScreen -App $app -Before $screensBefore -Name 'browse' -Step 'back-search-field' -Seconds 8
    if ((Get-Count -App $app -Msg 'pageHello') -ne $hellosBefore) { Problem 'back-search-field: a new pageHello, so the link left the document' }
    Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-search-field'

    # d. The player, on a progress-card only: another title would reach the account's history.
    $backWatchRan = $false
    [void](Wait-Browse)
    [void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
    $progressJbv = Invoke-PageEvaluate -Expression "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"
    if ([string]::IsNullOrEmpty($progressJbv)) {
        Note 'back-watch: not applicable, no progress-card'
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-watch'; notApplicable = 'no progress-card, so no title starts' })
    }
    else {
        $screensBefore = Get-Count -App $app -Msg 'pageScreen'
        Open-Address -Path "/watch/$progressJbv" -Step 'back-watch'
        Wait-PageScreen -App $app -Before $screensBefore -Name 'watch' -Step 'back-watch'
        Confirm-Recorder
        Start-Sleep -Seconds 3
        # The document goes with the Back, so its silence is read before it.
        Assert-PageSilent -Step 'back-watch'
        $changesMark = Get-Count -App $app -Msg 'appStateChanged'
        $screensBefore = Get-Count -App $app -Msg 'pageScreen'
        Press-Back -App $app -Handled $true -Step 'back-watch'
        $left = Wait-For -Seconds 8 -Condition { @(Get-ScreensSince -App $app -Before $screensBefore | Where-Object { $_ -cne 'watch' }).Count -ge 1 }
        $names = @(Get-ScreensSince -App $app -Before $screensBefore)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-watch-screens'; screens = $names })
        if ($names -ccontains 'limit') { Stop-NotApplicable 'the Netflix limit screen is showing: too many screens in use' }
        if (-not $left) { Problem 'back-watch: no pageScreen other than watch within 8 s' }
        Assert-BackStayed -App $app -ChangesMark $changesMark -Step 'back-watch'
        $backWatchRan = $true
    }

    # e. `root` screens: out to the shell, and OK on the tile comes back to the same document.
    Open-BrowseWithCards -Window $window -Step 'back-root-browse'
    Assert-PageSilent -Step 'back-root-browse'
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $resolvedMark = Get-Count -App $app -Msg 'backResolved'
    Press-Back -App $app -Handled $false -Step 'back-root-browse'
    Assert-BackHome -App $app -Shell $shell -ChangesMark $changesMark -ResolvedMark $resolvedMark -Step 'back-root-browse'
    Start-Sleep -Milliseconds 500
    Save-Evidence -Stage 'back-home' -Window $window
    Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-root-browse'

    if ($gateRan) {
        $screensBefore = Get-Count -App $app -Msg 'pageScreen'
        [void](Open-Gate -Step 'back-root-gate')
        Wait-PageScreen -App $app -Before $screensBefore -Name 'profiles' -Step 'back-root-gate'
        [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
        $changesMark = Get-Count -App $app -Msg 'appStateChanged'
        $resolvedMark = Get-Count -App $app -Msg 'backResolved'
        Press-Back -App $app -Handled $false -Step 'back-root-gate'
        Assert-BackHome -App $app -Shell $shell -ChangesMark $changesMark -ResolvedMark $resolvedMark -Step 'back-root-gate'
        Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-root-gate'
    }

    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Open-Address -Path $UnknownPath -Step 'back-root-error'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'error' -Step 'back-root-error'
    Confirm-Recorder
    [void](Invoke-PageEvaluate -Expression $PageSnapshotExpression)
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $resolvedMark = Get-Count -App $app -Msg 'backResolved'
    Press-Back -App $app -Handled $false -Step 'back-root-error'
    Assert-BackHome -App $app -Shell $shell -ChangesMark $changesMark -ResolvedMark $resolvedMark -Step 'back-root-error'
    Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-root-error'

    # f. The deadline: a busy thread cannot answer, and it must not hold the exit back.
    Open-BrowseWithCards -Window $window -Step 'back-deadline'
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    $resolvedMark = Get-Count -App $app -Msg 'backResolved'
    $resultsMark = Get-Count -App $app -Msg 'pageBackResult'
    $actionsMark = Get-Count -App $app -Msg 'action'
    [void](Invoke-PageEvaluate -Expression 'setTimeout(()=>{const e=performance.now()+1500;while(performance.now()<e);},0);true')
    Start-Sleep -Milliseconds 100
    Note 'injected back, the page is busy'
    Send-Key -Vk $vks['back']
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-StateChanges -App $app -Before $changesMark) -contains 'foreground>background' })) { throw 'back-deadline: no appStateChanged foreground>background within 5 s' }
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { Problem "back-deadline: the shell is not on top: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    $backAction = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Select-Object -Skip $actionsMark | Where-Object { $_.data.kind -ceq 'back' }) | Select-Object -First 1
    $exitEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId }) | Select-Object -First 1
    if ($null -eq $backAction) { throw 'back-deadline: no action entry of Back' }
    $backExitMs = [math]::Round(([DateTimeOffset]::Parse([string]$exitEntry.ts) - [DateTimeOffset]::Parse([string]$backAction.ts)).TotalMilliseconds)
    Note ("back-deadline: foreground>background {0} ms after the action" -f $backExitMs)
    if ($backExitMs -lt 450 -or $backExitMs -gt 1500) { Problem "back-deadline: foreground>background $backExitMs ms after the action, expected 450-1500" }
    $changesAfterExit = @(Get-StateChanges -App $app -Before $changesMark).Count
    $stale = Wait-For -Seconds 5 -Condition { (Get-Count -App $app -Msg 'pageBackResult') -gt $resultsMark -and @(Get-RunEntries -ProcessId $app.Id -Msg 'backResolved' | Select-Object -Skip $resolvedMark | Where-Object { $_.data.outcome -ceq 'staleAnswer' }).Count -ge 1 }
    if (-not $stale) { Problem 'back-deadline: no pageBackResult and backResolved {outcome: staleAnswer} within 5 s' }
    $timeouts = Get-Count -App $app -Msg 'backTimeout'
    $resolvedNow = @(Get-RunEntries -ProcessId $app.Id -Msg 'backResolved' | Select-Object -Skip $resolvedMark | ForEach-Object { [string]$_.data.outcome })
    $changesNow = @(Get-StateChanges -App $app -Before $changesMark)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'back-deadline'; exitMs = $backExitMs; backTimeout = $timeouts; resolved = $resolvedNow; changes = $changesNow })
    if ($timeouts -ne 1) { Problem "back-deadline: backTimeout x$timeouts in the run, expected 1" }
    if ($resolvedNow.Count -ne 1) { Problem "back-deadline: backResolved [$($resolvedNow -join ', ')], expected staleAnswer only" }
    if ($changesNow.Count -ne $changesAfterExit) { Problem "back-deadline: another appStateChanged after the exit: [$($changesNow -join ', ')]" }
    Resume-FromShell -App $app -Shell $shell -Window $window -Step 'back-deadline'
    Open-BrowseWithCards -Window $window -Step 'back-end'

    # 14. Keys on /watch, on a progress-card only: another title would reach the account's history.
    Enter-Step -Id '14' -Title 'watch keys'
    $watchKeysRan = $false
    $watchKeys = $null
    [void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
    $watchJbv = Invoke-PageEvaluate -Expression "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"
    if ([string]::IsNullOrEmpty($watchJbv)) {
        Note 'watch-keys: not applicable, no progress-card'
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys'; notApplicable = 'no progress-card, so no title starts' })
    }
    else {
        $screensBefore = Get-Count -App $app -Msg 'pageScreen'
        $dispatchedStart = Get-Count -App $app -Msg 'trustedKeyDispatched'
        # By address, not with OK on `play-button`: the account is real, and the one run through `play-button` started its episode at 0 (evidence 20261101-000340), while the address resumed in all 8 runs.
        Open-Address -Path "/watch/$watchJbv" -Step 'watch-keys'
        Wait-PageScreen -App $app -Before $screensBefore -Name 'watch' -Step 'watch-keys'
        Confirm-Recorder
        Wait-AppFront -Window $window -Step 'watch-keys'

        # a. Playing. Without it the rest measures nothing, and only the state goes to the evidence.
        $playing = Wait-For -Seconds 30 -Condition { try { Confirm-Recorder; $probe = Get-WatchProbe; $probe.readyState -ge 3 -and $probe.paused -eq $false } catch { $false } }
        $probe = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-a'; probe = $probe })
        if (-not $playing) {
            Stop-IfBlocked
            throw "watch-keys-a: not playing within 30 s: readyState $($probe.readyState), paused $($probe.paused)"
        }
        if (-not (Test-TimeGrows -From ([double]$probe.t) -Seconds 10)) {
            Stop-IfBlocked
            throw "watch-keys-a: t stands at $($probe.t)"
        }
        if ($probe.rings -ne 0) { Problem "watch-keys-a: $($probe.rings) rings" }

        # b. OK pauses.
        $keydownBefore = (Get-WatchProbe).keydown
        Press-WatchKey -App $app -Key 'ok' -Trusted 'Space' -Step 'watch-keys-pause'
        if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $true })) { Problem 'watch-keys-pause: paused is not true within 3 s of OK' }
        $paused = Get-WatchProbe
        if ($paused.keydown -ne ($keydownBefore + 1)) { Problem "watch-keys-pause: keydown went from $keydownBefore to $($paused.keydown), expected +1" }
        if ($paused.rings -ne 0) { Problem "watch-keys-pause: $($paused.rings) rings" }
        Start-Sleep -Seconds 2
        $still = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-pause'; before = $paused; after = $still })
        if (-not (Test-Near -Value $still.t -Target $paused.t -Tolerance 0.5)) { Problem "watch-keys-pause: t went from $($paused.t) to $($still.t) on pause" }
        Save-Evidence -Stage 'watch-keys' -Window $window

        # c. Paused: the arrows skip and leave it paused, up and down do nothing.
        # A seek lands on the key frame at or before its target, so the bounds are not symmetric: a right skip is at most about 10 s,
        # and a left skip at least about 10 s and, with key frames almost 10 s apart, up to about 20 s. Together they still pin 10 s from both sides.
        $t0 = [double]$still.t
        Press-WatchKey -App $app -Key 'right' -Trusted 'ArrowRight' -Step 'watch-keys-paused-right'
        if (-not (Wait-For -Seconds 5 -Condition { $t = [double](Get-WatchProbe).t; $t -gt ($t0 + 0.5) -and $t -le ($t0 + 10.5) })) { Problem "watch-keys-paused-right: t is $((Get-WatchProbe).t), expected above $($t0 + 0.5) and at most $($t0 + 10.5)" }
        $skipped = Get-WatchProbe
        $landed = [double]$skipped.t
        Press-WatchKey -App $app -Key 'left' -Trusted 'ArrowLeft' -Step 'watch-keys-paused-left'
        if (-not (Wait-For -Seconds 5 -Condition { $t = [double](Get-WatchProbe).t; $t -le [math]::Max(0.5, $landed - 9.5) -and $t -ge ($landed - 21) })) { Problem "watch-keys-paused-left: t is $((Get-WatchProbe).t), expected from $($landed - 21) to $($landed - 9.5)" }
        $returnedTo = Get-WatchProbe
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-paused'; t0 = $t0; right = $skipped; left = $returnedTo })
        if ($skipped.paused -ne $true -or $returnedTo.paused -ne $true) { Problem 'watch-keys-paused: the arrows ended the pause' }
        foreach ($key in 'up', 'down') {
            $before = Get-WatchProbe
            Press-WatchKey -App $app -Key $key -Step "watch-keys-$key"
            $after = Get-WatchProbe
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-$key"; before = $before; after = $after })
            if (-not (Test-Near -Value $after.t -Target $before.t -Tolerance 0.5)) { Problem "watch-keys-${key}: t went from $($before.t) to $($after.t)" }
            if ($after.paused -ne $true) { Problem "watch-keys-${key}: the pause ended" }
            if ($after.rings -ne 0) { Problem "watch-keys-${key}: $($after.rings) rings" }
            if ($after.keydown -ne $before.keydown) { Problem "watch-keys-${key}: keydown went from $($before.keydown) to $($after.keydown)" }
        }

        # d. OK resumes.
        $before = Get-WatchProbe
        Press-WatchKey -App $app -Key 'ok' -Step 'watch-keys-resume'
        if (-not (Wait-For -Seconds 3 -Condition { (Get-WatchProbe).paused -eq $false })) { Problem 'watch-keys-resume: paused is not false within 3 s of OK' }
        if ((Get-WatchProbe).keydown -ne $before.keydown) { Problem "watch-keys-resume: keydown went from $($before.keydown) to $((Get-WatchProbe).keydown), expected no key: OK on a paused video is video.play()" }
        if (-not (Test-TimeGrows -From ([double]$before.t) -Seconds 10)) { Problem "watch-keys-resume: t stands at $($before.t)" }

        # e. Playing: the jump is what is left over the time passed, with the key-frame bounds of step c.
        foreach ($skip in @(@{ key = 'right'; trusted = 'ArrowRight'; bounds = 'above 0 and at most 11' }, @{ key = 'left'; trusted = 'ArrowLeft'; bounds = 'from -21 to -9' })) {
            $from = [double](Get-WatchProbe).t
            $clock = [System.Diagnostics.Stopwatch]::StartNew()
            Press-WatchKey -App $app -Key $skip.key -Trusted $skip.trusted -Step "watch-keys-playing-$($skip.key)"
            $jumped = Wait-For -Seconds 5 -Condition {
                $over = [double](Get-WatchProbe).t - $from - $clock.Elapsed.TotalSeconds
                if ($skip.key -ceq 'right') { $over -gt 0 -and $over -le 11 } else { $over -ge -21 -and ($over -le -9 -or [double](Get-WatchProbe).t -le 0.5 + $clock.Elapsed.TotalSeconds) }
            }
            $over = [math]::Round([double](Get-WatchProbe).t - $from - $clock.Elapsed.TotalSeconds, 2)
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "watch-keys-playing-$($skip.key)"; overPassed = $over; jumped = $jumped })
            if (-not $jumped) { Problem "watch-keys-playing-$($skip.key): $over s over the time passed, expected $($skip.bounds)" }
        }

        # f. Held right: one key for each action, then back to t0. In `finally`: a key left down would keep repeating.
        $from = [double](Get-WatchProbe).t
        $actionsMark = Get-Count -App $app -Msg 'action'
        $rightMark = Get-DispatchedOf -App $app -Key 'ArrowRight'
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        $series = New-Object System.Collections.Generic.List[object]
        $series.Add([pscustomobject]@{ s = 0; dt = 0 })
        Note 'injected right, held for 1200 ms'
        try {
            Send-KeyDown -Vk $vks['right']
            while ($clock.ElapsedMilliseconds -lt 1200) {
                $series.Add([pscustomobject]@{ s = [math]::Round($clock.Elapsed.TotalSeconds, 3); dt = [math]::Round([double](Get-WatchProbe).t - $from, 2) })
                Start-Sleep -Milliseconds 40
            }
        }
        finally { Send-KeyUp -Vk $vks['right'] }
        while ($clock.ElapsedMilliseconds -lt 4000) {
            $series.Add([pscustomobject]@{ s = [math]::Round($clock.Elapsed.TotalSeconds, 3); dt = [math]::Round([double](Get-WatchProbe).t - $from, 2) })
            Start-Sleep -Milliseconds 80
        }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-held-series'; series = $series.ToArray() })
        $heldActions = @(Get-RunEntries -ProcessId $app.Id -Msg 'action' | Select-Object -Skip $actionsMark | Where-Object { $_.data.kind -ceq 'right' }).Count
        [void](Wait-For -Seconds 5 -Condition { ((Get-DispatchedOf -App $app -Key 'ArrowRight') - $rightMark) -ge $heldActions })
        $heldKeys = (Get-DispatchedOf -App $app -Key 'ArrowRight') - $rightMark
        # The player takes a skip about every 0.6 s of the 8 keys a second it gets. Seconds do not count skips, because a skip lands on the key frame at or
        # before its target (3.08 to 9.95 s measured), so the jumps of the series do. A jump never exceeds about 10 s per skip, so a merged one counts for more (17.5 s is 2).
        $heldSkips = 0
        $previous = $null
        foreach ($sample in $series) {
            if ($null -ne $previous) {
                $jump = ($sample.dt - $previous.dt) - ($sample.s - $previous.s)
                if ($jump -gt 1) { $heldSkips += [math]::Max(1, [int][math]::Ceiling(($jump - 0.5) / 10)) }
            }
            $previous = $sample
        }
        $heldOver = [math]::Round((@($series | ForEach-Object { $_.dt - $_.s }) | Measure-Object -Maximum).Maximum, 2)
        if ($heldActions -lt 4) { Problem "watch-keys-held: $heldActions actions of right, expected at least 4" }
        if ($heldKeys -ne $heldActions) { Problem "watch-keys-held: trustedKeyDispatched x$heldKeys for $heldActions actions" }
        if ($heldSkips -lt 3) { Problem "watch-keys-held: $heldSkips skips in the series, at most $heldOver s over the time passed, expected at least 3 skips" }
        # Back in a closed loop, because a left skip can be up to 20 s, so counting the presses does not return to the start.
        $returnMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
        $returnPresses = 0
        while ($returnPresses -lt 12) {
            $now = [double](Get-WatchProbe).t
            if ($now -gt ($t0 + 10)) { $returnKey = 'left' } elseif ($now -lt ($t0 - 10)) { $returnKey = 'right' } else { break }
            Send-Key -Vk $vks[$returnKey]
            $returnPresses++
            [void](Wait-For -Seconds 3 -Condition { [math]::Abs([double](Get-WatchProbe).t - $now) -ge 5 })
        }
        if (-not (Wait-For -Seconds 5 -Condition { ((Get-Count -App $app -Msg 'trustedKeyDispatched') - $returnMark) -ge $returnPresses })) { Problem "watch-keys-held: fewer than $returnPresses trustedKeyDispatched for the way back within 5 s" }
        $returnOffset = [math]::Round([double](Get-WatchProbe).t - $t0, 2)
        if ([math]::Abs($returnOffset) -gt 10) { Problem "watch-keys-held: $returnOffset s from t0 after $returnPresses presses, expected within 10" }
        $watchKeys = [ordered]@{ heldActions = $heldActions; heldKeys = $heldKeys; heldSkips = $heldSkips; heldOverPassed = $heldOver; returnPresses = $returnPresses; returnOffset = $returnOffset }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-held'; result = $watchKeys })
        Note ("held right: {0} actions, {1} trustedKeyDispatched, at most {2} s over the time passed; back in {3} presses, {4} s from t0" -f $heldActions, $heldKeys, $heldOver, $returnPresses, $returnOffset)

        # g. The page asks by itself, the way a foreign page can.
        $before = Get-WatchProbe
        $screensBefore = Get-Count -App $app -Msg 'pageScreen'
        $rejectedBefore = Get-Count -App $app -Msg 'trustedKeyRejected'
        [void](Invoke-PageEvaluate -Expression "window.__msBridge(JSON.stringify({v:1,type:'trustedKey',id:null,payload:{key:'Escape'}}));true")
        if (-not (Wait-For -Seconds 3 -Condition { (Get-Count -App $app -Msg 'trustedKeyRejected') -gt $rejectedBefore })) { Problem 'watch-keys-escape: no trustedKeyRejected within 3 s' }
        Start-Sleep -Milliseconds 500
        $after = Get-WatchProbe
        $rejected = Get-Count -App $app -Msg 'trustedKeyRejected'
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'watch-keys-escape'; rejected = $rejected; keydownBefore = $before.keydown; keydownAfter = $after.keydown })
        if ($rejected -ne 1) { Problem "watch-keys-escape: trustedKeyRejected x$rejected in the run, expected 1" }
        if ($after.keydown -ne $before.keydown) { Problem "watch-keys-escape: keydown went from $($before.keydown) to $($after.keydown)" }
        if ((Get-Count -App $app -Msg 'pageScreen') -ne $screensBefore) { Problem 'watch-keys-escape: a new pageScreen' }

        # h. The player's keys are the only ones expected here. Open-Address reads this document's silence, and step 16 reads the next one's.
        $dispatchedHere = (Get-Count -App $app -Msg 'trustedKeyDispatched') - $dispatchedStart
        if ($after.keydown -ne $dispatchedHere) { Problem "watch-keys: the page saw keydown x$($after.keydown) for $dispatchedHere trustedKeyDispatched" }
        [void](Invoke-PageEvaluate -Expression 'console.info.msKeydown=0;true')
        Open-BrowseWithCards -Window $window -Step 'watch-keys-end'
        $watchKeysRan = $true
    }

    # 15. The prompts of an episode, only on request, because this step seeks on the real account.
    Enter-Step -Id '15' -Title 'episode prompts'
    $episodePromptsRan = $false
    $promptResult = [ordered]@{ requested = [bool]$EpisodePrompts; intro = $null; next = $null }
    if (-not $EpisodePrompts) {
        Note 'episode-prompts: not applicable, no -EpisodePrompts'
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'episode-prompts'; notApplicable = 'the run has no -EpisodePrompts' })
    }
    else {
        [void](Wait-For -Seconds 8 -Condition { try { (Invoke-PageEvaluate -Expression "!!document.querySelector('a[data-uia=""progress-card""]')") -eq $true } catch { $false } })
        $promptJbv = Invoke-PageEvaluate -Expression $ProgressCardJbvExpression
        if ([string]::IsNullOrEmpty($promptJbv)) { $promptGaps.Add('no progress-card, so no title starts') }
        else {
            # a. The card's episode and where it stands. A film has neither control, and /title is the second look for a season list.
            $probe = Open-PromptEpisode -App $app -Window $window -Path "/watch/$promptJbv" -Step 'prompts-open'
            $cardEpisode = Get-EpisodeNumber
            $cardStart = [double]$probe.t
            if ($cardEpisode.Length -eq 0) { throw 'prompts-open: no episode number in the address' }
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompts-open'; start = $cardStart; probe = $probe })
            $isSeries = Test-SeriesControls -Window $window
            if (-not $isSeries) {
                $screensBefore = Get-Count -App $app -Msg 'pageScreen'
                Open-Address -Path "/title/$promptJbv" -Step 'prompts-title'
                Wait-PageScreen -App $app -Before $screensBefore -Name 'title' -Step 'prompts-title'
                $isSeries = Wait-For -Seconds 8 -Condition { try { Confirm-Recorder; (Invoke-PageEvaluate -Expression "!!document.querySelector('[data-uia=""dropdown-toggle""]')") -eq $true } catch { $false } }
                if ($isSeries) { [void](Open-PromptEpisode -App $app -Window $window -Path "/watch/$cardEpisode" -Step 'prompts-reopen') }
            }
            if (-not $isSeries) { $promptGaps.Add('the title of the progress-card is not a series') }
            elseif ((Invoke-PageEvaluate -Expression $PlayerApiExpression) -ne $true) { $promptGaps.Add('the player API for the seek is missing') }
            else {
                # b. The intro. The start is read before the first seek, and everything after that seek ends in the way back.
                $introOnCard = $IntroEpisodeId.Length -eq 0 -or $IntroEpisodeId -ceq $cardEpisode
                $introEpisode = if ($introOnCard) { $cardEpisode } else { $IntroEpisodeId }
                $introStart = $cardStart
                if (-not $introOnCard) { $introStart = [double](Open-PromptEpisode -App $app -Window $window -Path "/watch/$introEpisode" -Step 'prompts-intro-open').t }
                Install-PromptWatch -Selector $SkipSelector -Guarded $false -SeekBack $introStart
                try {
                    $deliveredMark = Get-Count -App $app -Msg 'pageActionDelivered'
                    $dispatchedMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
                    $found = $false
                    # The 2.2 s count from the landing: an episode with nothing buffered can take longer than that to reach the target. The samples say why a scan found nothing.
                    $scan = New-Object System.Collections.Generic.List[object]
                    # No capture on this part, so the scan stays out of the credits of a short episode: their countdown would start the next episode. NaN comes back as null.
                    $introDuration = Invoke-PageEvaluate -Expression $VideoDurationExpression
                    $durationKnown = $null -ne $introDuration -and [double]$introDuration -gt 0
                    $scanLast = if ($durationKnown) { [math]::Min($IntroScanLastSeconds, [double]$introDuration - $NextScanStopFromEndSeconds) } else { -1 }
                    for ($at = 0; $at -le $scanLast -and -not $found; $at += $IntroScanStepSeconds) {
                        if (-not (Invoke-PlayerSeek -Seconds $at)) { throw 'prompts-intro: the seek failed' }
                        [void](Wait-For -Seconds 6 -Condition { $landing = Get-WatchProbe; $landing.readyState -ge 3 -and (Test-Near -Value ([double]$landing.t) -Target $at -Tolerance 12) })
                        $found = Wait-PromptSeen -Seconds $PromptScanStepWaitSeconds -Step 'prompts-intro'
                        $landing = Get-WatchProbe
                        $scan.Add([pscustomobject]@{ at = $at; t = $landing.t; readyState = $landing.readyState; inDom = (Get-PromptState).inDom; seen = $found })
                    }
                    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompt-intro-scan'; duration = $introDuration; scanLast = $scanLast; samples = $scan.ToArray() })
                    if (-not $found) {
                        if ($durationKnown) { $promptGaps.Add("no intro button in the first $([math]::Max(0, $scanLast)) s of the episode") }
                        else { $promptGaps.Add('the duration of the episode is unknown, so the intro scan did not run') }
                        $promptResult['intro'] = [ordered]@{ ran = $false; steps = $scan.Count }
                    }
                    else {
                        $ringed = Wait-For -Seconds 1.5 -Condition { $null -ne (Get-PromptState).ringAt }
                        $state = Get-PromptState
                        Save-Evidence -Stage 'prompt-intro' -Window $window -Extra @{ prompt = $state }
                        if (-not $ringed) { Problem 'prompts-intro: no ring on the button within 1.5 s' }
                        elseif ([double]$state.ringMs -gt 1000) { Problem "prompts-intro: the ring came $($state.ringMs) ms after the button, expected within 1000" }
                        if ($state.rings -ne 1 -or [string]$state.ringUia -notlike 'player-skip-*') { Problem "prompts-intro: rings $($state.rings), on $($state.ringUia), expected 1 on the button" }
                        if ($state.clicks -ne 0) { Problem "prompts-intro: $($state.clicks) clicks on the button with no OK" }
                        Assert-PromptBox -State $state -Step 'prompts-intro'
                        if ((Get-Count -App $app -Msg 'pageActionDelivered') -ne $deliveredMark) { Problem 'prompts-intro: a delivery before OK' }
                        if ((Get-Count -App $app -Msg 'trustedKeyDispatched') -ne $dispatchedMark) { Problem 'prompts-intro: a trustedKeyDispatched before OK' }
                        $before = Get-WatchProbe
                        $clock = [System.Diagnostics.Stopwatch]::StartNew()
                        Press-WatchKey -App $app -Key 'ok' -Step 'prompts-intro-ok'
                        $skipped = Wait-For -Seconds 5 -Condition { ([double](Get-WatchProbe).t - [double]$before.t - $clock.Elapsed.TotalSeconds) -gt 1 }
                        $gone = Wait-For -Seconds 5 -Condition { (Get-PromptState).visible -eq $false }
                        $after = Get-WatchProbe
                        $state = Get-PromptState
                        $overPassed = [math]::Round([double]$after.t - [double]$before.t - $clock.Elapsed.TotalSeconds, 2)
                        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompt-intro-ok'; before = $before; after = $after; overPassed = $overPassed; gone = $gone; prompt = $state })
                        if (-not $skipped) { Problem "prompts-intro-ok: t is $overPassed s over the time passed, expected a skip" }
                        if (-not $gone) { Problem 'prompts-intro-ok: the button is still there 5 s after the skip' }
                        if ($after.paused -ne $before.paused) { Problem "prompts-intro-ok: paused went from $($before.paused) to $($after.paused)" }
                        if ($after.keydown -ne $before.keydown) { Problem "prompts-intro-ok: keydown went from $($before.keydown) to $($after.keydown)" }
                        if ($state.clicks -ne 1) { Problem "prompts-intro-ok: $($state.clicks) clicks on the button, expected 1" }
                        Assert-PromptEnd -App $app -Step 'prompts-intro'
                        $promptResult['intro'] = [ordered]@{ ran = $true; ringMs = $state.ringMs; overPassed = $overPassed }
                        $episodePromptsRan = $true
                    }
                }
                finally { Restore-EpisodePosition -App $app -Window $window -Episode $introEpisode -Start $introStart -Step 'prompts-intro-return' }

                # c. The next episode. Everything from the first seek on is on the card's episode, under the capture and the timer on the page.
                $nextRead = [double](Open-PromptEpisode -App $app -Window $window -Path "/watch/$cardEpisode" -Step 'prompts-next-open').t
                Install-PromptWatch -Selector $NextSelector -Guarded $true -SeekBack $cardStart
                try {
                    $deliveredMark = Get-Count -App $app -Msg 'pageActionDelivered'
                    $dispatchedMark = Get-Count -App $app -Msg 'trustedKeyDispatched'
                    $keydownMark = (Get-WatchProbe).keydown
                    $duration = [double](Invoke-PageEvaluate -Expression $VideoDurationExpression)
                    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompts-next-start'; start = $cardStart; readAgain = $nextRead; duration = $duration })
                    $at = [math]::Max(0, [math]::Floor($duration - $NextScanFromEndSeconds))
                    $found = $null -ne (Get-PromptState).seenAt
                    while (-not $found -and $at -le ($duration - $NextScanStopFromEndSeconds)) {
                        if (-not (Invoke-PlayerSeek -Seconds $at)) { throw 'prompts-next: the seek failed' }
                        $found = Wait-PromptSeen -Seconds $PromptScanStepWaitSeconds -Step 'prompts-next'
                        $at += $IntroScanStepSeconds
                    }
                    if (-not $found) {
                        $promptGaps.Add('no next-episode button near the end of the episode')
                        $promptResult['next'] = [ordered]@{ ran = $false; duration = $duration }
                    }
                    else {
                        # From here the button's 4 s run: no log reads before the credits, only what the page can answer at once.
                        try {
                            $ringed = Wait-For -Seconds 2 -Condition { $null -ne (Get-PromptState).ringAt }
                            $ringState = Get-PromptState
                            Save-Evidence -Stage 'prompt-next' -Window $window -Extra @{ prompt = $ringState }
                            Note 'injected ok, prompts-next-ok'
                            Send-Key -Vk $vks['ok']
                            [void](Wait-For -Seconds 1 -Condition { (Get-PromptState).intercepted -ge 1 })
                            $okState = Get-PromptState
                        }
                        finally {
                            try { [void](Invoke-PageEvaluate -Expression 'console.info.msCredits(false)') }
                            catch { Problem "prompts-next: the probe's click on the credits failed: $($_.Exception.Message)" }
                        }
                        [void](Wait-For -Seconds 1 -Condition { (Get-PromptState).visible -eq $false })
                        $state = Get-PromptState
                        $sameEpisode = (Get-EpisodeNumber) -ceq $cardEpisode
                        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'prompt-next-ok'; ring = $ringState; ok = $okState; end = $state; sameEpisode = $sameEpisode })
                        if (-not $ringed) { Problem 'prompts-next: no ring on the button within 2 s' }
                        elseif ([double]$ringState.ringMs -gt 2000) { Problem "prompts-next: the ring came $($ringState.ringMs) ms after the button, expected within 2000" }
                        if ($ringState.rings -ne 1 -or [string]$ringState.ringUia -notlike 'next-episode-seamless-button*') { Problem "prompts-next: rings $($ringState.rings), on $($ringState.ringUia), expected 1 on the button" }
                        if ($ringState.clicks -ne 0) { Problem "prompts-next: $($ringState.clicks) clicks on the button with no OK" }
                        Assert-PromptBox -State $ringState -Step 'prompts-next'
                        if ($okState.intercepted -ne 1 -or [string]$okState.interceptedUia -notlike 'next-episode-seamless-button*') { Problem "prompts-next-ok: $($okState.intercepted) caught clicks, on $($okState.interceptedUia), expected 1 on the button" }
                        if ($state.creditsAuto -eq $true) { Problem 'prompts-next: the timer on the page had to end the button, so this script was too slow' }
                        if ($null -eq $state.creditsMs -or [double]$state.creditsMs -gt 4000) { Problem "prompts-next: the credits were clicked $($state.creditsMs) ms after the button, expected within 4000" }
                        if ($state.visible -ne $false) { Problem 'prompts-next: the button is still there 1 s after the click on the credits' }
                        if (-not $sameEpisode) { Problem 'prompts-next-ok: the address changed' }
                        Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredMark -Step 'prompts-next-ok'
                        if ((Get-Count -App $app -Msg 'trustedKeyDispatched') -ne $dispatchedMark) { Problem 'prompts-next-ok: a trustedKeyDispatched' }
                        if ((Get-WatchProbe).keydown -ne $keydownMark) { Problem "prompts-next-ok: keydown went from $keydownMark to $((Get-WatchProbe).keydown)" }
                        Assert-PromptEnd -App $app -Step 'prompts-next'
                        $promptResult['next'] = [ordered]@{ ran = $true; ringMs = $ringState.ringMs; creditsMs = $state.creditsMs; duration = $duration }
                        $episodePromptsRan = $true
                    }
                }
                # d. Back to the start of this step: the position read again in c can already hold the seconds played in a and b.
                finally { Restore-EpisodePosition -App $app -Window $window -Episode $cardEpisode -Start $cardStart -Step 'prompts-next-return' }
            }
            Clear-PageKeydown
            Open-BrowseWithCards -Window $window -Step 'prompts-end'
        }
        foreach ($gap in $promptGaps) { Note "episode-prompts: not applicable: $gap" }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'episode-prompts'; ran = $episodePromptsRan; gaps = @($promptGaps); result = $promptResult })
    }

    # 16. Home and the page's silence.
    Enter-Step -Id '16' -Title 'Home'
    $changesMark = Get-Count -App $app -Msg 'appStateChanged'
    Note 'injected home'
    Send-Key -Vk $vks['home']
    if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesMark | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem 'Home: no appStateChanged foreground>background within 5 s' }
    Start-Sleep -Milliseconds 500
    $finalFacts = Get-PageFacts
    Note ("final: [MediaStation] entries {0}, keydown {1}, webdriver {2}" -f $finalFacts.entries, $finalFacts.keydown, $finalFacts.webdriver)
    if ($finalFacts.recorder -ne $true) { Problem 'the recorder is gone: the page got a new document during the run' }
    if ($finalFacts.entries -ne 0) { Problem "console.info got [MediaStation] x$($finalFacts.entries)" }
    if ($finalFacts.keydown -ne 0) { Problem "the page saw keydown x$($finalFacts.keydown)" }
    if ($finalFacts.webdriver -ne $false) { Problem 'navigator.webdriver is not false' }
    Assert-Levels -Entries @(Get-RunEntries -ProcessId $app.Id)
    # `$allowed` holds for the whole run, so the one rejection of step 14g is counted here too.
    $rejectedExpected = if ($watchKeysRan) { 1 } else { 0 }
    $rejectedInRun = Get-Count -App $app -Msg 'trustedKeyRejected'
    if ($rejectedInRun -ne $rejectedExpected) { Problem "trustedKeyRejected x$rejectedInRun in the run, expected $rejectedExpected" }
    # `$allowed` holds for the whole run too: the only `pauseResolved` warning is the timeout of the busy page in step 13f.
    $pauseWarnings = @(Get-RunEntries -ProcessId $app.Id -Msg 'pauseResolved' | Where-Object { $_.level -ceq 'warn' } | ForEach-Object { [string]$_.data.outcome })
    if (($pauseWarnings -join ',') -cne 'timeout') { Problem "pauseResolved warnings [$($pauseWarnings -join ', ')] in the run, expected one timeout" }
    $summary = [ordered]@{ entries = $finalFacts.entries; keydown = $finalFacts.keydown; webdriver = $finalFacts.webdriver; rtt = $rtt; lastDeliveredAfterReleaseMs = $lastDelayMs; openedMs = $openedMs; cursor = @{ still = $stillHandle; moved = $movedHandle; again = $againHandle }; mouseOpened = $mouseOpened; backDeadlineExitMs = $backExitMs; backWatchRan = $backWatchRan; watchKeysRan = $watchKeysRan; watchKeys = $watchKeys; episodePromptsRan = $episodePromptsRan; episodePrompts = $promptResult; episodePromptGaps = @($promptGaps) }

    # 17. Restart on the same copy, whose key has to survive it, and at the very end a copy without a session.
    Enter-Step -Id '17' -Title 'restart'
    [void]$app.CloseMainWindow()
    if (-not $app.WaitForExit(15000)) { throw 'restart: the app did not close within 15 s' }
    if (-not (Wait-For -Seconds 15 -Condition { (Get-ProfileProcesses).Count -eq 0 })) { Stop-Profile }
    Start-Run -Exe (Join-Path $installApp (Split-Path -Leaf $MediaStation))
    Start-Sleep -Seconds 2
    $shell = Get-ShellHandle -App $app
    Set-Front -Handle $shell
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "restart: the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'restart: no appWindowAttached within 30s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { Stop-NotApplicable "restart: no pageHello within ${HelloSeconds}s" }
    if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { Stop-NotApplicable 'restart: no cdpConnected within 15s' }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)
    $startScreen = Wait-GateOrBrowse
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'restart-screen'; screen = $startScreen })
    $summary['restartScreen'] = $startScreen
    if ($gateRan) {
        # Since step 13 exists the start has drawn no gate on any run, with or without the /watch of 13d (DW-89); the cause is not known, and the key has to survive either way.
        if ($startScreen -eq 'gate') {
            Wait-GateTiles -Step 'restart'
            Start-Sleep -Seconds 3
            $state = Get-State
        }
        else {
            Note 'restart: no gate on the start, so the probe opens /profiles'
            $state = Open-Gate -Step 'restart'
        }
        Assert-GateRing -State $state -Index 1 -Step 'restart'
        if ($state.keyIndex -ne 1) { Problem "restart: the key points to tile $($state.keyIndex), expected 1" }
    }

    # The copy loses its session, which this check never does to the real profile.
    if ((Split-Path -Leaf $profileDir) -cne $AppId) { throw "Refusing to clear the cookies of $profileDir." }
    Note 'probe: the cookies of the copy are cleared'
    Invoke-ProbeCommand -Method 'Network.clearBrowserCookies' -Parameters @{}
    $screensBefore = Get-Count -App $app -Msg 'pageScreen'
    Open-Address -Path '/browse' -Step 'login'
    Wait-PageScreen -App $app -Before $screensBefore -Name 'error' -Step 'login'
    if (-not (Wait-For -Seconds 5 -Condition { try { Confirm-Recorder; (Get-State).ringCount -ge 1 } catch { $false } })) { Problem 'login: no ring within 5 s of pageScreen error' }
    $state = Get-State
    Assert-Ring -State $state -Step 'login'
    if ($state.uia -cne 'continue-button') { Problem "login: the ring is on $($state.uia), expected continue-button" }
    if ($state.activeInField -eq $true) { Problem "login: the field $($state.activeUia) has focus" }
    Save-Evidence -Stage 'ring-login' -Window $window
    Assert-PageSilent -Step 'login'
    Assert-Levels -Entries @(Get-RunEntries -ProcessId $app.Id)
}
catch {
    $script:stoppedIn = $script:currentStep
    if ($script:notApplicable.Length -eq 0) { Add-ProblemRecord -Abort -Message ('run aborted: ' + $_.Exception.Message) }
}
finally {
    # Problems of the cleanup belong to no step, so they always count.
    $script:currentStep = 'cleanup'
    try {
        # Its own catch: after a failed close the loop below still stops the app, and the profile copy still goes.
        try {
            if ($null -ne $app -and -not $app.HasExited) {
                [void]$app.CloseMainWindow()
                if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
            }
        }
        catch { Add-ProblemRecord -Message ('cleanup: ' + $_.Exception.Message) }
        foreach ($process in @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue)) {
            $path = try { $process.Path } catch { $null }
            if ($null -ne $path -and $path.StartsWith($installApp, [StringComparison]::OrdinalIgnoreCase)) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
        }
        Remove-TestProfile
    }
    catch { Add-ProblemRecord -Message ('cleanup: ' + $_.Exception.Message) }
    finally {
        if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
    }
    if (Test-Path -LiteralPath $installRoot) {
        [void](Wait-For -Seconds 15 -Condition { Remove-Item -LiteralPath $installRoot -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $installRoot) })
        if (Test-Path -LiteralPath $installRoot) { Note "install copy left behind: $installRoot" }
    }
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
$verdict = Get-DpadVerdict -Problems $problems.ToArray() -Excluded $ExcludedSteps -Entered $enteredSteps.ToArray() -StoppedIn $script:stoppedIn -NotApplicable $script:notApplicable -NoGate $script:noGate -PromptGaps $promptGaps.ToArray()
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; code = $verdict.code; notApplicable = $script:notApplicable; noGate = $script:noGate; problems = @($verdict.counted); excluded = @($verdict.excluded); results = $summary })

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
$color = @{ 'FAIL' = 'Red'; 'not applicable' = 'Yellow'; 'PASS' = 'Green' }[$verdict.status]
if ($verdict.code -ne 0) { Write-Host $verdict.headline -ForegroundColor $color }
else {
    $promptWords = if ($episodePromptsRan) { 'the ring stood on the skip and next-episode buttons with no key, OK used each one with no trusted key and paused again once they were gone, the click on the next episode stopped at the probe, and the account went back to its episode and position' } else { 'the episode prompts did not run (no -EpisodePrompts)' }
    $restartWords = if ($startScreen -ceq 'gate') { 'a restart' } else { 'a restart that drew no gate of its own, so on /profiles of the probe' }
    $watchWords = if ($watchKeysRan) { 'on /watch OK paused and resumed, the side arrows skipped 10 s, a held arrow sent one key per action and skipped at least 3 times, up and down did nothing and the page got no key outside the list' } else { 'the keys on /watch did not run (no progress-card)' }
    $backWords = if ($backWatchRan) { 'the modal, the title, the search and the player' } else { 'the modal, the title and the search (no progress-card, so the player did not run)' }
    if ($ExcludedSteps.Count -eq 0) {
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
        $kept = @(Get-PassClaims -Claims $claims -Excluded $ExcludedSteps)
        $passWords = 'on the steps that are not excluded, {0}. Excluded, so not claimed here: {1}' -f ($kept -join '; '), $verdict.excludedNames
    }
    Write-Host ('{0}: {1}' -f $verdict.headline, $passWords) -ForegroundColor $color
}
$verdict.counted | ForEach-Object { Write-Host ('  - ' + $_) }
$verdict.reasons | ForEach-Object { Write-Host ('  not applicable: ' + $_) }
$verdict.excludedLines | ForEach-Object { Write-Host ('  ' + $_) -ForegroundColor DarkYellow }
exit $verdict.code
