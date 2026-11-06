---
title: 'Kafelek po wyjściu z `/watch` na `/browse` nie mówi „wstrzymane”, gdy nic nie jest wstrzymane'
type: 'bugfix'
ticket: '29'
created: '2026-11-06'
status: done
baseline_revision: 'c495ce143c1c86869157e5ff018cf9a7a06b3568'
route: 'full'
route_source: 'auto'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      On a `/watch` document loaded from its address (`location.assign`, a reload, a direct link), the Netflix driver's `playbackInfo` gives `null`, so no `playback` and no `media` fact goes and the tile never names the paused title (R14).
    evidence: |-
      Ran on UM760 2026-11-06 (story 7.29). In every `tools/check-netflix-pause.ps1` run of the day, steps 2 to 8 (/watch opened with `location.assign`) logged no `pagePlayback` and no `pageMedia`; the log of 2026-11-06 has none before step 9c2, the one of 2026-11-05 has 24 up to 19:09. A read-only probe (booleans only) on that /watch: `netflix.appContext.state.playerApp.getState().videoPlayer.videoMetadata` has 1 entry, but the id in the address is not its key (`idIsKey: false`), so `videoMetadata[id]` is `undefined`. On /watch routed inside the /browse document (step 9c2, `history.pushState` with the same card id) the key matches (`idIsKey: true`, type `show`, a title) and facts came at once. Likely Netflix swaps the address to the episode id while the metadata stays keyed by the requested id. Not fixed here: outside DW-118. How a D-pad user reaches /watch (modal `play-button`, a card click) and whether those routes hit the same miss is not measured.
    location: >-
      web/page/drivers/netflix/driver.ts, playbackInfo (`videoMetadata[id]` with `id` from the address)
    severity: medium
  - summary: >-
      Home within about 1 s of Back from a playing `/watch` can bring the title back: the playback observer's final `paused` fact (with the title) can reach the Orchestrator after the `pauseResult {position: null}` that cleared it.
    evidence: |-
      `web/page/runtime/playback.ts` `finish()` sends `{...last, state: 'paused'}` when `last.state` was `playing`, at the next check (timer `PLAYBACK_CHECK_MS` = 1000 ms; the `pause` event of a removed `<video>` does not reach the capture listener on `document`). `OnPagePlayback` accepts a fact in `Background`, so a fact after the null answer sets `contentTitle` again. Found by the 7.29 review (edge-case lens), not reproduced live: the 9c2 step pauses the video before Back, so it never has a playing `last`. Pre-existing ordering, not caused by 7.29; a fix needs either the runtime to flush the observer before `pauseResult` or the Orchestrator to ignore title facts after a null answer.
    location: >-
      web/page/runtime/playback.ts:48-51; src/MediaStation.Core/Orchestrator/Orchestrator.ContentTitle.cs OnPagePlayback
    severity: low
---

<intent-contract>

## Intent

**Problem:** DW-118, R14. `pause()` on `/browse` with a preview `<video>` answers the preview's position (`web/page/runtime/pause.ts:101`), so `OnPauseAnswered` (`Orchestrator.Leave.cs:104`) keeps the content title and the tile says „W tle · <tytuł>, wstrzymane” although nothing is paused. Off `/watch` the playback observer sends no fact (driver `playbackInfo` gives `null`), so no other signal clears it.

**Approach:** In a service with `holdsPause`, a `pauseResult` off the playback address (`holdsPause` gives `false`) has `position: null`, so the Orchestrator forgets the title by the path it already has for a page without `<video>`. `paused` and stopping the preview stay as they are; a runtime without `holdsPause` answers as today. No new `screen` signal (user decision 2026-11-05). Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`, checked 2026-11-06).

## Boundaries & Constraints

**Always:**
- `position` is the content's position: the first `<video>`'s `currentTime` only when the service has no `holdsPause` or `holdsPause` gives `true`; otherwise `null`. `stopAll` and the `paused` value are unchanged in every case, and the hold arms exactly as today.
- AD-7 gets the sentence that `position` is the content's position and is `null` off the playback address of a service with `holdsPause`; the AD-7 "Tytuł na kafelku" bullet stops listing the `/browse` preview as a known limitation and lists this case among the ones that clear the title.
- The live step follows the check's rules: titles and ids stay in variables (the secrets scan), the probe alone touches the player, the account's position goes back before the page leaves `/watch`, and `foreground.lock` is waited for as today.

**Never:**
- No new message, no `screen` to the Orchestrator, no change to `Orchestrator.Leave.cs` logic, `BrowserHost`, contracts or schemas.
- No change to `tools/check-netflix-dpad.ps1` (entries 26–28 own it).
- No `Runtime.enable` anywhere; no title, id or tile text with a title in `measurements.jsonl`, the console or the log.
- No `play-button` click on the real account (it once started an episode at 0, `check-netflix-dpad.ps1:110-111`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Playback address | Netflix-like driver, `/watch/1`, playing video at 12.5 | `{paused: true, position: 12.5}`, video stopped | — |
| Off the address, preview | driver with `holdsPause`, `/browse`, playing preview | `{paused: true, position: null}`, preview `pause()` called once, no hold enforcement after it (as today) | — |
| Off the address, preview did not stop | as above, `pause()` does nothing | `{paused: false, position: null}` | — |
| No `holdsPause` | driver `undefined` or `{}`, `/browse`, video at 12.5 | `{paused: true, position: 12.5}` (unchanged) | — |
| No `<video>` | any | `{paused: true, position: null}` (unchanged) | — |
| `holdsPause` throws | driver throws, video present | throws on, `deliver` answers `error` (as today) | — |
| Orchestrator | title X, Home, `pauseResult {position: null}` | title `null`, snapshot, leave released | existing tests |

</intent-contract>

## Code Map

- `web/page/runtime/pause.ts:93-101` -- `pause()`. `onHoldAddress()` at :45; today it is called only when a video exists (`arm(found.length > 0 && onHoldAddress())`). Call `holdsPause` at most once per `pause()` and reuse the value for both the arm and the position. Update the header comment (:1-4) with the position rule.
- `web/page/runtime/pause.test.ts` -- `fakeWindow(pathname)`, `fakeVideo`, `holds` (:61). Existing `/watch` position test :72, no-`holdsPause` test :135. Add the matrix rows in `describe('pause')`.
- `web/page/drivers/netflix/watch-keys.test.ts:221-227`, `page-error.test.ts:496` -- pattern of a runtime-level test with the real Netflix driver reading `pauseResult` from `sent`. Add one test: `/browse` with a `<video>`, `pause` → payload `{paused: true, position: null}`.
- `web/page/runtime/bundle.dom.test.ts:397-410` -- `/watch` answer `position: 0`; must stay green unchanged.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:97-105` and `Orchestrator.ContentTitle.cs:25-27` -- doc comments only: `Position` `null` also means off the playback address of a service with `holdsPause`.
- `tests/MediaStation.Core.Tests/OrchestratorPlaybackTests.cs:231` `Home_from_watch_keeps_the_title_through_a_pause_with_a_position`, `:269` `Pause_answer_without_a_position_forgets_the_title_and_still_releases_the_leave`, `:282`, `:295` -- already cover the C# half of `verify`; no change.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:209` (`pause` row) and `:239` ("Tytuł na kafelku", "Znane ograniczenia") -- AD-7 text.
- `tools/check-netflix-pause.ps1` -- the live step. Helpers to reuse: `Open-Path`, `Get-Probe`/`$ProbeExpression`, `Restore-Position` (overwrites `$script:restored`: keep step 9's value for the summary), `Wait-Hidden`, `Resume-FromTile`, `Wait-BrowseDocument`, `Get-KeyCode` (add `back` to the preflight kinds at :1240), `Invoke-Cdp`/`Get-PageWebSocket` (tile Edge, port 9235), `Start-Run` (:729), `Save-Evidence`, `Add-Secret`. Step 2's chosen card is `$card` after the `break` (:1324): keep it as `$chosenCard`. Step 3 is :1336-1362, 9c :1695-1745, 9d starts :1747 and reads `$entriesMark` from 9c, so the new step must not overwrite it. SelfTest cases :371+, summary :1795, verdict text :1876.
- `src/MediaStation.App/Shell/ShellWindow.xaml.cs:39` -- the Shell's WebView2 environment has no options, so `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` applies; `ShellOrigin.Host` is `shell.mediastation.example`. `web/shell/src/Tile.tsx`, `tileView.ts:30-31` -- a tile line with a title has `.tile__title`; without one it is the text „W tle · wstrzymane”; `.tile__name` is the tile's `title` (`Netflix pause check`).

## Tasks & Acceptance

**Execution:**
- [x] `web/page/runtime/pause.ts` -- position rule above -- DW-118.
- [x] `web/page/runtime/pause.test.ts`, `web/page/drivers/netflix/watch-keys.test.ts` (or a sibling test file of that folder) -- matrix rows plus the real-driver `/browse` test -- `verify`.
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs`, `Orchestrator.ContentTitle.cs` -- doc comments.
- [x] `architecture-mediastation.md` -- AD-7 sentence and the "Tytuł na kafelku" bullet.
- [x] `tools/check-netflix-pause.ps1` -- Shell read and step 9c2 (Design Notes), pure scoring functions with `-SelfTest` cases, header steps list, summary and verdict.
- [x] Publish Release and run the check on this machine; record evidence in Verification.

**Acceptance Criteria:**
- Given `npm run contracts`, `npm run typecheck`, `npm test` in `web/`, when they run, then all pass, including the new rows.
- Given `dotnet build MediaStation.slnx -c Release` and `dotnet test --solution MediaStation.slnx -c Release --no-build`, when they run, then all pass with the named title tests green.
- Given `check-netflix-pause.ps1 -SelfTest`, when it runs, then it passes, including failing cases for a tile with a title after step 9c2 and for a missing title after step 3.
- Given a published build and a Netflix session, when `check-netflix-pause.ps1` runs, then step 3 reads the check's tile with a content title, step 9c2 reads it as „W tle · wstrzymane” with no `.tile__title`, and the run exits 0; with no session it exits 2 with the reason, and with no preview or no same-document return the summary has `browseTitleRan: false` with the reason and the verdict says it.

## Implementation Notes

- Machine: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06.
- `pause.ts`: `holdsPause` is read once per `pause()` (`onAddress = holding && found.length > 0 && onHoldAddress()`), and the same value arms the hold and decides the position. With `holdsPause` and `onAddress` false the answer is `{ paused, position: null }`; `stopAll`, `paused` and the arm are as before. With no video `holdsPause` is still not called, as before. A throw from `holdsPause` still leaves `pause()` before the arm, as before.
- Tests: `pause.test.ts` gets 5 cases in `describe('pause')` (preview off the address, preview that did not stop, no driver / no `holdsPause`, one `holdsPause` call, `holdsPause` throws). `watch-keys.test.ts` gets the real-driver case on `/browse` with a playing preview at 12.5. With the old `pause.ts` the 3 new position cases fail and the rest pass.
- C# changes only doc comments (`OnPauseAnswered`, `ForgetContentTitle`). AD-7: the `pause` row says `position` is the content's position and `null` off the playback address of a service with `holdsPause`; the "Tytuł na kafelku" bullet lists that case among the ones that clear the title and drops it from the known limitations.
- Shell read: CDP worked; the UI Automation fallback was not needed. `AreDevToolsEnabled = false` does not block `--remote-debugging-port` from `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS`. The tile's Edge never had port 9236: the check tests the profile's command lines after the start (`shell-read` record, `tileHasShellPort: false` in every run) and calls it a problem otherwise. The variable is set in the process environment just before `Start-Process`, cleared right after it and again in `finally`. Preflight stops on port 9236 in use or the variable already set.
- `Read-ShellTile` returns `found`, `background`, `titled`, `untitled` and nothing else; `Wait-ShellTile` polls it for at most 5 s. The tile name goes into the expression as a JSON literal.
- The probe (`$ProbeExpression`) gains `onWatch` (address) and `view` (`[data-uia="watch-video"]`). Step 9c2 counts the title as playing only with both, so an address changed by `pushState` that the page did not route, over a playing `/browse` preview, is not taken for the title.
- 9c2 reuses the account position of step 2 (`$accountStart`), not a fresh read: anything that played in 9c2 goes back to that position, in the step or in `finally`. `$script:restored` keeps step 9's record for the summary; 9c2's own restore is `browseTitle.restore`.
- `Get-BrowseTitleGaps` stops at the first broken link (`no usable start`, `Back did not reach /browse`), because the later links did not run.
- Finding outside this ticket: on a `/watch` loaded from its address the driver's `playbackInfo` gives `null` (frontmatter `deferred`). So step 3's counter-case had no fact with a title in every run today (`titleBefore: false`, no problem by the plan's rule). The 9c2 counter-read below covers it.

## Plan Change Log

- Verification-driven addition (2026-11-06, ran on UM760). In every live run, step 3 had no `pagePlayback` with a title before Home (deferred finding above), so the plan's counter-case could not run there. Without it, the 9c2 read would be the only one, and it could pass on a tile that never had a title.
  - Added to 9c2, between (3) and the restore: Home on `/watch` in the same document. Within 5 s the tile must have `.tile__title` (`Get-ShellTileProblems -Kind home`), screenshot `shell-watch.png`, back from the tile. Missing → gap `no Home on /watch before the way out`.
  - Step 3 is kept as the plan says: it scores a title only after a fact with one.
  - The acceptance clause "step 3 reads the check's tile with a content title" did not hold live (no fact on that /watch). The same read, a title on this check's tile after Home on /watch, holds in 9c2 instead, and it held in the final run.
  - KEEP: 9c2's order (1)-(6), its gaps and the `reloadRan` pattern; the read after `/browse` must see no `.tile__title` and the line \u201eW tle \u00b7 wstrzymane\u201d.

## Review Triage Log

### 2026-11-06 — Review pass
- verdicts: 26 findings — high 0, medium 0, low 15, false 11, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind: the tile still says „wstrzymane” with nothing paused — R14 and the ticket make the untitled line from epic-home-screen the target („bez znanego tytułu zostaje linia dotychczasowa”); DW-118 is about the title, and `tileView.ts:30` renders exactly that line.
  - `[low]` `[patch]` Blind: `ServiceDriver.holdsPause` (`driver.ts:41`) and `PauseControl.pause()` docs do not say that `holdsPause` decides `position` — one clause added to each.
  - `[false]` `[reject]` Blind: the 9c2 restore is recorded and never scored — `Restore-Position` itself runs `Add-Problems (Get-RestoreProblems -Step $record)`, so a failed seek or a large offset is a problem.
  - `[low]` `[reject]` Blind: step 3's tile read never runs live and the AC still names it — it is conditional on a fact with a title (scored correctly when none), the Plan Change Log records it and moves the counter-read to 9c2; the fix would edit this build's plan.
  - `[low]` `[patch]` Blind: an unreadable Shell (`read = $false`) is reported as "the tile is not in the shell" — `Get-ShellTileProblems` checks `read` first and names port 9236; one `-SelfTest` case added.
  - `[low]` `[reject]` Blind: the tile's Edge is checked for the Shell port only once, not after the 9c restart — the relaunched Edge is the same binary with the same inherited environment, so the result cannot differ, and `Read-ShellTile` picks the target by the Shell host anyway; a re-check only adds code.
  - `[low]` `[patch]` Blind: header says `W tle - wstrzymane` with a hyphen — now `W tle · wstrzymane`, as in `$ShellTileTemplate`.
  - `[low]` `[reject]` Blind: literal `\u` escapes in the plan's Change Log — the fix edits this build's plan.
  - `[low]` `[reject]` Blind: the DW-118 resolution names "osobny wpis z planu 7.29" with no DW id, and AD-7 does not list the `playbackInfo` gap — the loop turns the plan's `deferred` item into a ledger entry; the gap is a driver defect, not an architecture limitation.
  - `[false]` `[reject]` Blind: no unit test routes `/watch` → `/browse` in one document, nor `/browse?jbv`, `/title`, `/xx/browse` — `pause()` reads only the address at call time (`onHoldAddress`), which the tests pin, and the driver's language-prefix and path rules are covered in `driver.test.ts:432-441`.
  - `[false]` `[reject]` Blind: the "Najpierw trzymanie" comment describes the wrong order — it explains arm before `stopAll`, which still holds; `holdsPause` was evaluated before `arm` in the old code too (as `arm`'s argument).
  - `[low]` `[defer]` Edge: Home within ~1 s of Back from a playing `/watch` can let the observer's final `paused` fact bring the title back after the null answer — real (`playback.ts:48-51`, `OnPagePlayback` accepts in `Background`), a pre-existing ordering, not reproduced live; the fix needs a runtime flush or an Orchestrator rule. Deferred (frontmatter).
  - `[low]` `[reject]` Edge: `Wait-ShellTile` stops at the first untitled read, with no settle window — in 9c2 the video is paused before Back, so no late fact with a title can exist in the check; a settle window only adds time and code.
  - `[low]` `[patch]` Edge: an unreadable Shell scores as "tile not found" (exit 1 with a wrong reason) — same root cause and fix as the Blind row above.
  - `[low]` `[reject]` Edge: step 3 `titleBefore` can read a fact of an earlier document — unreachable today (no fact on address-opened `/watch` at all) and after that defect is fixed the current playing document sends its own fact; the guard adds a filter.
  - `[low]` `[reject]` Edge: after a `location.assign` fallback, a fact from the SPA attempt can set `titleBefore` — needs a half-routed SPA attempt that played but failed the wait; a filter for a rare false FAIL is more code than it is worth.
  - `[low]` `[patch]` Edge: `$played` from one extra probe — a transient null probe skipped `Restore-Position` on the real account — `$played` now comes from the waits that saw the title playing, the probe only when both failed.
  - `[low]` `[patch]` Edge: the 9c2 `pauseResolved` outcome is never scored, although the plan names `{paused}` — a `Problem` is added when it is not `paused`.
  - `[low]` `[patch]` Verification gap: `Get-BrowseTitleGaps` early returns have no `-SelfTest` case with a realistic shape, and `expect = 1` means ≥ 1 — two cases added that assert the exact single gap.
  - `[false]` `[reject]` Intent: the live step reads the rendered tile, not `AppSnapshot.contentTitle` — the tile is the outer surface and renders the field one to one (`tileView.ts:30-31`); the log has no title by design (AD-13), so the snapshot itself is not observable outside the Shell.
  - `[false]` `[reject]` Intent: `/watch` is reached by a probe `pushState`, not the D-pad — the intent names no path; the same-document return is what makes the check meaningful, and the D-pad route stays in the UM760 acceptance (written in the DW-118 resolution).
  - `[false]` `[reject]` Intent: no preview gives a gap and exit 0, not exit 2 — matches the ticket's "nie dotyczy z powodem" for this step and AGENTS.md (the script's exit code keeps gating regressions).
  - `[false]` `[reject]` Intent: scope beyond the intent (counter-reads, probe fields) — they make the required read non-vacuous; the mutant run (`20261106-025843`) shows the step catches the bug.
  - `[false]` `[reject]` Intent: the `playbackInfo` gap was found and not fixed — outside DW-118; already in frontmatter `deferred` (medium).
  - `[false]` `[reject]` Intent: no C# test links the null answer to the `/browse` cause — under the no-`screen` constraint the Orchestrator cannot see the cause; the named existing tests cover its half.
  - `[false]` `[reject]` Intent: machine and evidence not checked by the lens — checked in the session: `MEDIASTATION`/`F7BSI`/`EliteMini Series`, summaries of `025242` (0 problems, `browseTitleRan: true`) and `025843` (the one title problem) read back.

## Design Notes

- Why `holdsPause` decides: it is the driver's only word on "this address plays content", and AD-6 keeps Netflix logic out of the runtime and out of C#. A runtime without it cannot tell a preview, so it keeps today's answer.
- **Shell read.** Before `Start-Run`, set `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9236` (preflight: port free) and remove it after the process starts. `Read-ShellTile` takes the `page` target whose URL is on `shell.mediastation.example` from `http://127.0.0.1:9236/json/list` and runs one `Runtime.evaluate` that returns only booleans for the tile whose `.tile__name` is `Netflix pause check`: `found`, `background` (line starts with `W tle`), `titled` (`.tile__title` present), `untitled` (line text equals `W tle · wstrzymane`; `\u` escapes, the file is read as ANSI). If the port never answers (e.g. `AreDevToolsEnabled = false` blocks it) or the variable reaches the tile's Edge, read the same booleans through UI Automation of the Shell window instead and record that in Implementation Notes.
- **Step 3 addition.** After Home, poll `Read-ShellTile` ≤ 5 s; with a `pagePlayback` entry with a non-null title before Home, `titled` must be true (the counter-case, so the read is not vacuous).
- **Step 9c2**, between 9c's restart and 9d, on the restarted app (fresh history, `/browse` on top): (1) open `/watch/$chosenCard` in the same document: `history.pushState` + a `popstate` event from the probe; if nothing plays within `-PlayingSeconds`, fall back to `Open-Path` and record `spa: false`. (2) Playing with `t ≥ 5` and no prompt, else pause, `Go-Browse`, gap `no usable start`, skip to (6). Set `$startPosition` so `finally` restores on a throw. (3) Wait ≤ 35 s for a `pagePlayback` with a non-null title after the open mark (`titleBefore`), then `Restore-Position` and clear `$startPosition`. (4) Back key; `Wait-BrowseDocument`; wait ≤ 10 s for a `<video>` on `/browse` (`preview`). (5) Home, `Wait-Hidden`, `pauseResolved {paused}`, poll `Read-ShellTile` ≤ 5 s for `untitled`; screenshot `shell-after-watch.png`. `sameDocument`: no `pageHello` from the open mark to the answer. (6) `Resume-FromTile`, so 9d finds the app on top on `/browse`. Problems: tile not found, not the Background line, or a title after Home. `browseTitleRan` is true only with `sameDocument`, `titleBefore`, `preview` and a pass; otherwise the gaps are the reason, exit code unchanged (the `reloadRan` pattern).

## Verification

**Commands:**
- `cd web; npm ci; npm run contracts; npm run typecheck; npm test` -- expected: exit 0.
- `dotnet build MediaStation.slnx -c Release; dotnet test --solution MediaStation.slnx -c Release --no-build` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: `SELFTEST PASS`.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` then `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` -- expected: exit 0 (or 2 with a named reason); record the evidence folder, `browseTitleRan` and its gaps.

**Manual checks (if no CLI):**
- `shell.png` shows „W tle · <tytuł>, wstrzymane”; `shell-after-watch.png` shows „W tle · wstrzymane”.

**Evidence (ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-06, times UTC):**
- `web/`: `npm ci`, `npm run contracts`, `npm run typecheck` exit 0; `npm test` 41 files, 1687 tests passed. The same new cases with the old `pause.ts`: 3 failed (both off-address rows in `pause.test.ts`, the real-driver `/browse` case in `watch-keys.test.ts`).
- `dotnet build MediaStation.slnx -c Release` exit 0, 0 warnings; `dotnet test --solution MediaStation.slnx -c Release --no-build` 2687 passed, 0 failed. The `*title*` filter ran 95 tests, all green, including `Home_from_watch_keeps_the_title_through_a_pause_with_a_position` and `Pause_answer_without_a_position_forgets_the_title_and_still_releases_the_leave`.
- `check-netflix-pause.ps1 -SelfTest`: `SELFTEST PASS: 140 cases`. That includes `shell tile, browse: a title after the way out of /watch` and `shell tile, home: no title after a fact with one`, both failing as expected.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` exit 0; the published `page/runtime.js` holds the new rule. `foreground.lock` absent, `MediaStation-PauseMeasure` not registered, no other check running.
- Live runs of `check-netflix-pause.ps1` (all with `shell-read answers: true`, `tileHasShellPort: false`):
  - `netflix-pause-evidence-20261106-023919` (before the counter-read): exit 0, PASS, `browseTitleRan: true`, no gaps; 9c2 `spa: true`, `preview: true`, `sameDocument: true`, outcome `paused`, tile `untitled: true`, `titled: false`. Step 3 `titleBefore: false`.
  - `netflix-pause-evidence-20261106-024651`: exit 0, PASS, `browseTitleRan: false`, gap `no preview <video> on /browse` (no `<video>` within 10 s after Back). Counter-read `titled: true`.
  - **`netflix-pause-evidence-20261106-025242`, final code and final script: exit 0, `VERDICT PASS`, `problems: []`, `browseTitleRan: true`, gaps `[]`**. 9c2: `spa`, `usable`, `titleBefore`, `onBrowse`, `preview`, `sameDocument` all true, `backHandled: true`, outcome `paused`, counter-read `watchTile.titled: true`, tile after `/browse` `titled: false`, `untitled: true`. 9c2 restore offset 0 s, step 9 restore offset 0 s. `reloadRan`, `loadingRan`, `returnRan`, `pageErrorRan` true. Step 3 `titleBefore: false` (deferred finding).
  - Mutant run with the old `pause.ts` published, `netflix-pause-evidence-20261106-025843`: exit 1, one problem, `shell tile, browse: a content title on the tile after the way out of /watch, so it says paused with nothing paused`. The counter-read had the title. The fix was then restored, republished and the focused tests rerun (88 passed).
- `shell-watch.png` shows the tile line with a title; `shell-after-watch.png` shows `W tle · wstrzymane`. The no-session (exit 2) path is unchanged code (`Stop-IfBlocked`, `Wait-Browse`) and was not run, because the profile has a session.
- Profile-specific scratch probe of the metadata path: `meta-probe.ps1` in the session scratchpad, read-only `Runtime.evaluate` on port 9235, booleans and counts only, never committed.
- After the review patches (2026-11-06, ran on UM760): `npm run contracts`, `npm run typecheck` exit 0, `npm test` 1687 passed; `dotnet build` 0 errors, `dotnet test` 2687 passed; `-SelfTest` `SELFTEST PASS: 143 cases`; republished; live `netflix-pause-evidence-20261106-031629`: `VERDICT PASS`, `problems: []`, `browseTitleRan: true`, gaps `[]`, 9c2 counter-read `titled: true`, tile after `/browse` `untitled: true`, outcome `paused`, both restores offset 0 s.

## Auto Run Result

Status: built. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06.

**Change.** In a service with `holdsPause`, `pause()` off the playback address answers `position: null`, so the Orchestrator forgets the content title by its existing path and the tile reads „W tle · wstrzymane” after `/watch` → Back → Home on `/browse` (DW-118, R14). `paused`, stopping the preview, the hold and a runtime without `holdsPause` are unchanged. No `screen` signal.

**Files.**
- `web/page/runtime/pause.ts` -- the position rule, `holdsPause` read once per `pause()`.
- `web/page/runtime/driver.ts` -- `holdsPause` doc names its role for `position`.
- `web/page/runtime/pause.test.ts`, `web/page/drivers/netflix/watch-keys.test.ts` -- matrix rows and the real-driver `/browse` case.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs`, `Orchestrator.ContentTitle.cs` -- doc comments only.
- `tools/check-netflix-pause.ps1` -- Shell tile read over CDP (port 9236, booleans only), step 3 tile read, new step 9c2, scoring functions and 143 `-SelfTest` cases, summary and verdict.
- `architecture-mediastation.md` -- AD-7 `pause` row sentence; "Tytuł na kafelku" bullet lists the case among those that clear the title, limitation removed.
- `deferred-work.md` -- DW-118 done with evidence.

**Review (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 26 findings: 0 high, 0 medium, 15 low, 11 false.
- Patched (all low, 6 entries): `holdsPause`/`pause()` docs; unreadable Shell named as such (Blind + Edge); header tile string; `$played` from the waits so a transient probe failure cannot skip the account restore; 9c2 `pauseResolved` outcome scored; exact-gap `-SelfTest` cases for `Get-BrowseTitleGaps`.
- Deferred: the Home-within-1-s-of-Back race where the observer's final `paused` fact can bring the title back (low, pre-existing ordering). Also deferred by the implementation: `playbackInfo` gives `null` on a `/watch` loaded from its address, so no title fact there (medium).
- Rejected: see the Review Triage Log; each row has its reason (false claims refuted, unlikely lows whose fix adds code, and plan-only edits).

**Follow-up review recommended:** false (patched: high 0, medium 0, low 6).

**Verification.** Offline suites green (above); live check exit 0 before and after the patches; a mutant run with the old `pause.ts` exits 1 with exactly the tile-title problem (`20261106-025843`). Screenshot `shell-after-watch.png` shows „W tle · wstrzymane”.

**Residual risks.**
- The `/watch` route in 9c2 is a probe `history.pushState`; the D-pad route (card, modal) to `/watch` and back is for the epic's UM760 acceptance.
- The step 3 tile read is dormant until the `playbackInfo` defect is fixed; 9c2 carries the counter-read.
- The no-session path (exit 2) was not run live (the profile has a session).
- The deferred race above.
