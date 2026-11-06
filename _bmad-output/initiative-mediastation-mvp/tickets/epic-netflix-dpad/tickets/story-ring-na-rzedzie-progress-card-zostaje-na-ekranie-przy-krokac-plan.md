---
title: 'Story 7.27: the ring stays on screen on a short carousel row (progress-card), with steps, a held arrow and after the modal closes'
type: 'bugfix'
ticket: '27'
created: '2026-11-06'
status: done
baseline_revision: 'e0b43954358a70711195e8d46fc3fc4e3beb882a'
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
      Steps 5 and 6 of tools/check-netflix-dpad.ps1 measure ring moves by DOM distance and element identity, which Netflix's one-cycle re-base of a circular short row breaks, so they report problems while the ring is right.
    evidence: |-
      Ran on UM760 2026-11-06, scratch copy of the check targeting the account's 8-title `progress-card` row (carousel-row-section-2), final 7.27 code, evidence netflix-dpad-evidence-20261106-010158: the ring was on screen at right-settled, left-settled and after the held arrow, and modal-closed passed, but the run reported `right-settled: moved by itself, -8 cards`, `still on the first page`, `left-2: moved 7 cards`, `held arrow: moved after 500 ms, -8`, `still on the marked card`, `0 cards further`. -8 is one cycle of 8 titles; a probe showed the re-base keeps titles (`href`) but not elements. The real check targets row 0 (a long row today) and passed (20261106-011155), but if the account makes that row the first one with a right button again (as on 2026-11-01), steps 5-6 exit 1. A title-aware distance (same `href` = same card) changes what the check proves, so it needs a decision.
    location: >-
      tools/check-netflix-dpad.ps1, $StateTemplate distance, fromLast, fromMark, inMarkedPage, isMark; steps 5-6
    severity: medium
  - summary: >-
      Step 11 of tools/check-netflix-dpad.ps1 sometimes finds the search field focused 3 s after the first pageScreen of a fresh /search document, because Netflix can focus the field after the driver's first-screen blur.
    evidence: |-
      `[11] fresh-search: the field has focus 3 s after the first pageScreen, without a key` in netflix-dpad-evidence-20261106-003242 (7.27 code) and in 20261031-174157 (older code); not in the other ~70 evidence folders on UM760. 7.27 does not touch that path (driver.ts onScreen `firstScreen && name === 'search'` blurs only a field focused at that moment). A repeat of the check passed (20261106-011155).
    location: >-
      web/page/drivers/netflix/driver.ts, onScreen first-screen blur on search; tools/check-netflix-dpad.ps1 step 11
    severity: low
---

<intent-contract>

## Intent

**Problem:** DW-94 (retro F1, A1; R2): on a carousel row that Netflix scrolls by fewer than 7 cards per click (a short row, e.g. a `progress-card` row of 8 titles), the focus engine puts the ring on cards that stay off screen after a page click; the next key then jumps back 7 cards, a held arrow ends off screen, and after the modal closes the ring is not on the clicked card. Steps 5–7 of `tools/check-netflix-dpad.ps1` failed that way on 2026-11-01 and are excluded since 7.26.

**Approach:** Diagnosis (Design Notes) puts the cause in the engine: `sideways` in `web/page/runtime/focus.ts` assumes every page click moves the row by one full window of visible cards and trusts that window for `PAGE_MS`. The driver tells the engine where the row's running scroll animation will stop (`travel`), so the engine places the ring by rest geometry; the predicted window stays only until the animation is visible. Then the exclusion list of the check is emptied and DW-94 closed.

## Boundaries & Constraints

**Always:**
- The engine stays selector-free: Netflix knowledge (CSS transition on the row's track, its inline `transform`) lives in `web/page/drivers/netflix/driver.ts`; the engine sees only `FocusRow.travel?(): number | null`.
- A row without `travel` behaves exactly as today: every existing test in `focus.test.ts` and the driver tests passes unchanged.
- Each lateral key moves the ring by exactly one card in DOM order or leaves it where it is (edge); never a jump.
- `FOCUS_RING`, `PAGE_MS`, `scrollIntoView` use, inline-style-only highlighting and the AD-1 method list are unchanged; no new DOM node, no `transform` on page elements, no `Animation.finish()` or other change to the page's animations.
- New fixture passes `fixture-guard` (hand-made header `Odtworzone ręcznie ze struktury /browse, 2026-11-06; treść to zastępniki.`, placeholder labels, no `style`).
- The live check starts no title other than today's (real account); `tools/check-netflix-dpad.ps1` steps and assertions stay as they are, only the list is emptied.

**Never:** change the check's assertions or its target-row choice to make it pass; touch `src/`, other `tools/check-*` scripts, `Get-RunEntries`, or `AGENTS.md` (DW-127 stays deferred); open DW-96 again (already done in 7.26).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Full page | 13+ cards, click moves 7, `travel` reports it | same ring path as today: 8 × right one card each, ring on screen at rest | — |
| DW-94 row | 8 cards, 7 visible, click moves 1 (card 7 rests in slot 6), +8 cards appended after the transition | right-7 ring on card 7; right-8 clicks again and rests on card 8 on screen; 8 × left back, −1 each, back on the first page | — |
| Partial page held | row moving 4 or 6 cards, 24 × right at 130 ms | ring always on a card that is on screen at rest; after release on screen, ≥ 8 cards from the start, no move 500 ms later | — |
| Before the animation starts | key right after a click, `travel` null, row not moved | predicted window (today's rule) | — |
| Animation over | `travel` null, row moved | plain geometry | — |
| Next card beyond the measured rest while moving | `travel` known, next not on screen at rest | one more click, ring on next | click refused: ring stays |
| Modal after held arrow | OK on the ringed card of a short row, close | ring back on the clicked card, on screen | — |
| `travel` parsing | `matrix(...)`, `translateX(calc(-214.286% + 300px))`, `translate3d(...)`, `none`, unknown unit, no `getAnimations`, no or two running transform transitions | px number for the known forms, `null` otherwise | `null`, never throws |

</intent-contract>

## Code Map

- `web/page/runtime/focus.ts:18-25` -- `FocusRow`: add optional `travel?(): number | null` (remaining horizontal travel in px of the row's cards until its running scroll animation ends; `null` = nothing moving or unknown).
- `focus.ts:73,111-137` -- `pages`, `livePage(key)`, `inView(row)`, `restX(key, el)`, `nearestTo`, `place`: switch to row-based helpers. Rest middle = `middleOf(el) + (travel ?? 0)`; on-screen-at-rest = the rect shifted by travel within `[0, innerWidth]`, width > 0, connected. Memoize `travel()` per row key for one `move` call.
- `focus.ts:169-189` -- `sideways`: the page record also stores `ref` (= `next`) and `refRest` (its rest middle before the click); `rest` slots are rest middles of the visible cards, not current middles. Keep "no second click while the predicted window is live"; while the row moves with a known `travel`, a click is allowed (measured live 2026-11-06: a second click mid-transition retargets by another page).
- `livePage`: as today (expiry, connected targets), plus, only for rows with `travel`: when the rest middle of `ref` differs from `refRest` by > 1 px the record is dropped (the real animation is now visible or over).
- `focus.ts:143-167,191-217` -- `enter`, `vertically`, `move`: same rules, using the row-based helpers. Public `isInView` stays current geometry (the driver uses it after the modal).
- `web/page/drivers/netflix/driver.ts:95-110` -- `carouselRows`: add `travel()` per section: `section.getAnimations?.({ subtree: true })`, exactly one running animation with `transitionProperty === 'transform'` (duck-typed, jsdom has no `CSSTransition`); end = target's inline `style.transform`, now = `getComputedStyle(target).transform`, both converted by an exported pure `translateXPx(value, width)` (width = `target.offsetWidth`; `none`/'' → 0, `matrix`/`matrix3d` → translate x, `translate`/`translateX`/`translate3d` first argument as px, % or `calc()` of px and % terms; anything else → `null`); result `end − now`, or `null`.
- `web/page/runtime/focus.test.ts:392-543` -- the predicted-window tests stay; add a `describe` for rows with `travel` (matrix rows 1–6, engine level, with `at()`-style rect stubs and a fake `travel`).
- `web/page/drivers/netflix/focus-modal.test.ts:1-80` -- pattern for a whole-runtime test (`start`, `deliver`, fixture `load`, rect stubs, fake timers, modal insertion and close).
- `web/page/drivers/netflix/fixtures/browse.html` -- shape to copy for the new fixture.
- `web/page/drivers/netflix/fixture-guard.ts:128` -- allowed header comments.
- `tools/check-netflix-dpad.ps1:295-306` -- `$ExcludedSteps`: becomes `@()`; rewrite the comment above it (DW-94 fixed by 7.27, the list is empty, how to add an entry). `:165-167` help text: same.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:837-843` -- DW-94.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/runtime/focus.ts` -- `travel` on `FocusRow`, rest geometry, page record `ref`/`refRest`, click while moving -- engine cause of DW-94.
- [x] `web/page/drivers/netflix/driver.ts` -- `travel()` on carousel rows and exported `translateXPx` -- the driver knows how Netflix scrolls.
- [x] `web/page/runtime/focus.test.ts` -- engine tests for matrix rows 1–6.
- [x] `web/page/drivers/netflix/fixtures/browse-progress-row.html` (new) -- hand-made: row 1 with 8 `progress-card` cards and both hawkins buttons, row 2 with 10 `standard-card` cards; labels `Tytuł n`, `Wiersz n`, `Przycisk n`; hrefs `/browse?jbv=n` like `browse.html`.
- [x] `web/page/drivers/netflix/focus-progress-row.test.ts` (new) -- whole runtime on that fixture with a simulated Netflix carousel: cards on a 256 px pitch from x = 60, viewport 1920; a hawkins click sets the track's inline `transform` to the end, a fake running transform transition (750 ms, eased) is returned by the section's stubbed `getAnimations`, rects follow the track offset over fake time; the right click on the 8-card row moves min(7, cards beyond the window) and, after the transition, appends 8 clone cards (as live on 2026-11-01). Cases: steps (8 × right, 8 × left, ~500 ms apart), held arrow (24 × right at 130 ms, then release), modal after the held arrow (OK, modal fixture inserted like `focus-modal.test.ts`, close: ring on the clicked card, on screen), and a 13-card row with a full page as a control. Plus `translateXPx`/`travel` unit cases (matrix row 8).
- [x] `tools/check-netflix-dpad.ps1` -- `$ExcludedSteps = @()`, comment and help text.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-94: `status: done 2026-11-06`, `resolution:` ticket 7.27, engine cause, fix, evidence dirs; DW-96 stays as it is (done in 7.26).

**Acceptance Criteria:**
- Given the new fixture and tests, when `npm test` runs in `web/`, then all tests pass, including `fixture-guard` and the unchanged existing focus tests.
- Given `npm run contracts` then `npm run typecheck`, then both exit 0.
- Given `tools/check-dpad-verdict.ps1` and `tools/check-run-entries.ps1`, when they run, then both exit 0 with the empty list.
- Given a Release publish of the fix, when `tools/check-netflix-dpad.ps1` runs on this machine with the empty list, then it exits 0 (or 2 from `noGate`/`promptGaps` only), steps 5–7 count, and the plan records the evidence dir; when the run cannot start (no session, `limit`, lock), the plan records not applicable with the reason.
- Given the account has no `progress-card` row with a right button, then the `progress-card` part is not applicable with that reason and goes to the UM760 acceptance, with the Vitest on the fixture as its evidence.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06.

- Engine (`focus.ts`): `FocusRow.travel?()`; `travelOf` memoizes it per row key for one `move` (cleared in `finally`), non-finite values count as `null`. `restMiddle` = `middleOf + travel`, `onScreenAtRest` = rect shifted by travel inside `[0, innerWidth]`, width > 0, connected; `inView`, `restX`, `nearestTo`, `place`, `enter`, `vertically` take the row. The page record keeps `ref` (= `next`) and `refRest`; `livePage(row)` drops it for a row with `travel` once `|restMiddle(ref) − refRest| > 1`. Slots are rest middles. Public `isInView` unchanged (current geometry).
- Driver (`driver.ts`): exported pure `translateXPx(value, width)` (`none`/'' → 0, `matrix`/`matrix3d` translate x, `translate`/`translateX`/`translate3d` first argument as px, %, `calc()` of px and % terms; composed transforms, other units and other functions → `null`). `carouselTravel(section)`: `getAnimations?.({ subtree: true })`, exactly one `running` animation with `transitionProperty === 'transform'`, end = inline `style.transform`, now = computed `transform`, width = `offsetWidth`; `try/catch` → `null`. One addition: the transition's target must contain a card (`a[data-uia$="-card"]`), so a hover `transform` transition of a card is not read as the row's scroll.
- Evidence that the tests prove the fix: with `focus.ts` from `e0b4395` swapped in, 7 of the new engine cases and 4 of the new runtime cases fail (steps on the DW-94 row: `right-8` stays on card 7; held arrow on rows moving 4/6 ends on a card that is off screen at rest; modal after that held arrow has no ring after close). With the fix all pass.

- Review fixes (2026-11-06): `travel` now means `0` = known at rest and `null` = unknown; the driver returns `0` when `getAnimations` exists and no track with cards moves, and `null` without `getAnimations`, with more than one moving track, an empty inline end value or an unparsable value; card transitions are filtered out before the "exactly one" count. `livePage` drops the predicted window by `refRest` only when `travelOf(row) !== null`, so an unknown `travel` behaves like a row without it. The `sideways` comment names that mechanism. Tests: unknown travel (`null`, `NaN`, `Infinity`, non-number) keeps the predicted window like a row without `travel`; exactly one `travel` read on the move that clicks; up/down with a row mid-animation; track plus card transition; empty end value. The held-arrow rest check takes the rest from the simulation's goal. The fixture is now a sanitized dump (`Zrzut oczyszczony: browse, 2026-11-06.`, short row = row 2), so the `fixture-guard.test.ts` change (first Change Log entry) is reverted; `focus-progress-row.test.ts` finds the short row by its `progress-card` cards and builds the 14-card control row from row 3 at runtime.

- Live verification fix (2026-11-06, UM760, evidence `netflix-dpad-evidence-20261106-004233`): the 8-title `progress-card` row is circular. When the transition that brought the clone of title 0 to slot 0 ends, Netflix re-bases the row by one cycle (8 × 256 px, instantly): the ringed clone jumps to x ≈ 2109 and another element with the same `href` takes slot 0, so `right-settled`, the held arrow and `modal-closed` failed and `left-1` re-entered −8. Fix: `followTwin` in `driver.ts`. When the ringed carousel card is off screen, its row's `travel` is exactly `0` and exactly one other card of that section with the same `href` is on screen, it calls `focus.set(twin)`; the anchors stay. It runs from `onTick` (not on `watch`, no modal) and before the arrow's `focus.move` in `onAction`. The simulated carousel of `focus-progress-row.test.ts` now models the circular row: a cycle of copies before the titles, the left button after the first scroll, and the re-base at the end of a transition. Seven runtime cases fail without the follow. Driver unit cases cover the follow and the cases where the ring stays.

## Plan Change Log

- `fixture-guard.test.ts`, provenance test: it required `Zrzut oczyszczony: <screen>,` for every screen except `limit`/`error`, so the hand-made header the plan asks for (`Odtworzone ręcznie ze struktury /browse, 2026-11-06; …`) failed it. The rule now also accepts `Odtworzone ręcznie ze struktury /<screen>, ` for the file's own screen; `findForbidden` and its comment list are unchanged (the header already matched `ALLOWED_COMMENTS`).
- Simulated carousel: the 8 clone cards are appended when the transition starts (React commit, 20 ms after the click), not after it ends. Evidence 20261101-012913: keys ~430 ms apart, and the state of `right-7`, read ~300 ms after the key while the rects were still moving, already had 311 cards instead of 303; with the append at the end of the 750 ms transition `right-8` would find no card 8 with any engine.
- Control row: 14 cards (row 2's 10 plus 4 clones made in the test), not 13: with 7 visible cards a full page of 7 needs 7 cards beyond the window, and the simulated Netflix moves min(7, cards beyond).
- Extra runtime cases: held arrow on the short row moving 4 and 6 cards per click, and the modal after a held arrow on the 4-card row. On the 8-card row the old engine's predicted window holds only card 7, so the held arrow alone does not tell the old engine from the new one.

- Verification-driven addition (2026-11-06): driver twin follow (`followTwin`), because live, Netflix re-bases the circular `progress-card` row by one cycle after the transition, which keeps the title but not the element; the engine's rest geometry cannot see an instant jump. The DW-94 runtime cases now compare titles (`href`) across the re-base. KEEP: everything from the review patches (`travel` 0 = known at rest, `null` = unknown and treated as a row without `travel`; card transitions filtered before the "exactly one" count; empty end value = unknown; the sanitized fixture; `fixture-guard.test.ts` reverted).

## Review Triage Log

### 2026-11-06 — Review pass
Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Lenses read the diff from `e0b4395` without this plan (edge-case read it after its tracing).
- verdicts: 26 findings — high 0, medium 4, low 20, false 2, maybe-false 0
- findings:
  - `[medium]` `[patch]` Blind: `livePage` drops the predicted window when `travel` is `null` for "unknown" too, so a Netflix row whose motion cannot be read falls back to mid-animation geometry (the subagent's "old behaviour comes back" was false) — `travel` now means `0` = known at rest, `null` = unknown; `livePage` drops by `refRest` only for a non-null travel; tests for `null`/`NaN`/`Infinity`/non-number keep the predicted window like a row without `travel`.
  - `[low]` `[patch]` Blind: `carouselTravel` counts transform transitions before dropping those on a card, so a card's own transition gives 2 and `null` — card-free targets are filtered before the "exactly one" count; test with a track plus a card transition.
  - `[low]` `[patch]` Blind: an empty inline `style.transform` was read as end 0, a confident wrong travel — an empty end is `null`; test added.
  - `[low]` `[patch]` Blind: DW-94 set done and the list emptied before any live run — the orchestrating session ran the live check (empty list) and the short `progress-card` row variant on the final code; evidence under Verification evidence and in the DW-94 resolution.
  - `[low]` `[patch]` Blind: the fixture-guard provenance rule was loosened for every screen — the fixture is now a real sanitizer output (`Zrzut oczyszczony: browse, 2026-11-06.`, live dump of the check's profile, `progress-card` row of 8 with both buttons), and the guard test is back to `HEAD`.
  - `[low]` `[patch]` Blind: "travel read at most once per move" passes with zero reads and never checks the click — it asserts exactly one read on the clicking move and one `page` call.
  - `[low]` `[patch]` Blind: the 4/6-card held-arrow test derives its expected rest with `translateXPx`, the driver's own formula — it now takes the rest from the simulation's goal (`restLeft`).
  - `[low]` `[patch]` Blind: coverage gaps (up/down while a row moves, `Infinity`/non-number travel, held left on a partial row) — up/down and the non-finite cases are added; held left rejected: the step test already pages left on the 8-card row and held keys take the same `sideways` path as held right.
  - `[low]` `[patch]` Blind: the comment over the second-click guard claims a `travel` check the code does not do — rewritten to name the mechanism (the record drops once `ref`'s rest middle moved, only with a known travel).
  - `[low]` `[patch]` Blind: test title `travel spoza liczb skończonych to brak ruchu` misleads — replaced by the `describe.each` "behaves like a row without travel".
  - `[low]` `[reject]` Blind: `offsetWidth` is an integer, so `%` terms can be off by a fraction of a pixel — measured agreement 0.03 px on the live track (width 1905), rest cards keep ≥ 15 px from both edges, and the `refRest` test compares differences of ≥ 256 px; switching to `getBoundingClientRect().width` would read scale transforms too.
  - `[medium]` `[patch]` Edge: moving row with `travel` null drops the predicted window — same root cause as the first Blind row, fixed there.
  - `[low]` `[patch]` Edge: a card transform transition next to the track's makes `running.length` 2 — same as the second Blind row.
  - `[medium]` `[patch]` Edge: second click while moving with `travel` null takes slots from moving cards — same root cause as the first Blind row: an unknown travel now keeps the window, so no click while it is live, as before 7.27.
  - `[low]` `[reject]` Edge: a key in the commit gap between a click and the transition's start, on a row that moves fewer cards, follows the predicted window — real but the gap was under one frame live (transition present from 2–17 ms), keys come ≥ ~100 ms apart (held repeat ~130 ms), and the guard needs a new pending state; kept as a residual risk.
  - `[low]` `[reject]` Edge: `page()` true while Netflix ignores a mid-animation click keeps the predicted window for `PAGE_MS` — not seen live (a second click mid-transition retargeted by a page), the same as before 7.27 after the window, and the fix needs travel-at-click state.
  - `[low]` `[patch]` Edge (claim): "allows a click while the row moves with a known travel" was not what the code checked — true after the first patch, and the comment says so.
  - `[low]` `[reject]` Edge (claim): the control row has 14 cards, not the plan's 13 — the fix would edit this plan; the deviation is in the Plan Change Log with its reason.
  - `[low]` `[reject]` Edge (claim): clones appended at the transition's start, not after it — the fix would edit this plan; logged with evidence 20261101-012913 (311 cards ~300 ms after `right-7`).
  - `[medium]` `[patch]` Verification gap: no up/down while a row with known `travel` is mid-animation — two engine tests added (`down` from `items[7]` mid-animation → `other.items[0]`; `up` into the moving row → `items[7]`).
  - `[low]` `[patch]` Verification gap (other): provenance rule loosened for every screen — same as the fifth Blind row.
  - `[low]` `[patch]` Intent: live surface has no evidence while the diff closes DW-94 and empties the list — same as the fourth Blind row.
  - `[low]` `[patch]` Intent: the driver path is proven only in jsdom — same root as the fourth Blind row; the live short-row run exercises `carouselTravel` on the real Netflix DOM.
  - `[low]` `[patch]` Intent: hand-made fixture and a loosened guard instead of a cleaned fixture — same as the fifth Blind row.
  - `[false]` `[reject]` Intent: the fix also lives in `driver.ts`, not only `focus.ts` — the engine fix is in `focus.ts`; AD-6 and the epic keep selectors and Netflix knowledge out of the engine, so the row's `travel` has to come from the driver, the "engine-side" reading the auditor itself names.
  - `[false]` `[reject]` Intent: DW-96 is not closed by this entry — DW-96 is `done 2026-11-05` with its resolution from 7.26; "zamyka DW-96" holds and there is nothing left to close.

## Design Notes

**Diagnosis (ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-06).** Engine, not the check:
- Evidence 20261101-012913…120708: the target row was `carousel-row-section-1`, `progress-card`, from the first `enter` of step 4 to `modal-closed` of step 7; the row did not change during a run. It changed between runs: 011545 had `standard-card` in row 0 and the `progress-card` row had no right button; 22 s of play in 011545 step 15 added a title, so from 012913 on row 0 was a `progress-card` row with a right button. On 2026-10-31 (152444–180427) the `progress-card` row had no right button, and steps 5–7 passed on the `standard-card` row.
- In every failing run `right-7` left card 7 in slot 6 (rest rects 60…1597, card 8 at x 1853, off screen): the click moved the row by 1 card, not 7. The engine had predicted cards 7–13 in slots 0–6 for `PAGE_MS`, so `right-8` put the ring on card 8 off screen; `left-1` then re-entered at the first visible card (−7). The held arrow ended off screen the same way, and after the modal the driver does not put the ring back on an off-screen clicked card (`driver.ts:465`), hence `modal-closed`.
- Live carousel probe today (scratch, read-only, profile copy, no keys or playback): Netflix scrolls with a `CSSTransition` on `transform` (750 ms, `cubic-bezier(0.4, 0, 0.2, 1)`) of a flex track whose inline `style.transform` is the end value during the transition; end minus computed transform with `offsetWidth` predicted the rest position within 0.03 px from the first frame. The transition is not there in the same task as the click (React commits later). Short rows moved 6 and 4 cards on one click (2026-11-06), full rows 7; a second click mid-transition added a page. `getKeyframes()` is not usable (its px terms come back doubled).
- So the shift is Netflix's (it stops at the row's end), and the defect is the engine's fixed-window assumption.

## Verification

**Commands:**
- `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` -- record the machine.
- In `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1` and `tools/check-run-entries.ps1` -- expected: exit 0.
- Run by the orchestrating session after the implementation, not by the implementer (a live check may already be running on this machine, and two at once share the CDP port and the profile copy): `dotnet restore tests/MediaStation.Core.Tests`, `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, then `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- expected: exit 0 (or 2 for `noGate`/`promptGaps` only); record wall time, evidence dir, the step 5–7 lines.

**Results (ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-06, implementer):**
- `npm ci` exit 0, `npm run contracts` exit 0, `npm run typecheck` exit 0, `npm test` exit 0: 40 files, 1596 tests (baseline before the change: 39 files, 1536 tests), including `fixture-guard` for `browse-progress-row.html` and the unchanged existing focus and driver tests.
- `tools/check-dpad-verdict.ps1` exit 0 (`PASS script-list (0 entries: )`, `All verdict cases passed.`); `tools/check-run-entries.ps1` exit 0 (`All Get-RunEntries cases passed.`).
- Live check (`dotnet publish` + `tools/check-netflix-dpad.ps1`): not run by the implementer, as this section says; left to the orchestrating session. The `progress-card` part needs the account to have a `progress-card` row with a right button; if it has none, that part is not applicable and goes to the UM760 acceptance with `focus-progress-row.test.ts` as its evidence.

## Verification evidence

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06, by the orchestrating session. Times are UTC.

- Final code, offline:
  - `npm run typecheck` exit 0.
  - `npx vitest run` exit 0: 40 files, 1616 tests.
  - `tools/check-dpad-verdict.ps1` exit 0, with the empty list.
  - `tools/check-run-entries.ps1` exit 0.
  - `dotnet restore tests/MediaStation.Core.Tests` and `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` exit 0. The published `page/runtime.js` contains `getAnimations` and `followTwin`.
- **Live `tools/check-netflix-dpad.ps1`, empty list, final code: exit 0.** Wall time 9 min 46 s (00:11:55–00:21:41), evidence `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261106-011155`.
  - Target row 0 `carousel-row-section-1`, `standard-card`.
  - Steps 5–7 count: `right-settled` and `left-settled` are on screen with `fromLast 0`, the held arrow is on screen, and `modal-closed` has the ring on the clicked card.
  - `VERDICT PASS` with no excluded lines. The gate showed, so there was no noGate, and with no `-EpisodePrompts` there were no prompt gaps.
- Live run after the review patches, before the twin follow: exit 1, evidence `20261106-003242`. Steps 5–7 passed. The one problem, `[11] fresh-search: the field has focus 3 s after the first pageScreen, without a key`, is in step 11. This diff does not touch that path, and the same problem is in `20261031-174157` on older code. It is deferred.
- `progress-card` part. The account has the row on the check's profile (tile 1): `carousel-row-section-2`, 15 DOM cards, right button. The check's own target is the first row with a right button, which is row 0. The evidence comes from a scratch copy of the check (not in the repo) whose `$TargetRowExpression` picks the first row with a right button and a card count other than 13. Its other steps and assertions are identical.
  - Unfixed baseline `e0b4395`: evidence `20261106-000536`, 9 min 58 s. The DW-94 problems came back exactly: `right-8` off screen, `right-settled` off screen, `left-1` −7, `left-5`, `left-settled` ×2. Under the old list they were reported as excluded.
  - After the review patches, before the twin follow: evidence `20261106-004233`, exit 1, 9 min 48 s. `right-8` took the second click, but the circular re-base left the ring off screen. That led to `followTwin`.
  - **Final code:** evidence `20261106-010158`, exit 1, 9 min 55 s.
    - The ring is on screen at `right-settled` (slot 0), at `left-settled` (slot 0, back on the first page) and after the held arrow.
    - `modal-closed` passes: the ring is on the clicked card, on screen.
    - The 6 problems left are all DOM-identity readings of the circular 8-title row: `right-settled` moved by itself −8 (one cycle), "still on the first page", `left-2` +7 (−1 plus a cycle), held arrow moved −8 after 500 ms, "still on the marked card", "0 cards further".
    - They are deferred as a check-metric decision; see `deferred`.
- Read-only probes (scratch, profile copy, no keys, no playback):
  - The carousel mechanism.
  - The live dump `%LOCALAPPDATA%\MediaStation\logs\fixture-dump-20261106-002802`, outside the repo, that became the sanitized fixture.
  - The element-identity probe that showed the cycle re-base.

## Auto Run Result

Status: built. Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), 2026-11-06.

**Summary.** DW-94 had two causes on a short `progress-card` row, and this change fixes both in the product.
- **Engine** (`web/page/runtime/focus.ts`):
  - `sideways` assumed that every carousel click moves the row by one full window of 7 cards, and it trusted that predicted window for `PAGE_MS`. Netflix moves a short row only to its end: 1 card for 8 titles, and 4 or 6 cards were measured live on other rows.
  - Rows now report `travel` (0 = known at rest, `null` = unknown). The engine places the ring by where the cards will stop. It keeps the predicted window only until the animation is visible, and it allows a click while a row with a known `travel` is moving.
  - Rows without `travel`, or with an unknown one, behave as before.
- **Driver** (`web/page/drivers/netflix/driver.ts`):
  - `travel` is read from the track's one running `transform` transition: the inline end value minus the computed value (`translateXPx`).
  - The 8-title row is circular. When its transition ends, Netflix re-bases it by one cycle, so the element with the ring jumps off screen while a same-title element takes its slot. `followTwin` moves the ring to that on-screen same-`href` card when the row is at rest, on the 250 ms tick and before each arrow.
- **Check:** `tools/check-netflix-dpad.ps1` has an empty `$ExcludedSteps`, and steps 5–7 count again.
- **Ledger:** DW-94 is done, with the live evidence.
- **Diagnosis:** recorded in Design Notes. The row did not change during a run; it changed between runs, so the cause is in the engine, not the check.

**Files changed.**
- `web/page/runtime/focus.ts`: `FocusRow.travel`, rest geometry, the page record's `ref`/`refRest`, a click while moving.
- `web/page/drivers/netflix/driver.ts`: `translateXPx`, `carouselTravel` and `travel` on carousel rows, `followTwin` on tick and before arrows.
- `web/page/runtime/focus.test.ts`: engine cases for rows with `travel`, including unknown travel, up/down mid-animation and the read count.
- `web/page/drivers/netflix/focus-progress-row.test.ts` (new): the whole runtime on a simulated Netflix carousel (circular 8-title row with re-base, rows moving 4/6/7 per click, a 14-card control row). It covers steps, the held arrow, the modal after a held arrow, the twin follow, and unit cases for `translateXPx`, `travel` and `followTwin`.
- `web/page/drivers/netflix/fixtures/browse-progress-row.html` (new): sanitizer output of a live dump of `/browse` on the check's profile (`Zrzut oczyszczony: browse, 2026-11-06.`). Row 2 has 8 `progress-card` cards with both buttons.
- `tools/check-netflix-dpad.ps1`: `$ExcludedSteps = @()`, plus the comment and help text.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-94 `done 2026-11-06`, with its resolution and evidence. DW-96 stays as 7.26 left it (done).

**Review (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 26 findings: 0 high, 4 medium, 20 low, 2 false.
- **Patched**, 15 entries. All went to the implementer and were verified on the final code.
  - Medium:
    - `travel` "unknown" was treated as "at rest", so the predicted window dropped mid-animation. This entry groups 3 Edge rows and 1 Blind row.
    - Up/down while a row moves had no test.
  - Low:
    - card transitions were counted before filtering;
    - an empty end value was read as 0;
    - the hand-made fixture and the loosened guard were replaced by a sanitized dump, and the guard is back to HEAD;
    - the vacuous read-count test;
    - the self-referential held-arrow expectation;
    - coverage gaps for up/down and non-finite travel;
    - the comment on the second-click guard;
    - a misleading test title;
    - live evidence for DW-94 and the list. The orchestrating session ran it and wrote it into the ledger and this plan.
- **Deferred:** none from the review. The two `deferred` items come from live verification: the check's DOM metric on a circular row, and the step 11 fresh-search race.
- **Rejected:**
  - `offsetWidth` rounding (low): 0.03 px was measured, the edges have ≥ 15 px margin, and the `refRest` test compares differences of ≥ 256 px.
  - A key in the commit gap before the transition starts (low): the gap was under one frame live, keys come ≥ ~100 ms apart, and a fix needs a new pending state. It stays a residual risk.
  - An ignored mid-transition click (low): not seen live, the behaviour is the same as before 7.27, and a fix needs new state.
  - Control row of 14 vs 13 cards, and clones appended at the start of the transition (low, 2 rows): the fix would edit this plan, and both are logged with reasons.
  - Held left on a partial row (low, part of a Blind row): the same `sideways` path, and the step test already pages left.
  - False, 2 rows:
    - "the fix also lives in the driver": AD-6 keeps Netflix knowledge out of the engine;
    - "DW-96 not closed": it has been done since 7.26.

**Follow-up review recommended: false.** This was a first pass with 0 high entries patched. Two medium entries were patched and verified (offline and live). The twin follow was added after the review on live evidence, with tests; it was not reviewed by the lenses. That is named as a residual risk below.

**Verification.** See Verification evidence.
- Offline gates exit 0; vitest ran 1616 tests.
- The live check with the empty list exits 0 (`20261106-011155`).
- On the account's `progress-card` row, DW-94 was reproduced on the baseline (`000536`). On the final code the ring stays on screen and returns to the clicked card (`010158`).

**Residual risks.**
- **Not checked by the check:** `followTwin` came after the review pass. It is covered by Vitest and by the live short-row run, but the lenses never saw it.
- **The check's DOM-distance and element-identity metric** (`fromLast`, `fromMark`, `inMarkedPage`, `isMark`) breaks on a circular row: −8 means one cycle. The real check targets row 0, which is a long row today. If the account makes the 8-title `progress-card` row the first row with a right button again (as on 2026-11-01), the check will exit 1 on steps 5–6 even though the ring is right. How to measure those steps on a circular row changes what the check proves, so it is deferred for a decision.
- **Fragile live behaviour:**
  - A key inside the commit gap (under one frame) right after a click still follows the predicted window.
  - `travel` depends on Netflix's CSS transition and its inline `transform`. If that changes, `travel` is unknown and the old prediction comes back.
- **Step 11 fresh-search race:** 2 of ~72 runs, pre-existing. It can fail a later entry's `verify` with exit 1.

**UM760 acceptance for the user (whole epic).**
1. Run `tools/check-netflix-dpad.ps1` once. Expect exit 0, or 2 with only noGate or prompt-gap lines, with steps 5–7 counted and no excluded lines.
2. On the TV, on the "Kontynuuj oglądanie" row of the profile that has a right button:
   - press right past the edge, then left back: the ring stays visible, and each press moves one card;
   - hold right: the ring stays visible at release;
   - press OK on a card and close the modal: the ring is back on that card.
