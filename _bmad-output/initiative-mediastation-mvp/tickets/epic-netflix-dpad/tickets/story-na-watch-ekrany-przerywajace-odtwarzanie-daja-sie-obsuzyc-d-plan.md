---
title: 'Story 7.28: on /watch, button overlays that interrupt playback (still watching, end of series) work with the D-pad'
type: 'feature'
ticket: '28'
created: '2026-11-06'
status: done
baseline_revision: '9584fc1db419765cdcf988a871ef8e7fe05e94b2'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      The overlay's main action falls back to the first button in DOM order when no button has `continue` in its `data-uia`, so a real still-watching dialog that lists its exit first would ring the exit.
    evidence: |-
      Review 2026-11-06 (Blind, Edge). The real DOM of the dialog was never measured; `interrupt-autoplay-continue` in the fixture is unmeasured. Settle at the UM760 acceptance: on "Czy nadal oglądasz?", the ring must be on the continue action; if not, record the dialog's button `data-uia` values and order.
    location: >-
      web/page/drivers/netflix/driver.ts, overlayMain, OVERLAY_MAIN
    severity: medium (unverified)
  - summary: >-
      A non-chrome button shown during playback states not seen in the live run (ads, notices, popups) would be taken for an overlay and turn OK from pause into a click.
    evidence: |-
      Review 2026-11-06 (Edge). The live probe in run 20261106-015734 saw exactly one such button through step 14 (`timeline-knob`, now chrome). Other states are unmeasured. Settle at the acceptance: a whole evening without a ring appearing on the player except on an interruption screen.
    location: >-
      web/page/drivers/netflix/driver.ts, CHROME, overlayButtons
    severity: medium (unverified)
  - summary: >-
      An interruption screen whose actions are links (`a`) rather than `button`/`[role="button"]` would not be detected.
    evidence: |-
      Review 2026-11-06 (Edge). Unmeasured DOM. Settle at the UM760 acceptance on both screens.
    location: >-
      web/page/drivers/netflix/driver.ts, overlayButtons (BUTTON)
    severity: medium (unverified)
  - summary: >-
      An overlay button hidden by `opacity: 0`, `aria-hidden` or vertical position counts as shown, so the ring could land on an invisible button.
    evidence: |-
      Review 2026-11-06 (Edge). The shown test mirrors 7.14's measured prompt rule (`isInView` horizontal plus computed `visibility`); how the overlays hide themselves is unmeasured. Settle at the acceptance: after either screen goes, no ring remains on an invisible element and OK pauses.
    location: >-
      web/page/drivers/netflix/driver.ts, shownOnWatch
    severity: medium (unverified)
  - summary: >-
      With an entry-14 prompt (skip intro, next episode) and an interruption overlay shown together, the prompt wins, so OK clicks the prompt and left/right still seek while the overlay is visible.
    evidence: |-
      Review 2026-11-06 (Intent). The code does this on purpose (Boundaries: prompt before overlay, keeping R5). Whether Netflix ever shows both together, and whether the user then gets stuck, is unknown. R18 and R5 both apply there. Settle at the acceptance: on "Czy nadal oglądasz?" note whether a skip or next-episode button is visible too and where the ring is.
    location: >-
      web/page/drivers/netflix/driver.ts, onAction watch branch, onTick
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** DW-93, R18 (retro F2, A2; the user's decision of 2026-11-05 puts it in Done when 5): when Netflix shows a button overlay on `/watch` that interrupts playback or ends the series ("Czy nadal oglądasz?", the screen after the last episode), the remote has no way through it. OK sends `Space`, the arrows seek, and no button gets the ring.

**Approach:** The driver gets one general rule, written without the real DOM of those screens, which was never measured. Every shown button in `WATCH_VIEW` that is not the player's own chrome counts as the interruption overlay. While the overlay is shown, the ring goes on its main action without a key. The arrows move between its buttons by lines, left and right do not seek, OK clicks the ringed button, and Back stays the `watch` Back. When the overlay goes, the ring leaves it and OK pauses again. The fixtures are hand-made and marked, like `limit` and `error` in entry 8. The live screens go to the UM760 acceptance; that is the expected result (retro A9), not an escalation.

## Boundaries & Constraints

**Always:**
- Overlay = elements matching `BUTTON` (`button, [role="button"]`) inside `WATCH_VIEW`. Each must be shown (`focus.isInView` and computed `visibility` not `hidden`, as for prompts), and must not be chrome. Chrome means `[data-uia^="control-"]`, `[data-uia="nfplayer-exit"]`, the entry-14 prompts (`PROMPTS`) and `[data-uia="watch-credits-seamless-button"]`. These are the player buttons seen in the dumps, and 7.14 decided that OK pauses on them or that they are prompts.
- Main action: the first overlay button, in DOM order, whose `data-uia` contains `continue` (case-insensitive). Without one, the first overlay button in DOM order.
- Priority on `watch`: `soleTargets` (`limit`/`error`), then a visible entry-14 prompt, then the overlay, then today's keys. A visible prompt keeps exactly the 7.14 behaviour.
- The ring is set without scrolling (`ringInPlace` pattern, extended to `focus.move` over the overlay), because `scrollIntoView` moved the player by 45 px (7.14).
- The tick (250 ms) and every action read the overlay state, so OK never clicks a button that has gone and never pauses while the overlay is up.
- The ring leaves an overlay button only through this logic: the overlay is gone, or the ringed button is no longer in it (the ring then goes to the main action), or the screen leaves `watch` (`onScreen`). A ring from another source stays as it is while no overlay is shown.
- Every existing test passes unchanged, apart from `fixture-guard.test.ts`, where the provenance rule names the two new hand-made files explicitly. Do not loosen it for every screen; a review of 7.27 rejected that.
- The new fixtures start with `<!-- Odtworzone ręcznie ze struktury /watch, 2026-11-06; treść to zastępniki. -->` and pass `findForbidden`. Use only allowed attribute values and texts (`Akcja n`, `Przycisk n`).
- Selectors stay in `web/page/drivers/netflix/`; the runtime and `focus.ts` are unchanged.

**Never:** a new CDP method, a new trusted key, a new global, `video.play()`/`pause()`/`currentTime` for the overlay, an automatic click without OK, changes to `src/`, `focus.ts`, other runtime files, `tools/check-*` scripts, ticket files or `AGENTS.md`; marking the ticket done.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Still watching shows | fixture `watch-still-watching`, no key | within one tick the ring is on the continue button, 0 clicks, 0 `trustedKey`, no `scrollIntoView` | — |
| Continue not first | the exit button precedes `…continue…` in DOM | ring on the continue button | — |
| Series end shows | fixture `watch-series-end` (credits button, `nfplayer-exit`, `control-nav-back`, two overlay buttons) | ring on the first overlay button, not on credits/exit/controls | — |
| Arrows | ring on the overlay; left, right, up, down | ring moves to the neighbouring button by lines (`lineRows`), or stays at the edge; 0 `trustedKey`, 0 clicks | — |
| OK on the overlay | ring on button B | 1 click on B, 0 `trustedKey`, no `play()` | — |
| Key before the tick | overlay shown, ring elsewhere or none | any key puts the ring on the main action; no click, no `trustedKey` | — |
| Ring moved by the user | ring on the 2nd button, ticks | ring stays on the 2nd button | — |
| Ringed button hidden | overlay keeps other buttons | ring to the main action | — |
| Overlay gone | removed or hidden (`visibility`, width 0) | after a tick 0 rings; OK = one `Space`, left/right = `ArrowLeft`/`ArrowRight` | — |
| Hidden before OK, no tick | the overlay was hidden just now | OK = `Space`, 0 clicks, 0 rings | — |
| Back on the overlay | `history.length` > 1, or 1 | `handled`, `history.back()` or `/browse`, 0 clicks, 0 `trustedKey` | — |
| Leave `watch` | ring on the overlay, `screen` browse | ring removed although the button is still in the DOM | — |
| Prompt and overlay together | skip-intro visible + overlay | 7.14: ring on the prompt, OK clicks the prompt | — |
| `limit`/`error` + overlay buttons | error view in `WATCH_VIEW` | ring and OK on the main error action | — |
| Only chrome shown | `watch.html`, `watch-skip-intro` without the prompt, `watch-next-episode` without next | no ring, OK = `Space` (unchanged 7.14 cases) | — |
| Overlay outside `WATCH_VIEW` or on another screen | button outside the view, or `/browse` with the view | tick changes nothing | — |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts:36-38,58` -- `BUTTON`, `PROMPTS`; add `CHROME` and the main-action rule next to them.
- `driver.ts:84-95` -- `lineRows`: reuse it for the overlay rows (the 8 px line tolerance).
- `driver.ts:263-264` -- `promptRing` pattern; add module state for the overlay buttons last seen. It is per document, because each document has its own bundle.
- `driver.ts:341-364` -- `visiblePrompt` (shown = `isInView` + `visibility`), `ringInPlace` (no-scroll `set`), `syncPrompt`. Mirror them as `overlayButtons`/`syncOverlay`, and generalise the no-scroll helper so it can wrap `focus.move` over a set of elements.
- `driver.ts:468-490` -- the `watch` branch of `onAction`. After `syncPrompt` returns `null`, add the overlay branch: no ring on the overlay means ring the main action and return; `ok` clicks; an arrow is `focus.move(lineRows(buttons), key)` without scroll. Otherwise keep today's code.
- `driver.ts:549-553` -- `onScreen` leaving `watch`: also drop the ring from the overlay and reset its state.
- `driver.ts:585-588` -- `onTick`: on `watch`, `syncPrompt`, then `syncOverlay` only when no prompt is shown.
- `driver.ts:593-601` -- `onBack` `watch` branch: no change; prove it with tests.
- `driver.ts:1-10` -- the header comment: one sentence about the overlay.
- `web/page/drivers/netflix/watch-prompts.test.ts:1-160` -- the whole-runtime harness to copy: `load`, `layout` (rects for `a, button, [role="button"]` on one line, 8 per line), `markVideosPlaying`, `startRuntime`, `press`, `tick`, `trusted`, `ringed`, `clicks`. Its cases must stay green.
- `web/page/drivers/netflix/back.test.ts:216-236` -- the `watch` Back test pattern (`history`, `navigate`).
- `web/page/drivers/netflix/fixtures/watch-next-episode.html` -- the structure to start from for the series-end fixture.
- `web/page/drivers/netflix/fixture-guard.ts:13-100,123-127` -- the allowed `data-uia`, `role`, `type` and comment values. Use only those, plus `interrupt-autoplay-continue`, added here and in `web/scripts/sanitize-fixture.mjs` `KEPT_UIA`, so that a later live dump keeps it.
- `web/page/drivers/netflix/fixture-guard.test.ts:38-43` -- the provenance rule: add the two hand-made `watch-*` file names to an explicit list.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:830-835` -- DW-93.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/drivers/netflix/fixtures/watch-still-watching.html` (new) -- hand-made: `watch-video` > `player` with a `video-canvas` video, one `control-nav-back` button (`aria-label="Przycisk 1"`), and an overlay `div role="dialog"` with `<button data-uia="interrupt-autoplay-continue" type="button">Akcja 1</button>` and `<button type="button">Akcja 2</button>` -- the still-watching screen.
- [x] `web/page/drivers/netflix/fixtures/watch-series-end.html` (new) -- hand-made: `watch-video` > `watch-video-player-view-minimized` > `player` with the video, `watch-credits-seamless-button`, `nfplayer-exit`, `control-nav-back`, and an overlay `div` with two `button type="button"` (`Akcja 1`, `Akcja 2`) -- the screen after the last episode.
- [x] `web/page/drivers/netflix/fixture-guard.ts`, `web/scripts/sanitize-fixture.mjs` -- `interrupt-autoplay-continue` in `UIA_VALUES` and in `KEPT_UIA`.
- [x] `web/page/drivers/netflix/fixture-guard.test.ts` -- the provenance rule accepts the hand-made marker for exactly those two files; everything else is unchanged.
- [x] `web/page/drivers/netflix/driver.ts` -- the overlay rule, sync, `onAction`/`onTick`/`onScreen` changes as in the Code Map.
- [x] `web/page/drivers/netflix/watch-interrupt.test.ts` (new) -- every row of the I/O matrix through the whole runtime (`start`, `deliver`, tick), on both fixtures, with the harness of `watch-prompts.test.ts`. Also `recognizeScreen` on both fixtures is `watch` (not root).
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-93: `status: done 2026-11-06`, plus a `resolution:` line: ticket 7.28, the general rule, the fixtures, the live check left to the UM760 acceptance.

**Acceptance Criteria:**
- Given the new fixtures and tests, when `npm test` runs in `web/`, then all tests pass, including `fixture-guard` and every existing `watch-prompts`, `watch-keys`, `back` and `screens` case unchanged.
- Given `npm run contracts` and then `npm run typecheck` in `web/`, then both exit 0.
- Given a Release publish of this change, when `tools/check-netflix-dpad.ps1` runs on this machine, then it exits 0, or 2 from `noGate`/`promptGaps` only, and step 14 (watch keys: OK pauses, arrows seek, 0 rings during play and pause) passes on the live player. That is the live proof that the rule finds no overlay in normal playback. When the run cannot start (no session, `limit`, a held lock), the plan records not applicable with the reason.
- Given that neither interruption screen can be triggered unattended, then the live check of both screens is recorded as not applicable with that reason, and it is listed for the whole-epic UM760 acceptance.

## Implementation Notes

- Machine: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06.
- `driver.ts`: `CHROME`, `OVERLAY_MAIN`, `overlayButtons`, `overlayMain`, `syncOverlay`, `dropOverlay`, module state `overlaySeen`. The no-scroll helper is now `withoutScroll(buttons, action)`; `ringInPlace` uses it, and so does `focus.move(lineRows(overlay), key)` on the overlay.
- Chrome test is `button.closest(CHROME) === null`, not `!button.matches(CHROME)`: a `[role="button"]` nested inside a player button is the player too. This only narrows the overlay (fewer false positives in normal playback); test "przycisk w środku przycisku odtwarzacza nie jest nakładką".
- `onAction`: after `syncPrompt` returns `null`, the ring before the key is compared with the overlay after `syncOverlay`; a key from outside the overlay only rings the main action. `onTick`: `syncOverlay` only when no prompt is shown and `soleTargets` is `null`, so an error view inside `WATCH_VIEW` before its `screen` is not taken for an overlay. `onScreen` leaving `watch` calls `dropOverlay`. `onBack` unchanged.
- `interrupt-autoplay-continue` added to `UIA_VALUES` (`fixture-guard.ts`) and `KEPT_UIA` (`sanitize-fixture.mjs`). `fixture-guard.test.ts` names `watch-still-watching.html` and `watch-series-end.html` explicitly as hand-made; all other `watch-*` still need the cleaned-dump marker.
- `watch-interrupt.test.ts`: 53 cases, every matrix row, both fixtures where it applies, plus `recognizeScreen` = `watch` on both.
- Review patches (2026-11-06):
  - The header comment limits the trusted-key sentence to "no prompt and no overlay".
  - `onScreen` calls `dropOverlay` on every screen other than `watch`, not only after `watch`. There is a test for leaving before the first `watch` screen.
  - `interrupt-autoplay-continue` is commented as not measured in both allow lists.
- Live verification fix (2026-11-06, ran on UM760). The first live run on the reviewed code failed step 14, evidence `netflix-dpad-evidence-20261106-013906`. OK sent no `Space`, the paused-left and playing-left keys were swallowed, and the held right sent 1 key for 8 actions.
  - A scratch copy of the check, outside the repo and deleted afterwards, recorded every shown non-chrome button in `WATCH_VIEW` every 50 ms through step 14 (run `20261106-015734`). The only one was `button[data-uia="timeline-knob"][role="slider"]` (15×15 px at y 949), inside `timeline-bar` < `timeline` < … < `controls-standard`.
  - The knob shows only while the control bar is up, after a key, so the next key within a few seconds was taken as an overlay key. It was out of the DOM at the dump.
  - Fix: `CHROME` also covers `[data-uia="timeline"]` and `[data-uia^="controls-"]`. `controls-standard`, `timeline-bar` and `timeline-knob` are in `KEPT_UIA`/`UIA_VALUES`, so a later dump keeps the control bar.
  - Two regression cases are in `watch-interrupt.test.ts`: the knob in the timeline, and a plain button in `controls-standard`. Both fail with the old `CHROME`.

## Plan Change Log

- Verification-driven addition (2026-11-06): the live player draws its control bar with a `timeline-knob` slider button outside `control-*`. The chrome list in Boundaries (`control-*`, `nfplayer-exit`, prompts, credits) was therefore incomplete, and the overlay rule took the knob for an overlay during normal playback, evidence 20261106-013906 and probe 20261106-015734.
  - Amended in code: `CHROME` also excludes `[data-uia="timeline"]` and the control bar container `[data-uia^="controls-"]`, both measured live. The intent-contract text is left as written.
  - Known-bad state avoided: OK and the arrows swallowed for a few seconds after every key on `/watch`.
  - KEEP: chrome exclusion as the rule; prompt before overlay; ring before click; `withoutScroll` over `focus.move`; `dropOverlay` on every non-`watch` screen; the hand-made fixtures and the explicit hand-made list in `fixture-guard.test.ts`.

## Review Triage Log

### 2026-11-06 — Review pass
Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). The lenses read the diff from `9584fc1` without this plan; the edge-case lens read it after its own tracing.
- verdicts: 26 findings — high 0, medium 0, low 12, false 8, maybe-false 6
- findings:
  - `[false]` `[reject]` Blind: DW-93 closed although the real DOM is unmeasured, and no follow-up entry — the ticket sets that outcome in advance (retro A9: the fixtures are the evidence and the live check belongs to the UM760 acceptance). The resolution line says so, and the acceptance list of this plan carries it.
  - `[false]` `[reject]` Blind: the "cannot be triggered" premise is unchecked; the last episode could be sought to its end — the ticket fixes the outcome ("bez nadzoru tych ekranów nie da się wywołać"). Seeking a series to its end on the real account would also mark it finished, which the account-safety rules rule out.
  - `[low]` `[patch]` Blind: the resolution and plan evidence is thin — the live run, its evidence dirs and the step 14 lines are recorded under Verification and in the DW-93 resolution.
  - `[low]` `[reject]` Blind: the overlay rule fails open with no diagnostics — the ring itself is visible on the TV and in the check's ring count, which is how the live false positive was found. A log needs a new page message (AD-16 contract), not a direct correction.
  - `[maybe-false]` `[defer]` Blind: main-action fallback to the first button, so a dialog without `continue` in `data-uia` that lists the exit first rings the exit — needs the real dialog; deferred to the UM760 acceptance.
  - `[low]` `[patch]` Blind: `interrupt-autoplay-continue` looks measured — both allow lists now say it is unmeasured and must be confirmed or removed by a real dump.
  - `[false]` `[reject]` Blind: OK on the main action with a paused video is untested — the overlay branch runs before the `play()` branch for any ringed button. The paused case with the second button proves the same path (1 click, no `play()`).
  - `[low]` `[reject]` Blind: `withoutScroll` deletes instead of restoring an own `scrollIntoView` — this pattern comes from 7.14 (`ringInPlace`). Netflix sets no own `scrollIntoView` on buttons, and restoring the descriptor adds code for a state nobody showed.
  - `[low]` `[reject]` Blind: next-episode prompt plus overlay, and a prompt vanishing in the same action, are untested — both go through the same `PROMPTS` selector and `syncPrompt`. The vanish case is the designed "key before the ring" path (it rings the main action), and the tick case is tested.
  - `[false]` `[reject]` Blind: per-tick cost — `closest(CHROME)` short-circuits before any rect or style read. Live, the only non-chrome button in normal playback was the knob, now chrome, so normal playback adds no layout reads. `querySelectorAll` at 4 Hz is negligible.
  - `[low]` `[patch]` Blind: the header comment contradicts the overlay sentence — the trusted-key sentence is now limited to "no prompt and no overlay".
  - `[maybe-false]` `[defer]` Edge: a non-control button stays shown during normal playback (ads, notices) and turns OK into a click — the live run found exactly one such button (the timeline knob, fixed). Other states (ads, notices) need the acceptance; deferred.
  - `[maybe-false]` `[defer]` Edge: an interruption screen whose actions are only `<a>` links is missed — needs the real DOM; deferred.
  - `[maybe-false]` `[defer]` Edge: an overlay button hidden by `opacity: 0`, `aria-hidden` or vertical position still counts — the shown test mirrors 7.14's measured rule; the overlay's own hiding is unmeasured; deferred.
  - `[low]` `[reject]` Edge: a disabled overlay button gets the ring — nobody showed Netflix disabling its continue action; a filter is a new guard for an unseen state.
  - `[low]` `[reject]` Edge: a `role="button"` nested in an overlay `<button>` makes a duplicate target — unseen, invalid nesting; a fix is a new guard.
  - `[maybe-false]` `[defer]` Edge: no `continue`, and the first button is a close or secondary action — same root as the Blind main-action row; deferred with it.
  - `[low]` `[reject]` Edge: `withoutScroll` deletes an own `scrollIntoView` — same as the Blind row; rejected for the same reason.
  - `[low]` `[patch]` Edge: `syncOverlay` from `onAction` before `reported` is `watch` can leave the ring on a stale button — `dropOverlay` now runs on every screen other than `watch`; test "wyjście przed pierwszym `screen` `watch`".
  - `[false]` `[reject]` Intent: the tests prove the driver only on its own fixtures — the ticket prescribes hand-made, marked fixtures with the live check in the UM760 acceptance. The main-action risk is deferred separately.
  - `[low]` `[patch]` Intent: the live guard (step 14) had not run — it ran: the first run failed and found the timeline knob, which is now fixed, and the final run is recorded under Verification.
  - `[maybe-false]` `[defer]` Intent: with a 7.14 prompt and an overlay shown together, the prompt wins, so left and right still seek while an overlay is visible — the code does this. Whether the two ever show together, and whether the user then gets stuck, is unknown. R5 and R18 both apply there; deferred to the acceptance.
  - `[false]` `[reject]` Intent: "first button of the overlay" skips credits and exit — those are the player's own buttons (dumps, 7.14), not the overlay's.
  - `[low]` `[patch]` Intent: V2 not met — same as the step 14 row; the live run is recorded.
  - `[false]` `[reject]` Intent: the acceptance list lives only as text — per AGENTS.md, `fp-acceptance` prepares `epic-<slug>-um760-acceptance.md` from the handoffs; this plan's acceptance list is that handoff.
  - `[false]` `[reject]` Intent: the first OK off the overlay does nothing visible — it puts the ring on the main action, which is visible; the tick normally does that before any key.

## Design Notes

**Why chrome is excluded rather than overlays selected.** Nobody measured the DOM of either screen. The sanitizer is an allow list: it drops elements with an unknown `data-uia`, so the dumps cannot prove that no other button exists during playback. The rule therefore says what the player's own buttons are (all of them measured in `watch*.html`) and treats everything else shown in `WATCH_VIEW` as the overlay. Credits and `nfplayer-exit` count as chrome so that the 7.14 cases "credits without next episode: OK = `Space`" and "next removed: 0 rings" stay true. The cost: if the real end-of-series screen shows only credits and the exit, the rule finds nothing there. In that case Back still exits and OK pauses, and the acceptance will show it. A false positive in normal playback would turn OK from pause into a click. The live gate against that is step 14 of the check, which asserts 0 rings and `Space` during play and pause.

**Ring before click.** Prompts click on the first OK (7.14). An overlay can have several buttons, so the first key only puts the ring on the main action, like `soleTargets` on `limit`/`error`. The tick normally does that within 250 ms.

Sketch (names free):
```ts
const CHROME = `[data-uia^="control-"], [data-uia="nfplayer-exit"], ${PROMPTS}, [data-uia="watch-credits-seamless-button"]`;
function overlayButtons(document, focus): HTMLElement[]  // in WATCH_VIEW, BUTTON, not CHROME, shown
function syncOverlay(document, focus): HTMLElement[] | null {
  // shown: ring not on one of them → ring main action (no scroll); gone: ring on a last-seen one → set(null)
}
```

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- planning ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).
- In `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` -- expected: exit 0.
- After the implementation, by the orchestrating session of this build: check that no other live check is running and that `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` is free. Then run `dotnet restore tests/MediaStation.Core.Tests`, `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, and `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`. Expected: exit 0 (or 2 for `noGate`/`promptGaps` only). Record the evidence dir and the step 14 lines.

**Evidence (dev session, ran on UM760, 2026-11-06):**
- `npm ci`: ok. `npm run contracts`: ok. `npm run typecheck`: exit 0. `npm test` (`vitest run`): 41 files, 1674 tests passed, including `fixture-guard`, `watch-prompts`, `watch-keys`, `back`, `screens` unchanged and the new `watch-interrupt` (53). `npm run build:page`: exit 0.
- Live `tools/check-netflix-dpad.ps1` (step 14): not run in the dev session; the plan assigns the Release publish and the live check to the orchestrating session of this build.
- Live check of the still-watching and end-of-series screens: not applicable, neither screen can be triggered unattended; listed for the whole-epic UM760 acceptance.

**Evidence (orchestrating session, ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-06, times UTC):**
- Final code, offline. These all exited 0:
  - `npm ci`, `npm run contracts`, `npm run typecheck`;
  - `npx vitest run`: 41 files, 1680 tests;
  - `dotnet restore tests/MediaStation.Core.Tests`, `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`.

  The published `page/runtime.js` contains the new `CHROME`. Before each live run, `foreground.lock` was absent, no other MediaStation or check process was running, and `MediaStation-PauseMeasure` is not registered.
- First live run, on the reviewed code before the knob fix: exit 1, 20 problems, all in step 14, evidence `netflix-dpad-evidence-20261106-013906` (01:39–01:49).
  - `watch-keys-pause`: no `Space`, not paused.
  - `paused-left` and `playing-left`: no `ArrowLeft`.
  - `held`: 1 key for 8 actions.
  - The pattern (keys swallowed for a few seconds after a key) is the knob below.
- Probe run: a scratch copy of the check (`tools/check-netflix-dpad.scratch-728.ps1`, deleted afterwards, never committed) with a page recorder in step 14, evidence `20261106-015734`. The only shown non-chrome button in `WATCH_VIEW` during the whole step was `timeline-knob` (role `slider`) in `controls-standard`. It appeared after each key, and it was gone from the DOM when the controls hid.
- **Final live run, final code: `VERDICT PASS`, `summary.code` 0**, wall time about 10 min (02:09:28–02:19:22), evidence `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261106-020928`.
  - `problems: []`, `excluded: []`, `noGate` empty (the gate showed). There were no prompt gaps, since the run had no `-EpisodePrompts`.
  - Step 14 counted (`watchKeysRan: true`): OK paused and resumed, the side arrows skipped 10 s, the held right gave 8 keys for 8 actions and 3 skips, up and down did nothing, and there were 0 rings.
- Still-watching and end-of-series screens live: not applicable. Neither can be triggered unattended on the real account: still-watching needs hours of autoplay without input, and seeking a series to its end would mark it finished on the account. They are on the UM760 acceptance list below.

## Auto Run Result

Status: built. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06.

**Summary.** DW-93, R18: on `/watch`, a button overlay that interrupts playback or ends the series now works with the D-pad.
- **The rule** (`web/page/drivers/netflix/driver.ts`) is general, because nobody measured the DOM of those screens. Every shown `button`/`[role="button"]` in `WATCH_VIEW` that is not the player's own chrome is the overlay.
  - Chrome is: `control-*`, the `controls-*` bar and its `timeline`, `nfplayer-exit`, the 7.14 prompts and the credits button.
- **Behaviour while an overlay is shown:**
  - The tick puts the ring on its main action, without a key and without scrolling. The main action is the first button with `continue` in `data-uia`, or else the first button.
  - A key pressed while the ring is off the overlay only places the ring there.
  - The arrows move over the overlay's buttons by lines and never seek.
  - OK clicks the ringed button.
  - Back stays the `watch` Back.
- **When the overlay goes**, or the page leaves `watch`, the ring comes off it, and OK pauses again.
- **Priority:** `limit`/`error` first, then a 7.14 prompt, then the overlay, then the normal keys.
- **Fixtures:** both screens are hand-made and marked, and `fixture-guard.test.ts` names those two files explicitly.
- **Ledger:** DW-93 is done, with its evidence.

**Files changed.**
- `web/page/drivers/netflix/driver.ts` -- `CHROME`, `OVERLAY_MAIN`, `overlayButtons`, `overlayMain`, `syncOverlay`, `dropOverlay`, `withoutScroll`; the overlay branch in `onAction`, `onTick` and `onScreen`; the header comment.
- `web/page/drivers/netflix/watch-interrupt.test.ts` (new) -- the whole runtime on both fixtures. It covers every row of the matrix, leaving before the first `watch` screen, and two regression cases for the live timeline-knob failure.
- `web/page/drivers/netflix/fixtures/watch-still-watching.html`, `watch-series-end.html` (new) -- hand-made, marked `Odtworzone ręcznie ze struktury /watch, 2026-11-06; treść to zastępniki.`
- `web/page/drivers/netflix/fixture-guard.ts`, `web/scripts/sanitize-fixture.mjs` -- `interrupt-autoplay-continue`, marked as not measured, plus `controls-standard`, `timeline-bar` and `timeline-knob`, measured live.
- `web/page/drivers/netflix/fixture-guard.test.ts` -- explicit list of the two hand-made `watch-*` files.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-93 `done 2026-11-06`, with its resolution and live evidence.

**Review (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 26 findings: 0 high, 0 medium, 12 low, 8 false, 6 maybe-false.
- **Patched, 6 low rows in 4 entries:**
  - the header comment;
  - `dropOverlay` on every non-`watch` screen, with a test;
  - `interrupt-autoplay-continue` marked as unmeasured;
  - the live evidence: step 14 ran (3 rows).
- **Deferred, 5 entries from 6 maybe-false rows, all medium (unverified), to settle at the UM760 acceptance:**
  - the main-action fallback (2 rows);
  - other non-chrome buttons in states not seen live;
  - link-only overlays;
  - buttons hidden by opacity, `aria-hidden` or vertical position;
  - a prompt and an overlay shown together.
- **Rejected:**
  - Low, 6 rows:
    - no diagnostics: the ring itself is visible, and a log would need a new page message;
    - `withoutScroll` deletes an own property (2 rows): a pattern from 7.14 that Netflix never triggers;
    - next-episode plus overlay untested: the same code path;
    - disabled buttons: an unseen state;
    - nested buttons: an unseen state.
  - False, 8 rows:
    - DW-93 closed early, and the premise that the screens cannot be triggered: the ticket fixes both outcomes in advance;
    - the paused main-action case: the same path is tested;
    - the tick cost: the chrome check short-circuits;
    - fixture-only proof: what the ticket prescribes;
    - "first button" skipping the player's own buttons;
    - the acceptance list as a file;
    - the first OK showing nothing: it places the ring.

**Follow-up review recommended: false.** First pass; patched entries are 4, all low (0 high, 0 medium). The knob fix (`CHROME` += `timeline`, `controls-*`) came after the review, from live verification. The lenses did not see it. It is covered by two regression tests and by the final live run, which passed.

**Verification.** See Verification.
- Offline gates exit 0 (1680 tests).
- The first live run failed step 14 and found the knob (`20261106-013906`, probe `20261106-015734`).
- The final live run passed with code 0 (`20261106-020928`).

**Residual risks.**
- Neither interruption screen has been seen live. The rule, the main action and the chrome list are proven only against hand-made fixtures, and against normal playback on this account (step 14). The five deferred items name what the acceptance must look at.
- The lenses did not review the knob fix.
- A Netflix UI change that adds a button outside `control-*`/`controls-*`/`timeline` would turn OK into a click. Step 14 of the check catches it as a failed `watch-keys-pause`.

**UM760 acceptance for the user (whole epic).**
1. On the TV, let a series autoplay until "Czy nadal oglądasz?" appears.
   - The ring is on the continue action with no key.
   - Left and right move between its buttons without seeking.
   - OK continues playback.
   - After the dialog goes, OK pauses.
   - If a skip or next-episode button is visible together with the dialog, note where the ring is.
2. Watch the last episode of a series to its end.
   - The ring is on the first button of the end screen.
   - The arrows move over its buttons, and OK activates the ringed one.
   - Back leaves `/watch` like a normal Back.
   - If the end screen shows only "watch credits" and the exit, note that there is no ring and that OK pauses.
3. During a normal evening of playback, no ring appears on the player except on those screens or the 7.14 prompts.
4. Run `tools/check-netflix-dpad.ps1` once. Expect exit 0, or 2 with only noGate/prompt-gap lines.
